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
        public enum Tab { Staff, Squad, League, Clubs, Sponsors, Region, Finance, Reputation, Trends }
        static readonly string[] TabNames = { "Staff", "Squad", "League", "Clubs", "Sponsors", "Region", "Finance", "Reputation", "Trends" };
        int _clubPage = -1; // DR-035: rival club shown in the Clubs tab (-1 = the list)
        string _localityPage;   // LOC-001: locality shown in the Region tab (null = the list)
        string _confirmLeave;   // LOC-001: hall whose Sell / Give notice button waits for a second tap
        int _movingCoach = -1;  // LOC-001: coach whose "send to" choices are shown in the Staff tab

        [Tooltip("People in the hall (tap → person card). Set by GameBootstrap.")]
        public ClubLifeDirector life;
        [Tooltip("Shop / edit for the card's fix button. Set by GameBootstrap.")]
        public BuildUI buildUI;

        ClubSimulation _sim;
        TrainingHallUI _hud;

        // Person card (HAP-005)
        GameObject _card;
        Image _cardFace;
        TMP_Text _cardTitle, _cardReason, _cardEffect, _cardFixLabel, _cardTraining;
        GameObject _cardTrainingRow; Image _cardFaultIcon; // ART-017
        Button _cardFix;
        Person _cardPerson;
        MoodFix _cardFixKind;
        float _cardUntil, _cardNextRefresh;
        const float CardSeconds = 8f;
        Club C => _sim.Club;

        GameObject _window, _goal, _alert, _rename;
        TMP_InputField _renameInput;
        TMP_Text _renameError;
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

        /// <summary>Rebuilds the open tab next frame (CHAR-010: kit colours named in its notes).</summary>
        public void Refresh() => _dirty = true;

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
            BuildRename(root);
            BuildCard(root);
            _window.SetActive(false);
            if (life != null) life.PersonTapped += OnPersonTapped;

            C.Changed += MarkDirty;
            _sim.Ledger.MoneyChanged += OnMoney;
            _sim.DayAdvanced += OnDay;
            _sim.Restored += MarkDirty;
            _sim.GoalCompleted += OnGoalCompleted;
            C.ContractRenewed += OnContractRenewed;
            C.CoachUnhappy += OnCoachUnhappy; C.CoachStays += OnCoachStays; C.CoachQuit += OnCoachQuit;
            C.PlayerUnhappy += OnPlayerUnhappy; C.PlayerStays += OnPlayerStays; C.PlayerLeft += OnPlayerLeft; // PLAYER-002
            C.PlayerRetiring += OnPlayerRetiring; C.PlayerRetired += OnPlayerRetired;
            _sim.HallsChanged += MarkDirty;
            SubscribeSponsors(true);
            SponsorBannerView.Attach(C);
            ClubSignView.Attach(C); // SITE-001: the club's name on the sign by the car park
            SponsorVisibility.Attach(C); // DR-035: every sponsor on walls and separator boards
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
            C.CoachUnhappy -= OnCoachUnhappy; C.CoachStays -= OnCoachStays; C.CoachQuit -= OnCoachQuit;
            C.PlayerUnhappy -= OnPlayerUnhappy; C.PlayerStays -= OnPlayerStays; C.PlayerLeft -= OnPlayerLeft;
            C.PlayerRetiring -= OnPlayerRetiring; C.PlayerRetired -= OnPlayerRetired;
            _sim.HallsChanged -= MarkDirty;
            SubscribeSponsors(false);
            if (_sim.MainFacility != null) _sim.MainFacility.Changed -= MarkGoalDirty;
            if (_hud != null && _hud.build != null) _hud.build.StateChanged -= OnBuildStateChanged;
        }

        void MarkDirty() { _dirty = true; _goalDirty = true; }
        void MarkGoalDirty() => _goalDirty = true;
        /// <summary>
        /// Money changes all the time (income ticks): the money line updates at once, the page (affordable buttons) at most
        /// every few seconds. Rebuilding it on every tick destroyed the buttons between a tap's press and release, so
        /// Hire / Let go / Move often did nothing (phone test).
        /// </summary>
        void OnMoney(int balance, int delta, string reason) { _moneyDirty = true; _goalDirty = true; }

        bool _moneyDirty;
        float _nextMoneyRebuild, _pointerHeldUntil;
        const float MoneyRebuildSeconds = 3f;
        void OnDay(int day)
        {
            MarkDirty();
            // MATCH-001: a home match in the tournament hall is shown over 3 days; its result comes once it has been played out.
            for (int i = _heldMatches.Count - 1; i >= 0; i--)
                if (day >= MatchDayModel.ResultDay(_heldMatches[i].m.Day)) { var (m, money) = _heldMatches[i]; _heldMatches.RemoveAt(i); MatchToast(m, money); }
            // MATCH-003: so does a hosted tournament.
            for (int i = _heldTournaments.Count - 1; i >= 0; i--)
                if (day >= MatchDayModel.ResultDay(_heldTournaments[i].t.Day)) { var (t, prize) = _heldTournaments[i]; _heldTournaments.RemoveAt(i); TournamentToast(t, prize); }
        }

        readonly System.Collections.Generic.List<(TournamentResult t, int prize)> _heldTournaments = new System.Collections.Generic.List<(TournamentResult, int)>();

        readonly System.Collections.Generic.List<(MatchResult m, int money)> _heldMatches = new System.Collections.Generic.List<(MatchResult, int)>();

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
                b.Left += OnSponsorLeft; b.Ended += OnSponsorEnded; b.TargetMet += OnSponsorTarget; b.Offered += OnSponsorOffered;
                _sim.League.MatchPlayed += OnMatchPlayed; _sim.League.SeasonEnded += OnSeasonEnded; _sim.League.TournamentPlayed += OnTournament;
            }
            else
            {
                b.Signed -= OnSponsorSigned; b.Warned -= OnSponsorWarned; b.Recovered -= OnSponsorRecovered;
                b.Left -= OnSponsorLeft; b.Ended -= OnSponsorEnded; b.TargetMet -= OnSponsorTarget; b.Offered -= OnSponsorOffered;
                _sim.League.MatchPlayed -= OnMatchPlayed; _sim.League.SeasonEnded -= OnSeasonEnded; _sim.League.TournamentPlayed -= OnTournament;
            }
        }

        // LOC-001 Q3: coach morale news.
        void OnCoachUnhappy(Coach c)
        {
            ClubAudio.Ui(Sfx.UiError);
            Toast($"{c.Name} is unhappy (morale {c.Morale:0}) and quits on day {c.QuitDay} unless kept at home");
            MarkDirty();
        }
        void OnCoachStays(Coach c) { Toast($"{c.Name} feels better and stays"); MarkDirty(); }
        void OnCoachQuit(Coach c)
        {
            ClubAudio.Ui(Sfx.UiError);
            Toast($"{c.Name} has quit: too many moves between halls");
            MarkDirty();
        }

        // PLAYER-002: squad player morale and careers.
        void OnPlayerUnhappy(ClubPlayer p)
        {
            ClubAudio.Ui(Sfx.UiError);
            Toast($"{p.Name} is unhappy (morale {p.Morale:0}) and leaves on day {p.QuitDay}: talk to them, play them or give them a coach");
            MarkDirty();
        }
        void OnPlayerStays(ClubPlayer p) { Toast($"{p.Name} feels better and stays"); MarkDirty(); }
        void OnPlayerLeft(ClubPlayer p)
        {
            ClubAudio.Ui(Sfx.UiError);
            Toast($"{p.Name} has left the club: morale too low");
            MarkDirty();
        }
        void OnPlayerRetiring(ClubPlayer p) { Toast($"{p.Name} ({p.Age}) will retire on day {p.RetireDay}"); MarkDirty(); }
        void OnPlayerRetired(ClubPlayer p, float rep)
        {
            ClubAudio.Ui(Sfx.UiCash);
            Toast(rep >= 0.05f ? $"{p.Name} retired: a club legend (+{rep:0.0} reputation)" : $"{p.Name} retired. Thank you!");
            MarkDirty();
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
            Toast($"{s.Name} may leave in {Math.Max(0, s.LeaveDay - _sim.Day)} days: {s.Reason}");
            MarkDirty();
        }

        void OnSponsorRecovered(Sponsor s) { Toast($"{s.Name} stays: your results are back on track"); MarkDirty(); }
        void OnSponsorLeft(Sponsor s)
        {
            ClubAudio.Ui(Sfx.UiError);
            string to = s.MovingToClubId > 0 ? _sim.League.Rival(s.MovingToClubId)?.Name : null;
            Toast(to != null ? $"{s.Name} left for {to}" : $"{s.Name} left");
            MarkDirty();
        }

        void OnSponsorOffered(Sponsor s) { Toast($"Sponsor offer: {s.Name} ({C.Sponsors.CategoryName(s.Category)}, ${s.Pay}/day): {s.Reason}"); MarkDirty(); }

        // ------------------------------------------------------------------ League news (SYS-004)

        void OnMatchPlayed(MatchResult m, int money)
        {
            if (m.HomeId == League.Us && _sim.Club.HasVenue) { _heldMatches.Add((m, money)); MarkDirty(); return; } // MATCH-001
            MatchToast(m, money);
        }

        void MatchToast(MatchResult m, int money)
        {
            var lg = _sim.League;
            bool home = m.HomeId == League.Us;
            string opp = lg.Rival(home ? m.AwayId : m.HomeId)?.Name ?? "?";
            int us = home ? m.HomeGames : m.AwayGames, them = home ? m.AwayGames : m.HomeGames;
            bool won = us > them;
            ClubAudio.Ui(won ? Sfx.UiConfirm : Sfx.UiBack);
            Toast($"{(won ? "Won" : "Lost")} {us}–{them} {(home ? "vs" : "at")} {opp}{(money != 0 ? $"  {(money > 0 ? "+" : "−")}${Math.Abs(money):N0}" : "")}  ·  {League.Ordinal(lg.Position(League.Us))} place{(m.Spectators > 0 ? $"  ·  {m.Spectators} spectators" : "")}");
            MarkDirty();
        }

        void OnSeasonEnded(int position, int change)
        {
            ClubAudio.Ui(change > 0 ? Sfx.UiGoal : Sfx.UiConfirm);
            string d = change > 0 ? "  Promoted!" : change < 0 ? "  Relegated." : "";
            Toast($"Season over: {League.Ordinal(position)} place.{d}");
            MarkDirty();
        }

        void OnTournament(TournamentResult t, int prize)
        {
            if (t.Hosted) { _heldTournaments.Add((t, prize)); MarkDirty(); return; } // MATCH-003: shown in the hall first
            TournamentToast(t, prize);
        }

        void TournamentToast(TournamentResult t, int prize)
        {
            if (t.WinnerClubId == League.Us) { ClubAudio.Ui(Sfx.UiGoal); Toast($"Tournament won by {t.WinnerName}!  +${prize:N0}"); }
            else if (t.RunnerUpClubId == League.Us) Toast($"Tournament: {t.RunnerUpName} reached the final  +${prize:N0}");
            else Toast($"Tournament won by {t.WinnerName} ({_sim.League.Rival(t.WinnerClubId)?.Name})");
            if (t.Hosted) Toast($"Hosted in your tournament hall: {t.Spectators} spectators, +${t.HostingIncome:N0} tickets and fee"); // ROOM-001 step 6
            MarkDirty();
        }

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
            // Match polish: hidden too while you play a game (the opponent's words show at the top of the screen there).
            bool playing = ClubLifeDirector.Instance != null && ClubLifeDirector.Instance.ManagerPlaying;
            bool show = _sim.CurrentGoal != null && !IsOpen && !playing && (_hud == null || _hud.build == null || !_hud.build.IsActive);
            if (show != _goalShown) { _goalShown = show; _goal.SetActive(show); }
            bool alert = _alertWanted && !IsOpen && !playing && (_hud == null || ((_hud.build == null || !_hud.build.IsActive) && !_hud.IsPanelOpen));
            if (alert != _alertShown) { _alertShown = alert; _alert.SetActive(alert); }
            if (alert) // sit just below the goal widget (its height changes with the hint text)
            {
                var g = (RectTransform)_goal.transform;
                float y = _goalShown ? g.anchoredPosition.y - g.rect.height - 8f : -70f;
                ((RectTransform)_alert.transform).anchoredPosition = new Vector2(0f, y);
            }
            if (!IsOpen) return;
            var kb = Keyboard.current;
            if (KitDesignerUI.IsOpen || KitDesignerUI.ClosedFrame == Time.frameCount) return; // CHAR-010: its Esc is its own
            if (kb != null && kb.escapeKey.wasPressedThisFrame) { Close(); return; }
            // Never rebuild under a finger / mouse button (or the frame it lifts: the click is handled then).
            var ptr = PointerInput.Current;
            if (ptr.active && (ptr.isDown || ptr.releasedThisFrame)) _pointerHeldUntil = Time.unscaledTime + 0.3f;
            if (Time.unscaledTime < _pointerHeldUntil) return;
            if (_moneyDirty && !_dirty)
            {
                SetSubtitle();
                if (Time.unscaledTime >= _nextMoneyRebuild) _dirty = true;
            }
            if (_dirty)
            {
                _dirty = false; _moneyDirty = false;
                _nextMoneyRebuild = Time.unscaledTime + MoneyRebuildSeconds;
                Rebuild();
            }
        }

        // ------------------------------------------------------------------ Open / close

        public void Toggle()
        {
            // KI-116: CLUB opens the club tabs, never REGION (which has its own button).
            if (IsOpen && _tab != Tab.Region) Close();
            else Open(_clubTab);
        }

        /// <summary>The last club tab shown (not REGION): where the CLUB button opens.</summary>
        Tab _clubTab = (Tab)0;

        /// <summary>Opens on <paramref name="tab"/>, or closes when it's already showing it (REGION button).</summary>
        public void Toggle(Tab tab)
        {
            if (IsOpen && _tab == tab) Close();
            else { _localityPage = null; _confirmLeave = null; Open(tab); }
        }

        public void Open(Tab tab)
        {
            if (_window == null || TrainingHallUI.BlockedByYourGame()) return;
            HideCard();
            if (_hud != null && _hud.build != null && _hud.build.IsActive) _hud.build.SetActive(false);
            if (_hud != null) _hud.HidePanel();
            _tab = tab;
            if (tab != Tab.Region) _clubTab = tab;
            _window.SetActive(true);
            _dirty = true;
        }

        public void Close()
        {
            if (_window != null) _window.SetActive(false);
            if (_rename != null) _rename.SetActive(false);
        }

        // ------------------------------------------------------------------ Club name (SITE-001 sign)

        void BuildRename(Transform root)
        {
            var shade = Img("RenameClub", root, new Color(0f, 0f, 0f, 0.6f));
            _rename = shade.gameObject;
            var srt = shade.rectTransform;
            srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one; srt.offsetMin = srt.offsetMax = Vector2.zero;

            // Upper half of the screen: the phone keyboard covers the lower half.
            var panel = Panel(Img("Panel", shade.transform, new Color(PanelBg.r, PanelBg.g, PanelBg.b, 1f)));
            Place(panel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -90f), new Vector2(720, 0));
            VerticalPanel(panel, 30, 14);
            var title = SingleLine(Txt("Title", panel.transform, 30, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white));
            title.text = "Club name";
            Txt("Body", panel.transform, 20, TextAnchor.UpperLeft, FontStyle.Normal, Muted).text =
                $"Shown in the top bar, on the sign by the car park and in the league table ({ClubNames.MinLength}–{ClubNames.MaxLength} characters).";

            _renameInput = InputField("NameField", panel.transform, 660, 64, 26, ClubNames.Default, ClubNames.MaxLength);
            _renameInput.onSubmit.AddListener(_ => SaveRename());

            _renameError = Txt("Error", panel.transform, 18, TextAnchor.MiddleLeft, FontStyle.Normal, Negative);

            var row = Row("Buttons", panel.transform, 16);
            row.childAlignment = TextAnchor.MiddleRight;
            NewRect("Spacer", row.transform).gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            var cancel = Btn("Cancel", row.transform, "Cancel", 22, ButtonDark, () => _rename.SetActive(false), out _, Sfx.UiBack);
            Size(cancel.gameObject, 180, 64);
            var ok = Btn("Save", row.transform, "Save", 22, Accent, SaveRename, out _, null);
            Size(ok.gameObject, 180, 64);
            _rename.SetActive(false);
        }

        void ShowRename()
        {
            _renameInput.text = C.Name;
            _renameError.text = "";
            _rename.SetActive(true);
            _rename.transform.SetAsLastSibling();
            _renameInput.ActivateInputField(); // opens the phone keyboard
        }

        void SaveRename()
        {
            if (!_rename.activeSelf) return;
            if (!C.Rename(_renameInput.text))
            {
                ClubAudio.Ui(Sfx.UiError);
                _renameError.text = $"Use {ClubNames.MinLength}–{ClubNames.MaxLength} characters.";
                return;
            }
            ClubAudio.Ui(Sfx.UiConfirm);
            _rename.SetActive(false);
            Toast($"Your club is now called {C.Name}");
        }

        // ------------------------------------------------------------------ Person card (HAP-005)

        void BuildCard(Transform root)
        {
            var img = Panel(Img("PersonCard", root, new Color(PanelBg.r, PanelBg.g, PanelBg.b, 0.97f)));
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
            // TECH-003: what they are training, how their strokes go, and what the coach is working on.
            // ART-017: the fault worked on, as its icon beside the training lines.
            var trow = NewRect("TrainingRow", col);
            var th = trow.gameObject.AddComponent<HorizontalLayoutGroup>();
            th.spacing = 10; th.childAlignment = TextAnchor.UpperLeft;
            th.childControlWidth = th.childControlHeight = true;
            th.childForceExpandWidth = th.childForceExpandHeight = false;
            _cardTrainingRow = trow.gameObject;
            _cardFaultIcon = Img("FaultIcon", trow, Color.white);
            _cardFaultIcon.preserveAspect = true;
            Size(_cardFaultIcon.gameObject, 52, 52);
            _cardTraining = Txt("Training", trow, 18, TextAnchor.UpperLeft, FontStyle.Normal, Color.white);
            _cardTraining.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;

            _cardFix = Btn("Fix", rt, "Fix", 17, ButtonBlue, OnCardFix, out _cardFixLabel);
            _cardFixIcon = IconOn(_cardFix, _cardFixLabel, "hall", 24); // UI-003: the icon of the screen it opens
            var le = _cardFix.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = le.minWidth = 150; le.preferredHeight = 56;
            // TECH-005: this person has a question for you.
            var ask = Btn("Answer", rt, "ANSWER", 18, Orange, OnCardAnswer, out var askLabel);
            IconOn(ask, askLabel, "question", 26); // UI-003
            _cardAsk = ask.gameObject;
            var la = _cardAsk.AddComponent<LayoutElement>();
            la.preferredWidth = la.minWidth = 150; la.preferredHeight = 56;
            _cardAsk.SetActive(false);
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
            string role = p.Role == MoodRole.Member && p.HasMembership ? $"{Membership.Name(p.Membership)} member" : RoleName(p.Role); // SYS-001
            _cardTitle.text = $"{role}  ·  {p.DisplayName ?? "Guest"}";
            _cardReason.text = r.text ?? "…";
            _cardReason.color = r.mood == Mood.Unhappy ? Negative : r.mood == Mood.Neutral ? Warning : Positive;
            _cardEffect.text = EffectText(r);
            bool asks = life != null && life.HasQuestion(p);
            if (_cardAsk.activeSelf != asks) _cardAsk.SetActive(asks);
            string training = life != null ? life.TrainingCard(p) : null;
            bool trainingOn = !string.IsNullOrEmpty(training);
            if (_cardTrainingRow.activeSelf != trainingOn) _cardTrainingRow.SetActive(trainingOn);
            if (trainingOn) _cardTraining.text = training;
            var icon = trainingOn && life.TrainingFault(p, out var fault) ? CoachingUI.FaultIcon(fault) : null;
            if (_cardFaultIcon.sprite != icon) _cardFaultIcon.sprite = icon;
            if (_cardFaultIcon.gameObject.activeSelf != (icon != null)) _cardFaultIcon.gameObject.SetActive(icon != null);
            _cardFixKind = r.fix;
            _cardFix.gameObject.SetActive(r.fix != MoodFix.None);
            _cardFixLabel.text = FixLabel(r.fix);
            if (_cardFixIcon != null) _cardFixIcon.sprite = Icon(FixIcon(r.fix)) ?? _cardFixIcon.sprite;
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

        Image _cardFixIcon;

        static string FixIcon(MoodFix fix)
        {
            switch (fix)
            {
                case MoodFix.Shop: return "shop";
                case MoodFix.EditHall: return "edit";
                case MoodFix.Club: return "club";
                default: return "hall";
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

        GameObject _cardAsk;

        void OnCardAnswer()
        {
            var p = _cardPerson;
            HideCard();
            if (life != null && p != null) life.AnswerQuestion(p);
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
            var img = Panel(Img("GoalWidget", root, PanelBg));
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
            if (hall != null && hall.LastDayRatingLeft > 0 && hall.LastDayRatingLeft >= hall.LastDayLeft - hall.LastDayRatingLeft)
            {
                // HAP-007: they left because the club lacks facilities, not because they are unhappy.
                _alertWanted = true;
                _alertText.text = $"<b>{hall.LastDayLeft} member{(hall.LastDayLeft == 1 ? "" : "s")} left yesterday.</b> {hall.RatingAdvice()}";
                _alertAction = () => { if (_hud != null) _hud.ShowPanel(); };
                return;
            }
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
            if (soonest == null)
            {
                // HAP-007: nobody joined yesterday and the hall has room: say what would bring members in.
                string hint = hall != null && hall.LastDayJoined == 0 && hall.Members < hall.AdmissionLimit ? hall.JoinHint() : null;
                if (hint == null) return;
                _alertWanted = true;
                _alertText.text = $"<b>No new members.</b> {hint}";
                _alertAction = () => { if (_hud != null) _hud.ShowPanel(); };
                return;
            }
            int days = Math.Max(0, soonest.LeaveDay - _sim.Day);
            _alertText.text = $"<b>{soonest.Name} may leave in {days} day{(days == 1 ? "" : "s")}:</b> {soonest.Reason}. Win matches to keep them.";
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
            var img = Panel(Img("ClubWindow", root, new Color(PanelBg.r, PanelBg.g, PanelBg.b, 1f)));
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
                var b = Btn($"Tab_{TabNames[i]}", header.transform, TabNames[i], 18, ButtonDark, () => { _tab = t; if (t != Tab.Region) _clubTab = t; _clubPage = -1; _localityPage = null; _confirmLeave = null; _movingCoach = -1; _dirty = true; }, out var tabLabel);
                Skin(b.GetComponent<Image>(), "pill"); // UI-003: rounded tabs
                // 9 tabs (SYS-004 / DR-035 / LOC-001): each as wide as its label (UI-003: "Reputation" was shrunk in a 100-px tab).
                Size(b.gameObject, Mathf.Clamp(tabLabel.GetPreferredValues(TabNames[i]).x + 30f, 78f, 130f), 48);
                _tabImages[i] = b.GetComponent<Image>();
            }
            NewRect("Spacer", header.transform).gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            var close = Btn("Close", header.transform, "X", 22, ButtonDark, Close, out _, Sfx.UiBack);
            Size(close.gameObject, 48, 48);
            // Club name · reputation · wages · money on their own line (the header row has no room for them), with Rename.
            var sub = Row("SubtitleRow", rt, 12);
            _subtitle = SingleLine(Txt("Subtitle", sub.transform, 18, TextAnchor.MiddleLeft, FontStyle.Normal, Muted));
            _subtitle.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            var rename = Btn("Rename", sub.transform, "Rename", 18, ButtonDark, ShowRename, out _);
            Size(rename.gameObject, 130, 44);
            Separator(rt);

            // SYS-002: the page scrolls when it is longer than the window (before, rows were squeezed and overlapped).
            var viewport = NewRect("Viewport", rt);
            viewport.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.001f);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;
            _content = NewRect("Content", viewport);
            _content.anchorMin = new Vector2(0, 1); _content.anchorMax = new Vector2(1, 1); _content.pivot = new Vector2(0.5f, 1);
            _content.offsetMin = _content.offsetMax = Vector2.zero;
            var cv = _content.gameObject.AddComponent<VerticalLayoutGroup>();
            cv.spacing = 6;
            cv.childControlWidth = cv.childControlHeight = true;
            cv.childForceExpandWidth = true; cv.childForceExpandHeight = false;
            _content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _scroll = viewport.gameObject.AddComponent<ScrollRect>();
            _scroll.content = _content;
            _scroll.viewport = viewport;
            _scroll.horizontal = false;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.scrollSensitivity = 30f;
        }

        ScrollRect _scroll;
        Tab _scrolledTab = (Tab)(-1);

        void SetSubtitle()
        {
            int money = _sim.Ledger.Money;
            string text = $"<color=#FFFFFF><b>{C.Name}</b></color>   ·   Reputation <color=#{Hex(Gold)}>{C.Reputation:0}</color> ({Club.ReputationTitle(C.Reputation)})   ·   " +
                          $"Wages ${C.DailyWages:N0}/day   ·   <color=#{Hex(money < 0 ? Negative : Gold)}>${money:N0}</color>";
            if (_subtitle.text != text) _subtitle.text = text;
        }

        void Rebuild()
        {
            for (int i = 0; i < _tabImages.Length; i++) _tabImages[i].color = (int)_tab == i ? Accent : ButtonDark;
            if (_scroll != null && _scrolledTab != _tab) { _scrolledTab = _tab; _content.anchoredPosition = Vector2.zero; } // another tab: from the top
            for (int i = _content.childCount - 1; i >= 0; i--)
            {
                var child = _content.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
            SetSubtitle();
            switch (_tab)
            {
                case Tab.Staff: BuildStaff(); break;
                case Tab.Squad: BuildSquad(); break;
                case Tab.Sponsors: BuildSponsors(); break;
                case Tab.League: BuildLeague(); break;
                case Tab.Clubs: if (_clubPage > 0) BuildClubPage(_clubPage); else BuildClubs(); break;
                case Tab.Region: BuildRegion(); break;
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
            else Note($"In the hall: coaches wear {KitPalette.Name(C.Kits[KitRole.Coach].Main).ToLower()}. Club coaches visit member tables; performance coaches stand beside the squad's table.");
            KitsButton(KitRole.Coach); // CHAR-010
            bool halls = _sim.Facilities.Count > 1; // LOC-001: where each coach works, morale, lending
            foreach (var c in C.Coaches)
            {
                var row = NewRow(TwoLineRow); // where / morale / effect, a wage change and "Performance coach" take two lines
                Cell(row, c.Name, halls ? 180 : 210, 18, FontStyle.Bold, Color.white);
                Cell(row, C.Role(c.Role).title, halls ? 150 : 170, 17, FontStyle.Normal, Muted);
                Stars(row, c.Stars);
                Cell(row, WageText(c.Wage, C.MarketWage(c), c.ContractEndDay), halls ? 140 : 150, 17, FontStyle.Normal, Color.white);
                Cell(row, halls ? CoachWhere(c) : CoachEffect(c), halls ? 240 : 250, 15, FontStyle.Normal, Muted);
                Flex(row);
                int pay = C.CoachSeverance(c);
                int id = c.Id;
                if (halls)
                    SmallButton(row, _movingCoach == id ? "Cancel" : "Move", 110, ButtonBlue, true, () =>
                    {
                        _movingCoach = _movingCoach == id ? -1 : id;
                        _dirty = true;
                    });
                SmallButton(row, $"Let go  ${pay:N0}", 170, ButtonDark, _sim.Ledger.CanAfford(pay), () =>
                {
                    if (!_sim.TryDismissCoach(id, out string reason)) Toast(reason);
                });
                if (halls && _movingCoach == id) MoveCoachRow(c);
            }

            Gap(10);
            int days = Math.Max(0, C.NextRefreshDay - _sim.Day);
            Heading($"AVAILABLE COACHES  (new candidates in {days} day{(days == 1 ? "" : "s")} · best rating now {C.MaxCandidateStars}/5, higher with reputation)");
            if (C.CoachCandidates.Count == 0) Note("Everyone has been hired. New candidates arrive next week.");
            foreach (var c in C.CoachCandidates)
            {
                var row = NewRow(TwoLineRow); // the role's description takes two lines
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
            BuildHallStaff(); // SYS-002
        }

        // ------------------------------------------------------------------ Hall staff (SYS-002)

        static readonly StaffJob[] StaffJobs = { StaffJob.Reception, StaffJob.Cleaner, StaffJob.Cafe, StaffJob.Physio };

        /// <summary>Receptionists, cleaners, café staff and physios of the hall on screen, and the staff market.</summary>
        void BuildHallStaff()
        {
            var hall = (_hud != null ? _hud.ShownHall : null) ?? _sim.MainFacility;
            if (hall == null) return;
            var st = C.Staff;
            int wages = 0;
            foreach (var s in st.All) if (s.HallId == hall.Id) wages += s.Wage;
            wages += hall.EstimatedMaintenance; // MAINT-001
            Gap(10);
            Heading($"HALL STAFF IN {hall.DisplayName.ToUpperInvariant()}  ·  ${wages:N0}/day");
            Note("Each job needs its room here (cleaners and maintenance work anywhere). More stars do more.");
            foreach (var job in StaffJobs)
            {
                var rules = C.StaffJobRules(job);
                var row = NewRow();
                Cell(row, rules.title, 190, 18, FontStyle.Bold, Accent);
                Cell(row, $"{st.Count(hall.Id, job)}/{rules.maxPerHall}", 60, 17, FontStyle.Normal, Color.white);
                Cell(row, StaffEffect(hall, job), 600, 15, FontStyle.Normal, Muted);
                Flex(row);
                if (st.Count(hall.Id, job) > 0) // STAFF-003: what they'd like (their room, a chair, an office table, a staff room)
                {
                    var wish = StaffWishes.First(hall, job);
                    if (wish != null && (job != StaffJob.Cleaner || !wish.StartsWith("I've"))) Note("   Wish: \"" + wish + "\"");
                }
                foreach (var s in st.All)
                {
                    if (s.HallId != hall.Id || s.Job != job) continue;
                    var r = NewRow();
                    Cell(r, "   " + s.Name, 210, 17, FontStyle.Normal, Color.white);
                    Stars(r, s.Stars);
                    Cell(r, $"${s.Wage}/day", 100, 16, FontStyle.Normal, Color.white);
                    Flex(r);
                    int pay = C.StaffSeverance(s), id = s.Id;
                    SmallButton(r, $"Let go  ${pay:N0}", 170, ButtonDark, _sim.Ledger.CanAfford(pay), () =>
                    {
                        if (_sim.TryDismissStaff(id, out string reason)) Toast($"{s.Name} has left");
                        else Toast(reason);
                    });
                }
            }
            MaintenanceStaffRow(hall); // MAINT-001, moved here from the hall panel

            Gap(10);
            int days = Math.Max(0, C.NextRefreshDay - _sim.Day);
            Heading($"AVAILABLE STAFF  (new candidates in {days} day{(days == 1 ? "" : "s")} · they start in {hall.DisplayName})");
            if (st.Candidates.Count == 0) Note("Everyone has been hired. New candidates arrive next week.");
            foreach (var c in st.Candidates)
            {
                var row = NewRow();
                Cell(row, c.Name, 210, 18, FontStyle.Bold, Color.white);
                Cell(row, C.StaffJobRules(c.Job).title, 150, 17, FontStyle.Normal, Muted);
                Stars(row, c.Stars);
                Cell(row, $"${c.Wage}/day", 100, 17, FontStyle.Normal, Color.white);
                bool can = C.CanHireStaff(c, hall, _sim.Ledger, out string reason);
                var room = StaffSettings.RoomFor(c.Job);
                if (!can && room.HasValue && (hall.Rooms == null || !hall.HasWorkingRoom(room.Value))) reason = RoomMissing(hall, room.Value, brief: true);
                Cell(row, can ? StaffShort(c.Job) : reason, 320, 15, FontStyle.Normal, can ? Muted : Warning);
                Flex(row);
                int id = c.Id;
                SmallButton(row, $"Hire  ${C.StaffSigningFee(c):N0}", 170, ButtonBlue, can, () =>
                {
                    if (_sim.TryHireStaff(id, hall, out string r)) { ClubAudio.Ui(Sfx.UiCash); Toast($"Hired {c.Name}"); }
                    else { ClubAudio.Ui(Sfx.UiError); Toast(r); }
                });
            }
        }

        /// <summary>
        /// MAINT-001: the hall's maintenance staff (hired by count, not from the market): −/+, their wages, the tables'
        /// condition and whether they keep up with the wear. Moved from the hall panel (user, 2026-12-24).
        /// </summary>
        void MaintenanceStaffRow(FacilityState hall)
        {
            var b = hall.EvaluateHappiness();
            var row = NewRow();
            Cell(row, "Maintenance", 190, 18, FontStyle.Bold, Accent);
            Cell(row, $"{hall.MaintenanceStaff}/{hall.MaxMaintenanceStaff}", 60, 17, FontStyle.Normal, Color.white);
            string worn = b.conditionPenalty > 0.05f ? $"  <color=#{Hex(Negative)}>−{b.conditionPenalty:0} happiness</color>" : "";
            int broken = b.brokenTables + b.brokenItems; // MAINT-006
            if (broken > 0) worn += $"  <color=#{Hex(Negative)}>{broken} broken</color>";
            int oldOnes = hall.WornOutItems; // SYS-003: too old to repair
            if (oldOnes > 0) worn += $"  <color=#{Hex(Negative)}>{oldOnes} worn out</color>";
            string keep = hall.DailyWearPoints <= 0.01f ? ""
                : hall.MaintenanceStaff == 0 ? $"  <color=#{Hex(Warning)}>nobody repairs: wearing</color>"
                : hall.StaffRepairPerDay + 0.01f < hall.DailyWearPoints ? $"  <color=#{Hex(Warning)}>too few for the wear</color>" : "";
            Cell(row, $"${hall.EstimatedMaintenance:N0}/day  ·  tables {b.condition:0}%{worn}{keep}", 520, 15, FontStyle.Normal, Muted);
            Flex(row);
            SmallButton(row, "−", 60, ButtonDark, hall.MaintenanceStaff > 0, () => { hall.SetMaintenanceStaff(hall.MaintenanceStaff - 1); _dirty = true; });
            SmallButton(row, "+", 60, ButtonBlue, hall.MaintenanceStaff < hall.MaxMaintenanceStaff, () => { hall.SetMaintenanceStaff(hall.MaintenanceStaff + 1); _dirty = true; });
        }

        /// <summary>KI-120: "Needs a physio room here", or, when there is one that doesn't work, what is wrong with it.</summary>
        static string RoomMissing(FacilityState hall, RoomType purpose, bool brief = false)
        {
            string name = StaffSettings.RoomName(purpose);
            foreach (var lay in hall.RoomLayouts)
                foreach (var r in lay.Rooms)
                {
                    if (r.Purpose != purpose) continue;
                    var st = lay.Status(r);
                    if (!st.Works && st.Problems.Count > 0)
                        return brief ? $"The {name} doesn't work (see above)" : $"The {name} doesn't work: {st.Problems[0]}";
                }
            return $"Needs a working {name} here";
        }

        /// <summary>One line on what the job does (fits a row).</summary>
        static string StaffShort(StaffJob job) =>
            job == StaffJob.Reception ? "More visitors and new members" : job == StaffJob.Cleaner ? "A clean hall: happier members"
            : job == StaffJob.Cafe ? "More café guests and income" : "Faster training, bigger match bonus";

        /// <summary>What a job's staff do in this hall right now ("+12 % visitors · +9 % new members").</summary>
        string StaffEffect(FacilityState hall, StaffJob job)
        {
            var s = C.StaffSettings;
            int stars = C.Staff.Stars(hall.Id, job);
            var room = StaffSettings.RoomFor(job);
            bool roomOk = !room.HasValue || (hall.Rooms != null && hall.HasWorkingRoom(room.Value));
            if (!roomOk) return $"<color=#{Hex(Warning)}>{RoomMissing(hall, room.Value)}</color>";
            if (stars == 0) return "Nobody yet: " + StaffShort(job).ToLowerInvariant();
            bool rest = hall.HasWorkingRoom(RoomType.StaffRoom); // STAFF-003
            float k = s.RoomBoost(hall);
            string tail = rest ? $"  ·  (+{(k - 1f) * 100f:0} % staff room{(StaffSettings.StaffKitchen(hall) ? " + kitchen" : "")})" : "";
            switch (job)
            {
                case StaffJob.Reception:
                    return $"+{s.ReceptionVisitorBonus(stars) * k * 100f:0} % visitors  ·  +{s.ReceptionJoinBonus(stars) * k * 100f:0} % new members" + tail;
                case StaffJob.Cleaner:
                    {
                        var b = hall.EvaluateHappiness();
                        return $"Keeps up with {b.cleanCover * 100f:0} % of the visits  ·  +{b.cleanBonus:0.0} member happiness" + tail;
                    }
                case StaffJob.Cafe:
                    return $"+{s.CafeGuestBonus(stars) * k * 100f:0} % café guests" + tail;
                default:
                    return $"+{s.PhysioGainBonus(stars) * k * 100f:0} % squad training  ·  +{s.PhysioMatchBonus(stars) * k * 100f:0} % physio match bonus" + tail;
            }
        }

        /// <summary>LOC-001: "Willow Hall (lent) · morale 62" plus the coach's effect.</summary>
        string CoachWhere(Coach c)
        {
            string work = C.WorkHallOf(c);
            string name = _sim.TryGetFacility(work, out var f) ? f.DisplayName : "?";
            var m = C.Settings.morale ?? new CoachMoraleSettings();
            Color mc = c.Morale < m.quit ? Negative : c.Morale < m.low ? Warning : Positive;
            string quit = c.QuitDay >= 0 ? $"  <color=#{Hex(Negative)}>quits day {c.QuitDay}</color>" : "";
            return $"<color=#FFFFFF>{name}</color>{(c.Lent ? " (lent)" : "")}  ·  morale <color=#{Hex(mc)}>{c.Morale:0}</color>{quit}\n{CoachEffect(c, true)}"; // UI-003: 2 lines fit the row
        }

        /// <summary>LOC-001 Q3: the halls a coach can be sent to, with the price of moving.</summary>
        void MoveCoachRow(Coach c)
        {
            var m = C.Settings.morale ?? new CoachMoraleSettings();
            string home = C.HomeOf(c), work = C.WorkHallOf(c);
            var row = NewRow(44f);
            Cell(row, $"   Send {c.Name} to:", 240, 16, FontStyle.Italic, Accent);
            foreach (var f in _sim.Facilities)
            {
                if (f.Id == work) continue;
                var target = f;
                SmallButton(row, f.Id == home ? $"{f.DisplayName} (home)" : f.DisplayName, 230, f.Id == home ? Accent : ButtonBlue, true, () =>
                {
                    if (_sim.TryMoveCoach(c.Id, target.Id, out string reason)) { ClubAudio.Ui(Sfx.UiConfirm); Toast($"{c.Name} now works at {target.DisplayName}"); }
                    else { ClubAudio.Ui(Sfx.UiError); Toast(reason); }
                    _movingCoach = -1;
                    _dirty = true;
                });
            }
            Flex(row);
            Note($"Each move costs {m.moveCost:0} morale; away from home −{m.awayPerDay:0}/day, settled at home +{m.recoverPerDay:0}/day after {m.settleDays} days. " +
                 $"Lending a coach away upsets the home hall's members (−{m.lendPenalty:0} happiness for {m.lendPenaltyDays} days). " +
                 $"Below {m.low:0} the coach works at {m.lowFactor * 100:0} %; below {m.quit:0} they quit after {m.quitDays} days.");
        }

        string CoachEffect(Coach c, bool brief = false)
        {
            if (c.Role == CoachRole.Performance)
            {
                int n = 0;
                foreach (var p in C.Players) if (p.CoachId == c.Id) n++;
                if (brief) return $"{n}/{C.Settings.performanceCoach.capacity} players · ×{C.Settings.coachFactorBase + C.Settings.coachFactorPerStar * c.Stars:0.0} speed";
                return $"Training {n}/{C.Settings.performanceCoach.capacity} players (×{C.Settings.coachFactorBase + C.Settings.coachFactorPerStar * c.Stars:0.0} speed)";
            }
            int members = _sim.MainFacility?.Members ?? 0;
            if (brief) return $"+{C.CoachingBonus(members):0} happiness · {C.Settings.clubCoach.capacity} members";
            return $"Covers {C.Settings.clubCoach.capacity} members · club bonus +{C.CoachingBonus(members):0} happiness";
        }

        // ------------------------------------------------------------------ Squad

        void BuildSquad()
        {
            float quality = _sim.MainFacility?.TrainingQuality ?? 1f;
            Heading($"SQUAD  ({C.Players.Count}/{C.Settings.maxPlayers})   ·   hall training quality ×{quality:0.00}");
            if (C.Players.Count == 0) Note("No squad players yet. Skilled players raise the club's reputation, which brings more members and higher fair prices.");
            else Note($"In the hall: squad players wear {KitPalette.Name(C.Kits[KitRole.Squad].Main).ToLower()} and train in pairs (a lone player trains with the performance coach).");
            KitsButton(KitRole.Squad); // CHAR-010
            foreach (var p in C.Players)
            {
                var row = NewRow();
                Cell(row, p.Name, 150, 18, FontStyle.Bold, Color.white);
                Cell(row, $"Age {p.Age}", 65, 16, FontStyle.Normal, Muted);
                SkillBar(row, p.Skill, p.Potential);
                Cell(row, $"<color=#{Hex(Positive)}>+{C.DailyGain(p, quality):0.00}</color>/day", 95, 16, FontStyle.Normal, Color.white);
                var coach = p.CoachId != 0 ? C.FindCoach(p.CoachId) : null;
                Cell(row, coach != null ? coach.Name : (p.Skill >= p.Potential - 0.01f ? "At potential" : "Trains alone (slow)"),
                     120, 15, FontStyle.Normal, coach != null ? Muted : Warning);
                Cell(row, WageText(p.Wage, C.MarketWage(p), p.ContractEndDay), 120, 16, FontStyle.Normal, Color.white);
                Cell(row, MoraleText(p), 110, 15, FontStyle.Normal, MoraleColour(p)); // PLAYER-002
                Flex(row);
                int id = p.Id;
                bool canTalk = C.CanTalk(p, _sim.Day, out int wait);
                SmallButton(row, canTalk ? "Talk" : $"Talk {wait}d", 80, ButtonBlue, canTalk, () =>
                {
                    if (_sim.TryTalkToPlayer(id, out string r)) Toast($"You talk with {p.Name}: morale {p.Morale:0}");
                    else { ClubAudio.Ui(Sfx.UiError); Toast(r); }
                });
                SmallButton(row, "Release", 90, ButtonDark, true, () => { _sim.TryReleasePlayer(id); });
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

        /// <summary>PLAYER-002: "Mood 72 rising", or the leaving / retirement day.</summary>
        string MoraleText(ClubPlayer p)
        {
            if (p.RetireDay >= 0) return $"Retires day {p.RetireDay}";
            if (p.QuitDay >= 0) return $"Leaves day {p.QuitDay}!";
            float target = C.MoraleTarget(p, _sim.Day, out _, out float playing);
            string trend = target > p.Morale + 2f ? " rising" : target < p.Morale - 2f ? " falling" : "";
            return $"Mood {p.Morale:0}{trend}" + (playing < 0f ? "\nbenched" : "");
        }

        Color MoraleColour(ClubPlayer p) =>
            p.QuitDay >= 0 || p.Morale < C.Settings.career.low ? Negative
            : p.RetireDay >= 0 ? Warning : p.Morale > C.Settings.career.high ? Positive : Color.white;

        // ------------------------------------------------------------------ Sponsors (SPON-001)

        void BuildSponsors()
        {
            var book = C.Sponsors;
            var lg = _sim.League;
            var ctx = C.SponsorContext(_sim.MainFacility);
            Heading($"YOUR SPONSORS  ({book.Active.Count}/{book.TotalSlots})   ·   ${book.DailyIncome:N0}/day   ·   sponsors follow your squad's results");
            if (book.Active.Count == 0)
                Note(_sim.LeagueEnabled ? "No sponsors yet. Win league matches and tournaments: companies notice clubs that do well, and some leave rivals for you."
                                        : "Sponsors come with league results.");
            var shares = book.BoardShares();
            foreach (SponsorCategory cat in new[] { SponsorCategory.Title, SponsorCategory.Premium, SponsorCategory.Partner, SponsorCategory.Supporter })
                foreach (var s in book.Active)
                {
                    if (s.Category != cat) continue;
                    float share = 0f; foreach (var e in shares) if (e.sponsor == s) share = e.share;
                    var row = NewRow();
                    Cell(row, s.Name, 250, 18, FontStyle.Bold, Color.white);
                    Cell(row, $"{book.CategoryName(s.Category)}  <size=16><color=#{Hex(Muted)}>{VisibilityText(s.Category, share)}</color></size>", 250, 17, FontStyle.Normal, Accent);
                    Cell(row, $"${s.Pay}/day", 90, 17, FontStyle.Normal, Color.white);
                    Cell(row, $"{Math.Max(0, s.EndDay - _sim.Day)} days left", 120, 17, FontStyle.Normal, Muted);
                    Cell(row, TargetText(s, ctx), 220, 16, FontStyle.Normal, s.TargetDone && s.TargetKind != SponsorTargetKind.None ? Positive : Muted);
                    Flex(row);
                    if (s.Warned) Cell(row, $"May leave in {Math.Max(0, s.LeaveDay - _sim.Day)} days: {s.Reason}", 260, 16, FontStyle.Bold, Negative, TextAnchor.MiddleRight);
                }

            Gap(10);
            Heading("OFFERS  (companies react to your league and tournament results every week)");
            if (book.Offers.Count == 0) Note(_sim.LeagueEnabled && lg.Started ? "No offers this week. Better results bring offers, also from companies that sponsor your rivals." : "No offers yet.");
            foreach (var o in book.Offers)
            {
                var row = NewRow(54f);
                Cell(row, o.Renewal ? $"{o.Name}  <size=16><color=#{Hex(Muted)}>renewal</color></size>" : o.Name, 230, 18, FontStyle.Bold, Color.white);
                Cell(row, book.CategoryName(o.Category), 100, 17, FontStyle.Normal, Accent);
                Cell(row, $"${o.Pay}/day · {o.ContractDays} days", 170, 17, FontStyle.Normal, Color.white);
                bool can = book.CanSign(o, _sim.Day, C.Reputation, out string reason);
                Cell(row, can ? (o.Reason ?? "") : reason, 300, 16, FontStyle.Normal, can ? Muted : Warning);
                Flex(row);
                int id = o.Id;
                SmallButton(row, "No thanks", 120, ButtonDark, true, () => _sim.DeclineSponsor(id), Sfx.UiBack);
                SmallButton(row, o.SigningBonus > 0 ? $"Sign  +${o.SigningBonus:N0}" : "Renew", 160, ButtonBlue, can, () =>
                {
                    if (!_sim.TrySignSponsor(id, out string r)) { ClubAudio.Ui(Sfx.UiError); Toast(r); }
                });
            }
        }

        static string VisibilityText(SponsorCategory c, float share)
        {
            string boards = $"{share * 100f:0}% of boards";
            switch (c)
            {
                case SponsorCategory.Title: return $"squad shirts, main banner, {boards}";
                case SponsorCategory.Premium: return $"own wall banner, {boards}";
                case SponsorCategory.Partner: return $"wall sign, {boards}";
                default: return boards;
            }
        }

        string TargetText(Sponsor s, SponsorContext ctx)
        {
            if (s.TargetKind == SponsorTargetKind.None) return "No bonus target";
            string what = s.TargetKind == SponsorTargetKind.LeagueWins ? $"Win {s.TargetValue} league matches ({ctx.leagueWins} so far)"
                        : s.TargetKind == SponsorTargetKind.TournamentWin ? "Win a tournament"
                        : s.TargetKind == SponsorTargetKind.Members ? $"Reach {s.TargetValue} members"
                        : s.TargetKind == SponsorTargetKind.SquadSkill ? $"Squad player at skill {s.TargetValue}" : $"Reputation {s.TargetValue}";
            if (s.TargetDone) return $"{what}: bonus paid";
            return $"Bonus +${s.TargetBonus(C.Sponsors.Settings):N0}: {what}";
        }

        // ------------------------------------------------------------------ League (SYS-004)

        void BuildLeague()
        {
            var lg = _sim.League;
            if (!_sim.LeagueEnabled || !lg.Started) { Heading("LEAGUE"); Note("The club enters the Local league tomorrow."); return; }
            var div = lg.Current;
            float ours = lg.OurStrength(C);
            Heading($"{div.title.ToUpperInvariant()} LEAGUE  ·  season {lg.Season}  ·  round {Math.Min(lg.RoundsPlayed + 1, lg.Rounds)} of {lg.Rounds}  ·  prizes ${div.prizes[0]:N0} / ${div.prizes[1]:N0} / ${div.prizes[2]:N0}  ·  top 2 promoted");
            var next = lg.NextOpponentPairing();
            if (next.HasValue)
            {
                bool home = next.Value.home == League.Us;
                var opp = lg.Rival(home ? next.Value.away : next.Value.home);
                int days = Math.Max(0, lg.RoundDay(lg.RoundsPlayed) - _sim.Day);
                float theirs = lg.RivalStrength(opp);
                Note($"Next: {(home ? "home vs" : "away at")} {opp.Name} in {days} day{(days == 1 ? "" : "s")}  ·  strength: you {ours:0} vs {theirs:0} " +
                     $"({(ours >= theirs ? "favourites" : "underdogs")})  ·  win bonus ${div.winBonus:N0}");
            }
            else Note($"Season finished. The next season starts in {Math.Max(0, lg.SeasonEndDay - _sim.Day)} days.");

            var head = NewRow(30f);
            Cell(head, "#", 40, 16, FontStyle.Bold, Muted);
            Cell(head, "Club", 320, 16, FontStyle.Bold, Muted);
            foreach (var t in new[] { "P", "W", "L", "Games", "Pts", "Form", "Strength" })
                Cell(head, t, t == "Games" || t == "Form" || t == "Strength" ? 110 : 60, 16, FontStyle.Bold, Muted);
            var sorted = lg.Sorted();
            for (int i = 0; i < sorted.Count; i++)
            {
                var st = sorted[i];
                bool us = st.ClubId == League.Us;
                var r = us ? null : lg.Rival(st.ClubId);
                var row = NewRow(34f);
                var col = us ? Accent : Color.white;
                Cell(row, $"{i + 1}", 40, 17, FontStyle.Bold, i < 2 ? Positive : i >= sorted.Count - 2 ? Negative : col);
                Cell(row, us ? C.Name : r.Name, 320, 17, us ? FontStyle.Bold : FontStyle.Normal, col);
                Cell(row, $"{st.Played}", 60, 17, FontStyle.Normal, col);
                Cell(row, $"{st.Won}", 60, 17, FontStyle.Normal, col);
                Cell(row, $"{st.Lost}", 60, 17, FontStyle.Normal, col);
                Cell(row, $"{st.GamesFor}–{st.GamesAgainst}", 110, 17, FontStyle.Normal, col);
                Cell(row, $"{st.Points}", 60, 17, FontStyle.Bold, col);
                Cell(row, FormText(us ? lg.OurForm : r.Form), 110, 17, FontStyle.Normal, col);
                Cell(row, $"{(us ? ours : lg.RivalStrength(r)):0}", 110, 17, FontStyle.Normal, col);
            }

            Gap(8);
            var lineup = lg.OurLineup(C);
            string names = lineup.Count == 0 ? "nobody" : string.Join(", ", lineup.ConvertAll(p => $"{p.Name} ({p.Skill:0})"));
            Note($"Lineup (best {lg.Settings.teamSize}): {names}" +
                 (lineup.Count < lg.Settings.teamSize ? $"  ·  <color=#{Hex(Negative)}>sign {lg.Settings.teamSize - lineup.Count} more player(s): empty places lose their games</color>" : "") +
                 $"  ·  match bonus +{lg.OurBonus(C):0} from your best performance coach");
            var mine = new System.Collections.Generic.List<MatchResult>();
            foreach (var m in lg.Results) if (m.Involves(League.Us)) mine.Add(m);
            if (mine.Count > 0)
            {
                var sb = new System.Text.StringBuilder("Last results: ");
                for (int i = Math.Max(0, mine.Count - 5); i < mine.Count; i++)
                {
                    var m = mine[i]; bool home = m.HomeId == League.Us;
                    int a = home ? m.HomeGames : m.AwayGames, b = home ? m.AwayGames : m.HomeGames;
                    sb.Append($"<color=#{Hex(a > b ? Positive : Negative)}>{a}–{b}</color> {(home ? "vs" : "at")} {lg.Rival(home ? m.AwayId : m.HomeId)?.Name}   ");
                }
                Note(sb.ToString());
            }
            var tr = lg.LastTournament;
            int every = Math.Max(1, lg.Settings.tournamentEveryDays);
            int nextT = every - (((_sim.Day - lg.Settings.tournamentOffsetDays) % every) + every) % every;
            Note($"Tournaments every {every} days (next in {nextT} days, prize ${div.tournamentPrize:N0}, your best {lg.Settings.tournamentEntriesPerClub} players enter)" +
                 (tr != null ? $"  ·  last winner: {tr.WinnerName}{(tr.WinnerClubId == League.Us ? " (yours!)" : "")}" : ""));
        }

        static string FormText(System.Collections.Generic.List<int> form)
        {
            var sb = new System.Text.StringBuilder();
            foreach (int f in form) sb.Append(f > 0 ? $"<color=#{Hex(Positive)}>W</color>" : $"<color=#{Hex(Negative)}>L</color>");
            return sb.Length > 0 ? sb.ToString() : "–";
        }

        // ------------------------------------------------------------------ Rival clubs (DR-035)

        void BuildClubs()
        {
            var lg = _sim.League;
            if (!_sim.LeagueEnabled || !lg.Started) { Heading("CLUBS"); Note("Rival clubs appear when the league starts."); return; }
            int ourCoaching = 0;
            foreach (var c in C.Coaches) if (c.Role == CoachRole.Performance) ourCoaching += c.Wage;
            Heading($"CLUBS IN THE {lg.Current.title.ToUpperInvariant()} LEAGUE  ·  your performance coaching ${ourCoaching:N0}/day  ·  tap a club for its squad and sponsors");
            foreach (var st in lg.Sorted())
            {
                if (st.ClubId == League.Us) continue;
                var r = lg.Rival(st.ClubId);
                int sponsors = 0; foreach (var _ in C.Sponsors.SponsorsOf(r.Id)) sponsors++;
                var row = NewRow();
                Cell(row, $"{lg.Position(r.Id)}", 40, 17, FontStyle.Bold, Muted);
                Cell(row, r.Name, 300, 18, FontStyle.Bold, Color.white);
                Cell(row, $"strength {lg.RivalStrength(r):0}", 140, 17, FontStyle.Normal, Color.white);
                Cell(row, $"coaching ${r.CoachBudget}/day", 190, 17, FontStyle.Normal, r.CoachBudget > ourCoaching ? Warning : Muted);
                Cell(row, $"{sponsors} sponsor{(sponsors == 1 ? "" : "s")}", 130, 17, FontStyle.Normal, Muted);
                Cell(row, FormText(r.Form), 110, 17, FontStyle.Normal, Color.white);
                Flex(row);
                int id = r.Id;
                SmallButton(row, "View", 110, ButtonBlue, true, () => { _clubPage = id; _dirty = true; });
            }
        }

        void BuildClubPage(int rivalId)
        {
            var lg = _sim.League;
            var r = lg.Rival(rivalId);
            if (r == null) { _clubPage = -1; BuildClubs(); return; }
            var top = NewRow();
            SmallButton(top, "‹ All clubs", 160, ButtonDark, true, () => { _clubPage = -1; _dirty = true; }, Sfx.UiBack);
            Cell(top, $"  {r.Name}", 500, 24, FontStyle.Bold, Accent);
            Note($"{League.Ordinal(lg.Position(r.Id))} in the {lg.Current.title} league  ·  strength {lg.RivalStrength(r):0} (you {lg.OurStrength(C):0})  ·  " +
                 $"coach budget ${r.CoachBudget}/day (match bonus +{lg.RivalBonus(r):0})  ·  form {FormText(r.Form)}");
            Heading("SQUAD");
            var players = new System.Collections.Generic.List<RivalPlayer>(r.Players);
            players.Sort((a, b) => b.Skill.CompareTo(a.Skill));
            foreach (var p in players)
            {
                var row = NewRow(36f);
                Cell(row, p.Name, 260, 17, FontStyle.Bold, Color.white);
                SkillBar(row, p.Skill, p.Potential);
            }
            Heading("SPONSORS");
            bool any = false;
            foreach (var c in C.Sponsors.SponsorsOf(r.Id))
            {
                any = true;
                var row = NewRow(34f);
                Cell(row, c.Name, 300, 17, FontStyle.Bold, Color.white);
                Cell(row, C.Sponsors.CategoryName(c.Category), 140, 17, FontStyle.Normal, Accent);
                Cell(row, $"${C.Sponsors.PayFor(c.Category, lg.Division)}/day", 120, 17, FontStyle.Normal, Muted);
            }
            if (!any) Note("No sponsors.");
            Note("Sponsors follow results: beat this club and some of its sponsors may come to you; lose to it and yours may go there.");
            int wins = 0, losses = 0;
            foreach (var m in lg.Results)
                if (m.Involves(League.Us) && m.Involves(r.Id)) { if (m.Won(League.Us)) wins++; else losses++; }
            Note($"Head to head this season: {wins} won, {losses} lost.");
        }

        // ------------------------------------------------------------------ Region (LOC-001)

        void BuildRegion()
        {
            if (_localityPage != null) { BuildLocalityPage(_localityPage); return; }
            Heading($"YOUR HALLS ({_sim.Facilities.Count})  ·  the 3D view shows one hall at a time; the others keep running");
            foreach (var f in _sim.Facilities) HallRow(f);
            Gap(6);
            Heading("LOCALITIES  ·  potential = people there who would join your club (grows with reputation; rival clubs take a share)");
            var r = _sim.Region;
            if (r.localities == null) return;
            foreach (var l in r.localities)
            {
                if (l == null) continue;
                int pot = _sim.LocalityPotential(l.id), ours = _sim.LocalityMembers(l.id), listings = 0;
                foreach (var x in _sim.Listings) if (x.LocalityId == l.id) listings++;
                var row = NewRow(40f);
                Cell(row, l.displayName, 260, 18, FontStyle.Bold, Color.white);
                Cell(row, $"{l.population:N0} people", 130, 16, FontStyle.Normal, Muted);
                Cell(row, $"{ours} / {pot} potential", 160, 16, FontStyle.Normal, ours > 0 && ours >= pot ? Warning : Color.white);
                Cell(row, l.rivals == 0 ? "no rival clubs" : $"{l.rivals} rival club{(l.rivals == 1 ? "" : "s")}", 130, 16, FontStyle.Normal, Muted);
                Cell(row, $"fees ×{l.incomeLevel:0.0#}  ·  prices ×{l.priceLevel:0.0#}", 200, 16, FontStyle.Normal, Muted);
                Flex(row);
                string id = l.id;
                if (l.home) Cell(row, "your first hall", 200, 16, FontStyle.Italic, Muted);
                else if (C.Reputation < l.minReputation) Cell(row, $"needs reputation {l.minReputation}", 200, 16, FontStyle.Normal, Warning);
                else SmallButton(row, listings > 0 ? $"{listings} hall{(listings == 1 ? "" : "s")} for sale" : "Nothing for sale", 200,
                                 ButtonBlue, listings > 0, () => { _localityPage = id; _confirmLeave = null; _dirty = true; });
            }
            int next = -1;
            foreach (var x in _sim.Listings) if (next < 0 || x.ExpiresDay < next) next = x.ExpiresDay;
            Note($"Buy: pay once, sell later for {r.sellValueShare * 100:0} % of the price (plus the equipment). Rent: {r.rentDepositDays} days' rent as a deposit, " +
                 $"then rent every day; {r.rentNoticeDays} days' notice. Each hall's members come from its own locality." +
                 " Every hall is one of a kind: each can be bought or rented once." +
                 (next > 0 ? $" New prices on day {next}." : ""));
        }

        void BuildLocalityPage(string id)
        {
            var l = _sim.Locality(id);
            if (l == null) { _localityPage = null; BuildRegion(); return; }
            var r = _sim.Region;
            var top = NewRow();
            SmallButton(top, "‹ Region", 140, ButtonDark, true, () => { _localityPage = null; _confirmLeave = null; _dirty = true; }, Sfx.UiBack);
            Cell(top, $"  {l.displayName}", 600, 24, FontStyle.Bold, Accent);
            int pot = _sim.LocalityPotential(id), ours = _sim.LocalityMembers(id);
            Note($"{l.population:N0} people · {l.interest * 100:0.##} % play table tennis · {l.rivals} rival club{(l.rivals == 1 ? "" : "s")} · " +
                 $"potential members for your club {pot} (you have {ours}) · fees ×{l.incomeLevel:0.0#} · prices ×{l.priceLevel:0.0#}");
            Heading("HALLS FOR SALE OR RENT  ·  each comes empty: buy tables in SHOP  ·  your first hall is Medium (22 × 14 m)");
            bool any = false;
            foreach (var x in _sim.Listings)
            {
                if (x.LocalityId != id) continue;
                any = true;
                var listing = x;
                int deposit = x.RentPerDay * Math.Max(0, r.rentDepositDays);
                bool canBuy = _sim.CanTakeHall(x, false, out string whyBuy);
                bool canRent = _sim.CanTakeHall(x, true, out string whyRent);
                var row = NewRow();
                var sz = r.Size(x.Size);
                Cell(row, $"{x.Name}\n<size=14><color=#{Hex(Muted)}>{sz.label} · {sz.floor.x:0} × {sz.floor.y:0} m · {sz.tablesHint}</color></size>", 240, 18, FontStyle.Bold, Color.white);
                Cell(row, $"${x.Price:N0}", 110, 17, FontStyle.Bold, Gold);
                Cell(row, $"or ${x.RentPerDay:N0}/day rent", 170, 16, FontStyle.Normal, Muted);
                Cell(row, canBuy || canRent ? "" : whyBuy, 180, 15, FontStyle.Normal, Warning);
                Flex(row);
                SmallButton(row, $"Buy  ${x.Price:N0}", 180, ButtonBlue, canBuy, () => TakeHall(listing.Id, false), null);
                SmallButton(row, $"Rent  ${deposit:N0} deposit", 220, ButtonDark, canRent, () => TakeHall(listing.Id, true), null);
            }
            if (!any) Note("Every hall here is already yours.");
            bool mine = false;
            foreach (var f in _sim.HallsIn(id))
            {
                if (!mine) { Gap(6); Heading("YOUR HALLS HERE"); mine = true; }
                HallRow(f);
            }
        }

        void TakeHall(int listingId, bool rent)
        {
            if (_sim.TryTakeHall(listingId, rent, out var hall, out string reason))
            {
                ClubAudio.Ui(Sfx.UiCash);
                Close();
                _hud?.ShowHall(hall);
                Toast($"{hall.DisplayName} is yours: open SHOP and place tables so members can join");
            }
            else { ClubAudio.Ui(Sfx.UiError); Toast(reason); }
            _dirty = true;
        }

        void HallRow(FacilityState f)
        {
            bool shown = _hud != null && _hud.ShownHall == f;
            bool first = f == _sim.MainFacility;
            var l = _sim.Locality(f.LocalityId);
            int net = f.NetPerDay - (f.Tenure == HallTenure.Rented ? f.RentPerDay : 0);
            var row = NewRow();
            Cell(row, $"{f.DisplayName}{(shown ? "  (shown)" : "")}\n<size=14><color=#{Hex(Muted)}>{(l != null ? l.displayName : "")} · {_sim.Region.Size(f.Size).label}</color></size>",
                 260, 18, FontStyle.Bold, shown ? Accent : Color.white);
            Cell(row, $"{f.Members} members · {f.Tables} tables", 190, 16, FontStyle.Normal, Color.white);
            Cell(row, $"{(net >= 0 ? "+" : "-")}${Math.Abs(net):N0}/day", 110, 16, FontStyle.Bold, net >= 0 ? Positive : Negative);
            string tenure = first ? "first hall"
                : f.Tenure == HallTenure.Rented ? (f.NoticeEndDay >= 0 ? $"closes on day {f.NoticeEndDay}" : $"rented ${f.RentPerDay:N0}/day")
                : "owned";
            Cell(row, tenure, 160, 16, FontStyle.Normal, f.NoticeEndDay >= 0 ? Warning : Muted);
            Flex(row);
            var hall = f;
            if (!shown) SmallButton(row, "Show", 100, ButtonBlue, true, () => { Close(); _hud?.ShowHall(hall); });
            if (first) return;
            bool confirm = _confirmLeave == f.Id;
            if (f.Tenure == HallTenure.Rented)
            {
                bool given = f.NoticeEndDay >= 0;
                SmallButton(row, given ? "Notice given" : confirm ? "Confirm notice" : "Give notice", 180,
                            confirm ? Negative * 0.85f : ButtonDark, !given, () => LeaveHall(hall));
            }
            else
            {
                int value = _sim.SaleValue(f);
                SmallButton(row, confirm ? $"Confirm sale ${value:N0}" : $"Sell  ${value:N0}", 220, confirm ? Negative * 0.85f : ButtonDark, true, () => LeaveHall(hall));
            }
        }

        /// <summary>Sell / give notice: the first tap asks, the second does it.</summary>
        void LeaveHall(FacilityState f)
        {
            if (_confirmLeave != f.Id) { _confirmLeave = f.Id; _dirty = true; return; }
            _confirmLeave = null;
            bool rented = f.Tenure == HallTenure.Rented;
            string name = f.DisplayName;
            int value = _sim.SaleValue(f);
            if (_sim.TryLeaveHall(f.Id, out string reason))
            {
                ClubAudio.Ui(rented ? Sfx.UiConfirm : Sfx.UiCash);
                Toast(rented ? $"Notice given: {name} closes on day {f.NoticeEndDay}" : $"Sold {name} for ${value:N0}");
            }
            else { ClubAudio.Ui(Sfx.UiError); Toast(reason); }
            _dirty = true;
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
                Note($"Running costs now: upkeep ${hall.UpkeepPerDay:N0} + wages ${C.DailyWages:N0} per day. Purchases count on the day they are made.");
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
            // Match polish: your own games against members (walk mode, PLAY).
            int played = C.ManagerWins + C.ManagerLosses;
            Note(played == 0 ? "Your matches: none yet. In walk mode, PLAY a member (or say yes when one asks you)."
                : $"Your matches: {played} played, {C.ManagerWins} won, {C.ManagerLosses} lost.");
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

        /// <summary>CHAR-010: opens the kit designer on <paramref name="role"/>.</summary>
        void KitsButton(KitRole role)
        {
            var row = NewRow(44f);
            SmallButton(row, "DESIGN KITS", 200, Accent, true, () => KitDesignerUI.Open(role));
            Cell(row, "Squad, coach and staff clothes: colours and cut", 420, 15, FontStyle.Normal, Muted);
        }

        void Gap(float h) => NewRect("Space", _content).gameObject.AddComponent<LayoutElement>().preferredHeight = h;

        /// <summary>Rows whose cells wrap to two lines (coaches): one-line rows let them spill over the rows around.</summary>
        const float TwoLineRow = 50f;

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
