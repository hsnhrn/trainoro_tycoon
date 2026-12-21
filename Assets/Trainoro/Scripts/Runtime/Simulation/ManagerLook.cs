using System;

namespace Trainoro.Simulation
{
    /// <summary>
    /// CHAR-009: how the manager's walk-mode figure looks (saved with the club). <see cref="Body"/> is the character
    /// prefab name (null = the first member body, as before); <see cref="Outfit"/> 0 = street clothes, 1–3 = sport
    /// design; <see cref="Kit"/> = sport kit colour index. The view clamps the values to what the chosen body has.
    /// </summary>
    public sealed class ManagerLook : IEquatable<ManagerLook>
    {
        public const int Outfits = 4; // street + 3 sport designs (CHAR-005)

        public string Body { get; }
        public int Outfit { get; }
        public int Kit { get; }

        public ManagerLook(string body, int outfit, int kit)
        {
            Body = string.IsNullOrEmpty(body) ? null : body;
            Outfit = Math.Max(0, Math.Min(Outfits - 1, outfit));
            Kit = Math.Max(0, kit);
        }

        public static readonly ManagerLook Default = new ManagerLook(null, 0, 0);

        public bool Street => Outfit == 0;

        public ManagerLook WithBody(string body) => new ManagerLook(body, Outfit, Kit);
        public ManagerLook WithOutfit(int outfit) => new ManagerLook(Body, outfit, Kit);
        public ManagerLook WithKit(int kit) => new ManagerLook(Body, Outfit, kit);

        /// <summary>Steps <paramref name="index"/> by <paramref name="step"/> round a list of <paramref name="count"/> (0 when empty).</summary>
        public static int Cycle(int index, int step, int count) =>
            count <= 0 ? 0 : (((index + step) % count) + count) % count;

        /// <summary>Index of the saved body in <paramref name="names"/>; 0 when it is unknown (art removed) or unset.</summary>
        public static int BodyIndex(string body, System.Collections.Generic.IList<string> names)
        {
            if (names == null || body == null) return 0;
            for (int i = 0; i < names.Count; i++) if (names[i] == body) return i;
            return 0;
        }

        public bool Equals(ManagerLook o) => o != null && o.Body == Body && o.Outfit == Outfit && o.Kit == Kit;
        public override bool Equals(object obj) => Equals(obj as ManagerLook);
        public override int GetHashCode() => ((Body?.GetHashCode() ?? 0) * 31 + Outfit) * 31 + Kit;
    }
}
