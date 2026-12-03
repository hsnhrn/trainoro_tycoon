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
        [SerializeField, Min(0.1f)] float secondsPerDay = 5f;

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

        void Awake()
        {
            if (catalog == null) Debug.LogError("[Trainoro] GameBootstrap has no EquipmentCatalog; saved equipment cannot be restored.", this);
            Simulation = new ClubSimulation(startingMoney, catalog != null ? catalog.Find : (Func<string, EquipmentDefinition>)null,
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

            LoadedSave = loadOnStart && Load();
            if (!LoadedSave) Simulation.EnsureStarted();
            Simulation.GoalsEnabled = goalsEnabled;
            Simulation.LeagueEnabled = true; // SYS-004 / DR-035: league, rivals, results-driven sponsors
            Simulation.CheckGoals();

            Simulation.DayAdvanced += OnDayAdvanced;

            var mainHall = FirstBoundView();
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
            if (ui != null) ui.life = life;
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
            if (Simulation != null) Simulation.DayAdvanced -= OnDayAdvanced;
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
