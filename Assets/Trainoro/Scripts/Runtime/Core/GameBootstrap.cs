using System;
using Trainoro.Persistence;
using Trainoro.Simulation;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Trainoro
{
    /// <summary>
    /// Composition root. Creates the simulation, clock and save service, registers every
    /// facility view in the scene, loads the save, injects services into the UI and drives time.
    /// No static singletons: everything that needs a service receives it from here.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GameBootstrap : MonoBehaviour
    {
        [Header("New game")]
        [SerializeField] int startingMoney = 1000;
        [SerializeField, Min(0.1f)] float secondsPerDay = 60f; // ECO-002: 1 minute (user); was 15 s (DR-062)

        [Header("Saving")]
        [SerializeField] string saveSlot = "main";
        [SerializeField] bool loadOnStart = true;
        [SerializeField] bool autosaveDaily = true;
        [Tooltip("Show Continue / New game when the game starts (KI-009).")]
        [SerializeField] bool showStartScreen = true;

        [Header("Data")]
        [Tooltip("Equipment sold in the build shop; also resolves saved equipment ids.")]
        public EquipmentCatalog catalog;
        [Tooltip("Staff, squad and reputation rules. Defaults apply if empty.")]
        public ClubDefinition club;
        [Tooltip("LOC-001 phase B: the site scene of each locality and hall size.")]
        public HallSiteCatalog sites;
        [Tooltip("Tutorial goals with small cash rewards.")]
        [SerializeField] bool goalsEnabled = true;

        [Header("Scene references (auto-found if empty)")]
        public TrainingHallUI ui;
        public BuildModeController build;
        public BuildUI buildUI;
        public ClubLifeDirector life;
        public ClubUI clubUI;
        [NonSerialized] public RegionMapUI regionMap;

        public ClubSimulation Simulation { get; private set; }
        public SimulationClock Clock { get; private set; }
        public SaveService Saves { get; private set; }
        /// <summary>True when this session continues a saved club (false: a brand-new club).</summary>
        public bool LoadedSave { get; private set; }
        public int StartingMoney => startingMoney;

        TrainingHallView[] _views;
        bool _resetting;
        /// <summary>Set before a New-game reload: the fresh club starts straight away, without the start screen.</summary>
        static bool _skipStartScreenOnce;

        /// <summary>BUILD-010: any item by its save id: the catalogue, then the halls' room furniture lists.</summary>
        EquipmentDefinition FindEquipment(string id)
        {
            var d = catalog != null ? catalog.Find(id) : null;
            if (d != null || string.IsNullOrEmpty(id)) return d;
            var views = _views ?? FindObjectsByType<TrainingHallView>(FindObjectsSortMode.None);
            foreach (var v in views)
            {
                var rooms = v != null && v.definition != null ? v.definition.rooms : null;
                if (rooms?.furniture == null) continue;
                foreach (var x in rooms.furniture) if (x != null && x.id == id) return x;
            }
            return null;
        }

        void Awake()
        {
            if (catalog == null) Debug.LogError("[Trainoro] GameBootstrap has no EquipmentCatalog; saved equipment cannot be restored.", this);
            Saves = new SaveService(Application.persistentDataPath);
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            _ownSlot = saveSlot;
            if (InTestClub) saveSlot = TestSlot; // TEST-001
#endif
            // REGION-001: a new club after GAME OVER keeps the last club's money.
            if (Saves.TryReadCarry(saveSlot, out var carry))
            {
                if (loadOnStart && Saves.Exists(saveSlot)) Saves.ClearCarry(saveSlot); // the old club was never closed: it goes on
                else Carried = carry;
            }
            Visiting = false;
            Simulation = new ClubSimulation(Carried != null ? Math.Max(Carried.money, startingMoney) : startingMoney, catalog != null ? FindEquipment : (Func<string, EquipmentDefinition>)null,
                                            club != null ? club.settings : null, SimRandom.SeedFromTime());
            Clock = new SimulationClock(secondsPerDay);

            _views = FindObjectsByType<TrainingHallView>(FindObjectsSortMode.InstanceID);
            foreach (var view in _views)
            {
                if (!view.IsValid(out string error))
                {
                    Debug.LogError($"[Trainoro] {view.name}: {error}; facility skipped.", view);
                    continue;
                }
                var state = view.CreateState();
                try { Simulation.AddFacility(state); }
                catch (InvalidOperationException e)
                {
                    Debug.LogError($"[Trainoro] {view.name}: {e.Message}", view);
                    continue;
                }
                view.Bind(state);
            }
            if (Simulation.Facilities.Count == 0)
                Debug.LogWarning("[Trainoro] No facilities in scene; the club will not earn money.", this);

            // LOC-001: bought / rented halls are empty copies of the first hall (phase A: Medium only). Set before
            // loading so saved extra halls come back.
            var firstView = FirstBoundView();
            if (firstView != null) Simulation.HallFactory = (id, size, locality) =>
            {
                var site = SiteOf(locality, size);
                return site != null ? site.CreateEmptyState(id, firstView.definition) : firstView.CreateEmptyState(id);
            };

            LoadedSave = loadOnStart && Load();
            if (LoadedSave) PayAway(_savedAt);
            if (!LoadedSave) Simulation.EnsureStarted();
            if (!LoadedSave && Carried != null) Simulation.Tutorial.KnowsItAll(); // UI-015: not their first club
            Simulation.GoalsEnabled = goalsEnabled;
            Simulation.BankEnabled = true; // ECO-004: money warnings and bankruptcy
            Simulation.League.PassesOn = true; // MATCH-008: free passes
            Simulation.LeagueEnabled = true; // SYS-004 / DR-035: league, rivals, results-driven sponsors
            Simulation.Youth.Enabled = Simulation.Stories.Enabled = Simulation.Club.TraitsEnabled = Simulation.Club.AttributesEnabled = true; // STORY-001
            Simulation.CheckGoals();

            Simulation.DayAdvanced += OnDayAdvanced;
            Simulation.HallsChanged += OnHallsChanged;
            Simulation.GameEnded += OnGameEnded;
            Simulation.HasBuilding = c => c.home || SiteOf(c.localityId, c.size) != null;

            var mainHall = FirstBoundView();
            _mainView = mainHall;
            if (ui == null) ui = FindFirstObjectByType<TrainingHallUI>();
            if (build == null) build = FindFirstObjectByType<BuildModeController>();
            if (buildUI == null) buildUI = FindFirstObjectByType<BuildUI>();

            if (build != null) build.Bind(Simulation, mainHall);
            if (ui != null)
            {
                ui.build = build;
                ui.Bind(Simulation, Clock, mainHall);
            }
            if (buildUI != null) buildUI.Bind(Simulation, build, catalog, mainHall, ui);
            if (life == null) life = FindFirstObjectByType<ClubLifeDirector>();
            if (life != null && mainHall != null) life.Bind(Simulation, Clock, mainHall);
            if (clubUI == null) clubUI = FindFirstObjectByType<ClubUI>();
            if (clubUI == null && ui != null) clubUI = ui.gameObject.AddComponent<ClubUI>(); // code-built panel, no scene edit needed
            if (clubUI != null) { clubUI.life = life; clubUI.buildUI = buildUI; clubUI.Bind(Simulation, ui); }
            if (ui != null) { ui.life = life; ui.showHall = ShowHall; }
            if (mainHall != null)
            {
                _stage = gameObject.AddComponent<HallStage>();
                _stage.Init(Simulation, mainHall, sites);
                HallInterior.Attach(mainHall); // GFX-001 (other halls: when they are shown)
                if (ui != null) _stage.HallShown += ui.OnHallShown;
                if (buildUI != null) _stage.HallShown += buildUI.OnHallShown;
                if (build != null) _stage.HallShown += build.OnHallShown;
                if (life != null) _stage.HallShown += life.OnHallShown;
                _stage.HallShown += LeaveIfSold;
                _stage.HallShown += (view, _) => { TrophyShelf.Attach(Simulation.Honours, view); SponsorVisibility.Attach(Simulation.Club, view); HallDecor.Attach(view); HallInterior.Attach(view); };
            }
            if (ui != null) ui.club = clubUI;
            _current = this;
            regionMap = gameObject.AddComponent<RegionMapUI>();
            regionMap.Bind(this, ui);
            if (ui != null) ui.region = regionMap;
            if (clubUI != null) clubUI.region = regionMap;
            if (ui != null) gameObject.AddComponent<TutorialUI>().Bind(this, ui); // UI-015
            if (ui != null) gameObject.AddComponent<ProblemSigns>().Bind(this, ui, clubUI, buildUI, life); // WARN-001
            var quality = GetComponent<GraphicsQuality>();
            if (quality == null) quality = gameObject.AddComponent<GraphicsQuality>(); // applies the saved tier
            if (ui != null) ui.quality = quality;

            // KI-009: Continue / New game. The clock waits until the player chooses.
            bool showStart = showStartScreen && (!_skipStartScreenOnce || !LoadedSave); // a new club always asks for its name
            _skipStartScreenOnce = false;
            var start = gameObject.AddComponent<StartScreenUI>();
            start.Bind(this, showStart);
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            if (InTestClub) gameObject.AddComponent<TestClubUI>().Bind(this, ui);
#endif
        }

#if DEVELOPMENT_BUILD || UNITY_EDITOR
        // ---------------------------------------------------------------- Test club (TEST-001, DR-132)

        public const string TestSlot = "test";
        /// <summary>The test club is played: everything is saved in its own slot. The game always starts with the player's own club.</summary>
        public static bool InTestClub { get; private set; }
        string _ownSlot;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void StartInOwnClub() => InTestClub = false;

        /// <summary>Goes to the test club; the first time, or when <paramref name="copyAgain"/>, it is made as a copy of the own club.</summary>
        public void OpenTestClub(bool copyAgain = false)
        {
            if (_resetting) return;
            if (!InTestClub && Saves.Exists(saveSlot)) Save();
            _resetting = true; // nothing more is written into the club being left
            if (copyAgain || !Saves.Exists(TestSlot)) Saves.Copy(_ownSlot, TestSlot);
            InTestClub = true;
            _skipStartScreenOnce = true;
            ReloadScene();
        }

        /// <summary>Back to the start screen of the player's own club.</summary>
        public void LeaveTestClub()
        {
            if (!InTestClub || _resetting) return;
            Save();
            _resetting = true;
            InTestClub = false;
            ReloadScene();
        }
#endif

        void Start()
        {
            if (AwayPaid > 0) Save(); // paid once: starting again must not pay it again
            // The main club may not be the home hall (sold, or another club chosen).
            if (_stage != null && Simulation.MainFacility != null && _stage.Hall != Simulation.MainFacility) _stage.Show(Simulation.MainFacility);
        }

        // ---------------------------------------------------------------- Game over (REGION-001)

        /// <summary>The club before this one, whose money this new club started with (null: none).</summary>
        public CarryData Carried { get; private set; }

        /// <summary>
        /// The last hall was sold: the money is written to its own file first, then the slot is archived, so neither a crash
        /// nor quitting on the GAME OVER screen can lose the money or bring the club back.
        /// </summary>
        void OnGameEnded()
        {
            Clock.SetSpeed(0f);
            var record = Simulation.Record();
            try
            {
                Saves.WriteCarry(saveSlot, record);
                _resetting = true; // no autosave / quit save from here on
                Saves.Archive(saveSlot);
            }
            catch (Exception e) { Debug.LogError($"[Trainoro] Could not close the club's save: {e.Message}", this); }
            if (StartScreenUI.Instance != null) StartScreenUI.Instance.ShowGameOver(record);
        }

        /// <summary>From the GAME OVER screen: a new club with the old one's money.</summary>
        public void StartAfterGameOver()
        {
            _skipStartScreenOnce = true;
            ReloadScene();
        }

        static void ReloadScene() => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex >= 0 ? SceneManager.GetActiveScene().buildIndex : 0);

        /// <summary>
        /// New game (KI-009): keeps the current club as <c>save_main_previous.json</c>, deletes the slot and reloads
        /// the scene, which starts a fresh club with the starter court.
        /// </summary>
        public void StartNewGame()
        {
            if (_resetting) return;
            _resetting = true; // no autosave / quit save may write the old club back
            try { Saves.Archive(saveSlot); }
            catch (Exception e) { Debug.LogError($"[Trainoro] Could not archive the save: {e.Message}", this); }
            Debug.Log($"[Trainoro] New game: previous club kept at {Saves.ArchivePath(saveSlot)}.", this);
            _skipStartScreenOnce = true;
            ReloadScene();
        }

        void OnDestroy()
        {
            Visiting = false;
            if (Simulation == null) return;
            Simulation.DayAdvanced -= OnDayAdvanced;
            Simulation.HallsChanged -= OnHallsChanged;
            Simulation.GameEnded -= OnGameEnded;
        }

        // ---------------------------------------------------------------- Active hall (LOC-001)

        /// <summary>The hall drawn in 3D (SHOP, EDIT HALL, the hall panel and the people act on it).</summary>
        public FacilityState ActiveHall => _stage != null ? _stage.Hall : Simulation?.MainFacility;

        TrainingHallView _mainView;
        HallStage _stage;

        /// <summary>Shows another of the club's halls: one view draws the active hall, the others are only simulated.</summary>
        public void ShowHall(FacilityState hall)
        {
            if (_stage == null || hall == null || (hall == _stage.Hall && !_stage.Busy)) return;
            if (!Simulation.TryGetFacility(hall.Id, out _)) return;
            LeaveVisit();
            if (build != null && build.IsActive) build.SetActive(false);
            if (buildUI != null && buildUI.ShopOpen) buildUI.SetShopOpen(false);
            _stage.Show(hall);
        }

        HallSiteCatalog.Site SiteOf(string localityId, HallSize size) =>
            sites != null ? sites.Find(Simulation.Locality(localityId)?.SiteId ?? localityId, size) : null;

        // ---------------------------------------------------------------- Visiting a computer club (REGION-001)

        /// <summary>True while another club's hall is looked at: nothing can be built, repaired or played there.</summary>
        public static bool Visiting { get; private set; }
        static GameBootstrap _current;
        /// <summary>CLUB-LOGO: the logo of the club whose hall is shown (the visited one while visiting).</summary>
        public static ClubEmblemDesign EmblemHere => _current == null || _current.Simulation == null ? default
            : _current.Visited != null ? _current.Simulation.EmblemOf(_current.Visited) : _current.Simulation.Club.Emblem.Design;
        /// <summary>UI-021: who plays in the shown hall (null: our main squad), for its posters.</summary>
        public static (ClubSimulation sim, RivalClub team) TeamHere => _current == null || _current.Simulation == null ? (null, null)
            : (_current.Simulation, _current.Visited != null ? _current.Visited.Team : _current.ActiveHall != null ? _current.Simulation.TeamIn(_current.ActiveHall) : null);
        /// <summary>The club being visited (null: none).</summary>
        public MapClub Visited { get; private set; }
        FacilityState _visitHall;
        public static string VisitId(MapClub c) => "visit_" + c.Id;

        public bool CanVisit(MapClub c) => _stage != null && c != null && !c.Ours && Simulation.HallFactory != null && Simulation.HasBuilding(c.Definition);

        /// <summary>Shows a computer club's hall, fully furnished. It is only looked at: never simulated or saved.</summary>
        public void Visit(MapClub c)
        {
            if (!CanVisit(c)) return;
            var hall = Simulation.BuildClubHall(c, VisitId(c));
            if (hall == null) return;
            if (build != null && build.IsActive) build.SetActive(false);
            if (buildUI != null && buildUI.ShopOpen) buildUI.SetShopOpen(false);
            if (regionMap != null) regionMap.Close();
            Visited = c;
            _visitHall = hall;
            Visiting = true;
            _stage.VisitedName = c.Name;
            if (life != null) life.SetGuests(Simulation.PeopleOf(c, hall));
            _stage.Show(hall);
            if (regionMap != null) regionMap.ShowVisitBar(true);
        }

        /// <summary>Back to one of our halls (default: the main one).</summary>
        public void EndVisit(FacilityState to = null)
        {
            LeaveVisit();
            ShowHall(to ?? Simulation.MainFacility);
        }

        void LeaveVisit()
        {
            Visited = null;
            _visitHall = null;
            Visiting = false;
            if (_stage != null) _stage.VisitedName = null;
            if (life != null) life.SetGuests(null);
            if (regionMap != null) regionMap.ShowVisitBar(false);
        }

        /// <summary>KI-155: the hall was sold (by the bank) while its site was still loading: on to the first hall.</summary>
        void LeaveIfSold(TrainingHallView view, FacilityState hall)
        {
            if (Visiting || hall == null || hall == _visitHall || Simulation == null || Simulation.GameOver) return;
            if (!Simulation.TryGetFacility(hall.Id, out var f) || f != hall) ShowHall(Simulation.MainFacility);
        }

        /// <summary>The shown hall was sold or closed: go back to the first hall.</summary>
        void OnHallsChanged()
        {
            var shown = _stage != null ? _stage.Hall : null;
            if (shown == null || shown == _visitHall || Visiting) return;
            if (!Simulation.TryGetFacility(shown.Id, out var f) || f != shown) ShowHall(Simulation.MainFacility);
        }

        void Update()
        {
            if (Simulation == null) { LostSimulation(); return; } // KI-064
            if (_autosaveFrame >= 0 && Time.frameCount >= _autosaveFrame) { _autosaveFrame = -1; Save(); }
            int days = Clock.Tick(Time.deltaTime);
            if (days <= 0) return;
            DayFrame = Time.frameCount;
            long t = DayCost.Begin();
            for (int i = 0; i < days; i++) Simulation.AdvanceDay();
            DayCost.End("day", t);
        }

        bool _toldLost;

        /// <summary>
        /// KI-064: scripts reloaded during Play Mode: the club, clock and save service only live in memory and are gone, so
        /// nothing can go on (or be saved). Play Mode stops with one clear message instead of an error every frame; the last
        /// autosave is untouched.
        /// </summary>
        void LostSimulation()
        {
            if (_toldLost) return;
            _toldLost = true;
            Debug.LogError("[Trainoro] The club is gone from memory (scripts were recompiled during Play Mode?). Press Play again: the last autosave is untouched.", this);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.ExitPlaymode();
#endif
        }

        void OnDayAdvanced(int day)
        {
            if (autosaveDaily) _autosaveFrame = Time.frameCount + 2;
        }

        /// <summary>KI-142: the frame of the last day change; the hall panel is drawn the frame after, the autosave runs the
        /// one after that, so they don't add up to a visible stop.</summary>
        public static int DayFrame { get; private set; } = -1;
        int _autosaveFrame = -1;

        void OnApplicationPause(bool paused)
        {
            if (paused) { _pausedAt = DateTime.UtcNow; Save(); return; }
            // AWAY-001: back from another app without a restart.
            if (Simulation == null || _pausedAt == default || (StartScreenUI.Instance != null && StartScreenUI.Instance.IsOpen)) return;
            PayAway(_pausedAt.ToString("o"));
            _pausedAt = default;
            if (AwayPaid <= 0) return;
            Save();
            if (ui != null) ui.Toast($"While you were away: +${AwayPaid:N0}");
        }

        void OnApplicationQuit() => Save();

        // ---------------------------------------------------------------- Save / load

        public bool Save()
        {
            if (Simulation == null || _resetting) return false;
            try
            {
                long t = DayCost.Begin();
                var data = Simulation.CreateSaveData();
                DayCost.End("saveData", t);
                Saves.Save(saveSlot, data);
                Saves.ClearCarry(saveSlot); // the money is in this club's save now
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[Trainoro] Save failed: {e.Message}", this);
                return false;
            }
        }

        /// <summary>KI-166: tells the player that a save could not be read (null: all is well).</summary>
        public string LoadNotice { get; private set; }

        /// <summary>
        /// KI-166: tries the save on a spare club first. A failure halfway through the real one would leave a half-loaded club,
        /// and the next autosave would write that over the good file.
        /// </summary>
        bool CanRestore(SaveData data, ref string error)
        {
            try
            {
                var spare = new ClubSimulation(0, catalog != null ? FindEquipment : (Func<string, EquipmentDefinition>)null, club != null ? club.settings : null, 1u);
                foreach (var view in _views) if (view.State != null) spare.AddFacility(view.CreateState());
                spare.HallFactory = Simulation.HallFactory;
                spare.Restore(data);
                return true;
            }
            catch (Exception e)
            {
                error = $"{e.GetType().Name}: {e.Message}";
                Debug.LogException(e, this);
                return false;
            }
        }

        /// <summary>AWAY-001: paid for the time since the last save (0: nothing), for how many hours. Shown on the start screen.</summary>
        public int AwayPaid { get; private set; }
        public float AwayHours { get; private set; }
        string _savedAt;
        DateTime _pausedAt;

        void PayAway(string since)
        {
            AwayHours = AwayIncome.Hours(since, DateTime.UtcNow);
            AwayPaid = AwayIncome.Pay(Simulation, since, DateTime.UtcNow);
        }

        public bool Load()
        {
            if (!Saves.Exists(saveSlot)) return false;
            if (!Saves.TryLoad(saveSlot, out var data, out string error) || !CanRestore(data, ref error))
            {
                // KI-166: once more with the backup.
                Saves.SetAside(saveSlot);
                string first = error;
                if (!Saves.TryLoad(saveSlot, out data, out error) || !CanRestore(data, ref error))
                {
                    Debug.LogWarning($"[Trainoro] Could not load save '{saveSlot}': {first} Starting a new game.", this);
                    LoadNotice = "Your saved club could not be read. A copy of the file is kept.";
                    return false;
                }
                error = $"Main save not used ({first}); loaded backup.";
            }
            if (error != null) LoadNotice = "Your last save could not be read, so the one before it was loaded.";
            if (error != null) Debug.LogWarning($"[Trainoro] {error}", this);
            _savedAt = data.savedAtUtc;
            foreach (var w in Simulation.Restore(data)) Debug.LogWarning($"[Trainoro] {w}", this);
            Debug.Log($"[Trainoro] Loaded save '{saveSlot}' (day {Simulation.Day}, ${Simulation.Ledger.Money:N0}).", this);
            return true;
        }

        [ContextMenu("Delete Save (start fresh next play)")]
        void DeleteSave()
        {
            new SaveService(Application.persistentDataPath).Delete(saveSlot);
            Debug.Log($"[Trainoro] Deleted save '{saveSlot}'.");
        }

        TrainingHallView FirstBoundView()
        {
            foreach (var v in _views) if (v.State != null) return v;
            return null;
        }
    }
}
