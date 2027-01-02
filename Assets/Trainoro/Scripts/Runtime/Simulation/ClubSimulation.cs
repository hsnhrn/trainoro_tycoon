using System;
using System.Collections.Generic;

namespace Trainoro.Simulation
{
    /// <summary>
    /// Root of the club simulation: day counter, ledger, facilities and the club (staff, squad, reputation, goals).
    /// Advanced one day at a time by whoever owns time (the bootstrap at runtime, tests directly).
    /// </summary>
    public sealed partial class ClubSimulation
    {
        public int Day { get; private set; } = 1;
        public Ledger Ledger { get; }
        public Club Club { get; }
        /// <summary>Last 30 days of members, happiness and reputation (HAP-003).</summary>
        /// <summary>The main club's days for the Trends charts; <see cref="HistoryOf"/> has every hall's.</summary>
        public ClubHistory History => HistoryOf(MainFacility);
        readonly Dictionary<string, ClubHistory> _histories = new Dictionary<string, ClubHistory>();
        public ClubHistory HistoryOf(FacilityState hall)
        {
            string id = hall != null ? hall.Id : "";
            if (!_histories.TryGetValue(id, out var h)) _histories[id] = h = new ClubHistory();
            return h;
        }
        public IReadOnlyList<FacilityState> Facilities => _facilities;
        /// <summary>ROOM-001 step 6 / MATCH-001: the hall whose tournament hall the club plays its home matches in (null = none).</summary>
        public FacilityState Venue { get; private set; }
        /// <summary>The main club: the hall the squad trains in (always the first facility; REGION-001: the player picks it).</summary>
        /// <summary>ECO-010: what the money can do.</summary>
        public MoneyAdvice MoneyAdvice { get; }
        public FacilityState MainFacility => _facilities.Count > 0 ? _facilities[0] : null;

        /// <summary>Raised after all facilities have processed a new day (argument: new day).</summary>
        public event Action<int> DayAdvanced;
        /// <summary>Raised after a save has been applied.</summary>
        public event Action Restored;
        /// <summary>Raised when a tutorial goal is completed (goal, reward paid).</summary>
        public event Action<Goal> GoalCompleted;
        /// <summary>A hall was bought, rented, sold or closed (LOC-001).</summary>
        public event Action HallsChanged;
        /// <summary>A rented hall closed at the end of its notice (hall name).</summary>
        public event Action<string> HallClosed;
        /// <summary>REGION-001: the player left the last hall: the club is finished, its money is in the ledger.</summary>
        public event Action GameEnded;
        /// <summary>REGION-001: true after the last hall was sold or closed. Nothing runs any more and it must not be saved.</summary>
        public bool GameOver { get; private set; }

        /// <summary>
        /// Creates a new, empty hall (LOC-001): id, size and locality. Set by the bootstrap from the site catalog (phase B:
        /// each locality and size has its own site); tests set their own. Without it, no halls can be bought.
        /// </summary>
        public Func<string, HallSize, string, FacilityState> HallFactory { get; set; }
        public RegionSettings Region => Club.Settings.region ?? (Club.Settings.region = new RegionSettings());
        /// <summary>SYS-004: the club's league, rivals and tournaments.</summary>
        public League League { get; }
        /// <summary>REGION-001: players bought and sold between the clubs (part of the league: off without it).</summary>
        public TransferMarket Transfers { get; }
        /// <summary>League matches, prizes and their reputation effect. Off by default (tests); the game turns it on.</summary>
        public bool LeagueEnabled
        {
            get => _leagueEnabled;
            set
            {
                _leagueEnabled = value;
                Club.CompetitionPoints = value ? (Func<float>)League.ReputationPoints : null;
                Club.LeagueRef = value ? League : null;
                if (value) { League.EnsureClubs(); LinkTeams(); if (_started) RefreshEffects(); } // the TV show pays by division
            }
        }
        bool _leagueEnabled;
        /// <summary>REGION-001: every club on the region map (the player's first hall included).</summary>
        public IReadOnlyList<MapClub> MapClubs => _mapClubs;
        readonly List<MapClub> _mapClubs = new List<MapClub>();
        /// <summary>REGION-001: furnishes a computer club's empty hall; tests may replace or clear it.</summary>
        public Action<FacilityState, MapClub> ClubFurnisher { get; set; }
        int _nextHallNumber = 2;
        int _starterValue; // resale value of the first hall's free starter kit

        readonly List<FacilityState> _facilities = new List<FacilityState>();
        readonly Dictionary<string, FacilityState> _byId = new Dictionary<string, FacilityState>();

        readonly Func<string, EquipmentDefinition> _equipmentLookup;
        /// <summary>Finds equipment by id (the catalogue), for restoring layouts (ROOM-008 ready-made rooms).</summary>
        public Func<string, EquipmentDefinition> EquipmentLookup => _equipmentLookup;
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
            Club.BindHalls(_facilities);
            League = new League(Club.Settings.league ?? (Club.Settings.league = new LeagueSettings()), seed ^ 0x5EA5u);
            League.AttributesOn = () => Club.AttributesEnabled; // TRAIN-001
            Club.HasTeam = id => _byId.TryGetValue(id, out var h) && TeamIn(h) != null; // MATCH-009
            League.TeamCoaching = (r, p) =>
            {
                var c = r.OwnedByUs ? Club.TeamCoach(r.HallId, r.Players.IndexOf(p)) : null;
                return c == null ? 0f : 0.2f * c.Stars * Club.OfficeFactor(r.HallId);
            };
            Transfers = new TransferMarket(Club, League, Ledger, seed ^ 0x7A3Fu);
            Honours = new Honours(this, seed ^ 0x3B1Du);
            Stories = new Stories(this, seed ^ 0x51C7u);
            SeasonBook = new SeasonBook(this);
            Youth = new Youth(this, seed ^ 0x7A3Du);
            MoneyAdvice = new MoneyAdvice(this);
            Club.YouthFactor = Youth.SquadFactor;
            Club.PlayerReleased += Transfers.Released;
            var defs = Region.clubs ?? Array.Empty<MapClubDefinition>();
            foreach (var d in defs) _mapClubs.Add(new MapClub(d));
            League.Definitions = defs;
            ClubFurnisher = (hall, c) => ClubBlueprints.Furnish(hall, Blueprint(c), _equipmentLookup);
            Club.Changed += OnClubChanged;
            Ledger.Finance.MainHall = () => MainFacility?.Id;
            Ledger.MoneyChanged += (_, __, ___) => CheckGoals();
        }

