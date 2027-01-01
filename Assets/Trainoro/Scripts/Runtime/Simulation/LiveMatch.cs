using System;
using System.Collections.Generic;
using System.Text;

namespace Trainoro.Simulation
{
    /// <summary>MATCH-005: how our team plays a league match. Balanced changes nothing.</summary>
    public enum MatchTactic { Balanced, Attack, Defend, Backhand }

    /// <summary>MATCH-005: how an opponent plays; one tactic beats each style.</summary>
    public enum PlayStyle { Attacker, Defender, AllRounder }

    public static class MatchTactics
    {
        /// <summary>Skill points for the right / wrong tactic.</summary>
        public const float Right = 3f, Wrong = -2f;

        public static readonly string[] Names = { "Balanced", "Attack", "Defend", "Target the backhand" };
        public static readonly string[] StyleNames = { "Attacker", "Defender", "All-rounder" };

        /// <summary>A player's style, for good (from the id, so it needs no save).</summary>
        public static PlayStyle StyleOf(int playerId) => (PlayStyle)(((uint)playerId * 2654435761u >> 16) % 3u);

        /// <summary>Attackers tire against a wall, defenders have to move for their backhand, all-rounders hate pressure.</summary>
        public static MatchTactic Counter(PlayStyle s) => s == PlayStyle.Attacker ? MatchTactic.Defend : s == PlayStyle.Defender ? MatchTactic.Backhand : MatchTactic.Attack;

        public static float Bonus(MatchTactic t, PlayStyle s) => t == MatchTactic.Balanced ? 0f : t == Counter(s) ? Right : Wrong;

        /// <summary>P(win a game to 11, two clear) from the chance to win one point.</summary>
        public static float GameChance(float p)
        {
            double q = Math.Max(0.0001, Math.Min(0.9999, p)), l = 1 - q, sum = 0, c = 1; // c = C(10 + k, k)
            for (int k = 0; k <= 9; k++) { sum += c * Math.Pow(q, 11) * Math.Pow(l, k); c = c * (11 + k) / (k + 1); }
            double deuce = 184756 * Math.Pow(q * l, 10); // C(20, 10): 10–10
            return (float)(sum + deuce * q * q / (q * q + l * l));
        }

        /// <summary>The chance per point that gives <paramref name="game"/> as the chance per game.</summary>
        public static float PointChance(float game)
        {
            float lo = 0f, hi = 1f;
            for (int i = 0; i < 24; i++) { float m = (lo + hi) * 0.5f; if (GameChance(m) < game) lo = m; else hi = m; }
            return (lo + hi) * 0.5f;
        }
    }

    /// <summary>MATCH-010: what the manager says in the time-out. Every sentence helps; the one that fits the score helps most.</summary>
    public enum TimeoutTalk { ForgetTheScore, KeepGoing, Breathe, BeBrave }

    /// <summary>
    /// MATCH-005 (DR-096): our next league match played point by point with the manager at the table: a tactic per game, one
    /// time-out, and one deciding point per close game that can be played by hand. Without any help a game is won exactly as
    /// often as in the calculated match. <see cref="League.PlayLive"/> starts it; the finished result counts on the match day.
    /// </summary>
    public sealed class LiveMatch
    {
        public sealed class Fighter { public int Id; public string Name; public float Skill; public PlayStyle Style; /** TRAIN-001: distances from the overall rating; null: they don't count. */ public float[] Profile; }
        public enum Hit { Perfect, Good, Miss }

        /// <summary>MATCH-010: skill points in the first point after the time-out, for the sentence that fits / another one; gone after <see cref="TalkPoints"/> points.</summary>
        public const float TalkFits = 18f, TalkOther = 10f;
        public const int TalkPoints = 8;
        /// <summary>So many points lost one after the other call for courage; from this score on a close game is a nervous one.</summary>
        public const int LostRun = 3, LateFrom = 8;
        /// <summary>
        /// MATCH-006 step 2: opponents may change their style, at most this often in a game: when your tactic has beaten them for
        /// <see cref="NoticeAfter"/> points or they are <see cref="BehindBy"/> points down, with this chance per point.
        /// </summary>
        public const int MaxSwitches = 2, NoticeAfter = 5, BehindBy = 4;
        public const float SwitchChance = 0.2f;
        /// <summary>So many points show whether a tactic works.</summary>
        public const int ReadAfter = 2;
        /// <summary>Chance to win the deciding point after a perfect / good / missed stroke.</summary>
        public static float HitChance(Hit h) => h == Hit.Perfect ? 0.85f : h == Hit.Good ? 0.65f : 0.3f;

