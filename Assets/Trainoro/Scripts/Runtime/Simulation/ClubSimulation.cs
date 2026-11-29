using System;
using System.Collections.Generic;

namespace Trainoro.Simulation
{
    /// <summary>
    /// Root of the club simulation: day counter, ledger, facilities and the club (staff, squad, reputation, goals).
    /// Advanced one day at a time by whoever owns time (the bootstrap at runtime, tests directly).
    /// </summary>
    public sealed class ClubSimulation
    {
        public int Day { get; private set; } = 1;
        public Ledger Ledger { get; }
        public Club Club { get; }
        /// <summary>Last 30 days of members, happiness and reputation (HAP-003).</summary>
        public ClubHistory History { get; } = new ClubHistory();
        public IReadOnlyList<FacilityState> Facilities => _facilities;
        /// <summary>The hall the club trains in (first facility); drives reputation and training.</summary>
        public FacilityState MainFacility => _facilities.Count > 0 ? _facilities[0] : null;

        /// <summary>Raised after all facilities have processed a new day (argument: new day).</summary>
        public event Action<int> DayAdvanced;
        /// <summary>Raised after a save has been applied.</summary>
        public event Action Restored;
        /// <summary>Raised when a tutorial goal is completed (goal, reward paid).</summary>
        public event Action<Goal> GoalCompleted;

        readonly List<FacilityState> _facilities = new List<FacilityState>();
        readonly Dictionary<string, FacilityState> _byId = new Dictionary<string, FacilityState>();

        readonly Func<string, EquipmentDefinition> _equipmentLookup;
        bool _started, _checkingGoals;

        /// <summary>Tutorial goals and their rewards. Off by default (tests); the game turns them on.</summary>
        public bool GoalsEnabled { get; set; }

        /// <param name="equipmentLookup">Resolves saved equipment ids (usually <c>EquipmentCatalog.Find</c>).</param>
        /// <param name="clubSettings">Staff / squad / reputation rules (defaults if null).</param>
        /// <param name="seed">RNG seed for candidates (fixed in tests; time-based for new games).</param>
        public ClubSimulation(int startingMoney, Func<string, EquipmentDefinition> equipmentLookup = null,
                              ClubSettings clubSettings = null, uint seed = 12345u)
        {
            Ledger = new Ledger(startingMoney);
            _equipmentLookup = equipmentLookup;
            Club = new Club(clubSettings, seed);
            Club.Changed += OnClubChanged;
            Ledger.MoneyChanged += (_, __, ___) => CheckGoals();
        }

        public void AddFacility(FacilityState facility)
        {
            if (facility == null) throw new ArgumentNullException(nameof(facility));
            if (_byId.ContainsKey(facility.Id))
                throw new InvalidOperationException($"Duplicate facility id '{facility.Id}'.");
            _byId.Add(facility.Id, facility);
            _facilities.Add(facility);
            facility.Changed += CheckGoals;
            facility.SetEffects(Club.EffectsFor(facility.Members));
        }

        public bool TryGetFacility(string id, out FacilityState facility) => _byId.TryGetValue(id, out facility);

        /// <summary>Creates the first candidate pool. Called automatically on the first day or by the bootstrap when no save loads.</summary>
        public void EnsureStarted()
        {
            if (_started) return;
            _started = true;
            Club.StartNew(Day, MainFacility);
        }

        public void AdvanceDay()
        {
            EnsureStarted();
            Day++;
            RefreshEffects();
            foreach (var f in _facilities) f.AdvanceDay(Ledger);
            Club.AdvanceDay(Day, Ledger, MainFacility); // wages, training, reputation, candidates
            RefreshEffects();
            History.Record(Day, MainFacility, Club.Reputation);
            Ledger.Finance.CloseDay(Day);
            CheckGoals();
            DayAdvanced?.Invoke(Day);
        }

        // ---------------------------------------------------------------- Club actions (main hall rules)

