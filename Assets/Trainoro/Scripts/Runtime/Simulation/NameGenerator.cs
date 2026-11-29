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
    }
}
