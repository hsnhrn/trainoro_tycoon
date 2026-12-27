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

        /// <summary>KI-181: whether a (first or full) name is a woman's; null for names either can have (Alex, Sam) and unknown ones.</summary>
        public static bool? IsFemale(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            int space = name.IndexOf(' ');
            string first = space < 0 ? name : name.Substring(0, space);
            if (System.Array.IndexOf(Female, first) >= 0) return true;
            if (System.Array.IndexOf(Male, first) >= 0) return false;
            return null;
        }

        /// <summary>KI-181: the same full name when it fits, else with the first name's counterpart (always the same one, no
        /// random number used). For staff whose job has only one figure.</summary>
        public static string Fit(string name, bool? female)
        {
            var now = IsFemale(name);
            if (female == null || now == null || now == female) return name;
            var from = now.Value ? Female : Male; var to = female.Value ? Female : Male;
            int space = name.IndexOf(' ');
            string first = space < 0 ? name : name.Substring(0, space);
            return to[System.Array.IndexOf(from, first) % to.Length] + (space < 0 ? "" : name.Substring(space));
        }

        /// <summary>CHAR-007: a first name that fits the figure's body (a maintenance worker).</summary>
        public static string FirstName(int index, bool female)
        {
            var list = female ? Female : Male;
            return list[((index % list.Length) + list.Length) % list.Length];
        }
    }
}
