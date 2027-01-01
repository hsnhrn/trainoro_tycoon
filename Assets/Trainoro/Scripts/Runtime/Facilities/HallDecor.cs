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
        ClubEmblemDesign _emblem;
        Transform _banner; // the red banner with the main sponsor's name in the middle of the east wall (first hall, from level 5)
        bool _bannerShown;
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
            if (_banner == null) _banner = _hall.transform.Find("Furniture/ClubBanner");
            _bannerShown = _banner != null && _banner.gameObject.activeInHierarchy;
            int key = (_hall.State.LookKey * 16 + PreviewFloor + 1) * 2 + (_bannerShown ? 1 : 0);
            var emblem = GameBootstrap.EmblemHere; // CLUB-LOGO
            if (key != _shown || !emblem.Equals(_emblem)) { _shown = key; _emblem = emblem; Build(_hall.State); }
            OwnPosters();
            var cam = Camera.main;
            GalleryVisible = FanSeats.Count > 0 && cam != null && Vector3.Dot(cam.transform.position - _galleryWall, FanFacing) > 0f;
        }

        void OnDestroy() { Clear(); DropPosters(); }

        void Clear()
        {
            if (_root != null) { if (Application.isPlaying) Destroy(_root); else DestroyImmediate(_root); }
            _root = null;
            foreach (var o in _made) if (o != null) { if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }
            _made.Clear();
            _sheet = _club = null;
            FanSeats.Clear();
        }

        // ---------------------------------------------------------------- UI-021: the club's own players on SMASH and TEAM

        readonly ClubPicture[] _posters = new ClubPicture[2], _nextPosters = new ClubPicture[2];
        readonly Renderer[] _posterOnWall = new Renderer[2];
        readonly Material[] _posterMats = new Material[2];
        string _posterKey;
        float _nextPosterLook;

        /// <summary>About once a second: made when they hang and the people are there, made anew when the kit, the logo or the team changes.</summary>
        void OwnPosters()
        {
            if (Time.unscaledTime < _nextPosterLook || !Application.isPlaying) return;
            _nextPosterLook = Time.unscaledTime + 1f;
            if (_posterOnWall[0] == null) { if (_posterKey != null) DropPosters(); return; }
            var d = ClubLifeDirector.Instance; var (sim, team) = GameBootstrap.TeamHere;
            if (d == null || sim == null || !d.CanMakePictures) return;
            string key = d.PictureKitKey(team);
            if (key != _posterKey || (_posters[0] != null && _posters[0].Lost) || (_posters[1] != null && _posters[1].Lost))
            {
                _posterKey = key;
                for (int i = 0; i < 2; i++)
                {
                    if (_nextPosters[i] != null) Destroy(_nextPosters[i].gameObject);
                    _nextPosters[i] = ClubPicture.Poster(sim, team, i == 1, transform);
                }
            }
            for (int i = 0; i < 2; i++)
            {
                if (_nextPosters[i] != null)
                {
                    if (!_nextPosters[i].Ready) { _nextPosterLook = 0f; continue; } // the old one hangs until then
                    if (_posters[i] != null) Destroy(_posters[i].gameObject);
                    _posters[i] = _nextPosters[i]; _nextPosters[i] = null;
                    if (_posterMats[i] == null)
                    {
                        _posterMats[i] = new Material(Resources.Load<Material>("SponsorUnlit")) { name = "ClubPoster" };
                        _posterMats[i].SetColor("_BaseColor", new Color(0.92f, 0.92f, 0.92f));
                    }
                    _posterMats[i].SetTexture("_BaseMap", _posters[i].Picture);
                }
                if (_posters[i] == null || _posterOnWall[i].sharedMaterial == _posterMats[i]) continue;
                _posterOnWall[i].sharedMaterial = _posterMats[i];
                _posterOnWall[i].GetComponent<MeshFilter>().sharedMesh.SetUVs(0, new List<Vector2> { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) });
            }
        }

        void DropPosters()
        {
            _posterKey = null;
            for (int i = 0; i < 2; i++)
            {
                if (_posters[i] != null) Destroy(_posters[i].gameObject);
                if (_nextPosters[i] != null) Destroy(_nextPosters[i].gameObject);
                if (_posterMats[i] != null) Destroy(_posterMats[i]);
                _posters[i] = _nextPosters[i] = null; _posterMats[i] = null;
            }
        }

        // ---------------------------------------------------------------- Build

        float _hx, _hz;

        void Build(FacilityState s)
        {
            Clear();
            _posterOnWall[0] = _posterOnWall[1] = null;
            _nextPosterLook = 0f;
            _hx = _hall.gridSize.x * HallLayout.CellSize / 2f + 0.5f; _hz = _hall.gridSize.y * HallLayout.CellSize / 2f + 0.5f; // the walls stand half a metre outside the grid
            _root = new GameObject("HallDecor");
            _root.transform.SetParent(_hall.transform, false);
            _root.transform.localPosition = _hall.gridOrigin + new Vector3(_hx - 0.5f, 0f, _hz - 0.5f);

            Paint(PreviewFloor >= 0 ? PreviewFloor : s.FloorColour);
            bool gallery = s.Has(HallExtra.Gallery);
            if (s.Has(HallExtra.Posters)) { Posters(-1f, false); Posters(1f, gallery); }
            BigFlags(s.Has(HallExtra.Flags), gallery);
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
            const float w = 1.25f, h = 1.88f, y = 3.82f; // clear of the hall door's arch (2.8 m)
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            var parts = new List<Renderer>();
            var inward = new Vector3(-side, 0f, 0f);
            var right = Vector3.Cross(Vector3.up, -inward); // the viewer's right
            for (int i = 0; i < 3; i++)
            {
                float z = besideGallery ? (i == 0 ? -1f : i == 1 ? 1f : 0f) * (_hz - 1.0f) : (i - 1) * _hz * 0.55f;
                if (besideGallery && i == 2) continue; // the gallery is there
                if (!besideGallery && i == 1 && side > 0f && _bannerShown) z = -(_hz - 1f); // the banner is in the middle
                int p = side < 0f ? (i == 1 ? 4 : i) : i == 1 ? 1 : 3 + i; // trainoro.com (1) on the east wall: the normal view looks there, also with the gallery
                float u0 = (p % 3) / 3f + 0.002f, v0 = p < 3 ? 0.501f : 0.001f;
                bool people = p == 0 || p == 4; // an own sheet each: the club's players come on it (OwnPosters)
                var (pv, pu, pt) = people ? (new List<Vector3>(), new List<Vector2>(), new List<int>()) : (v, uv, t);
                Face(pv, pu, pt, new Vector3(side * (_hx - 0.06f), y, z), right * (w / 2f), Vector3.up * (h / 2f), new Rect(u0, v0, 0.329f, 0.498f));
                if (people) parts.Add(_posterOnWall[p == 0 ? 0 : 1] = Part("ClubPoster", pv, pu, pt, Sheet()));
            }
            if (v.Count > 0) parts.Add(Part("Posters", v, uv, t, Sheet()));
            parts[0].gameObject.AddComponent<HallWallDetail>().Init(parts.ToArray(), _hall.transform.TransformPoint(_root.transform.localPosition + new Vector3(side * _hx, 0f, 0f)), _hall.transform.TransformDirection(inward));
        }

        static void Face(List<Vector3> v, List<Vector2> uv, List<int> t, Vector3 c, Vector3 right, Vector3 up, Rect r)
        {
            int b = v.Count;
            v.Add(c - right - up); v.Add(c - right + up); v.Add(c + right + up); v.Add(c + right - up);
            uv.Add(new Vector2(r.xMin, r.yMin)); uv.Add(new Vector2(r.xMin, r.yMax)); uv.Add(new Vector2(r.xMax, r.yMax)); uv.Add(new Vector2(r.xMax, r.yMin));
            t.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
        }

        Material _club;
        /// <summary>CLUB-LOGO: the club's own colours and flags.</summary>
        Material ClubSheet()
        {
            if (_club != null) return _club;
            _club = new Material(Resources.Load<Material>("SponsorUnlit")) { name = "ClubEmblem" };
            _club.SetTexture("_BaseMap", EmblemArt.Get(_emblem));
            _club.SetColor("_BaseColor", new Color(0.92f, 0.92f, 0.92f));
            _made.Add(_club);
            return _club;
        }

        /// <summary>
        /// CLUB-LOGO: big hanging club flags on the walls, above door height: one in every hall, four with "Club flags". Halls
        /// from 22 m: at the columns of the north wall (about x ±4, between the sponsor signs) and between the posters of the west
        /// wall. Small halls: between the posters of both side walls (the gallery takes the east one).
        /// </summary>
        void BigFlags(bool all, bool gallery)
        {
            bool small = _hx < 9f;
            float w = small ? 1.15f : 1.45f;
            var spots = new List<(Vector3 at, Vector3 inward)>();
            void North(float x) => spots.Add((new Vector3(x, 0f, _hz - NorthDepth), Vector3.back));
            void Side(float side, float z) => spots.Add((new Vector3(side * (_hx - 0.08f), 0f, z * _hz * 0.275f), new Vector3(-side, 0f, 0f)));
            float bay = _hx > 16.5f ? 4.6f : _hx > 12f ? 3.6f : 4f; // in the middle of a window or on the wooden slats, never half over a frame
            float seen = gallery ? -1f : 1f; // the normal view looks at the north and east walls
            if (!small) North(-bay); else Side(seen, 1f);
            if (all)
            {
                if (!small) { North(bay); Side(-1f, 1f); Side(-1f, -1f); }
                else { Side(seen, -1f); if (!gallery) { Side(-1f, 1f); Side(-1f, -1f); } }
            }
            foreach (var (at, inward) in spots)
            {
                var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
                float h = w * 1.5f, top = 2.65f + h;
                var right = Vector3.Cross(Vector3.up, -inward) * (w / 2f);
                var u = EmblemArt.HangingUV;
                Face(v, uv, t, at + Vector3.up * (top - h / 2f), right, Vector3.up * (h / 2f), new Rect(u.x + 0.004f, u.y + 0.004f, u.width - 0.008f, u.height - 0.008f));
                var spot = EmblemArt.Spots[2];
                Face(v, uv, t, at + inward * 0.02f + Vector3.up * top, right * 1.06f, Vector3.up * 0.03f, new Rect(spot.x, spot.y, 0f, 0f)); // the pole it hangs from
                var r = Part("ClubFlag", v, uv, t, ClubSheet());
                var wall = Vector3.Scale(at, new Vector3(Mathf.Abs(inward.x), 0f, Mathf.Abs(inward.z)));
                r.gameObject.AddComponent<HallWallDetail>().Init(new[] { r }, _root.transform.TransformPoint(wall), _root.transform.TransformDirection(inward));
            }
        }
        const float NorthDepth = 0.45f;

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
                    var c = EmblemArt.Spots[i % 2]; // CLUB-LOGO: the club's two colours
                    var d = Quaternion.Euler(0f, i % 2 == 0 ? 38f : -38f, 0f) * ((b - a) * 0.40f); // turned in the wind: never all edge-on
                    Tri(v, uv, t, m - d, m + d, m + Vector3.down * 0.42f, c);
                    // The string itself, two thin faces so it shows from above and from the side.
                    Strip(v, uv, t, a, b, Vector3.up * 0.012f, EmblemArt.Spots[2]);
                    Strip(v, uv, t, a, b, Vector3.right * 0.012f, EmblemArt.Spots[2]);
                }
            }
            Part("Flags", v, uv, t, ClubSheet());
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
                var p = EmblemArt.Spots[i % 2];
                Face(v, uv, t, new Vector3(front - 0.012f, DeckHeight + 0.30f, z), new Vector3(0f, 0f, -half), Vector3.up * 0.42f, new Rect(p.x, p.y, 0f, 0f));
            }
            var wood = new Material(template) { name = "GalleryWood", color = new Color(0.42f, 0.27f, 0.16f) }; wood.SetFloat("_Metallic", 0f); wood.SetFloat("_Smoothness", 0.3f); _made.Add(wood);
            var metal = new Material(template) { name = "GallerySteel", color = new Color(0.16f, 0.18f, 0.24f) }; metal.SetFloat("_Metallic", 0.2f); metal.SetFloat("_Smoothness", 0.4f); _made.Add(metal);
            var parts = new[] { Part("GalleryDeck", solid.V, null, solid.T, wood), Part("GalleryRail", steel.V, null, steel.T, metal), Part("GalleryCloths", v, uv, t, ClubSheet()) };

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
