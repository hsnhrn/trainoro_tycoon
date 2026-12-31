using System;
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
    /// MATCH-005 / MATCH-006 (DR-096, DR-131): coaching the next league match live. The club's clock stands still and you
    /// stand at the barrier of the league's arena (<see cref="MatchArena"/>): the score on top, tactics, one time-out and the
    /// speed at the bottom, the court in between. The points worth seeing are played (<see cref="MatchHighlights"/>), the
    /// others pass on the scoreboard; close games stop at a deciding point you may play with a timing bar. Closing lets the
    /// team finish alone. The match itself is <see cref="LiveMatch"/>.
    /// </summary>
    public sealed class LiveMatchUI : MonoBehaviour
    {
        /// <summary>This screen's place over the others (the club's screens below it are hidden meanwhile).</summary>
        public const int Order = 45;
        static LiveMatchUI _open;
        public static bool IsOpen => _open != null;
        public static int ClosedFrame { get; private set; } = -1;

        const float PassSeconds = 0.28f, AfterShown = 0.35f, CallSeconds = 2.8f, GamePause = 2.6f, TimeoutSeconds = 7f, ShakeAt = 2.4f, EndSeconds = 7.5f;
        /// <summary>Timing bar: half widths of the green and yellow zones (0–1 of the bar), seconds per sweep.</summary>
        const float PerfectZone = 0.06f, GoodZone = 0.17f, SweepSeconds = 0.95f;

        LiveMatch _m;
        GameBootstrap _boot;
        TrainingHallUI _hud;
        MatchArena _arena;
        readonly MatchHighlights _picks = new MatchHighlights();
        float _speedBefore, _wait, _barTime, _endAt;
        bool _brief, _key, _keyPlay, _result, _ending, _shaken, _leaving;
        // The point being shown has been counted already: the screen stays a point behind until the ball is dead.
        bool _showing, _wonIt, _ended;
        string _sayAfter, _call; // your bench calls what the opponent does now
        PlayStyle _shownStyle; // how they played the point being shown
        string _sign = ""; Color _signColor = Color.white;
        int _us0, _them0, _gamesUs, _gamesThem;
        LiveMatch.Fighter _usNow, _themNow;
        string _say = "";
        TMP_Text _games, _points, _us, _them, _usInfo, _themInfo, _feed, _history, _keyText, _timeoutLabel, _briefLabel, _signText, _resultText, _resultSub;
        Button _timeout;
        readonly Image[] _tactics = new Image[4];
        RectTransform _marker, _root;
        Image _stick, _thumb;
        GameObject _keyBox, _keyChoice, _keyBar, _controls, _resultBox, _bar, _servesUs, _servesThem, _feedBack, _close;

        public static void Show(GameBootstrap boot, TrainingHallUI hud)
        {
            if (_open != null || boot == null || boot.Simulation == null) return;
            var sim = boot.Simulation;
            if (!sim.LeagueEnabled || !sim.League.CanPlayLive(sim.Day, sim.Club)) return;
            bool goesOn = sim.League.RunningMatch != null;
            var m = sim.League.BeginLive(sim.Club);
            if (m == null) return;
            _open = new GameObject("LiveMatchUI").AddComponent<LiveMatchUI>();
            _open._m = m; _open._boot = boot; _open._hud = hud;
            _open._speedBefore = boot.Clock.Speed;
            boot.Clock.SetSpeed(0f);
            _open.Build(sim.Club.Name, sim.League.Division);
            if (goesOn) _open.GoOn();
            _open._arena = new GameObject("MatchArena").AddComponent<MatchArena>();
            _open._arena.Open(m, sim.League.Division, () => _open?._root.gameObject.SetActive(true));
        }

        static readonly Color Panel = new Color(0.04f, 0.07f, 0.16f, 0.93f);

        void Build(string club, int division)
        {
            EnsureEventSystem();
            var root = _root = SafeRoot(CreateCanvas("LiveMatchCanvas", transform, Order));
            root.gameObject.SetActive(false); // until the arena is there

            // The score line.
            var bar = Img("Score", root, Panel);
            Place(bar.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(1240, 112));
            _bar = bar.gameObject;
            var t = bar.transform;
            _us = Label("Us", t, 34, TextAnchor.MiddleLeft, Accent, 112, -10, 340, 50);
            _usInfo = Label("UsInfo", t, 20, TextAnchor.MiddleLeft, Muted, 112, -62, 340, 34);
            _them = Label("Them", t, 34, TextAnchor.MiddleRight, Color.white, 788, -10, 340, 50);
            _themInfo = Label("ThemInfo", t, 20, TextAnchor.MiddleRight, Muted, 788, -62, 340, 34);
            var sim = _boot.Simulation; // CLUB-LOGO
            Place(EmblemArt.Logo(t, "UsLogo", sim.Club.Emblem.Design).rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -10), new Vector2(92, 92));
            Place(EmblemArt.Logo(t, "ThemLogo", sim.EmblemOf(_m, sim.League)).rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(1136, -10), new Vector2(92, 92));
            _points = Label("Points", t, 62, TextAnchor.MiddleCenter, Color.white, 480, -2, 280, 72);
            _games = Label("Games", t, 20, TextAnchor.MiddleCenter, Gold, 450, -74, 340, 32);
            _servesUs = Serves(t, 462); _servesThem = Serves(t, 764);

            _history = Label("History", root, 20, TextAnchor.UpperLeft, Color.white, 24, -20, 300, 150);
            _history.enableAutoSizing = false;
            _history.textWrappingMode = TextWrappingModes.Normal;

            var close = Btn("Close", root, "X", 26, ButtonDark, Close, out _, Sfx.UiBack);
            Place((RectTransform)close.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-20, -16), new Vector2(76, 76));
            _close = close.gameObject;

            var feed = Img("FeedBack", root, new Color(Panel.r, Panel.g, Panel.b, 1f));
            feed.raycastTarget = false;
            Place(feed.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -134), new Vector2(1000, 50));
            _feedBack = feed.gameObject;
            _feed = SingleLine(Txt("Feed", feed.transform, 26, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white));
            Fill(_feed.rectTransform, new Vector2(16, 0), new Vector2(-16, 0));

            // The stick under the left thumb.
            _stick = Img("Stick", root, new Color(1f, 1f, 1f, 0.18f)); _thumb = Img("Thumb", root, new Color(1f, 1f, 1f, 0.45f));
            foreach (var i in new[] { _stick, _thumb }) { i.sprite = CircleSprite(); i.raycastTarget = false; i.gameObject.SetActive(false); }

            // Tactics, time-out, speed: one row at the lower edge.
            _controls = NewRect("Controls", root).gameObject;
            var c = (RectTransform)_controls.transform;
            Place(c, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 16), new Vector2(1840, 146));
            var signBack = Img("SignBack", c, Panel); signBack.raycastTarget = false;
            Place(signBack.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 6), new Vector2(1180, 46));
            _signText = SingleLine(Txt("Sign", signBack.transform, 25, TextAnchor.MiddleCenter, FontStyle.Bold, OnPanel));
            Fill(_signText.rectTransform, new Vector2(16, 0), new Vector2(-16, 0));
            const float y = -48f, h = 98f;
            Button Row(string name, string label, int size, Color col, Action act, float x, float w, out TMP_Text text, Sfx? sound = Sfx.UiClick)
            {
                var b = Btn(name, c, label, size, col, act, out text, sound);
                Place((RectTransform)b.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, y), new Vector2(w, h));
                return b;
            }
            for (int i = 0; i < 4; i++)
            {
                int k = i;
                _tactics[i] = (Image)Row("Tactic" + i, MatchTactics.Names[i], 26, ButtonDark, () => Tactic((MatchTactic)k), i * 298, 286, out _).targetGraphic;
            }
            _timeout = Row("Timeout", "", 26, ButtonBlue, Timeout, 1192, 240, out _timeoutLabel, Sfx.UiConfirm);
            Row("Fast", "", 24, ButtonDark, () => { _brief = !_brief; Refresh(); }, 1444, 192, out _briefLabel);
            Row("Finish", "To the result", 24, ButtonDark, ToTheResult, 1648, 192, out _);

            // A deciding point.
            _keyBox = NewRect("Key", root).gameObject;
            Place((RectTransform)_keyBox.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 16), new Vector2(1320, 330));
            var keyBack = Img("Back", _keyBox.transform, Panel);
            Fill(keyBack.rectTransform, Vector2.zero, Vector2.zero);
            _keyText = Label("KeyText", _keyBox.transform, 32, TextAnchor.MiddleCenter, Gold, 20, -14, 1280, 56);
            _keyChoice = NewRect("Choice", _keyBox.transform).gameObject;
            Fill((RectTransform)_keyChoice.transform, Vector2.zero, Vector2.zero);
            var play = Btn("PlayIt", _keyChoice.transform, "PLAY IT YOURSELF", 32, Accent, () => { _keyPlay = true; _barTime = 0f; Refresh(); }, out _, Sfx.UiConfirm);
            Place((RectTransform)play.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(100, -130), new Vector2(540, 120));
            var leave = Btn("LeaveIt", _keyChoice.transform, "Trust your player", 28, ButtonDark, () => { _m.SkipKeyPoint(); _trust = true; EndKey(); _wait = 0f; }, out _);
            Place((RectTransform)leave.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(680, -130), new Vector2(540, 120));
            _keyBar = NewRect("Bar", _keyBox.transform).gameObject;
            Fill((RectTransform)_keyBar.transform, Vector2.zero, Vector2.zero);
            void Zone(string n, float half, Color col) => Place(Img(n, _keyBar.transform, col).rectTransform, new Vector2(0, 1), new Vector2(0.5f, 1), new Vector2(660, -94), new Vector2(BarWidth * 2f * half, 56));
            Zone("Miss", 0.5f, new Color(0.45f, 0.16f, 0.16f)); Zone("Good", GoodZone, Warning * 0.85f); Zone("Perfect", PerfectZone, Positive * 0.85f);
            Place(_marker = Img("Marker", _keyBar.transform, Color.white).rectTransform, new Vector2(0, 1), new Vector2(0.5f, 1), new Vector2(60, -82), new Vector2(12, 80));
            var hit = Btn("HitIt", _keyBar.transform, PointerInput.TouchMode ? "HIT" : "HIT (Space)", 40, Positive * 0.7f + Color.black * 0.3f, Hit, out _, null);
            Place((RectTransform)hit.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(360, -178), new Vector2(600, 134));

            var res = Img("Result", root, Panel);
            Place(res.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 16), new Vector2(1100, 330));
            _resultBox = res.gameObject;
            _resultText = Label("Text", _resultBox.transform, 58, TextAnchor.MiddleCenter, Gold, 20, -14, 1060, 90);
            _resultSub = Label("Sub", _resultBox.transform, 24, TextAnchor.MiddleCenter, Color.white, 20, -110, 1060, 50);
            var ok = Btn("Done", _resultBox.transform, "CONTINUE", 32, Accent, Close, out _, Sfx.UiConfirm);
            Place((RectTransform)ok.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(300, -182), new Vector2(500, 120));

            _wait = 0.4f;
            _say = _m.Home ? $"LEAGUE MATCH  ·  {club} vs {_m.Opponent}" : $"LEAGUE MATCH  ·  {_m.Opponent} vs {club} (away)";
            Take();
            Refresh();
        }

        const float BarWidth = 1200f;
        static readonly Color OnPanel = new Color(0.86f, 0.92f, 1f);
        bool _trust; // the deciding point is your player's: it is shown like yours

        static GameObject Serves(Transform parent, float x)
        {
            var ball = Img("Serves", parent, Orange);
            ball.sprite = CircleSprite();
            Place(ball.rectTransform, new Vector2(0, 1), new Vector2(0.5f, 0.5f), new Vector2(x, -38), new Vector2(20, 20));
            return ball.gameObject;
        }

        static Sprite _circle;
        static Sprite CircleSprite()
        {
            if (_circle != null) return _circle;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Circle", hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(n / 2f - new Vector2(x - n / 2f + 0.5f, y - n / 2f + 0.5f).magnitude)));
            tex.Apply(false, true);
            return _circle = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }

        /// <summary>KI-179: back in a match that was left in the middle.</summary>
        void GoOn()
        {
            foreach (var g in _m.History) LogGame(g);
            _say = "The match goes on where you left it.";
            Refresh();
        }

        void LogGame((string us, string them, int pointsUs, int pointsThem) g)
        {
            if (_log.Length > 0) _log.Append("\n");
            _log.Append($"<color=#{Hex(g.pointsUs > g.pointsThem ? Positive : Negative)}>{g.pointsUs}–{g.pointsThem}</color>\u00a0{g.us.Replace(' ', '\u00a0')}");
        }

        static void Fill(RectTransform rt, Vector2 min, Vector2 max) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = min; rt.offsetMax = max; }

        /// <summary>A one-line label at a fixed place, from its parent's top left corner.</summary>
        static TMP_Text Label(string name, Transform parent, int size, TextAnchor anchor, Color color, float x, float y, float w, float h)
        {
            var l = SingleLine(Txt(name, parent, size, anchor, FontStyle.Bold, color));
            Place(l.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, y), new Vector2(w, h));
            return l;
        }

        readonly StringBuilder _log = new StringBuilder();

        static string Info(LiveMatch.Fighter f) => f == null ? "" : $"skill {f.Skill:0}  ·  {MatchTactics.StyleNames[(int)f.Style].ToLowerInvariant()}";
        static readonly string[] Usual = { "usually attacker", "usually defender", "usually all-rounder" };
        static readonly string[] Doing = { "attacks every ball now!", "stays back and defends now!", "mixes attack and defence now!" };

        /// <summary>MATCH-006 step 2: does the tactic work against what the opponent does now? Known after two points.</summary>
        void Sign()
        {
            string tactic = MatchTactics.Names[(int)_m.Tactic];
            if (_m.Over || _m.Us == null || _m.Them == null) { _sign = ""; return; }
            float e = _m.TacticEffect;
            (_sign, _signColor) = !_m.TacticKnown ? ($"{tactic}  ·  watch the next points: does it work?", OnPanel)
                : e > 0f ? ($"{tactic}  ·  IT WORKS!", Positive) : e < 0f ? ($"{tactic}  ·  DOESN'T WORK: try another tactic", Negative)
                : ($"{tactic}  ·  no effect: no help, no harm", Gold);
        }

        /// <summary>The screen catches up with the match.</summary>
        void Take()
        {
            _us0 = _m.PointsUs; _them0 = _m.PointsThem; _gamesUs = _m.GamesUs; _gamesThem = _m.GamesThem;
            _usNow = _m.Us; _themNow = _m.Them;
            Sign();
        }

        void Refresh()
        {
            _us.text = _usNow?.Name ?? "Nobody"; _usInfo.text = Info(_usNow);
            _them.text = _themNow?.Name ?? "Nobody"; _themInfo.text = _themNow == null ? "" : $"skill {_themNow.Skill:0}  ·  {Usual[(int)_themNow.Style]}";
            _points.text = $"{_us0} : {_them0}";
            _games.text = $"Games {_gamesUs} : {_gamesThem}  ·  first to {_m.Need}";
            bool ours = LiveMatch.ServesFirst(_us0, _them0) == ((_gamesUs + _gamesThem) % 2 == 0);
            _servesUs.SetActive(ours && !_ending); _servesThem.SetActive(!ours && !_ending);
            _feed.text = _say;
            if (_feedBack.activeSelf != _say.Length > 0) _feedBack.SetActive(_say.Length > 0);
            _history.text = _log.ToString();
            var board = _arena != null ? _arena.Info : null;
            if (board != null)
            {
                if (board.boardNames != null) board.boardNames.text = $"{_us.text}\n{_them.text}";
                if (board.boardPoints != null) board.boardPoints.text = $"{_us0}\n{_them0}";
                if (board.boardGames != null) board.boardGames.text = $"{_gamesUs}\n{_gamesThem}";
            }
            for (int i = 0; i < 4; i++) _tactics[i].color = (int)_m.Tactic == i ? Accent : ButtonDark;
            _signText.text = _sign; _signText.color = _signColor;
            if (_signText.transform.parent.gameObject.activeSelf != _sign.Length > 0) _signText.transform.parent.gameObject.SetActive(_sign.Length > 0);
            _timeout.interactable = !_m.TimeoutUsed && !_m.Over;
            _timeoutLabel.text = _m.TimeoutUsed ? "Time-out used" : "TIME-OUT";
            _briefLabel.text = _brief ? "Shown: little" : "Shown: more";
            if (_keyBox.activeSelf != _key) _keyBox.SetActive(_key);
            if (_keyChoice.activeSelf == _keyPlay) _keyChoice.SetActive(!_keyPlay);
            if (_keyBar.activeSelf != _keyPlay) _keyBar.SetActive(_keyPlay);
            bool controls = !_key && !_result && !_ending;
            if (_controls.activeSelf != controls) _controls.SetActive(controls);
            if (_resultBox.activeSelf != _result) _resultBox.SetActive(_result);
        }

        static ClubLifeDirector Life => ClubLifeDirector.Instance;
        bool In3D => _arena != null && _arena.Info != null && Life != null && Life.InArena;

        /// <summary>From the next point on; your figure calls it in.</summary>
        void Tactic(MatchTactic t)
        {
            if (_m.Tactic == t) return;
            _m.SetTactic(t);
            Sign();
            _picks.Changed();
            var coach = In3D ? Life.ArenaCoach : null;
            if (coach != null)
            {
                coach.TalkTowards(_arena.Info.Centre, 0.1f); // turns to the court
                coach.Gesture(CharacterKit.Call, CharacterKit.CallSeconds, t == MatchTactic.Attack ? CharacterKit.PointHigh : t == MatchTactic.Defend ? CharacterKit.PointLow : CharacterKit.PointMid, CharacterKit.PointSeconds);
            }
            Refresh();
        }

        void Timeout()
        {
            bool shown = _timeoutDue; // the sign was given when it was called
            if (!shown && !_m.TimeoutUsed && In3D && Life.ArenaCoach != null)
            {
                Life.ArenaCoach.TalkTowards(_arena.Info.Centre, 0.1f);
                Life.ArenaCoach.Gesture(CharacterKit.TimeOutSign, CharacterKit.TimeOutSeconds);
            }
            if (_showing || !_m.TakeTimeout()) { if (!_m.TimeoutUsed) _timeoutDue = true; return; }
            _timeoutDue = false;
            _picks.Changed();
            _say = $"Time-out! {_m.Us.Name} listens to you and goes back calmer.";
            _wait = In3D ? TimeoutSeconds : 1.4f;
            if (In3D) Life.ArenaTimeout(TimeoutSeconds - 3f);
            Refresh();
        }
        bool _timeoutDue; // called during a rally: taken when the ball is dead

        void ToTheResult() { _m.Finish(); Take(); ShowResult(); }

        void Update()
        {
            if (_boot == null || _boot.Simulation == null) { Destroy(gameObject); return; }
            if (_leaving) return;
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) { Close(); return; }
            DrawStick();
            if (_result) return;
            // KI-179: nobody misses a point behind the notification panel or a call. (In the editor another window may have the focus.)
            if (!Application.isFocused && !Application.isEditor) return;
            if (_arena.Intro && PointerInput.Current.pressedThisFrame) _arena.SkipIntro();
            if (!_arena.Ready || _arena.Dark) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f); // the first frame after an interruption counts all of it
            if (_keyPlay)
            {
                _barTime += dt;
                _marker.anchoredPosition = new Vector2(60f + BarWidth * Bar, _marker.anchoredPosition.y);
                if (kb != null && kb.spaceKey.wasPressedThisFrame) Hit();
                return;
            }
            if (_key) return;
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
            if (_timeoutDue && !_m.TimeoutUsed) { Timeout(); return; }
            if (_m.KeyPoint)
            {
                _key = true;
                _say = "";
                _keyText.text = $"DECIDING POINT at {_m.PointsUs} : {_m.PointsThem} against {_m.Them.Name}";
                ClubAudio.Ui(Sfx.MatchGamePoint);
                Refresh();
                return;
            }
            bool deciding = _trust;
            _trust = false;
            bool serve = _m.WeServe, both = _m.Us != null && _m.Them != null;
            int switches = _m.Switches; _shownStyle = _m.TheirStyle;
            Played(_m.PlayPoint(), serve, both, deciding, null, switches);
        }

        /// <summary>The match has counted a point: it is shown in the arena, or passes on the scoreboard.</summary>
        void Played(bool won, bool weServed, bool both, bool deciding, string say, int switches)
        {
            _wonIt = won; _ended = _m.GameJustEnded; _sayAfter = say;
            bool show = _picks.Shows(_us0, _them0, _ended, deciding);
            if (!_ended && _m.Switches > switches) _picks.Changed(); // you see the new way before the bench calls it
            _call = !_ended && both && _m.Switches > 0 && _m.StylePoints == LiveMatch.ReadAfter ? $"{_m.Them.Name} {Doing[(int)_m.TheirStyle]}" : null;
            if (_brief && !_ended && !deciding) show = false;
            if (!show || !In3D || !both) { PointDone(false); return; }
            _showing = true;
            _say = "";
            Life.ArenaPoint(weServed, won, _m.Tactic, ClubLifeDirector.WayOf(_shownStyle));
            Refresh();
        }

        /// <summary>The marker's place on the bar, 0–1, to and fro.</summary>
        float Bar => Mathf.PingPong(_barTime / SweepSeconds, 1f);

        void Hit()
        {
            if (!_keyPlay) return;
            float off = Mathf.Abs(Bar - 0.5f);
            var h = off <= PerfectZone ? LiveMatch.Hit.Perfect : off <= GoodZone ? LiveMatch.Hit.Good : LiveMatch.Hit.Miss;
            ClubAudio.Ui(h == LiveMatch.Hit.Perfect ? Sfx.PlayPerfect : h == LiveMatch.Hit.Good ? Sfx.PlayGood : Sfx.PlayMiss);
            Haptics.Buzz(h == LiveMatch.Hit.Perfect ? 40 : 15);
            int switches = _m.Switches; _shownStyle = _m.TheirStyle;
            bool serve = _m.WeServe, won = _m.PlayKeyPoint(h);
            EndKey();
            Played(won, serve, true, true, h == LiveMatch.Hit.Perfect ? (won ? "Perfect timing: a clean winner!" : "Perfect timing, but the ball came back!")
                : h == LiveMatch.Hit.Good ? (won ? "Good stroke: the point is yours!" : "Good stroke, but not good enough.")
                : won ? "Badly timed, but the opponent missed too!" : "Badly timed: into the net.", switches);
        }

        void EndKey() { _key = _keyPlay = false; Refresh(); }

        /// <summary>The ball is dead (or the point only passed): the scoreboard goes on.</summary>
        void PointDone(bool seen)
        {
            _say = _sayAfter ?? "";
            _wait = _sayAfter != null ? 1.5f : seen ? AfterShown : PassSeconds;
            if (_ended)
            {
                var g = _m.LastGame;
                bool ours = g.pointsUs > g.pointsThem;
                _us0 = g.pointsUs; _them0 = g.pointsThem; _gamesUs = _m.GamesUs; _gamesThem = _m.GamesThem;
                _say = $"Game {(ours ? "won" : "lost")}: {g.us} {g.pointsUs}–{g.pointsThem} {g.them}";
                LogGame(g);
                ClubAudio.Ui(ours ? Sfx.MatchGameWon : Sfx.MatchGameLost);
                if (In3D) Life.ArenaGameOver(ours, _m.Over);
                if (_m.Over) { _ending = true; _wait = In3D ? EndSeconds : GamePause; }
                else { _nextPair = true; _wait = GamePause; }
                Refresh();
                return;
            }
            Take();
            if (_call != null)
            {
                _say = "YOUR BENCH  ·  " + _call; _call = null;
                _wait = CallSeconds; // time to choose another tactic
                if (In3D) Life.ArenaBenchCall();
            }
            ClubAudio.Ui(Sfx.BallTable);
            Refresh();
        }
        bool _nextPair;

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

        void DrawStick()
        {
            var walk = WalkModeController.Instance;
            bool on = walk != null && walk.Coaching && walk.StickHeld;
            if (_stick.gameObject.activeSelf != on) { _stick.gameObject.SetActive(on); _thumb.gameObject.SetActive(on); }
            if (!on) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, walk.StickCentre, null, out var centre);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, walk.StickCentre + Vector2.right * walk.StickRadiusPixels, null, out var edge);
            float r = edge.x - centre.x;
            var mid = new Vector2(0.5f, 0.5f);
            centre -= _root.rect.center;
            Place(_stick.rectTransform, mid, mid, centre, Vector2.one * (2f * r));
            Place(_thumb.rectTransform, mid, mid, centre + ThirdPersonMath.Stick(walk.StickCentre, walk.StickThumb, walk.StickRadiusPixels) * r, Vector2.one * (0.8f * r));
        }

        void ShowResult()
        {
            if (_result) return;
            _result = true; _key = _keyPlay = _ending = _showing = false;
            _boot.Simulation.League.KeepLive(_m);
            _boot.Save();
            _resultText.text = _m.Won ? $"MATCH WON {_m.GamesUs} : {_m.GamesThem}" : $"MATCH LOST {_m.GamesUs} : {_m.GamesThem}";
            _resultText.color = _m.Won ? Gold : Negative;
            _resultSub.text = "The table changes on the match day.";
            _say = _m.Won ? "The team celebrates with you!" : "Heads up: there is another match next week.";
            ClubAudio.Ui(_m.Won ? Sfx.MatchWon : Sfx.MatchLost);
            if (_m.Won) Celebrate.Win(); // FX-001
            Refresh();
            if (!NewsDesk.PicturesOn) return;
            if (_m.Won) SceneUI.Show(_boot, "win", "VICTORY!", $"{_m.GamesUs} : {_m.GamesThem} against {_m.Opponent}", "CONTINUE", Close); // UI-018
            else SceneUI.Show(_boot, "lose", "NEXT TIME!", $"{_m.GamesUs} : {_m.GamesThem} against {_m.Opponent}", "CONTINUE", Close, TitleLook.White);
        }

        void Close()
        {
            if (_leaving) return;
            _leaving = true;
            string news = null;
            if (!_m.Over || !_result)
            {
                _m.Finish();
                _boot.Simulation.League.KeepLive(_m);
                _boot.Save();
                news = $"The team finished without you: {(_m.Won ? "won" : "lost")} {_m.GamesUs}–{_m.GamesThem} against {_m.Opponent}";
            }
            _arena.Leave(() =>
            {
                if (news != null && _hud != null) _hud.Toast(news);
                if (_boot != null) _boot.Clock.SetSpeed(_speedBefore);
                if (_hud != null && _hud.club != null) _hud.club.Refresh();
                ClosedFrame = Time.frameCount;
                _open = null;
                Destroy(gameObject);
            });
        }

        void OnDestroy() { if (_open == this) _open = null; }
    }
}
