using Trainoro.Simulation;

namespace Trainoro
{
    /// <summary>PLAY-001: how your opponent plays. Each one is unlocked by a win against the one before.</summary>
    public enum OpponentKind { Friendly, Wall, Smasher, Trickster, Champion }

    /// <summary>PLAY-001: names, stars and unlocking of the kinds of opponent. Stars are saved per club, in enum order.</summary>
    public static class Opponents
    {
        public const int Count = 5, MaxStars = 3;

        public static string Name(OpponentKind k) => k switch
        {
            OpponentKind.Wall => "The Wall", OpponentKind.Smasher => "The Smasher", OpponentKind.Trickster => "The Trickster",
            OpponentKind.Champion => "The Champion", _ => "The Friendly One",
        };

        public static string About(OpponentKind k) => k switch
        {
            OpponentKind.Wall => "Gets nearly everything back. Aim wide!",
            OpponentKind.Smasher => "Hits hard, but misses more.",
            OpponentKind.Trickster => "The ball changes side and speed.",
            OpponentKind.Champion => "Fast, clever and hard to beat.",
            _ => "Plays easy balls. Good to warm up.",
        };

        /// <summary>1 for a win, 2 for winning by 3 or more, 3 for losing no more than one point.</summary>
        public static int StarsFor(int you, int them) => you <= them ? 0 : them <= 1 ? 3 : you - them >= 3 ? 2 : 1;

        /// <summary>The first one, and everybody after one you have beaten.</summary>
        public static int Unlocked(System.Func<int, int> stars)
        {
            int n = 1;
            while (n < Count && stars(n - 1) > 0) n++;
            return n;
        }

        /// <summary>Who turns up: mostly the newest while you haven't beaten them, else rather one with stars missing.</summary>
        public static OpponentKind Pick(SimRandom rng, System.Func<int, int> stars)
        {
            int n = Unlocked(stars);
            if (stars(n - 1) == 0 && rng.NextFloat() < 0.75f) return (OpponentKind)(n - 1);
            int sum = 0;
            for (int i = 0; i < n; i++) sum += 1 + MaxStars - stars(i);
            float at = rng.NextFloat() * sum;
            for (int i = 0; i < n; i++) { at -= 1 + MaxStars - stars(i); if (at < 0f) return (OpponentKind)i; }
            return (OpponentKind)(n - 1);
        }
    }
}
