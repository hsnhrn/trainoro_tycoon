using System;
using System.Collections.Generic;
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
    public partial class ClubUI : MonoBehaviour
    {
        public enum Tab { Staff, Squad, Transfers, League, Clubs, Sponsors, Finance, Reputation, Trends, Honours }
        static readonly string[] TabNames = { "Staff", "Squad", "Transfers", "League", "Clubs", "Sponsors", "Finance", "Reputation", "Trends", "Honours" };
        int _clubPage = -1; // DR-035: rival club shown in the Clubs tab (-1 = the list)
        int _division = -1;     // REGION-001: division shown in the League and Clubs tabs (-1 = ours)
        /// <summary>REGION-001: the region map ("Map" buttons). Set by GameBootstrap.</summary>
        [NonSerialized] public RegionMapUI region;
        FacilityState _watchedMain;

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

        CanvasGroup _windowGroup;
        GameObject _window, _goal, _alert, _rename;
        TMP_InputField _renameInput;
        TMP_Text _renameError;
        TMP_Text _alertText;
        bool _alertWanted, _alertShown;
        bool _alertTurns; int _alertStep; float _alertTurnAt; // MAINT-011
        Action _alertAction;
        RectTransform _content, _goalFill;
        TMP_Text _goalTitle, _goalHint, _goalStatus, _subtitle;
        Image[] _tabImages;
        TMP_Text[] _tabLabels;
        bool? _tabsGerman; // LANG-001: the tabs are measured again when the language changes
        Tab _tab;
        bool _dirty = true, _goalDirty = true, _goalShown = true;

        const float RowHeight = 46f;

        public bool IsOpen => _window != null && _window.activeSelf;

        /// <summary>Rebuilds the open tab next frame (CHAR-010: kit colours named in its notes).</summary>
        public void Refresh() => MarkDirty();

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

            C.Changed += MarkDirty; C.Emblem.Changed += MarkDirty; C.Kits.Changed += MarkDirty;
            _sim.Ledger.MoneyChanged += OnMoney;
            _sim.DayAdvanced += OnDay;
            _sim.Restored += MarkDirty;
            _sim.GoalCompleted += OnGoalCompleted;
            C.ContractRenewed += OnContractRenewed;
            C.PlayerUnhappy += OnPlayerUnhappy; C.PlayerStays += OnPlayerStays; C.PlayerLeft += OnPlayerLeft; // PLAYER-002
            C.PlayerRetiring += OnPlayerRetiring; C.PlayerRetired += OnPlayerRetired;
            _sim.HallsChanged += MarkDirty;
            SubscribeSponsors(true);
            SubscribeTransfers(true);
            SubscribeHonours(true);
            TrophyShelf.Attach(H);
            HallDecor.Attach(FindFirstObjectByType<TrainingHallView>());
            SponsorBannerView.Attach(C);
            ClubSignView.Attach(C); // SITE-001: the club's name on the sign by the car park
            SponsorVisibility.Attach(C); // DR-035: every sponsor on walls and separator boards
            _sim.HallsChanged += WatchMain;
            WatchMain();
            if (_hud != null && _hud.build != null) _hud.build.StateChanged += OnBuildStateChanged;
        }

        void OnDestroy()
        {
            if (life != null) life.PersonTapped -= OnPersonTapped;
            if (_sim == null) return;
            C.Changed -= MarkDirty; C.Emblem.Changed -= MarkDirty; C.Kits.Changed -= MarkDirty;
            _sim.Ledger.MoneyChanged -= OnMoney;
            _sim.DayAdvanced -= OnDay;
            _sim.Restored -= MarkDirty;
            _sim.GoalCompleted -= OnGoalCompleted;
            C.ContractRenewed -= OnContractRenewed;
            C.PlayerUnhappy -= OnPlayerUnhappy; C.PlayerStays -= OnPlayerStays; C.PlayerLeft -= OnPlayerLeft;
            C.PlayerRetiring -= OnPlayerRetiring; C.PlayerRetired -= OnPlayerRetired;
            _sim.HallsChanged -= MarkDirty;
            SubscribeSponsors(false);
            SubscribeTransfers(false);
            SubscribeHonours(false);
            _sim.HallsChanged -= WatchMain;
            if (_watchedMain != null) _watchedMain.Changed -= MarkGoalDirty;
            if (_hud != null && _hud.build != null) _hud.build.StateChanged -= OnBuildStateChanged;
        }

        void MarkDirty() { _dirty = true; _goalDirty = true; }
        void MarkGoalDirty() => _goalDirty = true;

        /// <summary>Goals follow the main club, which can change (REGION-001).</summary>
        void WatchMain()
        {
            if (_watchedMain == _sim.MainFacility) return;
            if (_watchedMain != null) _watchedMain.Changed -= MarkGoalDirty;
            _watchedMain = _sim.MainFacility;
            if (_watchedMain != null) _watchedMain.Changed += MarkGoalDirty;
            _goalDirty = true;
        }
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
            foreach (var h in _sim.Facilities) // MAINT-011
            {
                var news = h.TableNews();
                if (news != null) Toast(_sim.Facilities.Count > 1 ? $"{h.DisplayName}: {news}" : news);
            }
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
            if (s.IsTrainoro && bonus > 0) Celebrate.Big(); // BRAND-003
            Toast(s.IsTrainoro && bonus <= 0 ? $"Trainoro supports you again: ${C.Sponsors.PaidBy(s)}/day" : s.IsTrainoro && C.Sponsors.Active.Count == 1 ? $"Trainoro is your first sponsor: ${C.Sponsors.PaidBy(s)}/day  +${bonus:N0} now" : bonus > 0 ? $"Signed {s.Name}: ${C.Sponsors.PaidBy(s)}/day  +${bonus:N0} now" : $"Renewed {s.Name}: ${C.Sponsors.PaidBy(s)}/day");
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

        void OnSponsorOffered(Sponsor s)
        {
            MarkDirty();
            if (s.IsTrainoro && Desk.Post(NewsDesk.TrainoroAsks(_sim, s, () => Open(Tab.Sponsors)))) return; // BRAND-003: on the front page
            Toast($"Sponsor offer: {s.Name} ({C.Sponsors.CategoryName(s.Category)}, ${C.Sponsors.PaidBy(s)}/day): {s.Reason}");
        }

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
            if (won && !m.Live && NewsDesk.PicturesOn && NewsMayOpen) // UI-018: a picture instead of the message
            {
                Celebrate.Win();
                BannerUI.Show("win", $"MATCH WON {us} : {them}", $"against {opp}{(money != 0 ? $"  ·  {(money > 0 ? "+" : "−")}${Math.Abs(money):N0}" : "")}  ·  Place {lg.Position(League.Us)}{(m.Spectators > 0 ? $"  ·  {m.Spectators} spectators" : "")}", PictureCast.Won(_sim));
                MarkDirty();
                return;
            }
            if (won && !m.Live) Celebrate.Win(); // FX-001 (a live match was celebrated already)
            else ClubAudio.Ui(won ? Sfx.UiConfirm : Sfx.UiBack);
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
            string cup = t.Grand ? "Grand Masters" : "Tournament";
            if (t.WinnerClubId == League.Us && Desk.Post(NewsDesk.TournamentWon(_sim, t, prize))) { MarkDirty(); return; } // UI-018
            if (t.WinnerClubId == League.Us) { Celebrate.Big(); Toast($"{cup} won by {t.WinnerName}!  +${prize:N0}"); }
            else if (t.RunnerUpClubId == League.Us) Toast($"{cup}: {t.RunnerUpName} reached the final  +${prize:N0}");
            else Toast($"{cup} won by {t.WinnerName} ({_sim.League.Rival(t.WinnerClubId)?.Name})");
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
            if (_sim == null) return; // KI-064: scripts reloaded during Play Mode
            UpdateCard();
            if (_alertTurns && Time.unscaledTime >= _alertTurnAt) { _alertTurnAt = Time.unscaledTime + 7f; _alertStep++; _goalDirty = true; }
            if (_goalDirty) { _goalDirty = false; RefreshGoal(); }
            ShowNews();
            // Hidden in build mode, while this window is open and when all goals are done.
            // Match polish: hidden too while you play a game (the opponent's words show at the top of the screen there).
            bool playing = (ClubLifeDirector.Instance != null && ClubLifeDirector.Instance.ManagerPlaying) || GameBootstrap.Visiting
                           || (_hud != null && _hud.SettingsOpen); // KI-169: they lay over its title and close button
            bool show = (_sim.CurrentGoal != null || AnyAmbition) && !TutorialUI.Active && !IsOpen && !playing && (_hud == null || _hud.build == null || !_hud.build.IsActive);
            if (show != _goalShown) { _goalShown = show; _goal.SetActive(show); }
            bool alert = _alertWanted && !TutorialUI.Active && !IsOpen && !playing && (_hud == null || ((_hud.build == null || !_hud.build.IsActive) && (!_hud.IsPanelOpen || _alertBg.color != AlertRed)));
            if (alert != _alertShown) { _alertShown = alert; _alert.SetActive(alert); }
            if (alert) // sit just below the goal widget (its height changes with the hint text)
            {
                var g = (RectTransform)_goal.transform;
                float y = _goalShown ? g.anchoredPosition.y - g.rect.height - 8f : -70f;
                ((RectTransform)_alert.transform).anchoredPosition = new Vector2(0f, y);
            }
            BarsBottom = alert ? BottomOf(_alert) : show ? BottomOf(_goal) : 0f;
            if (!IsOpen) return;
            float seen = KitDesignerUI.IsOpen || EmblemDesignerUI.IsOpen ? 0f : 1f; // its text shone through the kit window on top of it
            if (_windowGroup.alpha != seen) _windowGroup.alpha = seen;
            FollowShownHall();
            var kb = Keyboard.current;
            if (KitDesignerUI.IsOpen || KitDesignerUI.ClosedFrame == Time.frameCount) return; // CHAR-010: its Esc is its own
            if (EmblemDesignerUI.IsOpen || EmblemDesignerUI.ClosedFrame == Time.frameCount) return; // CLUB-LOGO
            if (kb != null && kb.escapeKey.wasPressedThisFrame) { if (_ticket != null) CloseTicket(); else if (_website != null) CloseWebsite(); else Close(); return; } // MATCH-007: the ticket window first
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
            if (IsOpen) Close();
            else Open(_tab);
        }

        public void Open(Tab tab)
        {
            if (_window == null || TrainingHallUI.BlockedByYourGame(visitOk: true)) return; // UI-014: a visited club can be looked into
            HideCard();
            if (_hud != null && _hud.build != null && _hud.build.IsActive) _hud.build.SetActive(false);
            if (_hud != null) _hud.HidePanel();
            _tab = tab;
            _shownId = _hud != null ? _hud.ShownHall?.Id : null;
            Pick(null); // the club on screen
            _window.SetActive(true);
            _dirty = true;
        }

        public void Close()
        {
            if (_window != null) _window.SetActive(false);
            if (_rename != null) _rename.SetActive(false);
            CloseWebsite();
            CloseTicket();
        }

        // ------------------------------------------------------------------ Club name (SITE-001 sign)

        void BuildRename(Transform root)
        {
            var shade = Img("RenameClub", root, new Color(0f, 0f, 0f, 0.6f));
            _rename = shade.gameObject;
            var srt = shade.rectTransform;
            srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one; srt.offsetMin = srt.offsetMax = Vector2.zero;

            // Upper half of the screen: the phone keyboard covers the lower half.
            var panel = ArcadeKit.Window(Img("Panel", shade.transform, Color.white));
            Place(panel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -90f), new Vector2(720, 0));
            VerticalPanel(panel, 30, 14);
            ArcadeKit.HeaderRibbon(Row("Header", panel.transform, 0).transform, "CLUB NAME", 360, 80, 30, 26);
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
                case MoodRole.Robot: return "Robot";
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
            BuildAmbitionRows(rt, head.gameObject); // GOAL-002
        }

        static readonly Color AlertRed = new Color(0.66f, 0.14f, 0.14f, 1f), AlertMatch = new Color(0.80f, 0.38f, 0.04f, 1f), AlertLetter = new Color(0.10f, 0.32f, 0.62f, 0.97f);
        Image _alertBg;

        /// <summary>KI-175: how far the goal and alert bars reach down from the top (0: neither shows); messages go below.</summary>
        public static float BarsBottom { get; private set; }

        static float BottomOf(GameObject bar) { var r = (RectTransform)bar.transform; return r.rect.height - r.anchoredPosition.y; }

        /// <summary>The place of a message at the top: its usual one, or lower when the bars need the room.</summary>
        public static float MessageY(float usual, float barsBottom) => Mathf.Min(usual, -barsBottom - 10f);

        /// <summary>MATCH-005: the match window; the club window closes for it.</summary>
        void PlayLive(int team)
        {
            Close();
            LiveMatchUI.Show(FindAnyObjectByType<GameBootstrap>(), _hud, team);
        }

        void BuildAlert(Transform root)
        {
            var btn = Btn("MembersAlert", root, "", 17, AlertRed, () => _alertAction?.Invoke(), out _alertText);
            _alert = btn.gameObject;
            _alertBg = (Image)btn.targetGraphic;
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

        /// <summary>MAINT-010: worn (orange) or broken (red) tables; a tap shows the table.</summary>
        void TableAlert(TableTrouble t, FacilityState hall)
        {
            _alertWanted = true;
            _alertBg.color = t.Urgent ? AlertRed : AlertMatch;
            string where = _sim.Facilities.Count > 1 ? $"{hall.DisplayName}: " : "";
            _alertText.text = $"<b>{where}{t.title}</b> {t.advice}";
            _alertAction = () => { Close(); StartCoroutine(ShowTable(hall, t.table)); };
        }

        /// <summary>Goes to the table's hall if needed and glides the camera to it.</summary>
        System.Collections.IEnumerator ShowTable(FacilityState hall, PlacedItem table)
        {
            var stage = FindAnyObjectByType<HallStage>();
            if (stage != null && stage.Hall != hall)
            {
                if (_hud != null) _hud.ShowHall(hall);
                float until = Time.unscaledTime + 20f;
                yield return null;
                while ((stage.Busy || stage.Hall != hall) && Time.unscaledTime < until) yield return null;
                yield return null;
            }
            var walk = WalkModeController.Instance;
            var cam = FindAnyObjectByType<OrbitCameraController>();
            if ((walk != null && walk.Active) || cam == null || life == null || !life.ItemCentre(table, out var at)) yield break;
            cam.GlideTo(at + Vector3.up * 0.8f, 8f);
        }

        /// <summary>
        /// Alert bar: "members are leaving" with the main cause and fix, tap opens the hall panel (HAP-003); otherwise a
        /// sponsor about to leave, tap opens the Sponsors tab (SPON-001).
        /// </summary>
        void RefreshAlert()
        {
            _alertBg.color = AlertRed;
            var tables = TableTrouble.Worst(_sim.Facilities, out var tableHall); // MAINT-010
            // MAINT-011: members without a table come first, by turns with a match or a letter that waits for an answer.
            bool shut = tables.level == TableLevel.NoneLeft && tableHall == _sim.MainFacility || tables.Urgent && tableHall.ShutOut > 0;
            var letter = _sim.Stories.Open;
            var pass = _sim.LeagueEnabled ? _sim.League.OpenPass : null; // MATCH-008: takes turns with a letter
            var teams = _sim.LeagueEnabled ? _sim.League.TeamsToCoach(_sim.Day, C) : null; // MATCH-009: the main squad and the bought clubs' teams
            bool match = teams != null && teams.Count > 0;
            _alertTurns = shut && (letter != null || pass != null || match);
            if (shut && !(_alertTurns && _alertStep % 2 == 1)) { TableAlert(tables, tableHall); return; }
            if (match) // MATCH-005: only on the last days before a match
            {
                int team = teams[(shut ? _alertStep / 2 : _alertStep) % teams.Count];
                _alertTurns |= teams.Count > 1;
                var next = _sim.League.NextPairing(team).Value;
                bool home = next.home == team;
                string who = team != League.Us ? _sim.League.Rival(team).Name + ": " : teams.Count > 1 ? C.Name + ": " : "";
                int left = _sim.League.RoundDay(_sim.League.RoundsPlayed) - _sim.Day;
                _alertWanted = true;
                _alertBg.color = AlertMatch;
                int opp = home ? next.away : next.home;
                var running = _sim.League.RunningMatchOf(team);
                if (running != null) // KI-179: the game was closed in the middle of it
                {
                    _alertText.text = $"<b>{who}MATCH PAUSED</b> at {running.GamesUs} : {running.GamesThem} against {running.Opponent}. <b>Tap to go on.</b>";
                    _alertAction = () => PlayLive(team);
                    return;
                }
                _alertText.text = $"<b>{who}{(team == League.Us && opp == _sim.League.ArchRivalId ? "DERBY" : "MATCH")} {(left <= 1 ? "TOMORROW" : $"IN {left} DAYS")}</b> {(home ? "vs" : "at")} {(opp == League.Us ? C.Name : _sim.League.Rival(opp)?.Name)}. <b>Tap to coach your team live.</b>";
                _alertAction = () => PlayLive(team);
                return;
            }
            bool both = pass != null && letter != null;
            _alertTurns |= both;
            if (pass != null && (!both || (shut ? _alertStep / 2 : _alertStep) % 2 == 1))
            {
                int left = Math.Max(1, _sim.League.RoundDay(pass.Round) - _sim.Day);
                _alertWanted = true;
                _alertBg.color = AlertLetter;
                _alertText.text = $"<b>FREE PASS</b> {(pass.Squad ? "for you and your team" : "for you")}: {_sim.League.Rival(pass.HomeId)?.Name} vs {_sim.League.Rival(pass.AwayId)?.Name}, {_sim.League.Settings.divisions[pass.Division].title} league. <b>Tap to go</b> ({left} day{(left == 1 ? "" : "s")} left).";
                _alertAction = () => { OpenLeague(pass.Division); AskTicket(pass.Division, pass.HomeId, pass.AwayId); };
                return;
            }
            if (letter != null) // STORY-001
            {
                int left = Math.Max(1, letter.ExpiresDay - _sim.Day);
                _alertWanted = true;
                _alertBg.color = AlertLetter;
                _alertText.text = $"<b>{_sim.Stories.OpenKind.Title}.</b> A letter for you: tap to decide ({left} day{(left == 1 ? "" : "s")} left).";
                _alertAction = () => { Close(); StoryUI.Show(FindAnyObjectByType<GameBootstrap>()); };
                return;
            }
            if (tables.level != TableLevel.Fine) { TableAlert(tables, tableHall); return; }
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
            if (C.Sponsors.TrainoroAsks != null) // BRAND-003: until it is answered
            {
                _alertWanted = true;
                _alertBg.color = AlertLetter;
                _alertText.text = $"<b>Trainoro</b> wants to support {C.Name}. <b>Tap to see the offer.</b>";
                _alertAction = () => Open(Tab.Sponsors);
                return;
            }
            Sponsor soonest = null;
            foreach (var s in C.Sponsors.Active) if (s.Warned && (soonest == null || s.LeaveDay < soonest.LeaveDay)) soonest = s;
            _alertWanted = soonest != null;
            if (soonest == null)
            {
                // PACE-002: on the first four days of a new scout report (the match alert can take two of them every week), someone who would strengthen the squad.
                var tip = C.NextRefreshDay - _sim.Day > C.Settings.candidateRefreshDays - 4 ? C.ScoutTip(_sim.Ledger.Money, out _) : null;
                if (tip != null)
                {
                    _alertWanted = true;
                    _alertBg.color = AlertLetter;
                    _alertText.text = $"<b>Scout's tip:</b> {tip.Name} (skill {tip.Skill:0}, up to {tip.Potential}) would make your squad stronger. Tap to see.";
                    _alertAction = () => Open(Tab.Squad);
                    return;
                }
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
            if (_alertWanted) // MAINT-011: three lines (German) need a taller bar
            {
                float w = _alertText.rectTransform.rect.width;
                float h = _alertText.GetPreferredValues(Loc.T(_alertText.text), w > 100f ? w : 740f, 0f).y + 18f;
                ((RectTransform)_alert.transform).sizeDelta = new Vector2(760f, Mathf.Max(64f, h));
            }
            if (_goal == null) return;
            var g = _sim.CurrentGoal;
            RefreshAmbitionBox(g != null);
            if (g == null) return;
            _goalTitle.text = $"<color=#{Hex(Accent)}>GOAL {C.GoalsDone + 1}/{Goals.All.Count}</color>  {g.Title}";
            _goalStatus.text = g.Status(_sim);
            SetFill(_goalFill, g.Progress(_sim));
            _goalHint.text = $"{g.Hint}  <color=#{Hex(Gold)}>Reward ${g.Reward:N0}</color>";
        }

        // ------------------------------------------------------------------ Window

        void BuildWindow(Transform root)
        {
            // Opaque: with linear colour space the 92 % panel colour lets the bright hall show through behind dense lists.
            var img = ArcadeKit.Window(Img("ClubWindow", root, Color.white));
            _window = img.gameObject;
            _windowGroup = _window.AddComponent<CanvasGroup>();
            var rt = img.rectTransform;
            Place(rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -22), new Vector2(1330, 836));
            var v = _window.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(32, 32, 24, 26); v.spacing = 12;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;

            var header = Row("Header", rt, 12);
            ArcadeKit.HeaderRibbon(header.transform, "CLUB", 190, 84, 32, 24);
            _tabImages = new Image[TabNames.Length];
            _tabLabels = new TMP_Text[TabNames.Length];
            for (int i = 0; i < TabNames.Length; i++)
            {
                var t = (Tab)i;
                var b = Btn($"Tab_{TabNames[i]}", header.transform, TabNames[i], 18, ButtonDark, () => { _tab = t; _clubPage = -1; _division = -1; _programFor = NoPicker; _dirty = true; }, out var tabLabel);
                // 8 tabs (SYS-004 / DR-035 / LOC-001): each as wide as its label (UI-003: "Reputation" was shrunk in a 100-px tab).
                _tabLabels[i] = tabLabel;
                _tabImages[i] = b.GetComponent<Image>();
            }
            NewRect("Spacer", header.transform).gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            var close = Btn("Close", header.transform, "X", 22, ButtonDark, Close, out _, Sfx.UiBack);
            Size(close.gameObject, 48, 48);
            // Club name · reputation · wages · money on their own line (the header row has no room for them), with Rename.
            var sub = Row("SubtitleRow", rt, 12);
            var prev = Btn("PrevClub", sub.transform, "<", 24, ButtonBlue, () => Step(-1), out _); _prev = prev.gameObject; Size(_prev, 64, 44);
            var next = Btn("NextClub", sub.transform, ">", 24, ButtonBlue, () => Step(1), out _); _next = next.gameObject; Size(_next, 64, 44);
            _logo = EmblemArt.Logo(sub.transform, "Logo", default); Size(_logo.gameObject, 52, 52); // CLUB-LOGO
            _subtitle = SingleLine(Txt("Subtitle", sub.transform, 18, TextAnchor.MiddleLeft, FontStyle.Normal, Muted));
            _subtitle.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            var rename = Btn("Rename", sub.transform, "Rename", 18, ButtonDark, ShowRename, out _);
            Size(rename.gameObject, 130, 44);
            _renameButton = rename.gameObject;
            var logo = Btn("DesignLogo", sub.transform, "Logo & flag", 18, Accent, () => EmblemDesignerUI.Show(C, () => Toast("Your club has a new logo and flag")), out _); // CLUB-LOGO
            Size(logo.gameObject, 150, 44);
            _logoButton = logo.gameObject;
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
            string text = SubtitleText();
            if (_subtitle.text != text) _subtitle.text = text;
        }

        void Rebuild()
        {
            if (_tabsGerman != Loc.German)
            {
                _tabsGerman = Loc.German;
                for (int i = 0; i < _tabImages.Length; i++)
                    Size(_tabImages[i].gameObject, Mathf.Clamp(_tabLabels[i].GetPreferredValues(Loc.T(TabNames[i])).x + 20f, 66f, 130f), 48);
            }
            for (int i = 0; i < _tabImages.Length; i++) _tabImages[i].color = (int)_tab == i ? Accent : ButtonDark;
            if (_scroll != null && _scrolledTab != _tab) { _scrolledTab = _tab; _content.anchoredPosition = Vector2.zero; } // another tab: from the top
            for (int i = _content.childCount - 1; i >= 0; i--)
            {
                var child = _content.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
            ResolveClub();
            RefreshClubHeader();
            SetSubtitle();
            if (_hall == null) { Note("Loading the club…"); return; }
            switch (_tab)
            {
                case Tab.Staff: if (_visit != null) BuildVisitStaff(); else BuildStaff(); break;
                case Tab.Squad: BuildSquad(); break;
                case Tab.Transfers: BuildTransfers(); break;
                case Tab.Sponsors: BuildSponsors(); break;
                case Tab.League: BuildLeague(); break;
                case Tab.Clubs: if (_clubPage > 0) BuildClubPage(_clubPage); else BuildClubs(); break;
                case Tab.Finance: BuildFinance(); break;
                case Tab.Trends: BuildTrends(); break;
                case Tab.Honours: BuildHonours(); break;
                default: BuildReputation(); break;
            }
        }

        // ------------------------------------------------------------------ Staff

        void BuildStaff()
        {
            var hall = _hall;
            int count = 0, wages = 0;
            foreach (var c in C.Coaches) if (C.HallOf(c) == hall.Id) { count++; wages += c.Wage; }
            Heading($"COACHES IN {hall.DisplayName.ToUpperInvariant()}  ({count}, room for {C.CoachSlots(hall.Level)}{(hall.IsMaxLevel ? "" : " · more with hall upgrades")})  ·  ${wages:N0}/day");
            if (count == 0) Note($"No coaches here yet. A club coach makes this club's members happier; a performance coach trains {(_sim.TeamIn(hall) is RivalClub own ? "the team of " + own.Name : "your squad")}.");
            else Note($"In the hall: coaches wear {KitPalette.Name(C.Kits[KitRole.Coach].Main).ToLower()}. Club coaches visit member tables; performance coaches stand beside the squad's table.");
            KitsButton(KitRole.Coach); // CHAR-010
            foreach (var c in C.Coaches)
            {
                if (C.HallOf(c) != hall.Id) continue;
                var row = NewRow(TwoLineRow); // the effect and a wage change take two lines
                Cell(row, c.Name, 180, 18, FontStyle.Bold, Color.white);
                Cell(row, C.Role(c.Role).title, 165, 17, FontStyle.Normal, Muted);
                Stars(row, c.Stars);
                Cell(row, WageText(c.Wage, C.MarketWage(c), c.ContractEndDay), 130, 17, FontStyle.Normal, Color.white);
                Cell(row, CoachEffect(c, hall), 300, 15, FontStyle.Normal, Muted);
                Flex(row);
                int pay = C.CoachSeverance(c);
                int id = c.Id;
                SmallButton(row, $"Let go  ${pay:N0}", 170, ButtonDark, true, () =>
                {
                    if (_sim.TryDismissCoach(id, out string reason)) Toast($"{c.Name} has left");
                    else Toast(reason);
                });
            }

            Gap(10);
            int days = Math.Max(0, C.NextRefreshDay - _sim.Day);
            Heading($"AVAILABLE COACHES  (new candidates in {days} day{(days == 1 ? "" : "s")} · up to {C.MaxCandidateStars}/5 now, higher with reputation · they start in {hall.DisplayName})");
            if (C.CoachCandidates.Count == 0) Note("Everyone has been hired. New candidates arrive next week.");
            foreach (var c in C.CoachCandidates)
            {
                var row = NewRow(TwoLineRow); // the role's description takes two lines
                Cell(row, c.Name, 210, 18, FontStyle.Bold, Color.white);
                Cell(row, C.Role(c.Role).title, 170, 17, FontStyle.Normal, Muted);
                Stars(row, c.Stars);
                Cell(row, $"${c.Wage}/day", 100, 17, FontStyle.Normal, Color.white);
                bool can = C.CanHire(c, hall, _sim.Ledger, out string reason);
                bool spare = can && C.AddsNothing(c, hall); // HAP-008
                Cell(row, !can ? reason : spare ? "Not needed now: your club coaches already cover everyone" : C.Role(c.Role).description, 300, 15, FontStyle.Normal, can && !spare ? Muted : Warning);
                Flex(row);
                int id = c.Id;
                SmallButton(row, $"Hire  ${C.CoachSigningFee(c):N0}", 170, ButtonBlue, can, () =>
                {
                    if (_sim.TryHireCoach(id, hall, out string r)) { ClubAudio.Ui(Sfx.UiCash); Toast($"Hired {c.Name}"); }
                    else { ClubAudio.Ui(Sfx.UiError); Toast(r); }
                });
            }
            BuildHallStaff(hall); // SYS-002
        }

        // ------------------------------------------------------------------ Hall staff (SYS-002)

        static readonly StaffJob[] StaffJobs = { StaffJob.Reception, StaffJob.Cleaner, StaffJob.Cafe, StaffJob.Physio, StaffJob.Maintenance };

        /// <summary>Receptionists, cleaners, café staff and physios of the chosen hall, and the staff market.</summary>
        void BuildHallStaff(FacilityState hall)
        {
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
                if (job == StaffJob.Maintenance) MaintenanceNote(hall); // MAINT-007: condition, broken, worn out, keeping up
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
                    SmallButton(r, $"Let go  ${pay:N0}", 170, ButtonDark, true, () =>
                    {
                        if (_sim.TryDismissStaff(id, out string reason)) Toast($"{s.Name} has left");
                        else Toast(reason);
                    });
                }
            }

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
        /// MAINT-001 / MAINT-007: under the maintenance row (staff hired from the market like the others): the tables'
        /// condition, what is broken or worn out, and whether the staff keep up with the wear and the ageing.
        /// </summary>
        void MaintenanceNote(FacilityState hall)
        {
            var b = hall.EvaluateHappiness();
            string worn = b.conditionPenalty > 0.05f ? $"  <color=#{Hex(Negative)}>−{b.conditionPenalty:0} happiness</color>" : "";
            int broken = b.brokenTables + b.brokenItems; // MAINT-006
            if (broken > 0) worn += $"  <color=#{Hex(Negative)}>{broken} broken</color>";
            int oldOnes = hall.WornOutItems; // SYS-003: too old to repair
            if (oldOnes > 0) worn += $"  <color=#{Hex(Negative)}>{oldOnes} worn out</color>";
            string keep = hall.DailyWearPoints <= 0.01f ? ""
                : hall.MaintenanceStaff == 0 ? $"  <color=#{Hex(Warning)}>nobody repairs: wearing</color>"
                : hall.StaffRepairPerDay + 0.01f < hall.DailyWearPoints ? $"  <color=#{Hex(Warning)}>too few: hire {hall.WorkersShort} more</color>" : "";
            string over = hall.LastDayOverhaulDays > 0.5f ? $"  ·  overhauls took {hall.LastDayOverhaulDays:0} days of age off" : "";
            Note($"   Tables {b.condition:0}%{worn}{keep}{over}");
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
            : job == StaffJob.Cafe ? "More café guests and income" : job == StaffJob.Maintenance ? "Repairs and overhauls tables and furniture"
            : "Faster training, bigger match bonus";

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
                case StaffJob.Maintenance: // MAINT-007
                    return $"Repairs {hall.StaffRepairPerDay:0} points a day  ·  the hall wears {hall.DailyWearPoints:0}" + tail;
                default:
                    return $"+{s.PhysioGainBonus(stars) * k * 100f:0} % squad training  ·  +{s.PhysioMatchBonus(stars) * k * 100f:0} % physio match bonus" + tail;
            }
        }

        string CoachEffect(Coach c, FacilityState hall)
        {
            float office = C.OfficeFactor(hall.Id);
            string tail = office > 1f ? $" · office +{(office - 1f) * 100f:0.#} %" : "";
            if (c.Role == CoachRole.Performance)
            {
                var team = _sim.TeamIn(hall);
                if (team != null && !C.TrainsSquad(c)) // MATCH-009
                {
                    int with = 0; float more = 0f;
                    for (int i = 0; i < team.Players.Count; i++) if (C.TeamCoach(hall.Id, i) == c) { with++; more = _sim.League.TeamCoachingShare(team, team.Players[i]); }
                    return with == 0 ? $"<color=#{Hex(Warning)}>Not needed yet: the other performance coaches train all players</color>"
                                     : $"Training {with}/{C.Settings.performanceCoach.capacity} players here (+{more * 100f:0} % faster)" + tail;
                }
                if (!C.TrainsSquad(c)) return $"<color=#{Hex(Warning)}>Not training: the squad trains in {_sim.MainFacility?.DisplayName}</color>";
                int n = 0;
                foreach (var p in C.Players) if (p.CoachId == c.Id) n++;
                return $"Training {n}/{C.Settings.performanceCoach.capacity} players (×{(C.Settings.coachFactorBase + C.Settings.coachFactorPerStar * c.Stars) * office:0.0} speed)" + tail;
            }
            if (C.IsSpare(c, hall)) return $"<color=#{Hex(Warning)}>Not needed yet: the other club coaches cover all {Math.Max(hall.AdmissionLimit, hall.Members)} members</color>";
            return $"Covers {C.Settings.clubCoach.capacity} members · all here: +{C.CoachingBonus(hall.Id, hall.Members):0} happiness" + tail;
        }

        // ------------------------------------------------------------------ Squad

        void BuildSquad()
        {
            if (NoTeam("SQUAD")) return;
            if (!IsMain) { BuildTeamSquad(_team); return; }
            float quality = _sim.MainFacility?.TrainingQuality ?? 1f;
            Heading($"SQUAD  ({C.Players.Count}/{C.Settings.maxPlayers})   ·   hall training quality ×{quality:0.00}");
            if (C.Players.Count == 0) Note("No squad players yet. Skilled players raise the club's reputation, which brings more members and higher fair prices.");
            else Note($"In the hall: squad players wear {KitPalette.Name(C.Kits[KitRole.Squad].Main).ToLower()} and train in pairs (a lone player trains with the performance coach).");
            KitsButton(KitRole.Squad); // CHAR-010
            ScoutTipRow(); // PACE-002
            if (C.Players.Count > 0) SquadProgramRow();
            foreach (var p in C.Players)
            {
                var row = NewRow();
                Cell(row, p.Name, 150, 18, FontStyle.Bold, Color.white);
                Cell(row, p.HomeGrown ? $"Age {p.Age}\n<color=#{Hex(Positive)}><size=13>own youth</size></color>" : $"Age {p.Age}", 65, 16, FontStyle.Normal, Muted);
                SkillBar(row, p.Skill, p.Potential);
                Cell(row, $"<color=#{Hex(Positive)}>+{C.DailyGain(p, quality):0.00}</color>/day", 95, 16, FontStyle.Normal, Color.white);
                var coach = p.CoachId != 0 ? C.FindCoach(p.CoachId) : null;
                Cell(row, coach != null ? coach.Name : (p.Skill >= p.Potential - 0.01f ? "Can't get better" : "Trains alone (slow)"),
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
                PlayerSecondRow(p); // REGION-001
            }

            BuildYouth(); // YOUTH-001
            Gap(10);
            int days = Math.Max(0, C.NextRefreshDay - _sim.Day);
            Heading($"SCOUTED PLAYERS  (new in {days} day{(days == 1 ? "" : "s")} · better prospects with reputation)");
            if (C.PlayerCandidates.Count == 0) Note("All prospects signed. The scout reports again next week.");
            else Note("The light part of a bar is what a player can still learn. Replace players who can't get better: sign a stronger one, then release the weakest.");
            foreach (var p in C.PlayerCandidates)
            {
                var row = NewRow();
                Cell(row, p.Name, 200, 18, FontStyle.Bold, Color.white);
                Cell(row, $"Age {p.Age}", 70, 16, FontStyle.Normal, Muted);
                SkillBar(row, p.Skill, p.Potential);
                Cell(row, $"${p.Wage}/day", 80, 16, FontStyle.Normal, Color.white);
                bool can = C.CanSign(p, _sim.Ledger, out string reason);
                Cell(row, !can ? reason : p.FromAcademy ? $"<color=#{Hex(Positive)}>Star academy trial</color>" : "", 270, 15, FontStyle.Normal, Warning);
                Flex(row);
                int id = p.Id;
                SmallButton(row, $"Sign  ${C.PlayerSigningFee(p):N0}", 170, ButtonBlue, can, () =>
                {
                    if (_sim.TrySignPlayer(id, out string r)) { ClubAudio.Ui(Sfx.UiCash); Toast($"Signed {p.Name}"); }
                    else { ClubAudio.Ui(Sfx.UiError); Toast(r); }
                }).name = "Sign"; // the tutorial points at it
            }
            if (_team != null) { Gap(10); BuildTeamSquad(_team); } // the main club can be a bought one, with its own team too
        }

        /// <summary>PACE-002: a scouted player who would strengthen the squad, with one button for the change.</summary>
        void ScoutTipRow()
        {
            var tip = C.ScoutTip(_sim.Ledger.Money, out var old);
            if (tip == null) return;
            var row = NewRow(TwoLineRow);
            Cell(row, "SCOUT'S TIP", 130, 18, FontStyle.Bold, Gold);
            string who = $"{tip.Name}: skill {tip.Skill:0}, up to {tip.Potential}, age {tip.Age}";
            Cell(row, old != null
                ? $"{who}\n<size=16><color=#{Hex(Muted)}>Better than {old.Name}: skill {old.Skill:0}, up to {old.Potential}, age {old.Age}</color></size>"
                : $"{who}\n<size=16><color=#{Hex(Muted)}>Would make your squad stronger, and there is room</color></size>", 640, 18, FontStyle.Bold, Color.white);
            Flex(row);
            int id = tip.Id, oldId = old?.Id ?? 0;
            string name = tip.Name, oldName = old?.Name;
            SmallButton(row, old != null ? $"Swap  ${C.PlayerSigningFee(tip):N0}" : $"Sign  ${C.PlayerSigningFee(tip):N0}", 190, ButtonBlue, true, () =>
            {
                if (_sim.TryReplacePlayer(id, oldId, out string r)) { ClubAudio.Ui(Sfx.UiCash); Toast(oldName != null ? $"Signed {name}. {oldName} leaves the squad" : $"Signed {name}"); }
                else { ClubAudio.Ui(Sfx.UiError); Toast(r); }
            });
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
            if (NoTeam("SPONSORS")) { ScoreboardNote(); return; }
            if (!IsMain) { BuildTeamSponsors(_team); ScoreboardNote(); return; }
            var book = C.Sponsors;
            var lg = _sim.League;
            var ctx = C.SponsorContext(_sim.MainFacility);
            Heading($"YOUR SPONSORS  ({book.OthersCount}/{book.TotalSlots})   ·   ${book.DailyIncome:N0}/day   ·   sponsors follow your squad's results");
            if (book.OthersCount == 0)
                Note(_sim.LeagueEnabled ? "Win league matches and tournaments: companies notice clubs that do well, and some leave rivals for you."
                                        : "Sponsors come with league results.");
            int extra = Mathf.RoundToInt((book.PayFactor - 1f) * 100f); // KI-224
            if (extra > 0) Note($"Your halls and extras bring +{extra} % sponsor pay. It is included here.");
            var shares = book.BoardShares();
            var onShirts = book.ShirtNames(League.Us, lg); // BRAND-001
            foreach (SponsorCategory cat in new[] { SponsorCategory.Title, SponsorCategory.Premium, SponsorCategory.Partner, SponsorCategory.Supporter })
                foreach (var s in book.Active)
                {
                    if (s.Category != cat) continue;
                    float share = 0f; foreach (var e in shares) if (e.sponsor == s) share = e.share;
                    var row = NewRow();
                    Cell(row, s.Name, 250, 18, FontStyle.Bold, Color.white);
                    Cell(row, $"{book.CategoryName(s.Category)}  <size=16><color=#{Hex(Muted)}>{VisibilityText(s.Category, share, Array.IndexOf(onShirts, s.Name) >= 0)}</color></size>", 250, 17, FontStyle.Normal, Accent);
                    Cell(row, $"${book.PaidBy(s)}/day", 90, 17, FontStyle.Normal, Color.white);
                    Cell(row, s.IsTrainoro ? "No end" : $"{Math.Max(0, s.EndDay - _sim.Day)} days left", 120, 17, FontStyle.Normal, Muted);
                    Cell(row, TargetText(s, ctx), s.Warned ? 180 : 220, 16, FontStyle.Normal, s.TargetDone && s.TargetKind != SponsorTargetKind.None ? Positive : Muted);
                    Flex(row);
                    if (s.IsTrainoro) WebsiteButton(row);
                    if (s.Warned) Cell(row, $"May leave in {Math.Max(0, s.LeaveDay - _sim.Day)} days: {s.Reason}", 220, 16, FontStyle.Bold, Negative, TextAnchor.MiddleRight);
                    SmallButton(row, "Leave", 110, ButtonDark, true, () => AskLeave(s));
                }

            ScoreboardNote();

            Gap(10);
            Heading("OFFERS  (companies react to your league and tournament results every week)");
            if (book.Offers.Count == 0) Note(_sim.LeagueEnabled && lg.Started ? "No offers this week. Better results bring offers, also from companies that sponsor your rivals." : "No offers yet.");
            foreach (var o in book.Offers)
            {
                var row = NewRow(66f);
                Cell(row, o.Renewal ? $"{o.Name}  <size=16><color=#{Hex(Muted)}>renewal</color></size>" : o.Name, 230, 18, FontStyle.Bold, Color.white);
                Cell(row, book.CategoryName(o.Category), 100, 17, FontStyle.Normal, Accent);
                Cell(row, $"${book.PaidBy(o)}/day · {(o.IsTrainoro ? "no end" : $"{o.ContractDays} days")}", 190, 17, FontStyle.Normal, Color.white);
                bool can = book.CanSign(o, _sim.Day, C.Reputation, out string reason);
                Cell(row, can ? (o.Reason ?? "") : reason, 300, 16, FontStyle.Normal, can ? Muted : Warning);
                Flex(row);
                int id = o.Id;
                if (!o.Quiet) SmallButton(row, "No thanks", 120, ButtonDark, true, () => _sim.DeclineSponsor(id), Sfx.UiBack);
                SmallButton(row, o.SigningBonus > 0 ? $"Sign  +${o.SigningBonus:N0}" : o.IsTrainoro ? "Sign" : "Renew", 160, ButtonBlue, can, () =>
                {
                    if (!_sim.TrySignSponsor(id, out string r)) { ClubAudio.Ui(Sfx.UiError); Toast(r); }
                });
            }
            if (_team != null) { Gap(10); BuildTeamSponsors(_team); }
        }

        /// <summary>SPON-002: opens the phone's browser, only after a question. The plain home page, no shop (store rules, DR-133).</summary>
        const string TrainoroAddress = "https://trainoro.com";
        void WebsiteButton(HorizontalLayoutGroup row) => SmallButton(row, "trainoro.com", 150, Accent, true, AskWebsite);

        void AskWebsite() => AskOver("TRAINORO", "Open trainoro.com in your browser? It is the website of our table tennis training app. Your club waits here.",
            "Cancel", "Open", Accent, true, () => Application.OpenURL(TrainoroAddress));

        /// <summary>BRAND-003: a contract can be ended at once; the signing bonus goes back.</summary>
        void AskLeave(Sponsor s)
        {
            bool can = C.Sponsors.CanLeave(s, _sim.Ledger, out string why);
            string price = s.SigningBonus > 0 ? $"You pay back the signing bonus of ${s.SigningBonus:N0} and lose ${C.Sponsors.PaidBy(s):N0} a day." : $"It costs nothing, but you lose ${C.Sponsors.PaidBy(s):N0} a day.";
            string body = $"End the contract with {s.Name}? {price}" + (s.IsTrainoro ? "\nThe offer stays here, so you can come back at any time." : "") + (can ? "" : $"\n<color=#{Hex(Warning)}>{why}.</color>");
            int id = s.Id; string name = s.Name;
            AskOver("LEAVE SPONSOR", body, "Stay", "Leave", ArcadeKit.CloseRed * 0.9f, can, () =>
            {
                if (_sim.TryLeaveSponsor(id, out string r)) Toast($"You left {name}"); else { ClubAudio.Ui(Sfx.UiError); Toast(r); }
            });
        }

        /// <summary>A question over the window.</summary>
        void AskOver(string title, string body, string no, string yes, Color yesColour, bool can, Action then)
        {
            if (_website != null) return;
            var shade = Img("Website", _rename.transform.parent, new Color(0f, 0f, 0f, 0.6f));
            _website = shade.gameObject;
            var srt = shade.rectTransform;
            srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one; srt.offsetMin = srt.offsetMax = Vector2.zero;
            var panel = ArcadeKit.Window(Img("Panel", shade.transform, Color.white));
            Place(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(720, 0));
            VerticalPanel(panel, 30, 18);
            ArcadeKit.HeaderRibbon(Row("Header", panel.transform, 0).transform, title, 420, 80, 30, 26);
            Txt("Body", panel.transform, 22, TextAnchor.UpperLeft, FontStyle.Normal, Color.white).text = body;
            var row = Row("Buttons", panel.transform, 16);
            NewRect("Spacer", row.transform).gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            Size(Btn("Cancel", row.transform, no, 22, ButtonDark, CloseWebsite, out _, Sfx.UiBack).gameObject, 180, 64);
            var ok = Btn("Open", row.transform, yes, 22, yesColour, () => { CloseWebsite(); then(); }, out _);
            ok.interactable = can;
            Size(ok.gameObject, 180, 64);
        }
        GameObject _website;
        void CloseWebsite() { if (_website != null) Destroy(_website); _website = null; }

        static string VisibilityText(SponsorCategory c, float share, bool shirt)
        {
            string text, boards = $"{share * 100f:0}% of boards";
            switch (c)
            {
                case SponsorCategory.Title: text = $"main banner, {boards}"; break;
                case SponsorCategory.Premium: text = $"own wall banner, {boards}"; break;
                case SponsorCategory.Partner: text = $"wall sign, {boards}"; break;
                default: text = boards; break;
            }
            return shirt ? $"squad shirts, {text}" : text;
        }

        string TargetText(Sponsor s, SponsorContext ctx)
        {
            if (s.TargetKind == SponsorTargetKind.None) return "No bonus target";
            string what = s.TargetKind == SponsorTargetKind.LeagueWins ? $"Win {s.TargetValue} league matches" + (s.TargetDone ? "" : $" ({ctx.leagueWins} so far)")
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
            if (NoTeam("LEAGUE")) return;
            DivisionButtons();
            if (_division >= 0 && _division != FocusDivision) { BuildDivisionTable(_division); return; }
            if (!IsMain) { BuildTeamLeague(_team); return; }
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
                string record = _sim.Stories.RecordText(opp.Id); // STORY-001
                if (opp.Id == lg.ArchRivalId || record.Length > 0)
                    Note($"{(opp.Id == lg.ArchRivalId ? $"<color=#{Hex(Accent)}>Your arch-rivals</color>  ·  " : "")}{(record.Length > 0 ? record : "never met before")}");
                TacticRow(lg, lg.LineupOf(opp), League.Us);
            }
            else Note($"Season finished. The next season starts in {Math.Max(0, lg.SeasonEndDay - _sim.Day)} days.");

            BuildDivisionTable(lg.Division, false);
            BuildOurMatches(lg, div);
            if (_team != null)
            {
                Note($"{_team.Name}, the bought team of this hall: {League.Ordinal(lg.Position(_team.Id))} in the {lg.Settings.divisions[_team.Division].title} league.");
                TeamMatch(_team);
            }
        }

        /// <summary>MATCH-005: the team's tactic for matches without the manager, the opponents' styles, and the live match.</summary>
        void TacticRow(League lg, List<RivalPlayer> opponents, int team)
        {
            var styles = opponents.ConvertAll(p => $"{p.Name} ({MatchTactics.StyleNames[(int)MatchTactics.StyleOf(p.Id)].ToLowerInvariant()})");
            Note($"They play: {string.Join(", ", styles)}  ·  Defend beats attackers, the backhand beats defenders, Attack beats all-rounders  ·  In a match you coach live they may change their way: watch the sign and your bench");
            var row = NewRow(48f);
            Cell(row, "Tactic", 80, 17, FontStyle.Bold, Muted);
            for (int i = 0; i < MatchTactics.Names.Length; i++)
            {
                var t = (MatchTactic)i;
                SmallButton(row, MatchTactics.Names[i], i == 3 ? 240 : 150, lg.TacticOf(team) == t ? Accent : ButtonDark, true, () => { lg.SetTactic(team, t); _dirty = true; });
            }
            if (lg.LiveDoneBy(team)) Cell(row, "Played: the result counts on the match day", 480, 17, FontStyle.Normal, Gold);
            else if (lg.CanPlayLive(_sim.Day, C, team)) SmallButton(row, lg.RunningMatchOf(team) != null ? "GO ON COACHING" : "COACH THE MATCH LIVE", 300, ButtonBlue, true, () => PlayLive(team));
            else Cell(row, $"Coach it live from {League.LiveDays} days before the match", 480, 17, FontStyle.Normal, Muted);
        }

        /// <summary>REGION-001: every division is played; the buttons pick the one shown.</summary>
        void DivisionButtons()
        {
            var lg = _sim.League;
            var row = NewRow(44f);
            int focus = FocusDivision, shown = _division < 0 ? focus : _division;
            for (int i = 0; i < lg.Settings.divisions.Length; i++)
            {
                int d = i;
                SmallButton(row, lg.Settings.divisions[i].title + (i == focus ? (IsMain || _team == null ? " (you)" : " (here)") : ""), 190, i == shown ? Accent : ButtonDark, true, () => { _division = d; _dirty = true; });
            }
        }

        void BuildDivisionTable(int division, bool heading = true)
        {
            var lg = _sim.League;
            float ours = lg.OurStrength(C);
            if (heading)
                Heading($"{lg.Settings.divisions[division].title.ToUpperInvariant()} LEAGUE  ·  season {lg.Season}  ·  top 2 go up, bottom 2 go down");
            if (heading) WhatWaits(division); // MATCH-007
            NextMatches(division);
            var head = NewRow(30f);
            Cell(head, "#", 40, 16, FontStyle.Bold, Muted);
            Cell(head, "", 32, 16, FontStyle.Bold, Muted);
            Cell(head, "Club", 300, 16, FontStyle.Bold, Muted);
            foreach (var t in new[] { "P", "W", "L", "Games", "Pts", "Form", "Strength" })
                Cell(head, t, t == "Games" || t == "Form" || t == "Strength" ? 110 : 60, 16, FontStyle.Bold, Muted);
            var sorted = lg.Sorted(division);
            for (int i = 0; i < sorted.Count; i++)
            {
                var st = sorted[i];
                bool us = st.ClubId == League.Us;
                var r = us ? null : lg.Rival(st.ClubId);
                var row = NewRow(34f);
                bool focus = st.ClubId == FocusId;
                var col = focus ? Accent : Color.white;
                Cell(row, $"{i + 1}", 40, 17, FontStyle.Bold, i < 2 ? Positive : i >= sorted.Count - 2 ? Negative : col);
                Size(EmblemArt.Logo(row.transform, "Logo", us ? C.Emblem.Design : _sim.EmblemOf(r)).gameObject, 32, 32); // CLUB-LOGO
                Cell(row, us ? (focus ? C.Name : $"{C.Name}  <size=14><color=#{Hex(Accent)}>your squad</color></size>") : r.OwnedByUs && !focus ? $"{r.Name}  <size=14><color=#{Hex(Accent)}>yours</color></size>" : r.Name, 300, 17, focus ? FontStyle.Bold : FontStyle.Normal, col);
                Cell(row, $"{st.Played}", 60, 17, FontStyle.Normal, col);
                Cell(row, $"{st.Won}", 60, 17, FontStyle.Normal, col);
                Cell(row, $"{st.Lost}", 60, 17, FontStyle.Normal, col);
                Cell(row, $"{st.GamesFor}–{st.GamesAgainst}", 110, 17, FontStyle.Normal, col);
                Cell(row, $"{st.Points}", 60, 17, FontStyle.Bold, col);
                Cell(row, FormText(us ? lg.OurForm : r.Form), 110, 17, FontStyle.Normal, col);
                Cell(row, $"{(us ? ours : lg.RivalStrength(r)):0}", 110, 17, FontStyle.Normal, col);
            }
        }

        void BuildOurMatches(League lg, DivisionSettings div)
        {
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
            if (C.HostsGrandMasters) // REGION-001
            {
                int gm = lg.GrandMastersDay; var g = lg.LastGrandMasters;
                Note($"Grand Masters at Crown Bay: the world's best {lg.Settings.grandMastersPlayers}, once a season, " +
                     (gm > _sim.Day ? $"in {gm - _sim.Day} days" : "next season") + $", winner's prize ${lg.Settings.grandMastersPrize:N0}" +
                     (g != null ? $"  ·  last winner: {g.WinnerName}{(g.WinnerClubId == League.Us ? " (yours!)" : "")}" : ""));
            }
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
            foreach (var c in C.Coaches) if (IsMain ? C.TrainsSquad(c) : c.Role == CoachRole.Performance && C.HallOf(c) == _hall?.Id) ourCoaching += c.Wage;
            DivisionButtons();
            int division = _division < 0 ? FocusDivision : _division;
            Heading($"CLUBS IN THE {lg.Settings.divisions[division].title.ToUpperInvariant()} LEAGUE  ·  your performance coaching ${ourCoaching:N0}/day  ·  tap a club for its squad and sponsors");
            foreach (var st in lg.Sorted(division))
            {
                if (st.ClubId == League.Us || st.ClubId == FocusId) continue; // the others
                var r = lg.Rival(st.ClubId);
                int sponsors = 0; foreach (var _ in C.Sponsors.SponsorsOf(r.Id)) sponsors++;
                var row = NewRow();
                Cell(row, $"{lg.Position(r.Id)}", 40, 17, FontStyle.Bold, Muted);
                Cell(row, r.Name, 290, 18, FontStyle.Bold, Color.white);
                Cell(row, $"strength {lg.RivalStrength(r):0}", 115, 17, FontStyle.Normal, Color.white);
                Cell(row, $"coaching ${r.CoachBudget}/day", 170, 17, FontStyle.Normal, r.CoachBudget > ourCoaching ? Warning : Muted);
                Cell(row, $"{sponsors} sponsor{(sponsors == 1 ? "" : "s")}", 130, 17, FontStyle.Normal, Muted);
                Cell(row, FormText(r.Form), 110, 17, FontStyle.Normal, Color.white);
                Flex(row);
                int id = r.Id;
                MapButton(row, r);
                SmallButton(row, "View", 110, ButtonBlue, true, () => { _clubPage = id; _dirty = true; });
            }
        }

        /// <summary>REGION-001: shows the club on the region map (visit or buy it there).</summary>
        void MapButton(HorizontalLayoutGroup row, RivalClub r)
        {
            if (region == null || _visit != null || string.IsNullOrEmpty(r.MapId)) return;
            SmallButton(row, "Map", 100, ButtonDark, true, () => region.Open(r.MapId));
        }

        void BuildClubPage(int rivalId)
        {
            var lg = _sim.League;
            var r = lg.Rival(rivalId);
            if (r == null) { _clubPage = -1; BuildClubs(); return; }
            var top = NewRow();
            SmallButton(top, "‹ All clubs", 160, ButtonDark, true, () => { _clubPage = -1; _dirty = true; }, Sfx.UiBack);
            Cell(top, $"  {r.Name}", 500, 24, FontStyle.Bold, Accent);
            Flex(top);
            MapButton(top, r);
            Note($"{League.Ordinal(lg.Position(r.Id))} in the {lg.Settings.divisions[r.Division].title} league  ·  strength {lg.RivalStrength(r):0} (you {lg.OurStrength(C):0})  ·  " +
                 $"coach budget ${r.CoachBudget}/day (match bonus +{lg.RivalBonus(r):0})  ·  form {FormText(r.Form)}");
            Heading("SQUAD");
            TeamPlayers(r);
            if (r.OwnedByUs) SendPlayers(r);
            Heading("SPONSORS");
            TeamSponsorRows(r);
            Note("Sponsors follow results: beat this club and some of its sponsors may come to you; lose to it and yours may go there.");
            HeadToHead(r);
        }

        // ------------------------------------------------------------------ Finance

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
            if (_visit != null) { BuildVisitTrends(); return; }
            var hall = _hall;
            var days = _sim.HistoryOf(hall).Days;
            if (days.Count == 0) { Heading("TRENDS"); Note($"Charts of {hall.DisplayName} appear after the next day."); return; }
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
            Heading($"REPUTATION{(_sim.Facilities.Count > 1 ? " OF ALL YOUR CLUBS" : "")}  ·  {last.Reputation:0} ({Club.ReputationTitle(last.Reputation)})");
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
            if (!IsMain) { BuildClubAlone(); return; }
            float rep = C.Reputation;
            var b = C.EvaluateReputation(_sim.MainFacility);
            Heading(_sim.Facilities.Count > 1 ? "REPUTATION  ·  shared by all your clubs" : "REPUTATION");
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
            ReputationPoints(b, true);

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
            Gap(6);
            Heading("YOUR OPPONENTS"); // PLAY-001
            int open = Opponents.Unlocked(C.ManagerStars);
            for (int i = 0; i < Opponents.Count; i++)
            {
                var row = NewRow(36f);
                bool known = i < open;
                Cell(row, Opponents.Name((OpponentKind)i), 260, 17, FontStyle.Bold, known ? Color.white : Muted);
                for (int k = 0; k < Opponents.MaxStars; k++)
                {
                    var star = Img("Star", row.transform, k < C.ManagerStars(i) ? Gold : new Color(1f, 1f, 1f, 0.18f));
                    star.sprite = Icon("star"); star.preserveAspect = true; star.raycastTarget = false;
                    Size(star.gameObject, 26, 26);
                }
                Cell(row, known ? Opponents.About((OpponentKind)i) : "Beat the one above first.", 560, 15, FontStyle.Normal, Muted);
            }
            Note("Win: 1 star. Win by 3 points or more: 2. Lose one point at most: 3.");
        }

        void ReputationPoints(ReputationBreakdown b, bool ours)
        {
            var s = C.Settings;
            Heading("WHAT BUILDS IT");
            PointsRow("Hall level", b.hallLevel, s.pointsPerHallLevel * 5, $"{s.pointsPerHallLevel:0} per level");
            PointsRow("Club size", b.size, s.maxSizePoints, $"full at {s.membersForFullSize} members");
            PointsRow("Member mood", b.mood, s.maxMoodPoints, "happy members talk; unhappy ones too (negative below 50)");
            PointsRow(ours ? "Squad skill" : "Team skill", b.squad, s.pointsPerSquadSkill * 100f, $"average of {(ours ? "your" : "its")} best {s.squadPlayersCounted} players");
            PointsRow("Coaches", b.coaches, s.maxCoachPoints, $"{s.pointsPerCoachStar:0.#} per coach rating point");
            PointsRow("Overcrowding", b.crowding, 35f, $"members above optimal beyond {s.reputationFreeOverflow * 100f:0}% give the club a bad name");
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
            SmallButton(row, "DESIGN LOGO & FLAG", 260, Accent, true, () => EmblemDesignerUI.Show(C, MarkDirty));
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

        static Button SmallButton(HorizontalLayoutGroup row, string label, float width, Color color, bool interactable, Action onClick, Sfx? sound = Sfx.UiClick)
        {
            var b = Btn("Button", row.transform, label, 17, color, onClick, out _, sound);
            var le = b.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = le.minWidth = width;
            b.interactable = interactable;
            var colors = b.colors;
            colors.disabledColor = new Color(0.45f, 0.45f, 0.5f, 0.5f);
            b.colors = colors;
            return b;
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
            Size(bar.gameObject, 118, 12);
            bar.gameObject.AddComponent<Image>().color = new Color(1, 1, 1, 0.12f);
            var pot = Img("Potential", bar, new Color(UIKit.Accent.r, UIKit.Accent.g, UIKit.Accent.b, 0.3f)).rectTransform;
            SetFill(pot, potential / 100f);
            var fill = Img("Fill", bar, Accent).rectTransform;
            SetFill(fill, skill / 100f);
            var pt = Txt("Potential", holder, 14, TextAnchor.MiddleLeft, FontStyle.Normal, Muted);
            pt.text = $"up to {potential}";
            Size(pt.gameObject, 72, 24);
        }
    }
}