        public readonly bool Home;
        public readonly string Opponent;
        public readonly List<Fighter> Ours, Theirs;
        public int GamesUs { get; private set; }
        public int GamesThem { get; private set; }
        public int PointsUs { get; private set; }
        public int PointsThem { get; private set; }
        public bool TimeoutUsed { get; private set; }
        public MatchTactic Tactic { get; private set; }
        /// <summary>How the opponent plays at the moment (<see cref="Fighter.Style"/> is their usual way).</summary>
        public PlayStyle TheirStyle { get; private set; }
        /// <summary>Changes of style in the running game.</summary>
        public int Switches { get; private set; }
        /// <summary>Points played since the opponent's style / our tactic is as it is now (from 0 in every game).</summary>
        public int StylePoints { get; private set; }
        public int TacticPoints { get; private set; }
        /// <summary>It can be told whether the tactic works.</summary>
        public bool TacticKnown => Us != null && Them != null && Math.Min(StylePoints, TacticPoints) >= ReadAfter;
        /// <summary>Skill points the tactic brings at the moment: more than 0 it works, less than 0 it doesn't.</summary>
        public float TacticEffect => MatchTactics.Bonus(Tactic, TheirStyle);
        public int Need { get; }
        public bool Over => GamesUs >= Need || GamesThem >= Need;
        public bool Won => GamesUs > GamesThem;
        /// <summary>Who won each game in order: 'H' / 'A' like <see cref="MatchResult.Games"/>.</summary>
        public string Games => _games.ToString();
        public int GameNumber => GamesUs + GamesThem;
        public Fighter Us => At(Ours, _pair.us);
        public Fighter Them => At(Theirs, _pair.them);
        /// <summary>Who plays: places in <see cref="Ours"/> and <see cref="Theirs"/> (past the end: nobody).</summary>
        public (int us, int them) PairIndex => _pair;
        /// <summary>MATCH-006: do we serve the next point? Two serves each, from 10–10 one; the first server changes every game.</summary>
        public bool WeServe => ServesFirst(PointsUs, PointsThem) == (GameNumber % 2 == 0);
        /// <summary>Is it the turn of whoever served first in this game?</summary>
        public static bool ServesFirst(int us, int them)
        {
            int n = us + them;
            return n < 20 ? n / 2 % 2 == 0 : n % 2 == 0;
        }
        /// <summary>One close late point per game: the manager may play it.</summary>
        public bool KeyPoint => !Over && !_keyDone && Us != null && Them != null && Math.Max(PointsUs, PointsThem) >= 9 && Math.Abs(PointsUs - PointsThem) <= 1;

        readonly StringBuilder _games = new StringBuilder(9);
        readonly League _league;
        readonly SimRandom _rng, _mood; // the points; the opponents' changes of style
        readonly float _bonus;
        (int us, int them) _pair;
        float _form, _boost, _boostStep, _chance;
        int _lostRun; // points lost one after the other in this game
        bool _keyDone, _alone;

        internal LiveMatch(League league, bool home, string opponent, List<Fighter> ours, List<Fighter> theirs, float bonus, MatchTactic tactic, uint seed)
        {
            _league = league; Home = home; Opponent = opponent; Ours = ours; Theirs = theirs; _bonus = bonus; Tactic = tactic;
            _rng = new SimRandom(seed); _mood = new SimRandom(seed * 2654435761u ^ 0x5BD1E995u);
            Need = league.Settings.teamSize * league.Settings.teamSize / 2 + 1;
            NextGame();
        }

        /// <summary>KI-179: goes on where a saved match was left.</summary>
        LiveMatch(League league, LiveMatchSaveData d)
        {
            _league = league; Home = d.home; Opponent = d.opponent; _bonus = d.bonus; Tactic = (MatchTactic)d.tactic;
            Ours = d.ours.ConvertAll(Load); Theirs = d.theirs.ConvertAll(Load);
            Need = league.Settings.teamSize * league.Settings.teamSize / 2 + 1;
            foreach (var g in d.games) AddGame((g.us, g.them, g.pointsUs, g.pointsThem));
            _rng = new SimRandom(d.rngState); _mood = new SimRandom(d.moodState != 0 ? d.moodState : d.rngState * 2654435761u);
            SetPair();
            if (d.styleNow > 0) TheirStyle = (PlayStyle)(d.styleNow - 1);
            Switches = d.switches; StylePoints = d.stylePoints; TacticPoints = d.tacticPoints;
            PointsUs = d.pointsUs; PointsThem = d.pointsThem; TimeoutUsed = d.timeoutUsed;
            _form = d.form; _boost = d.boost; _boostStep = d.boostStep; _lostRun = d.lostRun; _keyDone = d.keyDone;
            UpdateChance();
        }

