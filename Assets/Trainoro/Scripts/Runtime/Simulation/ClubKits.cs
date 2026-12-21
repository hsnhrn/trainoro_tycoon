using System;
using System.Collections.Generic;

namespace Trainoro.Simulation
{
    /// <summary>CHAR-010: whose clothes the club designs.</summary>
    public enum KitRole { Squad = 0, Coach = 1, Reception = 2, Cleaner = 3, Cafe = 4, Physio = 5, Maintenance = 6 }

    /// <summary>
    /// CHAR-010: the colours a kit can take (sRGB 0–1). The first entries are the colours the game used before club
    /// kits, so the defaults look exactly as before.
    /// </summary>
    public static class KitPalette
    {
        public static readonly (string name, float r, float g, float b)[] Colours =
        {
            ("Club blue", 0.2f, 0.45f, 0.95f),
            ("Red", 0.78f, 0.12f, 0.16f),
            ("Orange", 1f, 0.55f, 0.05f),
            ("Teal", 20 / 255f, 150 / 255f, 160 / 255f),
            ("Green", 70 / 255f, 160 / 255f, 60 / 255f),
            ("Maroon", 150 / 255f, 40 / 255f, 60 / 255f),
            ("Sky", 110 / 255f, 170 / 255f, 230 / 255f),
            ("White", 1f, 1f, 1f),
            ("Black", 0.08f, 0.08f, 0.09f),
            ("Navy", 0.12f, 0.18f, 0.40f),
            ("Yellow", 0.98f, 0.82f, 0.12f),
            ("Purple", 0.45f, 0.22f, 0.65f),
            ("Pink", 0.95f, 0.40f, 0.62f),
            ("Grey", 0.55f, 0.57f, 0.60f),
            ("Lime", 0.60f, 0.85f, 0.20f),
            ("Gold", 0.85f, 0.65f, 0.20f),
        };

        public static int Count => Colours.Length;
        public static int Clamp(int i) => i < 0 || i >= Colours.Length ? 0 : i;
        public static string Name(int i) => Colours[Clamp(i)].name;
    }

    /// <summary>One role's kit: main and second colour (palette indices), cut (sport design 1–3) and pattern (0 = plain).</summary>
    public readonly struct KitDesign : IEquatable<KitDesign>
    {
        public const int Designs = 3;
        /// <summary>Plain + the 8 ART-022 patterns (stripes, hoops, sash, halves, chevron, side panels, yoke, pinstripes).</summary>
        public const int Patterns = 9;

        public readonly int Main, Second, Design, Pattern;

        public KitDesign(int main, int second, int design = 1, int pattern = 0)
        {
            Main = KitPalette.Clamp(main);
            Second = KitPalette.Clamp(second);
            Design = Math.Max(1, Math.Min(Designs, design));
            Pattern = pattern < 0 || pattern >= Patterns ? 0 : pattern;
        }

        public KitDesign WithMain(int i) => new KitDesign(i, Second, Design, Pattern);
        public KitDesign WithSecond(int i) => new KitDesign(Main, i, Design, Pattern);
        public KitDesign WithDesign(int d) => new KitDesign(Main, Second, d, Pattern);
        public KitDesign WithPattern(int p) => new KitDesign(Main, Second, Design, p);

        public bool Equals(KitDesign o) => o.Main == Main && o.Second == Second && o.Design == Design && o.Pattern == Pattern;
        public override bool Equals(object obj) => obj is KitDesign k && Equals(k);
        public override int GetHashCode() => ((Main * 31 + Second) * 31 + Design) * 31 + Pattern;
        public override string ToString() => $"{KitPalette.Name(Main)} / {KitPalette.Name(Second)}, cut {Design}, pattern {Pattern}";
    }

    /// <summary>CHAR-010: the club's kits (squad, coaches, each staff job, maintenance). Cosmetic, saved with the club.</summary>
    public sealed class ClubKits
    {
        public static readonly string[] PatternNames =
            { "Plain", "Stripes", "Hoops", "Sash", "Halves", "Chevron", "Side panels", "Yoke", "Pinstripes" };

        public static readonly string[] RoleNames =
            { "Squad", "Coaches", "Reception", "Cleaners", "Café staff", "Physio", "Maintenance" };

        public const int Roles = 7;
        const int White = 7;

        /// <summary>The look before club kits: squad blue, coaches red, the CHAR-008 job colours, maintenance orange.</summary>
        public static KitDesign DefaultFor(KitRole role)
        {
            switch (role)
            {
                case KitRole.Squad: return new KitDesign(0, White);
                case KitRole.Coach: return new KitDesign(1, White);
                case KitRole.Reception: return new KitDesign(3, White);
                case KitRole.Cleaner: return new KitDesign(4, White);
                case KitRole.Cafe: return new KitDesign(5, White);
                case KitRole.Physio: return new KitDesign(6, White);
                default: return new KitDesign(2, White);
            }
        }

        public static KitRole RoleOf(StaffJob job) => (KitRole)((int)KitRole.Reception + (int)job);

        readonly KitDesign[] _kits = new KitDesign[Roles];

        public ClubKits() { Reset(); }

        public event Action Changed;

        public KitDesign this[KitRole role] => _kits[(int)role];

        public void Set(KitRole role, KitDesign kit)
        {
            if (_kits[(int)role].Equals(kit)) return;
            _kits[(int)role] = kit;
            Changed?.Invoke();
        }

        /// <summary>Puts every role back to the default look.</summary>
        public void ResetAll()
        {
            Reset();
            Changed?.Invoke();
        }

        void Reset() { for (int i = 0; i < Roles; i++) _kits[i] = DefaultFor((KitRole)i); }

        internal void Save(List<KitSaveData> into)
        {
            into.Clear();
            for (int i = 0; i < Roles; i++)
            {
                var k = _kits[i];
                into.Add(new KitSaveData { role = i, main = k.Main, second = k.Second, design = k.Design, pattern = k.Pattern });
            }
        }

        /// <summary>Older saves have no kits: every role keeps its default look.</summary>
        internal void Restore(List<KitSaveData> from)
        {
            Reset();
            if (from != null)
                foreach (var d in from)
                    if (d != null && d.role >= 0 && d.role < Roles) _kits[d.role] = new KitDesign(d.main, d.second, d.design, d.pattern);
            Changed?.Invoke();
        }
    }

    [Serializable]
    public class KitSaveData
    {
        public int role, main, second, design = 1, pattern;
    }
}
