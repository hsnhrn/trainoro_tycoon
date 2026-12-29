using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Trainoro
{
    /// <summary>
    /// ROOM-001: collects generated quads and copied prop meshes per material, then writes one mesh per material (so a
    /// whole set of rooms costs a handful of draw calls). UVs of generated faces are in metres.
    /// </summary>
    public sealed class RoomMeshes
    {
        sealed class Part
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<int> t = new List<int>();
        }

        readonly Dictionary<Material, Part> _parts = new Dictionary<Material, Part>();
        readonly List<Material> _order = new List<Material>();

        Part For(Material m)
        {
            if (!_parts.TryGetValue(m, out var p)) { _parts[m] = p = new Part(); _order.Add(m); }
            return p;
        }

        public bool IsEmpty => _order.Count == 0;

        // ART-008: a plinth strip at the foot of the façade (one texture band, so it can't tile up the wall).
        Material _plinthOf, _plinth;
        float _plinthTop;

        /// <summary>Vertical faces drawn with <paramref name="facade"/> get <paramref name="plinth"/> below
        /// <paramref name="top"/> (local y, the floor at 0), its V measured up from the ground so the band sits at the foot.</summary>
        public RoomMeshes WithPlinth(Material facade, Material plinth, float top)
        {
            if (facade != null && plinth != null && top > 0f) { _plinthOf = facade; _plinth = plinth; _plinthTop = top; }
            return this;
        }

        Material _wideA, _wideB;
        /// <summary>GFX-001: the first hall's own wall materials count one picture per 2 m (its wall kit was made that way), not per metre.</summary>
        public RoomMeshes TwoMetreTiles(Material a, Material b) { _wideA = a; _wideB = b; return this; }

        // CITY-001: the shared colour picture (one colour per face) and the pictures that stand upright (V = metres above the floor).
        Material _city, _front, _hallFront, _band;
        float _bandHeight = 1f;
        /// <summary>The colour of faces drawn with the City material from here on.</summary>
        public CityColour Colour;
        /// <summary>CITY-001: <paramref name="city"/> faces take <see cref="Colour"/>; <paramref name="front"/>, <paramref name="hallFront"/> (the outsides) and
        /// <paramref name="band"/> (the hall's lower wall, one picture per <paramref name="bandHeight"/> m) keep their picture's foot on the floor.</summary>
        public RoomMeshes City(Material city, Material front, Material hallFront, Material band, float bandHeight)
        { _city = city; _front = front; _hallFront = hallFront; _band = band; _bandHeight = bandHeight; return this; }

        /// <summary>A quad a-b-c-d (counter-clockwise seen from the side <paramref name="normal"/> points to).</summary>
        public void Quad(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            if (m == null) return;
            if (_plinth != null && m == _plinthOf && Mathf.Abs(normal.y) < 0.01f)
            {
                float y0 = Mathf.Min(Mathf.Min(a.y, b.y), Mathf.Min(c.y, d.y));
                float y1 = Mathf.Max(Mathf.Max(a.y, b.y), Mathf.Max(c.y, d.y));
                if (y0 < _plinthTop - 0.001f)
                {
                    // A vertical rectangle: the part below the plinth top in the plinth material, the rest as asked.
                    Vector3 Lo(Vector3 x) { x.y = Mathf.Min(x.y, _plinthTop); return x; }
                    Vector3 Hi(Vector3 x) { x.y = Mathf.Max(x.y, _plinthTop); return x; }
                    PlinthQuad(Lo(a), Lo(b), Lo(c), Lo(d), normal);
                    if (y1 > _plinthTop + 0.001f) AddQuad(m, Hi(a), Hi(b), Hi(c), Hi(d), normal);
                    return;
                }
            }
            AddQuad(m, a, b, c, d, normal);
        }

        void PlinthQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            var p = For(_plinth);
            int i = p.v.Count;
            var u = Vector3.Cross(Vector3.up, normal).normalized; // along the wall
            p.v.Add(a); p.v.Add(b); p.v.Add(c); p.v.Add(d);
            foreach (var x in new[] { a, b, c, d }) { p.n.Add(normal); p.uv.Add(new Vector2(Vector3.Dot(x, u), x.y)); }
            Wind(p, i, a, b, c, normal);
        }

        static void Wind(Part p, int i, Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
        {
            bool along = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) > 0f;
            if (along) { p.t.Add(i); p.t.Add(i + 1); p.t.Add(i + 2); p.t.Add(i); p.t.Add(i + 2); p.t.Add(i + 3); }
            else { p.t.Add(i); p.t.Add(i + 2); p.t.Add(i + 1); p.t.Add(i); p.t.Add(i + 3); p.t.Add(i + 2); }
        }

        void AddQuad(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            var p = For(m);
            int i = p.v.Count;
            p.v.Add(a); p.v.Add(b); p.v.Add(c); p.v.Add(d);
            for (int k = 0; k < 4; k++) p.n.Add(normal);
            // Metre UVs on the face's own plane.
            var u = (b - a).sqrMagnitude > 1e-6f ? (b - a).normalized : Vector3.right;
            var w = Vector3.Cross(normal, u);
            float tile = m == _wideA || m == _wideB ? 0.5f : 1f;
            if (_city != null && m == _city) { var spot = CityLook.UV(Colour); for (int k = 0; k < 4; k++) p.uv.Add(spot); }
            else if (_city != null && (m == _front || m == _hallFront || m == _band) && Mathf.Abs(normal.y) < 0.5f)
            {
                var side = Vector3.Cross(Vector3.up, normal).normalized;
                var scale = m == _band ? new Vector2(0.5f, 1f / _bandHeight) : Vector2.one;
                foreach (var x in new[] { a, b, c, d }) p.uv.Add(Vector2.Scale(new Vector2(Vector3.Dot(x, side), x.y), scale));
            }
            else foreach (var x in new[] { a, b, c, d }) p.uv.Add(new Vector2(Vector3.Dot(x, u), Vector3.Dot(x, w)) * tile);
            // Wind so the front face points along the normal (Unity: front = clockwise seen from the front, i.e.
            // cross(b − a, c − a) points along the normal).
            bool along = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) > 0f;
            if (along) { p.t.Add(i); p.t.Add(i + 1); p.t.Add(i + 2); p.t.Add(i); p.t.Add(i + 2); p.t.Add(i + 3); }
            else { p.t.Add(i); p.t.Add(i + 2); p.t.Add(i + 1); p.t.Add(i); p.t.Add(i + 3); p.t.Add(i + 2); }
        }

        /// <summary>An axis-aligned box (all six faces, or without the bottom).</summary>
        public void Box(Material m, Vector3 min, Vector3 max, bool bottom = false)
        {
            Vector3 P(float x, float y, float z) => new Vector3(x, y, z);
            float x0 = min.x, y0 = min.y, z0 = min.z, x1 = max.x, y1 = max.y, z1 = max.z;
            Quad(m, P(x0, y1, z0), P(x1, y1, z0), P(x1, y1, z1), P(x0, y1, z1), Vector3.up);
            if (bottom) Quad(m, P(x0, y0, z0), P(x0, y0, z1), P(x1, y0, z1), P(x1, y0, z0), Vector3.down);
            Quad(m, P(x0, y0, z0), P(x1, y0, z0), P(x1, y1, z0), P(x0, y1, z0), Vector3.back);
            Quad(m, P(x1, y0, z1), P(x0, y0, z1), P(x0, y1, z1), P(x1, y1, z1), Vector3.forward);
            Quad(m, P(x0, y0, z1), P(x0, y0, z0), P(x0, y1, z0), P(x0, y1, z1), Vector3.left);
            Quad(m, P(x1, y0, z0), P(x1, y0, z1), P(x1, y1, z1), P(x1, y1, z0), Vector3.right);
        }

        /// <summary>
        /// CITY-001: a frame round a rectangular hole [s0, s1] × [y0, y1] in a wall, with a rounded opening: its inner edge
        /// lies <paramref name="inside"/> m within the hole (corner radius <paramref name="radius"/>), its outer edge
        /// <paramref name="outside"/> m beyond it (0: the hole's own square corners). <paramref name="at"/> gives the point for
        /// (along the wall, height, depth); the frame runs from depth <paramref name="near"/> to <paramref name="far"/>.
        /// An open foot (a door) leaves the lower side out. Only looks: holes and colliders stay as they are.
        /// </summary>
        public void RoundFrame(Material m, System.Func<float, float, float, Vector3> at, float s0, float s1, float y0, float y1, float inside, float outside,
                               float radius, float near, float far, CityColour face, CityColour rim, bool openFoot = false, int steps = 5)
        {
            if (m == null) return;
            var inner = new List<Vector2>(); var outer = new List<Vector2>();
            void Corner(float cx, float cy, float sx, float sy, float start, bool round)
            {
                float r = round ? radius : 0f, ro = round && outside > 0f ? radius + outside : 0f;
                int n = round ? steps : 1;
                for (int i = 0; i < n; i++)
                {
                    float a = (start + (n > 1 ? 90f * i / (n - 1) : 45f)) * Mathf.Deg2Rad;
                    var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    float ix = cx - sx * inside, iy = round || !openFoot ? cy - sy * inside : cy;
                    inner.Add(new Vector2(ix - sx * r, iy - sy * r) + d * r);
                    float ox = cx + sx * outside, oy = round || !openFoot ? cy + sy * outside : cy;
                    outer.Add(new Vector2(ox - sx * ro, oy - sy * ro) + d * ro);
                }
            }
            Corner(s1, y0, 1f, -1f, -90f, !openFoot);
            Corner(s1, y1, 1f, 1f, 0f, true);
            Corner(s0, y1, -1f, 1f, 90f, true);
            Corner(s0, y0, -1f, -1f, 180f, !openFoot);
            Vector3 P(Vector2 p, float o) => at(p.x, p.y, o);
            var nearN = (at(s0, y0, near) - at(s0, y0, far)).normalized;
            var centre = new Vector2((s0 + s1) / 2f, (y0 + y1) / 2f);
            var kept = Colour;
            int count = inner.Count;
            for (int i = 0; i < (openFoot ? count - 1 : count); i++)
            {
                int j = (i + 1) % count;
                Vector2 a = inner[i], b = inner[j], c = outer[j], d = outer[i];
                Colour = face;
                Fill(m, P(a, near), P(b, near), P(c, near), P(d, near), nearN);
                Fill(m, P(a, far), P(b, far), P(c, far), P(d, far), -nearN);
                Colour = rim;
                Edge(a, b, -1f);
                if (outside > 0f) { Colour = face; Edge(d, c, 1f); }
            }
            Colour = kept;

            // The rim between the two faces: turned to the middle of the hole (inner edge) or away from it (outer edge).
            void Edge(Vector2 a, Vector2 b, float sign)
            {
                if ((b - a).sqrMagnitude < 1e-8f) return;
                var t = (b - a).normalized; var n = new Vector2(t.y, -t.x);
                if (Vector2.Dot(n, (a + b) / 2f - centre) * sign < 0f) n = -n;
                var normal = (P(a + n, near) - P(a, near)).normalized;
                AddQuad(m, P(a, near), P(b, near), P(b, far), P(a, far), normal);
            }
        }

        /// <summary>A quad that may have two corners in one place.</summary>
        void Fill(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            if ((c - d).sqrMagnitude < 1e-8f) { if ((b - a).sqrMagnitude > 1e-8f) Tri(m, a, b, c, normal); }
            else if ((b - a).sqrMagnitude < 1e-8f) Tri(m, a, c, d, normal);
            else AddQuad(m, a, b, c, d, normal);
        }

        void Tri(Material m, Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
        {
            var p = For(m);
            int i = p.v.Count;
            p.v.Add(a); p.v.Add(b); p.v.Add(c);
            for (int k = 0; k < 3; k++) { p.n.Add(normal); p.uv.Add(CityLook.UV(Colour)); }
            bool along = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) > 0f;
            p.t.Add(i); p.t.Add(along ? i + 1 : i + 2); p.t.Add(along ? i + 2 : i + 1);
        }

        /// <summary>Copies a prop instance's readable meshes (transformed into <paramref name="space"/>), per material.</summary>
        public bool AddInstance(GameObject instance, Transform space)
        {
            bool all = true;
            foreach (var mf in instance.GetComponentsInChildren<MeshFilter>(true))
            {
                var mr = mf.GetComponent<MeshRenderer>();
                var mesh = mf.sharedMesh;
                if (mr == null || mesh == null) continue;
                if (!mesh.isReadable) { all = false; continue; }
                var m = space.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                var verts = mesh.vertices;
                var norms = mesh.normals;
                var uvs = mesh.uv;
                var mats = mr.sharedMaterials;
                for (int s = 0; s < mesh.subMeshCount && s < mats.Length; s++)
                {
                    if (mats[s] == null) continue;
                    var p = For(mats[s]);
                    int baseIndex = p.v.Count;
                    var map = new Dictionary<int, int>();
                    var tris = mesh.GetTriangles(s);
                    bool flip = m.determinant < 0f;
                    for (int i = 0; i < tris.Length; i += 3)
                    {
                        for (int k = 0; k < 3; k++)
                        {
                            int src = tris[i + (flip ? 2 - k : k)];
                            if (!map.TryGetValue(src, out int dst))
                            {
                                dst = p.v.Count;
                                map[src] = dst;
                                p.v.Add(m.MultiplyPoint3x4(verts[src]));
                                p.n.Add(norms.Length > src ? m.MultiplyVector(norms[src]).normalized : Vector3.up);
                                p.uv.Add(uvs.Length > src ? uvs[src] : Vector2.zero);
                            }
                            p.t.Add(dst);
                        }
                    }
                }
            }
            return all;
        }

        /// <summary>Writes one child per material under <paramref name="parent"/>; returns the renderers.</summary>
        public List<MeshRenderer> Save(Transform parent, string prefix, bool castShadows = true)
        {
            var list = new List<MeshRenderer>();
            foreach (var mat in _order)
            {
                var p = _parts[mat];
                if (p.t.Count == 0) continue;
                var mesh = new Mesh { name = $"{prefix}_{mat.name}" };
                if (p.v.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(p.v);
                mesh.SetNormals(p.n);
                mesh.SetUVs(0, p.uv);
                mesh.SetTriangles(p.t, 0);
                mesh.RecalculateBounds();
                mesh.RecalculateTangents();
                if (Application.isPlaying) mesh.UploadMeshData(true); // KI-127: drawn only, no second copy in main memory
                var go = new GameObject($"{prefix}_{mat.name}");
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                list.Add(r);
            }
            return list;
        }
    }
}
