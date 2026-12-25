using System;

namespace Trainoro.Simulation
{
    /// <summary>REGION-001: what a squad player's training days are for. Saved as a number: append only.</summary>
    public enum TrainingProgram { Balanced = 0, Intensive = 1, Technique = 2, MatchPreparation = 3, Fitness = 4, TalentCamp = 5, Rest = 6 }

    [Serializable]
    public sealed class TrainingProgramRules
    {
        public TrainingProgram id;
        public string title, effect;
        /// <summary>Cost a day at skill 50 (half as much at 0, one and a half times at 100).</summary>
        public int cost;
        /// <summary>Training speed ×.</summary>
        public float gain = 1f;
        /// <summary>Freshness the player settles at.</summary>
        public float freshness = 85f;
        /// <summary>Points added to the morale target.</summary>
        public float morale;
        /// <summary>The coach's work on technique faults ×.</summary>
        public float faultWork = 1f;
        /// <summary>Match strength ×.</summary>
        public float match = 1f;
        /// <summary>Yearly decline ×.</summary>
        public float decline = 1f;
    }

    /// <summary>REGION-001: the training programs and what freshness does.</summary>
    public static class TrainingPrograms
    {
        public static readonly TrainingProgramRules[] All =
        {
            new TrainingProgramRules { id = TrainingProgram.Balanced, title = "Balanced", effect = "steady progress, stays fresh" },
            new TrainingProgramRules { id = TrainingProgram.Intensive, title = "Intensive", effect = "learns 40 % faster, but tires and gets fed up", cost = 15, gain = 1.4f, freshness = 35f, morale = -12f },
            new TrainingProgramRules { id = TrainingProgram.Technique, title = "Technique", effect = "learns 10 % faster, faults fixed much sooner", cost = 12, gain = 1.1f, freshness = 76f, faultWork = 2.5f },
            new TrainingProgramRules { id = TrainingProgram.MatchPreparation, title = "Match prep", effect = "6 % stronger in matches, learns slower", cost = 12, gain = 0.5f, freshness = 80f, match = 1.06f },
            new TrainingProgramRules { id = TrainingProgram.Fitness, title = "Fitness", effect = "very fresh, ages half as fast after 30", cost = 8, gain = 0.6f, freshness = 100f, decline = 0.5f },
            new TrainingProgramRules { id = TrainingProgram.TalentCamp, title = "Talent camp", effect = "21 or younger with a 4-star performance coach: can raise the potential, up to +5", cost = 60, gain = 1.1f, freshness = 65f, morale = -3f },
            new TrainingProgramRules { id = TrainingProgram.Rest, title = "Rest", effect = "gets fresh and happy again, hardly learns", gain = 0.15f, freshness = 100f, morale = 8f },
        };

        public static TrainingProgramRules Rules(TrainingProgram p) => All[Math.Max(0, Math.Min(All.Length - 1, (int)p))];

        public const float StartFreshness = 85f;
        /// <summary>A league match costs a player this much freshness.</summary>
        public const float MatchCost = 6f;
        public const int CampMaxAge = 21, CampCoachStars = 4, CampMaxGain = 5, MaxPotential = 98;
        /// <summary>A camp day raises the potential about once in this many days.</summary>
        public const int CampDays = 20;

        public static int CostPerDay(TrainingProgram p, float skill) => (int)Math.Round(Rules(p).cost * (0.5f + skill / 100f));

        /// <summary>One day toward the program's freshness; resting is quicker.</summary>
        public static float NextFreshness(float now, TrainingProgram p)
        {
            float goal = Rules(p).freshness, step = p == TrainingProgram.Rest ? 0.15f : p == TrainingProgram.Fitness ? 0.1f : 0.06f;
            return Clamp(now + (goal - now) * step);
        }

        /// <summary>Match strength from freshness: full from 75 up, down to × 0.85 when exhausted.</summary>
        public static float MatchFactor(float freshness) => 0.85f + 0.15f * Math.Min(1f, Clamp(freshness) / 75f);

        /// <summary>Training speed from freshness: full from 70 up, down to × 0.55 when exhausted.</summary>
        public static float TrainingFactor(float freshness) => 0.55f + 0.45f * Math.Min(1f, Clamp(freshness) / 70f);

        public static float Clamp(float f) => f < 0f ? 0f : f > 100f ? 100f : f;
    }
}