        public void AddFacility(FacilityState facility)
        {
            if (facility == null) throw new ArgumentNullException(nameof(facility));
            if (_byId.ContainsKey(facility.Id))
                throw new InvalidOperationException($"Duplicate facility id '{facility.Id}'.");
            _byId.Add(facility.Id, facility);
            _facilities.Add(facility);
            if (_facilities.Count == 1 && facility.LocalityId == "home")
            {
                _starterValue = facility.ResaleValue;
                var home = HomeClub;
                if (home != null) home.HallId = facility.Id;
            }
            if (facility.RoomRules.catalogLookup == null) facility.RoomRules.catalogLookup = _equipmentLookup; // BUILD-010: hall items in rooms
            facility.ClubStep = ShopStep;
            facility.ClubRules = Club.Settings;
            facility.LevelCompleted += _ => UpdateShopStep();
            facility.StagePaid += RefreshEffects; // ECO-007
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
            if (GameOver) return;
            EnsureStarted();
            Day++;
            RefreshEffects();
            long t = DayCost.Begin();
            foreach (var f in _facilities) f.AdvanceDay(Ledger, Day);
            DayCost.End("halls", t); t = DayCost.Begin();
            Club.AdvanceDay(Day, Ledger, MainFacility); // wages, training, reputation, candidates
            DayCost.End("club", t);
            CloseHallsAtNotice();
            if (GameOver) return;
            t = DayCost.Begin();
            if (LeagueEnabled)
            {
                League.AdvanceDay(Day, Club, Ledger, MainFacility?.TrainingQuality ?? 1f); // SYS-004
                League.PassDay(Day, Club); // MATCH-008
                Transfers.AdvanceDay(Day);
                Club.Sponsors.KeepTrainoro(Day, League); // BRAND-003
                if (Day % 7 == 0) Club.Sponsors.MarketStep(Day, League, Club.Reputation); // DR-035: offers and moves follow results
            }
            DayCost.End("league", t);
            Stories.AdvanceDay();
            SeasonBook.AdvanceDay();
            Youth.AdvanceDay();
            RefreshEffects();
            foreach (var f in _facilities) HistoryOf(f).Record(Day, f, Club.Reputation);
            PayHeadOffice();
            BankDay();
            if (GameOver) return;
            Ledger.Finance.CloseDay(Day);
            CheckGoals();
            MoneyAdvice.AdvanceDay(); // ECO-010
            t = DayCost.Begin();
            DayAdvanced?.Invoke(Day);
            DayCost.End("listeners", t);
        }

        /// <summary>ECO-002 / ECO-003: with several clubs, all but the best-earning one pay a share of their day's running income for the head office (in their own books).</summary>
        void PayHeadOffice()
        {
            if (_facilities.Count < 2) return;
            var incomes = new int[_facilities.Count];
            for (int i = 0; i < incomes.Length; i++) incomes[i] = Ledger.Finance.OfHall(_facilities[i].Id).Open.RunningIncome;
            var costs = Region.HeadOfficeCosts(incomes);
            for (int i = 0; i < costs.Length; i++)
                if (costs[i] > 0) Ledger.Add(-costs[i], $"{_facilities[i].DisplayName} head office", FinanceCategory.HeadOffice, _facilities[i].Id);
        }

        /// <summary>Today's estimated running income of every hall (the sponsors' pay on the main club), <paramref name="extra"/> added last.</summary>
        List<int> RunningIncomes(FacilityState extra = null)
        {
            var l = new List<int>(_facilities.Count + 1);
            foreach (var f in _facilities) l.Add(f.IncomePerDay + (f == MainFacility ? Club.Sponsors.DailyIncome : 0));
            if (extra != null) l.Add(extra.IncomePerDay);
            return l;
        }

        static int Sum(int[] a) { int n = 0; foreach (int x in a) n += x; return n; }

        /// <summary>ECO-003: how much more the head office would cost a day with <paramref name="hall"/> (a visited club) bought.</summary>
        public int HeadOfficeWith(FacilityState hall) =>
            hall == null ? 0 : Sum(Region.HeadOfficeCosts(RunningIncomes(hall))) - Sum(Region.HeadOfficeCosts(RunningIncomes()));

        // ---------------------------------------------------------------- The bank (ECO-004, DR-089)

        /// <summary>Money warnings and bankruptcy. Off by default (tests); the game turns them on.</summary>
        public bool BankEnabled { get; set; }
        /// <summary>News from the bank: what, days (left, or the money lasts), and the sold club's name.</summary>
        public event Action<BankNews, int, string> BankSpoke;
        /// <summary>Counted days in debt (0: not in debt). Days on which the debt shrinks don't count.</summary>
        public int DebtDays { get; private set; }
        /// <summary>The bank sold the last club (with <see cref="GameOver"/>).</summary>
        public bool Bankrupt { get; private set; }
        int _lastDebt;
        bool _lowTold;

        /// <summary>Days until the bank sells (0: not in debt, or the bank is off).</summary>
        public int BankDaysLeft => BankEnabled && DebtDays > 0 ? Math.Max(1, Club.Settings.bank.debtDays - DebtDays) : 0;

        /// <summary>Days the money still lasts at <paramref name="net"/> a day, when that is few enough to warn; otherwise -1.</summary>
        public int LowMoneyDays(int net)
        {
            var b = Club.Settings.bank;
            if (!BankEnabled || net >= 0 || Ledger.Money < 0 || Day < b.lowMoneyFromDay) return -1;
            int days = Ledger.Money / -net;
            return days < b.lowMoneyDays ? days : -1;
        }

        void BankDay()
        {
            if (!BankEnabled) return;
            int money = Ledger.Money;
            if (money >= 0)
            {
                if (DebtDays > 0) BankSpoke?.Invoke(BankNews.OutOfDebt, 0, null);
                DebtDays = _lastDebt = 0;
                int days = LowMoneyDays(RunningNet);
                if (days >= 0 && !_lowTold) BankSpoke?.Invoke(BankNews.LowMoney, days, null);
                _lowTold = days >= 0;
                return;
            }
            bool counts = DebtDays == 0 || money <= _lastDebt;
            _lastDebt = money;
            if (!counts) return;
            DebtDays++;
            int left = Club.Settings.bank.debtDays - DebtDays;
            if (left <= 0) BankSells();
            else if (DebtDays == 1) BankSpoke?.Invoke(BankNews.InDebt, left, null);
            else if (left == 20 || left == 10 || left == 5 || left <= 3) BankSpoke?.Invoke(BankNews.DaysLeft, left, null);
        }

