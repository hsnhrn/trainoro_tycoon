using System;
using UnityEngine;

namespace Trainoro.Simulation
{
    /// <summary>DECOR-001: what makes a hall livelier. The number is the bit in the save.</summary>
    public enum HallExtra { Posters = 0, Flags = 1, Lights = 2, Gallery = 3 }

    /// <summary>DECOR-001 (DR-102): the look of a hall: the floor's colour, posters, flags, brighter light and a fan gallery.</summary>
    public sealed partial class FacilityState
    {
        public static readonly string[] ExtraNames = { "Posters", "Club flags", "Bright lights", "Fan gallery" };
        public static readonly string[] ExtraTexts =
        {
            "Six posters on the side walls", "Three more big flags and strings of flags in your colours", "New lamps: a bright, friendly hall", "Fans sit above the hall and cheer. Home matches: +1 skill",
        };
        static readonly int[] ExtraPrices = { 350, 300, 900, 1800 };
        /// <summary>SHOP-001: the club's step that unlocks each extra, and the floor paint.</summary>
        static readonly int[] ExtraSteps = { 1, 2, 4, 5 };
        public const int PaintStep = 2;
        public static int ExtraStep(HallExtra e) => ExtraSteps[(int)e];
        /// <summary>Points on the happiness targets of members and visitors.</summary>
        static readonly float[] ExtraPoints = { 1f, 1f, 2f, 1f };
        public const float GalleryHomeBonus = 1f;

        public static readonly string[] FloorNames = { "Original", "Blue", "Red", "Green", "Grey", "Orange", "Violet", "Sand" };
        public static readonly Color[] FloorColours =
        {
            Color.white, new Color(0.13f, 0.32f, 0.62f), new Color(0.60f, 0.16f, 0.15f), new Color(0.12f, 0.42f, 0.27f),
            new Color(0.38f, 0.41f, 0.46f), new Color(0.80f, 0.38f, 0.12f), new Color(0.37f, 0.22f, 0.52f), new Color(0.72f, 0.57f, 0.38f),
        };

        int _extras;
        /// <summary>Index into <see cref="FloorColours"/>; 0 = the floor the hall came with.</summary>
        public int FloorColour { get; private set; }
        public bool Has(HallExtra e) => (_extras & (1 << (int)e)) != 0;
        /// <summary>Changes with every change of the look (for the view).</summary>
        public int LookKey => _extras * 16 + FloorColour;

        /// <summary>Larger halls need more of everything: 1 for a medium hall (22 × 14 m).</summary>
        float LookSize => Mathf.Clamp(Layout.Width * Layout.Depth / (44f * 28f), 0.5f, 4f);
        static int Tidy(float price) => Mathf.RoundToInt(price / 10f) * 10;
        public int ExtraPrice(HallExtra e) => Tidy(ExtraPrices[(int)e] * LookSize);
        public int PaintPrice => Tidy(400f * LookSize);
        public float ExtraHappiness(HallExtra e) => ExtraPoints[(int)e];

        public float LookBonus
        {
            get { float sum = 0f; for (int i = 0; i < ExtraPoints.Length; i++) if (Has((HallExtra)i)) sum += ExtraPoints[i]; return sum; }
        }

        public bool TryBuyExtra(HallExtra e, Ledger ledger)
        {
            if (Has(e) || !Unlocked(ExtraStep(e)) || ledger == null || !ledger.TrySpend(ExtraPrice(e), $"{ExtraNames[(int)e]} ({DisplayName})", FinanceCategory.Construction, Id)) return false;
            _extras |= 1 << (int)e;
            Changed?.Invoke();
            return true;
        }

        public bool TryPaintFloor(int colour, Ledger ledger)
        {
            if (colour < 0 || colour >= FloorColours.Length || colour == FloorColour || !Unlocked(PaintStep) || ledger == null) return false;
            if (!ledger.TrySpend(PaintPrice, $"Floor colour ({DisplayName})", FinanceCategory.Construction, Id)) return false;
            FloorColour = colour;
            Changed?.Invoke();
            return true;
        }

        void RestoreLook(FacilitySaveData data)
        {
            _extras = data.extras & ((1 << ExtraPoints.Length) - 1);
            FloorColour = data.floorColour >= 0 && data.floorColour < FloorColours.Length ? data.floorColour : 0;
        }
    }
}
