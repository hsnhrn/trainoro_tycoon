using System.Collections.Generic;

namespace Trainoro.Simulation
{
    /// <summary>
    /// CHAR-012: who looks like whom among the coaches. Every coach gets one face (a coach body) that fits their name, is saved with
    /// them, and is no colleague's in the same hall while there are others.
    /// </summary>
    public static class CoachFaces
    {
        public readonly struct Look
        {
            /// <summary>The body's prefab.</summary>
            public readonly string Body;
            public readonly bool Female;
            public Look(string body, bool female) { Body = body; Female = female; }
        }

        /// <summary>Saved as their place in this list + 1: add new ones at the end, never take one out.</summary>
        public static readonly Look[] All =
        {
            new Look("Coach_A", false), new Look("Coach_B", true),
            new Look("Coach_C", true), new Look("Coach_D", true), new Look("Coach_E", true),
            new Look("Coach_F", false), new Look("Coach_G", false), new Look("Coach_H", false),
        };

        /// <summary>A saved face, or 0 (none) when this version doesn't know it.</summary>
        public static int Checked(int face) => face > 0 && face <= All.Length ? face : 0;

        public static bool Fits(int face, string name)
        {
            if (Checked(face) == 0) return false;
            var woman = NameGenerator.IsFemale(name);
            return woman == null || All[face - 1].Female == woman;
        }

        /// <summary>The look from before, when there was one man and one woman (KI-228: the name first, then the coach type).</summary>
        public static int Old(string name, CoachRole role) => NameGenerator.IsFemale(name) ?? role == CoachRole.Club ? 2 : 1;

        /// <summary>Gives a face to each of <paramref name="coaches"/> without one: what the fewest in their hall have, then the fewest of
        /// <paramref name="coaches"/> and <paramref name="others"/>; which of these comes from the name, so it is always the same.
        /// <paramref name="keepOld"/>: the first in a hall keeps the look of before; Alex and Sam stay the man or the woman they were.</summary>
        internal static void Share(IReadOnlyList<Coach> coaches, System.Func<Coach, string> hallOf, bool keepOld = false, IReadOnlyList<Coach> others = null)
        {
            var all = new int[All.Length + 1];
            if (others != null) foreach (var c in others) all[Checked(c.Face)]++;
            foreach (var c in coaches) all[Checked(c.Face)]++;
            int InHall(Coach who, int face)
            {
                int n = 0; var hall = hallOf(who);
                foreach (var c in coaches) if (c != who && c.Face == face && hallOf(c) == hall) n++;
                return n;
            }
            if (keepOld)
                foreach (var c in coaches)
                {
                    int old = Old(c.Name, c.Role);
                    if (Checked(c.Face) == 0 && InHall(c, old) == 0) { c.Face = old; all[old]++; }
                }
            foreach (var c in coaches)
            {
                if (Checked(c.Face) != 0) continue;
                bool? woman = keepOld ? All[Old(c.Name, c.Role) - 1].Female : NameGenerator.IsFemale(c.Name);
                var l = new List<int>(); int fewest = int.MaxValue;
                for (int f = 1; f <= All.Length; f++)
                {
                    if (woman != null && All[f - 1].Female != woman) continue;
                    int n = InHall(c, f) * 1000 + all[f];
                    if (n > fewest) continue;
                    if (n < fewest) { fewest = n; l.Clear(); }
                    l.Add(f);
                }
                uint h = 2166136261u;
                foreach (char ch in c.Name ?? "") h = (h ^ ch) * 16777619u;
                h ^= h >> 15;
                c.Face = l[(int)(h % (uint)l.Count)]; all[c.Face]++;
            }
        }
    }
}