        /// <summary>
        /// The bank sells clubs until the debt is paid: the smallest that covers it, else the most valuable. The main club goes only
        /// when it is the last one (GAME OVER); if the others didn't cover the debt, the days start again for it.
        /// </summary>
        void BankSells()
        {
            DebtDays = 0;
            if (_facilities.Count == 1) { Bankrupt = true; BankSell(_facilities[0]); return; }
            while (Ledger.Money < 0 && _facilities.Count > 1)
            {
                FacilityState pick = null;
                int debt = -Ledger.Money, best = 0;
                foreach (var f in _facilities)
                {
                    if (f == MainFacility) continue;
                    int v = SaleValue(f);
                    if (pick == null || (v >= debt ? best < debt || v < best : v > best)) { pick = f; best = v; }
                }
                string name = pick.DisplayName;
                BankSell(pick);
                BankSpoke?.Invoke(BankNews.Sold, 0, name);
            }
            _lastDebt = Math.Min(0, Ledger.Money);
        }

        void BankSell(FacilityState hall)
        {
            if (hall.Tenure == HallTenure.Rented) { hall.NoticeEndDay = Day; CloseHallsAtNotice(); } // older saves: closes now, its items are sold
            else TryLeaveHall(hall.Id, out _);
        }

        /// <summary>
        /// KI-147: what running one hall brings and costs a day now, booked like <see cref="Ledger"/>'s books: sponsors, squad wages and
        /// training programs on the main club. Without what only comes now and then (prizes, league fees, supplies, purchases).
        /// </summary>
        public RunningDay RunningDayOf(FacilityState hall)
        {
            int at = _facilities.IndexOf(hall);
            return RunningDayOf(hall, at < 0 || _facilities.Count < 2 ? 0 : Region.HeadOfficeCosts(RunningIncomes())[at]);
        }

        RunningDay RunningDayOf(FacilityState hall, int headOffice)
        {
            var r = new RunningDay();
            if (hall == null) return r;
            bool ours = _byId.TryGetValue(hall.Id, out var f) && f == hall, main = hall == MainFacility; // a visited club isn't ours
            r.Income = hall.IncomePerDay + (main ? Club.Sponsors.DailyIncome : 0);
            r.Upkeep = hall.TotalUpkeepPerDay + hall.EstimatedMaintenance;
            if (!ours) return r;
            r.Wages = Club.WagesIn(hall.Id, main);
            r.Other = headOffice + (hall.Tenure == HallTenure.Rented ? hall.RentPerDay : 0) + (main ? Club.ProgramCosts + Youth.DayCost : 0);
            return r;
        }

        /// <summary>KI-147: the same for the whole club: all halls together.</summary>
        public int RunningNet
        {
            get
            {
                var office = Region.HeadOfficeCosts(RunningIncomes());
                int n = 0;
                for (int i = 0; i < _facilities.Count; i++) n += RunningDayOf(_facilities[i], office[i]).Net;
                return n;
            }
        }

        // ---------------------------------------------------------------- Club actions (main hall rules)

        public int HallLevel => MainFacility?.Level ?? 1;

        public bool TryHireCoach(int candidateId, out string reason) => TryHireCoach(candidateId, MainFacility, out reason);
        /// <summary>STAFF-006: hires a coach for one hall.</summary>
        public bool TryHireCoach(int candidateId, FacilityState hall, out string reason) => Club.TryHire(candidateId, hall, Day, Ledger, out reason);
        public bool TryDismissCoach(int coachId, out string reason) => Club.TryDismiss(coachId, Ledger, out reason);
        /// <summary>SYS-002: hires a staff candidate into <paramref name="hall"/> / lets a staff member go.</summary>
        public bool TryHireStaff(int candidateId, FacilityState hall, out string reason)
        {
            bool ok = Club.TryHireStaff(candidateId, hall, Day, Ledger, out reason);
            if (ok) foreach (var f in _facilities) Club.SyncMaintenance(f); // MAINT-007
            return ok;
        }

        public bool TryDismissStaff(int staffId, out string reason)
        {
            bool ok = Club.TryDismissStaff(staffId, Ledger, out reason);
            if (ok) foreach (var f in _facilities) Club.SyncMaintenance(f); // MAINT-007
            return ok;
        }
        public bool TrySignPlayer(int candidateId, out string reason) => Club.TrySign(candidateId, Day, Ledger, out reason);
        /// <summary>PACE-002: signs a scouted player; <paramref name="releaseId"/> (0: nobody) leaves for them.</summary>
        public bool TryReplacePlayer(int candidateId, int releaseId, out string reason) => Club.TryReplace(candidateId, releaseId, Day, Ledger, out reason);
        public bool TryReleasePlayer(int playerId) => Club.TryRelease(playerId);
        /// <summary>PLAYER-002: talk to a squad player (+morale, once in 14 days).</summary>
        public bool TryTalkToPlayer(int playerId, out string reason) => Club.TryTalk(playerId, Day, out reason);
        /// <summary>PLAY-002: the manager finished a training session with a squad player.</summary>
        public bool TryTrainWithPlayer(int playerId, int stars, out float gained, out string reason, PlayerAttribute? focus = null) =>
            Club.TrainWith(playerId, Day, stars, MainFacility?.TrainingQuality ?? 1f, out gained, out reason, focus);
        /// <summary>TRAIN-001: the points one attribute would rise by in a session with this many stars.</summary>
        public float FocusGain(ClubPlayer p, PlayerAttribute a, int stars) => Club.Training.YouGain(p, a, stars, Day, MainFacility?.TrainingQuality ?? 1f);
        /// <summary>TRAIN-001: starts a lesson with a coach for one attribute.</summary>
        public bool TryStartLesson(int playerId, string exercise, int coachId, out string reason)
        {
            ClubPlayer who = null;
            foreach (var p in Club.Players) if (p.Id == playerId) who = p;
            return Club.Training.TryStart(who, TrainingExercises.Get(exercise), Club.FindCoach(coachId), Day, Ledger, out reason) && Club.Touch();
        }
        public bool TrySignSponsor(int offerId, out string reason) => Club.TrySignSponsor(offerId, Day, Ledger, out reason);
        public bool TryLeaveSponsor(int id, out string reason) => Club.TryLeaveSponsor(id, Ledger, out reason);
        public void DeclineSponsor(int offerId) => Club.DeclineSponsor(offerId);
        void OnClubChanged()
        {
            RefreshEffects();
            CheckGoals(); // e.g. a signed player: the fee is paid before the player joins the squad
        }

        void RefreshEffects()
        {
            long t = DayCost.Begin();
            RefreshEffectsNow();
            DayCost.End("effects", t);
        }

