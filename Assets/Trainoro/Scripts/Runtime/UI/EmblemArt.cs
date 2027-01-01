using System.Collections.Generic;
using System.Threading.Tasks;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// CLUB-LOGO: draws a <see cref="ClubEmblemDesign"/> into one texture: the logo (transparent round it), a hanging flag
    /// (2:3), a flag for a pole (3:2) and three plain colour spots. Computed once per design from the distance-field sheet
    /// <c>Resources/Decor/Emblems</c> (ArtSource/ClubItems/emblems), so edges stay sharp and nothing is drawn per frame.
    /// </summary>
    public static class EmblemArt
    {
        // Layout in 1/512 of the texture, from the bottom left.
        public static readonly Rect LogoUV = new Rect(0.012f, 0.012f, 0.476f, 0.476f); // a little inside: the flag beside it showed as a thin line in small pictures
        public static readonly Rect HangingUV = new Rect(0.5f, 0f, 0.5f, 0.75f);
        public static readonly Rect PoleUV = new Rect(0f, 0.5f, 0.5f, 170f / 512f);
        /// <summary>The middle of the plain spots: main, second and ink colour.</summary>
        public static readonly Vector2[] Spots = { new Vector2(1f / 16f, 15f / 16f), new Vector2(3f / 16f, 15f / 16f), new Vector2(5f / 16f, 15f / 16f) };

        const int Cells = 8, Cell = 128, Sheet = Cells * Cell, SymbolCell = 8, LetterCell = 20;
        const float FieldRange = 2f * 16f / Cell; // ±16 px of a 128 px cell
        /// <summary>Letter widths as parts of a cell (printed by make_emblems.py).</summary>
        static readonly float[] Widths =
        {
            0.51f, 0.497f, 0.471f, 0.547f, 0.414f, 0.406f, 0.535f, 0.566f, 0.288f, 0.245f, 0.491f, 0.418f, 0.697f, 0.601f, 0.588f, 0.464f, 0.588f, 0.488f, 0.407f, 0.428f,
            0.559f, 0.481f, 0.715f, 0.493f, 0.461f, 0.428f, 0.423f, 0.423f, 0.423f, 0.423f, 0.423f, 0.423f, 0.423f, 0.423f, 0.423f, 0.423f, 0.51f, 0.588f, 0.559f,
        };

        static byte[] _field;
        static readonly Dictionary<(ClubEmblemDesign, bool), Texture2D> _made = new Dictionary<(ClubEmblemDesign, bool), Texture2D>();

        /// <summary>The shared picture of a design (don't destroy it). <paramref name="small"/>: a quarter of the size and without the flags, for lists and shirts.</summary>
        public static Texture2D Get(ClubEmblemDesign d, bool small = false)
        {
            if (_made.TryGetValue((d, small), out var t) && t != null) return t;
            t = New(small ? 256 : 512);
            Draw(d, t);
            return _made[(d, small)] = t;
        }

        public static Texture2D New(int size) => new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "ClubEmblem", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };

        /// <summary>Draws into <paramref name="t"/> (from <see cref="New"/>), for the designer's preview.</summary>
        public static void Draw(ClubEmblemDesign d, Texture2D t)
        {
            if (!Load()) return;
            t.SetPixels32(Paint(d, t.width));
            t.Apply(true, false);
        }

        static readonly Dictionary<ClubEmblemDesign, Task<Color32[]>> _painting = new Dictionary<ClubEmblemDesign, Task<Color32[]>>();
        static int _finishedFrame = -1;

        /// <summary>KI-225: the small picture of a design, or null while another processor core still draws it: ask again next frame.
        /// Seven logos in one frame stopped the League page for 0.4 s on the phone. At most two are drawn at a time, one is finished per frame.</summary>
        public static Texture2D TryGet(ClubEmblemDesign d)
        {
            if (_made.TryGetValue((d, true), out var t) && t != null) { _painting.Remove(d); return t; }
            if (!_painting.TryGetValue(d, out var job))
            {
                int busy = 0;
                foreach (var p in _painting.Values) if (!p.IsCompleted) busy++;
                if (busy < 2 && Load()) _painting[d] = Task.Run(() => Paint(d, 256)); // Load reads the sheet: main thread only
                return null;
            }
            if (!job.IsCompleted || _finishedFrame == Time.frameCount) return null;
            _painting.Remove(d);
            if (job.IsFaulted) { Debug.LogException(job.Exception); return Get(d, true); }
            _finishedFrame = Time.frameCount;
            t = New(256);
            t.SetPixels32(job.Result);
            t.Apply(true, false);
            return _made[(d, true)] = t;
        }

        /// <summary>The pixels of a picture of n × n. Touches nothing of Unity's, so it can run on any thread; needs <see cref="Load"/> before.</summary>
        static Color32[] Paint(ClubEmblemDesign d, int n)
        {
            var px = new Color32[n * n];
            Color main = Col(d.Main), second = Col(d.Second), ink = Col(d.Ink);
            for (int i = 0; i < px.Length; i++) px[i] = main;
            var l = new Letters(d.Letters, d.Symbol > 0, d.Shape <= 1 ? 0.41f : d.Shape == 5 ? 0.46f : 0.48f);

            int h = n / 2; // logo
            for (int y = 0; y < h; y++)
                for (int x = 0; x < h; x++)
                {
                    var c = Logo(d, l, (x + 0.5f) / h, (y + 0.5f) / h, 1f / h, main, second, ink);
                    px[y * n + x] = c.a <= 0f ? new Color(ink.r, ink.g, ink.b, 0f) : c;
                }
            if (n >= 512) // the small picture is for lists and shirts: logo only
            {
                Flag(d, l, px, n, n / 2, 0, n / 2, n * 3 / 4, main, second, ink, true);
                Flag(d, l, px, n, 0, n / 2, n / 2, n * 170 / 512, main, second, ink, false);
            }
            int s = n / 8;
            for (int y = n - s; y < n; y++)
                for (int x = 0; x < 3 * s; x++) px[y * n + x] = x < s ? main : x < 2 * s ? second : ink;
            return px;
        }

        /// <summary>A small logo for a page with many: shows nothing until it is drawn, and the page doesn't wait for it.</summary>
        public static UnityEngine.UI.RawImage LogoSoon(Transform parent, string name, ClubEmblemDesign d)
        {
            var p = UIKit.NewRect(name, parent).gameObject.AddComponent<UnityEngine.UI.RawImage>();
            p.raycastTarget = false;
            p.uvRect = LogoUV;
            p.texture = TryGet(d);
            if (p.texture == null) { p.color = Color.clear; var v = p.gameObject.AddComponent<EmblemView>(); v.image = p; v.design = d; }
            return p;
        }

        /// <summary>A logo picture for a window.</summary>
        public static UnityEngine.UI.RawImage Logo(Transform parent, string name, ClubEmblemDesign d, bool small = true)
        {
            var p = UIKit.NewRect(name, parent).gameObject.AddComponent<UnityEngine.UI.RawImage>();
            p.raycastTarget = false;
            p.uvRect = LogoUV;
            p.texture = Get(d, small);
            return p;
        }

        static Color Col(int i) { var c = KitPalette.Colours[KitPalette.Clamp(i)]; return new Color(c.r, c.g, c.b, 1f); }

        static bool Load()
        {
            if (_field != null) return true;
            var sheet = Resources.Load<Texture2D>("Decor/Emblems");
            if (sheet == null || !sheet.isReadable) { Debug.LogError("[Trainoro] Resources/Decor/Emblems is missing or not readable: no club logos."); return false; }
            var p = sheet.GetPixels32();
            _field = new byte[p.Length];
            for (int i = 0; i < p.Length; i++) _field[i] = p[i].r;
            Resources.UnloadAsset(sheet);
            return true;
        }

        /// <summary>Distance to the edge of a sheet cell's drawing, in cell sizes; inside is positive. (u, v) from the cell's bottom left.</summary>
        static float Field(int cell, float u, float v)
        {
            float fx = Mathf.Clamp(u * Cell - 0.5f, 0f, Cell - 1.001f), fy = Mathf.Clamp(v * Cell - 0.5f, 0f, Cell - 1.001f);
            int x = (int)fx, y = (int)fy;
            fx -= x; fy -= y;
            int i = (Cells - 1 - cell / Cells) * Cell * Sheet + y * Sheet + (cell % Cells) * Cell + x;
            float a = _field[i] + (_field[i + 1] - _field[i]) * fx, b = _field[i + Sheet] + (_field[i + Sheet + 1] - _field[i + Sheet]) * fx;
            return ((a + (b - a) * fy) / 255f - 0.5f) * FieldRange;
        }

        static float Cover(float distance, float pixel) => Mathf.Clamp01(distance / pixel + 0.5f);

        /// <summary>Where the letters stand in the logo.</summary>
        readonly struct Letters
        {
            readonly int[] _cell; readonly float[] _left;
            readonly float _size, _bottom;
            public readonly bool Any;

            public Letters(string text, bool underSymbol, float room)
            {
                Any = text.Length > 0;
                _cell = new int[text.Length]; _left = new float[text.Length];
                float width = 0f;
                for (int i = 0; i < text.Length; i++) { _cell[i] = ClubEmblemDesign.Alphabet.IndexOf(text[i]); width += Widths[_cell[i]]; }
                _size = Any ? Mathf.Min((underSymbol ? room : 0.56f) / width, underSymbol ? 0.38f : 0.80f) : 1f;
                float cap = 0.53f * _size; // height of a capital
                _bottom = (underSymbol ? 0.335f : 0.51f) - cap / 2f - 0.18f * _size;
                float x = 0.5f - width * _size / 2f;
                for (int i = 0; i < text.Length; i++) { float w = Widths[_cell[i]] * _size; _left[i] = x + w / 2f - _size / 2f; x += w; }
            }

            public float At(float u, float v)
            {
                float best = -1f, y = (v - _bottom) / _size;
                if (y <= 0f || y >= 1f) return best;
                for (int i = 0; i < _cell.Length; i++)
                {
                    float x = (u - _left[i]) / _size;
                    if (x > 0f && x < 1f) best = Mathf.Max(best, Field(LetterCell + _cell[i], x, y) * _size);
                }
                return best;
            }
        }

        static Color Logo(ClubEmblemDesign d, Letters l, float u, float v, float pixel, Color main, Color second, Color ink)
        {
            float edge = Field(d.Shape, u, v);
            float a = Cover(edge + 0.028f, pixel);           // a thin ring in the ink colour, so the logo stands out on every flag
            if (a <= 0f) return Color.clear;
            var c = Color.Lerp(ink, second, Cover(edge, pixel));
            c = Color.Lerp(c, main, Cover(edge - 0.045f, pixel));
            float lift = d.Shape == 5 ? 0.05f : d.Shape <= 1 ? 0.02f : 0f; // the pennant has a notch below, shields are narrow there
            float mark = l.Any ? l.At(u, v - lift) : -1f;
            if (d.Symbol > 0)
            {
                float size = l.Any ? 0.40f : 0.58f, cy = (l.Any ? 0.625f : 0.51f) + lift * (l.Any ? 0.4f : 1f);
                float x = (u - 0.5f) / size + 0.5f, y = (v - cy) / size + 0.5f;
                if (x > 0f && x < 1f && y > 0f && y < 1f) mark = Mathf.Max(mark, Field(SymbolCell + d.Symbol - 1, x, y) * size);
            }
            c = Color.Lerp(c, ink, Cover(mark, pixel));
            c.a = a;
            return c;
        }

        static void Flag(ClubEmblemDesign d, Letters l, Color32[] px, int n, int x0, int y0, int w, int h, Color main, Color second, Color ink, bool hanging)
        {
            float pixel = 1f / Mathf.Min(w, h);
            float logo = hanging ? 0.80f * w : 0.80f * h; // pixels
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
                    var c = Color.Lerp(main, second, Pattern(d.Pattern, u, v, w * pixel, h * pixel, pixel));
                    float lu = (x + 0.5f - w / 2f) / logo + 0.5f, lv = (y + 0.5f - h / 2f) / logo + 0.5f;
                    if (lu > 0f && lu < 1f && lv > 0f && lv < 1f)
                    {
                        var o = Logo(d, l, lu, lv, 1f / logo, main, second, ink);
                        c = Color.Lerp(c, new Color(o.r, o.g, o.b, 1f), o.a);
                    }
                    // Soft folds of the cloth: down a hanging flag, across one on a pole.
                    float f = hanging ? 0.95f + 0.05f * Mathf.Sin(u * 17f + 0.7f * Mathf.Sin(v * 3f)) : 0.94f + 0.06f * Mathf.Sin(u * 13f + v * 2.2f);
                    px[(y0 + y) * n + x0 + x] = new Color(c.r * f, c.g * f, c.b * f, 1f);
                }
        }

        /// <summary>How much of the second colour a flag shows here (0–1).</summary>
        static float Pattern(int p, float u, float v, float w, float h, float pixel)
        {
            float x = u * w, y = v * h;
            switch (p)
            {
                case 1: return Cover(Mathf.Abs(y - h / 2f) - h / 6f, pixel) ; // outer stripes
                case 2: return Cover(Mathf.Abs(x - w / 2f) - w / 6f, pixel);
                case 3: return Cover((u - v) * w * h / Mathf.Sqrt(w * w + h * h), pixel);
                case 4: return Cover(0.09f - Mathf.Min(Mathf.Abs(x - w / 2f), Mathf.Abs(y - h / 2f)), pixel);
                case 5: { float q = Mathf.Min(Mathf.Abs(x - w / 2f), Mathf.Abs(y - h / 2f)); return Cover((u > 0.5f) == (v > 0.5f) ? q : -q, pixel); }
                default: return Cover(0.05f - Mathf.Min(Mathf.Min(x, w - x), Mathf.Min(y, h - y)), pixel); // a hem round one colour
            }
        }
    }

    /// <summary>Shows a logo as soon as it has been drawn.</summary>
    public sealed class EmblemView : MonoBehaviour
    {
        internal UnityEngine.UI.RawImage image; internal ClubEmblemDesign design;
        void Update()
        {
            var t = EmblemArt.TryGet(design);
            if (t == null) return;
            image.texture = t; image.color = Color.white;
            Destroy(this);
        }
    }
}