        static Fighter Load(LiveFighterSaveData f) => new Fighter { Id = f.id, Name = f.name, Skill = f.skill, Style = (PlayStyle)f.style, Profile = MatchProfile.Checked(f.profile) };
        static LiveFighterSaveData Save(Fighter f) => new LiveFighterSaveData { id = f.Id, name = f.Name, skill = f.Skill, style = (int)f.Style, profile = f.Profile };

        internal LiveMatchSaveData Save() => new LiveMatchSaveData
        {
            home = Home, opponent = Opponent, bonus = _bonus, tactic = (int)Tactic, ours = Ours.ConvertAll(Save), theirs = Theirs.ConvertAll(Save),
            games = _history.ConvertAll(g => new LiveGameSaveData { us = g.us, them = g.them, pointsUs = g.pointsUs, pointsThem = g.pointsThem }),
            pointsUs = PointsUs, pointsThem = PointsThem, timeoutUsed = TimeoutUsed, form = _form, boost = _boost, boostStep = _boostStep, lostRun = _lostRun, keyDone = _keyDone, rngState = _rng.State,
            styleNow = (int)TheirStyle + 1, switches = Switches, stylePoints = StylePoints, tacticPoints = TacticPoints, moodState = _mood.State,
        };

        /// <summary>The saved match, or null when there is none or it can't be true (a damaged save).</summary>
        internal static LiveMatch From(League league, LiveMatchSaveData d)
        {
            if (d == null || d.ours == null || d.theirs == null || d.games == null || d.rngState == 0) return null;
            int size = league.Settings.teamSize, need = size * size / 2 + 1;
            if (d.ours.Count == 0 || d.ours.Count > size || d.theirs.Count > size) return null;
            if (!Enum.IsDefined(typeof(MatchTactic), d.tactic) || !Fine(d.bonus) || !Fine(d.form) || !Fine(d.boost) || !Fine(d.boostStep) || d.boostStep < 0f || d.lostRun < 0) return null;
            if (d.styleNow < 0 || d.styleNow > 3 || d.switches < 0 || d.stylePoints < 0 || d.tacticPoints < 0) return null;
            foreach (var l in new[] { d.ours, d.theirs })
                foreach (var f in l) if (f == null || !Fine(f.skill) || !Enum.IsDefined(typeof(PlayStyle), f.style)) return null;
            int us = 0, them = 0;
            foreach (var g in d.games)
            {
                if (g == null || !Ended(g.pointsUs, g.pointsThem)) return null;
                if (g.pointsUs > g.pointsThem) us++; else them++;
            }
            if (us >= need || them >= need) return null;
            if (d.pointsUs < 0 || d.pointsThem < 0 || Ended(d.pointsUs, d.pointsThem)) return null;
            return new LiveMatch(league, d);
        }

        static bool Fine(float f) => !float.IsNaN(f) && !float.IsInfinity(f);
        static bool Ended(int a, int b) => Math.Max(a, b) >= 11 && Math.Abs(a - b) >= 2;

        readonly List<(string us, string them, int pointsUs, int pointsThem)> _history = new List<(string, string, int, int)>();
        /// <summary>The games played so far, in order.</summary>
        public IReadOnlyList<(string us, string them, int pointsUs, int pointsThem)> History => _history;

        void AddGame((string us, string them, int pointsUs, int pointsThem) g)
        {
            LastGame = g;
            _history.Add(g);
            bool ours = g.pointsUs > g.pointsThem;
            if (ours) GamesUs++; else GamesThem++;
            _games.Append(ours == Home ? 'H' : 'A');
        }

        void SetPair()
        {
            var (h, a) = MatchDayModel.Pairing(GameNumber, _league.Settings.teamSize);
            _pair = Home ? (h, a) : (a, h);
            TheirStyle = Them?.Style ?? PlayStyle.AllRounder; // everybody starts in their usual way
            Switches = StylePoints = TacticPoints = 0;
        }

        static Fighter At(List<Fighter> l, int i) => i < l.Count ? l[i] : null;

        void NextGame()
        {
            SetPair();
            PointsUs = PointsThem = 0;
            _boost = _boostStep = 0f; _lostRun = 0; _keyDone = false;
            _form = Noise() - Noise();
            UpdateChance();
        }

        float Noise() => _league.Settings.formNoise <= 0f ? 0f : _rng.Range(-_league.Settings.formNoise, _league.Settings.formNoise);

        void UpdateChance()
        {
            if (Us == null) { _chance = 0f; return; }
            if (Them == null) { _chance = 1f; return; }
            float d = Us.Skill + _bonus + _form + _boost + TacticEffect + ProfileEffect - Them.Skill;
            _chance = MatchTactics.PointChance(League.WinChance(d, 0f, _league.Settings.gameK));
        }

