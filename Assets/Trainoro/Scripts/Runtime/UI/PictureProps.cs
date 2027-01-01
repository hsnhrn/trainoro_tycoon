using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    /// <summary>UI-021: the things in the club pictures (cup, key, arrows, cake …), built from a few round and flat shapes. <see cref="Release"/> removes meshes and materials.</summary>
    internal sealed class PictureProps
    {
        static readonly Color Gold = new Color(1f, 0.72f, 0.22f), Orange = new Color(1f, 0.45f, 0.08f), Dark = new Color(0.06f, 0.07f, 0.10f), White = new Color(0.94f, 0.94f, 0.95f),
            Blue = new Color(0.10f, 0.38f, 0.95f), Red = new Color(0.90f, 0.12f, 0.12f), Carton = new Color(0.66f, 0.46f, 0.26f);

        readonly Transform _root;
        readonly List<Object> _made = new List<Object>();
        readonly Dictionary<(Color, bool), Material> _colours = new Dictionary<(Color, bool), Material>();
        List<Vector3> _v; List<int> _t; Transform _at;

        internal PictureProps(Transform root) { _root = root; }

        internal void Release() { foreach (var o in _made) if (o != null) Object.Destroy(o); _made.Clear(); _colours.Clear(); }

        // ---------------------------------------------------------------- Shapes

        Transform Group(string name, Vector3 at, float turn = 0f, float size = 1f, Transform parent = null)
        {
            _at = new GameObject(name).transform;
            _at.SetParent(parent != null ? parent : _root, false);
            _at.localPosition = at; _at.localRotation = Quaternion.Euler(0f, turn, 0f); _at.localScale = Vector3.one * size;
            return _at;
        }

        void Begin() { _v = new List<Vector3>(); _t = new List<int>(); }

        Transform End(Color colour, bool metal = false, Material own = null, Vector2[] uv = null)
        {
            if (own == null && !_colours.TryGetValue((colour, metal), out own))
            {
                var template = Resources.Load<Material>("TrophyCup");
                own = template != null ? new Material(template) : SponsorVisibility.NewUnlit("PictureProp");
                own.name = "PictureProp"; own.color = colour;
                own.SetFloat("_Metallic", metal ? 0.75f : 0f); own.SetFloat("_Smoothness", metal ? 0.62f : 0.45f);
                _made.Add(own); _colours[(colour, metal)] = own;
            }
            var mesh = new Mesh { name = "PictureProp" };
            mesh.SetVertices(_v); mesh.SetTriangles(_t, 0);
            if (uv != null) mesh.SetUVs(0, uv);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            _made.Add(mesh);
            var go = new GameObject("Part");
            go.transform.SetParent(_at, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = own; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return go.transform;
        }

        /// <summary>A profile (radius, height) turned round an axis.</summary>
        void Lathe(Vector3 foot, Vector3 axis, int sides, params (float r, float y)[] profile)
        {
            int start = _v.Count; var q = Quaternion.FromToRotation(Vector3.up, axis);
            foreach (var (r, y) in profile)
                for (int s = 0; s < sides; s++) { float a = s * Mathf.PI * 2f / sides; _v.Add(foot + q * new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r)); }
            for (int p = 0; p + 1 < profile.Length; p++)
                for (int s = 0; s < sides; s++)
                {
                    int a = start + p * sides + s, b = start + p * sides + (s + 1) % sides;
                    _t.AddRange(new[] { a, a + sides, b, b, a + sides, b + sides });
                }
        }

        void Rod(Vector3 a, Vector3 b, float r) => Lathe(a, b - a, 12, (0f, 0f), (r, 0f), (r, (b - a).magnitude), (0f, (b - a).magnitude));

        void Ball(Vector3 c, float r, float tall = 1f)
        {
            var p = new (float, float)[13];
            for (int i = 0; i < 13; i++) { float a = Mathf.PI * i / 12f; p[i] = (Mathf.Sin(a) * r, -Mathf.Cos(a) * r * tall); }
            Lathe(c, Vector3.up, 20, p);
        }

        /// <summary>A ring seen from the front.</summary>
        void Ring(Vector3 c, float big, float thin)
        {
            const int n = 32, m = 10; int start = _v.Count;
            for (int i = 0; i < n; i++)
                for (int k = 0; k < m; k++)
                {
                    float a = i * Mathf.PI * 2f / n, b = k * Mathf.PI * 2f / m, r = big + thin * Mathf.Cos(b);
                    _v.Add(c + new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, thin * Mathf.Sin(b)));
                }
            for (int i = 0; i < n; i++)
                for (int k = 0; k < m; k++)
                {
                    int a = start + i * m + k, b = start + (i + 1) % n * m + k, c2 = start + i * m + (k + 1) % m, d = start + (i + 1) % n * m + (k + 1) % m;
                    _t.AddRange(new[] { a, b, c2, c2, b, d });
                }
        }

        void Box(Vector3 c, Vector3 size) => TrophyShelf.Box(_v, _t, c, size);

        /// <summary>A flat outline (clockwise from the front, +z) with a thickness and a slanted edge.</summary>
        void Slab(Vector2[] p, float thick)
        {
            int n = p.Length; float h = thick * 0.5f, edge = thick * 0.28f;
            var inner = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                Vector2 a = (p[i] - p[(i + n - 1) % n]).normalized, b = (p[(i + 1) % n] - p[i]).normalized;
                Vector2 na = new Vector2(a.y, -a.x), nb = new Vector2(b.y, -b.x), m = (na + nb).normalized;
                inner[i] = p[i] + m * (edge / Mathf.Max(0.45f, Vector2.Dot(m, na)));
            }
            int f = _v.Count;
            foreach (var q in inner) _v.Add(new Vector3(-q.x, q.y, h)); // the viewer's right is −x
            foreach (int i in Triangles(inner)) _t.Add(f + i);
            void Band(Vector2[] u, float zu, Vector2[] w, float zw)
            {
                for (int i = 0; i < n; i++)
                {
                    int k = (i + 1) % n, s = _v.Count;
                    _v.Add(new Vector3(-u[i].x, u[i].y, zu)); _v.Add(new Vector3(-u[k].x, u[k].y, zu)); _v.Add(new Vector3(-w[k].x, w[k].y, zw)); _v.Add(new Vector3(-w[i].x, w[i].y, zw));
                    _t.AddRange(new[] { s, s + 2, s + 1, s, s + 3, s + 2 });
                }
            }
            Band(inner, h, p, h - edge); Band(p, h - edge, p, -h);
        }

        /// <summary>Cuts a simple outline (clockwise) into triangles, clockwise as well.</summary>
        internal static List<int> Triangles(Vector2[] p)
        {
            var left = new List<int>(); for (int i = 0; i < p.Length; i++) left.Add(i);
            var t = new List<int>();
            float Cross(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
            for (int guard = 0; left.Count > 2 && guard < 1000; guard++)
            {
                bool cut = false;
                for (int i = 0; i < left.Count && !cut; i++)
                {
                    int a = left[(i + left.Count - 1) % left.Count], b = left[i], c = left[(i + 1) % left.Count];
                    if (Cross(p[a], p[b], p[c]) >= 0f) continue; // a corner that points inwards
                    bool free = true;
                    foreach (int o in left)
                        if (o != a && o != b && o != c && Cross(p[a], p[b], p[o]) <= 0f && Cross(p[b], p[c], p[o]) <= 0f && Cross(p[c], p[a], p[o]) <= 0f) { free = false; break; }
                    if (!free) continue;
                    t.Add(a); t.Add(b); t.Add(c);
                    left.RemoveAt(i); cut = true;
                }
                if (!cut) break;
            }
            return t;
        }

        static Vector2[] StarShape(float r)
        {
            var p = new Vector2[10];
            for (int i = 0; i < 10; i++) { float a = Mathf.PI * i / 5f, d = i % 2 == 0 ? r : r * 0.5f; p[i] = new Vector2(Mathf.Sin(a) * d, Mathf.Cos(a) * d); }
            return p;
        }

        static readonly Vector2[] ArrowShape = { new Vector2(0f, 0.52f), new Vector2(0.36f, 0.05f), new Vector2(0.16f, 0.05f), new Vector2(0.16f, -0.5f), new Vector2(-0.16f, -0.5f), new Vector2(-0.16f, 0.05f), new Vector2(-0.36f, 0.05f) };
        static readonly Vector2[] BoltShape = { new Vector2(0.02f, 0.30f), new Vector2(0.09f, 0.30f), new Vector2(0.01f, 0.07f), new Vector2(0.13f, 0.07f), new Vector2(-0.06f, -0.32f), new Vector2(-0.01f, -0.04f), new Vector2(-0.13f, -0.04f) };

        static Vector2[] HeartShape(float r)
        {
            var p = new Vector2[32];
            for (int i = 0; i < 32; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / 32f, s = Mathf.Sin(a);
                p[i] = new Vector2(16f * s * s * s, 13f * Mathf.Cos(a) - 5f * Mathf.Cos(2f * a) - 2f * Mathf.Cos(3f * a) - Mathf.Cos(4f * a)) * (r / 16f);
            }
            return p;
        }

        // ---------------------------------------------------------------- Things

        internal Transform Cup()
        {
            var g = Group("Cup", Vector3.zero, 0f, 0.85f);
            Begin();
            Lathe(Vector3.zero, Vector3.up, 40, (0f, .10f), (.055f, .10f), (.050f, .115f), (.016f, .135f), (.013f, .165f), (.026f, .18f), (.013f, .195f), (.02f, .21f), (.07f, .235f), (.105f, .285f), (.122f, .35f), (.128f, .41f),
                (.136f, .416f), (.134f, .424f), (.122f, .42f), (.114f, .35f), (.09f, .28f), (0f, .25f));
            Ring(new Vector3(-.135f, .335f, 0f), .055f, .009f); Ring(new Vector3(.135f, .335f, 0f), .055f, .009f);
            Lathe(Vector3.zero, Vector3.up, 40, (.0668f, .058f), (.0725f, .058f), (.0715f, .082f), (.0655f, .082f));
            End(Gold, true);
            Begin();
            Lathe(Vector3.zero, Vector3.up, 40, (0f, 0f), (.082f, 0f), (.086f, .006f), (.086f, .03f), (.07f, .04f), (.066f, .09f), (.06f, .10f), (0f, .10f));
            End(Dark);
            Begin(); Slab(StarShape(.045f), .014f);
            End(new Color(1f, 0.88f, 0.55f), true).localPosition = new Vector3(0f, .35f, .124f);
            return g;
        }

        internal Transform Key()
        {
            var g = Group("Key", Vector3.zero, 0f, 1.2f);
            Begin();
            Ring(new Vector3(0f, .36f, 0f), .085f, .02f);
            Lathe(Vector3.zero, Vector3.up, 24, (0f, -.02f), (.018f, -.02f), (.02f, 0f), (.02f, .27f), (.034f, .275f), (.034f, .29f), (.02f, .295f), (0f, .295f));
            Box(new Vector3(-.05f, .02f, 0f), new Vector3(.075f, .032f, .022f)); Box(new Vector3(-.04f, .075f, 0f), new Vector3(.055f, .03f, .022f));
            End(Gold, true);
            return g;
        }

        /// <summary>A white bandage that goes with a forearm.</summary>
        internal void Bandage(Transform forearm)
        {
            if (forearm == null || forearm.childCount == 0) return;
            Vector3 hand = forearm.GetChild(0).localPosition;
            foreach (Transform c in forearm) if (c.localPosition.sqrMagnitude > hand.sqrMagnitude) hand = c.localPosition;
            _at = new GameObject("Bandage").transform;
            _at.SetParent(forearm, false);
            float k = 1f / Mathf.Max(1e-4f, forearm.lossyScale.x);
            _at.localRotation = Quaternion.FromToRotation(Vector3.up, hand.normalized);
            _at.localPosition = hand - hand.normalized * (0.085f * k);
            _at.localScale = Vector3.one * k;
            var p = new (float, float)[13];
            for (int i = 0; i < 13; i++) p[i] = (.036f + .002f * (i % 2) - .0006f * i, i * .0075f);
            Begin(); Lathe(Vector3.zero, Vector3.up, 24, p); End(White);
        }

        /// <summary>What stands round the people; <paramref name="wide"/>: metres from the middle to the edge of the picture behind them.</summary>
        internal void Around(PictureThing what, float wide, ClubEmblemDesign logo)
        {
            switch (what)
            {
                case PictureThing.ArrowsUp: Arrow(new Color(0.55f, 1.6f, 0.45f), true); break;
                case PictureThing.ArrowsDown: Arrow(new Color(1.5f, 0.28f, 0.24f), false); break;
                case PictureThing.Star: Group("Star", new Vector3(0f, 1.62f, -0.9f)); Begin(); Slab(StarShape(.66f), .10f); End(new Color(1.9f, 1.25f, 0.25f)); break;
                case PictureThing.Bolt: Group("Bolt", new Vector3(0f, 1.74f, -0.2f), 0f, 0.9f); Begin(); Slab(BoltShape, .06f); End(new Color(1.7f, 1.2f, 0.25f)); break;
                case PictureThing.Heart: Group("Heart", new Vector3(0f, 1.60f, -0.9f)); Begin(); Slab(HeartShape(.58f), .10f); End(new Color(1.6f, 0.22f, 0.34f)); break;
                case PictureThing.Cake: Cake(); Balloons(wide); break;
                case PictureThing.Press: Microphones(); Cameras(wide, 1.45f); break;
                case PictureThing.Film: Cameras(wide, 1.16f); break;
                case PictureThing.Barrier: Barrier(wide); break;
                case PictureThing.Boxes: Boxes(logo); break;
            }
        }

        /// <summary>One big arrow behind the people.</summary>
        void Arrow(Color c, bool up)
        {
            var g = Group("Arrow", new Vector3(0f, up ? 1.72f : 1.98f, -0.7f), 0f, 1.25f);
            Begin(); Slab(ArrowShape, .10f); End(c);
            if (!up) g.localRotation = Quaternion.Euler(0f, 0f, 180f);
        }

        void Cake()
        {
            Group("Cake", new Vector3(0f, 0.86f, 0.86f), 0f, 1.05f);
            Begin(); Lathe(Vector3.zero, Vector3.up, 40, (0f, 0f), (.13f, 0f), (.20f, .014f), (.197f, .02f), (.12f, .008f), (0f, .008f)); End(White);
            Begin(); Lathe(Vector3.zero, Vector3.up, 40, (0f, .008f), (.155f, .008f), (.16f, .015f), (.16f, .10f), (.152f, .11f), (0f, .11f)); End(Blue);
            Begin(); Lathe(Vector3.zero, Vector3.up, 40, (0f, .11f), (.105f, .11f), (.11f, .117f), (.11f, .18f), (.102f, .19f), (0f, .19f));
            for (int i = 0; i < 24; i++) { float a = Mathf.PI * 2f * i / 24f; Ball(new Vector3(.158f * Mathf.Cos(a), .108f, .158f * Mathf.Sin(a)), .013f); }
            End(new Color(1f, 0.95f, 0.88f));
            Begin(); for (int i = 0; i < 9; i++) Rod(Candle(i, .19f), Candle(i, .255f), .0045f); End(Orange);
            Begin(); for (int i = 0; i < 9; i++) Ball(Candle(i, .272f), .008f, 1.8f); End(new Color(1f, 0.85f, 0.25f));
        }
        static Vector3 Candle(int i, float y) { float a = Mathf.PI * 2f * i / 9f + .3f; return new Vector3(.075f * Mathf.Cos(a), y, .075f * Mathf.Sin(a)); }

        void Balloons(float wide)
        {
            var colours = new[] { Orange, Blue, Red, new Color(1f, 0.78f, 0.12f) };
            var at = new[] { new Vector2(-0.36f, 1.66f), new Vector2(-0.16f, 1.88f), new Vector2(-0.46f, 1.92f) };
            for (int i = 0; i < 6; i++)
            {
                float s = i < 3 ? 1f : -1f; var p = at[i % 3];
                Group("Balloon", new Vector3(s * (Mathf.Min(1.6f, wide) + p.x + 0.16f), p.y, -0.7f));
                Begin(); Ball(Vector3.zero, .125f, 1.18f); End(colours[i % 4]);
                Begin(); Rod(new Vector3(0f, -1.1f, 0f), new Vector3(0f, -.14f, 0f), .0025f); End(White);
            }
        }

        void Microphones()
        {
            Group("Microphones", new Vector3(0f, 1.50f, 0.35f));
            void Mic(Vector3 a, Vector3 b, Color foam)
            {
                var d = (b - a).normalized;
                Begin(); Rod(a, b, .014f); End(Dark);
                Begin(); Ball(b + d * .02f, .036f); End(foam);
                Begin(); Rod(b - d * .055f, b - d * .02f, .024f); End(White);
            }
            Mic(new Vector3(.36f, -.52f, .62f), new Vector3(.10f, -.19f, .34f), Orange);
            Mic(new Vector3(-.08f, -.56f, .66f), new Vector3(-.01f, -.22f, .36f), Red);
            Mic(new Vector3(-.44f, -.50f, .60f), new Vector3(-.12f, -.18f, .34f), Blue);
        }

        void Cameras(float wide, float y)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                // Beside the people, looking at the one in the middle.
                float x = s * Mathf.Min(0.95f, wide * 0.60f);
                Group("FilmCamera", new Vector3(x, y, 0.95f), Mathf.Atan2(-x, -1.1f) * Mathf.Rad2Deg, 0.72f);
                Begin();
                Box(Vector3.zero, new Vector3(.15f, .19f, .34f)); Box(new Vector3(0f, .15f, .02f), new Vector3(.03f, .03f, .22f));
                Box(new Vector3(0f, .115f, -.07f), new Vector3(.03f, .06f, .03f)); Box(new Vector3(0f, .115f, .11f), new Vector3(.03f, .06f, .03f));
                Rod(new Vector3(0f, -.9f, 0f), new Vector3(0f, -.09f, 0f), .018f);
                End(Dark);
                Begin(); Lathe(new Vector3(0f, 0f, .17f), Vector3.forward, 28, (0f, 0f), (.05f, 0f), (.05f, .10f), (.064f, .11f), (.064f, .19f), (.055f, .19f), (.05f, .17f), (0f, .165f)); End(new Color(0.16f, 0.17f, 0.20f));
                Begin(); Box(new Vector3(0f, .05f, .04f), new Vector3(.154f, .02f, .10f)); End(Orange);
                Begin(); Ball(new Vector3(.045f, .06f, -.172f), .012f); End(Red);
                Begin(); Box(new Vector3(0f, .0f, -.173f), new Vector3(.10f, .075f, .006f)); End(new Color(0.35f, 0.65f, 1f));
            }
        }

        /// <summary>The sponsor's court barrier behind the player.</summary>
        void Barrier(float wide)
        {
            var mat = SponsorVisibility.NewUnlit("PictureBarrier");
            if (mat == null) return;
            mat.SetTexture("_BaseMap", Resources.Load<Texture2D>(BarrierPrint.Texture)); mat.SetColor("_BaseColor", new Color(0.92f, 0.92f, 0.92f));
            _made.Add(mat);
            Group("Barrier", new Vector3(-0.60f, 1.06f, -0.75f)); // the whole name beside the player, who stands on the left
            float h = 0.165f, w = h * 4f;
            for (int i = -1; i <= 1; i++)
            {
                float x = i * (2f * w + 0.06f);
                Begin();
                _v.AddRange(new[] { new Vector3(x + w, -h, 0f), new Vector3(x + w, h, 0f), new Vector3(x - w, h, 0f), new Vector3(x - w, -h, 0f) }); // mirrored: the viewer's left is +x
                _t.AddRange(new[] { 0, 1, 2, 0, 2, 3 });
                float v0 = i == 0 ? 0.5f : 0f;
                End(White, false, mat, new[] { new Vector2(0f, v0), new Vector2(0f, v0 + 0.5f), new Vector2(1f, v0 + 0.5f), new Vector2(1f, v0) });
            }
            Begin(); Box(new Vector3(0f, h + 0.02f, -0.01f), new Vector3(6f * w, 0.04f, 0.05f)); End(Dark);
        }

        void Boxes(ClubEmblemDesign logo)
        {
            var print = SponsorVisibility.NewUnlit("PictureBoxLogo");
            if (print != null) { print.SetTexture("_BaseMap", EmblemArt.Get(logo)); _made.Add(print); }
            const float floor = 0.98f;
            void Carton1(float x, float y, float z, float w, float d, float h, float turn)
            {
                Group("Carton", new Vector3(-x, floor + y, z), turn);
                Begin(); Box(new Vector3(0f, h / 2f, 0f), new Vector3(w, h, d)); End(Carton);
                Begin(); Box(new Vector3(0f, h * .9f, 0f), new Vector3(w * .16f, h * .2f + .002f, d + .004f)); End(Orange);
                if (print == null) return;
                float s = h * 0.33f, cy = h * 0.42f, f = d / 2f + 0.003f;
                Begin();
                _v.AddRange(new[] { new Vector3(s, cy - s, f), new Vector3(s, cy + s, f), new Vector3(-s, cy + s, f), new Vector3(-s, cy - s, f) });
                _t.AddRange(new[] { 0, 1, 2, 0, 2, 3 });
                var r = EmblemArt.LogoUV;
                End(White, false, print, new[] { new Vector2(r.xMin, r.yMin), new Vector2(r.xMin, r.yMax), new Vector2(r.xMax, r.yMax), new Vector2(r.xMax, r.yMin) });
            }
            Carton1(-.04f, 0f, .75f, .46f, .36f, .28f, -8f); Carton1(.50f, 0f, .78f, .40f, .34f, .23f, 8f); Carton1(-1.20f, 0f, .5f, .34f, .30f, .24f, -12f);
            Carton1(1.32f, 0f, .4f, .46f, .36f, .32f, 8f); Carton1(1.26f, .32f, .38f, .32f, .28f, .20f, -8f); Carton1(-1.62f, 0f, .3f, .44f, .36f, .30f, 6f);
            Carton1(-2.15f, 0f, .2f, .34f, .30f, .22f, 14f); Carton1(1.90f, 0f, .2f, .40f, .34f, .24f, -10f);
            var cup = Cup(); cup.localPosition = new Vector3(.04f, floor + .28f, .74f); cup.localScale = Vector3.one * .6f;
            foreach (var (x, z, c) in new[] { (-.42f, 1.0f, Orange), (.20f, 1.05f, White), (.84f, 1.0f, Orange), (-.90f, .95f, White) })
            {
                Group("Ball", new Vector3(-x, floor + .03f, z)); Begin(); Ball(Vector3.zero, .03f); End(c);
            }
        }
    }
}