        void RefreshEffectsNow()
        {
            UpdateShopStep(); // SHOP-001
            foreach (var f in _facilities) Club.SyncMaintenance(f); // MAINT-007: market-hired maintenance staff
            float visitors = StageBonus(ClubStageBenefit.Visitors), joins = StageBonus(ClubStageBenefit.Joins); // ECO-006
            foreach (var f in _facilities)
            {
                var e = Club.EffectsFor(f, Day); // LOC-001: this hall's coaches
                e.visitorMultiplier *= (1f + visitors) * (1f + f.StageBonus(ClubStageBenefit.Visitors)); // ECO-007: this hall's own stages
                e.joinMultiplier *= (1f + joins) * (1f + f.StageBonus(ClubStageBenefit.Joins));
                var l = Locality(f.LocalityId);
                if (l != null) e.priceMultiplier *= Math.Max(0.1f, l.incomeLevel); // LOC-001: richer localities pay more
                f.SetEffects(e);
            }
            // ROOM-006: club-wide effects of rooms in any hall (best physio, any office).
            float physio = 0f, physioGain = 0f; bool office = false;
            var staffRules = Club.StaffSettings;
            foreach (var f in _facilities)
            {
                // SYS-002: physios in a hall with a working physio room raise its match bonus and the squad's training.
                int physioStars = f.Rooms != null && f.HasWorkingRoom(RoomType.Physio) ? Club.Staff.Stars(f.Id, StaffJob.Physio) : 0;
                float boost = staffRules.RoomBoost(f); // STAFF-003 / STAFF-004
                physio = Math.Max(physio, f.PhysioBonus * (1f + staffRules.PhysioMatchBonus(physioStars) * boost));
                physioGain = Math.Max(physioGain, staffRules.PhysioGainBonus(physioStars) * boost);
                office |= f.Rooms != null && f.HasWorkingRoom(RoomType.Office);
            }
            float squad = 0f; // SHOP-001: an ice bath in any hall
            foreach (var f in _facilities) if (f.WorkingItems(RoomRole.IceBath) > 0) squad = Math.Max(squad, f.RoomRules.iceBathTraining);
            Club.SetPhysioGain(physioGain + squad);
            Club.SetRoomEffects(physio, office);
            // ROOM-001 step 6: the club plays at home in its best tournament hall (most seats).
            FacilityState venue = null;
            foreach (var f in _facilities)
                if (f.HasTournamentHall && (venue == null || (f.IsCrown && !venue.IsCrown) || (f.IsCrown == venue.IsCrown && f.VenueSeats > venue.VenueSeats))) venue = f;
            Club.SetVenue(venue != null, venue?.VenueSeats ?? 0, venue?.VenueHomeBonus ?? 0f);
            Club.FanBonus = MainFacility != null && MainFacility.Has(HallExtra.Gallery) ? FacilityState.GalleryHomeBonus : 0f; // DECOR-001
            Venue = venue;
            // REGION-001: what only Crown Bay's owner has. Recomputed all the time, so it ends the moment the hall is sold.
            FacilityState academy = null; float tv = 0f;
            foreach (var f in _facilities)
            {
                f.ShowDivision = LeagueEnabled ? League.Division : 0;
                f.ClubTrophies = Honours != null ? Honours.Trophies.Count : 0; // SHOP-001
                if (!f.IsCrown) continue;
                if (f.HasAcademy) academy = f;
                if (f.HasStudio) tv = Math.Max(tv, f.RoomRules.tvSponsorBonus);
            }
            Club.SetPartner(StageBonus(ClubStageBenefit.Training), (int)Math.Round(StageBonus(ClubStageBenefit.Talents)), MainFacility?.RoomRules);
            tv = Math.Max(tv, StageBonus(ClubStageBenefit.Sponsors)); // ECO-006: the better one, not both
            Club.SetCrown(academy?.RoomRules, academy != null && academy == MainFacility, 1f + tv + HallSponsors() + PressAndBoards(), venue != null && venue.IsCrown);
            RefreshMarkets();
        }

        /// <summary>ECO-007: what the stages of hall upgrades add to sponsor pay: the best hall counts, not all together.</summary>
        float HallSponsors() { float best = 0f; foreach (var f in _facilities) best = Math.Max(best, f.StageBonus(ClubStageBenefit.Sponsors)); return best; }

        // ---------------------------------------------------------------- Localities and halls (LOC-001)

        public LocalityDefinition Locality(string id)
        {
            if (Region.localities == null) return null;
            foreach (var l in Region.localities) if (l != null && l.id == id) return l;
            return null;
        }

        public IEnumerable<FacilityState> HallsIn(string localityId)
        {
            foreach (var f in _facilities) if (f.LocalityId == localityId) yield return f;
        }

        /// <summary>REGION-001: rival clubs left in a town: every club there beyond our first is one less.</summary>
        public int RivalsIn(string localityId)
        {
            int ours = 0;
            foreach (var _ in HallsIn(localityId)) ours++;
            return Math.Max(0, (Locality(localityId)?.rivals ?? 0) - Math.Max(0, ours - 1));
        }

        /// <summary>People in a locality who would join the club, at today's reputation.</summary>
        public int LocalityPotential(string localityId) => LocalityDemand.Potential(Locality(localityId), Club.Reputation, Region, RivalsIn(localityId));

        /// <summary>Members the club has in a locality (all its halls there).</summary>
        public int LocalityMembers(string localityId)
        {
            int n = 0;
            foreach (var f in HallsIn(localityId)) n += f.Members;
            return n;
        }

        /// <summary>Each hall may grow up to the locality's potential minus the members of the club's other halls there.</summary>
        void RefreshMarkets()
        {
            foreach (var f in _facilities)
            {
                var l = Locality(f.LocalityId);
                if (l == null) { f.SetMarket(int.MaxValue); continue; }
                int others = LocalityMembers(f.LocalityId) - f.Members;
                f.SetMarket(Math.Max(0, LocalityPotential(f.LocalityId) - others));
            }
        }

        // ---------------------------------------------------------------- The region's clubs (REGION-001)

        public MapClub HomeClub => _mapClubs.Find(c => c.Definition.home);
        public MapClub MapClubById(string id) => _mapClubs.Find(c => c.Id == id);
        /// <summary>The map club one of our halls belongs to (null: a spare hall from an older save).</summary>
        public MapClub MapClubOf(FacilityState hall) => hall == null ? null : _mapClubs.Find(c => c.HallId == hall.Id);
        public FacilityState HallOf(MapClub c) => c != null && c.Ours && _byId.TryGetValue(c.HallId, out var f) ? f : null;

        /// <summary>What a computer club has (the hall itself is only built for a visit or a sale).</summary>
        public ClubBlueprint Blueprint(MapClub c) => ClubBlueprints.For(c.Definition, ClubBlueprints.Rank(c.Definition, League.Definitions));

