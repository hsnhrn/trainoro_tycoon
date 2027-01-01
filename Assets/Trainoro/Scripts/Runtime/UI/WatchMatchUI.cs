using System.Text;
using TMPro;
using Trainoro.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>
    /// MATCH-007 (DR-134): a match of another league from the stand or from a seat at the court. The club's clock stands still;
    /// the rallies worth seeing are played as in a coached match, but there is nothing to decide. You clap, cheer and wave the flag of
    /// your team; at the right moment the crowd joins in (<see cref="CrowdMood"/>). The result was fixed with the ticket, so
    /// leaving early costs nothing: until the match day the ticket lets you in again, where you left (MATCH-008).
    /// </summary>
    public sealed class WatchMatchUI : MonoBehaviour
    {
        static WatchMatchUI _open;
        public static bool IsOpen => _open != null;
        public static int ClosedFrame { get; private set; } = -1;

        const float PassSeconds = 0.28f, AfterShown = 1.9f, GamePause = 3.4f, EndSeconds = 7.5f, ShakeAt = 2.4f;

        LiveMatch _m;
        WatchTicket _ticket;
        ArenaVisit _visit;
        GameBootstrap _boot;
        TrainingHallUI _hud;
        MatchArena _arena;
        readonly MatchHighlights _picks = new MatchHighlights();
        readonly CrowdMood _mood = new CrowdMood();
        float _speedBefore, _wait, _hintUntil;
        bool _brief, _result, _ending, _shaken, _leaving, _showing, _wonIt, _ended, _nextPair, _loud;
        int _seen, _view;
        int _us0, _them0, _gamesUs, _gamesThem;
        LiveMatch.Fighter _usNow, _themNow;
        string _say = "";
        WatchReport _report;

        MatchScoreBar _score;
        TMP_Text _feed, _history, _viewLabel, _briefLabel, _moodText, _resultText, _resultSub;
        RectTransform _root, _moodFill;
        GameObject _feedBack, _controls, _resultBox;
        Button _clap, _cheer, _flag;
        readonly StringBuilder _log = new StringBuilder();

        public static void Show(GameBootstrap boot, TrainingHallUI hud, WatchTicket ticket)
        {
            if (LiveMatchUI.IsOpen || boot == null || boot.Simulation == null) return;
            var sim = boot.Simulation; var lg = sim.League;
            var m = lg.WatchMatch(ticket);
            RivalClub home = lg.Rival(ticket?.HomeId ?? 0), away = lg.Rival(ticket?.AwayId ?? 0);
            if (m == null || home == null || away == null) return;
            _open = new GameObject("WatchMatchUI").AddComponent<WatchMatchUI>();
            _open._m = m; _open._ticket = ticket; _open._boot = boot; _open._hud = hud;
            var visit = _open._visit = new ArenaVisit { ticket = ticket, home = home.Name, away = away.Name, homeId = home.Id, awayId = away.Id, homeLogo = sim.EmblemOf(home), awayLogo = sim.EmblemOf(away) };
            foreach (var p in sim.Club.Players) if (ticket.Squad.Contains(p.Id)) visit.squad.Add(p.Name);
            boot.Save(); // the ticket is paid
            _open._speedBefore = boot.Clock.Speed;
            boot.Clock.SetSpeed(0f);
            _open.Build();
            _open._arena = new GameObject("MatchArena").AddComponent<MatchArena>();
            _open._arena.Open(m, ticket.Division, () => _open?._root.gameObject.SetActive(true), visit);
        }

        string TeamOf(bool home) => home ? _visit.home : _visit.away;
        string Ours => TeamOf(_ticket.ForHome);

        void Build()
        {
            EnsureEventSystem();
            var root = _root = SafeRoot(CreateCanvas("WatchMatchCanvas", transform, LiveMatchUI.Order));
            root.gameObject.SetActive(false); // until the arena is there
            _score = new MatchScoreBar(root, _visit.homeLogo, _visit.awayLogo);
            _score.Highlight(_ticket.ForHome);

            _history = MatchScoreBar.Label("History", root, 20, TextAnchor.UpperLeft, Color.white, 24, -20, 300, 260);
            _history.enableAutoSizing = false;
            _history.textWrappingMode = TextWrappingModes.Normal;

            Place((RectTransform)Btn("Close", root, "X", 26, ButtonDark, Close, out _, Sfx.UiBack).transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-20, -16), new Vector2(76, 76));

            var feed = Img("FeedBack", root, new Color(MatchScoreBar.Back.r, MatchScoreBar.Back.g, MatchScoreBar.Back.b, 1f));
            feed.raycastTarget = false;
            Place(feed.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -134), new Vector2(1000, 50));
            _feedBack = feed.gameObject;
            _feed = SingleLine(Txt("Feed", feed.transform, 26, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white));
            Fill(_feed.rectTransform, new Vector2(16, 0), new Vector2(-16, 0));

            _controls = NewRect("Controls", root).gameObject;
            var c = (RectTransform)_controls.transform;
            Place(c, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 16), new Vector2(1840, 164));
            var mood = Img("Mood", c, MatchScoreBar.Back); mood.raycastTarget = false;
            Place(mood.rectTransform, new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(1020, 56));
            _moodText = SingleLine(Txt("MoodText", mood.transform, 22, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white));
            Place(_moodText.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(18, 0), new Vector2(560, 44));
            _moodFill = ProgressBar("MoodBar", mood.transform, 400, 24, Gold, out var back);
            Place(back.rectTransform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-18, 0), new Vector2(400, 24));

            float x = 0f;
            Button Big(string name, string label, Color col, System.Action act, float w, out TMP_Text text, Sfx? sound = Sfx.UiClick)
            {
                var b = Btn(name, c, label, 26, col, act, out text, sound);
                SingleLine(text);
                Place((RectTransform)b.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -66f), new Vector2(w, 98f));
                x += w + 12f;
                return b;
            }
            _clap = Big("Clap", "CLAP", ButtonBlue, () => Do(FanAction.Clap), 270, out _, null);
            _cheer = Big("Cheer", "CHEER", Accent, () => Do(FanAction.Cheer), 270, out _, null);
            _flag = Big("Flag", "WAVE FLAG", ButtonBlue, () => Do(FanAction.Flag), 290, out _, null);
            Big("View", "", ButtonDark, NextView, 420, out _viewLabel);
            Big("Fast", "", ButtonDark, () => { _brief = !_brief; Refresh(); }, 270, out _briefLabel);
            Big("Finish", "To the result", ButtonDark, ToTheResult, 260, out _);

            var res = Img("Result", root, MatchScoreBar.Back);
            Place(res.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 16), new Vector2(1240, 420));
            _resultBox = res.gameObject;
            _resultText = MatchScoreBar.Label("Text", res.transform, 46, TextAnchor.MiddleCenter, Gold, 20, -14, 1200, 72);
            _resultSub = Txt("Sub", res.transform, 24, TextAnchor.UpperCenter, FontStyle.Normal, Color.white);
            Place(_resultSub.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -92), new Vector2(1160, 206));
            Place((RectTransform)Btn("Done", res.transform, "CONTINUE", 32, Accent, Close, out _, Sfx.UiConfirm).transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 18), new Vector2(500, 96));

            _wait = 0.6f;
            _say = $"{_visit.home} vs {_visit.away}  ·  you cheer for {Ours}";
            _seen = _m.History.Count; // MATCH-008: seen on the last visit
            foreach (var g in _m.History) LogGame(g);
            if (_ticket.Begun) _say = "The match goes on where you left it.";
            Take();
            Refresh();
        }

        static void Fill(RectTransform rt, Vector2 min, Vector2 max) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = min; rt.offsetMax = max; }

        static ClubLifeDirector Life => ClubLifeDirector.Instance;
        bool In3D => _arena != null && _arena.Info != null && Life != null && Life.InArena;

        /// <summary>The screen catches up with the match.</summary>
        void Take()
        {
            _us0 = _m.PointsUs; _them0 = _m.PointsThem; _gamesUs = _m.GamesUs; _gamesThem = _m.GamesThem;
            _usNow = _m.Us; _themNow = _m.Them;
        }

        static string Info(LiveMatch.Fighter f, string team) => f == null ? team : $"{team}  ·  skill {f.Skill:0}";

        void Refresh()
        {
            _score.Show(_arena != null ? _arena.Info : null, _usNow?.Name ?? "Nobody", Info(_usNow, _visit.home), _themNow?.Name ?? "Nobody", Info(_themNow, _visit.away),
                _us0, _them0, _gamesUs, _gamesThem, _m.Need, _ending || _result);
            _feed.text = _say;
            if (_feedBack.activeSelf != _say.Length > 0) _feedBack.SetActive(_say.Length > 0);
            _history.text = _log.ToString();
            _viewLabel.text = _arena != null && _arena.Seats != null ? $"View: {_arena.Seats.views[_view].name}" : "View";
            _briefLabel.text = _brief ? "Shown: little" : "Shown: more";
            if (_controls.activeSelf == _result) _controls.SetActive(!_result);
            if (_resultBox.activeSelf != _result) _resultBox.SetActive(_result);
        }

        // ---------------------------------------------------------------- The fan

        void Do(FanAction a)
        {
            if (!_arena.Ready || _leaving) return;
            var effect = _mood.Do(a);
            if (In3D) { Life.ArenaMood = _mood.Value; Life.ArenaFan(a, effect); }
            Haptics.Buzz(effect == FanEffect.Wave ? 40 : 10);
            if (effect == FanEffect.TooLoud) { _say = "The umpire asks for quiet during the rally, please."; _loud = true; Refresh(); }
            else if (effect == FanEffect.Wave) { _say = "A WAVE goes through the hall!"; _hintUntil = Time.unscaledTime + 3f; Refresh(); }
        }

        void Mood(float dt)
        {
            _mood.Tick(dt);
            if (In3D) Life.ArenaMood = _mood.Value;
            SetFill(_moodFill, _mood.Value);
            bool now = _mood.RightMoment;
            string text = now ? "NOW! Clap, cheer, wave your flag" : _showing ? "Quiet, please: a rally" : "Mood in the hall";
            if (_moodText.text != text) { _moodText.text = text; _moodText.color = now ? Gold : Color.white; }
        }

        void NextView()
        {
            if (!_arena.Ready || _arena.Dark || _arena.Seats == null) return;
            _view = (_view + 1) % _arena.Seats.views.Count;
            _arena.Cut(() => _arena.View(_view));
            Refresh();
        }

        // ---------------------------------------------------------------- The match

        void Update()
        {
            if (_boot == null || _boot.Simulation == null) { Destroy(gameObject); return; }
            if (_leaving) return;
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) { Close(); return; }
            if (_result) return;
            if (!Application.isFocused && !Application.isEditor) return; // KI-179: nobody misses a point behind a call
            if (_arena.Intro && PointerInput.Current.pressedThisFrame) _arena.SkipIntro();
            if (!_arena.Ready || _arena.Dark) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            Mood(dt);
            _wait -= dt;
            if (_ending)
            {
                if (!_shaken && _wait < EndSeconds - ShakeAt) { _shaken = true; if (In3D) Life.ArenaHandshake(); }
                if (_wait <= 0f) ShowResult();
                return;
            }
            if (_showing)
            {
                if (In3D && Life.ArenaPlaying) return;
                _showing = false;
                PointDone(true);
                return;
            }
            if (_wait > 0f || In3D && Life.ArenaBusy) return;
            if (_nextPair) { _nextPair = false; NextPair(); return; }
            bool serve = _m.WeServe, both = _m.Us != null && _m.Them != null;
            bool deciding = _m.KeyPoint;
            _boot.Simulation.League.KeepPlace(_ticket, _m); // before the point: one cut short is played again
            if (deciding) _m.SkipKeyPoint(); // shown, not played by hand
            PlayStyle us = _m.Us?.Style ?? PlayStyle.AllRounder, them = _m.TheirStyle;
            _wonIt = _m.PlayPoint(); _ended = _m.GameJustEnded;
            bool show = _picks.Shows(_us0, _them0, _ended, deciding);
            if (_brief && !_ended && !deciding) show = false;
            if (!show || !In3D || !both) { PointDone(false); return; }
            _showing = true;
            _mood.RallyStarts();
            if (Time.unscaledTime > _hintUntil) _say = deciding ? $"Close game: {_us0} : {_them0}" : "";
            Life.ArenaPoint(serve, _wonIt, ClubLifeDirector.WayOf(us), ClubLifeDirector.WayOf(them));
            Refresh();
        }

        /// <summary>The ball is dead (or the point only passed): the scoreboard goes on.</summary>
        void PointDone(bool seen)
        {
            bool ours = _wonIt == _ticket.ForHome;
            if (seen) _mood.PointOver(ours, _ended);
            if (Time.unscaledTime > _hintUntil) _say = seen && ours && !_ended ? $"Point for {Ours}!" : _loud ? "Now you can be loud again." : "";
            _loud = false;
            _wait = seen ? AfterShown : PassSeconds;
            if (_ended)
            {
                var g = _m.LastGame;
                bool home = g.pointsUs > g.pointsThem;
                _us0 = g.pointsUs; _them0 = g.pointsThem; _gamesUs = _m.GamesUs; _gamesThem = _m.GamesThem;
                _seen++;
                _say = $"{TeamOf(home)} wins the game: {g.us} {g.pointsUs}–{g.pointsThem} {g.them}";
                LogGame(g);
                _boot.Simulation.League.KeepPlace(_ticket, _m);
                if (!_m.Over) _boot.Save();
                ClubAudio.Ui(home == _ticket.ForHome ? Sfx.MatchGameWon : Sfx.MatchGameLost);
                if (In3D) Life.ArenaGameOver(home, _m.Over);
                if (_m.Over) { _ending = true; _wait = In3D ? EndSeconds : GamePause; }
                else { _nextPair = true; _wait = GamePause; }
                Refresh();
                return;
            }
            Take();
            ClubAudio.Ui(Sfx.BallTable);
            Refresh();
        }

        void LogGame((string us, string them, int pointsUs, int pointsThem) g)
        {
            bool home = g.pointsUs > g.pointsThem;
            if (_log.Length > 0) _log.Append("\n");
            _log.Append($"<color=#{Hex(home == _ticket.ForHome ? Positive : Negative)}>{g.pointsUs}–{g.pointsThem}</color>\u00a0{(home ? g.us : g.them).Replace(' ', '\u00a0')}");
        }

        void NextPair()
        {
            _say = _m.Us == null || _m.Them == null ? "" : $"{_m.Us.Name} against {_m.Them.Name}";
            _wait = 0.5f;
            _arena.Cut(() =>
            {
                Take();
                if (In3D) Life.ArenaPair(_m.PairIndex.us, _m.PairIndex.them);
                Refresh();
            });
        }

        void ToTheResult()
        {
            if (!_arena.Ready || _arena.Dark) return;
            _m.Finish(); Take(); ShowResult();
        }

        // ---------------------------------------------------------------- The end

        void ShowResult()
        {
            if (_result) return;
            _result = true; _ending = _showing = false; _say = "";
            var sim = _boot.Simulation; var lg = sim.League;
            _report = sim.LeaveMatch(_ticket, _seen, true);
            _boot.Save();
            bool oursWon = _m.Won == _ticket.ForHome;
            _resultText.text = $"{_visit.home}  {_m.GamesUs} : {_m.GamesThem}  {_visit.away}";
            var s = new StringBuilder();
            s.Append(oursWon ? $"{Ours} wins, and you were there!" : $"{Ours} loses this time.");
            if (_ticket.Guess != 0) s.Append($"\n{(_ticket.GuessRight ? $"<color=#{Hex(Positive)}>Your guess was right!</color>" : "Your guess was wrong.")}  {lg.GuessesRight} of {lg.Guesses} right so far.");
            string learned = Learned(_report);
            if (learned != null) s.Append($"\n<color=#{Hex(Positive)}>{learned}</color>");
            if (_ticket.Division > lg.Division)
            {
                var d = lg.Settings.divisions[_ticket.Division];
                s.Append($"\n<color=#{Hex(Gold)}>Your team could play here: ${d.winBonus:N0} for a win, ${d.prizes[0]:N0} for the champions.</color>");
                s.Append($"\n{(_ticket.Division == lg.Division + 1 ? $"Finish in the first two of your league, with reputation {d.minReputation}." : $"The next step: the {lg.Settings.divisions[lg.Division + 1].title} league.")}");
            }
            _resultSub.text = s.ToString();
            ClubAudio.Ui(oursWon ? Sfx.MatchWon : Sfx.MatchLost);
            if (oursWon) Celebrate.Win();
            Refresh();
        }

        /// <summary>KI-222: who can't get any better only enjoyed it ("+0.00" said nothing).</summary>
        public static string Learned(WatchReport r)
        {
            if (r == null || r.Learned.Count == 0) return null;
            var better = r.Learned.FindAll(l => l.skill >= 0.005f);
            if (better.Count == 0) return "Your players enjoyed the match.";
            return $"Your players learned: {string.Join(", ", better.ConvertAll(l => $"{l.name} +{l.skill:0.00}"))}";
        }

        void Close()
        {
            if (_leaving) return;
            _leaving = true;
            string news = null;
            if (!_result)
            {
                var r = _boot.Simulation.LeaveMatch(_ticket, _seen, false);
                _boot.Save();
                news = Learned(r) ?? "You can go on where you left until the match day.";
            }
            int division = _ticket.Division;
            _arena.Leave(() =>
            {
                if (_boot != null) _boot.Clock.SetSpeed(_speedBefore);
                ClosedFrame = Time.frameCount;
                _open = null;
                if (_hud != null && _hud.club != null) _hud.club.OpenLeague(division);
                if (news != null && _hud != null) _hud.Toast(news);
                Destroy(gameObject);
            });
        }

        void OnDestroy() { if (_open == this) _open = null; }
    }
}