        /// <summary>TRAIN-001: skill points the players' strengths and weaknesses bring in the next point.</summary>
        public float ProfileEffect => Us == null || Them == null ? 0f : MatchProfile.Point(Us.Profile, Them.Profile, Tactic, WeServe, PointsUs, PointsThem, GameNumber);

        /// <summary>Our chance to win the running game from 0–0, for display and tests.</summary>
        public float WinChance => MatchTactics.GameChance(_chance);
        /// <summary>Our chance to win the next point.</summary>
        public float NextPointChance => _chance;

        public void SetTactic(MatchTactic t)
        {
            if (t != Tactic) TacticPoints = 0;
            Tactic = t;
            UpdateChance();
        }

        /// <summary>After a point: an opponent who is beaten by the tactic or far behind may play another way (never one it beats too).</summary>
        void React()
        {
            StylePoints++; TacticPoints++;
            if (_alone || Us == null || Them == null || Switches >= MaxSwitches || StylePoints < NoticeAfter) return;
            bool beaten = TacticEffect > 0f && TacticPoints >= NoticeAfter;
            if (!beaten && PointsUs - PointsThem < BehindBy || _mood.NextFloat() >= SwitchChance) return;
            var next = (PlayStyle)(((int)TheirStyle + _mood.Range(1, 3)) % 3);
            if (MatchTactics.Bonus(Tactic, next) > 0f) next = (PlayStyle)(3 - (int)next - (int)TheirStyle); // the third one
            TheirStyle = next; Switches++; StylePoints = 0;
            UpdateChance();
        }

        /// <summary>MATCH-010: the sentence that fits now.</summary>
        public TimeoutTalk FittingTalk
        {
            get
            {
                int lead = PointsUs - PointsThem;
                if (_lostRun >= LostRun) return TimeoutTalk.BeBrave;
                if (Math.Abs(lead) <= 1 && Math.Max(PointsUs, PointsThem) >= LateFrom) return TimeoutTalk.Breathe;
                return lead < 0 ? TimeoutTalk.ForgetTheScore : lead > 0 ? TimeoutTalk.KeepGoing : TimeoutTalk.Breathe;
            }
        }
        /// <summary>Points lost one after the other until now.</summary>
        public int LostInARow => _lostRun;
        public bool CanTakeTimeout => !TimeoutUsed && !Over && Us != null;
        /// <summary>MATCH-010: for so many more points the talk helps.</summary>
        public int TalkHelpsFor => _boost > 0f && _boostStep > 0f ? (int)Math.Ceiling(_boost / _boostStep - 0.01f) : 0;

        /// <summary>The time-out with what the manager says; <paramref name="fits"/>: it was the right sentence for now.</summary>
        public bool TakeTimeout(TimeoutTalk talk, out bool fits)
        {
            fits = false;
            if (!CanTakeTimeout) return false;
            fits = talk == FittingTalk;
            TimeoutUsed = true;
            _boost = fits ? TalkFits : TalkOther;
            _boostStep = _boost / TalkPoints;
            UpdateChance();
            return true;
        }

        /// <summary>Plays one point; true when we won it.</summary>
        public bool PlayPoint() => Point(_chance);

        /// <summary>The deciding point, played by the manager.</summary>
        public bool PlayKeyPoint(Hit hit) { _keyDone = true; return Point(HitChance(hit)); }

        /// <summary>The manager lets the player play the deciding point.</summary>
        public void SkipKeyPoint() => _keyDone = true;

        bool Point(float chance)
        {
            if (Over) return false;
            bool won = Us != null && (Them == null || _rng.NextFloat() < chance);
            if (won) { PointsUs++; _lostRun = 0; } else { PointsThem++; _lostRun++; }
            if (_boostStep > 0f) { _boost = _boost < _boostStep * 1.01f ? 0f : _boost - _boostStep; if (_boost <= 0f) _boostStep = 0f; UpdateChance(); }
            GameJustEnded = Ended(PointsUs, PointsThem);
            if (!GameJustEnded) { if (Us?.Profile != null) UpdateChance(); React(); return won; } // who serves, and how close it is
            AddGame((Us?.Name ?? "Nobody", Them?.Name ?? "Nobody", PointsUs, PointsThem));
            if (!Over) NextGame();
            return won;
        }

        /// <summary>The last point ended a game (its score is in <see cref="LastGame"/>).</summary>
        public bool GameJustEnded { get; private set; }
        public (string us, string them, int pointsUs, int pointsThem) LastGame { get; private set; }

        /// <summary>MATCH-007: nobody coaches from here on: the opponents keep their way.</summary>
        internal void PlayAlone() => _alone = true;

        /// <summary>The team plays the rest without help; the opponents then keep their way, so it is as hard as a calculated match.</summary>
        public void Finish() { _alone = true; while (!Over) PlayPoint(); }
    }
}
