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

    /// <summary>
    /// MATCH-005 (DR-096): our next league match played point by point with the manager at the table: a tactic per game, one
    /// time-out, and one deciding point per close game that can be played by hand. Without any help a game is won exactly as
    /// often as in the calculated match. <see cref="League.PlayLive"/> starts it; the finished result counts on the match day.
    /// </summary>
    public sealed class LiveMatch
    {
        public sealed class Fighter { public string Name; public float Skill; public PlayStyle Style; }
        public enum Hit { Perfect, Good, Miss }

        public const float TimeoutBonus = 6f;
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
        public int Need { get; }
        public bool Over => GamesUs >= Need || GamesThem >= Need;
        public bool Won => GamesUs > GamesThem;
        /// <summary>Who won each game in order: 'H' / 'A' like <see cref="MatchResult.Games"/>.</summary>
        public string Games => _games.ToString();
        public int GameNumber => GamesUs + GamesThem;
        public Fighter Us => At(Ours, _pair.us);
        public Fighter Them => At(Theirs, _pair.them);
        /// <summary>One close late point per game: the manager may play it.</summary>
        public bool KeyPoint => !Over && !_keyDone && Us != null && Them != null && Math.Max(PointsUs, PointsThem) >= 9 && Math.Abs(PointsUs - PointsThem) <= 1;

        readonly StringBuilder _games = new StringBuilder(9);
        readonly League _league;
        readonly SimRandom _rng;
        readonly float _bonus;
        (int us, int them) _pair;
        float _form, _boost, _chance;
        bool _keyDone;

        internal LiveMatch(League league, bool home, string opponent, List<Fighter> ours, List<Fighter> theirs, float bonus, MatchTactic tactic, uint seed)
        {
            _league = league; Home = home; Opponent = opponent; Ours = ours; Theirs = theirs; _bonus = bonus; Tactic = tactic;
            _rng = new SimRandom(seed);
            Need = league.Settings.teamSize * league.Settings.teamSize / 2 + 1;
            NextGame();
        }

        static Fighter At(List<Fighter> l, int i) => i < l.Count ? l[i] : null;

        void NextGame()
        {
            var (h, a) = MatchDayModel.Pairing(GameNumber, _league.Settings.teamSize);
            _pair = Home ? (h, a) : (a, h);
            PointsUs = PointsThem = 0;
            _boost = 0f; _keyDone = false;
            _form = Noise() - Noise();
            UpdateChance();
        }

        float Noise() => _league.Settings.formNoise <= 0f ? 0f : _rng.Range(-_league.Settings.formNoise, _league.Settings.formNoise);

        void UpdateChance()
        {
            if (Us == null) { _chance = 0f; return; }
            if (Them == null) { _chance = 1f; return; }
            float d = Us.Skill + _bonus + _form + _boost + MatchTactics.Bonus(Tactic, Them.Style) - Them.Skill;
            _chance = MatchTactics.PointChance(League.WinChance(d, 0f, _league.Settings.gameK));
        }

        /// <summary>Our chance to win the running game from 0–0, for display and tests.</summary>
        public float WinChance => MatchTactics.GameChance(_chance);

        public void SetTactic(MatchTactic t) { Tactic = t; UpdateChance(); }

        public bool TakeTimeout()
        {
            if (TimeoutUsed || Over || Us == null) return false;
            TimeoutUsed = true;
            _boost = TimeoutBonus;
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
            if (won) PointsUs++; else PointsThem++;
            GameJustEnded = Math.Max(PointsUs, PointsThem) >= 11 && Math.Abs(PointsUs - PointsThem) >= 2;
            if (!GameJustEnded) return won;
            LastGame = (Us?.Name ?? "Nobody", Them?.Name ?? "Nobody", PointsUs, PointsThem);
            bool game = PointsUs > PointsThem;
            if (game) GamesUs++; else GamesThem++;
            _games.Append(game == Home ? 'H' : 'A');
            if (!Over) NextGame();
            return won;
        }

        /// <summary>The last point ended a game (its score is in <see cref="LastGame"/>).</summary>
        public bool GameJustEnded { get; private set; }
        public (string us, string them, int pointsUs, int pointsThem) LastGame { get; private set; }

        /// <summary>The team plays the rest without help.</summary>
        public void Finish() { while (!Over) PlayPoint(); }
    }
}
