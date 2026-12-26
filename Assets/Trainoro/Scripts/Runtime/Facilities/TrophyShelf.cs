using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// GOAL-002: the club's best twelve trophies on a shelf on the far wall of the hall shown. It hangs above the doors
    /// (2.2 m), so it needs no floor and never stands in a way, and appears with the first trophy. Gold, silver and bronze
    /// cups are one mesh each with one material (at most four draw calls, no shadows).
    /// </summary>
    public sealed class TrophyShelf : MonoBehaviour
    {
        public const int Places = 12;
        const float Width = 4.2f, Height = 2.2f, Depth = 0.32f;
        static readonly Color[] Metals = { new Color(1f, 0.76f, 0.25f), new Color(0.82f, 0.85f, 0.90f), new Color(0.80f, 0.46f, 0.24f) };

        Honours _honours;
        TrainingHallView _hall;
        GameObject _root;
        readonly List<Object> _made = new List<Object>();

        /// <summary>For the first hall, and for every hall shown after it (each site has its own view).</summary>
        public static void Attach(Honours honours, TrainingHallView hall = null)
        {
            if (hall == null) hall = FindFirstObjectByType<TrainingHallView>();
            if (hall == null || honours == null) return;
            var v = hall.GetComponent<TrophyShelf>();
            if (v != null) { v._shown = -1; v.Rebuild(); return; }
            v = hall.gameObject.AddComponent<TrophyShelf>();
            v._honours = honours; v._hall = hall;
            honours.Changed += v.Rebuild;
            hall.Rebound += v.OnRebound;
            v.Rebuild();
        }

        void OnDestroy()
        {
            if (_honours != null) _honours.Changed -= Rebuild;
            if (_hall != null) _hall.Rebound -= OnRebound;
            Clear();
        }

        void OnRebound(FacilityState s) { _shown = -1; Rebuild(); }

        /// <summary>The most important first: Grand Masters, league titles (higher league first), tournaments, then 2nd and 3rd places; newer before older.</summary>
        public static List<Trophy> Best(IReadOnlyList<Trophy> all, int count)
        {
            var l = new List<Trophy>(all);
            l.Sort((a, b) => { int c = Rank(b).CompareTo(Rank(a)); return c != 0 ? c : b.Day.CompareTo(a.Day); });
            if (l.Count > count) l.RemoveRange(count, l.Count - count);
            return l;
        }

        static int Rank(Trophy t) => (t.Kind == TrophyKind.GrandMasters ? 500 : t.Kind == TrophyKind.League1 ? 400 : t.Kind == TrophyKind.Tournament ? 300 : t.Kind == TrophyKind.League2 ? 200 : 100) + t.Division * 10;

        int _shown = -1; // trophies in the club when last built

        void Rebuild()
        {
            int n = GameBootstrap.Visiting ? 0 : _honours.Trophies.Count;
            if (n == _shown || _hall == null) return;
            _shown = n;
            Clear();
            var template = Resources.Load<Material>("TrophyCup");
            if (n == 0 || template == null) return;

            var hall = _hall.transform;
            float halfDepth = _hall.gridSize.y * HallLayout.CellSize / 2f;
            var centre = _hall.gridOrigin + new Vector3(_hall.gridSize.x * HallLayout.CellSize / 2f, 0f, halfDepth);
            _root = new GameObject("TrophyShelf");
            _root.transform.SetParent(hall, false);
            _root.transform.localPosition = centre + new Vector3(0f, Height, halfDepth + 0.45f - Depth / 2f);
            _root.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // looks into the hall

            var parts = new List<Renderer>();
            var wood = new Material(template) { name = "TrophyShelfWood", color = new Color(0.16f, 0.10f, 0.07f) };
            wood.SetFloat("_Metallic", 0f); wood.SetFloat("_Smoothness", 0.35f);
            _made.Add(wood);
            var v = new List<Vector3>(); var t = new List<int>();
            Box(v, t, new Vector3(0f, -0.03f, 0f), new Vector3(Width, 0.06f, Depth));
            Box(v, t, new Vector3(0f, -0.13f, -Depth / 2f + 0.03f), new Vector3(Width, 0.14f, 0.04f));
            parts.Add(Part("Shelf", v, t, wood));

            var best = Best(_honours.Trophies, Places);
            for (int m = 0; m < 3; m++)
            {
                v = new List<Vector3>(); t = new List<int>();
                for (int i = 0; i < best.Count; i++)
                {
                    var k = best[i].Kind;
                    int metal = k == TrophyKind.League2 ? 1 : k == TrophyKind.League3 ? 2 : 0;
                    if (metal != m) continue;
                    // The best in the middle, the others to its left and right.
                    float x = (i % 2 == 0 ? 1 : -1) * ((i + 1) / 2) * (Width - 0.4f) / (Places - 1);
                    float size = k == TrophyKind.GrandMasters ? 0.44f : k == TrophyKind.League1 ? 0.38f : k == TrophyKind.Tournament ? 0.30f : 0.26f;
                    Cup(v, t, new Vector3(x, 0f, 0.02f), size);
                }
                if (v.Count == 0) continue;
                var mat = new Material(template) { name = "Trophy" + m, color = Metals[m] };
                _made.Add(mat);
                parts.Add(Part("Cups" + m, v, t, mat));
            }
            _root.AddComponent<HallWallDetail>().Init(parts.ToArray(), _root.transform.position, -hall.forward);
        }

        Renderer Part(string name, List<Vector3> v, List<int> t, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root.transform, false);
            var mesh = new Mesh { name = name };
            mesh.SetVertices(v); mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            _made.Add(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }

        void Clear()
        {
            if (_root != null) Destroy(_root);
            _root = null;
            foreach (var o in _made) if (o != null) Destroy(o);
            _made.Clear();
        }

        internal static void Box(List<Vector3> v, List<int> t, Vector3 c, Vector3 size)
        {
            var h = size / 2f;
            foreach (var n in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
            {
                var a = new Vector3(n.y, n.z, n.x); var b = Vector3.Cross(n, a);
                int i = v.Count;
                foreach (var (p, q) in new[] { (-1f, -1f), (-1f, 1f), (1f, 1f), (1f, -1f) }) v.Add(c + Vector3.Scale(n + a * p + b * q, h));
                t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
        }

        /// <summary>Radius and height (0–1) from the foot to the rim of the bowl and back inside.</summary>
        static readonly Vector2[] Profile =
        {
            new Vector2(0.26f, 0f), new Vector2(0.26f, 0.16f), new Vector2(0.20f, 0.18f), new Vector2(0.06f, 0.26f), new Vector2(0.05f, 0.40f),
            new Vector2(0.14f, 0.48f), new Vector2(0.25f, 0.62f), new Vector2(0.30f, 0.82f), new Vector2(0.33f, 1f), new Vector2(0.28f, 0.98f), new Vector2(0.08f, 0.60f),
        };

        static void Cup(List<Vector3> v, List<int> t, Vector3 at, float size)
        {
            const int sides = 12;
            int start = v.Count;
            foreach (var p in Profile)
                for (int s = 0; s < sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides;
                    v.Add(at + new Vector3(Mathf.Cos(a) * p.x, p.y, Mathf.Sin(a) * p.x) * size);
                }
            for (int r = 0; r + 1 < Profile.Length; r++)
                for (int s = 0; s < sides; s++)
                {
                    int a = start + r * sides + s, b = start + r * sides + (s + 1) % sides;
                    t.AddRange(new[] { a, a + sides, b, b, a + sides, b + sides });
                }
            foreach (float side in new[] { -1f, 1f }) // two handles
                Box(v, t, at + new Vector3(side * 0.40f, 0.76f, 0f) * size, new Vector3(0.05f, 0.30f, 0.05f) * size);
        }
    }
}
