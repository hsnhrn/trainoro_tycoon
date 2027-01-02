using System;
using Trainoro.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>
    /// Builds the tycoon HUD at runtime: top bar (money, day, speed) and the facility panel
    /// (stats, member / visitor happiness with its causes, prices, upgrade). Click the hall to open the panel, Esc / X to close it.
    /// </summary>
    public class TrainingHallUI : MonoBehaviour
    {
        [Tooltip("Facility shown first. Set by GameBootstrap if empty.")]
        public TrainingHallView hall;
        public bool openOnStart = true;

        [Tooltip("While build mode is active the hall panel hides and ignores clicks.")]
        public BuildModeController build;
        [Tooltip("Club window (staff, squad, finance, reputation). Set by GameBootstrap.")]
        public ClubUI club;
        /// <summary>REGION-001: the region map behind the REGION button (set by GameBootstrap).</summary>
        [NonSerialized] public RegionMapUI region;
        [Tooltip("Graphics tier switcher. Set by GameBootstrap.")]
        public GraphicsQuality quality;
        [Tooltip("People in the hall: a click on a person opens their card instead of the hall panel. Set by GameBootstrap.")]
        public ClubLifeDirector life;
        /// <summary>LOC-001: shows another of the club's halls (set by GameBootstrap).</summary>
        public Action<FacilityState> showHall;
        /// <summary>The hall drawn in 3D and shown in the hall panel.</summary>
        public FacilityState ShownHall => F;
        /// <summary>PLAY-002: nobody comes to a table while the club stands still.</summary>
        public void Pause() { if (_clock != null) _clock.SetSpeed(0f); }
        public void Unpause() { if (_clock != null && _clock.IsPaused) _clock.SetSpeed(1f); }
        public void ShowHall(FacilityState f) => showHall?.Invoke(f);

        public bool IsPanelOpen => _panel != null && _panel.activeSelf;
        public void HidePanel() { if (_panel != null) _panel.SetActive(false); }

        /// <summary>Opens the hall panel (e.g. from the "members are leaving" alert).</summary>
        public void ShowPanel()
        {
            if (_panel == null) return;
            if (build != null && build.IsActive) build.SetActive(false);
            if (club != null) club.Close();
            _panel.SetActive(true);
            Refresh();
            _nextFit = 0f; FitPanel();
        }

        /// <summary>ECO-010: the hall panel at its end, where the upgrade is paid.</summary>
        public void ShowUpgrade()
        {
            ShowPanel();
            if (_panel != null && _panel.activeSelf) StartCoroutine(ToUpgrade());
        }

        System.Collections.IEnumerator ToUpgrade()
        {
            yield return null; // the texts are laid out and the panel has its height first
            FitPanel();
            yield return null;
            ScrollToUpgrade();
        }

        ClubSimulation _sim;
        SimulationClock _clock;
        FacilityState _watched;
        FacilityState F => hall != null ? hall.State : null;


        static readonly float[] Speeds = { 0f, 1f, 2f, 4f };
        static readonly string[] SpeedLabels = { "II", "1x", "2x", "4x" };
        static readonly string[] SpeedIcons = { "pause", "play", "fast", "faster" }; // UI-003

        RawImage _brandLogo;
        TMP_Text _brand, _money, _net, _day, _rep, _title, _subtitle, _desc, _statLabels, _statValues, _nextTitle, _nextBody, _upgradeLabel, _toast;
        TMP_Text _memberHappyValue, _visitorHappyValue, _factorLabels, _factorValues, _memberFeeValue, _visitPriceValue;
        TMP_Text _typesValue, _ratingValue, _joinHint, _tableHint, _admitValue, _suppliesValue, _autoLabel;
        Image _autoImage, _autoPriceImage;
        TMP_Text _autoPriceLabel;
        RectTransform _dayFill, _buildFill, _memberHappyFill, _visitorHappyFill;
        Image _memberHappyImage, _visitorHappyImage;
        GameObject _panel, _buildBar, _hallMenu;
        TMP_Text _hallBtnLabel;

        Button _upgradeBtn;
        Image[] _speedImages;
        float _toastUntil;
        float _toastClock;
        Canvas _toastCanvas;

        /// <summary>
        /// KI-174: the messages' own clock. On a phone <see cref="Time.unscaledTime"/> jumps by the whole time spent in another
        /// app, and a message raised on the way back was over before its first frame. KI-239: it stands still while messages wait.
        /// </summary>
        internal static float ToastTick(float clock, float frameSeconds, bool waits = false) => waits ? clock : clock + Mathf.Clamp(frameSeconds, 0f, 0.1f);

        // ECO-005: a bank message stays its full time; other messages meanwhile go on a line below it.
        string _bankToast;
        float _bankToastUntil;
        readonly System.Collections.Generic.List<string> _soldClubs = new System.Collections.Generic.List<string>();
        int _soldFrame = -1;
        Image _toastBg; // UI-003: the toast frame behind the message
        GameObject _settings;
        Image[] _soundImages, _musicImages;
        Image[] _qualityImages, _fpsImages;
        TMP_Text _qualityHint, _tipsLabel, _buzzLabel, _picturesLabel;
        Image _buzzImage, _picturesImage;
        Image _tipsImage;
        OrbitCameraController _orbit;

        // CAM-002: walk mode (third person).
        WalkModeController _walk;
        readonly System.Collections.Generic.List<GameObject> _orbitButtons = new System.Collections.Generic.List<GameObject>();
        Image _walkIcon, _runImage, _stickBase, _stickKnob;
        GameObject _lookButton; // CHAR-009
        GameObject _runButton, _talkButton, _fixButton, _replaceButton, _coachButton, _callButton, _checkButton;
        GameObject _playButton; TMP_Text _playLabel; // TECH-006
        GameObject _alongButton, _trainButton; // PLAY-002
        TMP_Text _trainLabel;
        Trainee _trainShown;
        int _playLabelKey = -1; Person _playLabelWho; bool _playLabelTouch; // TECH-011b
        TMP_Text _talkLabel, _fixLabel, _replaceLabel, _coachLabel, _callLabel, _checkLabel;
        Person _talkShown;
        GameObject _acceptButton, _declineButton; TMP_Text _acceptLabel, _declineLabel; Person _askShown; bool _askNear, _askTouch; // TECH-015
        ActionCard _askCard, _personCard, _playCard, _itemCard, _placeCard; // UI-020
        HorizontalLayoutGroup[] _cardRows;
        TMP_Text _walkHint;
        float _walkHintUntil;
        RectTransform _hudRoot;
        const string FpsPrefKey = "trainoro.targetFps";

        // ------------------------------------------------------------------ Lifecycle

        /// <summary>Injected by <see cref="GameBootstrap"/> before Start.</summary>
        public void Bind(ClubSimulation simulation, SimulationClock clock, TrainingHallView defaultHall)
        {
            _sim = simulation;
            _clock = clock;
            if (hall == null || hall.State == null) hall = defaultHall;
        }

        void Start()
        {
            if (_sim == null || _clock == null)
            {
                Debug.LogError("[Trainoro] TrainingHallUI was not bound; add a GameBootstrap to the scene.", this);
                enabled = false;
                return;
            }

            EnsureEventSystem();
            _orbit = FindFirstObjectByType<OrbitCameraController>();
            if (_orbit != null)
            {
                _walk = _orbit.GetComponent<WalkModeController>();
                if (_walk == null) _walk = _orbit.gameObject.AddComponent<WalkModeController>();
                _walk.Changed += OnWalkChanged;
                _walk.Message += Toast;
            }
            MaintenanceCrew.Notice += Toast; // MAINT-003: breakdowns
            ApplyTargetFps(PlayerPrefs.GetInt(FpsPrefKey, 30));
            gameObject.AddComponent<BatterySaver>().Bind(this, _walk);
            BuildUI();

            _sim.Ledger.MoneyChanged += OnMoneyChanged;
            _sim.Restored += Refresh;
            _sim.Club.Changed += MarkStale; _sim.Club.Emblem.Changed += MarkStale; _sim.Club.Kits.Changed += MarkStale; // CLUB-LOGO: also while paused
            _clock.SpeedChanged += RefreshSpeedButtons;
            if (build != null) build.StateChanged += OnBuildStateChanged;
            _sim.HallsChanged += OnHallsChanged;
            _sim.HallClosed += OnHallClosed;
            _sim.BankSpoke += OnBankSpoke;
            Watch(F);

            _panel.SetActive(openOnStart && F != null);
            RefreshSpeedButtons();
            Refresh();
        }

        void OnDestroy()
        {
            MaintenanceCrew.Notice -= Toast;
            if (_sim != null)
            {
                _sim.Ledger.MoneyChanged -= OnMoneyChanged;
                _sim.Restored -= Refresh;
                _sim.Club.Changed -= MarkStale; _sim.Club.Emblem.Changed -= MarkStale; _sim.Club.Kits.Changed -= MarkStale;
            }
            if (_clock != null) _clock.SpeedChanged -= RefreshSpeedButtons;
            if (build != null) build.StateChanged -= OnBuildStateChanged;
            if (_walk != null) { _walk.Changed -= OnWalkChanged; _walk.Message -= Toast; }
            if (_sim != null) { _sim.HallsChanged -= OnHallsChanged; _sim.HallClosed -= OnHallClosed; _sim.BankSpoke -= OnBankSpoke; }
            Watch(null);
        }

        void Update()
        {
            if (_sim == null) return; // KI-064: scripts reloaded during Play Mode
            HideForGame();
            FitPanel(); // KI-114
            _day.text = $"Day {_sim.Day}";
            SetFill(_dayFill, _clock.DayProgress);

            var f = F;
            if (f != null && f.IsUpgrading && f.Next != null)
            {
                float total = Mathf.Max(1, f.Next.constructionDays);
                SetFill(_buildFill, (total - f.UpgradeDaysLeft + _clock.DayProgress) / total);
            }

            bool waits = WardrobeUI.IsOpen; // KI-239: a message lay over the clothes window and your figure; it comes when you are done
            _toastClock = ToastTick(_toastClock, Time.unscaledDeltaTime, waits);
            if (_toastCanvas.enabled == waits) _toastCanvas.enabled = !waits;
            if (_toast.enabled)
            {
                float a = Mathf.Clamp01(_toastUntil - _toastClock);
                _toastBg.rectTransform.anchoredPosition = new Vector2(0f, ClubUI.MessageY(-240f, ClubUI.BarsBottom)); // KI-175
                var c = _toast.color; c.a = a; _toast.color = c;
                var bc = _toastBg.color; bc.a = 0.92f * a; _toastBg.color = bc;
                if (a <= 0f) { _toast.enabled = false; _toastBg.enabled = false; }
            }

            HandleInput();
            RefreshWalkHud();
        }

        /// <summary>KI-142: a day change reports about 30 changes (each booking, hall and staff step). Drawing the texts for
        /// every one cost 100 ms on the phone, so changes only mark them and they are drawn once: this frame, or the
        /// next one after a day change.</summary>
        void MarkStale() => _stale = true;
        bool _stale;

        void LateUpdate()
        {
            if (!_stale || Time.frameCount == GameBootstrap.DayFrame) return;
            Refresh();
        }

        // UI-015: what the tutorial has to know about the screen.
        public bool SettingsOpen => _settings != null && _settings.activeSelf;
        public bool ClubOpen => club != null && club.IsOpen;
        public bool ShopOpen => _shopUi != null && _shopUi.ShopOpen;
        public bool PlaceReady => _shopUi != null && _shopUi.PlaceReady;
        public void ShowHallView() { if (_orbit != null) _orbit.GoHome(); }
        /// <summary>A window the tutorial has nothing to say about (SETTINGS, the map, kits, wardrobe, coaching).</summary>
        public bool OtherWindowOpen => (_settings != null && _settings.activeSelf) || (region != null && region.IsOpen) || KitDesignerUI.IsOpen || EmblemDesignerUI.IsOpen || WardrobeUI.IsOpen || CoachingUI.IsOpen || ComputerUI.IsOpen || LiveMatchUI.IsOpen || StoryUI.IsOpen || HallLookUI.IsOpen || ShopStepUI.IsOpen || SceneUI.IsOpen || NewspaperUI.IsOpen;

        /// <summary>PERF-004: the game stands still, or a window to read or choose in lies over the hall.</summary>
        public bool Paused => _clock != null && _clock.IsPaused;
        public bool WindowToRead => ClubOpen || ShopOpen || OtherWindowOpen || LicencesUI.IsOpen;

        bool _windowWasOver;
        BuildUI _shopUi;

        public bool WindowOver()
        {
            if (_shopUi == null && build != null) _shopUi = FindAnyObjectByType<BuildUI>();
            return (club != null && club.IsOpen) || (region != null && region.IsOpen) || (_shopUi != null && _shopUi.ShopOpen)
                || KitDesignerUI.IsOpen || EmblemDesignerUI.IsOpen || WardrobeUI.IsOpen || CoachingUI.IsOpen || ComputerUI.IsOpen || RoomsUI.AnyOpen;
        }

        void HandleInput()
        {
            if (LicencesUI.IsOpen || LicencesUI.ClosedFrame == Time.frameCount) return; // its Esc is its own
            if (HallLookUI.IsOpen || HallLookUI.ClosedFrame == Time.frameCount) return;
            if (EmblemDesignerUI.IsOpen || EmblemDesignerUI.ClosedFrame == Time.frameCount) return; // CLUB-LOGO
            if (SceneUI.IsOpen || SceneUI.ClosedFrame == Time.frameCount || NewspaperUI.IsOpen || NewspaperUI.ClosedFrame == Time.frameCount) return; // UI-018
            if (ShopStepUI.IsOpen || ShopStepUI.ClosedFrame == Time.frameCount) return;
            if (StoryUI.IsOpen || StoryUI.ClosedFrame == Time.frameCount) return;
            if (ComputerUI.IsOpen || ComputerUI.ClosedFrame == Time.frameCount) return; // HR-001
            if (LiveMatchUI.IsOpen || LiveMatchUI.ClosedFrame == Time.frameCount) return; // MATCH-005: it also holds the clock
            var kb = Keyboard.current;
            // KI-159: a window on top takes Esc / the phone's back button for itself (it may close before or after this runs).
            bool over = WindowOver(), taken = over || _windowWasOver;
            _windowWasOver = over;
            if (kb != null)
            {
                if (kb.escapeKey.wasPressedThisFrame && _settings != null && _settings.activeSelf) { _settings.SetActive(false); return; }
                if (kb.escapeKey.wasPressedThisFrame && !taken && (build == null || !build.IsActive)) _panel.SetActive(false);
                // KI-103: Space also hits your serve (TECH-006) and continues a question (TECH-005): no pause then.
                bool spaceTaken = CoachingUI.IsOpen || CoachingUI.ClosedFrame == Time.frameCount || (ClubLifeDirector.Instance != null && ClubLifeDirector.Instance.ManagerPlaying);
                if (kb.spaceKey.wasPressedThisFrame && !IsTyping() && !spaceTaken) _clock.SetSpeed(_clock.IsPaused ? 1f : 0f);
            }

            if (build != null && build.IsActive) return;
            if (RoomsUI.AnyOpen) return;
            if (club != null && club.IsOpen) return;
            if (region != null && region.IsOpen) return;
            if (_settings != null && _settings.activeSelf) return;

            var mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
            if (_hallMenu != null) _hallMenu.SetActive(false);
            if (life != null && life.PersonAt(mouse.position.ReadValue()) != null) return; // the person card handles it
            // KI-077: tapping the world used to open the hall panel (annoying while looking around); it opens only from
            // its button now. A tap away from it still closes it.
            _panel.SetActive(false);
        }

        void Watch(FacilityState f)
        {
            if (_watched != null) { _watched.Changed -= MarkStale; _watched.LevelCompleted -= OnLevelCompleted; }
            _watched = f;
            if (_watched != null) { _watched.Changed += MarkStale; _watched.LevelCompleted += OnLevelCompleted; }
        }

        // ------------------------------------------------------------------ Halls (LOC-001)

        /// <summary>LOC-001: the stage now shows another hall (maybe in another site scene).</summary>
        public void OnHallShown(TrainingHallView view, FacilityState f)
        {
            hall = view;
            Watch(F);
            Refresh();
            if (!GameBootstrap.Visiting) Toast($"Now showing {f.DisplayName}");
        }

        void OnHallsChanged()
        {
            if (_hallMenu != null && _hallMenu.activeSelf) BuildHallMenu();
            Refresh();
        }

        void OnHallClosed(string name)
        {
            ClubAudio.Ui(Sfx.UiError);
            Toast($"{name} has closed (notice ended); its equipment was sold");
        }

        /// <summary>ECO-004: money warnings and what the bank did.</summary>
        void OnBankSpoke(BankNews news, int days, string club)
        {
            string which = _sim.Facilities.Count > 1 ? "a club of yours" : "your club";
            string inDays = days == 1 ? "tomorrow" : $"in {days} days";
            _bankToast = null; // a newer bank message replaces the old one
            switch (news)
            {
                case BankNews.LowMoney: Toast(days < 1 ? "Money is running out today. Let staff go or sell something." : $"Low money: it lasts about {days} more day{(days == 1 ? "" : "s")}. Let staff go or sell something."); break;
                case BankNews.InDebt: Toast($"In debt: the bank sells {which} {inDays} unless the debt shrinks."); break;
                case BankNews.DaysLeft: Toast($"Still in debt: the bank sells {which} {inDays}."); break;
                case BankNews.Sold:
                    if (_soldFrame != Time.frameCount) _soldClubs.Clear(); // several sold at once: one message
                    _soldFrame = Time.frameCount;
                    _soldClubs.Add(club);
                    Toast($"The bank sold {JoinNames(_soldClubs)} to pay your debt.");
                    break;
                case BankNews.OutOfDebt: Toast("You are out of debt."); break;
            }
            _bankToast = _toast != null ? _toast.text : null;
            _toastUntil = _bankToastUntil = _toastClock + 7f; // longer than usual: important
            ClubAudio.Ui(news == BankNews.OutOfDebt ? Sfx.UiGoal : Sfx.UiError);
        }

        /// <summary>The top-bar hall button: one hall → hall panel; several → pick the hall to show.</summary>
        /// <summary>
        /// Your match is on (phone test: EDIT HALL called it off): SHOP, EDIT HALL, REGION, CLUB and the hall switcher wait
        /// until you STOP. True (with a toast) when blocked.
        /// </summary>
        public static bool BlockedByYourGame(bool visitOk = false)
        {
            if (GameBootstrap.Visiting && !visitOk) // REGION-001: a visited club is only looked at
            {
                var ui = FindFirstObjectByType<TrainingHallUI>();
                if (ui != null) ui.Toast("You're visiting another club: press LEAVE first.");
                return true;
            }
            var d = ClubLifeDirector.Instance;
            if (d == null || !d.ManagerPlaying) return false;
            var hud = FindFirstObjectByType<TrainingHallUI>();
            if (hud != null) hud.Toast("You're playing: press STOP to leave the game first.");
            return true;
        }

        GameObject _regionButton, _clubButton, _hallButton;
        bool _hiddenForGame, _clubHidden;

        /// <summary>Hides the top-bar buttons that would leave the hall view while your game is on.</summary>
        void HideForGame()
        {
            var d = ClubLifeDirector.Instance;
            bool game = d != null && d.ManagerPlaying, playing = game || GameBootstrap.Visiting;
            if (playing == _hiddenForGame && game == _clubHidden) return;
            _hiddenForGame = playing; _clubHidden = game;
            foreach (var b in new[] { _regionButton, _hallButton }) if (b != null) b.SetActive(!playing);
            if (_clubButton != null) _clubButton.SetActive(!game); // UI-014: CLUB shows a visited club too
            if (playing && _hallMenu != null) _hallMenu.SetActive(false);
            if (playing) HidePanel();
        }

        void OnHallButton()
        {
            if (BlockedByYourGame()) return;
            if (build != null && build.IsActive) build.SetActive(false);
            if (club != null) club.Close();
            if (_sim.Facilities.Count > 1 && !_hallMenu.activeSelf)
            {
                _panel.SetActive(false);
                BuildHallMenu();
                _hallMenu.SetActive(true);
                return;
            }
            _hallMenu.SetActive(false);
            _panel.SetActive(!_panel.activeSelf);
            Refresh();
        }

        string MenuArrow() => _hallBtnLabel.font != null && _hallBtnLabel.font.HasCharacter('\u25BC') ? "  \u25BC" : "  +";

        /// <summary>The hall button: a long name ("Crown Bay Table Tennis Palace") takes two smaller lines instead of being cut.</summary>
        void ShowHallName(string text)
        {
            bool two = text.Length > TwoLineName;
            if (two) text = text.Replace("  ", "\u00A0"); // the arrow stays with the last word
            if (_hallBtnLabel.text == text) return;
            _hallBtnLabel.textWrappingMode = two ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            _hallBtnLabel.fontSizeMax = two ? 16f : 20f;
            _hallBtnLabel.fontSizeMin = 12f;
            _hallBtnLabel.text = text;
        }

        const int TwoLineName = 18;

        void BuildHallMenu()
        {
            for (int i = _hallMenu.transform.childCount - 1; i >= 0; i--) Destroy(_hallMenu.transform.GetChild(i).gameObject);
            foreach (var f in _sim.Facilities)
            {
                var hallState = f;
                var l = _sim.Locality(f.LocalityId);
                string where = l != null ? l.displayName : "";
                bool shown = f == F;
                var b = Btn("Hall_" + f.Id, _hallMenu.transform,
                    $"<b>{f.DisplayName}</b>{(shown ? "  (shown)" : "")}\n<size=15>{where}  ·  {f.Members} members  ·  {f.Tables} tables</size>",
                    19, shown ? Accent : ButtonDark, () =>
                    {
                        _hallMenu.SetActive(false);
                        if (hallState != F) showHall?.Invoke(hallState);
                        _panel.SetActive(true);
                        Refresh();
                    }, out var label);
                label.alignment = TextAlignmentOptions.Left;
                label.margin = new Vector4(14, 0, 8, 0);
                Size(b.gameObject, 420, 64);
            }
        }

        // ------------------------------------------------------------------ Events

        void OnMoneyChanged(int balance, int delta, string reason) => MarkStale();

        /// <summary>"A", "A and B", "A, B and C".</summary>
        public static string JoinNames(System.Collections.Generic.IReadOnlyList<string> names)
        {
            string s = "";
            for (int i = 0; i < names.Count; i++) s += (i == 0 ? "" : i == names.Count - 1 ? " and " : ", ") + names[i];
            return s;
        }

        /// <summary>A daily cost, short enough for three on one row of the hall panel: $0, -$1,043, -$12.3k.</summary>
        public static string CostText(int cost) => cost == 0 ? "$0"
            : Math.Abs(cost) < 10000 ? $"{(cost > 0 ? "-" : "+")}${Math.Abs(cost):N0}"
            : (cost > 0 ? "-" : "+") + "$" + (Math.Abs(cost) / 1000f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "k";

        /// <summary>KI-085: the top bar's balance: exact up to $9,999,999, then "$12.35M" / "$123.4M" / "$1.2B" so it stays on one line.</summary>
        public static string MoneyText(long money)
        {
            long a = System.Math.Abs(money);
            string sign = money < 0 ? "-" : "";
            if (a < 10_000_000L) return $"{sign}${a:N0}";
            if (a < 100_000_000L) return $"{sign}${a / 1_000_000d:0.##}M";
            if (a < 1_000_000_000L) return $"{sign}${a / 1_000_000d:0.#}M";
            return $"{sign}${a / 1_000_000_000d:0.##}B";
        }

        void OnBuildStateChanged()
        {
            if (build.IsActive) _panel.SetActive(false);
        }

        /// <summary>Shows a short message under the top bar.</summary>
        public void Toast(string message) => Toast(message, 3.5f);

        void Toast(string message, float seconds)
        {
            if (_toast == null) return;
            bool bank = _bankToast != null && _toastClock < _bankToastUntil;
            if (bank) message = $"{_bankToast}\n{message}";
            _toast.text = message;
            _toast.enabled = true;
            // UI-003: the frame fits the message (1–2 lines, at most 1150 wide: clear of the hall panel on a phone).
            float w = Mathf.Clamp(_toast.GetPreferredValues(Loc.T(message)).x + 48f, 280f, 1150f);
            float h = _toast.GetPreferredValues(Loc.T(message), w - 48f, 0f).y + 22f;
            _toastBg.rectTransform.sizeDelta = new Vector2(w, Mathf.Max(60f, h));
            _toastBg.enabled = true;
            _toastUntil = Mathf.Max(_toastClock + seconds, bank ? _bankToastUntil : 0f);
        }

        void OnLevelCompleted(int level)
        {
            ClubAudio.Ui(Sfx.UiGoal);
            Toast($"{F.DisplayName} upgraded to {F.Current.title}!");
        }

        void OnUpgradeClicked()
        {
            if (F == null) return;
            var next = F.Next;
            var stage = PaysByStage ? F.NextUpgradeStage : null; // ECO-007
            if (stage != null ? !F.TryPayUpgradeStage(_sim.Ledger) : !F.TryUpgrade(_sim.Ledger)) { ClubAudio.Ui(Sfx.UiError); return; }
            ClubAudio.Ui(Sfx.UiConfirm);
            if (next != null && F.IsUpgrading) Toast($"Construction started: {next.title} ({next.constructionDays} days)");
            else if (stage != null) Toast($"{stage.title} paid: {stage.BenefitText}.");
        }

        /// <summary>ECO-007: with money for all that is left the button starts the upgrade as before; otherwise it pays the next stage.</summary>
        bool PaysByStage => F.NextUpgradeStage != null && !_sim.MoneyAdvice.CanPayAll(F); // ECO-010: and five days of costs stay

        // ------------------------------------------------------------------ Refresh

        void Refresh()
        {
            _stale = false;
            long t = DayCost.Begin();
            RefreshNow();
            DayCost.End("hallUI", t);
        }

        void RefreshNow()
        {
            if (_money == null) return;
            if (_brand.text != _sim.Club.Name) _brand.text = _sim.Club.Name;
            _brandLogo.texture = EmblemArt.Get(_sim.Club.Emblem.Design, true); // CLUB-LOGO

            int money = _sim.Ledger.Money;
            _money.text = MoneyText(money);
            _money.color = money < 0 ? Negative : Gold;

            float rep = _sim.Club.Reputation;
            _rep.text = $"Rep <b>{rep:0}</b> <size=16>{Club.ReputationTitle(rep)}</size>";

            if (F == null) { _net.text = ""; return; }
            if (_hallBtnLabel != null) ShowHallName(_sim.Facilities.Count > 1 ? F.DisplayName + MenuArrow() : F.DisplayName);

            var cur = F.Current;
            var run = _sim.RunningDayOf(F); // KI-147: this hall's own wages and head office share
            int net = run.Net, clubNet = _sim.RunningNet; // top bar: the whole club
            _net.text = $"{(clubNet >= 0 ? "+" : "-")}${Mathf.Abs(clubNet):N0} / day";
            int bank = _sim.BankDaysLeft, low = _sim.LowMoneyDays(clubNet); // ECO-004
            if (bank > 0) _net.text += $"\n<size=16><color=#{Hex(Negative)}>bank sells in {bank} day{(bank == 1 ? "" : "s")}</color></size>";
            else if (low >= 0) _net.text += $"\n<size=16><color=#{Hex(Warning)}>money for {low} day{(low == 1 ? "" : "s")}</color></size>";
            _net.color = clubNet >= 0 ? Positive : Negative;

            _title.text = F.DisplayName;
            var loc = _sim.Locality(F.LocalityId);
            _subtitle.text = $"Level {F.Level}/{F.Definition.MaxLevel}  ·  {cur.title}  ·  <size=16>{F.Tables} tables" +
                             (_sim.Facilities.Count > 1 && loc != null ? $"  ·  {loc.displayName}" : "") + "</size>";
            _desc.text = cur.description;

            _statLabels.text = "Members · optimal\nVisitors · joined / left\nIncome per day\nUpkeep · wages · other\nNet per day";
            // LOC-001: a small locality caps the members ("area full").
            string area = F.PotentialMembers < 100000 && F.Members >= F.PotentialMembers
                ? $"  <color=#{Hex(Warning)}>area full</color>" : "";
            string waiting = area + (F.Overflow > 0 ? $"  <color=#{Hex(F.Overflow > F.WaitingPlaces ? Negative : Warning)}>{F.Overflow} wait</color>" : "");
            _statValues.text =
                $"{F.Members} · {F.OptimalMembers}{waiting}\n" +
                $"{F.LastDayVisitors} · <color=#{Hex(Positive)}>+{F.LastDayJoined}</color> / <color=#{Hex(F.LastDayLeft > 0 ? Negative : Muted)}>-{F.LastDayLeft}</color>\n" +
                $"${run.Income:N0}\n" +
                $"{CostText(run.Upkeep)} · {CostText(run.Wages)} · {CostText(run.Other)}\n" +
                $"<color=#{Hex(net >= 0 ? Positive : Negative)}>{(net >= 0 ? "+" : "-")}${Mathf.Abs(net):N0}</color>";

            RefreshHappiness();

            if (F.IsMaxLevel)
            {
                _nextTitle.text = "MAX LEVEL";
                _nextBody.text = "This hall is fully upgraded.";
                _nextItems.SetActive(false);
                _upgradeBtn.interactable = false;
                _upgradeLabel.text = "Fully upgraded";
                _buildBar.SetActive(false);
                return;
            }

            var nx = F.Next;
            _nextTitle.text = F.IsUpgrading ? $"UNDER CONSTRUCTION: {nx.title}" : $"NEXT: {nx.title}";
            _nextBody.text =
                $"Members / table {cur.membersPerTable} → {nx.membersPerTable}    Fair fee ${cur.feePerMemberPerDay} → ${nx.feePerMemberPerDay}\n" +
                $"Upkeep ${F.UpkeepFor(cur)} → ${F.UpkeepFor(nx)}    Quality ×{cur.trainingQuality:0.00} → ×{nx.trainingQuality:0.00}\n" +
                $"Construction time: {nx.constructionDays} day{(nx.constructionDays == 1 ? "" : "s")}" + StagesText();

            RefreshNextItems(F.Level + 1);
            bool byStage = PaysByStage;
            bool can = F.CanUpgrade(_sim.Ledger, out string reason);
            if (byStage) can = F.CanPayUpgradeStage(_sim.Ledger, out reason);
            string price = byStage ? $"PAY STAGE {F.UpgradeStagesPaid + 1}  ${F.NextStagePrice:N0}" : $"Upgrade   ${F.UpgradeLeftToPay:N0}";
            _upgradeBtn.interactable = can;
            _upgradeLabel.text = F.IsUpgrading
                ? $"Building… {F.UpgradeDaysLeft} day{(F.UpgradeDaysLeft == 1 ? "" : "s")} left"
                : can ? price
                      : $"{price}   <size=16>({reason})</size>";
            _buildBar.SetActive(F.IsUpgrading);
        }

        /// <summary>ECO-007: the payments of a dear upgrade, the paid ones marked, the next one in gold.</summary>
        string StagesText()
        {
            if (F.UpgradeStageCount == 0 || F.IsUpgrading) return "";
            var sb = new System.Text.StringBuilder($"\nPaid in {F.UpgradeStageCount} stages. Each one helps this club at once and for good.");
            for (int i = 0; i < F.UpgradeStageCount; i++)
            {
                var s = F.Next.stages[i];
                bool last = i == F.UpgradeStageCount - 1;
                int price = last ? F.Next.upgradeCost - PriceOfFirst(i) : s.price;
                string line = $"{i + 1}. {s.title}, ${price:N0}: {(last ? "the work starts" : s.BenefitText)}";
                var col = i < F.UpgradeStagesPaid ? Positive : i == F.UpgradeStagesPaid ? Gold : Muted;
                sb.Append($"\n<color=#{Hex(col)}>{line}</color>");
                if (i < F.UpgradeStagesPaid) sb.Append(" (paid)");
            }
            return sb.ToString();
        }

        int PriceOfFirst(int n) { int sum = 0; for (int i = 0; i < n; i++) sum += F.Next.stages[i].price; return sum; }

        // SHOP-001: pictures of what the next level opens in the shop.
        const int NextPictures = 7;
        GameObject _nextItems;
        TMP_Text _nextItemsText;
        readonly Image[] _nextPics = new Image[NextPictures];
        int _nextItemsFor = -1;

        void BuildNextItems(Transform parent)
        {
            var box = NewRect("NextItems", parent);
            _nextItems = box.gameObject;
            var v = _nextItems.AddComponent<VerticalLayoutGroup>();
            v.spacing = 4; v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            _nextItemsText = Txt("Text", box, 18, TextAnchor.MiddleLeft, FontStyle.Bold, Gold);
            var row = Row("Pictures", box, 6);
            for (int i = 0; i < NextPictures; i++)
            {
                var bg = Skin(Img("Item" + i, row.transform, new Color(0.3f, 0.55f, 0.95f)), "card", 0.6f);
                bg.raycastTarget = false;
                Size(bg.gameObject, 62, 54);
                var pic = _nextPics[i] = Img("Icon", bg.transform, Color.white);
                pic.preserveAspect = true; pic.raycastTarget = false;
                pic.rectTransform.anchorMin = Vector2.zero; pic.rectTransform.anchorMax = Vector2.one;
                pic.rectTransform.offsetMin = new Vector2(4, 4); pic.rectTransform.offsetMax = new Vector2(-4, -4);
            }
        }

        void RefreshNextItems(int step)
        {
            bool on = step > _sim.ShopStep;
            if (_nextItems.activeSelf != on) _nextItems.SetActive(on);
            if (!on || _nextItemsFor == step) return;
            _nextItemsFor = step;
            var list = ShopEntry.All(FindAnyObjectByType<GameBootstrap>()?.catalog, F.RoomRules).FindAll(e => e.step == step);
            _nextItemsText.text = $"Unlocks {list.Count} things in the shop";
            var pics = list.FindAll(e => e.icon != null);
            for (int i = 0; i < NextPictures; i++)
            {
                bool has = i < pics.Count;
                _nextPics[i].transform.parent.gameObject.SetActive(has);
                if (has) _nextPics[i].sprite = pics[i].icon;
            }
        }

        ScrollRect _bodyScroll;
        /// <summary>SHOP-001: the panel's end with the upgrade (from a locked shop card).</summary>
        public void ScrollToUpgrade()
        {
            if (_bodyScroll == null) return;
            Canvas.ForceUpdateCanvases();
            _bodyScroll.verticalNormalizedPosition = 0f;
        }

        void RefreshHappiness()
        {
            var b = F.EvaluateHappiness();
            SetHappiness(_memberHappyFill, _memberHappyImage, _memberHappyValue, F.AverageMemberHappiness, F.AverageMemberTarget(b));
            _typesValue.text = TypesLine(F);
            RefreshRating();
            SetHappiness(_visitorHappyFill, _visitorHappyImage, _visitorHappyValue, F.VisitorHappiness, b.visitorTarget);

            string spaceTip = b.mediumTables + b.smallTables == 0
                ? "all tables optimal"
                : $"{(b.mediumTables > 0 ? $"{b.mediumTables} medium" : "")}{(b.mediumTables > 0 && b.smallTables > 0 ? ", " : "")}{(b.smallTables > 0 ? $"{b.smallTables} small" : "")} space";
            if (b.noSpaceTables > 0) spaceTip = $"{b.noSpaceTables} table{(b.noSpaceTables == 1 ? "" : "s")} without space"; // KI-226: nobody plays there
            string sepTip = $"courts {b.separatorCoverage * 100f:0}% enclosed";
            string comfortTip = b.comfort >= 99.5f ? "well equipped" : F.Unlocked("ball_basket") ? "add benches / ball baskets" : F.Unlocked("bench") ? "add benches" : "benches: hall level 2";
            _factorLabels.text = "Space\nSeparators\nComfort\nMember fee value\nVisit price value\nCoaching (members)\nCourt time (waiting)"
                                 + (b.hasRooms ? "\nChanging room\nCafé\nShowers" : "")
                                 + (b.ItemsBonus > 0.05f ? "\nClub items" : "")
                                 + (b.managerBonus > 0.05f ? "\nManager" : "");
            _factorValues.text =
                $"{Score(b.space)}  <size=16>{spaceTip}</size>\n" +
                $"{Score(b.separators)}  <size=16>{sepTip}</size>\n" +
                $"{Score(b.comfort)}  <size=16>{comfortTip}</size>\n" +
                $"{Score(b.memberValue)}  <size=16>{PriceTip(F.MemberFee, b.fairMemberFee)}</size>\n" +
                $"{Score(b.visitorValue)}  <size=16>{PriceTip(F.VisitPrice, b.fairVisitPrice)}</size>\n" +
                (b.coaching > 0.05f ? $"<color=#{Hex(Positive)}>+{b.coaching:0}</color>  <size=16>club coaches</size>" : $"<color=#{Hex(Muted)}>+0</color>  <size=16>hire a club coach (CLUB)</size>") + "\n" +
                (b.overflow == 0 ? $"{Score(100f)}  <size=16>nobody waits</size>"
                                 : $"{Score(b.courtTime)}  <size=16>{b.overflow} wait · {b.waitingPlaces} places</size>") +
                (!b.hasRooms ? "" : !b.hasChangingRoom ? $"\n{Score(b.changing)}  <size=16>{(HasRoom(RoomType.Changing) ? "closed (EDIT HALL → ROOMS)" : "build one (EDIT HALL → ROOMS)")}</size>"
                                  : $"\n{Score(b.changing)}  <size=16>{b.lockers} lockers · {b.lockersNeeded} needed</size>")
                + (!b.hasRooms ? "" : (b.hasCafe ? $"\n<color=#{Hex(Positive)}>+{b.cafeBonus:0}</color>  <size=16>café open</size>"
                                                 : $"\n<color=#{Hex(Muted)}>+0</color>  <size=16>{(HasRoom(RoomType.Cafe) ? "closed (EDIT HALL → ROOMS)" : F.Unlocked(RoomType.Cafe) ? "build one (EDIT HALL → ROOMS)" : "from hall level 2")}</size>")
                                   + (b.showerBonus > 0.05f ? $"\n<color=#{Hex(Positive)}>+{b.showerBonus:0.#}</color>  <size=16>{b.showers} showers · {b.showersNeeded} wanted</size>"
                                                            : $"\n<color=#{Hex(Muted)}>+0</color>  <size=16>{(HasRoom(RoomType.Showers) ? "closed (EDIT HALL → ROOMS)" : F.Unlocked("room.shower") ? "in a shower room (ROOMS)" : "from hall level 2")}</size>"))
                + (b.ItemsBonus > 0.05f ? $"\n<color=#{Hex(Positive)}>+{b.ItemsBonus:0.#}</color>  <size=14>{ItemsTip(b)}</size>" : "")
                + (b.managerBonus > 0.05f ? $"\n<color=#{Hex(Positive)}>+{b.managerBonus:0.#}</color>  <size=16>walk mode · fades</size>" : "");
            string crowd = F.AdmissionLimit > F.OptimalMembers ? $" <color=#{Hex(Warning)}>+{F.AdmissionLimit - F.OptimalMembers}</color>" : "";
            _admitValue.text = $"{F.AdmissionLimit}  <size=16><color=#{Hex(Muted)}>optimal {F.OptimalMembers}</color>{crowd}</size>";

            // MAINT-001: maintenance staff moved to CLUB → Staff (user, 2026-12-24).

            // SYS-003: balls and spare nets.
            var m = F.Definition.maintenance ?? new MaintenanceSettings();
            string ballColor = F.OutOfBalls ? Hex(Negative) : F.Balls < m.restockBelowBalls ? Hex(Warning) : "FFFFFF";
            string noNet = F.TablesWithoutNet > 0 ? $" <color=#{Hex(Negative)}>{F.TablesWithoutNet} no net</color>" : "";
            _suppliesValue.text = $"<color=#{ballColor}>{F.Balls}</color> balls · {F.Nets} nets  <size=15><color=#{Hex(Muted)}>~{F.BallsPerDay:0.#}/day</color>{noNet}</size>";
            _autoLabel.text = F.AutoRestock ? "AUTO-BUY ON" : "AUTO-BUY OFF";
            _autoImage.color = F.AutoRestock ? Accent : ButtonDark;

            _autoPriceLabel.text = F.AutoPrices ? "FAIR PRICES: AUTO" : "FAIR PRICES: OFF"; // ECO-002
            _autoPriceImage.color = F.AutoPrices ? Accent : ButtonDark;
            string repTip = F.Effects.priceMultiplier > 1.005f ? $" (rep +{(F.Effects.priceMultiplier - 1f) * 100f:0}%)" : "";
            _memberFeeValue.text = $"${F.MemberFee} / day  <size=16><color=#{Hex(Muted)}>fair ${b.fairMemberFee}{repTip}</color></size>";
            _visitPriceValue.text = $"${F.VisitPrice} / visit  <size=16><color=#{Hex(Muted)}>fair ${b.fairVisitPrice}</color></size>";
        }

        static string Score(float v) => $"<color=#{Hex(HappinessColor(v))}>{v:0}</color>";

        /// <summary>ROOM-007: "2 sofas · 1 cooler · TV".</summary>
        internal static string ItemsTip(HappinessBreakdown b)
        {
            var parts = new System.Collections.Generic.List<string>();
            if (b.loungeSofas > 0) parts.Add($"{b.loungeSofas} sofa{(b.loungeSofas == 1 ? "" : "s")}");
            if (b.waterCoolers > 0) parts.Add($"{b.waterCoolers} cooler{(b.waterCoolers == 1 ? "" : "s")}");
            if (b.cafeTv) parts.Add("TV");
            if (b.trophyBonus > 0f) parts.Add("trophies");
            if (b.championsBonus > 0f) parts.Add("champions wall"); // SHOP-001
            if (b.lookBonus > 0f) parts.Add("decoration");
            // UI-004, KI-173: three parts at most, or a full club's line runs over its label.
            if (parts.Count > 3) { int more = parts.Count - 2; parts.RemoveRange(2, more); parts.Add($"{more} other items"); }
            return string.Join(" · ", parts);
        }

        static string PriceTip(int price, int fair)
        {
            if (fair <= 0 || price == fair) return "fair price";
            float pct = (price - fair) * 100f / fair;
            return pct > 0 ? $"{pct:0}% above fair" : $"{-pct:0}% below fair";
        }

        static void SetHappiness(RectTransform fill, Image fillImage, TMP_Text value, float h, float target)
        {
            SetFill(fill, h / 100f);
            fillImage.color = HappinessColor(h);
            string arrow = target > h + 0.5f ? " ▲" : target < h - 0.5f ? " ▼" : "";
            value.text = $"{h:0}{arrow}";
            value.color = HappinessColor(h);
        }

        void ChangePrice(bool member, int delta)
        {
            if (F == null) return;
            if (member) F.SetMemberFee(F.MemberFee + delta);
            else F.SetVisitPrice(F.VisitPrice + delta);
        }

        void RefreshSpeedButtons()
        {
            if (_speedImages == null) return;
            float speed = _clock != null ? _clock.Speed : 1f;
            for (int i = 0; i < Speeds.Length; i++)
                _speedImages[i].color = Mathf.Approximately(speed, Speeds[i]) ? Accent : ButtonDark;
        }


        // ------------------------------------------------------------------ Build UI

        void BuildUI()
        {
            var canvas = CreateCanvas("TycoonCanvas", transform, 10);
            var root = SafeRoot(canvas);

            BuildTopBar(root);
            BuildPanel(root);

            _hudRoot = root;
            BuildWalkHud(root);
            BuildZoomButtons(root);
            BuildSettings(root);

            // UI-003: toasts on their own canvas, above the club / shop windows (they were hidden behind them).
            _toastCanvas = CreateCanvas("ToastCanvas", transform, 45);
            var toastRoot = SafeRoot(_toastCanvas);
            _toastBg = Skin(Img("ToastBg", toastRoot, new Color(0.05f, 0.105f, 0.27f, 0.95f)), "toast"); // UI-003
            _toastBg.raycastTarget = false;
            Place(_toastBg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -240), new Vector2(1000, 60)); // below the goal widget and the alert bar
            _toastBg.enabled = false;
            _toast = Txt("Toast", _toastBg.transform, 24, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white);
            var trt = _toast.rectTransform;
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = new Vector2(24, 0); trt.offsetMax = new Vector2(-24, 0);
            _toast.raycastTarget = false;
            _toast.enabled = false;
        }

        void BuildTopBar(Transform root)
        {
            var bar = Img("TopBar", root, PanelBg).rectTransform;
            bar.anchorMin = new Vector2(0, 1); bar.anchorMax = new Vector2(1, 1);
            bar.pivot = new Vector2(0.5f, 1); bar.sizeDelta = new Vector2(0, 60); bar.anchoredPosition = Vector2.zero;
            var line = Img("Line", bar, Accent); // UI-018
            line.raycastTarget = false; line.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            line.rectTransform.anchorMin = Vector2.zero; line.rectTransform.anchorMax = new Vector2(1f, 0f);
            line.rectTransform.offsetMin = new Vector2(0f, -4f); line.rectTransform.offsetMax = Vector2.zero;
            var h = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(24, 24, 8, 8); h.spacing = 16;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;

            // The club's own name: one line at 24 pt, long names wrap to two lines (down to 16 pt) instead of shrinking.
            _brandLogo = EmblemArt.Logo(bar, "BrandLogo", default);
            Size(_brandLogo.gameObject, 58, 58);
            _brand = Txt("Brand", bar, 24, TextAnchor.MiddleLeft, FontStyle.Bold, Accent);
            _brand.fontStyle |= FontStyles.UpperCase;
            _brand.textWrappingMode = TextWrappingModes.Normal;
            _brand.overflowMode = TextOverflowModes.Truncate;
            _brand.enableAutoSizing = true; _brand.fontSizeMin = 16; _brand.fontSizeMax = 24;
            _brand.lineSpacing = -20;
            Size(_brand.gameObject, 200, 48);

            IconIn(bar, "money", 28, Gold); // UI-003
            _money = Txt("Money", bar, 30, TextAnchor.MiddleLeft, FontStyle.Bold, Gold);
            // KI-085: always one line; big balances shrink a little to fit, from $10M they read "$12.35M".
            _money.textWrappingMode = TextWrappingModes.NoWrap;
            _money.overflowMode = TextOverflowModes.Overflow;
            _money.enableAutoSizing = true; _money.fontSizeMin = 20; _money.fontSizeMax = 30;
            Size(_money.gameObject, 200, 44);
            _net = Txt("Net", bar, 20, TextAnchor.MiddleLeft, FontStyle.Normal, Positive);
            _net.textWrappingMode = TextWrappingModes.NoWrap; // UI-016: the bar is tighter on squarer screens
            _net.overflowMode = TextOverflowModes.Overflow;
            _net.enableAutoSizing = true; _net.fontSizeMin = 14; _net.fontSizeMax = 20;
            Size(_net.gameObject, 160, 44);

            IconIn(bar, "calendar", 24, Color.white);
            _day = Txt("Day", bar, 22, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white);
            Size(_day.gameObject, 120, 44);
            _dayFill = ProgressBar("DayProgress", bar, 90, 10, Accent, out _);

            IconIn(bar, "reputation", 24, Gold);
            _rep = Txt("Reputation", bar, 20, TextAnchor.MiddleLeft, FontStyle.Normal, Gold);
            Size(_rep.gameObject, 190, 44); // "Rep 72 International" on one line

            var spacer = NewRect("Spacer", bar);
            spacer.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;

            _speedImages = new Image[Speeds.Length];
            for (int i = 0; i < Speeds.Length; i++)
            {
                float s = Speeds[i];
                var b = Btn($"Speed_{SpeedLabels[i]}", bar, SpeedLabels[i], 20, ButtonDark,
                    () => _clock.SetSpeed(s), out var speedLabel);
                if (IconOn(b, null, SpeedIcons[i], 26) != null) speedLabel.gameObject.SetActive(false); // UI-003: pause / play / fast / faster
                Size(b.gameObject, 56, 40);
                _speedImages[i] = b.GetComponent<Image>();
            }

            var settings = Btn("Settings", bar, "SETTINGS", 18, ButtonDark, ToggleSettings, out var settingsLabel);
            IconOn(settings, settingsLabel, "settings", 22);
            Size(settings.gameObject, 140, 40);

            var regionBtn = Btn("OpenRegion", bar, "REGION", 20, ButtonBlue, () =>
            {
                if (_hallMenu != null) _hallMenu.SetActive(false);
                if (region != null) region.Toggle();
            }, out var regionLabel);
            IconOn(regionBtn, regionLabel, "region", 22);
            Size(regionBtn.gameObject, 130, 40);
            _regionButton = regionBtn.gameObject;

            var clubBtn = Btn("OpenClub", bar, "CLUB", 20, ButtonBlue, () =>
            {
                if (_hallMenu != null) _hallMenu.SetActive(false);
                if (_settings != null) _settings.SetActive(false); // it showed through the window
                if (club != null) club.Toggle();
            }, out var clubLabel);
            IconOn(clubBtn, clubLabel, "club", 22);
            Size(clubBtn.gameObject, 112, 40);
            _clubButton = clubBtn.gameObject;

            // LOC-001: the shown hall's name; with several halls it opens the hall list.
            var hallBtn = Btn("OpenHall", bar, "Training Hall", 20, ButtonBlue, OnHallButton, out _hallBtnLabel);
            SingleLine(_hallBtnLabel);
            _hallBtnLabel.lineSpacing = -20f;
            IconOn(hallBtn, _hallBtnLabel, "hall", 24);
            Size(hallBtn.gameObject, 220, 40);
            _hallButton = hallBtn.gameObject;

            var menu = NewRect("HallMenu", root);
            Place(menu, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -68), new Vector2(420, 0));
            var mv = menu.gameObject.AddComponent<VerticalLayoutGroup>();
            mv.spacing = 6;
            mv.childControlWidth = mv.childControlHeight = true;
            mv.childForceExpandWidth = true; mv.childForceExpandHeight = false;
            menu.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            // Its own sorting layer: above the SHOP / EDIT HALL buttons (BuildUI canvas) and the club window.
            var menuCanvas = menu.gameObject.AddComponent<Canvas>();
            menuCanvas.overrideSorting = true;
            menuCanvas.sortingOrder = 45;
            menu.gameObject.AddComponent<GraphicRaycaster>();
            _hallMenu = menu.gameObject;
            _hallMenu.SetActive(false);
        }

        // ------------------------------------------------------------------ Zoom + frame rate

        void BuildZoomButtons(Transform root)
        {
            var col = NewRect("Zoom", root);
            // CAM-001: zoom, turn 45° either way, back to the hall's view. Between SHOP / UNDO (top right) and
            // EDIT HALL / ROOMS (bottom right).
            // CAM-002: the walk-mode switch on top (6 slots); while walking only it, RUN (touch) and LOOK (CHAR-009) show.
            Place(col, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-24, -15), new Vector2(76, 6 * 70 + 5 * 10));
            var v = col.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 10;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = false; v.childForceExpandHeight = false;
            v.childAlignment = TextAnchor.UpperCenter;
            var walkBtn = IconBtn("WalkMode", col, CameraIcons.Walker(), OnWalkButton);
            _walkIcon = walkBtn.transform.Find("Icon").GetComponent<Image>();
            walkBtn.GetComponent<Image>().color = ButtonBlue;
            Size(walkBtn.gameObject, 76, 70);
            void Orbit(Button b) { Size(b.gameObject, 76, 70); _orbitButtons.Add(b.gameObject); }
            Orbit(IconBtn("ZoomIn", col, Icon("zoom_in"), () => { if (_orbit != null) _orbit.ZoomBy(0.8f); }, "+"));
            Orbit(IconBtn("ZoomOut", col, Icon("zoom_out"), () => { if (_orbit != null) _orbit.ZoomBy(1.25f); }, "−"));
            // The arrow shows how the hall turns on screen: clockwise = the camera heading turns the other way.
            Orbit(IconBtn("TurnAnticlockwise", col, CameraIcons.Turn(false), () => { if (_orbit != null) _orbit.RotateBy(_orbit.rotateStep); }));
            Orbit(IconBtn("TurnClockwise", col, CameraIcons.Turn(true), () => { if (_orbit != null) _orbit.RotateBy(-_orbit.rotateStep); }));
            Orbit(IconBtn("Home", col, CameraIcons.Home(), () => { if (_orbit != null) _orbit.GoHome(); }));
            var run = Btn("Run", col, "RUN", 24, ButtonDark, () => { if (_walk != null) _walk.RunToggle = !_walk.RunToggle; }, out var runLbl);
            Round(run);
            if (IconOn(run, null, "run", 40) != null) runLbl.gameObject.SetActive(false); // UI-003
            Size(run.gameObject, 76, 70);
            _runImage = run.GetComponent<Image>();
            _runButton = run.gameObject;
            _runButton.SetActive(false);
            // CHAR-009: your own figure and clothes (walk mode only).
            var look = Btn("Look", col, "LOOK", 20, ButtonDark, WardrobeUI.Toggle, out _);
            Round(look);
            Size(look.gameObject, 76, 70);
            _lookButton = look.gameObject;
            _lookButton.SetActive(false);
        }

        // ------------------------------------------------------------------ Walk mode (CAM-002)

        void OnWalkButton()
        {
            if (_walk == null) return;
            var why = _walk.Toggle();
            if (why != null) Toast(why);
        }

        void OnWalkChanged(bool on)
        {
            _panel.SetActive(false);
            if (_walkIcon != null) _walkIcon.sprite = on ? CameraIcons.Overview() : CameraIcons.Walker();
            foreach (var b in _orbitButtons) b.SetActive(!on);
            if (_runButton != null) _runButton.SetActive(on && PointerInput.TouchMode);
            if (_walkHint != null)
            {
                _walkHint.text = !on ? "" : PointerInput.TouchMode
                    ? "Left thumb: walk  ·  drag: look round  ·  RUN  ·  top button: back to the club view"
                    : "WASD walk  ·  Shift run  ·  right mouse: look  ·  E talk  ·  L your look  ·  X check  ·  U use  ·  O computer  ·  P play  ·  F fix  ·  R replace  ·  G call staff  ·  C coach  ·  V club view";
                _walkHintUntil = on ? Time.unscaledTime + 7f : 0f;
            }
        }

        void BuildWalkHud(Transform root)
        {
            _stickBase = Img("WalkStick", root, new Color(1f, 1f, 1f, 0.18f));
            _stickBase.sprite = CameraIcons.Disc();
            _stickBase.raycastTarget = false;
            _stickKnob = Img("Knob", _stickBase.transform, new Color(1f, 1f, 1f, 0.75f));
            _stickKnob.sprite = CameraIcons.Disc();
            _stickKnob.raycastTarget = false;
            _stickBase.gameObject.SetActive(false);

            _walkHint = Txt("WalkHint", root, 22, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white);
            Place(_walkHint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 350), new Vector2(1300, 40)); // over the button cards
            _walkHint.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.8f);
            _walkHint.raycastTarget = false;
            _walkHint.text = "";

            // CAM-003 / CAM-004: what you can do with whatever is in reach. UI-020: one titled card per person, game, item or
            // place, always at the same spot: people and games in the lower row, items and places in the upper one.
            RectTransform CardRow(string rowName, float y)
            {
                var row = NewRect(rowName, root);
                Place(row, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, y), new Vector2(1500, 108));
                Line(row, 18);
                return row;
            }
            void Line(RectTransform rt, float spacing)
            {
                var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
                h.spacing = spacing;
                h.childAlignment = TextAnchor.MiddleCenter;
                h.childControlWidth = h.childControlHeight = true;
                h.childForceExpandWidth = h.childForceExpandHeight = false;
            }
            var people = CardRow("PeopleActions", 118);
            var things = CardRow("ThingActions", 236);
            _cardRows = new[] { people.GetComponent<HorizontalLayoutGroup>(), things.GetComponent<HorizontalLayoutGroup>() };
            ActionCard Card(string name, RectTransform row, string title)
            {
                var bg = Skin(Img(name, row, new Color(0.05f, 0.08f, 0.15f, 0.78f)), "panel_fill");
                bg.raycastTarget = false; // between the buttons you can still look round
                var v = bg.gameObject.AddComponent<VerticalLayoutGroup>();
                v.padding = new RectOffset(10, 10, 6, 8);
                v.spacing = 4;
                v.childAlignment = TextAnchor.UpperCenter;
                v.childControlWidth = v.childControlHeight = true;
                v.childForceExpandWidth = v.childForceExpandHeight = false;
                var t = Txt("Title", bg.transform, 21, TextAnchor.MiddleCenter, FontStyle.Bold, new Color(0.86f, 0.91f, 1f));
                t.textWrappingMode = TextWrappingModes.NoWrap; // the card grows with it: a name is never cut off
                t.raycastTarget = false;
                t.text = title;
                t.gameObject.AddComponent<LayoutElement>().minHeight = 26;
                var buttons = NewRect("Buttons", bg.transform);
                Line(buttons, 10);
                bg.gameObject.SetActive(false);
                return new ActionCard { root = bg.gameObject, buttons = buttons, title = t };
            }
            _askCard = Card("AskCard", people, "");
            _personCard = Card("PersonCard", people, "");
            _playCard = Card("PlayCard", people, PlayTitle);
            _itemCard = Card("ItemCard", things, "");
            _placeCard = Card("PlaceCard", things, "FOR YOU");
            GameObject Action(ActionCard card, string name, Color color, System.Action click, out TMP_Text label, string icon, float width)
            {
                var b = Btn(name, card.buttons, name.ToUpper(), 26, color, click, out label);
                IconOn(b, label, icon, 34); // UI-003
                Size(b.gameObject, width, 64);
                b.gameObject.SetActive(false);
                return b.gameObject;
            }
            var green = Positive * 0.8f + Color.black * 0.2f;
            // Their request. "Play": the tutorial's ring looks for that name, and yes is what starts the game.
            _acceptButton = Action(_askCard, "Play", green, () => { if (_walk != null && AskSettled) _walk.Accept(); }, out _acceptLabel, "play_tt", 310); // TECH-014
            _declineButton = Action(_askCard, "Decline", ButtonDark, () => { if (_walk != null && AskSettled) _walk.Decline(); }, out _declineLabel, "close", 240); // TECH-015
            _talkButton = Action(_personCard, "Talk", Accent, () => { if (_walk != null) _walk.Talk(); }, out _talkLabel, "talk", 230);
            _trainButton = Action(_personCard, "Train", ButtonBlue, () => { if (_walk != null) { Unpause(); _walk.Train(_walk.TrainTarget); } }, out _trainLabel, "star", 230); // PLAY-002
            _alongButton = Action(_playCard, "Walk there", green, () => { if (_walk != null) _walk.WalkAlong(); }, out var alongLabel, "walk", 260); // PLAY-002
            alongLabel.text = "WALK THERE";
            _playButton = Action(_playCard, "Play", ButtonBlue, () => { if (_walk != null) _walk.TogglePlay(); }, out _playLabel, "play_tt", 300); // TECH-006
            _coachButton = Action(_playCard, "Coach", green, () => { if (_walk != null) _walk.Coach(); }, out _coachLabel, "coach", 270);
            _checkButton = Action(_playCard, "Check", Orange, () => { if (_walk != null) _walk.Check(); }, out _checkLabel, "check", 310); // TECH-005
            _fixButton = Action(_itemCard, "Fix", ButtonBlue, () => { if (_walk != null) _walk.Fix(); }, out _fixLabel, "fix", 270);
            _callButton = Action(_itemCard, "Call staff", ButtonDark, () => { if (_walk != null) _walk.CallStaff(); }, out _callLabel, "call", 360); // MAINT-001
            _replaceButton = Action(_itemCard, "Replace", Orange, () => { if (_walk != null) _walk.Replace(); }, out _replaceLabel, "shop", 310); // MAINT-009
            _useButton = Action(_placeCard, "Use", ButtonBlue, () => { if (_walk != null) _walk.Use(); }, out _useLabel, "visitor", 440); // CAM-006
            _workButton = Action(_placeCard, "Work", Accent, () => { if (_walk != null) _walk.Work(); }, out _workLabel, "edit", 440); // HR-001
            _formBack = Skin(Img("FormBack", root, new Color(0.05f, 0.105f, 0.27f, 0.85f)), "toast"); // KI-218: readable on a light floor
            _formBack.raycastTarget = false; _formBack.enabled = false;
            _formLine = Txt("FormLine", root, 20, TextAnchor.MiddleCenter, FontStyle.Bold, Gold);
            Place(_formLine.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 84), new Vector2(1000, 30));
            _formLine.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.8f);
            _formLine.raycastTarget = false;
            _formLine.text = "";
        }

        /// <summary>KI-234: a tap meant for the button that stood here a moment ago is no answer to a request that has just come up.</summary>
        bool AskSettled => Time.unscaledTime - _askSince > 0.35f;
        float _askSince;

        const string PlayTitle = "PLAY AND COACH";

        /// <summary>UI-020: a titled group of buttons that belong together; shown while one of them is.</summary>
        sealed class ActionCard
        {
            public GameObject root;
            public RectTransform buttons;
            public TMP_Text title;

            public void Title(string text) { if (title.text != text) title.text = text; }

            public void Refresh(bool wait = false)
            {
                bool any = false;
                for (int i = 0; i < buttons.childCount && !any && !wait; i++) any = buttons.GetChild(i).gameObject.activeSelf;
                if (root.activeSelf != any) root.SetActive(any);
            }
        }

        void RefreshCards()
        {
            // KI-234: a request stands alone in the middle: a card coming or going beside it moved YES under the finger on NOT NOW.
            _askCard.Refresh();
            bool asked = _askCard.root.activeSelf;
            _personCard.Refresh(asked); _playCard.Refresh(asked);
            _itemCard.Refresh(); _placeCard.Refresh();
            foreach (var row in _cardRows) // very much at once: a little smaller rather than off the screen
            {
                var rt = (RectTransform)row.transform;
                float w = row.preferredWidth, room = Mathf.Min(1800f, ((RectTransform)rt.parent).rect.width - 120f), k = w > room ? room / w : 1f;
                if (!Mathf.Approximately(rt.sizeDelta.x, Mathf.Max(1500f, w))) rt.sizeDelta = new Vector2(Mathf.Max(1500f, w), rt.sizeDelta.y); // else the layout would squeeze the buttons
                if (!Mathf.Approximately(rt.localScale.x, k)) rt.localScale = new Vector3(k, k, 1f);
            }
        }

        // CAM-006: the club's services
        GameObject _useButton, _workButton;
        TMP_Text _useLabel, _formLine, _workLabel;
        Image _formBack;
        string _formShown = "";
        (bool at, bool touch)? _workShown;
        (ClubService service, int state, bool touch) _useShown;
        float _nextFormLine;

        /// <summary>KI-218: a finished room for this is there (whether it works or not).</summary>
        bool HasRoom(RoomType purpose)
        {
            foreach (var l in F.RoomLayouts) foreach (var r in l.Rooms) if (r.IsBuilt && r.Purpose == purpose) return true;
            return false;
        }

        string _shutText;
        FacilityState _shutOf;
        int _shutStamp = -1;
        RoomsView _shutRooms;

        /// <summary>KI-218: something put into a door shut rooms (or they are shut in a loaded club): said once.</summary>
        void WatchShut()
        {
            var f = F;
            if (f == null || GameBootstrap.Visiting || _toast == null || _toast.enabled || StartScreenUI.Instance != null && StartScreenUI.Instance.IsOpen || f == _shutOf && f.HallStamp == _shutStamp) return;
            string text = f.ShutText();
            if (text != null && (text != _shutText || f != _shutOf)) Toast(text, 8f);
            _shutOf = f; _shutStamp = f.HallStamp; _shutText = text;
        }

        /// <summary>KI-218: you stand in a room that doesn't work: why there is nothing to do in it.</summary>
        string ShutHere()
        {
            if (F == null || GameBootstrap.Visiting || _walk.Manager == null) return null;
            if (_shutRooms == null || _shutRooms.View != hall) _shutRooms = hall.GetComponent<RoomsView>();
            var room = _shutRooms != null ? _shutRooms.RoomAtWorld(_walk.Manager.transform.position) : null;
            if (room == null || !room.IsBuilt || !room.InUse) return null;
            var layout = F.LayoutOf(room.Id);
            var s = layout.Status(room);
            return s.Works || s.Problems.Count == 0 ? null : $"{layout.Title(room)} closed\n{s.Problems[0]}";
        }

        void RefreshUse(bool on, bool touch, WalkModeController.Job busy)
        {
            bool using_ = on && busy == WalkModeController.Job.Using;
            var service = using_ ? _walk.Using : on && busy == WalkModeController.Job.None && !CoachingUI.IsOpen ? _walk.UseTarget.service : ClubService.None;
            bool show = service != ClubService.None;
            if (_useButton != null && _useButton.activeSelf != show) _useButton.SetActive(show);
            var now = (service, !using_ ? -1 : _walk.UseDone ? 101 : Mathf.FloorToInt(_walk.JobProgress * 100f), touch);
            if (show && now != _useShown)
            {
                _useShown = now;
                _useLabel.text = !using_ ? ClubServices.Label(service) + (touch ? "" : " (U)")
                    : (touch ? "STOP" : "STOP (U)") + (_walk.UseDone ? "" : $"  ·  {now.Item2}%");
            }
            bool atWork = on && busy == WalkModeController.Job.Working; // HR-001
            bool work = !ComputerUI.IsOpen && (atWork || on && busy == WalkModeController.Job.None && !CoachingUI.IsOpen && _walk.WorkTarget.found);
            if (_workButton != null && _workButton.activeSelf != work) _workButton.SetActive(work);
            if (work && _workShown != (atWork, touch))
            {
                _workShown = (atWork, touch);
                _workLabel.text = atWork ? (touch ? "STOP" : "STOP (O)") : touch ? "WORK AT THE COMPUTER" : "WORK AT THE COMPUTER (O)";
            }
            if (_formLine == null || Time.unscaledTime < _nextFormLine) return;
            _nextFormLine = Time.unscaledTime + 0.5f;
            var desk = _sim?.Club.Desk;
            if (desk != null && desk.Waiting && F != null && !StoryUI.IsOpen && !ComputerUI.IsOpen && desk.FinishOpened(_sim, F, out float mood)) Toast(ComputerUI.DoneText(null, mood));
            _formLine.text = (on ? ShutHere() ?? (ClubLifeDirector.Instance != null ? ClubLifeDirector.Instance.FormLine : null) : null) ?? "";
            if (_formLine.text != _formShown)
            {
                _formShown = _formLine.text;
                string s = Loc.T(_formShown);
                float w = Mathf.Min(_formLine.GetPreferredValues(s).x, 860f) + 2f, h = _formLine.GetPreferredValues(s, w, 0f).y;
                Place(_formLine.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 84), new Vector2(w, h));
                Place(_formBack.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 76), new Vector2(w + 40f, h + 16f));
                _formBack.enabled = _formShown != "";
            }
            WatchShut();
        }

        // KI-156: the job buttons' texts are built only when what they show changes.
        (PlacedItem item, int value, bool touch) _fixShown, _replaceShown, _callShown, _itemShown;

        static bool NewLabel(ref (PlacedItem item, int value, bool touch) shown, (PlacedItem item, int value, bool touch) now)
        {
            if (shown.item == now.item && shown.value == now.value && shown.touch == now.touch) return false;
            shown = now;
            return true;
        }

        void RefreshWalkHud()
        {
            if (_walk == null || _stickBase == null) return;
            bool on = _walk.Active;
            if (_runImage != null) _runImage.color = _walk.RunToggle ? Accent : ButtonDark;
            if (_walkHint != null && _walkHint.text.Length > 0)
            {
                float a = Mathf.Clamp01(_walkHintUntil - Time.unscaledTime);
                _walkHint.alpha = a;
                if (a <= 0f) _walkHint.text = "";
            }
            bool touch = PointerInput.TouchMode;
            var busy = on ? _walk.Busy : WalkModeController.Job.None;
            // TECH-006: while you play, the play HUD has the buttons (STOP included).
            bool playing = on && _walk.Playing;
            bool lookOn = on && _walk.CanChangeLook && !CoachingUI.IsOpen; // CHAR-009
            if (_lookButton != null && _lookButton.activeSelf != lookOn) _lookButton.SetActive(lookOn);
            var asking = on && !playing && busy == WalkModeController.Job.None && !CoachingUI.IsOpen && !WardrobeUI.IsOpen ? _walk.Asking : null; // TECH-015
            bool askNear = asking != null && ClubLifeDirector.Instance.PlayInviteeNear(_walk.Manager.transform.position) == asking; // UI-020: PLAY would say yes to them too
            bool playOn = on && !playing && busy == WalkModeController.Job.None && !CoachingUI.IsOpen && _walk.CanPlay && !askNear;
            if (_playButton != null && _playButton.activeSelf != playOn) _playButton.SetActive(playOn);
            bool alongOn = playOn && _walk.CanWalkAlong;
            if (_alongButton != null && _alongButton.activeSelf != alongOn) _alongButton.SetActive(alongOn);
            if (playOn)
            {
                // TECH-011b: "PLAY with Noah" next to a waiting member; while your invite waits: what's next + cancel.
                var d = ClubLifeDirector.Instance;
                var man = _walk.Manager;
                var who = d == null || man == null ? null : d.MpInvitePending ? d.MpInvitee : d.PlayInviteeNear(man.transform.position);
                int key = d == null ? 0 : d.MpInvitePending ? (_walk.WalkingAlong && !_walk.AtGoal && (d.MpInviteHasTable || d.MpInviteHasNext) ? 5 : d.MpInviteHasTable ? 3 : d.MpInviteHasNext ? 4 : 2) : who != null ? 1 : d.PlayIsMachine(man.transform.position, _walk.coachRange) ? 6 : 0;
                if (key != _playLabelKey || who != _playLabelWho || touch != _playLabelTouch) // rebuilt only when it changes
                {
                    _playLabelKey = key; _playLabelWho = who; _playLabelTouch = touch;
                    string p = touch ? "PLAY" : "PLAY (P)";
                    _playLabel.text = key == 6 ? (touch ? "BALL MACHINE" : "BALL MACHINE (P)") : key >= 2 ? (touch ? "CANCEL" : "CANCEL (P)") : key == 1 ? $"{p} with {who.DisplayName}" : $"{p} here";
                    _playCard.Title(key >= 2 && key != 6 ? (key == 5 ? "ON THE WAY" : d.MpInviteButton) + (who != null ? $"  ·  {who.DisplayName}" : "") : PlayTitle);
                }
            }
            else if (_playLabelKey != -1) { _playLabelKey = -1; _playCard.Title(PlayTitle); }
            if (playing && _walkHint != null && _walkHint.text.Length > 0) _walkHint.text = ""; // the keys hint would cover the game's display
            if (playing) on = false;
            if (WardrobeUI.IsOpen) on = false; // CHAR-009: no job buttons while choosing clothes
            RefreshUse(on, touch, busy);
            var target = on && busy == WalkModeController.Job.None ? _walk.TalkTarget : null;
            if (target != null && target == asking && !ClubLifeDirector.Instance.HasQuestion(target)) target = null; // UI-020: their request has its own card
            if (_talkButton != null && _talkButton.activeSelf != (target != null)) _talkButton.SetActive(target != null);
            if (_acceptButton != null && _acceptButton.activeSelf != (asking != null)) { _acceptButton.SetActive(asking != null); _declineButton.SetActive(asking != null); }
            if (asking != null && (asking != _askShown || askNear != _askNear || touch != _askTouch))
            {
                _askNear = askNear; _askTouch = touch;
                _askCard.Title($"{asking.DisplayName} asks for a game");
                _acceptLabel.text = touch || !askNear ? "YES, LET'S PLAY" : "YES, LET'S PLAY (P)";
                _declineLabel.text = touch ? "NOT NOW" : "NOT NOW (N)";
            }
            if (asking != _askShown) _askSince = Time.unscaledTime;
            _askShown = asking;
            var pupil = on && busy == WalkModeController.Job.None && !CoachingUI.IsOpen ? _walk.TrainTarget : null; // PLAY-002
            if (_trainButton != null && _trainButton.activeSelf != (pupil != null)) _trainButton.SetActive(pupil != null);
            if (pupil != null && pupil != _trainShown) { _trainLabel.text = touch ? "TRAIN" : "TRAIN (T)"; if (target == null) _personCard.Title(pupil.Name); }
            _trainShown = pupil;
            // CAM-004: while busy only that job's button shows, with its progress.
            var fix = on && busy == WalkModeController.Job.None ? _walk.FixTarget : null;
            bool fixOn = fix != null || busy == WalkModeController.Job.Fixing;
            if (_fixButton != null && _fixButton.activeSelf != fixOn) _fixButton.SetActive(fixOn);
            if (busy == WalkModeController.Job.Fixing) _fixLabel.text = $"REPAIRING…  {_walk.JobProgress * 100f:0}%";
            else if (fix != null)
            {
                int pct = _walk.FixSpent ? -1 : Mathf.RoundToInt(fix.Condition);
                if (NewLabel(ref _fixShown, (fix, pct, touch))) _fixLabel.text = touch ? "FIX" : "FIX (F)";
            }
            if (fix == null) _fixShown = default;
            var fresh = on && busy == WalkModeController.Job.None ? _walk.ReplaceTarget : null; // MAINT-009
            bool freshOn = fresh != null || busy == WalkModeController.Job.Replacing;
            if (_replaceButton != null && _replaceButton.activeSelf != freshOn) _replaceButton.SetActive(freshOn);
            if (busy == WalkModeController.Job.Replacing) _replaceLabel.text = $"REPLACING…  {_walk.JobProgress * 100f:0}%";
            else if (fresh != null && F != null && NewLabel(ref _replaceShown, (fresh, F.ReplaceCost(fresh), touch)))
                _replaceLabel.text = $"{(touch ? "REPLACE" : "REPLACE (R)")}  ·  ${F.ReplaceCost(fresh):N0}";
            if (fresh == null) _replaceShown = default;
            var shown = fix ?? fresh;
            if (shown != null && NewLabel(ref _itemShown, (shown, Mathf.RoundToInt(shown.Condition) * 2 + (fix != null && _walk.FixSpent ? 1 : 0), touch)))
                _itemCard.Title($"{shown.Definition.displayName}  ·  {Mathf.RoundToInt(shown.Condition)}%" + (fix != null && _walk.FixSpent ? "  ·  no time left to fix today" : ""));
            var call = on && busy == WalkModeController.Job.None ? _walk.CallTarget : null;
            if (_callButton != null && _callButton.activeSelf != (call != null)) _callButton.SetActive(call != null);
            if (call == null) _callShown = default;
            else if (NewLabel(ref _callShown, (call, _walk.CallReplaces && F != null ? F.ReplaceCost(call) : -1, touch)))
                _callLabel.text = _walk.CallReplaces && F != null ? $"{(touch ? "STAFF" : "STAFF (G)")}: REPLACE  ·  ${F.ReplaceCost(call):N0}"
                                                                 : touch ? "STAFF: FIX" : "STAFF (G): FIX";
            bool coachOn = (on && busy == WalkModeController.Job.None && _walk.CoachTable >= 0) || busy == WalkModeController.Job.Coaching;
            if (_coachButton != null && _coachButton.activeSelf != coachOn) _coachButton.SetActive(coachOn);
            if (busy == WalkModeController.Job.Coaching) _coachLabel.text = $"COACHING…  {_walk.JobProgress * 100f:0}%";
            else if (coachOn) _coachLabel.text = touch ? "COACH THEM" : "COACH THEM (C)";
            // TECH-005: a player showing a fault nearby: CHECK; someone with a question: TALK answers it.
            var check = on && busy == WalkModeController.Job.None && !CoachingUI.IsOpen ? _walk.CheckTarget : null;
            if (_checkButton != null && _checkButton.activeSelf != (check != null)) _checkButton.SetActive(check != null);
            if (check != null) _checkLabel.text = (touch ? "CHECK" : "CHECK (X)") + (string.IsNullOrEmpty(check.DisplayName) ? "" : $"  ·  {check.DisplayName}");
            if (target != null)
            {
                var life = ClubLifeDirector.Instance;
                bool asks = life != null && life.HasQuestion(target);
                string label = asks ? (touch ? "ANSWER" : "ANSWER (E)") : touch ? "TALK" : "TALK (E)";
                if (_talkLabel.text != label) _talkLabel.text = label;
                if (target != _talkShown) _personCard.Title(target.DisplayName ?? "");
            }
            _talkShown = target;
            RefreshCards();
            bool stick = on && _walk.StickHeld;
            if (_stickBase.gameObject.activeSelf != stick) _stickBase.gameObject.SetActive(stick);
            if (!stick) return;
            var area = (RectTransform)_stickBase.transform.parent;
            var canvas = _stickBase.canvas;
            float scale = canvas != null && canvas.scaleFactor > 0f ? 1f / canvas.scaleFactor : 1f; // screen px → canvas units
            RectTransformUtility.ScreenPointToLocalPointInRectangle(area, _walk.StickCentre, null, out var centre);
            float r = _walk.StickRadiusPixels * scale;
            var rt = _stickBase.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = centre - area.rect.center;
            rt.sizeDelta = new Vector2(2f * r, 2f * r);
            var knob = _stickKnob.rectTransform;
            knob.anchorMin = knob.anchorMax = knob.pivot = new Vector2(0.5f, 0.5f);
            var offset = ThirdPersonMath.Stick(_walk.StickCentre, _walk.StickThumb, _walk.StickRadiusPixels) * r;
            knob.anchoredPosition = offset;
            knob.sizeDelta = new Vector2(0.9f * r, 0.9f * r);
        }

        /// <param name="fallback">Label shown when there is no icon (no UI kit).</param>
        /// <summary>UI-018: a round glossy button.</summary>
        static void Round(Button b) { var i = b.GetComponent<Image>(); i.sprite = Frame("round_gloss"); i.type = Image.Type.Simple; i.preserveAspect = true; }

        Button IconBtn(string name, Transform parent, Sprite icon, System.Action onClick, string fallback = "")
        {
            var btn = Btn(name, parent, icon == null ? fallback : "", 40, ButtonDark, onClick, out _);
            Round(btn); // UI-003: round camera buttons
            var img = Img("Icon", btn.transform, Color.white);
            img.sprite = icon;
            img.preserveAspect = true;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(44, 44);
            rt.anchoredPosition = Vector2.zero;
            return btn;
        }


        static void ApplyTargetFps(int fps)
        {
            FrameRate.Choose(fps); // PERF-004
            PlayerPrefs.SetInt(FpsPrefKey, fps);
        }

        // ------------------------------------------------------------------ Settings (MOB-002)

        static readonly int[] FpsOptions = { 30, 60 };

        void ToggleSettings()
        {
            if (_settings == null) return;
            bool open = !_settings.activeSelf;
            if (open)
            {
                if (build != null && build.IsActive) build.SetActive(false);
                if (club != null) club.Close();
            }
            _settings.SetActive(open);
            RefreshSettings();
        }

        void SetQuality(QualityTier t)
        {
            if (quality != null) quality.Set(t);
            RefreshSettings();
        }

        void SetFps(int fps)
        {
            ApplyTargetFps(fps);
            RefreshSettings();
        }

        void RefreshSettings()
        {
            if (_qualityImages == null) return;
            var tier = quality != null ? quality.Tier : QualityTier.High;
            for (int i = 0; i < _qualityImages.Length; i++) _qualityImages[i].color = (int)tier == i ? Accent : ButtonDark;
            for (int i = 0; i < _fpsImages.Length; i++) _fpsImages[i].color = FrameRate.Chosen == FpsOptions[i] ? Accent : ButtonDark;
            if (_soundImages != null)
                for (int i = 0; i < _soundImages.Length; i++) _soundImages[i].color = ClubAudio.Level == i ? Accent : ButtonDark;
            if (_musicImages != null)
                for (int i = 0; i < _musicImages.Length; i++) _musicImages[i].color = ClubAudio.MusicLevel == i ? Accent : ButtonDark;
            _buzzLabel.text = Haptics.On ? "Vibration: on" : "Vibration: off";
            _buzzImage.color = Haptics.On ? Accent : ButtonDark;
            _picturesLabel.text = NewsDesk.PicturesOn ? "Pictures: on" : "Pictures: off";
            _picturesImage.color = NewsDesk.PicturesOn ? Accent : ButtonDark;
            _tipsLabel.text = _sim.Tutorial.TipsOff ? "Tips: off" : "Tips: on";
            _tipsImage.color = _sim.Tutorial.TipsOff ? ButtonDark : Accent;
            _qualityHint.text = quality != null ? GraphicsQuality.Describe(tier) : "Not available in this scene";
        }

        void BuildSettings(Transform root)
        {
            var img = ArcadeKit.Window(Img("SettingsPanel", root, Color.white));
            _settings = img.gameObject;
            Place(img.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(700, 0));
            VerticalPanel(img, 24, 10);

            var header = Row("Header", img.transform, 10);
            ArcadeKit.HeaderRibbon(header.transform, "SETTINGS", 260, 78, 24, 20);
            NewRect("Flex", header.transform).gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            Size(LanguageButton(header.transform, 18).gameObject, 110, 48);
            Size(Btn("Privacy", header.transform, "Privacy", 18, ButtonDark, LicencesUI.ShowPrivacy, out _).gameObject, 120, 48);
            Size(Btn("Licences", header.transform, "Licences", 18, ButtonDark, LicencesUI.Show, out _).gameObject, 140, 48);
            var close = Btn("Close", header.transform, "X", 22, ButtonDark, () => _settings.SetActive(false), out _, Sfx.UiBack);
            Size(close.gameObject, 48, 48);
            Separator(img.transform);

            var ql = Txt("QualityLabel", img.transform, 18, TextAnchor.MiddleLeft, FontStyle.Bold, Accent);
            ql.text = "GRAPHICS QUALITY";
            var qRow = Row("Quality", img.transform, 12);
            string[] names = { "Low", "Medium", "High" };
            _qualityImages = new Image[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                var t = (QualityTier)i;
                var b = Btn($"Quality_{names[i]}", qRow.transform, names[i], 20, ButtonDark, () => SetQuality(t), out _);
                Size(b.gameObject, 200, 56);
                _qualityImages[i] = b.GetComponent<Image>();
            }
            _qualityHint = Txt("QualityHint", img.transform, 15, TextAnchor.UpperLeft, FontStyle.Italic, Muted);
            Separator(img.transform);

            var fl = Txt("FpsLabel", img.transform, 18, TextAnchor.MiddleLeft, FontStyle.Bold, Accent);
            fl.text = "FRAME RATE, VIBRATION, PICTURES";
            var fRow = Row("Fps", img.transform, 12);
            _fpsImages = new Image[FpsOptions.Length];
            for (int i = 0; i < FpsOptions.Length; i++)
            {
                int fps = FpsOptions[i];
                var b = Btn($"Fps_{fps}", fRow.transform, $"{fps} FPS", 20, ButtonDark, () => SetFps(fps), out _);
                Size(b.gameObject, 130, 56);
                _fpsImages[i] = b.GetComponent<Image>();
            }
            var buzz = Btn("Vibration", fRow.transform, "", 20, ButtonDark, () => { Haptics.On = !Haptics.On; Haptics.Buzz(60); RefreshSettings(); }, out _buzzLabel); // FX-001
            _buzzImage = buzz.GetComponent<Image>();
            Size(buzz.gameObject, 190, 56);
            var pics = Btn("Pictures", fRow.transform, "", 20, ButtonDark, () => { NewsDesk.PicturesOn = !NewsDesk.PicturesOn; RefreshSettings(); }, out _picturesLabel); // UI-018
            _picturesImage = pics.GetComponent<Image>();
            Size(pics.gameObject, 166, 56);
            var fh = Txt("FpsHint", img.transform, 15, TextAnchor.UpperLeft, FontStyle.Italic, Muted);
            fh.text = "60 is smoother (30 in menus and pauses); 30 saves the most battery.\nPictures off: big news comes as short messages.";
            Separator(img.transform);

            // AUD-001: master sound level (saved).
            var sl = Txt("SoundLabel", img.transform, 18, TextAnchor.MiddleLeft, FontStyle.Bold, Accent);
            sl.text = "SOUND";
            var sRow = Row("Sound", img.transform, 12);
            string[] levels = { "Off", "Low", "Medium", "High" };
            _soundImages = new Image[levels.Length];
            for (int i = 0; i < levels.Length; i++)
            {
                int level = i;
                var b = Btn($"Sound_{levels[i]}", sRow.transform, levels[i], 20, ButtonDark, () => { ClubAudio.Level = level; RefreshSettings(); }, out _);
                Size(b.gameObject, 148, 56);
                _soundImages[i] = b.GetComponent<Image>();
            }

            // DR-029: music level (saved), separate from the sound effects.
            var ml = Txt("MusicLabel", img.transform, 18, TextAnchor.MiddleLeft, FontStyle.Bold, Accent);
            ml.text = "MUSIC";
            var mRow = Row("Music", img.transform, 12);
            _musicImages = new Image[levels.Length];
            for (int i = 0; i < levels.Length; i++)
            {
                int level = i;
                var b = Btn($"Music_{levels[i]}", mRow.transform, levels[i], 20, ButtonDark, () => { ClubAudio.MusicLevel = level; RefreshSettings(); }, out _);
                Size(b.gameObject, 148, 56);
                _musicImages[i] = b.GetComponent<Image>();
            }
            var sh = Txt("SoundHint", img.transform, 15, TextAnchor.UpperLeft, FontStyle.Italic, Muted);
            sh.text = "Tap a player or a table to hear them play.";
            Separator(img.transform);

            // KI-009: start over (asks first; the current club is kept as a backup).
            var gRow = Row("Game", img.transform, 12);
            var gl = SingleLine(Txt("GameLabel", gRow.transform, 18, TextAnchor.MiddleLeft, FontStyle.Bold, Accent));
            gl.text = "GAME";
            gl.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            // UI-015: one-time tips on / off, and the tutorial from the start.
            var tips = Btn("Tips", gRow.transform, "Tips: on", 20, ButtonDark, () => { _sim.Tutorial.SetTips(_sim.Tutorial.TipsOff); RefreshSettings(); }, out _tipsLabel);
            _tipsImage = tips.GetComponent<Image>();
            Size(tips.gameObject, 130, 56);
            var tut = Btn("Tutorial", gRow.transform, "Tutorial", 20, ButtonDark, () => { _sim.Tutorial.Restart(); _settings.SetActive(false); }, out _);
            Size(tut.gameObject, 140, 56);
            var ng = Btn("NewGame", gRow.transform, "New game…", 20, ButtonDark, () => { _settings.SetActive(false); StartScreenUI.Instance?.ShowConfirm(); }, out var ngLbl);
            IconOn(ng, ngLbl, "new_game", 24); // UI-003
            Size(ng.gameObject, 200, 56);
            _settings.SetActive(false);
        }

        void BuildPanel(Transform root)
        {
            var panelImg = ArcadeKit.Window(Img("HallPanel", root, Color.white));
            _panel = panelImg.gameObject;
            var rt = panelImg.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 0);
            rt.anchoredPosition = new Vector2(24, 24);
            rt.sizeDelta = new Vector2(480, 0);
            var v = _panel.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(22, 22, 18, 22); v.spacing = 8;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            _panel.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Header
            var header = NewRect("Header", rt);
            var hh = header.gameObject.AddComponent<HorizontalLayoutGroup>();
            hh.childControlWidth = hh.childControlHeight = true;
            hh.childForceExpandWidth = hh.childForceExpandHeight = false;
            hh.childAlignment = TextAnchor.MiddleLeft;
            _title = Txt("Title", header, 30, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white);
            _title.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            var close = Btn("Close", header, "X", 20, ButtonDark, () => _panel.SetActive(false), out _, Sfx.UiBack);
            Size(close.gameObject, 44, 44);

            _subtitle = Txt("Subtitle", rt, 20, TextAnchor.UpperLeft, FontStyle.Bold, Accent);
            _desc = Txt("Description", rt, 15, TextAnchor.UpperLeft, FontStyle.Italic, Muted);
            _desc.gameObject.SetActive(false); // space for the maintenance row on short phone screens (ECO-001)
            Separator(rt);

            // KI-114: the body scrolls when the panel is taller than the screen; the title and X always stay on screen.
            var viewport = NewRect("Viewport", rt);
            viewport.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.001f);
            viewport.gameObject.AddComponent<RectMask2D>();
            _viewLE = viewport.gameObject.AddComponent<LayoutElement>();
            _body = NewRect("Content", viewport);
            _body.anchorMin = new Vector2(0, 1); _body.anchorMax = new Vector2(1, 1); _body.pivot = new Vector2(0.5f, 1);
            _body.offsetMin = _body.offsetMax = Vector2.zero;
            var bv = _body.gameObject.AddComponent<VerticalLayoutGroup>();
            bv.spacing = 8;
            bv.childControlWidth = bv.childControlHeight = true;
            bv.childForceExpandWidth = true; bv.childForceExpandHeight = false;
            _body.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = _body; scroll.viewport = viewport;
            _bodyScroll = scroll;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            // KI-115: a visible scroll bar (only when there is more to see), so new players know the panel scrolls.
            _body.offsetMax = new Vector2(-ScrollBarWidth - 6f, 0f);
            scroll.verticalScrollbar = VerticalScrollbar(viewport);
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            rt = _body; // everything below goes into the scrolling body

            // Stats (two columns)
            var stats = NewRect("Stats", rt);
            var sh = stats.gameObject.AddComponent<HorizontalLayoutGroup>();
            sh.childControlWidth = sh.childControlHeight = true;
            sh.childForceExpandWidth = true; sh.childForceExpandHeight = false;
            _statLabels = Txt("Labels", stats, 18, TextAnchor.UpperLeft, FontStyle.Normal, Muted);
            _statValues = Txt("Values", stats, 18, TextAnchor.UpperRight, FontStyle.Bold, Color.white);
            _statLabels.lineSpacing = _statValues.lineSpacing = 10f;
            Separator(rt);

            // Happiness
            var hh2 = Txt("HappinessTitle", rt, 17, TextAnchor.MiddleLeft, FontStyle.Bold, Accent);
            hh2.text = "HAPPINESS";
            HappinessRow(rt, "Members", out _memberHappyFill, out _memberHappyImage, out _memberHappyValue);
            // SYS-001: the three membership types: count, happiness and fee.
            _typesValue = Txt("MemberTypes", rt, 16, TextAnchor.MiddleLeft, FontStyle.Normal, Color.white);
            _typesValue.textWrappingMode = TextWrappingModes.NoWrap;
            _typesValue.enableAutoSizing = true; _typesValue.fontSizeMin = 11; _typesValue.fontSizeMax = 16; // UI-004: big clubs' numbers ran under the scroll bar
            // HAP-007: club rating, the members it draws, and what would bring more.
            _ratingValue = Txt("ClubRating", rt, 17, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white);
            _ratingValue.textWrappingMode = TextWrappingModes.NoWrap;
            _joinHint = Txt("JoinHint", rt, 16, TextAnchor.UpperLeft, FontStyle.Normal, Warning);
            _joinHint.textWrappingMode = TextWrappingModes.Normal;
            _tableHint = Txt("TableHint", rt, 16, TextAnchor.UpperLeft, FontStyle.Normal, Gold); // ECO-007
            _tableHint.textWrappingMode = TextWrappingModes.Normal;
            HappinessRow(rt, "Visitors", out _visitorHappyFill, out _visitorHappyImage, out _visitorHappyValue);
            var factors = NewRect("Factors", rt);
            var fh = factors.gameObject.AddComponent<HorizontalLayoutGroup>();
            fh.childControlWidth = fh.childControlHeight = true;
            fh.childForceExpandWidth = false; fh.childForceExpandHeight = false;
            _factorLabels = Txt("Labels", factors, 16, TextAnchor.UpperLeft, FontStyle.Normal, Muted);
            _factorValues = Txt("Values", factors, 16, TextAnchor.UpperRight, FontStyle.Bold, Color.white);
            _factorLabels.lineSpacing = _factorValues.lineSpacing = 10f;
            // One line per row on both sides, or the labels drift away from their values (CAM-004 found this).
            _factorLabels.textWrappingMode = _factorValues.textWrappingMode = TextWrappingModes.NoWrap;
            var labelsLe = _factorLabels.gameObject.AddComponent<LayoutElement>();
            labelsLe.minWidth = labelsLe.preferredWidth = 150f;
            labelsLe.flexibleWidth = 0f;
            _factorValues.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            Separator(rt);

            // Prices
            PriceRow(rt, "MemberFee", "Member fee", true, out _memberFeeValue);
            PriceRow(rt, "VisitPrice", "Visit price", false, out _visitPriceValue);
            AutoPriceRow(rt);
            AdmissionRow(rt);
            SuppliesRow(rt);
            Separator(rt);

            var look = Btn("HallLook", rt, "HALL LOOK: colours, flags, fans", 20, ButtonDark, () => HallLookUI.Show(FindAnyObjectByType<GameBootstrap>(), F), out _); // DECOR-001
            look.gameObject.AddComponent<LayoutElement>().preferredHeight = 46;
            Separator(rt);

            _nextTitle = Txt("NextTitle", rt, 19, TextAnchor.UpperLeft, FontStyle.Bold, Color.white);
            BuildNextItems(rt);
            _nextBody = Txt("NextBody", rt, 16, TextAnchor.UpperLeft, FontStyle.Normal, Muted);
            _nextBody.lineSpacing = 15f;

            var buildBarRt = NewRect("BuildProgress", rt);
            _buildBar = buildBarRt.gameObject;
            _buildBar.AddComponent<LayoutElement>().preferredHeight = 12;
            var bg = buildBarRt.gameObject.AddComponent<Image>();
            bg.color = new Color(1, 1, 1, 0.12f);
            _buildFill = Img("Fill", buildBarRt, Accent).rectTransform;
            SetFill(_buildFill, 0f);

            _upgradeBtn = Btn("UpgradeButton", rt, "Upgrade", 22, ButtonBlue, OnUpgradeClicked, out _upgradeLabel, null); // confirm / error from the handler
            IconOn(_upgradeBtn, _upgradeLabel, "upgrade", 26); // UI-003
            _upgradeBtn.gameObject.AddComponent<LayoutElement>().preferredHeight = 48;
            var colors = _upgradeBtn.colors;
            colors.disabledColor = new Color(0.45f, 0.45f, 0.5f, 0.6f);
            _upgradeBtn.colors = colors;
        }

        /// <summary>HAP-007: "Club rating 68 % · draws up to 49 of 72" and the hint for more members.</summary>
        void RefreshRating()
        {
            float rating = F.Rating;
            int rated = F.RatedMemberLimit;
            var col = rating >= 0.85f ? Positive : rating >= 0.6f ? Warning : Negative;
            _ratingValue.text = $"Club rating <color=#{Hex(col)}>{rating * 100f:0}%</color>  <size=15><color=#{Hex(Muted)}>draws up to {rated} of {F.AdmissionLimit}</color></size>";
            string hint = F.JoinHint();
            if (hint == null && rating < 0.995f)
            {
                string next = F.HigherRating();
                if (next != null) hint = $"For a higher rating: {next}";
            }
            bool on = !string.IsNullOrEmpty(hint);
            if (_joinHint.gameObject.activeSelf != on) _joinHint.gameObject.SetActive(on);
            if (on) _joinHint.text = hint;
            string tables = F.BetterTablesAdvice(); // ECO-007
            if (_tableHint.gameObject.activeSelf != (tables != null)) _tableHint.gameObject.SetActive(tables != null);
            if (tables != null) _tableHint.text = tables;
        }

        RectTransform _body;
        LayoutElement _viewLE;
        float _nextFit;

        /// <summary>KI-114: the body is as tall as its content, but never pushes the panel's top (title, X) off the screen.</summary>
        void FitPanel()
        {
            if (_viewLE == null || _body == null || !_panel.activeSelf || Time.unscaledTime < _nextFit) return;
            _nextFit = Time.unscaledTime + 0.25f;
            var parent = _panel.transform.parent as RectTransform;
            var prt = (RectTransform)_panel.transform;
            if (parent == null) return;
            float head = LayoutUtility.GetPreferredHeight(prt) - _viewLE.preferredHeight; // title, subtitle, padding
            float avail = parent.rect.height - prt.anchoredPosition.y - PanelTopMargin - head;
            float want = Mathf.Min(LayoutUtility.GetPreferredHeight(_body), Mathf.Max(120f, avail));
            if (Mathf.Abs(want - _viewLE.preferredHeight) > 0.5f) _viewLE.preferredHeight = want;
        }

        const float ScrollBarWidth = 10f;

        /// <summary>KI-115: a thin track on the right edge with an accent handle (drag it, or swipe the panel).</summary>
        static Scrollbar VerticalScrollbar(RectTransform viewport)
        {
            var track = Img("ScrollBar", viewport, new Color(1f, 1f, 1f, 0.10f));
            var trt = track.rectTransform;
            trt.anchorMin = new Vector2(1, 0); trt.anchorMax = new Vector2(1, 1); trt.pivot = new Vector2(1, 0.5f);
            trt.sizeDelta = new Vector2(ScrollBarWidth, 0f); trt.anchoredPosition = Vector2.zero;
            var area = NewRect("SlidingArea", trt);
            area.anchorMin = Vector2.zero; area.anchorMax = Vector2.one; area.offsetMin = area.offsetMax = Vector2.zero;
            var handle = Img("Handle", area, Accent);
            var hrt = handle.rectTransform;
            hrt.anchorMin = Vector2.zero; hrt.anchorMax = Vector2.one; hrt.offsetMin = hrt.offsetMax = Vector2.zero;
            var bar = track.gameObject.AddComponent<Scrollbar>();
            bar.handleRect = hrt;
            bar.targetGraphic = handle;
            bar.direction = Scrollbar.Direction.BottomToTop;
            return bar;
        }

        /// <summary>Room left above the panel for the top bar.</summary>
        const float PanelTopMargin = 76f;

        /// <summary>SYS-001: "Casual 12 · 64% · $7   Regular …" coloured by each type's happiness.</summary>
        static string TypesLine(FacilityState f)
        {
            var sb = new System.Text.StringBuilder(160);
            for (int t = 0; t < Membership.Types; t++)
            {
                var type = (MembershipType)t;
                float h = f.HappinessOf(type);
                var col = h >= 70f ? Positive : h >= 50f ? Warning : Negative;
                if (t > 0) sb.Append("  ");
                sb.Append($"{(type == MembershipType.Competitive ? "Compet." : Membership.Name(type))} <b>{f.MembersOf(type)}</b> <color=#{Hex(col)}>{h:0}%</color>");
            }
            sb.Append($"\n<size=15><color=#{Hex(Muted)}>Fees: casual ${f.FeeOf(MembershipType.Casual)} · regular ${f.FeeOf(MembershipType.Regular)} · competitive ${f.FeeOf(MembershipType.Competitive)}</color></size>");
            if (f.VipLimit > 0) sb.Append($"\nVIP members <b>{f.VipMembers}/{f.VipLimit}</b>  <color=#{Hex(Positive)}>${f.VipFee} each a day</color>"); // Crown Bay
            return sb.ToString();
        }

        static void HappinessRow(Transform parent, string label, out RectTransform fill, out Image fillImage, out TMP_Text value)
        {
            var row = Row($"Happiness_{label}", parent, 10);
            var l = Txt("Label", row.transform, 17, TextAnchor.MiddleLeft, FontStyle.Normal, Color.white);
            l.text = label;
            Size(l.gameObject, 90, 24);
            fill = ProgressBar("Bar", row.transform, 250, 14, Positive, out _);
            fillImage = fill.GetComponent<Image>();
            value = Txt("Value", row.transform, 18, TextAnchor.MiddleRight, FontStyle.Bold, Color.white);
            Size(value.gameObject, 70, 24);
        }

        /// <summary>Admission limit stepper (HAP-006): how many members the club accepts.</summary>
        void AdmissionRow(Transform parent)
        {
            var row = Row("Admission", parent, 8);
            var l = Txt("Label", row.transform, 17, TextAnchor.MiddleLeft, FontStyle.Normal, Muted);
            l.text = "Admit up to";
            Size(l.gameObject, 110, 36);
            var minus = Btn("Minus", row.transform, "−", 22, ButtonDark, () => ChangeAdmission(-1), out _);
            Size(minus.gameObject, 40, 36);
            _admitValue = Txt("Value", row.transform, 17, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white);
            Size(_admitValue.gameObject, 180, 36);
            var plus = Btn("Plus", row.transform, "+", 22, ButtonDark, () => ChangeAdmission(1), out _);
            Size(plus.gameObject, 40, 36);
        }

        void ChangeAdmission(int direction)
        {
            if (F == null) return;
            int step = Mathf.Max(1, Mathf.RoundToInt(F.OptimalMembers * 0.05f));
            F.SetAdmissionLimit(F.AdmissionLimit + direction * step);
        }

        void SuppliesRow(Transform parent)
        {
            // SYS-003: balls and nets are used up; buy them here, or let auto-restock do it.
            var row = Row("Supplies", parent, 8);
            var l = Txt("Label", row.transform, 17, TextAnchor.MiddleLeft, FontStyle.Normal, Muted);
            l.text = "Supplies";
            Size(l.gameObject, 110, 32);
            _suppliesValue = Txt("Value", row.transform, 16, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white);
            _suppliesValue.textWrappingMode = TextWrappingModes.NoWrap;
            Size(_suppliesValue.gameObject, 314, 32);
            var buttons = Row("SupplyButtons", parent, 8);
            var pad = Txt("Pad", buttons.transform, 12, TextAnchor.MiddleLeft, FontStyle.Normal, Muted);
            Size(pad.gameObject, 110, 34);
            var balls = Btn("Balls", buttons.transform, "+ BALLS", 16, ButtonDark, () => BuySupplies(false), out _);
            Size(balls.gameObject, 100, 34);
            var net = Btn("Net", buttons.transform, "+ NET", 16, ButtonDark, () => BuySupplies(true), out _);
            Size(net.gameObject, 84, 34);
            var auto = Btn("Auto", buttons.transform, "AUTO", 16, Accent, () => { if (F != null) F.SetAutoRestock(!F.AutoRestock); }, out _autoLabel);
            _autoImage = auto.GetComponent<Image>();
            Size(auto.gameObject, 122, 34);
        }

        void BuySupplies(bool nets)
        {
            if (F == null || _sim == null) return;
            var m = F.Definition.maintenance ?? new MaintenanceSettings();
            if (F.TryBuySupplies(nets, _sim.Ledger, out string reason))
                Toast(nets ? $"Bought a net (−${m.netPrice})." : $"Bought {m.ballBox} balls (−${m.ballBoxPrice}).");
            else Toast(reason);
        }

        /// <summary>ECO-002: prices follow the fair price by themselves; − or + switches that off.</summary>
        void AutoPriceRow(Transform parent)
        {
            var row = Row("AutoPrice", parent, 8);
            var pad = Txt("Pad", row.transform, 12, TextAnchor.MiddleLeft, FontStyle.Normal, Muted);
            Size(pad.gameObject, 110, 34);
            var auto = Btn("AutoPrices", row.transform, "FAIR PRICES: AUTO", 16, Accent, () => { if (F != null) F.SetAutoPrices(!F.AutoPrices); }, out _autoPriceLabel);
            _autoPriceImage = auto.GetComponent<Image>();
            Size(auto.gameObject, 276, 34);
        }

        void PriceRow(Transform parent, string name, string label, bool member, out TMP_Text value)
        {
            var row = Row(name, parent, 8);
            var l = Txt("Label", row.transform, 17, TextAnchor.MiddleLeft, FontStyle.Normal, Muted);
            l.text = label;
            Size(l.gameObject, 110, 36);
            var minus = Btn("Minus", row.transform, "−", 22, ButtonDark, () => ChangePrice(member, -1), out _);
            Size(minus.gameObject, 40, 36);
            value = Txt("Value", row.transform, 18, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white);
            Size(value.gameObject, 180, 36);
            var plus = Btn("Plus", row.transform, "+", 22, ButtonDark, () => ChangePrice(member, 1), out _);
            Size(plus.gameObject, 40, 36);
        }
    }
}
