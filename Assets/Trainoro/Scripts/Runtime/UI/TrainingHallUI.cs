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
        [Tooltip("Graphics tier switcher. Set by GameBootstrap.")]
        public GraphicsQuality quality;
        [Tooltip("People in the hall: a click on a person opens their card instead of the hall panel. Set by GameBootstrap.")]
        public ClubLifeDirector life;
        /// <summary>LOC-001: shows another of the club's halls (set by GameBootstrap).</summary>
        public Action<FacilityState> showHall;
        /// <summary>The hall drawn in 3D and shown in the hall panel.</summary>
        public FacilityState ShownHall => F;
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
        }

        ClubSimulation _sim;
        SimulationClock _clock;
        FacilityState _watched;
        FacilityState F => hall != null ? hall.State : null;


        static readonly float[] Speeds = { 0f, 1f, 2f, 4f };
        static readonly string[] SpeedLabels = { "II", "1x", "2x", "4x" };

        TMP_Text _brand, _money, _net, _day, _rep, _title, _subtitle, _desc, _statLabels, _statValues, _nextTitle, _nextBody, _upgradeLabel, _toast;
        TMP_Text _memberHappyValue, _visitorHappyValue, _factorLabels, _factorValues, _memberFeeValue, _visitPriceValue;
        TMP_Text _maintLabel, _maintValue, _admitValue;
        Image _maintImage;
        RectTransform _dayFill, _buildFill, _memberHappyFill, _visitorHappyFill;
        Image _memberHappyImage, _visitorHappyImage;
        GameObject _panel, _buildBar, _hallMenu;
        TMP_Text _hallBtnLabel;

        Button _upgradeBtn;
        Image[] _speedImages;
        float _toastUntil;
        GameObject _settings;
        Image[] _soundImages, _musicImages;
        Image[] _qualityImages, _fpsImages;
        TMP_Text _qualityHint;
        OrbitCameraController _orbit;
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
            ApplyTargetFps(PlayerPrefs.GetInt(FpsPrefKey, 30));
            BuildUI();

            _sim.Ledger.MoneyChanged += OnMoneyChanged;
            _sim.Restored += Refresh;
            _sim.Club.Changed += Refresh;
            _clock.SpeedChanged += RefreshSpeedButtons;
            if (build != null) build.StateChanged += OnBuildStateChanged;
            _sim.HallsChanged += OnHallsChanged;
            _sim.HallClosed += OnHallClosed;
            Watch(F);

            _panel.SetActive(openOnStart && F != null);
            RefreshSpeedButtons();
            Refresh();
        }

        void OnDestroy()
        {
            if (_sim != null)
            {
                _sim.Ledger.MoneyChanged -= OnMoneyChanged;
                _sim.Restored -= Refresh;
                _sim.Club.Changed -= Refresh;
            }
            if (_clock != null) _clock.SpeedChanged -= RefreshSpeedButtons;
            if (build != null) build.StateChanged -= OnBuildStateChanged;
            if (_sim != null) { _sim.HallsChanged -= OnHallsChanged; _sim.HallClosed -= OnHallClosed; }
            Watch(null);
        }

        void Update()
        {
            _day.text = $"Day {_sim.Day}";
            SetFill(_dayFill, _clock.DayProgress);

            var f = F;
            if (f != null && f.IsUpgrading && f.Next != null)
            {
                float total = Mathf.Max(1, f.Next.constructionDays);
                SetFill(_buildFill, (total - f.UpgradeDaysLeft + _clock.DayProgress) / total);
            }

            if (_toast.enabled)
            {
                float a = Mathf.Clamp01(_toastUntil - Time.unscaledTime);
                var c = _toast.color; c.a = a; _toast.color = c;
                if (a <= 0f) _toast.enabled = false;
            }

            HandleInput();
        }

        void HandleInput()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.escapeKey.wasPressedThisFrame && _settings != null && _settings.activeSelf) { _settings.SetActive(false); return; }
                if (kb.escapeKey.wasPressedThisFrame && (build == null || !build.IsActive)) _panel.SetActive(false);
                if (kb.spaceKey.wasPressedThisFrame && !IsTyping()) _clock.SetSpeed(_clock.IsPaused ? 1f : 0f);
            }

            if (build != null && build.IsActive) return;
            if (RoomsUI.AnyOpen) return;
            if (club != null && club.IsOpen) return;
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
            if (_watched != null) { _watched.Changed -= Refresh; _watched.LevelCompleted -= OnLevelCompleted; }
            _watched = f;
            if (_watched != null) { _watched.Changed += Refresh; _watched.LevelCompleted += OnLevelCompleted; }
        }

        // ------------------------------------------------------------------ Halls (LOC-001)

        /// <summary>LOC-001: the stage now shows another hall (maybe in another site scene).</summary>
        public void OnHallShown(TrainingHallView view, FacilityState f)
        {
            hall = view;
            Watch(F);
            Refresh();
            Toast($"Now showing {f.DisplayName}");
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

        /// <summary>The top-bar hall button: one hall → hall panel; several → pick the hall to show.</summary>
        void OnHallButton()
        {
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

        void OnMoneyChanged(int balance, int delta, string reason) => Refresh();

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
        public void Toast(string message)
        {
            if (_toast == null) return;
            _toast.text = message;
            _toast.enabled = true;
            _toastUntil = Time.unscaledTime + 3.5f;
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
            if (!F.TryUpgrade(_sim.Ledger)) { ClubAudio.Ui(Sfx.UiError); return; }
            ClubAudio.Ui(Sfx.UiConfirm);
            if (next != null && F.IsUpgrading) Toast($"Construction started: {next.title} ({next.constructionDays} days)");
        }

        // ------------------------------------------------------------------ Refresh

        void Refresh()
        {
            if (_money == null) return;
            if (_brand.text != _sim.Club.Name) _brand.text = _sim.Club.Name;

            int money = _sim.Ledger.Money;
            _money.text = MoneyText(money);
            _money.color = money < 0 ? Negative : Gold;

            float rep = _sim.Club.Reputation;
            _rep.text = $"Rep <b>{rep:0}</b> <size=16>{Club.ReputationTitle(rep)}</size>";

            if (F == null) { _net.text = ""; return; }
            if (_hallBtnLabel != null) _hallBtnLabel.text = _sim.Facilities.Count > 1 ? F.DisplayName + MenuArrow() : F.DisplayName;

            var cur = F.Current;
            int net = F.NetPerDay - _sim.Club.DailyWages;
            int clubNet = -_sim.Club.DailyWages; // top bar: the whole club (LOC-001: every hall, rents included)
            foreach (var h in _sim.Facilities) clubNet += h.NetPerDay - (h.Tenure == HallTenure.Rented ? h.RentPerDay : 0);
            _net.text = $"{(clubNet >= 0 ? "+" : "-")}${Mathf.Abs(clubNet):N0} / day";
            _net.color = clubNet >= 0 ? Positive : Negative;

            _title.text = F.DisplayName;
            var loc = _sim.Locality(F.LocalityId);
            _subtitle.text = $"Level {F.Level}/{F.Definition.MaxLevel}  ·  {cur.title}  ·  <size=16>{F.Tables} tables" +
                             (_sim.Facilities.Count > 1 && loc != null ? $"  ·  {loc.displayName}" : "") + "</size>";
            _desc.text = cur.description;

            _statLabels.text = "Members · optimal\nVisitors · joined / left\nIncome (last day)\nUpkeep · repairs · wages\nNet per day";
            // LOC-001: a small locality caps the members ("area full").
            string area = F.PotentialMembers < 100000 && F.Members >= F.PotentialMembers
                ? $"  <color=#{Hex(Warning)}>area full</color>" : "";
            string waiting = area + (F.Overflow > 0 ? $"  <color=#{Hex(F.Overflow > F.WaitingPlaces ? Negative : Warning)}>{F.Overflow} wait</color>" : "");
            _statValues.text =
                $"{F.Members} · {F.OptimalMembers}{waiting}\n" +
                $"{F.LastDayVisitors} · <color=#{Hex(Positive)}>+{F.LastDayJoined}</color> / <color=#{Hex(F.LastDayLeft > 0 ? Negative : Muted)}>-{F.LastDayLeft}</color>\n" +
                $"${F.LastDayIncome:N0}\n" +
                $"-${F.UpkeepPerDay:N0} · -${(F.MaintenanceOn ? F.EstimatedMaintenance : 0):N0} · -${_sim.Club.DailyWages:N0}\n" +
                $"<color=#{Hex(net >= 0 ? Positive : Negative)}>{(net >= 0 ? "+" : "-")}${Mathf.Abs(net):N0}</color>";

            RefreshHappiness();

            if (F.IsMaxLevel)
            {
                _nextTitle.text = "MAX LEVEL";
                _nextBody.text = "This hall is fully upgraded.";
                _upgradeBtn.interactable = false;
                _upgradeLabel.text = "Fully upgraded";
                _buildBar.SetActive(false);
                return;
            }

            var nx = F.Next;
            _nextTitle.text = F.IsUpgrading ? $"UNDER CONSTRUCTION: {nx.title}" : $"NEXT: {nx.title}";
            _nextBody.text =
                $"{nx.unlocks}\n" +
                $"Members / table {cur.membersPerTable} → {nx.membersPerTable}    Fair fee ${cur.feePerMemberPerDay} → ${nx.feePerMemberPerDay}\n" +
                $"Upkeep ${F.UpkeepFor(cur)} → ${F.UpkeepFor(nx)}    Quality ×{cur.trainingQuality:0.00} → ×{nx.trainingQuality:0.00}\n" +
                $"Construction time: {nx.constructionDays} day{(nx.constructionDays == 1 ? "" : "s")}";

            bool can = F.CanUpgrade(_sim.Ledger, out string reason);
            _upgradeBtn.interactable = can;
            _upgradeLabel.text = F.IsUpgrading
                ? $"Building… {F.UpgradeDaysLeft} day{(F.UpgradeDaysLeft == 1 ? "" : "s")} left"
                : can ? $"Upgrade   ${nx.upgradeCost:N0}"
                      : $"Upgrade   ${nx.upgradeCost:N0}   <size=16>({reason})</size>";
            _buildBar.SetActive(F.IsUpgrading);
        }

        void RefreshHappiness()
        {
            var b = F.EvaluateHappiness();
            SetHappiness(_memberHappyFill, _memberHappyImage, _memberHappyValue, F.MemberHappiness, b.memberTarget);
            SetHappiness(_visitorHappyFill, _visitorHappyImage, _visitorHappyValue, F.VisitorHappiness, b.visitorTarget);

            string spaceTip = b.mediumTables + b.smallTables == 0
                ? "all tables optimal"
                : $"{(b.mediumTables > 0 ? $"{b.mediumTables} medium" : "")}{(b.mediumTables > 0 && b.smallTables > 0 ? ", " : "")}{(b.smallTables > 0 ? $"{b.smallTables} small" : "")} space";
            string sepTip = $"courts {b.separatorCoverage * 100f:0}% enclosed";
            string comfortTip = b.comfort >= 99.5f ? "well equipped" : "add benches / ball baskets";
            _factorLabels.text = "Space\nSeparators\nComfort\nMember fee value\nVisit price value\nCoaching (members)\nCourt time (waiting)"
                                 + (b.hasRooms ? "\nChanging room\nCafé\nShowers" : "");
            _factorValues.text =
                $"{Score(b.space)}  <size=16>{spaceTip}</size>\n" +
                $"{Score(b.separators)}  <size=16>{sepTip}</size>\n" +
                $"{Score(b.comfort)}  <size=16>{comfortTip}</size>\n" +
                $"{Score(b.memberValue)}  <size=16>{PriceTip(F.MemberFee, b.fairMemberFee)}</size>\n" +
                $"{Score(b.visitorValue)}  <size=16>{PriceTip(F.VisitPrice, b.fairVisitPrice)}</size>\n" +
                (b.coaching > 0.05f ? $"<color=#{Hex(Positive)}>+{b.coaching:0}</color>  <size=16>club coaches</size>" : $"<color=#{Hex(Muted)}>+0</color>  <size=16>hire a club coach (CLUB)</size>") + "\n" +
                (b.overflow == 0 ? $"{Score(100f)}  <size=16>nobody waits</size>"
                                 : $"{Score(b.courtTime)}  <size=16>{b.overflow} wait · {b.waitingPlaces} places</size>") +
                (!b.hasRooms ? "" : !b.hasChangingRoom ? $"\n{Score(b.changing)}  <size=16>build one (EDIT HALL → ROOMS)</size>"
                                  : $"\n{Score(b.changing)}  <size=16>{b.lockers} lockers · {b.lockersNeeded} needed</size>")
                + (!b.hasRooms ? "" : (b.hasCafe ? $"\n<color=#{Hex(Positive)}>+{b.cafeBonus:0}</color>  <size=16>café open</size>"
                                                 : $"\n<color=#{Hex(Muted)}>+0</color>  <size=16>build one (EDIT HALL → ROOMS)</size>")
                                   + (b.showerBonus > 0.05f ? $"\n<color=#{Hex(Positive)}>+{b.showerBonus:0.#}</color>  <size=16>{b.showers} showers · {b.showersNeeded} wanted</size>"
                                                            : $"\n<color=#{Hex(Muted)}>+0</color>  <size=16>add shower stalls (SHOP → Room furniture)</size>"))
                + (b.loungeBonus + b.waterBonus + b.tvBonus > 0.05f ? $"\n<color=#{Hex(Positive)}>+{b.loungeBonus + b.waterBonus + b.tvBonus:0.#}</color>  <size=16>{ItemsTip(b)}</size>" : "");
            string crowd = F.AdmissionLimit > F.OptimalMembers ? $" <color=#{Hex(Warning)}>+{F.AdmissionLimit - F.OptimalMembers}</color>" : "";
            _admitValue.text = $"{F.AdmissionLimit}  <size=16><color=#{Hex(Muted)}>optimal {F.OptimalMembers}</color>{crowd}</size>";

            bool on = F.MaintenanceOn;
            _maintLabel.text = on ? "ON" : "OFF";
            _maintImage.color = on ? new Color(0.25f, 0.6f, 0.32f) : ButtonDark;
            string worn = b.conditionPenalty > 0.05f ? $" <color=#{Hex(Negative)}>−{b.conditionPenalty:0} happiness</color>" : "";
            _maintValue.text = on
                ? $"${F.EstimatedMaintenance:N0} / day  <size=16><color=#{Hex(Muted)}>tables {b.condition:0}%</color>{worn}</size>"
                : $"<color=#{Hex(Warning)}>off: saves ${F.EstimatedMaintenance:N0}/day</color>  <size=16><color=#{Hex(Muted)}>tables {b.condition:0}%</color>{worn}</size>";

            string repTip = F.Effects.priceMultiplier > 1.005f ? $" (rep +{(F.Effects.priceMultiplier - 1f) * 100f:0}%)" : "";
            _memberFeeValue.text = $"${F.MemberFee} / day  <size=16><color=#{Hex(Muted)}>fair ${b.fairMemberFee}{repTip}</color></size>";
            _visitPriceValue.text = $"${F.VisitPrice} / visit  <size=16><color=#{Hex(Muted)}>fair ${b.fairVisitPrice}</color></size>";
        }

        static string Score(float v) => $"<color=#{Hex(HappinessColor(v))}>{v:0}</color>";

        /// <summary>ROOM-007: "2 sofas · 1 water cooler · café TV".</summary>
        static string ItemsTip(HappinessBreakdown b)
        {
            var parts = new System.Collections.Generic.List<string>();
            if (b.loungeSofas > 0) parts.Add($"{b.loungeSofas} sofa{(b.loungeSofas == 1 ? "" : "s")}");
            if (b.waterCoolers > 0) parts.Add($"{b.waterCoolers} water cooler{(b.waterCoolers == 1 ? "" : "s")}");
            if (b.cafeTv) parts.Add("café TV");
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

            BuildZoomButtons(root);
            BuildSettings(root);

            _toast = Txt("Toast", root, 26, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white);
            Place(_toast.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -250), new Vector2(1000, 40)); // below the goal widget and the alert bar
            _toast.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.8f);
            _toast.enabled = false;
        }

        void BuildTopBar(Transform root)
        {
            var bar = Img("TopBar", root, PanelBg).rectTransform;
            bar.anchorMin = new Vector2(0, 1); bar.anchorMax = new Vector2(1, 1);
            bar.pivot = new Vector2(0.5f, 1); bar.sizeDelta = new Vector2(0, 60); bar.anchoredPosition = Vector2.zero;
            var h = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(24, 24, 8, 8); h.spacing = 16;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;

            // The club's own name: one line at 24 pt, long names wrap to two lines (down to 16 pt) instead of shrinking.
            _brand = Txt("Brand", bar, 24, TextAnchor.MiddleLeft, FontStyle.Bold, Accent);
            _brand.fontStyle |= FontStyles.UpperCase;
            _brand.textWrappingMode = TextWrappingModes.Normal;
            _brand.overflowMode = TextOverflowModes.Truncate;
            _brand.enableAutoSizing = true; _brand.fontSizeMin = 16; _brand.fontSizeMax = 24;
            _brand.lineSpacing = -20;
            Size(_brand.gameObject, 250, 48);

            _money = Txt("Money", bar, 30, TextAnchor.MiddleLeft, FontStyle.Bold, Gold);
            // KI-085: always one line; big balances shrink a little to fit, from $10M they read "$12.35M".
            _money.textWrappingMode = TextWrappingModes.NoWrap;
            _money.overflowMode = TextOverflowModes.Overflow;
            _money.enableAutoSizing = true; _money.fontSizeMin = 20; _money.fontSizeMax = 30;
            Size(_money.gameObject, 200, 44);
            _net = Txt("Net", bar, 20, TextAnchor.MiddleLeft, FontStyle.Normal, Positive);
            Size(_net.gameObject, 160, 44);

            _day = Txt("Day", bar, 22, TextAnchor.MiddleRight, FontStyle.Bold, Color.white);
            Size(_day.gameObject, 130, 44);
            _dayFill = ProgressBar("DayProgress", bar, 90, 10, Accent, out _);

            _rep = Txt("Reputation", bar, 20, TextAnchor.MiddleLeft, FontStyle.Normal, Gold);
            Size(_rep.gameObject, 190, 44); // "Rep 72 International" on one line

            var spacer = NewRect("Spacer", bar);
            spacer.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;

            _speedImages = new Image[Speeds.Length];
            for (int i = 0; i < Speeds.Length; i++)
            {
                float s = Speeds[i];
                var b = Btn($"Speed_{SpeedLabels[i]}", bar, SpeedLabels[i], 20, ButtonDark,
                    () => _clock.SetSpeed(s), out _);
                Size(b.gameObject, 56, 40);
                _speedImages[i] = b.GetComponent<Image>();
            }

            var settings = Btn("Settings", bar, "SETTINGS", 18, ButtonDark, ToggleSettings, out _);
            Size(settings.gameObject, 120, 40);

            var regionBtn = Btn("OpenRegion", bar, "REGION", 20, ButtonBlue, () =>
            {
                if (_hallMenu != null) _hallMenu.SetActive(false);
                if (club != null) club.Toggle(ClubUI.Tab.Region);
            }, out _);
            Size(regionBtn.gameObject, 120, 40);

            var clubBtn = Btn("OpenClub", bar, "CLUB", 20, ButtonBlue, () =>
            {
                if (_hallMenu != null) _hallMenu.SetActive(false);
                if (club != null) club.Toggle();
            }, out _);
            Size(clubBtn.gameObject, 110, 40);

            // LOC-001: the shown hall's name; with several halls it opens the hall list.
            var hallBtn = Btn("OpenHall", bar, "Training Hall", 20, ButtonBlue, OnHallButton, out _hallBtnLabel);
            SingleLine(_hallBtnLabel);
            Size(hallBtn.gameObject, 220, 40);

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
            Place(col, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-24, -15), new Vector2(76, 5 * 76 + 4 * 12));
            var v = col.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 12;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = v.childForceExpandHeight = true;
            Btn("ZoomIn", col, "+", 40, ButtonDark, () => { if (_orbit != null) _orbit.ZoomBy(0.8f); }, out _);
            Btn("ZoomOut", col, "−", 40, ButtonDark, () => { if (_orbit != null) _orbit.ZoomBy(1.25f); }, out _);
            // The arrow shows how the hall turns on screen: clockwise = the camera heading turns the other way.
            IconBtn("TurnAnticlockwise", col, CameraIcons.Turn(false), () => { if (_orbit != null) _orbit.RotateBy(_orbit.rotateStep); });
            IconBtn("TurnClockwise", col, CameraIcons.Turn(true), () => { if (_orbit != null) _orbit.RotateBy(-_orbit.rotateStep); });
            IconBtn("Home", col, CameraIcons.Home(), () => { if (_orbit != null) _orbit.GoHome(); });
        }

        void IconBtn(string name, Transform parent, Sprite icon, System.Action onClick)
        {
            var btn = Btn(name, parent, "", 40, ButtonDark, onClick, out _);
            var img = Img("Icon", btn.transform, Color.white);
            img.sprite = icon;
            img.preserveAspect = true;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(44, 44);
            rt.anchoredPosition = Vector2.zero;
        }


        static void ApplyTargetFps(int fps)
        {
            Application.targetFrameRate = fps; // honoured on mobile; desktop editors follow vsync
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
            for (int i = 0; i < _fpsImages.Length; i++) _fpsImages[i].color = Application.targetFrameRate == FpsOptions[i] ? Accent : ButtonDark;
            if (_soundImages != null)
                for (int i = 0; i < _soundImages.Length; i++) _soundImages[i].color = ClubAudio.Level == i ? Accent : ButtonDark;
            if (_musicImages != null)
                for (int i = 0; i < _musicImages.Length; i++) _musicImages[i].color = ClubAudio.MusicLevel == i ? Accent : ButtonDark;
            _qualityHint.text = quality != null ? GraphicsQuality.Describe(tier) : "Not available in this scene";
        }

        void BuildSettings(Transform root)
        {
            var img = Img("SettingsPanel", root, new Color(PanelBg.r, PanelBg.g, PanelBg.b, 1f));
            _settings = img.gameObject;
            Place(img.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(700, 0));
            VerticalPanel(img, 24, 10);

            var header = Row("Header", img.transform, 10);
            var title = Txt("Title", header.transform, 28, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white);
            title.text = "SETTINGS";
            title.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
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
            fl.text = "FRAME RATE";
            var fRow = Row("Fps", img.transform, 12);
            _fpsImages = new Image[FpsOptions.Length];
            for (int i = 0; i < FpsOptions.Length; i++)
            {
                int fps = FpsOptions[i];
                var b = Btn($"Fps_{fps}", fRow.transform, $"{fps} FPS", 20, ButtonDark, () => SetFps(fps), out _);
                Size(b.gameObject, 200, 56);
                _fpsImages[i] = b.GetComponent<Image>();
            }
            var fh = Txt("FpsHint", img.transform, 15, TextAnchor.UpperLeft, FontStyle.Italic, Muted);
            fh.text = "60 is smoother; 30 saves battery and keeps the phone cooler.";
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
            var ng = Btn("NewGame", gRow.transform, "New game…", 20, ButtonDark, () => { _settings.SetActive(false); StartScreenUI.Instance?.ShowConfirm(); }, out _);
            Size(ng.gameObject, 200, 56);
            _settings.SetActive(false);
        }

        void BuildPanel(Transform root)
        {
            var panelImg = Img("HallPanel", root, PanelBg);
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
            Size(close.gameObject, 36, 36);

            _subtitle = Txt("Subtitle", rt, 20, TextAnchor.UpperLeft, FontStyle.Bold, Accent);
            _desc = Txt("Description", rt, 15, TextAnchor.UpperLeft, FontStyle.Italic, Muted);
            _desc.gameObject.SetActive(false); // space for the maintenance row on short phone screens (ECO-001)
            Separator(rt);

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
            HappinessRow(rt, "Visitors", out _visitorHappyFill, out _visitorHappyImage, out _visitorHappyValue);
            var factors = NewRect("Factors", rt);
            var fh = factors.gameObject.AddComponent<HorizontalLayoutGroup>();
            fh.childControlWidth = fh.childControlHeight = true;
            fh.childForceExpandWidth = true; fh.childForceExpandHeight = false;
            _factorLabels = Txt("Labels", factors, 16, TextAnchor.UpperLeft, FontStyle.Normal, Muted);
            _factorValues = Txt("Values", factors, 16, TextAnchor.UpperRight, FontStyle.Bold, Color.white);
            _factorLabels.lineSpacing = _factorValues.lineSpacing = 10f;
            Separator(rt);

            // Prices
            PriceRow(rt, "MemberFee", "Member fee", true, out _memberFeeValue);
            PriceRow(rt, "VisitPrice", "Visit price", false, out _visitPriceValue);
            AdmissionRow(rt);
            MaintenanceRow(rt);
            Separator(rt);

            _nextTitle = Txt("NextTitle", rt, 19, TextAnchor.UpperLeft, FontStyle.Bold, Color.white);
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
            _upgradeBtn.gameObject.AddComponent<LayoutElement>().preferredHeight = 48;
            var colors = _upgradeBtn.colors;
            colors.disabledColor = new Color(0.45f, 0.45f, 0.5f, 0.6f);
            _upgradeBtn.colors = colors;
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

        void MaintenanceRow(Transform parent)
        {
            var row = Row("Maintenance", parent, 8);
            var l = Txt("Label", row.transform, 17, TextAnchor.MiddleLeft, FontStyle.Normal, Muted);
            l.text = "Maintenance";
            Size(l.gameObject, 110, 36);
            var btn = Btn("Toggle", row.transform, "ON", 18, ButtonDark, () => { if (F != null) F.SetMaintenance(!F.MaintenanceOn); }, out _maintLabel);
            Size(btn.gameObject, 88, 36);
            _maintImage = btn.GetComponent<Image>();
            _maintValue = Txt("Value", row.transform, 16, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white);
            Size(_maintValue.gameObject, 220, 36);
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