        void LinkTeams()
        {
            foreach (var c in _mapClubs)
            {
                c.Team = c.Definition.home ? null : League.TeamOf(c.Id);
                if (c.Team != null) { c.Team.OwnedByUs = c.Ours; c.Team.HallId = c.HallId; }
            }
        }

        /// <summary>
        /// A computer club's hall with everything in it, not (yet) the player's: for a visit, or the one being bought.
        /// </summary>
        public FacilityState BuildClubHall(MapClub c, string hallId)
        {
            if (HallFactory == null || c == null) return null;
            var d = c.Definition;
            var hall = HallFactory(hallId, d.size, d.localityId);
            if (hall == null) return null;
            if (hall.RoomRules.catalogLookup == null) hall.RoomRules.catalogLookup = _equipmentLookup;
            hall.LocalityId = d.localityId;
            hall.SetSize(d.size, Region.Size(d.size).upkeepFactor);
            if (c.Sold != null) hall.Restore(c.Sold, _equipmentLookup, new List<string>()); // as the player left it
            else ClubFurnisher?.Invoke(hall, c);
            hall.LocalityId = d.localityId;
            hall.HallName = c.Name;
            hall.Tenure = HallTenure.Owned;
            hall.RentPerDay = 0;
            hall.NoticeEndDay = -1;
            hall.Value = Math.Max(0, c.Price - hall.ResaleValue); // building value: selling always brings less than the price
            hall.BoughtLevel = hall.Level + (hall.IsUpgrading ? 1 : 0); // KI-164: an upgrade under construction is in the price: not paid by the player again
            hall.ForgetStages(); // ECO-007
            return hall;
        }

        /// <summary>REGION-001: who is seen in a visited club: its staff, coaches, league players and kits.</summary>
        public ClubPeople PeopleOf(MapClub c, FacilityState hall)
        {
            var p = new ClubPeople();
            if (c == null || hall == null) return p;
            int id = 900000;
            if (c.Sold == null) Club.People(hall, Blueprint(c), () => id++, Day, p.Staff, p.Coaches);
            if (c.Team != null) foreach (var x in League.Best(c.Team, Math.Min(6, c.Team.Players.Count))) { p.Players.Add(x.Name); p.PlayerIds[x.Name] = x.Id; }
            int main = c.Definition.colour * 2 + 1, second = main == 7 ? 9 : 7; // white, or navy on white
            p.Kits.Set(KitRole.Squad, new KitDesign(main, second, 1 + c.Definition.colour % KitDesign.Designs, 1 + c.Definition.colour % (KitDesign.Patterns - 1)));
            p.Kits.Set(KitRole.Coach, new KitDesign(9, main));
            return p;
        }

        /// <summary>CLUB-LOGO: a computer club's logo in its kit colour, always the same.</summary>
        public ClubEmblemDesign EmblemOf(MapClub c) => c == null || c.Ours ? Club.Emblem.Design : ClubEmblemDesign.For(c.Id, c.Name, c.Definition.colour * 2 + 1);

        /// <summary>CLUB-LOGO: the opponent's logo in a coached match.</summary>
        public ClubEmblemDesign EmblemOf(LiveMatch m, League league)
        {
            foreach (var r in league.Clubs) if (r.Name == m.Opponent) return EmblemOf(r);
            return ClubEmblemDesign.For(m.Opponent, m.Opponent, m.Opponent.Length);
        }

        /// <summary>CLUB-LOGO: a league opponent's logo (its club's on the map, if it has one).</summary>
        public ClubEmblemDesign EmblemOf(RivalClub r)
        {
            if (r == null) return Club.Emblem.Design;
            if (!string.IsNullOrEmpty(r.MapId))
                foreach (var c in _mapClubs) if (c.Id == r.MapId) return ClubEmblemDesign.For(c.Id, r.Name, c.Definition.colour * 2 + 1);
            return ClubEmblemDesign.For("rival" + r.Id, r.Name, (r.Id * 7 + 3) % KitPalette.Count);
        }

        /// <summary>Whether the scene has the club's building (null: not asked).</summary>
        public Func<MapClubDefinition, bool> HasBuilding { get; set; }

        /// <summary>Whether the club can be bought now, whole (one paid in stages: with everything still to pay).</summary>
        public bool CanBuyClub(MapClub c, out string reason) => CanPay(c, c?.LeftToPay ?? 0, out reason);

        bool CanPay(MapClub c, int price, out string reason)
        {
            if (c == null) { reason = "Unknown club"; return false; }
            if (c.Ours) { reason = "Your club"; return false; }
            if (HallFactory == null) { reason = "Not available in this scene"; return false; }
            if (HasBuilding != null && !HasBuilding(c.Definition)) { reason = "Not for sale yet"; return false; }
            if (GameOver) { reason = "The game is over"; return false; }
            if (!Ledger.CanAfford(price)) { reason = $"Need ${price - Ledger.Money:N0} more"; return false; }
            reason = null;
            return true;
        }

        /// <summary>ECO-006: whether the next stage of a club paid in stages can be paid now.</summary>
        public bool CanPayStage(MapClub c, out string reason)
        {
            if (c != null && !c.Ours && c.NextStage == null) { reason = "Not paid in stages"; return false; }
            return CanPay(c, c?.NextPrice ?? 0, out reason);
        }

        /// <summary>
        /// ECO-006 / DR-092: pays the next stage. The last one hands over the club (<paramref name="hall"/>, otherwise null) exactly as
        /// buying does. Paid money never comes back by itself: not from the bank, not at GAME OVER, only as part of selling the club.
        /// </summary>
        public bool TryPayStage(string clubId, out FacilityState hall, out string reason)
        {
            hall = null;
            var c = MapClubById(clubId);
            if (!CanPayStage(c, out reason)) return false;
            if (c.StagesPaid == c.StageCount - 1) return TryBuyClub(clubId, out hall, out reason);
            // Booked on the main club: there is no hall yet.
            if (!Ledger.TrySpend(c.NextPrice, $"{c.Name}: {c.NextStage.title}", FinanceCategory.Property)) { reason = "Not enough money"; return false; }
            c.StagesPaid++;
            RefreshEffects();
            return true;
        }

        /// <summary>ECO-006: what the paid stages give together. They last as long as the club is ours and end when it is sold.</summary>
        public float StageBonus(ClubStageBenefit benefit)
        {
            float sum = 0f;
            foreach (var c in _mapClubs)
                for (int i = 0; i < c.StagesPaid && i < c.StageCount; i++)
                    if (c.Definition.stages[i].benefit == benefit) sum += Math.Max(0f, c.Definition.stages[i].amount);
            return sum;
        }

