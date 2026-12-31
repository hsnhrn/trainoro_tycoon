using System;
using System.Text;

namespace Trainoro.Simulation
{
    /// <summary>CLUB-LOGO: one club's logo and flag: shape, symbol, letters, flag pattern and three <see cref="KitPalette"/> colours.</summary>
    public readonly struct ClubEmblemDesign : IEquatable<ClubEmblemDesign>
    {
        public static readonly string[] ShapeNames = { "Shield", "Crest", "Round", "Hexagon", "Square", "Pennant" };
        /// <summary>The first one is "none": then the letters stand alone.</summary>
        public static readonly string[] SymbolNames =
            { "No symbol", "Crossed rackets", "Racket and ball", "Flying ball", "Star", "Crown", "Lion", "Eagle", "Lightning", "Flame", "Cup", "Mountains", "Laurel wreath" };
        public static readonly string[] PatternNames = { "One colour", "Three stripes", "Three columns", "Diagonal", "Cross", "Quarters" };

        /// <summary>The letters a logo can show, in the order of the picture sheet.</summary>
        public const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789ÄÖÜ";
        public const int MaxLetters = 3;

        public readonly int Shape, Symbol, Pattern, Main, Second, Ink;
        readonly string _letters;
        public string Letters => _letters ?? "";

        public ClubEmblemDesign(int shape, int symbol, string letters, int pattern, int main, int second, int ink)
        {
            Shape = shape < 0 || shape >= ShapeNames.Length ? 0 : shape;
            _letters = CleanLetters(letters);
            Symbol = symbol < 0 || symbol >= SymbolNames.Length ? 1 : symbol;
            if (Symbol == 0 && _letters.Length == 0) Symbol = 1; // never an empty logo
            Pattern = pattern < 0 || pattern >= PatternNames.Length ? 0 : pattern;
            Main = KitPalette.Clamp(main); Second = KitPalette.Clamp(second); Ink = KitPalette.Clamp(ink);
        }

        public ClubEmblemDesign WithShape(int i) => new ClubEmblemDesign(i, Symbol, Letters, Pattern, Main, Second, Ink);
        public ClubEmblemDesign WithSymbol(int i) => new ClubEmblemDesign(Shape, i, Letters, Pattern, Main, Second, Ink);
        public ClubEmblemDesign WithLetters(string s) => new ClubEmblemDesign(Shape, Symbol, s, Pattern, Main, Second, Ink);
        public ClubEmblemDesign WithPattern(int i) => new ClubEmblemDesign(Shape, Symbol, Letters, i, Main, Second, Ink);
        public ClubEmblemDesign WithMain(int i) => new ClubEmblemDesign(Shape, Symbol, Letters, Pattern, i, Second, Ink);
        public ClubEmblemDesign WithSecond(int i) => new ClubEmblemDesign(Shape, Symbol, Letters, Pattern, Main, i, Ink);
        public ClubEmblemDesign WithInk(int i) => new ClubEmblemDesign(Shape, Symbol, Letters, Pattern, Main, Second, i);

        /// <summary>Capitals and digits the sheet has, at most three; everything else is left out.</summary>
        public static string CleanLetters(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            var sb = new StringBuilder(MaxLetters);
            foreach (char ch in raw.ToUpperInvariant())
                if (sb.Length < MaxLetters && Alphabet.IndexOf(ch) >= 0) sb.Append(ch);
            return sb.ToString();
        }

        /// <summary>First letter of each word ("SV Willow Green" → SWG).</summary>
        public static string Initials(string name)
        {
            var sb = new StringBuilder();
            foreach (var w in (name ?? "").Split(new[] { ' ', '-', '.', '/' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string c = CleanLetters(w);
                if (c.Length > 0) sb.Append(c[0]);
            }
            return CleanLetters(sb.ToString());
        }

        static float Light(int colour) { var c = KitPalette.Colours[KitPalette.Clamp(colour)]; return 0.3f * c.r + 0.59f * c.g + 0.11f * c.b; }
        /// <summary>White on dark colours, navy on light ones.</summary>
        public static int InkOn(int main) => Light(main) > 0.62f ? 9 : 7;

        /// <summary>The logo of a club that has not designed one: its initials in its kit colours.</summary>
        public static ClubEmblemDesign Default(string name, int main, int second)
        {
            if (second == main) second = main == 9 ? 7 : 9;
            return new ClubEmblemDesign(0, 1, Initials(name), 3, main, second, InkOn(main));
        }

        /// <summary>A computer club's logo: always the same for the same <paramref name="id"/>, so nothing is saved.</summary>
        public static ClubEmblemDesign For(string id, string name, int main)
        {
            uint h = 2166136261u;
            foreach (char ch in id ?? "") h = (h ^ ch) * 16777619u;
            var rng = new SimRandom(h);
            for (int i = 0; i < 4; i++) rng.NextUInt();
            return Random(rng, Initials(name), KitPalette.Clamp(main));
        }

        /// <summary>A random design that can be read: the ink always stands out from the main colour.</summary>
        public static ClubEmblemDesign Random(SimRandom rng, string letters, int main = -1)
        {
            if (main < 0) main = rng.Range(0, KitPalette.Count);
            int second = rng.Range(0, KitPalette.Count);
            for (int i = 0; i < KitPalette.Count && Math.Abs(Light(second) - Light(main)) < 0.2f; i++) second = (second + 1) % KitPalette.Count;
            return new ClubEmblemDesign(rng.Range(0, ShapeNames.Length), rng.Range(1, SymbolNames.Length), letters, rng.Range(0, PatternNames.Length), main, second, InkOn(main));
        }

        public bool Equals(ClubEmblemDesign o) => o.Shape == Shape && o.Symbol == Symbol && o.Pattern == Pattern && o.Main == Main && o.Second == Second && o.Ink == Ink && o.Letters == Letters;
        public override bool Equals(object obj) => obj is ClubEmblemDesign e && Equals(e);
        public override int GetHashCode()
        {
            int h = (((((Shape * 31 + Symbol) * 31 + Pattern) * 31 + Main) * 31 + Second) * 31 + Ink) * 31;
            foreach (char c in Letters) h = h * 31 + c;
            return h;
        }
        public override string ToString() => $"{ShapeNames[Shape]}, {SymbolNames[Symbol]}, '{Letters}', {PatternNames[Pattern]}, {KitPalette.Name(Main)} / {KitPalette.Name(Second)} / {KitPalette.Name(Ink)}";
    }

    /// <summary>CLUB-LOGO: the player's logo. Until one is designed it follows the club's name and squad kit.</summary>
    public sealed class ClubEmblem
    {
        readonly Club _club;
        ClubEmblemDesign? _own;

        internal ClubEmblem(Club club) => _club = club;

        public event Action Changed;
        public bool IsOwn => _own.HasValue;

        public ClubEmblemDesign Design
        {
            get
            {
                if (_own.HasValue) return _own.Value;
                var kit = _club.Kits[KitRole.Squad];
                return ClubEmblemDesign.Default(_club.Name, kit.Main, kit.Second);
            }
        }

        public void Set(ClubEmblemDesign design)
        {
            if (_own.HasValue && _own.Value.Equals(design)) return;
            _own = design;
            Changed?.Invoke();
        }

        internal EmblemSaveData Save()
        {
            var e = Design;
            return new EmblemSaveData { own = IsOwn, shape = e.Shape, symbol = e.Symbol, letters = e.Letters, pattern = e.Pattern, main = e.Main, second = e.Second, ink = e.Ink };
        }

        /// <summary>Older saves have no logo: the default one shows.</summary>
        internal void Restore(EmblemSaveData d)
        {
            _own = d != null && d.own ? new ClubEmblemDesign(d.shape, d.symbol, d.letters, d.pattern, d.main, d.second, d.ink) : (ClubEmblemDesign?)null;
            Changed?.Invoke();
        }
    }

    [Serializable]
    public class EmblemSaveData
    {
        /// <summary>False: not designed yet (also in older saves), the rest is ignored.</summary>
        public bool own;
        public int shape, symbol, pattern, main, second, ink;
        public string letters;
    }
}
