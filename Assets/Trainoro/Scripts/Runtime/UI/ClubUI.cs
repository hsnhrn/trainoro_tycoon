using System;
using Trainoro.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>
    /// Club window (M4): Staff (hire / let go coaches), Squad (sign / release players, training), Finance (income and
    /// costs per category) and Reputation (target breakdown and effects). Also shows the current tutorial goal
    /// under the top bar. Built in code like the other prototype HUDs; content is rebuilt only when something changed
    /// and the window is open.
    /// </summary>
    public class ClubUI : MonoBehaviour
    {
        public enum Tab { Staff, Squad, Sponsors, Finance, Reputation, Trends }
        static readonly string[] TabNames = { "Staff", "Squad", "Sponsors", "Finance", "Reputation", "Trends" };

        [Tooltip("People in the hall (tap → person card). Set by GameBootstrap.")]
        public ClubLifeDirector life;
        [Tooltip("Shop / edit for the card's fix button. Set by GameBootstrap.")]
        public BuildUI buildUI;

        ClubSimulation _sim;
        TrainingHallUI _hud;

        // Person card (HAP-005)
        GameObject _card;
        Image _cardFace;
        TMP_Text _cardTitle, _cardReason, _cardEffect, _cardFixLabel;
        Button _cardFix;
        Person _cardPerson;
        MoodFix _cardFixKind;
        float _cardUntil, _cardNextRefresh;
        const float CardSeconds = 8f;
        Club C => _sim.Club;

        GameObject _window, _goal, _alert;
        TMP_Text _alertText;
        bool _alertWanted, _alertShown;
        Action _alertAction;
        RectTransform _content, _goalFill;
        TMP_Text _goalTitle, _goalHint, _goalStatus, _subtitle;
        Image[] _tabImages;
        Tab _tab;
        bool _dirty = true, _goalDirty = true, _goalShown = true;

        const float RowHeight = 46f;

        public bool IsOpen => _window != null && _window.activeSelf;

        /// <summary>Injected by <see cref="GameBootstrap"/> before Start.</summary>
        public void Bind(ClubSimulation simulation, TrainingHallUI hud)
        {
            _sim = simulation;
            _hud = hud;
        }

        void Start()
        {
            if (_sim == null)
            {
                Debug.LogError("[Trainoro] ClubUI was not bound; add a GameBootstrap to the scene.", this);
                enabled = false;
                return;
            }
            EnsureEventSystem();
            var canvas = CreateCanvas("ClubCanvas", transform, 20);
            var root = SafeRoot(canvas);
            BuildGoalWidget(root);
            BuildAlert(root);
            BuildWindow(root);
            BuildCard(root);
            _window.SetActive(false);
            if (life != null) life.PersonTapped += OnPersonTapped;

            C.Changed += MarkDirty;
            _sim.Ledger.MoneyChanged += OnMoney;
            _sim.DayAdvanced += OnDay;
            _sim.Restored += MarkDirty;
            _sim.GoalCompleted += OnGoalCompleted;
            C.ContractRenewed += OnContractRenewed;
            SubscribeSponsors(true);
            SponsorBannerView.Attach(C);
            if (_sim.MainFacility != null) _sim.MainFacility.Changed += MarkGoalDirty;
            if (_hud != null && _hud.build != null) _hud.build.StateChanged += OnBuildStateChanged;
        }

        void OnDestroy()
        {
            if (life != null) life.PersonTapped -= OnPersonTapped;
            if (_sim == null) return;
            C.Changed -= MarkDirty;
            _sim.Ledger.MoneyChanged -= OnMoney;
            _sim.DayAdvanced -= OnDay;
            _sim.Restored -= MarkDirty;
            _sim.GoalCompleted -= OnGoalCompleted;
            C.ContractRenewed -= OnContractRenewed;
            SubscribeSponsors(false);
            if (_sim.MainFacility != null) _sim.MainFacility.Changed -= MarkGoalDirty;
            if (_hud != null && _hud.build != null) _hud.build.StateChanged -= OnBuildStateChanged;
        }

        void MarkDirty() { _dirty = true; _goalDirty = true; }
        void MarkGoalDirty() => _goalDirty = true;
        void OnMoney(int balance, int delta, string reason) => MarkDirty();
        void OnDay(int day) => MarkDirty();

        void OnBuildStateChanged()
        {
            if (_hud.build.IsActive) Close();
        }

        // ------------------------------------------------------------------ Sponsor news (SPON-001)

        void SubscribeSponsors(bool on)
        {
            var b = C.Sponsors;
            if (on)
            {
                b.Signed += OnSponsorSigned; b.Warned += OnSponsorWarned; b.Recovered += OnSponsorRecovered;
                b.Left += OnSponsorLeft; b.Ended += OnSponsorEnded; b.TargetMet += OnSponsorTarget;
            }
            else
            {
                b.Signed -= OnSponsorSigned; b.Warned -= OnSponsorWarned; b.Recovered -= OnSponsorRecovered;
                b.Left -= OnSponsorLeft; b.Ended -= OnSponsorEnded; b.TargetMet -= OnSponsorTarget;
            }
        }

        void OnSponsorSigned(Sponsor s, int bonus)
        {
            ClubAudio.Ui(Sfx.UiCash);
            Toast(bonus > 0 ? $"Signed {s.Name}: ${s.Pay}/day  +${bonus:N0} now" : $"Renewed {s.Name}: ${s.Pay}/day");
            MarkDirty();
        }

        void OnSponsorWarned(Sponsor s)
        {
            ClubAudio.Ui(Sfx.UiError);
            Toast($"{s.Name} will leave in {Math.Max(0, s.LeaveDay - _sim.Day)} days: reputation below {s.MinReputation}");
            MarkDirty();
        }

        void OnSponsorRecovered(Sponsor s) { Toast($"{s.Name} stays: reputation is back above {s.MinReputation}"); MarkDirty(); }
        void OnSponsorLeft(Sponsor s) { ClubAudio.Ui(Sfx.UiError); Toast($"{s.Name} left: reputation too low"); MarkDirty(); }

        void OnSponsorEnded(Sponsor s, bool renewalOffered)
        {
            Toast(renewalOffered ? $"{s.Name}'s contract ended: renewal offer in CLUB → Sponsors" : $"{s.Name}'s contract ended");
            MarkDirty();
        }

        void OnSponsorTarget(Sponsor s, int bonus)
        {
            ClubAudio.Ui(Sfx.UiGoal);
            Toast($"{s.Name}: target reached  +${bonus:N0}");
            MarkDirty();
        }

        void OnContractRenewed(string name, int oldWage, int newWage)
        {
            if (_hud != null) _hud.Toast($"New contract: {name}  ${oldWage} → ${newWage} / day");
            MarkDirty();
        }

        /// <summary>"$40/day" plus, when the market rate differs, what the next contract will cost and when.</summary>
        string WageText(int wage, int market, int contractEndDay)
        {
            int days = Math.Max(0, contractEndDay - _sim.Day);
            if (market == wage) return $"${wage}/day";
            var c = market > wage ? Negative : Positive;
            return $"${wage}/day\n<size=16><color=#{Hex(c)}>→ ${market} in {days}d</color></size>";
        }

        void OnGoalCompleted(Goal g)
        {
            ClubAudio.Ui(Sfx.UiGoal);
            if (_hud != null) _hud.Toast($"Goal complete: {g.Title}   +${g.Reward:N0}");
            MarkDirty();
        }

        void Update()
        {
            UpdateCard();
            if (_goalDirty) { _goalDirty = false; RefreshGoal(); }
            // Hidden in build mode, while this window is open and when all goals are done.
            bool show = _sim.CurrentGoal != null && !IsOpen && (_hud == null || _hud.build == null || !_hud.build.IsActive);
            if (show != _goalShown) { _goalShown = show; _goal.SetActive(show); }
            bool alert = _alertWanted && !IsOpen && (_hud == null || ((_hud.build == null || !_hud.build.IsActive) && !_hud.IsPanelOpen));
            if (alert != _alertShown) { _alertShown = alert; _alert.SetActive(alert); }
            if (alert) // sit just below the goal widget (its height changes with the hint text)
            {
                var g = (RectTransform)_goal.transform;
                float y = _goalShown ? g.anchoredPosition.y - g.rect.height - 8f : -70f;
                ((RectTransform)_alert.transform).anchoredPosition = new Vector2(0f, y);
            }
            if (!IsOpen) return;
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) { Close(); return; }
            if (_dirty) { _dirty = false; Rebuild(); }
        }

        // ------------------------------------------------------------------ Open / close

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open(_tab);
        }

        public void Open(Tab tab)
        {
            if (_window == null) return;
            HideCard();
            if (_hud != null && _hud.build != null && _hud.build.IsActive) _hud.build.SetActive(false);
            if (_hud != null) _hud.HidePanel();
            _tab = tab;
            _window.SetActive(true);
            _dirty = true;
        }

        public void Close()
        {
            if (_window != null) _window.SetActive(false);
        }

        // ------------------------------------------------------------------ Person card (HAP-005)

        void BuildCard(Transform root)
        {
            var img = Img("PersonCard", root, new Color(PanelBg.r, PanelBg.g, PanelBg.b, 0.97f));
            _card = img.gameObject;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 24f);
            rt.sizeDelta = new Vector2(680f, 0f);
            var h = _card.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(16, 16, 14, 14); h.spacing = 14;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            _card.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _cardFace = Img("Face", rt, Color.white);
            _cardFace.preserveAspect = true;
            Size(_cardFace.gameObject, 64, 64);

            var col = NewRect("Text", rt);
            col.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            var v = col.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 3; v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            _cardTitle = Txt("Title", col, 16, TextAnchor.UpperLeft, FontStyle.Bold, Muted);
            _cardReason = Txt("Reason", col, 21, TextAnchor.UpperLeft, FontStyle.Bold, Color.white);
            _cardEffect = Txt("Effect", col, 15, TextAnchor.UpperLeft, FontStyle.Italic, Muted);

            _cardFix = Btn("Fix", rt, "Fix", 17, ButtonBlue, OnCardFix, out _cardFixLabel);
            var le = _cardFix.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = le.minWidth = 150; le.preferredHeight = 56;
            _card.SetActive(false);
        }

        void OnPersonTapped(Person p)
        {
            if (p == null) { HideCard(); return; }
            if (IsOpen) return;
            _cardPerson = p;
            _cardUntil = Time.unscaledTime + CardSeconds;
            _cardNextRefresh = 0f;
            _card.SetActive(true);
            UpdateCard();
        }

        void HideCard()
        {
            _cardPerson = null;
            if (_card != null) _card.SetActive(false);
        }

        void UpdateCard()
        {
            if (_cardPerson == null) return;
            bool building = _hud != null && _hud.build != null && _hud.build.IsActive;
            if (_cardPerson.Current == Person.State.Pooled || building || Time.unscaledTime > _cardUntil) { HideCard(); return; }
            if (Time.unscaledTime < _cardNextRefresh) return;
            _cardNextRefresh = Time.unscaledTime + 0.4f;

            var p = _cardPerson;
            var r = life != null ? life.ReasonFor(p) : p.Reason;
            _cardFace.sprite = life != null ? life.SpriteFor(r.mood) : null;
            _cardTitle.text = $"{RoleName(p.Role)}  ·  {p.DisplayName ?? "Guest"}";
            _cardReason.text = r.text ?? "…";
            _cardReason.color = r.mood == Mood.Unhappy ? Negative : r.mood == Mood.Neutral ? Warning : Positive;
            _cardEffect.text = EffectText(r);
            _cardFixKind = r.fix;
            _cardFix.gameObject.SetActive(r.fix != MoodFix.None);
            _cardFixLabel.text = FixLabel(r.fix);
        }

        string EffectText(MoodReason r)
        {
            var hall = _sim.MainFacility;
            if (r.factor != HappinessCause.None && hall != null)
            {
                float impact = Happiness.FactorImpact(hall.EvaluateHappiness(), r.factor, hall.Definition.happiness ?? new HappinessSettings());
                string who = r.factor == HappinessCause.VisitPrice ? "visitor" : "member";
                return impact >= 0.5f
                    ? $"Why it matters: {Happiness.FactorName(r.factor)} cost every {who} −{impact:0} happiness"
                    : $"Why it matters: {Happiness.FactorName(r.factor)} — small effect so far";
            }
            return r.effect ?? "";
        }

        static string RoleName(MoodRole role)
        {
            switch (role)
            {
                case MoodRole.Visitor: return "Visitor";
                case MoodRole.Squad: return "Squad player";
                case MoodRole.ClubCoach: return "Club coach";
                case MoodRole.PerformanceCoach: return "Performance coach";
                default: return "Member";
            }
        }

        static string FixLabel(MoodFix fix)
        {
            switch (fix)
            {
                case MoodFix.HallPanel: return "Hall panel";
                case MoodFix.Shop: return "SHOP";
                case MoodFix.EditHall: return "EDIT HALL";
                case MoodFix.Club: return "CLUB";
                default: return "";
            }
        }

        void OnCardFix()
        {
            var role = _cardPerson != null ? _cardPerson.Role : MoodRole.Member;
            var fix = _cardFixKind;
            HideCard();
            switch (fix)
            {
                case MoodFix.HallPanel: if (_hud != null) _hud.ShowPanel(); break;
                case MoodFix.Shop: if (buildUI != null) buildUI.SetShopOpen(true); break;
                case MoodFix.EditHall: if (buildUI != null) buildUI.StartEdit(); break;
                case MoodFix.Club: Open(role == MoodRole.Squad ? Tab.Squad : Tab.Staff); break;
            }
        }

        // ------------------------------------------------------------------ Goal widget

        void BuildGoalWidget(Transform root)
        {
            var img = Img("GoalWidget", root, PanelBg);
            _goal = img.gameObject;
            var rt = img.rectTransform;
            // Top centre: clear of the hall panel (left), SHOP / zoom (right) and the toast (below).
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1);
            rt.anchoredPosition = new Vector2(0, -70);
            rt.sizeDelta = new Vector2(560, 0);
            VerticalPanel(img, 14, 4);

            var head = Row("Head", rt, 8);
            _goalTitle = Txt("Title", head.transform, 19, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white);
            _goalTitle.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            _goalStatus = Txt("Status", head.transform, 17, TextAnchor.MiddleRight, FontStyle.Bold, Gold);
            Size(_goalStatus.gameObject, 120, 26);
            _goalFill = ProgressBar("Progress", rt, 530, 8, Accent, out _);
            _goalHint = Txt("Hint", rt, 15, TextAnchor.UpperLeft, FontStyle.Normal, Muted);
        }

        void BuildAlert(Transform root)
        {
            var btn = Btn("MembersAlert", root, "", 17, new Color(0.45f, 0.1f, 0.1f, 0.95f), () => _alertAction?.Invoke(), out _alertText);
            _alert = btn.gameObject;
            var rt = (RectTransform)_alert.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1);
            rt.sizeDelta = new Vector2(760, 64);
            _alertText.alignment = Align(TextAnchor.MiddleLeft);
            _alertText.fontStyle = FontStyles.Normal;
            // A sentence, not a button label: wrap to two lines instead of shrinking (DR-031 SingleLine).
            _alertText.enableAutoSizing = false;
            _alertText.fontSize = MinTextSize;
            _alertText.textWrappingMode = TextWrappingModes.Normal;
            _alertText.overflowMode = TextOverflowModes.Overflow;
            _alert.SetActive(false);
            _alertShown = false;
        }

        /// <summary>
        /// Alert bar: "members are leaving" with the main cause and fix, tap opens the hall panel (HAP-003); otherwise a
        /// sponsor about to leave, tap opens the Sponsors tab (SPON-001).
        /// </summary>
        void RefreshAlert()
        {
            var hall = _sim.MainFacility;
            if (hall != null && hall.MembersAtRisk)
            {
                _alertWanted = true;
                var problem = hall.DiagnoseMembers();
                string head = hall.LastDayLeft > 0 ? $"<b>{hall.LastDayLeft} member{(hall.LastDayLeft == 1 ? "" : "s")} left yesterday.</b>" : "<b>Members are getting unhappy.</b>";
                _alertText.text = $"{head} {(problem.advice ?? "Check the Training Hall panel.")}";
                _alertAction = () => { if (_hud != null) _hud.ShowPanel(); };
                return;
            }
            Sponsor soonest = null;
            foreach (var s in C.Sponsors.Active) if (s.Warned && (soonest == null || s.LeaveDay < soonest.LeaveDay)) soonest = s;
            _alertWanted = soonest != null;
            if (soonest == null) return;
            int days = Math.Max(0, soonest.LeaveDay - _sim.Day);
            _alertText.text = $"<b>{soonest.Name} leaves in {days} day{(days == 1 ? "" : "s")}:</b> reputation {C.Reputation:0} is below their minimum {soonest.MinReputation}.";
            _alertAction = () => Open(Tab.Sponsors);
        }

        void RefreshGoal()
        {
            RefreshAlert();
            if (_goal == null) return;
            var g = _sim.CurrentGoal;
            if (g == null) return;
            _goalTitle.text = $"<color=#{Hex(Accent)}>GOAL {C.GoalIndex + 1}/{Goals.All.Count}</color>  {g.Title}";
            _goalStatus.text = g.Status(_sim);
            SetFill(_goalFill, g.Progress(_sim));
            _goalHint.text = $"{g.Hint}  <color=#{Hex(Gold)}>Reward ${g.Reward:N0}</color>";
        }

        // ------------------------------------------------------------------ Window

        void BuildWindow(Transform root)
        {
            // Opaque: with linear colour space the 92 % panel colour lets the bright hall show through behind dense lists.
            var img = Img("ClubWindow", root, new Color(PanelBg.r, PanelBg.g, PanelBg.b, 1f));
            _window = img.gameObject;
            var rt = img.rectTransform;
            Place(rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -20), new Vector2(1240, 820));
            var v = _window.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(24, 24, 18, 22); v.spacing = 12;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;

            var header = Row("Header", rt, 12);
            var title = SingleLine(Txt("Title", header.transform, 30, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white));
            title.text = "CLUB";
            Size(title.gameObject, 110, 44);
            title.GetComponent<LayoutElement>().minWidth = 110; // was squeezed to "CLU/B" by the subtitle
            _tabImages = new Image[TabNames.Length];
            for (int i = 0; i < TabNames.Length; i++)
            {
                var t = (Tab)i;
                var b = Btn($"Tab_{TabNames[i]}", header.transform, TabNames[i], 18, ButtonDark, () => { _tab = t; _dirty = true; }, out _);
                Size(b.gameObject, 150, 48);
                _tabImages[i] = b.GetComponent<Image>();
            }
            NewRect("Spacer", header.transform).gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            var close = Btn("Close", header.transform, "X", 22, ButtonDark, Close, out _, Sfx.UiBack);
            Size(close.gameObject, 48, 48);
            // Reputation · wages · money on their own line (the header row has no room for them).
            _subtitle = SingleLine(Txt("Subtitle", rt, 18, TextAnchor.MiddleLeft, FontStyle.Normal, Muted));
            Separator(rt);

            _content = NewRect("Content", rt);
            var le = _content.gameObject.AddComponent<LayoutElement>();
            le.flexibleHeight = 1;
            var cv = _content.gameObject.AddComponent<VerticalLayoutGroup>();
            cv.spacing = 6;
            cv.childControlWidth = cv.childControlHeight = true;
            cv.childForceExpandWidth = true; cv.childForceExpandHeight = false;
        }

        void Rebuild()
        {
            for (int i = 0; i < _tabImages.Length; i++) _tabImages[i].color = (int)_tab == i ? Accent : ButtonDark;
            for (int i = _content.childCount - 1; i >= 0; i--)
            {
                var child = _content.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
            int money = _sim.Ledger.Money;
            _subtitle.text = $"Reputation <color=#{Hex(Gold)}>{C.Reputation:0}</color> ({Club.ReputationTitle(C.Reputation)})   ·   " +
                             $"Wages ${C.DailyWages:N0}/day   ·   <color=#{Hex(money < 0 ? Negative : Gold)}>${money:N0}</color>";
            switch (_tab)
            {
                case Tab.Staff: BuildStaff(); break;
                case Tab.Squad: BuildSquad(); break;
                case Tab.Sponsors: BuildSponsors(); break;
                case Tab.Finance: BuildFinance(); break;
                case Tab.Trends: BuildTrends(); break;
                default: BuildReputation(); break;
            }
        }

        // ------------------------------------------------------------------ Staff

        void BuildStaff()
        {
            int level = _sim.HallLevel;
            Heading($"YOUR COACHES  ({C.Coaches.Count}/{C.CoachSlots(level)} slots — more with hall upgrades)");
            if (C.Coaches.Count == 0) Note("No coaches yet. A club coach makes members happier; a performance coach trains your squad.");
            else Note("In the hall: coaches wear red. Club coaches visit member tables; performance coaches stand beside the squad's table.");
            foreach (var c in C.Coaches)
            {
                var row = NewRow();
                Cell(row, c.Name, 210, 18, FontStyle.Bold, Color.white);
                Cell(row, C.Role(c.Role).title, 170, 17, FontStyle.Normal, Muted);
                Stars(row, c.Stars);
                Cell(row, WageText(c.Wage, C.MarketWage(c), c.ContractEndDay), 150, 17, FontStyle.Normal, Color.white);
                Cell(row, CoachEffect(c), 250, 15, FontStyle.Normal, Muted);
                Flex(row);
                int pay = C.CoachSeverance(c);
                int id = c.Id;
                SmallButton(row, $"Let go  ${pay:N0}", 170, ButtonDark, _sim.Ledger.CanAfford(pay), () =>
                {
                    if (!_sim.TryDismissCoach(id, out string reason)) Toast(reason);
                });
            }

            Gap(10);
            int days = Math.Max(0, C.NextRefreshDay - _sim.Day);
            Heading($"AVAILABLE COACHES  (new candidates in {days} day{(days == 1 ? "" : "s")} · best rating now {C.MaxCandidateStars}/5, higher with reputation)");
            if (C.CoachCandidates.Count == 0) Note("Everyone has been hired. New candidates arrive next week.");
            foreach (var c in C.CoachCandidates)
            {
                var row = NewRow();
                Cell(row, c.Name, 210, 18, FontStyle.Bold, Color.white);
                Cell(row, C.Role(c.Role).title, 170, 17, FontStyle.Normal, Muted);
                Stars(row, c.Stars);
                Cell(row, $"${c.Wage}/day", 100, 17, FontStyle.Normal, Color.white);
                bool can = C.CanHire(c, level, _sim.Ledger, out string reason);
                Cell(row, can ? C.Role(c.Role).description : reason, 300, 15, FontStyle.Normal, can ? Muted : Warning);
                Flex(row);
                int id = c.Id;
                SmallButton(row, $"Hire  ${C.CoachSigningFee(c):N0}", 170, ButtonBlue, can, () =>
                {
                    if (_sim.TryHireCoach(id, out string r)) { ClubAudio.Ui(Sfx.UiCash); Toast($"Hired {c.Name}"); }
                    else { ClubAudio.Ui(Sfx.UiError); Toast(r); }
                });
            }
        }

        string CoachEffect(Coach c)
        {
            if (c.Role == CoachRole.Performance)
            {
                int n = 0;
                foreach (var p in C.Players) if (p.CoachId == c.Id) n++;
                return $"Training {n}/{C.Settings.performanceCoach.capacity} players (×{C.Settings.coachFactorBase + C.Settings.coachFactorPerStar * c.Stars:0.0} speed)";
            }
            int members = _sim.MainFacility?.Members ?? 0;
            return $"Covers {C.Settings.clubCoach.capacity} members · club bonus +{C.CoachingBonus(members):0} happiness";
        }

        // ------------------------------------------------------------------ Squad

        void BuildSquad()
        {
            float quality = _sim.MainFacility?.TrainingQuality ?? 1f;
            Heading($"SQUAD  ({C.Players.Count}/{C.Settings.maxPlayers})   ·   hall training quality ×{quality:0.00}");
            if (C.Players.Count == 0) Note("No squad players yet. Skilled players raise the club's reputation, which brings more members and higher fair prices.");
            else Note("In the hall: squad players wear blue and train in pairs (a lone player trains with the performance coach).");
            foreach (var p in C.Players)
            {
                var row = NewRow();
                Cell(row, p.Name, 200, 18, FontStyle.Bold, Color.white);
                Cell(row, $"Age {p.Age}", 70, 16, FontStyle.Normal, Muted);
                SkillBar(row, p.Skill, p.Potential);
                Cell(row, $"<color=#{Hex(Positive)}>+{C.DailyGain(p, quality):0.00}</color>/day", 110, 16, FontStyle.Normal, Color.white);
                var coach = p.CoachId != 0 ? C.FindCoach(p.CoachId) : null;
                Cell(row, coach != null ? $"Coach: {coach.Name}" : (p.Skill >= p.Potential - 0.01f ? "At potential" : "Trains alone (slow)"),
                     150, 15, FontStyle.Normal, coach != null ? Muted : Warning);
                Cell(row, WageText(p.Wage, C.MarketWage(p), p.ContractEndDay), 160, 16, FontStyle.Normal, Color.white);
                Flex(row);
                int id = p.Id;
                SmallButton(row, "Release", 120, ButtonDark, true, () => { _sim.TryReleasePlayer(id); });
            }

            Gap(10);
            int days = Math.Max(0, C.NextRefreshDay - _sim.Day);
            Heading($"SCOUTED PLAYERS  (new in {days} day{(days == 1 ? "" : "s")} · better prospects with reputation)");
            if (C.PlayerCandidates.Count == 0) Note("All prospects signed. The scout reports again next week.");
            foreach (var p in C.PlayerCandidates)
            {
                var row = NewRow();
                Cell(row, p.Name, 200, 18, FontStyle.Bold, Color.white);
                Cell(row, $"Age {p.Age}", 70, 16, FontStyle.Normal, Muted);
                SkillBar(row, p.Skill, p.Potential);
                Cell(row, $"${p.Wage}/day", 80, 16, FontStyle.Normal, Color.white);
                bool can = C.CanSign(p, _sim.Ledger, out string reason);
                Cell(row, can ? "" : reason, 270, 15, FontStyle.Normal, Warning);
                Flex(row);
                int id = p.Id;
                SmallButton(row, $"Sign  ${C.PlayerSigningFee(p):N0}", 170, ButtonBlue, can, () =>
                {
                    if (_sim.TrySignPlayer(id, out string r)) { ClubAudio.Ui(Sfx.UiCash); Toast($"Signed {p.Name}"); }
                    else { ClubAudio.Ui(Sfx.UiError); Toast(r); }
                });
            }
        }

        // ------------------------------------------------------------------ Sponsors (SPON-001)

        void BuildSponsors()
        {
            var book = C.Sponsors;
            float rep = C.Reputation;
            int slots = book.Slots(rep);
            var ctx = C.SponsorContext(_sim.MainFacility);
            Heading($"YOUR SPONSORS  ({book.Active.Count}/{slots} slot{(slots == 1 ? "" : "s")} · 1 Local, 2 Regional, 3 National)   ·   ${book.DailyIncome:N0}/day");
            if (book.Active.Count == 0)
                Note(slots == 0
                    ? $"Sponsors need reputation {book.Settings.tiers[0].minReputation}. Reputation grows with hall level, happy members, squad skill and coaches."
                    : "No sponsors yet. Sign an offer below: sponsors pay every day while the club's reputation stays at their minimum or above.");
            else Note($"Sponsors pay every day. If reputation falls below a sponsor's minimum they warn you, then leave after {book.Settings.warningDays} days.");
            foreach (var s in book.Active)
            {
                var row = NewRow();
                Cell(row, s.Name, 250, 18, FontStyle.Bold, Color.white);
                Cell(row, book.TierOf(s).title, 110, 17, FontStyle.Normal, Muted);
                Cell(row, $"${s.Pay}/day", 90, 17, FontStyle.Normal, Color.white);
                Cell(row, $"{Math.Max(0, s.EndDay - _sim.Day)} days left", 120, 17, FontStyle.Normal, Muted);
                Cell(row, TargetText(s, ctx), 300, 16, FontStyle.Normal, s.TargetDone && s.TargetKind != SponsorTargetKind.None ? Positive : Muted);
                Flex(row);
                Cell(row, s.Warned ? $"Leaves in {Math.Max(0, s.LeaveDay - _sim.Day)} days: reputation {rep:0} < {s.MinReputation}" : $"Min reputation {s.MinReputation}",
                     230, 16, s.Warned ? FontStyle.Bold : FontStyle.Normal, s.Warned ? Negative : Muted, TextAnchor.MiddleRight);
            }

            Gap(10);
            int days = Math.Max(0, C.NextRefreshDay - _sim.Day);
            Heading($"OFFERS  (new offers in {days} day{(days == 1 ? "" : "s")} · better offers with reputation)");
            if (book.Offers.Count == 0) Note(slots == 0 ? "No company knows the club yet." : "No offers right now. New ones arrive next week.");
            foreach (var o in book.Offers)
            {
                var row = NewRow();
                Cell(row, o.Renewal ? $"{o.Name}  <size=16><color=#{Hex(Muted)}>renewal</color></size>" : o.Name, 250, 18, FontStyle.Bold, Color.white);
                Cell(row, book.TierOf(o).title, 110, 17, FontStyle.Normal, Muted);
                Cell(row, $"${o.Pay}/day", 90, 17, FontStyle.Normal, Color.white);
                Cell(row, $"{o.ContractDays} days", 120, 17, FontStyle.Normal, Muted);
                bool can = book.CanSign(o, _sim.Day, rep, out string reason);
                Cell(row, can ? TargetText(o, ctx) : reason, 240, 16, FontStyle.Normal, can ? Muted : Warning);
                Flex(row);
                int id = o.Id;
                SmallButton(row, "No thanks", 120, ButtonDark, true, () => _sim.DeclineSponsor(id), Sfx.UiBack);
                SmallButton(row, o.SigningBonus > 0 ? $"Sign  +${o.SigningBonus:N0}" : "Renew", 160, ButtonBlue, can, () =>
                {
                    if (!_sim.TrySignSponsor(id, out string r)) { ClubAudio.Ui(Sfx.UiError); Toast(r); }
                });
            }
        }

        string TargetText(Sponsor s, SponsorContext ctx)
        {
            if (s.TargetKind == SponsorTargetKind.None) return "No bonus target";
            string what = s.TargetKind == SponsorTargetKind.Members ? $"Reach {s.TargetValue} members"
                        : s.TargetKind == SponsorTargetKind.SquadSkill ? $"Squad player at skill {s.TargetValue}"
                        : $"Reputation {s.TargetValue}";
            if (s.TargetDone) return $"{what}: bonus paid";
            return $"Bonus +${s.TargetBonus(C.Sponsors.Settings):N0}: {what} (now {ctx.Value(s.TargetKind):0})";
        }

        // ------------------------------------------------------------------ Finance

        void BuildFinance()
        {
            var fin = _sim.Ledger.Finance;
            var last = fin.LastDay ?? new DayFinance();
            var week = fin.Total(7);
            Heading($"INCOME & COSTS   (last day · last {Math.Max(1, week.Day)} days)");

            var head = NewRow();
            Cell(head, "", 300, 16, FontStyle.Bold, Muted);
            Cell(head, "Last day", 160, 16, FontStyle.Bold, Muted, TextAnchor.MiddleRight);
            Cell(head, "Last 7 days", 180, 16, FontStyle.Bold, Muted, TextAnchor.MiddleRight);
            foreach (var cat in FinanceHistory.IncomeCategories) MoneyRow(FinanceHistory.Label(cat), last.Get(cat), week.Get(cat), false);
            foreach (var cat in FinanceHistory.ExpenseCategories) MoneyRow(FinanceHistory.Label(cat), last.Get(cat), week.Get(cat), false);
            MoneyRow("Net", last.Net, week.Net, true);

            Gap(8);
            Heading("NET PER DAY  (last 30 days)");
            NetChart(fin);
            var hall = _sim.MainFacility;
            if (hall != null)
                Note($"Running costs now: upkeep ${hall.Current.upkeepPerDay:N0} + wages ${C.DailyWages:N0} per day. Purchases count on the day they are made.");
        }

        void MoneyRow(string label, int lastDay, int week, bool total)
        {
            if (!total && lastDay == 0 && week == 0) return;
            var row = NewRow(total ? RowHeight : 32f);
            var style = total ? FontStyle.Bold : FontStyle.Normal;
            Cell(row, label, 300, total ? 19 : 17, style, total ? Color.white : Muted);
            Cell(row, Signed(lastDay), 160, total ? 19 : 17, style, lastDay >= 0 ? Positive : Negative, TextAnchor.MiddleRight);
            Cell(row, Signed(week), 180, total ? 19 : 17, style, week >= 0 ? Positive : Negative, TextAnchor.MiddleRight);
        }

        static string Signed(int v) => v == 0 ? "$0" : $"{(v > 0 ? "+" : "-")}${Mathf.Abs(v):N0}";

        void NetChart(FinanceHistory fin)
        {
            var chart = NewRect("NetChart", _content);
            chart.gameObject.AddComponent<LayoutElement>().preferredHeight = 120;
            var bg = chart.gameObject.AddComponent<Image>();
            bg.color = new Color(1, 1, 1, 0.04f);
            var days = fin.Days;
            if (days.Count == 0) return;
            int max = 1;
            foreach (var d in days) max = Math.Max(max, Mathf.Abs(d.Net));
            float slot = 1f / FinanceHistory.MaxDays;
            for (int i = 0; i < days.Count; i++)
            {
                int net = days[i].Net;
                float h = 0.5f * Mathf.Abs(net) / max;
                var bar = Img("Bar", chart, net >= 0 ? Positive : Negative).rectTransform;
                float x0 = (FinanceHistory.MaxDays - days.Count + i) * slot;
                bar.anchorMin = new Vector2(x0 + slot * 0.15f, net >= 0 ? 0.5f : 0.5f - h);
                bar.anchorMax = new Vector2(x0 + slot * 0.85f, net >= 0 ? 0.5f + h : 0.5f);
                bar.offsetMin = bar.offsetMax = Vector2.zero;
            }
            var zero = Img("Zero", chart, new Color(1, 1, 1, 0.25f)).rectTransform;
            zero.anchorMin = new Vector2(0, 0.5f); zero.anchorMax = new Vector2(1, 0.5f);
            zero.offsetMin = new Vector2(0, -1); zero.offsetMax = new Vector2(0, 1);
        }

        // ------------------------------------------------------------------ Trends (HAP-003)

        void BuildTrends()
        {
            var days = _sim.History.Days;
            var hall = _sim.MainFacility;
            if (days.Count == 0) { Heading("TRENDS"); Note("Charts appear after the first day."); return; }
            var last = days[days.Count - 1];
            int joined = 0, left = 0;
            for (int i = Math.Max(0, days.Count - 7); i < days.Count; i++) { joined += days[i].Joined; left += days[i].Left; }

            Heading($"MEMBERS  ·  {last.Members} today, optimal {last.Capacity} (line)  ·  last 7 days <color=#{Hex(Positive)}>+{joined}</color> / <color=#{Hex(left > 0 ? Negative : Muted)}>-{left}</color>");
            float maxRatio = 1f; // scale so overbooked days show above the optimal line (HAP-006)
            foreach (var d in days) if (d.Capacity > 0) maxRatio = Mathf.Max(maxRatio, d.Members / (float)d.Capacity);
            BarChart(days, d => d.Capacity > 0 ? d.Members / (float)d.Capacity / maxRatio : 0f,
                     d => d.Members > d.Capacity ? Orange : d.Left > 0 ? Warning : Accent, threshold: 1f / maxRatio);
            Heading($"MEMBER HAPPINESS  ·  {last.MemberHappiness:0} today  ·  below 50 members start leaving");
            BarChart(days, d => d.MemberHappiness / 100f, d => HappinessColor(d.MemberHappiness), threshold: 0.5f);
            Heading($"REPUTATION  ·  {last.Reputation:0} ({Club.ReputationTitle(last.Reputation)})");
            BarChart(days, d => d.Reputation / 100f, d => Gold);

            if (hall != null)
            {
                var p = hall.DiagnoseMembers();
                Note(p.cause == HappinessCause.None
                    ? "Nothing is holding member happiness back much right now."
                    : $"Biggest drag on member happiness (−{p.impact:0}): {p.advice}.");
            }
        }

        /// <summary>One bar per recorded day (oldest left), values 0–1, optional dashed threshold line.</summary>
        void BarChart(System.Collections.Generic.IReadOnlyList<DayStats> days, Func<DayStats, float> value, Func<DayStats, Color> color, float threshold = -1f)
        {
            var chart = NewRect("Chart", _content);
            chart.gameObject.AddComponent<LayoutElement>().preferredHeight = 96;
            chart.gameObject.AddComponent<Image>().color = new Color(1, 1, 1, 0.04f);
            float slot = 1f / ClubHistory.MaxDays;
            for (int i = 0; i < days.Count; i++)
            {
                float v = Mathf.Clamp01(value(days[i]));
                var bar = Img("Bar", chart, color(days[i])).rectTransform;
                float x0 = (ClubHistory.MaxDays - days.Count + i) * slot;
                bar.anchorMin = new Vector2(x0 + slot * 0.15f, 0f);
                bar.anchorMax = new Vector2(x0 + slot * 0.85f, Mathf.Max(0.02f, v));
                bar.offsetMin = bar.offsetMax = Vector2.zero;
            }
            if (threshold >= 0f)
            {
                var line = Img("Threshold", chart, new Color(1f, 0.4f, 0.38f, 0.6f)).rectTransform;
                line.anchorMin = new Vector2(0f, threshold); line.anchorMax = new Vector2(1f, threshold);
                line.offsetMin = new Vector2(0f, -1f); line.offsetMax = new Vector2(0f, 1f);
            }
        }

        // ------------------------------------------------------------------ Reputation

        void BuildReputation()
        {
            float rep = C.Reputation;
            var b = C.EvaluateReputation(_sim.MainFacility);
            Heading("REPUTATION");
            var top = NewRow(56f);
            var big = Cell(top, $"{rep:0}", 110, 44, FontStyle.Bold, Gold);
            big.alignment = Align(TextAnchor.MiddleLeft);
            Cell(top, Club.ReputationTitle(rep), 220, 24, FontStyle.Bold, Color.white);
            var fill = ProgressBar("Bar", top.transform, 520, 16, Gold, out _);
            SetFill(fill, rep / 100f);
            string arrow = b.target > rep + 0.5f ? "rising" : b.target < rep - 0.5f ? "falling" : "steady";
            Cell(top, $"target {b.target:0} ({arrow})", 220, 18, FontStyle.Normal, Muted, TextAnchor.MiddleRight);
            Note($"Reputation moves {C.Settings.reputationDrift * 100f:0}% of the way to its target each day.");

            Gap(6);
            Heading("WHAT BUILDS IT");
            var s = C.Settings;
            PointsRow("Hall level", b.hallLevel, s.pointsPerHallLevel * 5, $"{s.pointsPerHallLevel:0} per level");
            PointsRow("Club size", b.size, s.maxSizePoints, $"full at {s.membersForFullSize} members");
            PointsRow("Member mood", b.mood, s.maxMoodPoints, "happy members talk; unhappy ones too (negative below 50)");
            PointsRow("Squad skill", b.squad, s.pointsPerSquadSkill * 100f, $"average of your best {s.squadPlayersCounted} players");
            PointsRow("Coaches", b.coaches, s.maxCoachPoints, $"{s.pointsPerCoachStar:0.#} per coach rating point");
            PointsRow("Overcrowding", b.crowding, 35f, $"members above optimal beyond {s.reputationFreeOverflow * 100f:0}% give the club a bad name");

            Gap(6);
            Heading("WHAT IT DOES");
            var e = C.EffectsFor(_sim.MainFacility?.Members ?? 0);
            Note($"+{(e.joinMultiplier - 1f) * 100f:0}% new members per day   ·   +{(e.visitorMultiplier - 1f) * 100f:0}% visitors   ·   " +
                 $"+{(e.priceMultiplier - 1f) * 100f:0}% fair fee and visit price   ·   coaches up to {C.MaxCandidateStars}/5 on the market   ·   better scouted players");
            Note("Fair prices rise with reputation, so members accept a higher fee: check the Training Hall panel.");
        }

        void PointsRow(string label, float points, float max, string hint)
        {
            var row = NewRow(36f);
            Cell(row, label, 200, 17, FontStyle.Normal, Color.white);
            var fill = ProgressBar("Bar", row.transform, 300, 12, points >= 0 ? Accent : Negative, out _);
            SetFill(fill, max > 0 ? Mathf.Abs(points) / max : 0f);
            Cell(row, $"{(points >= 0 ? "+" : "")}{points:0.0}", 90, 17, FontStyle.Bold, points >= 0 ? Color.white : Negative, TextAnchor.MiddleRight);
            Cell(row, hint, 520, 15, FontStyle.Normal, Muted);
        }

        // ------------------------------------------------------------------ Row helpers

        void Toast(string message) { if (_hud != null && !string.IsNullOrEmpty(message)) _hud.Toast(message); }

        void Heading(string text)
        {
            var t = Txt("Heading", _content, 17, TextAnchor.MiddleLeft, FontStyle.Bold, Accent);
            t.text = text;
            t.gameObject.AddComponent<LayoutElement>().preferredHeight = 30;
        }

        void Note(string text)
        {
            var t = Txt("Note", _content, 15, TextAnchor.UpperLeft, FontStyle.Italic, Muted);
            t.text = text;
        }

        void Gap(float h) => NewRect("Space", _content).gameObject.AddComponent<LayoutElement>().preferredHeight = h;

        HorizontalLayoutGroup NewRow(float height = RowHeight)
        {
            var row = Row("Row", _content, 12);
            var le = row.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.flexibleHeight = 0; // a force-expanding HorizontalLayoutGroup reports flexible 1, which would stretch rows to fill the window
            row.childControlHeight = true;
            row.childForceExpandHeight = true;
            return row;
        }

        static TMP_Text Cell(HorizontalLayoutGroup row, string text, float width, int size, FontStyle style, Color color,
                         TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            var t = Txt("Cell", row.transform, size, anchor, style, color);
            t.text = text;
            t.textWrappingMode = TextWrappingModes.Normal;
            var le = t.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.minWidth = width;
            return t;
        }

        static void Flex(HorizontalLayoutGroup row) => NewRect("Flex", row.transform).gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;

        static void SmallButton(HorizontalLayoutGroup row, string label, float width, Color color, bool interactable, Action onClick, Sfx? sound = Sfx.UiClick)
        {
            var b = Btn("Button", row.transform, label, 17, color, onClick, out _, sound);
            var le = b.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = le.minWidth = width;
            b.interactable = interactable;
            var colors = b.colors;
            colors.disabledColor = new Color(0.45f, 0.45f, 0.5f, 0.5f);
            b.colors = colors;
        }

        /// <summary>Rating as a 5-segment gold bar plus "n/5" (the legacy font has no star glyph).</summary>
        static void Stars(HorizontalLayoutGroup row, int stars)
        {
            var holder = NewRect("Stars", row.transform);
            var le = holder.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = le.minWidth = 130;
            var h = holder.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 4; h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            for (int i = 0; i < 5; i++)
            {
                var seg = Img("Seg", holder, i < stars ? Gold : new Color(1, 1, 1, 0.15f));
                Size(seg.gameObject, 14, 14);
            }
            var t = Txt("Value", holder, 16, TextAnchor.MiddleLeft, FontStyle.Bold, Gold);
            t.text = $"{stars}/5";
            Size(t.gameObject, 40, 24);
        }

        static void SkillBar(HorizontalLayoutGroup row, float skill, int potential)
        {
            var holder = NewRect("Skill", row.transform);
            var le = holder.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = le.minWidth = 250;
            var h = holder.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 8; h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            var t = Txt("Value", holder, 18, TextAnchor.MiddleRight, FontStyle.Bold, Color.white);
            t.text = $"{skill:0}";
            Size(t.gameObject, 36, 24);
            var bar = NewRect("Bar", holder);
            Size(bar.gameObject, 140, 12);
            bar.gameObject.AddComponent<Image>().color = new Color(1, 1, 1, 0.12f);
            var pot = Img("Potential", bar, new Color(UIKit.Accent.r, UIKit.Accent.g, UIKit.Accent.b, 0.3f)).rectTransform;
            SetFill(pot, potential / 100f);
            var fill = Img("Fill", bar, Accent).rectTransform;
            SetFill(fill, skill / 100f);
            var pt = Txt("Potential", holder, 14, TextAnchor.MiddleLeft, FontStyle.Normal, Muted);
            pt.text = $"/{potential}";
            Size(pt.gameObject, 44, 24);
        }
    }
}