        /// <summary>Buys a whole club: building, rooms, tables, members, staff, coaches and its league team. One paid in stages costs all that is left to pay.</summary>
        public bool TryBuyClub(string clubId, out FacilityState hall, out string reason)
        {
            hall = null;
            var c = MapClubById(clubId);
            if (!CanBuyClub(c, out reason)) return false;
            string id;
            do id = $"hall_{_nextHallNumber++}"; while (_byId.ContainsKey(id));
            var built = BuildClubHall(c, id);
            if (built == null) { reason = "Not available in this scene"; return false; }
            if (!Ledger.TrySpend(c.LeftToPay, $"Bought {c.Name}", FinanceCategory.Property, id)) { reason = "Not enough money"; return false; }
            hall = built;
            c.HallId = id;
            c.StagesPaid = c.StageCount;
            c.Sold = null;
            if (c.Team != null) { c.Team.OwnedByUs = true; c.Team.HallId = id; Transfers.Forget(c.Team); }
            AddFacility(hall);
            if (ClubFurnisher != null) Club.JoinStaff(hall, Blueprint(c), c.Definition.home, Day);
            RefreshEffects();
            HallsChanged?.Invoke();
            CheckGoals();
            return true;
        }

        /// <summary>What selling an owned hall brings: its share of the building value and paid upgrades, plus everything in it.</summary>
        public int SaleValue(FacilityState hall)
        {
            if (hall == null || hall.Tenure != HallTenure.Owned) return 0;
            var r = Region;
            float share = Math.Max(0f, Math.Min(0.95f, r.sellValueShare));
            int v = (int)Math.Round((hall.Value + hall.UpgradesPaid) * (double)share) + hall.ResaleValue;
            // The first hall was free: its starter kit and starting members bring nothing (restarting can't be farmed).
            if (hall.LocalityId == "home" && hall.Value == 0)
                v += Math.Max(0, hall.Members - r.homeStartMembers) * Math.Max(0, r.homeMemberValue) - _starterValue;
            return Math.Max(0, v);
        }

        /// <summary>True when leaving this hall ends the game (it is the club's last one).</summary>
        public bool IsLastHall(FacilityState hall) => _facilities.Count == 1 && MainFacility == hall;

        /// <summary>
        /// Sells an owned hall now (its map club goes back to the computer as it stands), or gives notice on a rented one.
        /// Leaving the last hall ends the game: the money stays in the ledger and <see cref="GameEnded"/> is raised.
        /// </summary>
        public bool TryLeaveHall(string hallId, out string reason)
        {
            if (GameOver) { reason = "The game is over"; return false; }
            if (!_byId.TryGetValue(hallId, out var hall)) { reason = "Unknown hall"; return false; }
            if (hall.Tenure == HallTenure.Rented)
            {
                if (hall.NoticeEndDay >= 0) { reason = $"Notice already given (closes on day {hall.NoticeEndDay})"; return false; }
                hall.NoticeEndDay = Day + Math.Max(0, Region.rentNoticeDays);
                reason = null;
                HallsChanged?.Invoke();
                return true;
            }
            int value = SaleValue(hall);
            // Booked on the club that stays (the next main club when the main one is sold): the sold hall's own books close.
            Ledger.Add(value, $"Sold {hall.DisplayName}", FinanceCategory.Sales, hall == MainFacility && _facilities.Count > 1 ? _facilities[1].Id : null);
            reason = null;
            HandOver(hall, value);
            return true;
        }

        /// <summary>The hall leaves the club; its map club is run by the computer again.</summary>
        void HandOver(FacilityState hall, int paid)
        {
            var c = MapClubOf(hall);
            if (c != null)
            {
                if (hall.Tenure == HallTenure.Owned)
                {
                    c.Sold = hall.ToSaveData();
                    c.AskPrice = Math.Max(c.Definition.price, (int)Math.Ceiling(paid * Math.Max(1.05f, Region.resaleMarkup) / 500.0) * 500);
                    if (c.Definition.home) c.SetName(hall.HallName ?? $"{Club.Name} (old hall)");
                }
                c.HallId = null;
                c.StagesPaid = 0; // ECO-006: buying it back starts from the first stage
                if (c.Team != null) { c.Team.OwnedByUs = false; c.Team.HallId = null; League.ForgetTeam(c.Team); }
            }
            if (_facilities.Count > 1) { RemoveHall(hall); return; }
            GameOver = true; // the hall stays drawn behind the GAME OVER screen
            GameEnded?.Invoke();
        }

        /// <summary>REGION-001: the squad moves to another of the club's halls; club coaches stay where they work.</summary>
        public bool TrySetMainHall(string hallId, out string reason)
        {
            if (!_byId.TryGetValue(hallId, out var hall)) { reason = "Unknown hall"; return false; }
            if (hall == MainFacility) { reason = "Already the main club"; return false; }
            Club.MainHallMoves(MainFacility.Id, hallId);
            _facilities.Remove(hall);
            _facilities.Insert(0, hall);
            Club.MainHallMoved();
            RefreshEffects();
            HallsChanged?.Invoke();
            reason = null;
            return true;
        }

        void CloseHallsAtNotice()
        {
            for (int i = _facilities.Count - 1; i >= 0; i--)
            {
                var h = _facilities[i];
                if (h.Tenure != HallTenure.Rented || h.NoticeEndDay < 0 || Day < h.NoticeEndDay) continue;
                int refund = 0;
                foreach (var item in h.Layout.Items) refund += item.Definition.SellValueFor(item.ColorIndex) + item.AddonSellValue;
                if (refund > 0) Ledger.Add(refund, $"Sold the equipment of {h.DisplayName}", FinanceCategory.Sales);
                string name = h.DisplayName;
                HandOver(h, 0);
                if (GameOver) return;
                HallClosed?.Invoke(name);
            }
        }

        void RemoveHall(FacilityState hall)
        {
            _facilities.Remove(hall);
            _byId.Remove(hall.Id);
            hall.Changed -= CheckGoals;
            Club.HallRemoved(hall.Id);
            Ledger.Finance.ForgetHall(hall.Id);
            _histories.Remove(hall.Id);
            RefreshEffects();
            HallsChanged?.Invoke();
        }

        /// <summary>The finished club's record and money (GAME OVER screen, the next club's start).</summary>
        public CarryData Record()
        {
            int members = 0;
            foreach (var f in _facilities) members += f.Members;
            return new CarryData
            {
                clubName = Club.Name, money = Ledger.Money, day = Day, seasons = League.Season, bestDivision = Math.Max(League.BestDivision, League.Division),
                wins = League.TotalWins, reputation = Club.Reputation, members = members,
                bankrupt = Bankrupt,
            };
        }

