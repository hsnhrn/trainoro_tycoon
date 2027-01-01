using System;
using System.Collections.Generic;
using UnityEngine;

namespace Trainoro.Simulation
{
    /// <summary>
    /// TRAIN-001 (DR-141): what a player's strengths and weaknesses do in a match, as skill points for the first player.
    /// Only the distances from the own overall rating count, so an average player changes nothing and the overall rating
    /// stays what decides; altogether never more than <see cref="Most"/>, as much as the right tactic.
    /// </summary>
    public static class MatchProfile
    {
        public const float Most = 3f;
        const float ServeShare = 0.12f, MentalShare = 0.12f, StaminaShare = 0.1f, TacticShare = 0.1f;
        /// <summary>Nerves count from this score on in a close game (not more than two points apart); stamina from this game on.</summary>
        public const int CloseFrom = 8, CloseBy = 2, LateGame = 4;
        /// <summary>The share of the points that are such close ones, for a calculated game.</summary>
        const float CloseShare = 0.2f;

        /// <summary>The distances of a player from their overall rating.</summary>
        public static float[] Of(Athlete a)
        {
            var d = new float[Attributes.Count];
            for (int i = 0; i < d.Length; i++) d[i] = a.Distance((PlayerAttribute)i);
            return d;
        }

        static float D(float[] p, PlayerAttribute a) => p[(int)a];

        /// <summary>How well the tactic suits the player, and the opponent's backhand when it is aimed at.</summary>
        static float Tactic(float[] us, float[] them, MatchTactic t)
        {
            switch (t)
            {
                case MatchTactic.Attack: return TacticShare * 0.5f * (D(us, PlayerAttribute.Topspin) + D(us, PlayerAttribute.Forehand));
                case MatchTactic.Defend: return TacticShare * 0.5f * (D(us, PlayerAttribute.Blocking) + D(us, PlayerAttribute.Consistency));
                case MatchTactic.Backhand: return -TacticShare * D(them, PlayerAttribute.Backhand);
                default: return 0f;
            }
        }

        static float Serve(float[] us, float[] them, bool weServe) =>
            ServeShare * (weServe ? D(us, PlayerAttribute.Serve) - D(them, PlayerAttribute.Return) : D(us, PlayerAttribute.Return) - D(them, PlayerAttribute.Serve));
        static float Nerves(float[] us, float[] them) => MentalShare * (D(us, PlayerAttribute.Mental) - D(them, PlayerAttribute.Mental));
        static float Legs(float[] us, float[] them, int game) => game < LateGame ? 0f : StaminaShare * (D(us, PlayerAttribute.Stamina) - D(them, PlayerAttribute.Stamina));

        /// <summary>One point of a match played point by point. Null profiles (older matches): nothing.</summary>
        public static float Point(float[] us, float[] them, MatchTactic tactic, bool weServe, int pointsUs, int pointsThem, int game)
        {
            if (us == null || them == null) return 0f;
            float e = Serve(us, them, weServe) + Tactic(us, them, tactic) + Legs(us, them, game);
            if (Close(pointsUs, pointsThem)) e += Nerves(us, them);
            return Mathf.Clamp(e, -Most, Most);
        }
        public static bool Close(int a, int b) => Math.Max(a, b) >= CloseFrom && Math.Abs(a - b) <= CloseBy;

        /// <summary>A whole game of a calculated match: the average of its points.</summary>
        public static float Game(float[] us, float[] them, MatchTactic tactic, int game)
        {
            if (us == null || them == null) return 0f;
            float same = Tactic(us, them, tactic) + Legs(us, them, game) + CloseShare * Nerves(us, them);
            return 0.5f * (Mathf.Clamp(same + Serve(us, them, true), -Most, Most) + Mathf.Clamp(same + Serve(us, them, false), -Most, Most));
        }

        // ---------------------------------------------------------------- What it does to the market value

        public const float ValueStrong = 0.08f, ValueWeak = 0.05f, ValueForm = 0.07f;
        /// <summary>So many singles are remembered; with fewer they count less.</summary>
        public const int FormGames = 10;

        /// <summary>The market value's factor: an outstanding attribute, a clear weakness, and the last singles in the league.</summary>
        public static float ValueFactor(Athlete a, string singles)
        {
            float top = a.Distance(a.Strongest), low = -a.Distance(a.Weakest), form = 0f;
            if (!string.IsNullOrEmpty(singles)) form = (2f * Won(singles) - singles.Length) / FormGames;
            return 1f + ValueStrong * Mathf.Clamp01((top - 5f) / 15f) - ValueWeak * Mathf.Clamp01((low - 5f) / 15f) + ValueForm * Mathf.Clamp(form, -1f, 1f);
        }

        public static int Won(string singles) { int n = 0; if (singles != null) foreach (char c in singles) if (c == '1') n++; return n; }
        internal static string Add(string singles, bool won)
        {
            string s = (singles ?? "") + (won ? '1' : '0');
            return s.Length > FormGames ? s.Substring(s.Length - FormGames) : s;
        }
        /// <summary>From a save: only what can be true.</summary>
        internal static string Checked(string s)
        {
            if (string.IsNullOrEmpty(s) || s.Length > FormGames) return "";
            foreach (char c in s) if (c != '0' && c != '1') return "";
            return s;
        }
        internal static float[] Checked(float[] p) => Attributes.Checked(p);
    }
}