        public int HallLevel => MainFacility?.Level ?? 1;

        public bool TryHireCoach(int candidateId, out string reason) => Club.TryHire(candidateId, HallLevel, Day, Ledger, out reason);
        public bool TryDismissCoach(int coachId, out string reason) => Club.TryDismiss(coachId, Ledger, out reason);
        public bool TrySignPlayer(int candidateId, out string reason) => Club.TrySign(candidateId, Day, Ledger, out reason);
        public bool TryReleasePlayer(int playerId) => Club.TryRelease(playerId);

        void OnClubChanged()
        {
            RefreshEffects();
            CheckGoals(); // e.g. a signed player: the fee is paid before the player joins the squad
        }

        void RefreshEffects()
        {
            foreach (var f in _facilities) f.SetEffects(Club.EffectsFor(f.Members));
        }

        // ---------------------------------------------------------------- Goals

        public Goal CurrentGoal => Club.GoalIndex < Goals.All.Count ? Goals.All[Club.GoalIndex] : null;

        /// <summary>Completes goals in order while their target is met, paying each reward.</summary>
        public void CheckGoals()
        {
            if (!GoalsEnabled || _checkingGoals || MainFacility == null) return;
            _checkingGoals = true;
            try
            {
                Goal g;
                while ((g = CurrentGoal) != null && g.Progress(this) >= 1f)
                {
                    Club.GoalIndex++;
                    if (g.Reward != 0) Ledger.Add(g.Reward, $"Goal: {g.Title}", FinanceCategory.Rewards);
                    GoalCompleted?.Invoke(g);
                }
            }
            finally { _checkingGoals = false; }
        }

        // ---------------------------------------------------------------- Save / load

        public SaveData CreateSaveData()
        {
            var data = new SaveData
            {
                version = SaveData.CurrentVersion,
                savedAtUtc = DateTime.UtcNow.ToString("o"),
                day = Day,
                money = Ledger.Money,
                hasClub = true,
                club = Club.ToSaveData(),
                finance = Ledger.Finance.ToSaveData(),
                history = History.ToSaveData(),
            };
            foreach (var f in _facilities) data.facilities.Add(f.ToSaveData());
            return data;
        }

        /// <summary>
        /// Applies a save. Facilities not in the save keep their start values;
        /// saved ids with no matching facility are skipped and returned as warnings.
        /// Pre-v5 saves (no club) start the club fresh: reputation 0 and a new candidate pool.
        /// </summary>
        public List<string> Restore(SaveData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            var warnings = new List<string>();
            bool wasChecking = _checkingGoals;
            _checkingGoals = true; // no goal checks / rewards while half-loaded
            try { RestoreInner(data, warnings); }
            finally { _checkingGoals = wasChecking; }

            if (!data.hasClub)
            {
                // Pre-v5 saves: goals the club has already achieved are marked done without rewards.
                Goal g;
                while (MainFacility != null && (g = CurrentGoal) != null && g.Progress(this) >= 1f) Club.GoalIndex++;
            }
            Restored?.Invoke();
            return warnings;
        }

        void RestoreInner(SaveData data, List<string> warnings)
        {
            Day = Math.Max(1, data.day);
            Ledger.Restore(data.money);

            if (data.facilities != null)
            {
                foreach (var fd in data.facilities)
                {
                    if (fd == null || string.IsNullOrEmpty(fd.id)) { warnings.Add("Skipped facility entry without id."); continue; }
                    if (_byId.TryGetValue(fd.id, out var facility)) facility.Restore(fd, _equipmentLookup, warnings);
                    else warnings.Add($"Saved facility '{fd.id}' does not exist in this scene; skipped.");
                }
            }

            _started = true;
            if (data.hasClub && data.club != null) Club.Restore(data.club, Day, MainFacility);
            else Club.StartNew(Day, MainFacility);
            Ledger.Finance.Restore(data.finance);
            History.Restore(data.history);
            RefreshEffects();
        }
    }
}