        // ---------------------------------------------------------------- Goals

        /// <summary>UI-015: the guided tutorial and the one-time hints (only which card is due).</summary>
        public Tutorial Tutorial { get; } = new Tutorial();

        /// <summary>YOUTH-001: children growing up in the club.</summary>
        public Youth Youth { get; }
        /// <summary>REVIEW-001: the season's numbers, its review and the club's records.</summary>
        public SeasonBook SeasonBook { get; }
        /// <summary>STORY-001: letters with a choice and the arch-rival.</summary>
        public Stories Stories { get; }
        /// <summary>GOAL-002: the three running goals after those, achievements and trophies.</summary>
        public Honours Honours { get; }

        /// <summary>The goal the list stands at: the first that isn't done, open ones (PACE-002) only when nothing else is left.</summary>
        public Goal CurrentGoal
        {
            get
            {
                Goal open = null;
                for (int i = Club.GoalIndex; i < Goals.All.Count; i++)
                {
                    var g = Goals.All[i];
                    if (Club.SettledGoals.Contains(g.Id)) continue;
                    if (!g.Open) return g;
                    open ??= g;
                }
                return open;
            }
        }

        /// <summary>PACE-002: open goals whose turn has come and that run beside <see cref="CurrentGoal"/>.</summary>
        public void OpenGoals(List<Goal> into)
        {
            into.Clear();
            var current = CurrentGoal;
            if (current == null) return;
            for (int i = Club.GoalIndex; i < Goals.All.Count; i++)
            {
                var g = Goals.All[i];
                if (g == current) { if (g.Open) continue; return; }
                if (g.Open && !Club.SettledGoals.Contains(g.Id)) into.Add(g);
            }
        }
        readonly List<Goal> _openGoals = new List<Goal>();

        /// <summary>PACE-002: the three running goals start with the third hall level, or once the list is done.</summary>
        public bool RunningGoalsStarted
        {
            get
            {
                if (CurrentGoal == null) return true;
                foreach (var f in _facilities) if (f.Level >= 3) return true;
                return false;
            }
        }

        /// <summary>Completes the current and the open goals while a target is met, paying each reward.</summary>
        public void CheckGoals()
        {
            long t = DayCost.Begin();
            CheckGoalsNow();
            DayCost.End("goals", t);
        }

        void CheckGoalsNow()
        {
            if (!GoalsEnabled || _checkingGoals || MainFacility == null) return;
            _checkingGoals = true;
            try
            {
                Goal g;
                PassSettledGoals();
                while ((g = ReachedGoal()) != null)
                {
                    Club.SettledGoals.Add(g.Id);
                    PassSettledGoals();
                    if (g.Reward != 0) Ledger.Add(g.Reward, $"Goal: {g.Title}", FinanceCategory.Rewards);
                    GoalCompleted?.Invoke(g);
                }
                Honours.Check();
            }
            finally { _checkingGoals = false; }
        }

        Goal ReachedGoal()
        {
            var g = CurrentGoal;
            if (g == null || g.Progress(this) >= 1f) return g;
            OpenGoals(_openGoals);
            foreach (var o in _openGoals) if (o.Progress(this) >= 1f) return o;
            return null;
        }

        void PassSettledGoals() { while (Club.GoalIndex < Goals.All.Count && Club.SettledGoals.Contains(Goals.All[Club.GoalIndex].Id)) Club.GoalIndex++; }

        /// <summary>PACE-002: a save of the 22 goals. What was done stays done; new goals the club has already reached count without a reward.</summary>
        void CarryOverSecondList(int index)
        {
            Club.GoalIndex = 0;
            Club.SettledGoals.UnionWith(Goals.DoneInSecondList(index));
            foreach (var g in Goals.All) if (Goals.IsNewInThirdList(g.Id) && g.Progress(this) >= 1f) Club.SettledGoals.Add(g.Id);
            PassSettledGoals();
        }

        /// <summary>ECO-007: a save of the 24 goals (its settled ones are already loaded).</summary>
        void CarryOverThirdList(int index)
        {
            Club.GoalIndex = 0;
            Club.SettledGoals.UnionWith(Goals.DoneInThirdList(index));
            foreach (var g in Goals.All) if (Goals.IsNewInFourthList(g.Id) && g.Progress(this) >= 1f) Club.SettledGoals.Add(g.Id);
            PassSettledGoals();
        }

        /// <summary>PACE-001: a save from before this goal list. What the club was paid for or has reached counts as done, without a reward.</summary>
        void CarryOverGoals(int oldIndex)
        {
            Club.GoalIndex = 0;
            Club.SettledGoals.Clear();
            Club.SettledGoals.UnionWith(Goals.PaidBefore(oldIndex));
            if (MainFacility != null) foreach (var g in Goals.All) if (g.Progress(this) >= 1f) Club.SettledGoals.Add(g.Id);
            PassSettledGoals();
        }

        // ---------------------------------------------------------------- Save / load

        public SaveData CreateSaveData()
        {
            GiveFaces(); // CHAR-011
            var data = new SaveData
            {
                version = SaveData.CurrentVersion,
                savedAtUtc = DateTime.UtcNow.ToString("o"),
                day = Day,
                money = Ledger.Money,
                hasClub = true,
                club = Club.ToSaveData(),
                nextHallNumber = _nextHallNumber,
                debtDays = DebtDays, lastDebt = _lastDebt,
                homeSold = HomeClub != null && !HomeClub.Ours,
                league = League.ToSaveData(),
                transfers = Transfers.ToSaveData(),
                tutorial = Tutorial.ToSaveData(),
                honours = Honours.ToSaveData(),
                stories = Stories.ToSaveData(),
                seasonBook = SeasonBook.ToSaveData(),
                youth = Youth.ToSaveData(),
                shop = ShopToSaveData(),
                moneyNews = MoneyAdvice.ToSaveData(),
                finance = Ledger.Finance.ToSaveData(),
                history = History.ToSaveData(),
            };
            foreach (var f in _facilities) data.facilities.Add(f.ToSaveData());
            foreach (var f in _facilities)
                data.hallRecords.Add(new HallRecordSaveData { hallId = f.Id, finance = Ledger.Finance.OfHall(f.Id).ToSaveData(), history = HistoryOf(f).ToSaveData() });
            foreach (var c in _mapClubs)
                if (c.Ours || c.Sold != null || c.AskPrice > 0 || c.StagesPaid > 0)
                    data.mapClubs.Add(new MapClubSaveData { id = c.Id, hallId = c.HallId, name = c.OwnName, askPrice = c.AskPrice, stagesPaid = c.StagesPaid, hasSold = c.Sold != null, sold = c.Sold ?? new FacilitySaveData() });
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

            if (!data.hasClub || data.club == null) CarryOverGoals(0); // pre-v5 saves
            else if (data.club.goalList == 2) CarryOverThirdList(Math.Max(0, data.club.goalIndex));
            else if (data.club.goalList == 1) CarryOverSecondList(Math.Max(0, data.club.goalIndex));
            else if (data.club.goalList < 1) CarryOverGoals(Math.Max(0, data.club.goalIndex));
            Restored?.Invoke();
            return warnings;
        }

