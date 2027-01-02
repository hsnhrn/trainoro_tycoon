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
        RectTransform _content, _into, _goalFill; // _into: where rows are put just now (the page or the panel beside it)
        TMP_Text _goalTitle, _goalHint, _goalStatus, _subtitle;
        ClubPage _tab;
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
            if (s.IsTrainoro && Desk.Post(NewsDesk.TrainoroAsks(_sim, s, () => Open(ClubPage.Sponsors)))) return; // BRAND-003: on the front page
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
            Toast(renewalOffered ? $"{s.Name}'s contract ended: renewal offer in CLUB → MONEY → Sponsors" : $"{s.Name}'s contract ended");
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
                           || _lessonBar != null || (_hud != null && _hud.SettingsOpen); // KI-169: they lay over its title and close button
            bool show = (_sim.CurrentGoal != null || AnyAmbition) && !TutorialUI.Active && !IsOpen && !playing && (_hud == null || _hud.build == null || !_hud.build.IsActive);
            if (show != _goalShown) { _goalShown = show; _goal.SetActive(show); }
            bool alert = _alertWanted && !TutorialUI.Active && !IsOpen && !playing && (_hud == null || ((_hud.build == null || !_hud.build.IsActive) && (!_hud.IsPanelOpen || _alertBg.color != AlertRed)));
            if (alert != _alertShown) { _alertShown = alert; _alert.SetActive(alert); }
            if (alert && _alertMoney != null) _sim.MoneyAdvice.Shown(_alertMoney); // ECO-010: its days count once it is seen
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
            if (_hallHidden.enabled != seen > 0f) _hallHidden.enabled = seen > 0f; // the designers show the hall behind them
            if (_bodyFade.alpha < 1f) _bodyFade.alpha = Mathf.Min(1f, _bodyFade.alpha + Mathf.Min(Time.unscaledDeltaTime, 0.05f) * 7f);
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
                float t = Time.realtimeSinceStartup;
                Rebuild();
                t = (Time.realtimeSinceStartup - t) * 1000f;
                if (t > 50f && Debug.isDebugBuild) Debug.Log($"[DevStats] page {_tab} built in {t:0} ms"); // KI-225
            }
        }

        // ------------------------------------------------------------------ Open / close

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open(ClubPage.Home); // UI-022
        }

        public void Open(ClubPage tab)
        {
            if (_window == null || TrainingHallUI.BlockedByYourGame(visitOk: true)) return; // UI-014: a visited club can be looked into
            HideCard();
            if (_hud != null && _hud.build != null && _hud.build.IsActive) _hud.build.SetActive(false);
            if (_hud != null) _hud.HidePanel();
            Go(tab);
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
                case MoodFix.Club: Open(role == MoodRole.Squad ? ClubPage.Squad : ClubPage.Coaches); break;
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
            _alertMoney = null;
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
                _alertAction = () => Open(ClubPage.Sponsors);
                return;
            }
            Sponsor soonest = null;
            foreach (var s in C.Sponsors.Active) if (s.Warned && (soonest == null || s.LeaveDay < soonest.LeaveDay)) soonest = s;
            _alertWanted = soonest != null;
            if (soonest == null)
            {
                if (MoneyAlert()) return; // ECO-010
                // PACE-002: on the first four days of a new scout report (the match alert can take two of them every week), someone who would strengthen the squad.
                var tip = C.NextRefreshDay - _sim.Day > C.Settings.candidateRefreshDays - 4 ? C.ScoutTip(_sim.Ledger.Money, out _) : null;
                if (tip != null)
                {
                    _alertWanted = true;
                    _alertBg.color = AlertLetter;
                    _alertText.text = $"<b>Scout's tip:</b> {tip.Name} (skill {tip.Skill:0}, up to {tip.Potential}) would make your squad stronger. Tap to see.";
                    _alertAction = () => Open(ClubPage.Squad);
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
            _alertAction = () => Open(ClubPage.Sponsors);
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

        // ------------------------------------------------------------------ Hall staff (SYS-002)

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
            if (no != null) Size(Btn("Cancel", row.transform, no, 22, ButtonDark, CloseWebsite, out _, Sfx.UiBack).gameObject, 180, 64);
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

        /// <summary>MATCH-005: the team's tactic for matches without the manager, and the live match.</summary>
        void TacticRow(League lg, int team)
        {
            var row = NewRow(54f);
            Cell(row, "Tactic", 90, 20, FontStyle.Bold, Muted);
            for (int i = 0; i < MatchTactics.Names.Length; i++)
            {
                var t = (MatchTactic)i;
                SmallButton(row, MatchTactics.Names[i], i == 3 ? 240 : 160, lg.TacticOf(team) == t ? Accent : ButtonDark, true, () => { lg.SetTactic(team, t); _dirty = true; });
            }
            InfoButton(row, "TACTIC", "Defend beats attackers, the backhand beats defenders, Attack beats all-rounders.\n\nIn a match you coach live they may change their way: watch the sign and your bench.");
            Flex(row);
            if (lg.LiveDoneBy(team)) Cell(row, "Played: the result counts on the match day", 480, 20, FontStyle.Bold, Gold, TextAnchor.MiddleRight);
            else if (lg.CanPlayLive(_sim.Day, C, team)) WithIcon(SmallButton(row, lg.RunningMatchOf(team) != null ? "GO ON COACHING" : "COACH THE MATCH LIVE", 380, Accent, true, () => PlayLive(team)), "play_tt");
            else Cell(row, $"Coach it live from {League.LiveDays} days before the match", 480, 20, FontStyle.Normal, Muted, TextAnchor.MiddleRight);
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

        // ------------------------------------------------------------------ Finance

        static string Signed(int v) => v == 0 ? "$0" : $"{(v > 0 ? "+" : "-")}${Mathf.Abs(v):N0}";

        // ------------------------------------------------------------------ Row helpers

        void Toast(string message) { if (_hud != null && !string.IsNullOrEmpty(message)) _hud.Toast(message); }

        void Heading(string text)
        {
            var t = Txt("Heading", _into, 22, TextAnchor.MiddleLeft, FontStyle.Bold, Accent);
            t.text = text;
            t.gameObject.AddComponent<LayoutElement>().preferredHeight = 36;
        }

        void Note(string text)
        {
            var t = Txt("Note", _into, 15, TextAnchor.UpperLeft, FontStyle.Italic, Muted);
            t.text = text;
        }

        void Gap(float h) => NewRect("Space", _into).gameObject.AddComponent<LayoutElement>().preferredHeight = h;

        /// <summary>Rows whose cells wrap to two lines (coaches): one-line rows let them spill over the rows around.</summary>
        const float TwoLineRow = 50f;

        HorizontalLayoutGroup NewRow(float height = RowHeight)
        {
            var row = Row("Row", _into, 12);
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

    }
}
