namespace Trainoro.Simulation
{
    /// <summary>Random international names for coaches and squad players (fictional combinations).</summary>
    public static class NameGenerator
    {
        static readonly string[] First =
        {
            "Alex", "Sam", "Mia", "Leon", "Yuki", "Omar", "Lena", "Mateo", "Aisha", "Jonas", "Chen", "Sofia",
            "Ravi", "Emma", "Luca", "Hana", "Noah", "Zara", "Ivan", "Nora", "Kofi", "Elif", "Tomás", "Ines",
            "Daniel", "Amara", "Felix", "Mei", "Hugo", "Lara", "Arjun", "Clara", "Kenji", "Maya", "Erik", "Leila",
        };

        static readonly string[] Last =
        {
            "Becker", "Silva", "Tanaka", "Haddad", "Novak", "Kowalski", "Okafor", "Lindqvist", "Moreau", "Rossi",
            "Petrov", "Nguyen", "Fischer", "Costa", "Yilmaz", "Andersen", "Kim", "Mendes", "Schmidt", "Ito",
            "Dubois", "Horvat", "Larsen", "Wang", "Garcia", "Kaya", "Meyer", "Sato", "Bauer", "Jensen",
        };

        public static string Next(SimRandom rng) => $"{rng.Pick(First)} {rng.Pick(Last)}";

        /// <summary>A first name for a hall figure (presentation only, not saved).</summary>
        public static string FirstName(int index) => First[((index % First.Length) + First.Length) % First.Length];
        public static int FirstNameCount => First.Length;

        static readonly string[] Female =
            { "Mia", "Yuki", "Lena", "Aisha", "Sofia", "Emma", "Hana", "Zara", "Nora", "Elif", "Ines", "Amara", "Mei", "Lara", "Clara", "Maya", "Leila" };
        static readonly string[] Male =
            { "Leon", "Omar", "Mateo", "Jonas", "Chen", "Ravi", "Luca", "Noah", "Ivan", "Kofi", "Tomás", "Daniel", "Felix", "Hugo", "Arjun", "Kenji", "Erik" };

        /// <summary>CHAR-007: a first name that fits the figure's body (a maintenance worker).</summary>
        public static string FirstName(int index, bool female)
        {
            var list = female ? Female : Male;
            return list[((index % list.Length) + list.Length) % list.Length];
        }
    }
}
