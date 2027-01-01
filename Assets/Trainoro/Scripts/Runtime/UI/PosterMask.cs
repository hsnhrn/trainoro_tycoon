using UnityEngine;

namespace Trainoro
{
    /// <summary>UI-021: the two wall posters with players, without colours and people (Resources/Decor/ClubPosters, two cells beside each
    /// other; made by ArtSource/ClubItems/posters): red = second club colour, green = light lettering and lines, blue = dark plates.</summary>
    public static class PosterMask
    {
        public const int Width = 384, Height = 576;
        static readonly Color Ink = new Color(0.055f, 0.070f, 0.149f), Cream = new Color(0.965f, 0.941f, 0.886f);

        /// <summary>The poster (0: SMASH, 1: TEAM) in these colours; the caller destroys it.</summary>
        public static Texture2D Colour(int which, Color main, Color second)
        {
            var t = new Texture2D(Width, Height, TextureFormat.RGBA32, false) { name = "PosterSheet", wrapMode = TextureWrapMode.Clamp };
            var mask = Resources.Load<Texture2D>("Decor/ClubPosters");
            if (mask == null) return t;
            var m = mask.GetPixels32(); var px = new Color32[Width * Height];
            Color line = Lines(main);
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    var k = m[y * mask.width + which * Width + x];
                    var c = Color.Lerp(Color.Lerp(main, second, k.r / 255f), Ink, k.b / 255f);
                    // SMASH stands on the main colour, everything else on a dark plate or at the edge.
                    bool onMain = which == 0 && y > Height * 0.35f && x > 8 && x < Width - 8 && y < Height - 8;
                    px[y * Width + x] = Color.Lerp(c, onMain ? line : Cream, k.g / 255f);
                }
            t.SetPixels32(px); t.Apply(false, true);
            Resources.UnloadAsset(mask);
            return t;
        }

        /// <summary>Lettering you can read on this colour.</summary>
        public static Color Lines(Color on) => 0.299f * on.r + 0.587f * on.g + 0.114f * on.b > 0.55f ? Ink : Cream;
    }
}
