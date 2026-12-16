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
        [SerializeField, Min(0.1f)] float secondsPerDay = 15f; // DR-062: was 5 s (user: "make the day changing slow")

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
            Simulation = new ClubSimulation(startingMoney, catalog != null ? FindEquipment : (Func<string, EquipmentDefinition>)null,
                                            club != null ? club.settings : null, SimRandom.SeedFromTime());
            Clock = new SimulationClock(secondsPerDay);
            Saves = new SaveService(Application.persistentDataPath);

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
                var site = sites != null ? sites.Find(locality, size) : null;
                return site != null ? site.CreateEmptyState(id, firstView.definition) : firstView.CreateEmptyState(id);
            };

            LoadedSave = loadOnStart && Load();
            if (!LoadedSave) Simulation.EnsureStarted();
            Simulation.GoalsEnabled = goalsEnabled;
            Simulation.LeagueEnabled = true; // SYS-004 / DR-035: league, rivals, results-driven sponsors
            Simulation.CheckGoals();

            Simulation.DayAdvanced += OnDayAdvanced;
            Simulation.HallsChanged += OnHallsChanged;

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
                if (ui != null) _stage.HallShown += ui.OnHallShown;
                if (buildUI != null) _stage.HallShown += buildUI.OnHallShown;
                if (build != null) _stage.HallShown += build.OnHallShown;
                if (life != null) _stage.HallShown += life.OnHallShown;
            }
            if (ui != null) ui.club = clubUI;
            var quality = GetComponent<GraphicsQuality>();
            if (quality == null) quality = gameObject.AddComponent<GraphicsQuality>(); // applies the saved tier
            if (ui != null) ui.quality = quality;

            // KI-009: Continue / New game. The clock waits until the player chooses.
            bool showStart = showStartScreen && (!_skipStartScreenOnce || !LoadedSave); // a new club always asks for its name
            _skipStartScreenOnce = false;
            var start = gameObject.AddComponent<StartScreenUI>();
            start.Bind(this, showStart);
        }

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
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex >= 0 ? SceneManager.GetActiveScene().buildIndex : 0);
        }

        void OnDestroy()
        {
            if (Simulation == null) return;
            Simulation.DayAdvanced -= OnDayAdvanced;
            Simulation.HallsChanged -= OnHallsChanged;
        }

        // ---------------------------------------------------------------- Active hall (LOC-001)

        /// <summary>The hall drawn in 3D (SHOP, EDIT HALL, the hall panel and the people act on it).</summary>
        public FacilityState ActiveHall => _stage != null ? _stage.Hall : Simulation?.MainFacility;

        TrainingHallView _mainView;
        HallStage _stage;

        /// <summary>Shows another of the club's halls: one view draws the active hall, the others are only simulated.</summary>
        public void ShowHall(FacilityState hall)
        {
            if (_stage == null || hall == null || hall == _stage.Hall) return;
            if (!Simulation.TryGetFacility(hall.Id, out _)) return;
            if (build != null && build.IsActive) build.SetActive(false);
            if (buildUI != null && buildUI.ShopOpen) buildUI.SetShopOpen(false);
            _stage.Show(hall);
        }

        /// <summary>The shown hall was sold or closed: go back to the first hall.</summary>
        void OnHallsChanged()
        {
            var shown = _stage != null ? _stage.Hall : null;
            if (shown == null) return;
            if (!Simulation.TryGetFacility(shown.Id, out var f) || f != shown) ShowHall(Simulation.MainFacility);
        }

        void Update()
        {
            int days = Clock.Tick(Time.deltaTime);
            for (int i = 0; i < days; i++) Simulation.AdvanceDay();
        }

        void OnDayAdvanced(int day)
        {
            if (autosaveDaily) Save();
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) Save();
        }

        void OnApplicationQuit() => Save();

        // ---------------------------------------------------------------- Save / load

        public bool Save()
        {
            if (Simulation == null || _resetting) return false;
            try
            {
                Saves.Save(saveSlot, Simulation.CreateSaveData());
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[Trainoro] Save failed: {e.Message}", this);
                return false;
            }
        }

        public bool Load()
        {
            if (!Saves.Exists(saveSlot)) return false;
            if (!Saves.TryLoad(saveSlot, out var data, out string error))
            {
                Debug.LogWarning($"[Trainoro] Could not load save '{saveSlot}': {error}. Starting a new game.", this);
                return false;
            }
            if (error != null) Debug.LogWarning($"[Trainoro] {error}", this);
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
