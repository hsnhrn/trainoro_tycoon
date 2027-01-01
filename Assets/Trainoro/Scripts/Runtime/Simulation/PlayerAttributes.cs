using System;
using UnityEngine;

namespace Trainoro.Simulation
{
    /// <summary>TRAIN-001: what a player can do, each 0–100.</summary>
    public enum PlayerAttribute { Forehand, Backhand, Topspin, Serve, Return, Blocking, Footwork, Speed, Reflexes, Consistency, Tactics, Stamina, Mental }

    /// <summary>
    /// TRAIN-001 (DR-141): a player's 13 attributes. The skill stays the overall rating; an attribute is kept as its distance
    /// from it: a natural part (from <see cref="ProfileId"/>, style and age, never saved) and a <see cref="Trained"/> part. The
    /// weighted distances add up to 0, so whatever moves the skill moves the attributes along, and nobody gets better or
    /// worse by having them.
    /// </summary>
    public struct Athlete
    {
        public int ProfileId, Potential, Age;
        public float Skill;
        /// <summary>Trained distance per attribute; null: nothing trained yet.</summary>
        public float[] Trained;

        public static Athlete Of(ClubPlayer p) => new Athlete { ProfileId = p.ProfileId, Potential = p.Potential, Age = p.Age, Skill = p.Skill, Trained = p.Trained };
        public static Athlete Of(RivalPlayer p) => new Athlete { ProfileId = p.ProfileId, Potential = p.Potential, Age = p.Age, Skill = p.Skill, Trained = p.Trained };
        public static Athlete Of(YouthChild c) => new Athlete { ProfileId = c.id, Potential = c.potential, Age = c.age, Skill = c.skill, Trained = Attributes.Checked(c.trained) };

        public float this[PlayerAttribute a] => Mathf.Clamp(Skill + Distance(a), 0f, 100f);

        /// <summary>How far an attribute is above (or below) the overall rating.</summary>
        public float Distance(PlayerAttribute a) => Attributes.Natural(ProfileId, Age, Skill, a) + (Trained != null ? Trained[(int)a] : 0f);

        /// <summary>The highest this attribute can be trained to: the potential and the natural talent, never over 100.</summary>
        public float Ceiling(PlayerAttribute a) => Mathf.Clamp(Potential + Attributes.Natural(ProfileId, Age, Potential, a), 0f, 100f);

        public PlayerAttribute Strongest => Extreme(1f);
        public PlayerAttribute Weakest => Extreme(-1f);
        PlayerAttribute Extreme(float sign)
        {
            int best = 0;
            for (int i = 1; i < Attributes.Count; i++) if (Distance((PlayerAttribute)i) * sign > Distance((PlayerAttribute)best) * sign) best = i;
            return (PlayerAttribute)best;
        }

        /// <summary>
        /// One attribute gets better by up to <paramref name="by"/> (not past its ceiling, nor the skill past the potential);
        /// the others keep their value and the overall rating rises by the attribute's weight. Returns the points gained;
        /// <see cref="Skill"/> and <see cref="Trained"/> are the new ones, for the caller to keep.
        /// </summary>
        public float Improve(PlayerAttribute a, float by)
        {
            float w = Attributes.Weight(a);
            by = Mathf.Min(by, Ceiling(a) - this[a], (Potential - Skill) / w);
            if (!(by > 0f)) return 0f;
            var d = new float[Attributes.Count];
            for (int i = 0; i < d.Length; i++) d[i] = Skill + Distance((PlayerAttribute)i); // not cut off at 0 and 100: the sum has to stay
            d[(int)a] += by;
            Skill = Mathf.Min(Potential, Skill + by * w);
            for (int i = 0; i < d.Length; i++) d[i] -= Skill + Attributes.Natural(ProfileId, Age, Skill, (PlayerAttribute)i);
            Trained = d;
            return by;
        }
    }

    public static class Attributes
    {
        public static readonly string[] Names =
        {
            "Forehand", "Backhand", "Topspin", "Serve", "Serve return", "Blocking", "Footwork", "Speed", "Reflexes", "Consistency", "Tactics", "Stamina", "Mental strength",
        };
        public static readonly int Count = Names.Length;
        public static string Name(PlayerAttribute a) => Names[(int)a];

        // What an attribute counts in the overall rating; together 1.
        static readonly float[] Weights = { 0.09f, 0.09f, 0.09f, 0.08f, 0.08f, 0.07f, 0.08f, 0.06f, 0.06f, 0.09f, 0.07f, 0.06f, 0.08f };
        public static float Weight(PlayerAttribute a) => Weights[(int)a];

        // Talent by playing style (attacker, defender, all-rounder): −1 … 1 on top of the player's own.
        static readonly float[][] Style =
        {
            new[] { 0.5f, 0f, 0.5f, 0.3f, 0f, -0.5f, 0f, 0.3f, 0f, -0.4f, 0f, 0f, 0f },
            new[] { -0.3f, 0.2f, -0.5f, 0f, 0.2f, 0.6f, 0.2f, 0f, 0.2f, 0.5f, 0f, 0.3f, 0f },
            new float[13],
        };
        // What the young have more of, and the experienced less.
        static readonly float[] Youth = { 0f, 0f, 0f, 0f, 0f, 0f, 0.15f, 0.5f, 0.5f, -0.2f, -0.6f, 0.2f, -0.5f };

        /// <summary>The largest natural distance from a middling skill: small near 0 and near 100, where there is no room.</summary>
        static float Spread(float skill) => Mathf.Min(13f, 0.55f * Mathf.Min(skill, 100f - skill));

        /// <summary>The natural distance of an attribute from the overall rating. Weighted, the 13 add up to 0.</summary>
        public static float Natural(int profileId, int age, float skill, PlayerAttribute a)
        {
            var t = Talent(profileId, age);
            return t[(int)a] * Spread(Mathf.Clamp(skill, 0f, 100f));
        }

        // The last players asked for: 13 values come from the same talent.
        const int Kept = 64;
        static readonly (int id, int age, float[] t)[] Cache = new (int, int, float[])[Kept];

        static float[] Talent(int id, int age)
        {
            int slot = (int)((uint)(id * 31 + age) % Kept);
            var c = Cache[slot];
            if (c.t != null && c.id == id && c.age == age) return c.t;
            var rng = new SimRandom((uint)id * 2654435761u ^ 0x7A3D91C5u | 1u);
            for (int i = 0; i < 3; i++) rng.NextUInt();
            var style = Style[(int)MatchTactics.StyleOf(id)];
            float young = Mathf.Clamp((23 - age) / 8f, -1f, 1f); // 15 and younger: 1, 31 and older: −1
            var t = new float[Count];
            float mean = 0f, most = 0f;
            for (int i = 0; i < Count; i++)
            {
                t[i] = rng.Range(-1f, 1f) + style[i] + Youth[i] * young;
                mean += t[i] * Weights[i];
            }
            for (int i = 0; i < Count; i++) { t[i] -= mean; most = Mathf.Max(most, Mathf.Abs(t[i])); }
            most = Mathf.Max(1.25f, most); // clear strengths for some, all-round for others
            for (int i = 0; i < Count; i++) t[i] /= most;
            Cache[slot] = (id, age, t);
            return t;
        }

        /// <summary>Trained distances from a save: null when there are none, or when they can't be true.</summary>
        internal static float[] Checked(float[] t)
        {
            if (t == null || t.Length != Count) return null;
            foreach (float f in t) if (float.IsNaN(f) || Mathf.Abs(f) > 100f) return null;
            return t;
        }
    }
}
