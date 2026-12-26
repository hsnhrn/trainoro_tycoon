namespace Trainoro.Simulation
{
    /// <summary>STORY-001: what a player is like. Fixed for good by their id, so it needs no save and follows a transfer.</summary>
    public enum PlayerTrait { None, Nervous, BigMatch, TrainsHard, EasyGoing, Loyal, TeamSpirit, HotHead }

    public static class PlayerTraits
    {
        /// <summary>Skill points in a big match (against the arch-rival, or in the last two rounds).</summary>
        public const float BigMatchPoints = 4f;
        public const float HardGain = 1.15f, EasyGain = 0.92f;
        public const float EasyMorale = 8f, LoyalMorale = 7f, SpiritMorale = 3f, HotHeadBumps = 2f;

        static readonly string[] Titles = { "", "Nervous in big matches", "Big-match player", "Trains hard", "Easy-going", "Loyal", "Team spirit", "Hothead" };
        static readonly string[] Texts =
        {
            "", "Weaker against your arch-rival and in the last two matches of a season", "Stronger against your arch-rival and in the last two matches of a season",
            "Learns 15 % faster", "Learns a little slower, but is hard to upset", "Feels at home in your club", "Cheers up the whole squad", "Wins and defeats hit twice as hard",
        };

        /// <summary>About two in three players have a trait, all equally common.</summary>
        public static PlayerTrait Of(int playerId)
        {
            uint h = (uint)playerId * 2246822519u; h ^= h >> 13; h *= 3266489917u; h ^= h >> 16;
            uint k = h % 11u;
            return k >= 1 && k <= 7 ? (PlayerTrait)k : PlayerTrait.None;
        }

        public static string Title(PlayerTrait t) => Titles[(int)t];
        public static string Text(PlayerTrait t) => Texts[(int)t];
    }
}
