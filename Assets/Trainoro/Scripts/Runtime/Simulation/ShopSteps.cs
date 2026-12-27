using System;

namespace Trainoro.Simulation
{
    /// <summary>
    /// SHOP-001 (DR-110): the nine steps that unlock the shop. Steps 1–5 are the levels of any own hall; 6–9 are further clubs.
    /// The club's step is the highest one it ever reached, and it opens every lower one too.
    /// </summary>
    public static class ShopSteps
    {
        public const int HallLevels = 5, SecondClub = 6, National = 7, International = 8, Crown = 9, Count = 9;

        static readonly string[] Names =
        {
            "Community Hall", "Club Hall", "Training Center", "Performance Center", "Elite Academy",
            "Second club", "National club", "International club", "Crown Bay",
        };

        static int Clamp(int step) => Math.Max(1, Math.Min(Count, step));
        public static string Name(int step) => Names[Clamp(step) - 1];

        /// <summary>What a locked item says.</summary>
        public static string Need(int step)
        {
            switch (Clamp(step))
            {
                case SecondClub: return "Own a second club";
                case National: return "Own a National club";
                case International: return "Own an International club";
                case Crown: return FacilityState.CrownOnly;
                default: return $"Requires hall level {Clamp(step)}";
            }
        }

        /// <summary>What a hall on its own reaches (a hall without a club: tests, pictures).</summary>
        public static int Of(FacilityState hall) => hall == null ? 1 : hall.IsCrown ? Crown : Math.Max(1, Math.Min(HallLevels, hall.Level));

        /// <summary>What the club has right now; selling a hall can lower this, never <see cref="ClubSimulation.ShopStep"/>.</summary>
        public static int Of(ClubSimulation sim)
        {
            int step = sim.Facilities.Count >= 2 ? SecondClub : 1;
            foreach (var f in sim.Facilities) step = Math.Max(step, Of(f));
            foreach (var c in sim.MapClubs) if (c.Ours) step = Math.Max(step, Of(c.Definition.tier));
            return step;
        }

        /// <summary>The step owning a club of this tier brings (0: none by itself).</summary>
        public static int Of(ClubTier tier) =>
            tier == ClubTier.Crown ? Crown : tier == ClubTier.International ? International : tier == ClubTier.National ? National : 0;

        /// <summary>The step the club would have after buying <paramref name="club"/> (its hall's level counts too).</summary>
        public static int After(ClubSimulation sim, MapClub club)
        {
            if (sim == null || club == null || club.Ours) return sim?.ShopStep ?? 1;
            return Math.Max(sim.ShopStep, Math.Max(SecondClub, Of(club.Definition.tier)));
        }
    }
}
