using UnityEngine;

namespace Trainoro
{
    /// <summary>CITY-001: the colours of the shared "City" material, in the order of its 8 × 8 picture
    /// (made by <c>ArtSource/Concepts/FutureCity/scripts/gamekit.py</c>, PALETTE: keep both lists the same).</summary>
    public enum CityColour
    {
        White, Shell, Grey, Light, Charcoal, Beige, Sand, Wood,
        Orange, Blue, Teal, Navy, Metal, Dark, Rubber, Glass,
        Sky, Gold, Glow, GlowOrange, GlowTeal, Red, Soil, Green,
        Chrome, DarkWood, Mint, Peach,
    }

    public static class CityLook
    {
        const int Cells = 8;

        /// <summary>The middle of a colour's cell: a whole face gets this one UV, so every plain colour is one draw call.</summary>
        public static Vector2 UV(CityColour c) => new Vector2(((int)c % Cells + 0.5f) / Cells, 1f - ((int)c / Cells + 0.5f) / Cells);
    }
}
