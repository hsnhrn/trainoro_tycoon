using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Trainoro
{
    /// <summary>
    /// GFX-001: what a hall has over the players' heads: a metal deck with skylights, steel beams and LED panels, in the hall's
    /// own size. Only drawn for a camera that is inside the hall and under the roof (walking, playing), so the view from above
    /// stays open (user, 2026-11-30: nothing may hang in the camera's way). One picture of the finished hall, lamps included,
    /// is taken when the hall is shown and becomes the reflection on the floor and the tables.
    /// </summary>
    public sealed class HallInterior : MonoBehaviour
    {
        const float Wall = 0.5f;      // the grid ends half a metre before the walls
        const int ReflectionSize = 128;

        MeshRenderer _ceiling;
        Mesh _mesh;
        ReflectionProbe _probe;
        Vector3 _min, _max; // hall-local inside of the hall
        float _height;

        /// <summary>The ceiling's height over the floor and whether it was built (tests, checks).</summary>
        public float Height => _height;
        public bool HasCeiling => _ceiling != null;

        public static HallInterior Attach(TrainingHallView view)
        {
            if (view == null) return null;
            var h = view.GetComponent<HallInterior>();
            if (h == null) { h = view.gameObject.AddComponent<HallInterior>(); h.Build(view); }
            h.TakeReflection();
            return h;
        }

        void OnEnable() => RenderPipelineManager.beginCameraRendering += OnCamera;
        void OnDisable() => RenderPipelineManager.beginCameraRendering -= OnCamera;
        void OnDestroy() { if (_mesh != null) Destroy(_mesh); }

        /// <summary>Is this point in the hall and under its roof?</summary>
        public bool Covers(Vector3 world)
        {
            var p = transform.InverseTransformPoint(world);
            return p.y < _height - 0.35f && p.x > _min.x && p.x < _max.x && p.z > _min.z && p.z < _max.z;
        }

        void OnCamera(ScriptableRenderContext context, Camera cam)
        {
            if (_ceiling == null) return;
            bool show = cam.cameraType == CameraType.Reflection || Covers(cam.transform.position);
            if (_ceiling.forceRenderingOff == show) _ceiling.forceRenderingOff = !show;
            bool bright = cam.cameraType == CameraType.Reflection;
            if (bright != _bright) { _bright = bright; Glow(2, bright ? 3f : 0f); Glow(3, bright ? 1.4f : 0f); }
        }

        bool _bright;

        /// <summary>Real lamps are far brighter than a screen can show; the reflection picture gets that brightness, so that the
        /// floor shows soft streaks of light. 0 = as the material says.</summary>
        void Glow(int part, float times)
        {
            if (times <= 0f) { _ceiling.SetPropertyBlock(null, part); return; }
            var b = new MaterialPropertyBlock();
            b.SetColor(Emission, _ceiling.sharedMaterials[part].GetColor(Emission) * times);
            _ceiling.SetPropertyBlock(b, part);
        }

        static readonly int Emission = Shader.PropertyToID("_EmissionColor");

        void Build(TrainingHallView view)
        {
            var rooms = view.GetComponentInChildren<RoomsView>(true);
            _height = rooms != null ? rooms.hallHeight : 6f;
            _min = view.gridOrigin - new Vector3(Wall, 0f, Wall);
            _max = view.gridOrigin + new Vector3(view.gridSize.x * Simulation.HallLayout.CellSize + Wall, 0f, view.gridSize.y * Simulation.HallLayout.CellSize + Wall);

            var materials = new[] { Resources.Load<Material>("Look/CeilingDeck"), Resources.Load<Material>("Look/CeilingSteel"), Resources.Load<Material>("Look/CeilingLamp"), Resources.Load<Material>("Look/CeilingSkylight") };
            foreach (var m in materials) if (m == null) return;
            _mesh = CeilingMesh(_min, _max, _height);
            var go = new GameObject("Ceiling");
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _ceiling = go.AddComponent<MeshRenderer>();
            _ceiling.sharedMaterials = materials;
            _ceiling.shadowCastingMode = ShadowCastingMode.Off; // daylight comes in through the skylights: the sun keeps lighting the hall
            _ceiling.receiveShadows = false;
            _ceiling.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _ceiling.sortingOrder = DrawOrder.Building;
            _ceiling.forceRenderingOff = true;

            var pgo = new GameObject("HallReflection");
            pgo.transform.SetParent(transform, false);
            var size = _max - _min;
            pgo.transform.localPosition = new Vector3((_min.x + _max.x) * 0.5f, 2.2f, (_min.z + _max.z) * 0.5f);
            _probe = pgo.AddComponent<ReflectionProbe>();
            _probe.mode = ReflectionProbeMode.Realtime;
            _probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            _probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
            _probe.resolution = ReflectionSize;
            _probe.hdr = true;
            _probe.boxProjection = true;
            _probe.size = new Vector3(size.x, _height + 0.4f, size.z);
            _probe.center = new Vector3(0f, _height * 0.5f - 2.2f, 0f);
            _probe.nearClipPlane = 0.1f;
            _probe.farClipPlane = 60f;
            _probe.shadowDistance = 0f;
        }

        void TakeReflection() { if (_probe != null && isActiveAndEnabled) _probe.RenderProbe(); }

        /// <summary>
        /// Deck (0), steel (1), lamps (2), skylights (3), all facing down or sideways. Beams span the short side about every
        /// 4 m, lamps hang in rows between them, two skylight strips run along the hall.
        /// </summary>
        public static Mesh CeilingMesh(Vector3 min, Vector3 max, float height)
        {
            var b = new Builder();
            float x0 = min.x, x1 = max.x, z0 = min.z, z1 = max.z, w = x1 - x0, d = z1 - z0;
            // Deck in strips, the skylights lie between them.
            float light = 0.9f, s1 = z0 + d * 0.27f, s2 = z0 + d * 0.73f;
            b.DownStrip(0, x0, x1, z0, s1 - light / 2f, height);
            b.DownStrip(3, x0, x1, s1 - light / 2f, s1 + light / 2f, height);
            b.DownStrip(0, x0, x1, s1 + light / 2f, s2 - light / 2f, height);
            b.DownStrip(3, x0, x1, s2 - light / 2f, s2 + light / 2f, height);
            b.DownStrip(0, x0, x1, s2 + light / 2f, z1, height);

            int bays = Mathf.Max(2, Mathf.RoundToInt(w / 4.2f));
            float bay = w / bays;
            for (int i = 1; i < bays; i++) // main beams: an I-profile (web and lower flange)
            {
                float x = x0 + bay * i;
                b.Box(1, new Vector3(x - 0.04f, height - 0.42f, z0), new Vector3(x + 0.04f, height, z1));
                b.Box(1, new Vector3(x - 0.13f, height - 0.46f, z0), new Vector3(x + 0.13f, height - 0.42f, z1));
            }
            int purlins = Mathf.Max(3, Mathf.RoundToInt(d / 1.6f));
            for (int i = 1; i < purlins; i++)
            {
                float z = z0 + d * i / purlins;
                b.Box(1, new Vector3(x0, height - 0.14f, z - 0.035f), new Vector3(x1, height, z + 0.035f));
            }
            // Ventilation duct along the north wall.
            b.Duct(1, new Vector3(x0, height - 0.75f, z1 - 0.7f), x1 - x0, 0.26f);

            int rows = Mathf.Max(2, Mathf.RoundToInt(d / 4.6f));
            float lampY = height - 0.62f;
            for (int i = 0; i < bays; i++)
                for (int k = 0; k < rows; k++)
                {
                    float x = x0 + bay * (i + 0.5f), z = z0 + d * (k + 0.5f) / rows;
                    b.Box(1, new Vector3(x - 0.17f, lampY, z - 0.78f), new Vector3(x + 0.17f, lampY + 0.09f, z + 0.78f));
                    b.DownQuad(2, x - 0.14f, x + 0.14f, z - 0.75f, z + 0.75f, lampY - 0.004f);
                    foreach (float o in new[] { -0.6f, 0.6f })
                        b.Box(1, new Vector3(x - 0.008f, lampY + 0.09f, z + o - 0.008f), new Vector3(x + 0.008f, height, z + o + 0.008f));
                }
            return b.ToMesh();
        }

        sealed class Builder
        {
            readonly List<Vector3> _v = new List<Vector3>(), _n = new List<Vector3>();
            readonly List<Vector2> _uv = new List<Vector2>();
            readonly List<int>[] _t = { new List<int>(), new List<int>(), new List<int>(), new List<int>() };

            void Quad(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                int i = _v.Count;
                _v.Add(a); _v.Add(b); _v.Add(c); _v.Add(d);
                for (int k = 0; k < 4; k++) _n.Add(normal);
                _uv.Add(ua); _uv.Add(ub); _uv.Add(uc); _uv.Add(ud);
                bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f;
                _t[sub].AddRange(flip ? new[] { i, i + 2, i + 1, i, i + 3, i + 2 } : new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }

            public void DownQuad(int sub, float x0, float x1, float z0, float z1, float y) =>
                Quad(sub, new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x1, y, z1), new Vector3(x0, y, z1), Vector3.down,
                    new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1));

            /// <summary>uv in metres, so the deck's ribs keep their size.</summary>
            public void DownStrip(int sub, float x0, float x1, float z0, float z1, float y) =>
                Quad(sub, new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x1, y, z1), new Vector3(x0, y, z1), Vector3.down,
                    new Vector2(x0, z0), new Vector2(x1, z0), new Vector2(x1, z1), new Vector2(x0, z1));

            /// <summary>Four sides and the underside; the top is never seen.</summary>
            public void Box(int sub, Vector3 a, Vector3 b)
            {
                var o = Vector2.zero;
                Quad(sub, new Vector3(a.x, a.y, a.z), new Vector3(b.x, a.y, a.z), new Vector3(b.x, a.y, b.z), new Vector3(a.x, a.y, b.z), Vector3.down, o, o, o, o);
                Quad(sub, new Vector3(a.x, a.y, a.z), new Vector3(b.x, a.y, a.z), new Vector3(b.x, b.y, a.z), new Vector3(a.x, b.y, a.z), Vector3.back, o, o, o, o);
                Quad(sub, new Vector3(a.x, a.y, b.z), new Vector3(b.x, a.y, b.z), new Vector3(b.x, b.y, b.z), new Vector3(a.x, b.y, b.z), Vector3.forward, o, o, o, o);
                Quad(sub, new Vector3(a.x, a.y, a.z), new Vector3(a.x, a.y, b.z), new Vector3(a.x, b.y, b.z), new Vector3(a.x, b.y, a.z), Vector3.left, o, o, o, o);
                Quad(sub, new Vector3(b.x, a.y, a.z), new Vector3(b.x, a.y, b.z), new Vector3(b.x, b.y, b.z), new Vector3(b.x, b.y, a.z), Vector3.right, o, o, o, o);
            }

            public void Duct(int sub, Vector3 start, float length, float radius)
            {
                const int Sides = 12;
                for (int i = 0; i < Sides; i++)
                {
                    float a = i * Mathf.PI * 2f / Sides, b = (i + 1) * Mathf.PI * 2f / Sides;
                    Vector3 na = new Vector3(0f, Mathf.Sin(a), Mathf.Cos(a)), nb = new Vector3(0f, Mathf.Sin(b), Mathf.Cos(b)), far = Vector3.right * length;
                    int k = _v.Count;
                    Quad(sub, start + na * radius, start + na * radius + far, start + nb * radius + far, start + nb * radius, (na + nb).normalized, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
                    _n[k] = _n[k + 1] = na; _n[k + 2] = _n[k + 3] = nb; // round
                }
            }

            public Mesh ToMesh()
            {
                var m = new Mesh { name = "HallCeiling" };
                m.SetVertices(_v); m.SetNormals(_n); m.SetUVs(0, _uv);
                m.subMeshCount = _t.Length;
                for (int i = 0; i < _t.Length; i++) m.SetTriangles(_t[i], i);
                m.RecalculateBounds();
                return m;
            }
        }
    }
}