        void RestoreInner(SaveData data, List<string> warnings)
        {
            Day = Math.Max(1, data.day);
            Ledger.Restore(data.money);
            RestoreShop(data.shop);
            Tutorial.Restore(data.tutorial, Day);

            GameOver = Bankrupt = _lowTold = false;
            DebtDays = Math.Max(0, data.debtDays); _lastDebt = Math.Min(0, data.lastDebt);
            if (data.facilities != null)
            {
                foreach (var fd in data.facilities)
                {
                    if (fd == null || string.IsNullOrEmpty(fd.id)) { warnings.Add("Skipped facility entry without id."); continue; }
                    if (_byId.TryGetValue(fd.id, out var facility)) facility.Restore(fd, _equipmentLookup, warnings);
                    else if (HallFactory != null && !string.IsNullOrEmpty(fd.localityId))
                    {
                        // LOC-001: another hall of the club.
                        var size = FacilityState.ParseSize(fd.size);
                        var hall = HallFactory(fd.id, size, fd.localityId);
                        hall.SetSize(size, Region.Size(size).upkeepFactor);
                        AddFacility(hall);
                        hall.Restore(fd, _equipmentLookup, warnings);
                    }
                    else warnings.Add($"Saved facility '{fd.id}' does not exist in this scene; skipped.");
                }
            }

            RestoreStages(data); // before the club: its academy trials depend on it
            _started = true;
            if (data.hasClub && data.club != null) Club.Restore(data.club, Day, MainFacility);
            else Club.StartNew(Day, MainFacility);
            foreach (var f in _facilities) Club.MigrateMaintenance(f, Day); // MAINT-007: older saves' worker counts
            Ledger.Finance.Restore(data.finance);
            _nextHallNumber = Math.Max(2, data.nextHallNumber);
            RestoreMapClubs(data);
            RestoreHallRecords(data);
            Club.MainHallMoved(); // KI-144: only now the main club is known: its performance coaches train the squad
            League.Restore(data.league, id => MapClubById(id)?.Ours ?? false); // pre-v10: not started → starts tomorrow
            if (LeagueEnabled) League.EnsureClubs();
            Transfers.Restore(data.transfers, Day);
            LinkTeams();
            RefreshEffects();
            Honours.Restore(data.honours);
            Stories.Restore(data.stories);
            SeasonBook.Restore(data.seasonBook);
            Youth.Restore(data.youth);
            ShopRestored(data.shop);
            MoneyAdvice.Restore(data.moneyNews);
            GiveFaces(); // CHAR-011: older saves have none
        }

        /// <summary>FIN-001: each hall's own money and trend days. Older saves only have the main hall's trends; the rest starts now.</summary>
        void RestoreHallRecords(SaveData data)
        {
            _histories.Clear();
            Ledger.Finance.ForgetHalls();
            History.Restore(data.history);
            if (data.hallRecords == null) return;
            foreach (var r in data.hallRecords)
            {
                if (r == null || r.hallId == null || !_byId.TryGetValue(r.hallId, out var f)) continue;
                Ledger.Finance.OfHall(f.Id).Restore(r.finance);
                HistoryOf(f).Restore(r.history);
            }
        }

        /// <summary>ECO-006: paid stages. Older saves have none, and an owned club counts as fully paid.</summary>
        void RestoreStages(SaveData data)
        {
            foreach (var c in _mapClubs)
            {
                var m = data.mapClubs?.Find(x => x != null && x.id == c.Id);
                c.StagesPaid = m == null ? 0 : !string.IsNullOrEmpty(m.hallId) ? c.StageCount : Math.Max(0, Math.Min(c.StageCount - 1, m.stagesPaid));
            }
        }

        /// <summary>REGION-001: which map clubs are ours or were sold, and the club's hall order (the main club first).</summary>
        void RestoreMapClubs(SaveData data)
        {
            foreach (var c in _mapClubs) { c.HallId = null; c.Sold = null; c.AskPrice = 0; c.SetName(null); }
            if (data.mapClubs != null)
                foreach (var m in data.mapClubs)
                {
                    var c = m == null ? null : MapClubById(m.id);
                    if (c == null) continue;
                    c.HallId = !string.IsNullOrEmpty(m.hallId) && _byId.ContainsKey(m.hallId) && !_mapClubs.Exists(x => x.HallId == m.hallId) ? m.hallId : null; // one club per hall
                    c.AskPrice = Math.Max(0, m.askPrice);
                    c.SetName(m.name);
                    if (m.hasSold && m.sold != null) c.Sold = m.sold;
                }
            // The scene always creates the first hall: a club that sold it loses it here.
            var home = _facilities.Find(f => f.LocalityId == "home" && (data.facilities == null || !data.facilities.Exists(d => d != null && d.id == f.Id)));
            if (data.homeSold && home != null && _facilities.Count > 1)
            {
                _facilities.Remove(home);
                _byId.Remove(home.Id);
                home.Changed -= CheckGoals;
            }
            // Older saves: a hall at a map club's site is that club.
            foreach (var f in _facilities)
            {
                if (MapClubOf(f) != null) continue;
                var c = _mapClubs.Find(x => !x.Ours && x.Definition.localityId == f.LocalityId && x.Definition.size == f.Size);
                if (c != null && (!c.Definition.home || !data.homeSold)) c.HallId = f.Id;
            }
            foreach (var c in _mapClubs) c.StagesPaid = c.Ours ? c.StageCount : Math.Max(0, Math.Min(c.StageCount - 1, c.StagesPaid)); // ECO-006
            if (data.facilities == null) return;
            var order = new List<string>();
            foreach (var d in data.facilities) if (d != null) order.Add(d.id);
            int At(FacilityState f) { int i = order.IndexOf(f.Id); return i < 0 ? int.MaxValue : i; }
            var sorted = new List<FacilityState>(_facilities);
            for (int i = 1; i < sorted.Count; i++) // insertion sort: stable
                for (int j = i; j > 0 && At(sorted[j]) < At(sorted[j - 1]); j--) (sorted[j], sorted[j - 1]) = (sorted[j - 1], sorted[j]);
            _facilities.Clear();
            _facilities.AddRange(sorted);
        }
    }
}
