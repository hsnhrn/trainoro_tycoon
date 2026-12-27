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
    /// MATCH-005 (DR-096): coaching the next league match live. The club's clock stands still; every game is shown point by
    /// point with a tactic, one time-out, and close games stop at a deciding point the manager may play with a timing bar.
    /// Closing the window lets the team finish alone. The match itself is <see cref="LiveMatch"/>.
    /// </summary>
    public sealed class LiveMatchUI : MonoBehaviour
    {
        static LiveMatchUI _open;
        public static bool IsOpen => _open != null;
        public static int ClosedFrame { get; private set; } = -1;

        const float PointSeconds = 0.55f, FastFactor = 4f, GamePause = 1.6f;
        /// <summary>Timing bar: half widths of the green and yellow zones (0–1 of the bar), seconds per sweep.</summary>
        const float PerfectZone = 0.06f, GoodZone = 0.17f, SweepSeconds = 0.95f;

        LiveMatch _m;
        GameBootstrap _boot;
        TrainingHallUI _hud;
        float _speedBefore, _wait, _rally, _serveFrom = -1f, _barTime;
        bool _fast, _key, _keyPlay, _result;
        string _say = "";
        TMP_Text _games, _points, _us, _them, _usInfo, _themInfo, _feed, _history, _keyText, _timeoutLabel, _fastLabel, _tip, _resultText, _resultSub;
        Button _timeout;
        readonly Image[] _tactics = new Image[4];
        RectTransform _ball, _marker;
        GameObject _keyBox, _keyChoice, _keyBar, _controls, _resultBox;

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
            _open.Build(sim.Club.Name);
            if (goesOn) _open.GoOn();
        }

        void Build(string club)
        {
            EnsureEventSystem();
            var root = SafeRoot(CreateCanvas("LiveMatchCanvas", transform, 45));
            var shade = Img("Shade", root, new Color(0f, 0f, 0f, 0.7f));
            Fill(shade.rectTransform, new Vector2(-400f, -200f), new Vector2(400f, 200f)); // also over a notch
            var p = ArcadeKit.Window(Img("Panel", root, Color.white), true, false);
            Place(p.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1640, 960));
            p.gameObject.AddComponent<FitWindow>(); // UI-016: very wide, low screens
            var t = p.transform;

            var title = Label("Title", t, 26, TextAnchor.MiddleLeft, Muted, 36, -18, 1200, 56);
            title.text = _m.Home ? $"LEAGUE MATCH  ·  {club} vs {_m.Opponent}" : $"LEAGUE MATCH  ·  {_m.Opponent} vs {club} (away)";
            var close = Btn("Close", t, "X", 22, ButtonDark, Close, out _, Sfx.UiBack);
            Place((RectTransform)close.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -18), new Vector2(60, 60));

            // Who plays, and the score between them.
            _us = Label("Us", t, 38, TextAnchor.MiddleLeft, Accent, 40, -92, 560, 56);
            _usInfo = Label("UsInfo", t, 22, TextAnchor.MiddleLeft, Muted, 40, -146, 560, 36);
            _them = Label("Them", t, 38, TextAnchor.MiddleRight, Color.white, 1040, -92, 560, 56);
            _themInfo = Label("ThemInfo", t, 22, TextAnchor.MiddleRight, Muted, 1040, -146, 560, 36);
            _points = Label("Points", t, 84, TextAnchor.MiddleCenter, Color.white, 610, -78, 420, 104);
            _games = Label("Games", t, 26, TextAnchor.MiddleCenter, Gold, 520, -184, 600, 40);

            var arena = Img("Arena", t, new Color(0.75f, 0.85f, 1f)); // UI-018: bright rays behind the table
            arena.sprite = Frame("sunburst"); arena.raycastTarget = false;
            Place(arena.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(120, -230), new Vector2(1400, 190));

            // The table from the side, with the ball going to and fro.
            var table = Img("Table", t, new Color(0.05f, 0.14f, 0.42f));
            Place(table.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(220, -350), new Vector2(1200, 18));
            foreach (float x in new[] { 330f, 1290f })
                Place(Img("Leg", t, new Color(0.35f, 0.38f, 0.45f)).rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -368), new Vector2(18, 44));
            Place(Img("Net", t, new Color(0.9f, 0.92f, 0.95f)).rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(816, -314), new Vector2(6, 36));
            Place(Img("Edge", t, Color.white).rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(220, -350), new Vector2(1200, 4));
            var ball = Skin(Img("Ball", t, Orange), "bar_fill");
            Place(_ball = ball.rectTransform, new Vector2(0, 1), new Vector2(0.5f, 0.5f), new Vector2(260, -320), new Vector2(24, 24));

            _feed = Label("Feed", t, 28, TextAnchor.MiddleCenter, Color.white, 120, -424, 1400, 48);
            _history = Label("History", t, 22, TextAnchor.UpperCenter, Muted, 60, -474, 1520, 66);
            _history.enableAutoSizing = false;
            _history.textWrappingMode = TextWrappingModes.Normal;

            // Tactics, time-out, speed.
            _controls = NewRect("Controls", t).gameObject;
            Fill((RectTransform)_controls.transform, Vector2.zero, Vector2.zero);
            var c = _controls.transform;
            _tip = Label("Tip", c, 22, TextAnchor.MiddleLeft, Muted, 40, -560, 1560, 40);
            for (int i = 0; i < 4; i++)
            {
                int k = i;
                var b = Btn("Tactic" + i, c, MatchTactics.Names[i], 26, ButtonDark, () => { _m.SetTactic((MatchTactic)k); Refresh(); }, out _);
                Place((RectTransform)b.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(40 + i * 392, -612), new Vector2(376, 96));
                _tactics[i] = (Image)b.targetGraphic;
            }
            _timeout = Btn("Timeout", c, "", 26, ButtonBlue, Timeout, out _timeoutLabel, Sfx.UiConfirm);
            Place((RectTransform)_timeout.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -736), new Vector2(768, 96));
            var fast = Btn("Fast", c, "", 26, ButtonDark, () => { _fast = !_fast; Refresh(); }, out _fastLabel);
            Place((RectTransform)fast.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(824, -736), new Vector2(376, 96));
            var finish = Btn("Finish", c, "To the result", 26, ButtonDark, () => { _m.Finish(); ShowResult(); }, out _);
            Place((RectTransform)finish.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(1216, -736), new Vector2(376, 96));
            var foot = Label("Foot", c, 20, TextAnchor.MiddleLeft, Muted, 40, -850, 1560, 60);
            foot.text = "The result counts on the match day. If you close this window, the team plays on without you.";

            // A deciding point.
            _keyBox = NewRect("Key", t).gameObject;
            Fill((RectTransform)_keyBox.transform, Vector2.zero, Vector2.zero);
            _keyText = Label("KeyText", _keyBox.transform, 32, TextAnchor.MiddleCenter, Gold, 60, -556, 1520, 60);
            _keyChoice = NewRect("Choice", _keyBox.transform).gameObject;
            Fill((RectTransform)_keyChoice.transform, Vector2.zero, Vector2.zero);
            var play = Btn("PlayIt", _keyChoice.transform, "PLAY IT YOURSELF", 32, Accent, () => { _keyPlay = true; _barTime = 0f; Refresh(); }, out _, Sfx.UiConfirm);
            Place((RectTransform)play.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(260, -660), new Vector2(540, 120));
            var leave = Btn("LeaveIt", _keyChoice.transform, "Trust your player", 28, ButtonDark, () => { _m.SkipKeyPoint(); EndKey(); _wait = PointSeconds; }, out _);
            Place((RectTransform)leave.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(840, -660), new Vector2(540, 120));
            _keyBar = NewRect("Bar", _keyBox.transform).gameObject;
            Fill((RectTransform)_keyBar.transform, Vector2.zero, Vector2.zero);
            const float w = 1200f;
            void Zone(string n, float half, Color col) => Place(Img(n, _keyBar.transform, col).rectTransform, new Vector2(0, 1), new Vector2(0.5f, 1), new Vector2(820, -640), new Vector2(w * 2f * half, 56));
            Zone("Miss", 0.5f, new Color(0.45f, 0.16f, 0.16f)); Zone("Good", GoodZone, Warning * 0.85f); Zone("Perfect", PerfectZone, Positive * 0.85f);
            Place(_marker = Img("Marker", _keyBar.transform, Color.white).rectTransform, new Vector2(0, 1), new Vector2(0.5f, 1), new Vector2(220, -628), new Vector2(12, 80));
            var hit = Btn("HitIt", _keyBar.transform, PointerInput.TouchMode ? "HIT" : "HIT (Space)", 40, Positive * 0.7f + Color.black * 0.3f, Hit, out _, null);
            Place((RectTransform)hit.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(520, -740), new Vector2(600, 140));

            _resultBox = NewRect("Result", t).gameObject;
            Fill((RectTransform)_resultBox.transform, Vector2.zero, Vector2.zero);
            _resultText = Label("Text", _resultBox.transform, 58, TextAnchor.MiddleCenter, Gold, 60, -570, 1520, 90);
            _resultSub = Label("Sub", _resultBox.transform, 24, TextAnchor.MiddleCenter, Color.white, 60, -670, 1520, 50);
            var ok = Btn("Done", _resultBox.transform, "CONTINUE", 32, Accent, Close, out _, Sfx.UiConfirm);
            Place((RectTransform)ok.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(570, -760), new Vector2(500, 120));

            _wait = 1.2f;
            _say = "Pick a tactic for each opponent: their style is under their name.";
            Refresh();
        }

        /// <summary>KI-179: back in a match that was left in the middle.</summary>
        void GoOn()
        {
            foreach (var g in _m.History) LogGame(g);
            _wait = 2f;
            _say = "The match goes on where you left it.";
            Refresh();
        }

        void LogGame((string us, string them, int pointsUs, int pointsThem) g)
        {
            if (_log.Length > 0) _log.Append("   ");
            _log.Append($"<color=#{Hex(g.pointsUs > g.pointsThem ? Positive : Negative)}>{g.pointsUs}–{g.pointsThem}</color>\u00a0{g.us.Replace(' ', '\u00a0')}");
        }

        static void Fill(RectTransform rt, Vector2 min, Vector2 max) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = min; rt.offsetMax = max; }

        /// <summary>A one-line label at a fixed place, from the panel's top left corner.</summary>
        static TMP_Text Label(string name, Transform parent, int size, TextAnchor anchor, Color color, float x, float y, float w, float h)
        {
            var l = SingleLine(Txt(name, parent, size, anchor, FontStyle.Bold, color));
            Place(l.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, y), new Vector2(w, h));
            return l;
        }

        readonly StringBuilder _log = new StringBuilder();

        static string Info(LiveMatch.Fighter f) => f == null ? "" : $"skill {f.Skill:0}  ·  {MatchTactics.StyleNames[(int)f.Style].ToLowerInvariant()}";

        void Refresh()
        {
            _us.text = _m.Us?.Name ?? "Nobody"; _usInfo.text = Info(_m.Us);
            _them.text = _m.Them?.Name ?? "Nobody"; _themInfo.text = Info(_m.Them);
            _points.text = $"{_m.PointsUs} : {_m.PointsThem}";
            _games.text = $"Games {_m.GamesUs} : {_m.GamesThem}  ·  first to {_m.Need}";
            _feed.text = _say;
            _history.text = _log.ToString();
            for (int i = 0; i < 4; i++) _tactics[i].color = (int)_m.Tactic == i ? Accent : ButtonDark;
            _tip.text = "Defend tires out attackers  ·  Target the backhand unsettles defenders  ·  Attack surprises all-rounders";
            _timeout.interactable = !_m.TimeoutUsed && !_m.Over;
            _timeoutLabel.text = _m.TimeoutUsed ? "Time-out used" : "TIME-OUT: a stronger player for the rest of this game";
            _fastLabel.text = _fast ? "Speed: fast" : "Speed: normal";
            if (_keyBox.activeSelf != _key) _keyBox.SetActive(_key);
            if (_keyChoice.activeSelf == _keyPlay) _keyChoice.SetActive(!_keyPlay);
            if (_keyBar.activeSelf != _keyPlay) _keyBar.SetActive(_keyPlay);
            bool controls = !_key && !_result;
            if (_controls.activeSelf != controls) _controls.SetActive(controls);
            if (_resultBox.activeSelf != _result) _resultBox.SetActive(_result);
        }

        void Timeout()
        {
            if (!_m.TakeTimeout()) return;
            _say = $"Time-out! {_m.Us.Name} listens to you and goes back calmer.";
            _wait = 1.4f;
            Refresh();
        }

        void Update()
        {
            if (_boot == null || _boot.Simulation == null) { Destroy(gameObject); return; }
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) { Close(); return; }
            if (_result) return;
            // KI-179: nobody misses a point behind the notification panel or a call. (In the editor another window may have the focus.)
            if (!Application.isFocused && !Application.isEditor) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f); // the first frame after an interruption counts all of it
            if (_keyPlay)
            {
                _barTime += dt;
                _marker.anchoredPosition = new Vector2(220f + 1200f * Bar, _marker.anchoredPosition.y);
                if (kb != null && kb.spaceKey.wasPressedThisFrame) Hit();
                return;
            }
            if (_key) return;
            _wait -= _fast ? dt * FastFactor : dt;
            MoveBall(dt);
            if (_wait > 0f) return;
            if (_m.KeyPoint)
            {
                _key = true;
                _keyText.text = $"DECIDING POINT at {_m.PointsUs} : {_m.PointsThem} against {_m.Them.Name}";
                ClubAudio.Ui(Sfx.MatchGamePoint);
                Refresh();
                return;
            }
            AfterPoint(_m.PlayPoint(), null);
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
            bool won = _m.PlayKeyPoint(h);
            EndKey();
            AfterPoint(won, h == LiveMatch.Hit.Perfect ? (won ? "Perfect timing: a clean winner!" : "Perfect timing, but the ball came back!")
                : h == LiveMatch.Hit.Good ? (won ? "Good stroke: the point is yours!" : "Good stroke, but not good enough.")
                : won ? "Badly timed, but the opponent missed too!" : "Badly timed: into the net.");
        }

        void EndKey() { _key = _keyPlay = false; Refresh(); }

        void AfterPoint(bool won, string say)
        {
            _serveFrom = won ? -1f : 1f;
            _rally = 0f;
            _say = say ?? (won ? "Point for us" : "Point for them");
            _wait = say != null ? 1.5f : PointSeconds * UnityEngine.Random.Range(0.6f, 1.4f);
            if (_m.GameJustEnded)
            {
                var g = _m.LastGame;
                bool ours = g.pointsUs > g.pointsThem;
                _say = $"Game {(ours ? "won" : "lost")}: {g.us} {g.pointsUs}–{g.pointsThem} {g.them}";
                LogGame(g);
                ClubAudio.Ui(ours ? Sfx.MatchGameWon : Sfx.MatchGameLost);
                if (_m.Over) { ShowResult(); return; }
                _wait = GamePause;
            }
            else if (say == null) ClubAudio.Ui(Sfx.BallTable);
            Refresh();
        }

        /// <summary>Only for the eye: the ball bounces on one half after the other.</summary>
        void MoveBall(float dt)
        {
            _rally += dt * (_fast ? 2f : 1f) / 0.38f;
            float side = Mathf.PingPong(_rally, 1f);              // 0 = server's end, 1 = other end
            float x = Mathf.Lerp(-1f, 1f, side) * -_serveFrom;
            float f = Mathf.Repeat(_rally, 1f);                    // one flight: over the net, down on the far half, up to the bat
            float y = f < 0.75f ? 60f * (1f - Mathf.Pow((f - 0.35f) / 0.4f, 2f)) : 45f * (f - 0.75f) / 0.25f;
            _ball.anchoredPosition = new Vector2(820f + x * 590f, -336f + Mathf.Max(0f, y));
        }

        void ShowResult()
        {
            if (_result) return;
            _result = true; _key = _keyPlay = false;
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
            if (!_m.Over || !_result)
            {
                _m.Finish();
                _boot.Simulation.League.KeepLive(_m);
                _boot.Save();
                if (_hud != null) _hud.Toast($"The team finished without you: {(_m.Won ? "won" : "lost")} {_m.GamesUs}–{_m.GamesThem} against {_m.Opponent}");
            }
            if (_boot != null) _boot.Clock.SetSpeed(_speedBefore);
            if (_hud != null && _hud.club != null) _hud.club.Refresh();
            ClosedFrame = Time.frameCount;
            _open = null;
            Destroy(gameObject);
        }

        void OnDestroy() { if (_open == this) _open = null; }
    }
}
