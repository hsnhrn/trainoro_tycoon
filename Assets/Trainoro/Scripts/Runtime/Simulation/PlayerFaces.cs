using System;
using System.Collections.Generic;

namespace Trainoro.Simulation
{
    /// <summary>
    /// CHAR-011: who looks like whom. Every player gets one face (head, hair and skin: a player body), which fits their name and age,
    /// is not a teammate's while there are others, and is saved with them: it stays after a transfer, and when more faces come later.
    /// </summary>
    public static class PlayerFaces
    {
        public readonly struct Look
        {
            /// <summary>The body's prefab.</summary>
            public readonly string Body;
            public readonly bool Female;
            /// <summary>Given to players of these ages (they keep it when they get older).</summary>
            public readonly int From, To;
            public Look(string body, bool female, int from = 0, int to = 99) { Body = body; Female = female; From = from; To = to; }
        }

        /// <summary>Saved as their place in this list + 1: add new ones at the end, never take one out.</summary>
        public static readonly Look[] All =
        {
            new Look("Member_A_v2", true), new Look("Member_B", false), new Look("Member_C", false, 40), new Look("Member_D", true, 0, 34), new Look("Member_E", true, 22),
            new Look("Look_M1", false), new Look("Look_M2", false, 14), new Look("Look_M3", false, 0, 34), new Look("Look_M4", false, 22), new Look("Look_M5", false, 22), new Look("Look_M6", false, 24),
            new Look("Look_W1", true), new Look("Look_W2", true, 0, 34), new Look("Look_W3", true, 22),
            new Look("Look_W4", true, 0, 21), new Look("Look_W5", true, 0, 21), new Look("Look_M7", false, 0, 21), new Look("Look_M8", false, 0, 21), // CHAR-013: teenagers
        };

        /// <summary>The first five: what players looked like before there were more.</summary>
        static readonly bool[] OldBodies = { true, false, false, true, true };

        /// <summary>A saved face, or 0 (none) when this version doesn't know it.</summary>
        public static int Checked(int face) => face > 0 && face <= All.Length ? face : 0;

        public static bool Fits(int face, string name, int age)
        {
            if (face < 1 || face > All.Length) return false;
            var l = All[face - 1]; var woman = NameGenerator.IsFemale(name);
            return (woman == null || l.Female == woman) && age >= l.From && age <= l.To;
        }

        /// <summary>The look from before, when players had five bodies and no saved face.</summary>
        public static int Old(int id, string name) => PictureCast.BodyOf(id, name, OldBodies) + 1;

        /// <summary>A fitting face that the fewest in <paramref name="used"/> have (counted by face); which of these comes from <paramref name="seed"/>, always the same one.
        /// <paramref name="woman"/>: for names that are both, when it is known already.</summary>
        public static int Pick(int seed, string name, int age, int[] used, bool? woman = null)
        {
            var l = new List<int>(); int fewest = int.MaxValue;
            for (int f = 1; f <= All.Length; f++)
            {
                if (!Fits(f, name, age) || used[f] > fewest || (woman != null && All[f - 1].Female != woman)) continue;
                if (used[f] < fewest) { fewest = used[f]; l.Clear(); }
                l.Add(f);
            }
            if (l.Count == 0) return 1;
            uint h = (uint)seed * 2654435761u; h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
            return l[(int)(h % (uint)l.Count)];
        }

        /// <summary>Gives a face to everybody in a team without one. <paramref name="keepOld"/>: they keep the look they had, if it fits and no teammate has it; if not, a man (Alex, Sam) stays a man and a woman a woman.</summary>
        internal static void Share<T>(IReadOnlyList<T> team, Func<T, (int face, int id, int seed, string name, int age)> of, Action<T, int> give, bool keepOld = false, int[] others = null)
        {
            var used = new int[All.Length + 1]; bool missing = false;
            if (others != null) Array.Copy(others, used, used.Length);
            foreach (var p in team) { int f = Checked(of(p).face); if (f > 0) used[f]++; else missing = true; }
            if (!missing) return;
            if (keepOld)
                foreach (var p in team)
                {
                    var w = of(p); if (Checked(w.face) > 0) continue;
                    int old = Old(w.id, w.name);
                    if (used[old] == 0 && Fits(old, w.name, w.age)) { give(p, old); used[old]++; }
                }
            // The very young and the old first: fewer faces fit them, and nobody else should have taken those.
            int Choice(T p) { var w = of(p); int n = 0; for (int f = 1; f <= All.Length; f++) if (Fits(f, w.name, w.age)) n++; return n; }
            foreach (var p in System.Linq.Enumerable.OrderBy(team, Choice))
            {
                var w = of(p); if (Checked(w.face) > 0) continue;
                bool? woman = keepOld && NameGenerator.IsFemale(w.name) == null ? All[Old(w.id, w.name) - 1].Female : (bool?)null;
                int f = Pick(w.seed, w.name, w.age, used, woman); give(p, f); used[f]++;
            }
        }
    }

    public sealed partial class ClubSimulation
    {
        /// <summary>CHAR-011: everybody without a face gets one: our squad, the scouted players, every league team, the free players, the youth group.</summary>
        public void GiveFaces()
        {
            (int, int, int, string, int) Ours(ClubPlayer p) => (p.Face, p.Id, p.ProfileId, p.Name, p.Age);
            (int, int, int, string, int) Theirs(RivalPlayer p) => (p.Face, p.Id, p.ProfileId, p.Name, p.Age);
            PlayerFaces.Share(Club.Players, Ours, (p, f) => p.Face = f, true);
            var squad = new int[PlayerFaces.All.Length + 1]; // whoever could join us looks different from the squad
            foreach (var p in Club.Players) squad[p.Face]++;
            var first = System.Array.ConvertAll(squad, n => n * 100); // CHAR-013: that counts more than looking like another scouted player
            PlayerFaces.Share(Club.PlayerCandidates, Ours, (p, f) => p.Face = f, false, first);
            PlayerFaces.Share(Youth.Children, c => (c.face, c.id, c.id, c.name, c.age), (c, f) => c.face = f, false, squad);
            foreach (var r in League.Clubs) PlayerFaces.Share(r.Players, Theirs, (p, f) => p.Face = f);
            PlayerFaces.Share(Transfers.FreeAgents, Theirs, (p, f) => p.Face = f);
        }

        /// <summary>CHAR-011: this player's face (a place in <see cref="PlayerFaces.All"/>); −1: no player we know.</summary>
        public int FaceOf(int id, string name)
        {
            int f = SavedFace(id, name);
            if (f != 0) return f - 1;
            GiveFaces(); // somebody new
            return SavedFace(id, name) - 1;
        }

        /// <summary>0: has none yet. Our numbers and the league's are counted apart, so the name decides too; what nobody has: 0 as well.</summary>
        int SavedFace(int id, string name)
        {
            foreach (var p in Club.Players) if (p.Id == id && p.Name == name) return p.Face;
            foreach (var r in League.Clubs) foreach (var p in r.Players) if (p.Id == id && p.Name == name) return p.Face;
            foreach (var p in Club.PlayerCandidates) if (p.Id == id && p.Name == name) return p.Face;
            foreach (var c in Youth.Children) if (c.id == id && c.name == name) return c.face;
            foreach (var p in Transfers.FreeAgents) if (p.Id == id && p.Name == name) return p.Face;
            return 0;
        }
    }
}
