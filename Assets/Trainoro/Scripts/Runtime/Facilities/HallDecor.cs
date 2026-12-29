using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// DECOR-001: draws a hall's look (<see cref="FacilityState.LookKey"/>): the floor colour, posters on the two side walls
    /// (no hall has windows there), strings of flags, lamps, and a small gallery for fans high on the east wall. Everything
    /// hangs above door height, so it needs no floor and is never in a way. Posters and flags share one unlit sheet.
    /// </summary>
    public sealed class HallDecor : MonoBehaviour
    {
        const float DeckHeight = 2.9f, DeckDepth = 1.25f, SeatPitch = 0.68f;
        /// <summary>A floor colour that is only being looked at in the window (−1: none).</summary>
        public static int PreviewFloor = -1;

        TrainingHallView _hall;
        GameObject _root;
        int _shown = -1;
        readonly List<Object> _made = new List<Object>();
        readonly List<Renderer> _floors = new List<Renderer>();
        readonly List<Material> _floorOriginal = new List<Material>();

        public readonly List<Vector3> FanSeats = new List<Vector3>(); // world, on the floor under the seat
        public Vector3 FanFacing { get; private set; }
        public float FanLift => DeckHeight;
        /// <summary>The camera is on the hall's side of the gallery's wall (from behind the wall is cut away, and so is the gallery).</summary>
        public bool GalleryVisible { get; private set; }
        Vector3 _galleryWall;

        public static HallDecor Attach(TrainingHallView hall)
        {
            if (hall == null) return null;
            var d = hall.GetComponent<HallDecor>();
            if (d == null) { d = hall.gameObject.AddComponent<HallDecor>(); d._hall = hall; }
            d._shown = -1;
            d.LateUpdate();
            return d;
        }

        void LateUpdate()
        {
            if (_hall == null || _hall.State == null) return;
            int key = _hall.State.LookKey * 16 + PreviewFloor + 1;
            if (key != _shown) { _shown = key; Build(_hall.State); }
            var cam = Camera.main;
            GalleryVisible = FanSeats.Count > 0 && cam != null && Vector3.Dot(cam.transform.position - _galleryWall, FanFacing) > 0f;
        }

        void OnDestroy() => Clear();

        void Clear()
        {
            if (_root != null) { if (Application.isPlaying) Destroy(_root); else DestroyImmediate(_root); }
            _root = null;
            foreach (var o in _made) if (o != null) { if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }
            _made.Clear();
            _sheet = null;
            FanSeats.Clear();
        }

        // ---------------------------------------------------------------- Build

        float _hx, _hz;

        void Build(FacilityState s)
        {
            Clear();
            _hx = _hall.gridSize.x * HallLayout.CellSize / 2f + 0.5f; _hz = _hall.gridSize.y * HallLayout.CellSize / 2f + 0.5f; // the walls stand half a metre outside the grid
            _root = new GameObject("HallDecor");
            _root.transform.SetParent(_hall.transform, false);
            _root.transform.localPosition = _hall.gridOrigin + new Vector3(_hx - 0.5f, 0f, _hz - 0.5f);

            Paint(PreviewFloor >= 0 ? PreviewFloor : s.FloorColour);
            bool gallery = s.Has(HallExtra.Gallery);
            if (s.Has(HallExtra.Posters)) { Posters(-1f, false); Posters(1f, gallery); }
            if (s.Has(HallExtra.Flags)) Flags();
            if (s.Has(HallExtra.Lights)) Lights();
            if (gallery) Gallery();
        }

        void Paint(int colour)
        {
            if (_floors.Count == 0)
                foreach (var r in _hall.GetComponentsInChildren<MeshRenderer>(true))
                    if (r.name == "HallFloor" || r.name == "BaseFloor" || r.name.StartsWith("FloorTile_")) { _floors.Add(r); _floorOriginal.Add(r.sharedMaterial); }
            Material painted = null;
            if (colour > 0 && _floors.Count > 0 && _floorOriginal[0] != null)
            {
                painted = new Material(_floorOriginal[0]) { name = "HallFloorPainted" };
                painted.SetTexture("_BaseMap", Resources.Load<Texture2D>("Decor/FloorNeutral"));
                painted.SetFloat("_Smoothness", 0.25f);
                painted.SetColor("_BaseColor", FacilityState.FloorColours[colour]);
                _made.Add(painted);
            }
            for (int i = 0; i < _floors.Count; i++) if (_floors[i] != null) _floors[i].sharedMaterial = painted != null ? painted : _floorOriginal[i];
        }

        Material _sheet;
        Material Sheet()
        {
            if (_sheet != null) return _sheet;
            var template = Resources.Load<Material>("SponsorUnlit");
            _sheet = new Material(template) { name = "DecorSheet" };
            _sheet.SetTexture("_BaseMap", Resources.Load<Texture2D>("Decor/Posters"));
            _sheet.SetColor("_BaseColor", new Color(0.92f, 0.92f, 0.92f));
            _made.Add(_sheet);
            return _sheet;
        }

        /// <summary>Three posters on a side wall: spread over it, or in the two corners beside the gallery.</summary>
        void Posters(float side, bool besideGallery)
        {
            const float w = 1.25f, h = 1.88f, y = 3.35f;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            var inward = new Vector3(-side, 0f, 0f);
            var right = Vector3.Cross(Vector3.up, -inward); // the viewer's right
            for (int i = 0; i < 3; i++)
            {
                float z = besideGallery ? (i == 0 ? -1f : i == 1 ? 1f : 0f) * (_hz - 1.0f) : (i - 1) * _hz * 0.55f;
                if (besideGallery && i == 2) continue; // the gallery is there
                int p = side < 0f ? i : 3 + i;
                float u0 = (p % 3) / 3f + 0.002f, v0 = p < 3 ? 0.501f : 0.001f;
                Face(v, uv, t, new Vector3(side * (_hx - 0.06f), y, z), right * (w / 2f), Vector3.up * (h / 2f), new Rect(u0, v0, 0.329f, 0.498f));
            }
            var r = Part("Posters", v, uv, t, Sheet());
            r.gameObject.AddComponent<HallWallDetail>().Init(new[] { r }, _hall.transform.TransformPoint(_root.transform.localPosition + new Vector3(side * _hx, 0f, 0f)), _hall.transform.TransformDirection(inward));
        }

        static void Face(List<Vector3> v, List<Vector2> uv, List<int> t, Vector3 c, Vector3 right, Vector3 up, Rect r)
        {
            int b = v.Count;
            v.Add(c - right - up); v.Add(c - right + up); v.Add(c + right + up); v.Add(c + right - up);
            uv.Add(new Vector2(r.xMin, r.yMin)); uv.Add(new Vector2(r.xMin, r.yMax)); uv.Add(new Vector2(r.xMax, r.yMax)); uv.Add(new Vector2(r.xMax, r.yMin));
            t.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
        }

        /// <summary>Plain spots of the poster sheet: orange, blue, cream, green, violet, navy.</summary>
        static readonly Vector2[] Plain = { new Vector2(0.025f, 0.853f), new Vector2(0.50f, 0.95f), new Vector2(0.69f, 0.75f), new Vector2(0.03f, 0.10f), new Vector2(0.36f, 0.45f), new Vector2(0.70f, 0.04f) };

        /// <summary>Strings of flags from the north to the south wall, one about every 7 m.</summary>
        void Flags()
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            int strings = Mathf.Max(2, Mathf.RoundToInt(_hx * 2f / 7f));
            for (int s = 0; s < strings; s++)
            {
                float x = -_hx + (s + 0.5f) * _hx * 2f / strings;
                int n = Mathf.RoundToInt(_hz * 2f / 0.5f);
                Vector3 At(float k) => new Vector3(x, 5.15f - 0.75f * (1f - Mathf.Pow(2f * k - 1f, 2f)), Mathf.Lerp(-_hz + 0.05f, _hz - 0.05f, k));
                for (int i = 0; i < n; i++)
                {
                    Vector3 a = At(i / (float)n), b = At((i + 1f) / n), m = (a + b) / 2f;
                    var c = Plain[(i + s) % 5];
                    var d = Quaternion.Euler(0f, i % 2 == 0 ? 38f : -38f, 0f) * ((b - a) * 0.40f); // turned in the wind: never all edge-on
                    Tri(v, uv, t, m - d, m + d, m + Vector3.down * 0.42f, c);
                    // The string itself, two thin faces so it shows from above and from the side.
                    Strip(v, uv, t, a, b, Vector3.up * 0.012f, Plain[5]);
                    Strip(v, uv, t, a, b, Vector3.right * 0.012f, Plain[5]);
                }
            }
            Part("Flags", v, uv, t, Sheet());
        }

        static void Tri(List<Vector3> v, List<Vector2> uv, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector2 at)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); uv.Add(at); uv.Add(at); uv.Add(at);
            t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 1 }); // both sides
        }

        static void Strip(List<Vector3> v, List<Vector2> uv, List<int> t, Vector3 a, Vector3 b, Vector3 w, Vector2 at)
        {
            Tri(v, uv, t, a - w, b - w, b + w, at); Tri(v, uv, t, a - w, b + w, a + w, at);
        }

        /// <summary>Spot lights without shadows over the hall (the baked light can't change at runtime).</summary>
        void Lights()
        {
            int nx = Mathf.Max(2, Mathf.RoundToInt(_hx * 2f / 11f));
            for (int i = 0; i < nx; i++)
            {
                var go = new GameObject("BrightLight") { layer = _hall.gameObject.layer };
                go.transform.SetParent(_root.transform, false);
                go.transform.localPosition = new Vector3(-_hx + (i + 0.5f) * _hx * 2f / nx, 6.5f, 0f);
                go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                var l = go.AddComponent<Light>();
                l.type = LightType.Spot;
                l.spotAngle = 2f * Mathf.Atan2(Mathf.Max(_hz, _hx / nx) * 1.15f, 6.5f) * Mathf.Rad2Deg; l.innerSpotAngle = l.spotAngle * 0.75f;
                l.range = 16f; l.intensity = 30f; l.color = new Color(1f, 0.97f, 0.92f);
                l.shadows = LightShadows.None;
            }
        }

        void Gallery()
        {
            var template = Resources.Load<Material>("TrophyCup");
            float length = Mathf.Min(_hz * 2f - 4.6f, 8f);
            int seats = Mathf.Max(3, Mathf.FloorToInt((length - 0.3f) / SeatPitch));
            float wall = _hx - 0.03f, front = wall - DeckDepth;
            var solid = new Mesh2(); var steel = new Mesh2();
            solid.Box(new Vector3(wall - DeckDepth / 2f, DeckHeight - 0.06f, 0f), new Vector3(DeckDepth, 0.12f, length)); // deck
            solid.Box(new Vector3(wall - 0.27f, DeckHeight + 0.42f, 0f), new Vector3(0.42f, 0.06f, length - 0.2f));      // bench
            solid.Box(new Vector3(wall - 0.27f, DeckHeight + 0.20f, 0f), new Vector3(0.10f, 0.40f, length - 0.5f));
            int posts = Mathf.RoundToInt(length / 1.2f);
            for (int i = 0; i <= posts; i++) steel.Box(new Vector3(front + 0.03f, DeckHeight + 0.42f, -length / 2f + 0.03f + i * (length - 0.06f) / posts), new Vector3(0.04f, 0.84f, 0.04f));
            steel.Box(new Vector3(front + 0.03f, DeckHeight + 0.86f, 0f), new Vector3(0.06f, 0.05f, length));
            foreach (float e in new[] { -1f, 1f }) steel.Box(new Vector3(wall - DeckDepth / 2f, DeckHeight + 0.86f, e * (length / 2f - 0.03f)), new Vector3(DeckDepth, 0.05f, 0.05f));
            for (int i = 0; i <= 2; i++) steel.Box(new Vector3(wall - DeckDepth / 2f, DeckHeight - 0.22f, (i - 1) * (length / 2f - 0.4f)), new Vector3(DeckDepth * 0.95f, 0.2f, 0.08f));

            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            int cloths = Mathf.Max(2, Mathf.RoundToInt(length / 0.8f)); // coloured cloths over the railing
            for (int i = 0; i < cloths; i++)
            {
                float z = -length / 2f + (i + 0.5f) * length / cloths, half = length / cloths * 0.46f;
                var p = Plain[i % 2 == 0 ? 0 : 1];
                Face(v, uv, t, new Vector3(front - 0.012f, DeckHeight + 0.30f, z), new Vector3(0f, 0f, -half), Vector3.up * 0.42f, new Rect(p.x, p.y, 0f, 0f));
            }
            var wood = new Material(template) { name = "GalleryWood", color = new Color(0.42f, 0.27f, 0.16f) }; wood.SetFloat("_Metallic", 0f); wood.SetFloat("_Smoothness", 0.3f); _made.Add(wood);
            var metal = new Material(template) { name = "GallerySteel", color = new Color(0.16f, 0.18f, 0.24f) }; metal.SetFloat("_Metallic", 0.2f); metal.SetFloat("_Smoothness", 0.4f); _made.Add(metal);
            var parts = new[] { Part("GalleryDeck", solid.V, null, solid.T, wood), Part("GalleryRail", steel.V, null, steel.T, metal), Part("GalleryCloths", v, uv, t, Sheet()) };

            FanFacing = _hall.transform.TransformDirection(Vector3.left);
            _galleryWall = _root.transform.TransformPoint(new Vector3(_hx, 0f, 0f));
            parts[0].gameObject.AddComponent<HallWallDetail>().Init(parts, _galleryWall, FanFacing);
            for (int i = 0; i < seats; i++) FanSeats.Add(_root.transform.TransformPoint(new Vector3(wall - 0.30f, 0f, (i - (seats - 1) / 2f) * SeatPitch)));
        }

        sealed class Mesh2
        {
            public readonly List<Vector3> V = new List<Vector3>(); public readonly List<int> T = new List<int>();
            public void Box(Vector3 c, Vector3 size) => TrophyShelf.Box(V, T, c, size);
        }

        Renderer Part(string name, List<Vector3> v, List<Vector2> uv, List<int> t, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root.transform, false);
            var mesh = new Mesh { name = name };
            mesh.SetVertices(v); if (uv != null) mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            _made.Add(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }
    }
}
