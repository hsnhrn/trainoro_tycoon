using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Trainoro.EditorTools
{
    /// <summary>
    /// CITY-001 step 3 (DR-119): the futuristic look of the locality sites. A theme with a <see cref="CityStyle"/> gets its own
    /// roof shape (above the rooms, 5.3 m), front, floor and landscape; plots, openings, colliders and lamps stay as
    /// <see cref="BuildSite"/> makes them. Neighbour buildings come from <c>export_buildings.py</c>.
    /// </summary>
    public static partial class TrainingHallBuilder
    {
        enum CityRoofShape { Pebble, Barrels, Ribbon, Terraces, DoubleWave, Petals }

        sealed class CityStyle
        {
            public CityRoofShape roof;
            public CityColour accent;
            public string front, floorTex;
            public Color floorTint = Color.white;
            /// <summary>Side of the floor picture in metres.</summary>
            public float floorTile = 2f;
            /// <summary>Width (m) without windows in the middle of the long walls, for the sponsors' signs (up to 4.8 m).</summary>
            public float freeMiddle = 5f;
        }

        [MenuItem("Trainoro/City Look/Build Village (then Bake Site Lighting)")]
        public static void BuildVillage() => BuildCitySites("village");

        /// <summary>For a batch editor: builds the two village halls, bakes only their light, saves and quits.</summary>
        public static void BuildAndBakeVillage() => BuildAndBakeCitySites("village");

        [MenuItem("Trainoro/City Look/Build Town (then Bake Site Lighting)")]
        public static void BuildTown() => BuildCitySites("smalltown");

        public static void BuildAndBakeTown() => BuildAndBakeCitySites("smalltown");

        [MenuItem("Trainoro/City Look/Build Suburb (then Bake Site Lighting)")]
        public static void BuildSuburb() => BuildCitySites("suburb");

        public static void BuildAndBakeSuburb() => BuildAndBakeCitySites("suburb");

        [MenuItem("Trainoro/City Look/Build Campus (then Bake Site Lighting)")]
        public static void BuildCampus() => BuildCitySites("unitown");

        public static void BuildAndBakeCampus() => BuildAndBakeCitySites("unitown");

        [MenuItem("Trainoro/City Look/Build City (then Bake Site Lighting)")]
        public static void BuildCity() => BuildCitySites("city");

        public static void BuildAndBakeCity() => BuildAndBakeCitySites("city");

        [MenuItem("Trainoro/City Look/Build Crown Bay (then Bake Site Lighting)")]
        public static void BuildCrown() => BuildCitySites("crownbay");

        public static void BuildAndBakeCrown() => BuildAndBakeCitySites("crownbay");

        static void BuildCitySites(string locality)
        {
            if (SceneManagerPath() != MainScenePath) EditorSceneManager.OpenScene(MainScenePath);
            AssetDatabase.Refresh();
            foreach (var s in SiteSpecs) if (s.locality == locality) BuildSite(s);
        }

        static string SceneManagerPath() => EditorSceneManager.GetActiveScene().path;

        static void BuildAndBakeCitySites(string locality)
        {
            BuildCitySites(locality);
            _siteBakesDone = () => EditorApplication.delayCall += () => EditorApplication.Exit(0);
            BakeSites(SiteSpecs.Where(s => s.locality == locality).Select(s => s.ScenePath).ToList());
        }

        // ------------------------------------------------------------------ Materials

        /// <summary>The theme's slots: the first hall's shared materials where the look is the same, own ones for front and floor.</summary>
        static void CityThemeMaterials(SiteTheme t)
        {
            CityMaterials();
            CityPicture(TM(t, "Front"), t.city.front, new Vector2(1f / 4f, 1f / 8f), 1f, true, 1024);
            CityPicture(TM(t, "Floor"), t.city.floorTex, Vector2.one / t.city.floorTile, 0.45f, false, t.city.floorTex == "T_CityFloor" ? 1024 : 512);
            _mats[TM(t, "Floor")].SetColor("_BaseColor", t.city.floorTint);
            _mats[TM(t, "Facade")] = _mats["Facade"];
            _mats[TM(t, "Roof")] = _mats["Grass"];
            _mats[TM(t, "Wall")] = _mats["Wall"];
            _mats[TM(t, "Wainscot")] = _mats["Wainscot"];
            _mats[TM(t, "Trim")] = _mats["White"];
            _mats[TM(t, "Line")] = _mats["CityLine_" + t.city.accent] = Mat("CityLine_" + t.city.accent, CityPlain(t.city.accent), 0.4f);
            _mats[TM(t, "WindowInside")] = Mat(TM(t, "WindowInside"), t.windowInside, 0.6f, 0f, false, t.windowInside * 0.35f);
            _mats["CityWindow"] = Mat("CityWindow", new Color(0.13f, 0.21f, 0.29f), 0.92f);
        }

        static Color CityPlain(CityColour c) => c == CityColour.Blue ? new Color(0.07f, 0.27f, 0.7f) : c == CityColour.Teal ? new Color(0.1f, 0.6f, 0.58f) : new Color(0.93f, 0.4f, 0.1f);

        /// <summary>"CityBuilt": the colour picture for whole buildings. Its own material, because "City" casts no shadows (street objects).</summary>
        static void CityLandMaterials()
        {
            var built = Mat("CityBuilt", Color.white, 1f);
            built.CopyPropertiesFromMaterial(_mats["City"]);
            EditorUtility.SetDirty(built);
            _mats["CityBuilt"] = built;
        }

        /// <summary>What <see cref="RoomsView"/> needs to build the walls in the new look.</summary>
        static void CitySiteRooms(RoomsView rooms, SiteTheme t)
        {
            rooms.cityMaterial = _mats["City"];
            rooms.hallFrontMaterial = _mats[TM(t, "Front")];
            rooms.hallGlassMaterial = _mats["CityWindow"];
            rooms.facadePlinthMaterial = null;
        }

        // ------------------------------------------------------------------ Roofs

        static void CitySiteRoof(FacadeCutaway.Wing wing, Transform parent, SiteSpec s, SiteTheme t)
        {
            const float o = FacadeT;
            var r = new Rect(-s.w / 2f - o, -s.d / 2f - o, s.w + 2f * o, s.d + 2f * o);
            if (t.city.roof == CityRoofShape.Barrels) BarrelRoof(wing, parent, "Site_" + s.Key, r, s.h, t.city.accent);
            else if (t.city.roof == CityRoofShape.Ribbon) RibbonRoof(wing, parent, "Site_" + s.Key, r, s.h + ParapetHeight, t.city.accent);
            else if (t.city.roof == CityRoofShape.Terraces) TerraceRoof(wing, parent, "Site_" + s.Key, r, s.h + ParapetHeight, t.city.accent);
            else if (t.city.roof == CityRoofShape.Petals) PetalRoof(wing, parent, "Site_" + s.Key, r, s.h + ParapetHeight, t.city.accent);
            else if (t.city.roof == CityRoofShape.DoubleWave) DoubleWaveRoof(wing, parent, "Site_" + s.Key, r, s.h + ParapetHeight, t.city.accent);
            else PebbleRoof(wing, parent, "Site_" + s.Key, r, s.h + ParapetHeight, t.city.accent);
        }

        /// <summary>
        /// The suburb roof: a glass band round the top of the hall with two ribbons winding round it, a white one and one in the club's
        /// colour, crossing each other; above them a pale roof with a turquoise ring and one big round skylight.
        /// </summary>
        static void RibbonRoof(FacadeCutaway.Wing wing, Transform parent, string name, Rect r, float wallTop, CityColour accent)
        {
            const float low = 5.5f, over = 1.4f, radius = 4.5f; // the round corner still covers the walls' square one
            float top = wallTop + 1.1f;
            var c = r.center;
            var line = RoundRect(r.xMin - over, r.xMax + over, r.yMin - over, r.yMax + over, radius, 9);
            var path = new List<Vector2>();
            for (int i = 0; i < line.Count; i++)
            {
                // Long sides in pieces of about 1.2 m, so the ribbons can swing.
                var a = line[i]; var b = line[(i + 1) % line.Count]; int k = Mathf.Max(1, Mathf.RoundToInt(Vector2.Distance(a, b) / 1.2f));
                for (int j = 0; j < k; j++) path.Add(Vector2.Lerp(a, b, j / (float)k));
            }
            int n = path.Count;
            var normal = new Vector2[n]; var along = new float[n]; float length = 0f;
            for (int i = 0; i < n; i++)
            {
                var d = (path[(i + 1) % n] - path[(i + n - 1) % n]).normalized; normal[i] = new Vector2(d.y, -d.x);
                along[i] = length; length += Vector2.Distance(path[i], path[(i + 1) % n]);
            }
            Vector3 At(int i, float o, float y) { var q = path[i % n] + normal[i % n] * o; return new Vector3(q.x, y, q.y); }
            Vector3 Out(int i) => new Vector3(normal[i % n].x, 0f, normal[i % n].y);
            var m = new CityMesh { Colour = CityColour.Glass };
            m.Grid(n, 2, (i, k) => At(i, 0f, k == 0 ? low : top - 0.2f), (i, k) => Out(i));
            m.Colour = CityColour.White;
            for (float u = 0f; u < length; u += 1.55f)
            {
                int i = 0; while (i < n - 1 && along[i + 1] <= u) i++;
                var p = Vector2.Lerp(path[i], path[(i + 1) % n], (u - along[i]) / Vector2.Distance(path[i], path[(i + 1) % n])) + normal[i] * 0.06f; var s = new Vector2(-normal[i].y, normal[i].x) * 0.05f;
                m.Quad(new Vector3(p.x - s.x, low, p.y - s.y), new Vector3(p.x + s.x, low, p.y + s.y), new Vector3(p.x + s.x, top - 0.3f, p.y + s.y), new Vector3(p.x - s.x, top - 0.3f, p.y - s.y), Out(i));
            }
            // The underside, from the band back to the wall.
            m.Colour = CityColour.Shell;
            var wall = Rect.MinMaxRect(r.xMin + 0.2f, r.yMin + 0.2f, r.xMax - 0.2f, r.yMax - 0.2f);
            m.Grid(n, 2, (i, k) => k == 0 ? At(i, 0.02f, low) : new Vector3(Mathf.Clamp(path[i % n].x, wall.xMin, wall.xMax), low, Mathf.Clamp(path[i % n].y, wall.yMin, wall.yMax)), (i, k) => Vector3.down);
            m.Colour = accent;
            m.Grid(n, 3, (i, k) => At(i, k == 0 ? 0f : k == 1 ? 0.16f : 0f, k == 0 ? low - 0.02f : k == 1 ? low + 0.06f : low + 0.16f), (i, k) => Out(i));
            // Two ribbons, half a wave apart.
            void Ribbon(CityColour colour, float height, float bulge, float phase)
            {
                float mid = (low + top) / 2f + 0.05f, swing = (top - low - height) / 2f - 0.3f;
                var section = new (float o, float y)[] { (0f, -0.5f), (0.7f, -0.46f), (1f, -0.3f), (1f, 0.3f), (0.7f, 0.46f), (0f, 0.5f) };
                m.Colour = colour;
                m.Grid(n, section.Length, (i, k) =>
                {
                    float w = mid + swing * Mathf.Sin(Mathf.PI * 4f * along[i % n] / length + phase);
                    return At(i, section[k].o * bulge, w + section[k].y * height);
                }, (i, k) => Out(i));
            }
            Ribbon(CityColour.White, 1.05f, 0.34f, 0.6f);
            Ribbon(accent, 1.25f, 0.52f, 0.6f + Mathf.PI);
            // The white edge, the pale roof, a turquoise ring.
            m.Colour = CityColour.White;
            var rim = new (float o, float y)[] { (0f, -0.45f), (0.3f, -0.38f), (0.42f, -0.12f), (0.3f, 0.14f), (0f, 0.22f), (-0.45f, 0.12f) };
            m.Grid(n, rim.Length, (i, k) => At(i, rim[k].o, top + rim[k].y), (i, k) => Out(i));
            Vector3 Roof(int i, float s) { var e = path[i % n] - normal[i % n] * 0.45f; var q = Vector2.Lerp(c, e, s); return new Vector3(q.x, top + 0.12f + 0.35f * (1f - s * s), q.y); }
            m.Colour = CityColour.Light;
            m.Grid(n, 4, (i, k) => Roof(i, k == 0 ? 1f : k == 1 ? 0.8f : k == 2 ? 0.45f : 0.001f), (i, k) => Vector3.up);
            m.Colour = CityColour.Teal;
            m.Grid(n, 2, (i, k) => Roof(i, k == 0 ? 0.86f : 0.82f) + Vector3.up * 0.05f, (i, k) => Vector3.up);
            BigRoofLight(m, new Vector3(c.x, top + 0.42f, c.y), r.height * 0.27f);
            wing.roofs.Add(m.Save(parent, "Wave_" + name, UnityEngine.Rendering.ShadowCastingMode.TwoSided));
        }

        /// <summary>One round skylight, several metres across: a thick white ring and a flat glass dome with ribs.</summary>
        static void BigRoofLight(CityMesh m, Vector3 at, float radius)
        {
            const int n = 32;
            Vector3 P(int i, float q, float y) { float a = i * Mathf.PI * 2f / n; return at + new Vector3(Mathf.Cos(a) * q, y, Mathf.Sin(a) * q); }
            m.Colour = CityColour.White;
            var ring = new (float o, float y)[] { (0.45f, -0.3f), (0.45f, 0.12f), (0.25f, 0.34f), (0f, 0.34f), (-0.12f, 0.18f) };
            m.Grid(n, ring.Length, (i, k) => P(i, radius + ring[k].o, ring[k].y), (i, k) => P(i, 1f, 0f) - at);
            float Dome(float s) => 0.18f + radius * 0.2f * (1f - s * s);
            m.Colour = CityColour.Sky;
            m.Grid(n, 5, (i, k) => { float s = 1f - k * 0.2499f; return P(i, (radius - 0.1f) * s, Dome(s)); }, (i, k) => Vector3.up);
            m.Colour = CityColour.White;
            for (int i = 0; i < n; i += 4)
                for (int k = 0; k < 3; k++)
                {
                    float s0 = 1f - k * 0.25f, s1 = 1f - (k + 1) * 0.25f; var side = Vector3.Cross(Vector3.up, P(i, 1f, 0f) - at) * 0.05f;
                    Vector3 a = P(i, (radius - 0.1f) * s0, Dome(s0) + 0.03f), b = P(i, (radius - 0.1f) * s1, Dome(s1) + 0.03f);
                    m.Quad(a - side, a + side, b + side, b - side, Vector3.up);
                }
        }

        /// <summary>
        /// The campus roof: three round-edged storeys, each pushed sideways. The lowest is a planted ledge round the hall, the middle one
        /// covers it, the top one is a small glass pavilion with a planted roof. Dark glass with timber slats between them.
        /// </summary>
        static void TerraceRoof(FacadeCutaway.Wing wing, Transform parent, string name, Rect r, float wallTop, CityColour accent)
        {
            const float low = 5.5f, rim = 0.95f, step = 2.4f;
            var m = new CityMesh();
            var wall = Rect.MinMaxRect(r.xMin + 0.2f, r.yMin + 0.2f, r.xMax - 0.2f, r.yMax - 0.2f);
            // An outline: points and outward normals.
            (Vector2[] p, Vector2[] n) Line(float x0, float x1, float z0, float z1, float radius)
            {
                var line = RoundRect(x0, x1, z0, z1, radius, 6); var p = new List<Vector2>();
                for (int i = 0; i < line.Count; i++)
                {
                    var a = line[i]; var b = line[(i + 1) % line.Count]; int k = Mathf.Max(1, Mathf.RoundToInt(Vector2.Distance(a, b) / step));
                    for (int j = 0; j < k; j++) p.Add(Vector2.Lerp(a, b, j / (float)k));
                }
                var n = new Vector2[p.Count];
                for (int i = 0; i < n.Length; i++) { var d = (p[(i + 1) % n.Length] - p[(i + n.Length - 1) % n.Length]).normalized; n[i] = new Vector2(d.y, -d.x); }
                return (p.ToArray(), n);
            }
            Vector2 InWall(Vector2 q) => new Vector2(Mathf.Clamp(q.x, wall.xMin, wall.xMax), Mathf.Clamp(q.y, wall.yMin, wall.yMax));
            // The edge of a storey: coloured line below, thick round white rim.
            void Edge((Vector2[] p, Vector2[] n) l, float y, CityColour line)
            {
                int c = l.p.Length;
                Vector3 At(int i, float o, float h) { var q = l.p[i % c] + l.n[i % c] * o; return new Vector3(q.x, y + h, q.y); }
                Vector3 Out(int i) => new Vector3(l.n[i % c].x, 0f, l.n[i % c].y);
                m.Colour = line;
                m.Grid(c, 3, (i, k) => At(i, k == 0 ? -0.5f : k == 1 ? -0.42f : -0.12f, k == 0 ? 0.02f : k == 1 ? -0.1f : 0.04f), (i, k) => Vector3.down);
                m.Colour = CityColour.White;
                var s = new (float o, float h)[] { (-0.2f, 0f), (0f, 0.22f), (0f, 0.7f), (-0.2f, rim), (-0.55f, rim) , (-0.6f, rim - 0.18f) };
                m.Grid(c, s.Length, (i, k) => At(i, s[k].o, s[k].h), (i, k) => Out(i));
            }
            // Hedges on the ledge, for part of the way round.
            void Hedge((Vector2[] p, Vector2[] n) l, float y, System.Func<int, bool> on)
            {
                int c = l.p.Length, first = -1; m.Colour = CityColour.Green;
                for (int s = 0; s < c; s++) if (on(s) && !on((s + c - 1) % c)) { first = s; break; }
                if (first < 0) return;
                int count = 0; while (count < c && on((first + count) % c)) count++;
                if (count < 3) return;
                m.Grid(count, 4, (i, k) =>
                {
                    int j = (first + i) % c; bool end = i == 0 || i == count - 1;
                    float h = end ? 0.05f : 0.5f + 0.16f * Mathf.Sin(j * 2.1f), wide = 0.42f + 0.08f * Mathf.Sin(j * 1.3f);
                    var q = l.p[j] - l.n[j] * (1.05f + (k == 0 ? -wide : k == 1 ? -wide * 0.6f : k == 2 ? wide * 0.6f : wide));
                    return new Vector3(q.x, y + (k == 1 || k == 2 ? h : -0.1f), q.y);
                }, (i, k) => Vector3.up, false);
            }
            // Dark glass on an outline, timber slats before it.
            void Glass((Vector2[] p, Vector2[] n) l, float y0, float y1, float gap)
            {
                int c = l.p.Length;
                m.Colour = CityColour.Glass;
                m.Grid(c, 2, (i, k) => new Vector3(l.p[i % c].x, k == 0 ? y0 : y1, l.p[i % c].y), (i, k) => new Vector3(l.n[i % c].x, 0f, l.n[i % c].y));
                m.Colour = CityColour.Wood; float u = 0f; int count = 0;
                for (int i = 0; i < c; i++)
                {
                    var a = l.p[i]; var b = l.p[(i + 1) % c]; float len = Vector2.Distance(a, b); var d = (b - a) / len; var o = new Vector2(d.y, -d.x);
                    for (; u < len; u += gap)
                    {
                        if (count++ % 11 > 7) continue;
                        var q = a + d * u + o * 0.06f; var e = d * 0.09f; var no = new Vector3(o.x, 0f, o.y);
                        m.Quad(new Vector3(q.x - e.x, y0, q.y - e.y), new Vector3(q.x + e.x, y0, q.y + e.y), new Vector3(q.x + e.x, y1, q.y + e.y), new Vector3(q.x - e.x, y1, q.y - e.y), no);
                    }
                    u -= len;
                }
            }
            CityColour second = accent == CityColour.Orange ? CityColour.Blue : CityColour.Orange;

            // 1: the ledge round the hall, wider towards the car side.
            var a1 = Line(r.xMin - 2.5f, r.xMax + 1.9f, r.yMin - 2.6f, r.yMax + 1.7f, 5f); int c1 = a1.p.Length;
            float f1 = low + rim - 0.18f, y2 = wallTop + 0.25f, f2 = y2 + rim - 0.18f, y3 = f2 + 1.9f;
            m.Colour = CityColour.Shell;
            m.Grid(c1, 2, (i, k) => { var q = k == 0 ? a1.p[i % c1] - a1.n[i % c1] * 0.2f : InWall(a1.p[i % c1]); return new Vector3(q.x, low, q.y); }, (i, k) => Vector3.down);
            Edge(a1, low, accent);
            m.Colour = CityColour.Light;
            m.Grid(c1, 2, (i, k) => { var q = k == 0 ? a1.p[i % c1] - a1.n[i % c1] * 0.6f : InWall(a1.p[i % c1]); return new Vector3(q.x, f1, q.y); }, (i, k) => Vector3.up);
            Hedge(a1, f1, i => a1.n[i].y < 0.35f && a1.n[i].x < 0.8f);
            Glass(Line(r.xMin - 0.55f, r.xMax + 0.55f, r.yMin - 0.55f, r.yMax + 0.55f, 1.6f), f1, y2 + 0.05f, 0.8f);
            // 2: over the whole hall, pushed the other way.
            var a2 = Line(r.xMin - 1.2f, r.xMax + 1.7f, r.yMin - 1.2f, r.yMax + 1.5f, 3.8f); int c2 = a2.p.Length; var mid = r.center;
            m.Colour = CityColour.Shell;
            m.Grid(c2, 2, (i, k) => { var q = k == 0 ? a2.p[i % c2] - a2.n[i % c2] * 0.2f : InWall(a2.p[i % c2]); return new Vector3(q.x, y2, q.y); }, (i, k) => Vector3.down);
            Edge(a2, y2, second);
            m.Colour = CityColour.Light;
            m.Grid(c2, 2, (i, k) => { var q = k == 0 ? a2.p[i % c2] - a2.n[i % c2] * 0.6f : mid; return new Vector3(q.x, f2, q.y); }, (i, k) => Vector3.up);
            Hedge(a2, f2, i => a2.n[i].y < 0.2f && a2.n[i].x < 0.6f);
            // 3: the pavilion, off the middle.
            float hx = r.width * 0.29f, hz = r.height * 0.3f; var at = mid + new Vector2(r.width * 0.12f, r.height * 0.08f);
            var a3 = Line(at.x - hx - 0.9f, at.x + hx + 0.9f, at.y - hz - 0.9f, at.y + hz + 0.9f, 3f); int c3 = a3.p.Length;
            Glass(Line(at.x - hx, at.x + hx, at.y - hz, at.y + hz, 2.3f), f2, y3 + 0.05f, 0.8f);
            m.Colour = CityColour.Shell;
            m.Grid(c3, 2, (i, k) => { var q = a3.p[i % c3] - a3.n[i % c3] * (k == 0 ? 0.2f : 1.3f); return new Vector3(q.x, y3, q.y); }, (i, k) => Vector3.down);
            Edge(a3, y3, accent);
            foreach (var s in new[] { -0.45f, 0.45f }) RoofLight(m, new Vector3(at.x + s * hx, y3 + rim + 0.1f, at.y), 0.95f);
            wing.roofs.Add(m.Save(parent, "Wave_" + name, UnityEngine.Rendering.ShadowCastingMode.TwoSided));
            var green = new CityMesh { Material = "Grass" };
            green.Grid(c3, 4, (i, k) =>
            {
                float s = k == 0 ? 1f : k == 1 ? 0.7f : k == 2 ? 0.35f : 0.001f; var q = Vector2.Lerp(at, a3.p[i % c3] - a3.n[i % c3] * 0.58f, s);
                return new Vector3(q.x, y3 + rim - 0.12f + 0.3f * (1f - s * s), q.y);
            }, (i, k) => Vector3.up);
            wing.roofs.Add(green.Save(parent, "Hump_" + name, UnityEngine.Rendering.ShadowCastingMode.TwoSided));
        }

        /// <summary>
        /// The city roof: two white waves above each other. The lower one, with the club's line of colour, rises where the upper one
        /// dips; dark glass between them, a planted roof with three skylights on top, a round glass tower at the street corner.
        /// </summary>
        static void DoubleWaveRoof(FacadeCutaway.Wing wing, Transform parent, string name, Rect r, float wallTop, CityColour accent)
        {
            const float low = 5.5f, over = 1.5f;
            var c = r.center; float hx = r.width / 2f + over, hz = r.height / 2f + over;
            var line = RoundRect(c.x - hx, c.x + hx, c.y - hz, c.y + hz, 4.2f, 8); var path = new List<Vector2>();
            for (int i = 0; i < line.Count; i++)
            {
                var a = line[i]; var b = line[(i + 1) % line.Count]; int k = Mathf.Max(1, Mathf.RoundToInt(Vector2.Distance(a, b) / 1.6f));
                for (int j = 0; j < k; j++) path.Add(Vector2.Lerp(a, b, j / (float)k));
            }
            int n = path.Count; var normal = new Vector2[n]; var u = new float[n]; float length = 0f;
            for (int i = 0; i < n; i++)
            {
                var d = (path[(i + 1) % n] - path[(i + n - 1) % n]).normalized; normal[i] = new Vector2(d.y, -d.x);
                u[i] = length; length += Vector2.Distance(path[i], path[(i + 1) % n]);
            }
            for (int i = 0; i < n; i++) u[i] *= Mathf.PI * 2f / length;
            var wall = Rect.MinMaxRect(r.xMin + 0.2f, r.yMin + 0.2f, r.xMax - 0.2f, r.yMax - 0.2f);
            Vector3 At(int i, float o, float y) { var q = path[i % n] + normal[i % n] * o; return new Vector3(q.x, y, q.y); }
            Vector3 Wall(int i, float y) { var q = path[i % n]; return new Vector3(Mathf.Clamp(q.x, wall.xMin, wall.xMax), y, Mathf.Clamp(q.y, wall.yMin, wall.yMax)); }
            Vector3 Out(int i) => new Vector3(normal[i % n].x, 0f, normal[i % n].y);
            float roof = wallTop + 0.85f, room = wallTop - low;
            float Swing(int i) => Mathf.Sin(2f * u[i % n] + 0.4f);
            float Lo1(int i) => low + 0.02f + 0.3f * room * (0.5f + 0.5f * Swing(i));
            float Hi1(int i) => Lo1(i) + 1.35f + 0.25f * Mathf.Sin(u[i % n] + 1f);
            float Lo2(int i) => wallTop + 0.1f - 0.42f * Swing(i) + 0.14f * Mathf.Sin(3f * u[i % n]);
            float Hi2(int i) => Mathf.Max(Lo2(i) + 1.15f, roof + 0.35f) + 0.2f * Mathf.Sin(u[i % n] - 0.8f);
            var m = new CityMesh();
            void Wave(System.Func<int, float> lo, System.Func<int, float> hi, float shift, float back)
            {
                var s = new (float o, float h)[] { (-0.7f, 0f), (-0.2f, 0f), (0f, 0.1f), (0.06f, 0.5f), (0f, 0.8f), (-0.2f, 0.97f), (-0.5f, 1f), (-back, 0.86f) };
                m.Colour = CityColour.White;
                m.Grid(n, s.Length, (i, k) => At(i, s[k].o + shift, Mathf.Lerp(lo(i), hi(i), s[k].h)), (i, k) => Out(i));
            }
            // Lower wave: underside back to the wall, line of colour, top back to the glass.
            m.Colour = CityColour.Shell;
            m.Grid(n, 2, (i, k) => k == 0 ? At(i, -0.65f, Lo1(i)) : Wall(i, Lo1(i)), (i, k) => Vector3.down);
            Wave(Lo1, Hi1, 0f, 0.95f);
            m.Colour = accent;
            m.Grid(n, 4, (i, k) => At(i, k == 0 ? -0.42f : k == 1 ? -0.34f : k == 2 ? -0.08f : 0f, Lo1(i) + (k == 0 ? 0.01f : k == 1 ? -0.09f : k == 2 ? -0.08f : 0.08f)), (i, k) => Vector3.down);
            // Glass with white bars between the waves.
            m.Colour = CityColour.Glass;
            m.Grid(n, 2, (i, k) => At(i, -0.85f, k == 0 ? Lo1(i) + 0.3f : Lo2(i) + 0.3f), (i, k) => Out(i));
            m.Colour = CityColour.White;
            for (int i = 0; i < n; i++)
            {
                if (Lo2(i) - Hi1(i) < 0.15f) continue;
                var t = new Vector3(-normal[i].y, 0f, normal[i].x) * 0.05f; Vector3 a = At(i, -0.79f, Hi1(i) - 0.3f), b = At(i, -0.79f, Lo2(i) + 0.1f);
                m.Quad(a - t, a + t, b + t, b - t, Out(i));
            }
            // Upper wave, a little further in.
            m.Colour = CityColour.Shell;
            m.Grid(n, 2, (i, k) => k == 0 ? At(i, -0.9f, Lo2(i)) : Wall(i, Lo2(i)), (i, k) => Vector3.down);
            Wave(Lo2, Hi2, -0.25f, 0.85f);
            // Inside it a dark gutter, then the plants.
            m.Colour = CityColour.Charcoal;
            m.Grid(n, 3, (i, k) => k == 0 ? At(i, -0.95f, Mathf.Lerp(Lo2(i), Hi2(i), 0.78f)) : At(i, k == 1 ? -1.14f : -1.6f, roof), (i, k) => Vector3.up);
            foreach (var (x, z, q) in new[] { (-0.27f, 0.05f, 0.105f), (0.03f, -0.08f, 0.075f), (0.29f, 0.07f, 0.095f) })
                RoofLight(m, new Vector3(c.x + x * r.width, roof + 0.2f, c.y + z * r.height), q * r.height);
            // The corner tower grows out of the building's corner, above the rooms. What would stand inside the hall is pushed into the wall.
            var at = new Vector2(r.xMin - 0.75f, r.yMin - 0.75f); const int nt = 24;
            Vector3 Outside(float x, float y, float z)
            {
                float dx = x - wall.xMin, dz = z - wall.yMin;
                if (y < wallTop && dx > 0f && dz > 0f) { if (dx < dz) x = wall.xMin; else z = wall.yMin; }
                return new Vector3(x, y, z);
            } float up = wallTop + 0.9f;
            void Ring(CityColour colour, Vector3 face, params (float q, float y)[] s)
            {
                m.Colour = colour;
                m.Grid(nt, s.Length, (i, k) => { float a = i * Mathf.PI * 2f / nt; return Outside(at.x + Mathf.Cos(a) * s[k].q, s[k].y, at.y + Mathf.Sin(a) * s[k].q); },
                    (i, k) => face == Vector3.zero ? new Vector3(Mathf.Cos(i * Mathf.PI * 2f / nt), 0f, Mathf.Sin(i * Mathf.PI * 2f / nt)) : face);
            }
            Ring(CityColour.Shell, Vector3.down, (0.001f, low + 0.02f), (1.8f, low + 0.06f), (2.6f, low + 0.28f));
            Ring(accent, Vector3.zero, (2.6f, low + 0.28f), (2.7f, low + 0.38f), (2.62f, low + 0.5f));
            Ring(CityColour.Glass, Vector3.zero, (2.58f, low + 0.45f), (2.58f, up));
            m.Colour = CityColour.White;
            for (int i = 0; i < nt; i += 2)
            {
                float a = i * Mathf.PI * 2f / nt; var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); var t = new Vector3(-d.z, 0f, d.x) * 0.05f; var b = new Vector3(at.x, 0f, at.y) + d * 2.62f;
                if (b.x > wall.xMin && b.z > wall.yMin) continue;
                m.Quad(b - t + Vector3.up * (low + 0.5f), b + t + Vector3.up * (low + 0.5f), b + t + Vector3.up * up, b - t + Vector3.up * up, d);
            }
            Ring(CityColour.White, Vector3.zero, (2.5f, up - 0.05f), (2.9f, up - 0.02f), (3.02f, up + 0.2f), (2.8f, up + 0.6f), (2f, up + 1.05f), (1f, up + 1.25f), (0.001f, up + 1.3f));
            wing.roofs.Add(m.Save(parent, "Wave_" + name, UnityEngine.Rendering.ShadowCastingMode.TwoSided));
            var green = new CityMesh { Material = "Grass" };
            green.Grid(n, 4, (i, k) =>
            {
                float s = k == 0 ? 1f : k == 1 ? 0.7f : k == 2 ? 0.35f : 0.001f; var e = path[i % n] - normal[i % n] * 1.45f; var q = Vector2.Lerp(c, e, s);
                return new Vector3(q.x, roof - 0.04f + 0.28f * (1f - s * s), q.y); // its edge dips under the gutter: no sunlight through the joint
            }, (i, k) => Vector3.up);
            wing.roofs.Add(green.Save(parent, "Hump_" + name, UnityEngine.Rendering.ShadowCastingMode.TwoSided));
        }

        /// <summary>
        /// The town roof: three round-cornered tubes side by side across the hall, the middle one higher, longer and in the club's
        /// colour, the outer two planted. Their glass ends stand in front of the long walls, above the rooms.
        /// </summary>
        static void BarrelRoof(FacadeCutaway.Wing wing, Transform parent, string name, Rect r, float h, CityColour accent)
        {
            const float low = 5.5f, over = 1.1f, foot = 1.4f, rim = 0.42f;
            const int arc = 7;
            float ceiling = h + 0.12f, x0 = r.xMin - over, x1 = r.xMax + over, side = (x1 - x0) * 0.318f; // nothing of the roof below the ceiling, inside the walls
            var m = new CityMesh();
            var green = new CityMesh { Material = "Grass" };
            for (int b = 0; b < 3; b++)
            {
                bool mid = b == 1;
                float a = b == 0 ? x0 : mid ? x0 + side : x1 - side, e = b == 0 ? x0 + side : mid ? x1 - side : x1;
                float bow = mid ? 2.3f : 1.7f, top = ceiling + bow + (mid ? 0.7f : 0f), z0 = r.yMin - over - (mid ? 0.7f : 0f), z1 = r.yMax + over + (mid ? 0.7f : 0f);

                // The tube's outline, anticlockwise from the bottom right corner.
                var ring = new List<(Vector2 p, Vector2 n)>();
                void Corner(List<(Vector2, Vector2)> to, float cx, float cy, float q, float start)
                {
                    for (int i = 0; i < arc; i++) { float w = (start + 90f * i / (arc - 1)) * Mathf.Deg2Rad; var d = new Vector2(Mathf.Cos(w), Mathf.Sin(w)); to.Add((new Vector2(cx, cy) + d * q, d)); }
                }
                Corner(ring, e - foot, low + foot, foot, -90f); Corner(ring, e - bow, top - bow, bow, 0f); Corner(ring, a + bow, top - bow, bow, 90f); Corner(ring, a + foot, low + foot, foot, 180f);
                // Along the hall: the outer sides come down round the walls, the inner ones end on the ceiling.
                var shell = new List<(Vector2 p, Vector2 n)>();
                if (b == 2) Corner(shell, e - foot, low + foot, foot, -90f); else shell.Add((new Vector2(e, ceiling), Vector2.right));
                Corner(shell, e - bow, top - bow, bow, 0f); Corner(shell, a + bow, top - bow, bow, 90f);
                if (b == 0) Corner(shell, a + foot, low + foot, foot, 180f); else shell.Add((new Vector2(a, ceiling), Vector2.left));

                m.Colour = mid ? accent : CityColour.White;
                float in0 = r.yMin + 0.05f, in1 = r.yMax - 0.05f;
                m.Grid(shell.Count, 2, (i, k) => new Vector3(shell[i].p.x, shell[i].p.y, k == 0 ? in0 : in1), (i, k) => new Vector3(shell[i].n.x, shell[i].n.y, 0f), false);
                foreach (var (front, back, d) in new[] { (z0, in0, 1f), (z1, in1, -1f) })
                {
                    // A thick, soft rim, then the glass set back in it.
                    m.Colour = mid ? accent : CityColour.White;
                    float glass = (d > 0f ? r.yMin : r.yMax) - d * 0.12f;
                    var section = new (float o, float z)[] { (0f, back), (0f, front + d * 0.16f), (0.05f, front + d * 0.04f), (0.18f, front), (0.32f, front + d * 0.03f), (rim, front + d * 0.16f), (rim, glass) };
                    m.Grid(ring.Count, section.Length, (i, k) => { var q = ring[i].p - ring[i].n * section[k].o; return new Vector3(q.x, q.y, section[k].z); }, (i, k) => new Vector3(0f, 0f, -d));
                    m.Colour = CityColour.Glass;
                    var c = new Vector2((a + e) / 2f, (low + top) / 2f);
                    m.Grid(ring.Count, 2, (i, k) => { var q = k == 0 ? ring[i].p - ring[i].n * rim : c; return new Vector3(q.x, q.y, glass); }, (i, k) => new Vector3(0f, 0f, -d));
                    m.Colour = CityColour.White;
                    int bars = Mathf.RoundToInt((e - a) / 1.6f);
                    for (int i = 1; i < bars; i++)
                    {
                        float x = Mathf.Lerp(a, e, i / (float)bars), z = glass - d * 0.05f, dx = Mathf.Min(x - a, e - x);
                        float hi = top - rim - (dx < bow ? bow - Mathf.Sqrt(bow * bow - (bow - dx) * (bow - dx)) : 0f), lo = low + rim + (dx < foot ? foot - Mathf.Sqrt(foot * foot - (foot - dx) * (foot - dx)) : 0f);
                        m.Quad(new Vector3(x - 0.05f, lo, z), new Vector3(x + 0.05f, lo, z), new Vector3(x + 0.05f, hi, z), new Vector3(x - 0.05f, hi, z), new Vector3(0f, 0f, -d));
                    }
                }
                float cx0 = (a + e) / 2f;
                if (mid)
                    for (int i = -1; i <= 1; i++) RoofLight(m, new Vector3(cx0, top, r.center.y + i * r.height * 0.3f), 0.72f);
                else
                {
                    // Planting on the flat of the tube.
                    float hw = (e - a) / 2f - bow + 0.1f, hl = r.height / 2f - 0.6f;
                    var bed = RoundRect(cx0 - hw, cx0 + hw, r.center.y - hl, r.center.y + hl, Mathf.Min(1.1f, hw - 0.05f), 4);
                    m.Colour = CityColour.Shell;
                    var mm = new Vector2(cx0, r.center.y);
                    m.Grid(bed.Count, 3, (i, k) => { var q = bed[i] + (bed[i] - mm).normalized * (k == 0 ? 0.14f : k == 1 ? 0.1f : 0f); return new Vector3(q.x, top + (k == 0 ? -0.05f : 0.16f), q.y); }, (i, k) => { var q = bed[i] - mm; return new Vector3(q.x, 1f, q.y); });
                    green.Grid(bed.Count, 3, (i, k) => { var q = Vector2.Lerp(bed[i], mm, k == 0 ? 0f : k == 1 ? 0.35f : 1f); return new Vector3(q.x, top + (k == 0 ? 0.12f : k == 1 ? 0.3f : 0.36f), q.y); }, (i, k) => Vector3.up);
                }
            }
            // A plate over the ceiling: no sunlight falls through the joints between the tubes.
            m.Colour = CityColour.White;
            m.Quad(new Vector3(r.xMin, ceiling, r.yMin + 0.2f), new Vector3(r.xMax, ceiling, r.yMin + 0.2f), new Vector3(r.xMax, ceiling, r.yMax - 0.2f), new Vector3(r.xMin, ceiling, r.yMax - 0.2f), Vector3.up);
            wing.roofs.Add(m.Save(parent, "Wave_" + name, UnityEngine.Rendering.ShadowCastingMode.TwoSided));
            wing.roofs.Add(green.Save(parent, "Hump_" + name, UnityEngine.Rendering.ShadowCastingMode.TwoSided));
        }

        /// <summary>
        /// The village roof: a soft, uneven oval with a thick white rim and a planted hump, like a pebble lying on the hall. It covers
        /// the walls' square corners and hangs over the plots above the rooms' roofs. <paramref name="wallTop"/>: the parapet it hides.
        /// </summary>
        static void PebbleRoof(FacadeCutaway.Wing wing, Transform parent, string name, Rect r, float wallTop, CityColour accent)
        {
            const float low = 5.5f, radius = 3f;
            float over = 1.1f;
            var c = r.center;
            float hx = r.width / 2f + over, hz = r.height / 2f + over;
            var path = new List<(Vector2 p, Vector2 n)>();
            void Side(Vector2 a, Vector2 b, Vector2 n, float bulge, float peak)
            {
                const int k = 9;
                for (int i = 1; i < k; i++)
                {
                    float u = i / (float)k, w = Mathf.Pow(u, peak);                // the belly sits off the middle: no two sides alike
                    path.Add((Vector2.Lerp(a, b, u) + n * bulge * Mathf.Sin(w * Mathf.PI) * Mathf.Sin(w * Mathf.PI), n));
                }
            }
            void Arc(float sx, float sz, float start)
            {
                var m0 = c + new Vector2(sx * (hx - radius), sz * (hz - radius));
                for (int i = 0; i < 7; i++) { float a = (start + 15f * i) * Mathf.Deg2Rad; var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a)); path.Add((m0 + d * radius, d)); }
            }
            Vector2 Last() => path[path.Count - 1].p;
            Arc(1f, -1f, -90f); Side(Last(), c + new Vector2(hx, hz - radius), Vector2.right, 0.55f, 0.8f);
            Arc(1f, 1f, 0f); Side(Last(), c + new Vector2(-hx + radius, hz), Vector2.up, 0.75f, 1.35f);
            Arc(-1f, 1f, 90f); Side(Last(), c + new Vector2(-hx, -hz + radius), Vector2.left, 0.55f, 1.2f);
            Arc(-1f, -1f, 180f); Side(Last(), c + new Vector2(hx - radius, -hz), Vector2.down, 0.75f, 0.75f);
            int n0 = path.Count;
            // Normals from the bent line itself.
            for (int i = 0; i < n0; i++)
            {
                var d = (path[(i + 1) % n0].p - path[(i + n0 - 1) % n0].p).normalized;
                path[i] = (path[i].p, new Vector2(d.y, -d.x));
            }

            float Angle(Vector2 p) => Mathf.Atan2((p.y - c.y) / hz, (p.x - c.x) / hx);
            float Lo(Vector2 p) => low + 0.1f + 0.1f * Mathf.Sin(2f * Angle(p) + 0.6f);
            float Hi(Vector2 p) => wallTop + 0.62f + 0.3f * Mathf.Sin(Angle(p) - 0.7f);
            var section = new (float o, float h)[] { (-over - 0.6f, 0f), (-0.42f, 0f), (-0.12f, 0.1f), (0f, 0.38f), (-0.05f, 0.68f), (-0.26f, 0.91f), (-0.62f, 1f), (-1f, 0.94f), (-1.12f, 0.84f) };
            var m = new CityMesh { Colour = CityColour.White };
            m.Grid(n0, section.Length, (i, k) =>
            {
                var (p, n) = path[i % n0]; var q = p + n * section[k].o;
                return new Vector3(q.x, Mathf.Lerp(Lo(p), Hi(p), section[k].h), q.y);
            }, (i, k) => { var (_, n) = path[i % n0]; return new Vector3(n.x, 0f, n.y); });
            m.Colour = accent;
            m.Grid(n0, 4, (i, k) =>
            {
                var (p, n) = path[i % n0]; float lo = Lo(p);
                var q = p + n * (k == 0 ? -0.62f : k == 1 ? -0.54f : k == 2 ? -0.34f : -0.24f);
                return new Vector3(q.x, k == 0 ? lo + 0.01f : k == 1 ? lo - 0.1f : k == 2 ? lo - 0.09f : lo + 0.05f, q.y);
            }, (i, k) => { var (_, n) = path[i % n0]; return new Vector3(n.x, -1f, n.y); });

            // The planted hump inside the rim, highest a little off the middle.
            float top = wallTop + 1.55f;
            var peak = c + new Vector2(-0.08f * r.width, 0.06f * r.height);
            var rings = new[] { 1f, 0.82f, 0.6f, 0.36f, 0.12f, 0.001f };
            Vector3 Hump(int i, float s)
            {
                var (p, n) = path[i % n0]; var edge = p - n * 1.05f;
                var q = Vector2.Lerp(peak, edge, s);
                return new Vector3(q.x, Mathf.Lerp(top, Mathf.Lerp(Lo(p), Hi(p), 0.86f), Mathf.Pow(s, 2.2f)), q.y);
            }
            foreach (var (deg, s, q) in new[] { (200f, 0.52f, 1.15f), (20f, 0.42f, 0.8f) })
            {
                int i = Enumerable.Range(0, n0).OrderBy(k => Mathf.Abs(Mathf.DeltaAngle(Angle(path[k].p) * Mathf.Rad2Deg, deg))).First();
                RoofLight(m, Hump(i, s), q);
            }
            wing.roofs.Add(m.Save(parent, "Wave_" + name, UnityEngine.Rendering.ShadowCastingMode.TwoSided));
            var green = new CityMesh { Material = "Grass" };
            green.Grid(n0, rings.Length, (i, k) => Hump(i, rings[k]), (i, k) => Vector3.up);
            wing.roofs.Add(green.Save(parent, "Hump_" + name, UnityEngine.Rendering.ShadowCastingMode.TwoSided));
        }

        // ------------------------------------------------------------------ Ground shapes

        /// <summary>A flat piece of ground with any outline (anticlockwise or not), UVs in metres.</summary>
        static void FlatShape(Transform flat, string name, IReadOnlyList<Vector2> outline, string mat, float lift)
        {
            var mid = Vector2.zero; foreach (var p in outline) mid += p / outline.Count;
            var v = new List<Vector3> { new Vector3(mid.x, GroundTop + lift, mid.y) };
            foreach (var p in outline) v.Add(new Vector3(p.x, GroundTop + lift, p.y));
            var t = new List<int>();
            for (int i = 0; i < outline.Count; i++) AddUp(t, v, 0, 1 + i, 1 + (i + 1) % outline.Count);
            FlatMesh(flat, name, v, t, mat);
        }

        /// <summary>A strip of ground along a line (a path, a kerb); closed: round an outline.</summary>
        static void FlatStrip(Transform flat, string name, IReadOnlyList<Vector2> line, float width, string mat, float lift, bool closed = false, CityColour colour = CityColour.White)
        {
            var v = new List<Vector3>(); var t = new List<int>(); int n = line.Count;
            for (int i = 0; i < n; i++)
            {
                var a = line[closed ? (i + n - 1) % n : Mathf.Max(0, i - 1)]; var b = line[closed ? (i + 1) % n : Mathf.Min(n - 1, i + 1)];
                var d = (b - a).normalized; var s = new Vector2(-d.y, d.x) * (width / 2f);
                foreach (var p in new[] { line[i] - s, line[i] + s }) v.Add(new Vector3(p.x, GroundTop + lift, p.y));
            }
            for (int i = 0; i < (closed ? n : n - 1); i++) { int j = (i + 1) % n; AddUp(t, v, 2 * i, 2 * i + 1, 2 * j + 1); AddUp(t, v, 2 * i, 2 * j + 1, 2 * j); }
            FlatMesh(flat, name, v, t, mat, colour);
        }

        static void AddUp(List<int> t, List<Vector3> v, int a, int b, int c)
        {
            bool up = Vector3.Cross(v[b] - v[a], v[c] - v[a]).y >= 0f;
            t.Add(a); t.Add(up ? b : c); t.Add(up ? c : b);
        }

        static void FlatMesh(Transform flat, string name, List<Vector3> v, List<int> t, string mat, CityColour colour = CityColour.White)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(v); mesh.SetTriangles(t, 0);
            mesh.SetNormals(v.Select(_ => Vector3.up).ToList());
            mesh.SetUVs(0, v.Select(p => mat == "City" ? CityLook.UV(colour) : new Vector2(p.x, p.z)).ToList());
            mesh.RecalculateTangents(); mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(flat, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = _mats[mat];
        }

        /// <summary>A rectangle with round corners.</summary>
        static List<Vector2> RoundRect(float x0, float x1, float z0, float z1, float radius, int k = 6)
        {
            var o = new List<Vector2>();
            foreach (var (x, z, a0) in new[] { (x1 - radius, z0 + radius, -90f), (x1 - radius, z1 - radius, 0f), (x0 + radius, z1 - radius, 90f), (x0 + radius, z0 + radius, 180f) })
                for (int i = 0; i <= k; i++) { float a = (a0 + 90f * i / k) * Mathf.Deg2Rad; o.Add(new Vector2(x + radius * Mathf.Cos(a), z + radius * Mathf.Sin(a))); }
            return o;
        }

        /// <summary>A pond or flower bed: an oval with a wandering edge.</summary>
        static List<Vector2> Blob(float x, float z, float rx, float rz, float seed, float grow = 0f, int n = 28)
        {
            var o = new List<Vector2>();
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n, k = 1f + 0.13f * Mathf.Sin(2f * a + seed) + 0.08f * Mathf.Sin(3f * a + 2f * seed);
                o.Add(new Vector2(x + (rx * k + grow) * Mathf.Cos(a), z + (rz * k + grow) * Mathf.Sin(a)));
            }
            return o;
        }

        /// <summary>A smooth line through the given points.</summary>
        static List<Vector2> Bend(params Vector2[] p)
        {
            var o = new List<Vector2>();
            for (int i = 0; i < p.Length - 1; i++)
            {
                Vector2 a = p[Mathf.Max(0, i - 1)], b = p[i], c = p[i + 1], d = p[Mathf.Min(p.Length - 1, i + 2)];
                for (int j = 0; j < 6; j++) { float t = j / 6f; o.Add(0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t)); }
            }
            o.Add(p[p.Length - 1]);
            return o;
        }

        /// <summary>The club's island: light paving with round corners (every plot stands on it) and a kerb in the club's colour.</summary>
        static void CityPlot(Transform flat, Plot p, CityStyle look)
        {
            const float more = 1.3f;
            FlatShape(flat, "Plot", RoundRect(p.front - more, p.east + more, p.south - more, p.north + more, 4f), "Pavement", 0.012f);
            FlatStrip(flat, "Kerb", RoundRect(p.front - more, p.east + more, p.south - more, p.north + more, 4f), 0.22f, "City", 0.02f, true, look.accent);
        }

        static void LaneMarks(Transform flat, Vector2 a, Vector2 b)
        {
            var d = (b - a).normalized; float len = Vector2.Distance(a, b);
            for (float u = 2f; u < len - 3f; u += 7f) FlatStrip(flat, "LaneMark", new[] { a + d * u, a + d * (u + 2.6f) }, 0.12f, "White", 0.016f);
        }

        // ------------------------------------------------------------------ Neighbours

        static readonly string[] VillageHouses = { "House_Pebble", "House_Barrel", "House_Pod", "House_Pebble_B", "House_Barrel_B", "House_Pod_B" };

        /// <summary>A neighbour building; its street face towards <paramref name="face"/>.</summary>
        static void Built(Transform solid, string model, float x, float z, Vector3 face, float turn = 0f)
        {
            var go = PlaceModel(model, solid, new Vector3(x, GroundTop, z), Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg + turn);
            if (go == null) { Debug.LogError($"[Trainoro] {model} missing: run export_buildings.py -- --write."); return; }
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true)) if (r.sharedMaterial == _mats["City"]) r.sharedMaterial = _mats["CityBuilt"];
        }

        /// <summary>Willow Green, small hall: the lane along the south with cottages beyond it, a green with a pond west of the
        /// entrance, the chapel north-west in its garden, vegetable beds east.</summary>
        static SiteSign ChapelLandscape(Transform land, Transform flat, Transform solid, Plot p)
        {
            Ground(flat, "Grass");
            float laneN = p.south - 5f, laneS = laneN - 6f;
            Flat(flat, "Lane", -80f, 80f, laneS, laneN, "Asphalt", 0.01f);
            Flat(flat, "Walk", -80f, 80f, laneN, laneN + 1.5f, "Pavement", 0.008f);
            LaneMarks(flat, new Vector2(-80f, (laneN + laneS) / 2f), new Vector2(80f, (laneN + laneS) / 2f));
            int ti = 0, n = 0, ci = 0;

            // The green with its pond, and paths that wander.
            FlatShape(flat, "PondEdge", Blob(p.front - 19f, 1.5f, 6.3f, 4.6f, 0.8f, 0.55f), "City", 0.012f);
            FlatShape(flat, "Pond", Blob(p.front - 19f, 1.5f, 6.3f, 4.6f, 0.8f), "Land_Water", 0.018f);
            FlatStrip(flat, "Path", Bend(new Vector2(p.front - 1f, 0f), new Vector2(p.front - 5f, -0.4f), new Vector2(p.front - 9.5f, -4.2f), new Vector2(p.front - 18f, -5.6f), new Vector2(p.front - 28f, -3.5f), new Vector2(p.front - 33f, 3f)), 1.7f, "Pavement", 0.01f);
            FlatStrip(flat, "PathLane", Bend(new Vector2(p.front - 6f, -1f), new Vector2(p.front - 7f, -5f), new Vector2(p.front - 5.5f, laneN + 1f)), 1.7f, "Pavement", 0.009f);
            FlatStrip(flat, "PathChapel", Bend(new Vector2(p.front - 4f, -0.2f), new Vector2(p.front - 8f, 6f), new Vector2(p.front - 17f, p.north + 2f), new Vector2(p.front - 22f, p.north + 11.5f)), 1.7f, "Pavement", 0.009f);
            foreach (var (x, z) in new[] { (-30f, 9f), (-27f, -6.5f), (-12f, 9.5f), (-10f, -8f), (-34f, 0f) })
                Tree(solid, new Vector3(p.front + x + 2f, 0f, z), 0.95f, ti++);
            PlaceModel("Bench_Outdoor", solid, new Vector3(p.front - 19f, GroundTop, -4.3f), 0f);
            PlaceModel("Bench_Outdoor", solid, new Vector3(p.front - 21f, GroundTop, 7.6f), 180f);

            // The chapel, its front to the green, flower beds in a ring round it.
            var cc = new Vector2(p.front - 22f, p.north + 21f);
            Built(solid, "Chapel_Shells", cc.x, cc.y, Vector3.back);
            for (int i = 0; i < 9; i++)
            {
                float a = (-20f + i * 27.5f) * Mathf.Deg2Rad;
                FlatShape(flat, "Bed", Blob(cc.x + 11f * Mathf.Cos(a), cc.y + 1f + 13.5f * Mathf.Sin(a), 1.7f, 1.1f, i, 0f, 12), i % 2 == 0 ? "Land_Field" : "Land_FieldGreen", 0.012f);
            }
            for (int i = 0; i < 5; i++) Tree(solid, new Vector3(cc.x - 14f + i * 7f, 0f, cc.y + 16f), 0.9f, ti++);

            // Houses beyond the lane, facing it, and north of the club: every one turned a little, none the same as its neighbour.
            for (float x = -66f; x < 66f; x += 11.5f)
            {
                Built(solid, VillageHouses[n % 6], x, laneS - 7.2f - (n % 3) * 0.6f, Vector3.forward, (n % 3 - 1) * 5f);
                Hedge(solid, new Vector3(x - 4.6f, 0f, laneS - 1.5f), new Vector3(x - 0.6f, 0f, laneS - 1.5f));
                n++;
            }
            n += 1;
            for (float x = p.front + 4f; x < p.east + 30f; x += 13f)
            {
                Built(solid, VillageHouses[n % 6], x, p.north + 11f + (n % 2) * 1.2f, Vector3.back, (n % 3 - 1) * 6f);
                n++;
            }
            // Vegetable beds east, with round ends, behind a fence.
            float ax = p.east + 6f;
            for (int i = 0; i < 8; i++)
                FlatShape(flat, "Bed", RoundRect(ax + i * 4f, ax + i * 4f + 2.8f, laneN + 3.5f + (i % 3) * 0.8f, p.north - 0.5f - (i % 2) * 1.2f, 1.35f), i % 2 == 0 ? "Land_Field" : "Land_FieldGreen", 0.008f);
            Fence(solid, new Vector3(ax - 1f, 0f, laneN + 2.5f), new Vector3(ax + 33f, 0f, laneN + 2.5f));
            Built(solid, "Greenhouse_Dome", ax + 38f, p.south + 6f, Vector3.left);
            foreach (var x in new[] { -20f, 6f, 30f }) Car(solid, x, laneN - 1.4f, 90f, ci++);
            for (float x = -60f; x < 60f; x += 20f) PlaceModel("LampPost", solid, new Vector3(x, GroundTop, laneN + 0.8f), 180f);
            PlaceModel("BikeRack", solid, new Vector3(p.front - 1.1f, GroundTop, -3.6f), 90f);
            return SiteSignAt(land, solid, new Vector3(p.front - 2.2f, 0f, 3.6f), 90f);
        }

        /// <summary>Willow Green, larger hall: country lane west, car park by the entrance, orchard north, fields with round
        /// corners, a round barn, a farmhouse and a glass dome south-east, conifers along the lane.</summary>
        static SiteSign VillageLandscape(Transform land, Transform flat, Transform solid, Plot p)
        {
            Ground(flat, "Grass");
            float lane1 = p.front - 14f, lane0 = lane1 - 5f;
            Flat(flat, "Lane", lane0, lane1, -75f, 75f, "Asphalt", 0.01f);
            LaneMarks(flat, new Vector2((lane0 + lane1) / 2f, -75f), new Vector2((lane0 + lane1) / 2f, 75f));
            FlatShape(flat, "Lot", RoundRect(lane1 - 2f, p.front - 2.4f, -9f, 7f, 2f), "Asphalt", 0.007f);
            Flat(flat, "Path", p.front - 2.6f, p.front, -1.5f, 1.5f, "Pavement", 0.011f);
            for (float z = -8.3f; z < 7f; z += 2.6f) if (z < -2.5f || z > 3f) Flat(flat, "Bay", lane1 + 0.8f, lane1 + 5.4f, z - 0.05f, z + 0.05f, "White", 0.012f);
            Hedge(solid, new Vector3(lane1 + 1f, 0f, -9.8f), new Vector3(p.front - 2.6f, 0f, -9.8f));
            Hedge(solid, new Vector3(lane1 + 1f, 0f, 7.8f), new Vector3(p.front - 2.6f, 0f, 7.8f));
            int ci = 0;
            foreach (var z in new[] { -7f, -4.4f, 4.7f }) Car(solid, lane1 + 3f, z, 270f, ci++);

            // Orchard north of the hall.
            int ti = 0;
            for (float x = -p.hx + 1f; x <= p.hx - 1f; x += 4.5f)
                for (float z = p.north + 6f; z <= p.north + 22f; z += 4.5f)
                    Tree(solid, new Vector3(x + (ti % 2) * 0.8f, 0f, z), 0.5f, ti++);
            Fence(solid, new Vector3(-p.hx - 1f, 0f, p.north + 3.2f), new Vector3(p.hx + 1f, 0f, p.north + 3.2f));

            // Fields east (wheat and pasture) and west.
            float fx0 = p.east + 7f;
            FlatShape(flat, "Wheat", RoundRect(fx0, fx0 + 45f, -28f, 7.6f, 7f, 8), "Land_Field", 0.006f);
            FlatShape(flat, "Pasture", RoundRect(fx0, fx0 + 45f, 10.4f, 45f, 7f, 8), "Land_FieldGreen", 0.006f);
            FlatStrip(flat, "FieldPath", Bend(new Vector2(p.east + 2f, 9f), new Vector2(fx0 + 12f, 9.2f), new Vector2(fx0 + 30f, 8.7f), new Vector2(fx0 + 50f, 9f)), 1.5f, "Pavement", 0.007f);
            Fence(solid, new Vector3(fx0 + 5f, 0f, 10.6f), new Vector3(fx0 + 41f, 0f, 10.6f));
            FlatShape(flat, "FieldWest", RoundRect(lane0 - 50f, lane0 - 4.5f, -45f, 45f, 8f, 8), "Land_FieldGreen", 0.006f);

            // Farm south-east: the house, the round barn with its silo, a glass dome.
            FlatShape(flat, "Farmyard", RoundRect(p.east + 1f, p.east + 34f, -57f, -33f, 6f), "Pavement", 0.008f);
            FlatStrip(flat, "FarmTrack", Bend(new Vector2(p.east - 1f, p.south - 2f), new Vector2(p.east - 2f, -24f), new Vector2(p.east + 3f, -36f)), 3f, "Pavement", 0.007f);
            Built(solid, "House_Pod", p.east + 7f, -46f, Vector3.left);
            Built(solid, "Barn_Round", p.east + 22f, -46f, Vector3.forward);
            Built(solid, "Greenhouse_Dome", p.east + 42f, -44f, Vector3.left);
            Built(solid, "House_Pebble_B", p.front + 6f, p.south - 22f, Vector3.forward, 8f);
            Built(solid, "House_Barrel_B", p.front + 20f, p.south - 24f, Vector3.forward, -6f);
            FlatStrip(flat, "HousePath", Bend(new Vector2(lane1 - 0.5f, p.south - 14f), new Vector2(p.front + 4f, p.south - 15.5f), new Vector2(p.front + 21f, p.south - 16.5f), new Vector2(p.east - 2f, -25f)), 2.4f, "Pavement", 0.006f);
            Car(solid, p.east + 13f, -38f, 0f, ci++);

            for (float z = -66f; z < 66f; z += 7f) PlaceModel("Tree_Conifer", solid, new Vector3(lane0 - 2f, GroundTop, z), z * 11f, Vector3.one * 0.85f);
            Tree(solid, new Vector3(p.front - 4f, 0f, -12.5f), 0.8f, ti++);
            Tree(solid, new Vector3(p.east + 4f, 0f, p.north + 3f), 0.9f, ti++);
            Tree(solid, new Vector3(p.front + 13f, 0f, p.south - 23f), 0.9f, ti++);
            PlaceModel("Bench_Outdoor", solid, new Vector3(p.front - 1f, GroundTop, 3.2f), 90f);
            PlaceModel("BikeRack", solid, new Vector3(p.front - 1.1f, GroundTop, -3.6f), 90f);
            PlaceModel("LampPost", solid, new Vector3(lane1 + 0.6f, GroundTop, 8.6f), 270f);
            return SiteSignAt(land, solid, new Vector3(lane1 + 1.2f, 0f, -12.2f), 90f);
        }

        // ------------------------------------------------------------------ Town

        static readonly string[] TownHouses = { "Town_Shop", "Town_Stack", "Town_Round", "Town_Shop_B", "Town_Stack_B", "Town_Round_B" };

        /// <summary>A street tree in a round bed with a white rim.</summary>
        static void BedTree(Transform flat, Transform solid, float x, float z, float size, int i)
        {
            FlatShape(flat, "BedRim", Blob(x, z, 1.25f, 1.1f, i, 0.14f, 16), "City", 0.014f);
            FlatShape(flat, "BedGreen", Blob(x, z, 1.25f, 1.1f, i, 0f, 16), "Grass", 0.02f);
            Tree(solid, new Vector3(x, 0f, z), size, i);
        }

        /// <summary>Millbrook, larger hall: a street corner. High street along the west with round shops opposite, a side street south
        /// with more, a few houses north beyond a small park, a park east.</summary>
        static SiteSign SmallTownLandscape(Transform land, Transform flat, Transform solid, Plot p)
        {
            Ground(flat, "Pavement");
            float roadE = p.front - 5.5f, roadW = roadE - 8f, roadN = p.south - 5f, roadS = roadN - 8f, cx = (roadE + roadW) / 2f, cz = (roadN + roadS) / 2f;
            Flat(flat, "Road_High", roadW, roadE, -75f, 75f, "Asphalt", 0.01f);
            Flat(flat, "Road_Side_E", roadE, 85f, roadS, roadN, "Asphalt", 0.01f);
            Flat(flat, "Road_Side_W", -85f, roadW, roadS, roadN, "Asphalt", 0.01f);
            LaneMarks(flat, new Vector2(cx, roadN + 5f), new Vector2(cx, 75f)); LaneMarks(flat, new Vector2(cx, roadS - 5f), new Vector2(cx, -75f));
            LaneMarks(flat, new Vector2(roadE + 7f, cz), new Vector2(85f, cz)); LaneMarks(flat, new Vector2(roadW - 5f, cz), new Vector2(-85f, cz));
            for (int i = 0; i < 6; i++)
            {
                Flat(flat, "Zebra", roadE + 1.8f, roadE + 5f, roadS + 0.6f + i * 1.25f, roadS + 1.2f + i * 1.25f, "White", 0.014f);
                Flat(flat, "Zebra", roadW + 0.6f + i * 1.25f, roadW + 1.2f + i * 1.25f, roadN + 1.2f, roadN + 4.2f, "White", 0.014f);
            }
            // Green behind the rows of houses.
            foreach (var (x0, x1, z0, z1) in new[] { (-84f, roadW - 15.5f, roadN + 4f, 74f), (-84f, roadW - 15.5f, -74f, roadS - 4f), (roadE + 4f, 84f, -74f, roadS - 15.5f), (p.front - 1f, 84f, p.north + 32f, 74f), (p.east + 30f, 84f, roadN + 4f, p.north + 28f) })
                FlatShape(flat, "Outskirts", RoundRect(x0, x1, z0, z1, 5f), "Grass", 0.06f);
            // White kerbs with an orange line, broken at the corner.
            void Kerb(Vector2 a, Vector2 b) { FlatStrip(flat, "Kerb", new[] { a, b }, 0.3f, "City", 0.016f); var s = (b - a).normalized; s = new Vector2(-s.y, s.x) * 0.24f; FlatStrip(flat, "KerbLine", new[] { a + s, b + s }, 0.09f, "City", 0.017f, false, CityColour.Orange); }
            Kerb(new Vector2(roadE, 75f), new Vector2(roadE, roadN)); Kerb(new Vector2(roadW, roadN), new Vector2(roadW, 75f)); Kerb(new Vector2(roadW, -75f), new Vector2(roadW, roadS)); Kerb(new Vector2(roadE, roadS), new Vector2(roadE, -75f));
            Kerb(new Vector2(roadE, roadN), new Vector2(85f, roadN)); Kerb(new Vector2(85f, roadS), new Vector2(roadE, roadS)); Kerb(new Vector2(-85f, roadN), new Vector2(roadW, roadN)); Kerb(new Vector2(roadW, roadS), new Vector2(-85f, roadS));

            int n = 0, ti = 0, ci = 0;
            const float pitch = 8.5f;
            for (float z = -64f; z < 64f; z += pitch)
            {
                if (z + pitch / 2f > roadS - 2f && z - pitch / 2f < roadN + 2f) continue;
                Built(solid, TownHouses[n++ % 6], roadW - 8f - (n % 3) * 0.4f, z, Vector3.right);
            }
            for (float x = roadE + 6.5f; x < 66f; x += pitch) Built(solid, TownHouses[n++ % 6], x, roadS - 8f - (n % 2) * 0.5f, Vector3.forward);
            // North: a pocket park with a winding path, then three houses on the high street.
            float gx0 = p.front - 1f, gx1 = p.east + 1f, gz0 = p.north + 3.4f;
            FlatShape(flat, "ParkNorth", RoundRect(gx0, gx1, gz0, gz0 + 13f, 4f), "Grass", 0.012f);
            FlatStrip(flat, "ParkPath", Bend(new Vector2(gx0, gz0 + 4f), new Vector2(gx0 + 10f, gz0 + 8f), new Vector2(gx0 + 24f, gz0 + 4.5f), new Vector2(gx1, gz0 + 9f)), 1.8f, "Pavement", 0.018f);
            for (float x = gx0 + 4f; x < gx1 - 3f; x += 6.5f) { Tree(solid, new Vector3(x, 0f, gz0 + (ti % 2 == 0 ? 11f : 2.2f)), 0.75f + (ti % 3) * 0.08f, ti); ti++; }
            for (float x = p.front + 4.5f; x < p.east; x += pitch + 1f) Built(solid, TownHouses[n++ % 6], x, gz0 + 21f, Vector3.back);
            // East: grass with trees behind the club's own path.
            FlatShape(flat, "ParkEast", RoundRect(p.east + 4f, p.east + 26f, roadN + 3f, gz0 + 13f, 6f), "Grass", 0.012f);
            FlatShape(flat, "PondEdge", Blob(p.east + 15f, -2f, 5f, 3.6f, 2.1f, 0.5f), "City", 0.016f);
            FlatShape(flat, "Pond", Blob(p.east + 15f, -2f, 5f, 3.6f, 2.1f), "Land_Water", 0.022f);
            FlatStrip(flat, "ParkPathEast", Bend(new Vector2(p.east + 8f, roadN + 2f), new Vector2(p.east + 7.5f, -4f), new Vector2(p.east + 9f, 6f), new Vector2(p.east + 20f, 9f), new Vector2(p.east + 27f, 14f)), 1.8f, "Pavement", 0.018f);
            for (float z = roadN + 6f; z < gz0 + 10f; z += 7f) { Tree(solid, new Vector3(p.east + (ti % 2 == 0 ? 22.5f : 24f), 0f, z), 0.85f + (ti % 3) * 0.1f, ti); ti++; }

            for (float z = roadN + 4f; z < 66f; z += 15f) PlaceModel("LampPost", solid, new Vector3(roadE + 0.8f, GroundTop, z), 270f);
            for (float x = roadE + 12f; x < 66f; x += 15f) PlaceModel("LampPost", solid, new Vector3(x, GroundTop, roadN + 0.8f), 180f);
            for (float z = p.north + 5f; z < 60f; z += 12f) BedTree(flat, solid, roadE + 2.2f, z, 0.7f, ti++);
            BedTree(flat, solid, roadE + 2.2f, -p.hz - 1.5f, 0.75f, ti++); BedTree(flat, solid, 6f, roadN + 2f, 0.75f, ti++); BedTree(flat, solid, 22f, roadN + 2f, 0.8f, ti++);
            PlaceModel("BikeRack", solid, new Vector3(p.front - 2.2f, GroundTop, -3.6f), 90f);
            PlaceModel("Bench_Outdoor", solid, new Vector3(-p.hx + 5f, GroundTop, p.south - 2.4f), 180f);
            PlaceModel("Bench_Outdoor", solid, new Vector3(gx0 + 12f, GroundTop, gz0 + 9.6f), 180f);
            foreach (var z in new[] { -34f, 6f, 13f, 27f, 42f }) Car(solid, roadE - 1.3f, z, 180f, ci++);
            foreach (var z in new[] { -42f, -4f, 20f, 35f }) Car(solid, roadW + 1.3f, z, 0f, ci++);
            foreach (var x in new[] { 0f, 14f, 35f }) Car(solid, x, roadN - 1.3f, 270f, ci++);
            return SiteSignAt(land, solid, new Vector3(p.front - 2.2f, 0f, 4f), 90f);
        }

        /// <summary>Millbrook, small hall: a market square with curved stalls and a big bat west of the entrance, round houses on its two
        /// sides, the high street beyond, a monorail on its beam east.</summary>
        static SiteSign MarketSquareLandscape(Transform land, Transform flat, Transform solid, Plot p)
        {
            Ground(flat, "Pavement");
            float sq0 = p.front - 27f, roadE = sq0 - 2f, roadW = roadE - 8f; int n = 0, ti = 0, ci = 0;
            Flat(flat, "Road", roadW, roadE, -75f, 75f, "Asphalt", 0.01f);
            LaneMarks(flat, new Vector2((roadE + roadW) / 2f, -75f), new Vector2((roadE + roadW) / 2f, 75f));
            foreach (var x in new[] { roadE, roadW }) FlatStrip(flat, "Kerb", new[] { new Vector2(x, -75f), new Vector2(x, 75f) }, 0.3f, "City", 0.016f);
            // The square: rings round the bat, two bent rows of stalls.
            var c = new Vector2(p.front - 14f, 0f);
            FlatStrip(flat, "Ring", Blob(c.x, c.y, 4.2f, 4.2f, 0f, 0f, 32), 0.35f, "City", 0.014f, true, CityColour.Blue);
            FlatStrip(flat, "RingWide", RoundRect(sq0 + 1f, p.front - 3.2f, -12.5f, 12.5f, 7f, 7), 0.22f, "City", 0.014f, true, CityColour.White);
            PlaceBuilt("Sculpture_Bat", solid, c.x, c.y, 270f);
            for (int i = 0; i < 5; i++)
                foreach (int s in new[] { -1, 1 })
                {
                    float u = (i - 2) / 2f, z = s * (8.6f - 1.5f * u * u);
                    PlaceBuilt(n++ % 2 == 0 ? "Market_Stall" : "Market_Stall_B", solid, c.x + u * 9f, z, (s > 0 ? 180f : 0f) + s * u * 14f);
                }
            foreach (var (x, z, yaw) in new[] { (-6.2f, -2.6f, 60f), (-6.2f, 2.6f, 120f), (6.2f, -2.8f, 300f), (6.2f, 2.8f, 240f) }) PlaceModel("Bench_Outdoor", solid, new Vector3(c.x + x, GroundTop, c.y + z), yaw + 180f);
            // Houses round it, higher ones beyond the road, low ones next to the club.
            for (float x = sq0 + 3.5f; x < p.front - 1f; x += 8.6f)
            {
                Built(solid, TownHouses[n++ % 6], x, 20.5f, Vector3.back);
                Built(solid, TownHouses[n++ % 6], x, -20.5f, Vector3.forward);
            }
            n = 0;
            for (float z = -62f; z < 62f; z += 8.5f) Built(solid, TownHouses[(n++ * 5 + 1) % 6], roadW - 8f, z, Vector3.right);
            for (float x = p.front + 5.5f; x < p.east + 6f; x += 8.6f) Built(solid, n++ % 2 == 0 ? "Town_Shop" : "Town_Shop_B", x, p.north + 9.5f, Vector3.back);
            // A small park south of the club.
            float gz1 = p.south - 3.2f;
            FlatShape(flat, "Park", RoundRect(p.front, p.east + 4f, gz1 - 17f, gz1, 5f), "Grass", 0.012f);
            FlatStrip(flat, "ParkPath", Bend(new Vector2(p.front, gz1 - 5f), new Vector2(p.front + 9f, gz1 - 9f), new Vector2(p.front + 21f, gz1 - 6f), new Vector2(p.east + 4f, gz1 - 11f)), 1.8f, "Pavement", 0.018f);
            for (float x = p.front + 4f; x < p.east + 2f; x += 6f) { Tree(solid, new Vector3(x, 0f, gz1 - (ti % 2 == 0 ? 3f : 13.5f)), 0.8f + (ti % 3) * 0.08f, ti); ti++; }
            PlaceModel("Bench_Outdoor", solid, new Vector3(p.front + 13f, GroundTop, gz1 - 10.6f), 0f);
            // Green behind the rows of houses and beyond the track.
            foreach (var (x0, x1, z0, z1) in new[] { (sq0, p.east + 5f, 28f, 74f), (sq0, p.east + 5f, -74f, -38f), (-84f, roadW - 15.5f, -74f, 74f), (p.east + 21f, 84f, -74f, 74f) })
                FlatShape(flat, "Outskirts", RoundRect(x0, x1, z0, z1, 5f), "Grass", 0.06f);
            // The monorail: a low white beam on round feet over a green strip, a train standing on it.
            float rx = p.east + 14f;
            FlatShape(flat, "Verge", RoundRect(rx - 5f, rx + 5f, -74f, 74f, 4f), "Grass", 0.012f);
            var beam = new CityMesh { Colour = CityColour.White };
            var bar = new (float x, float y)[] { (-0.45f, 1.0f), (0.45f, 1.0f), (0.45f, 1.5f), (0.3f, 1.62f), (-0.3f, 1.62f), (-0.45f, 1.5f) };
            beam.Grid(bar.Length, 2, (i, k) => new Vector3(rx + bar[i].x, GroundTop + bar[i].y, k == 0 ? -74f : 74f), (i, k) => new Vector3(bar[i].x, bar[i].y - 1.3f, 0f));
            beam.Colour = CityColour.Grey;
            for (float z = -70f; z <= 70f; z += 10f)
                beam.Grid(8, 3, (i, k) => { float a = i * Mathf.PI / 4f, q = k == 0 ? 0.6f : k == 1 ? 0.28f : 0.42f; return new Vector3(rx + Mathf.Cos(a) * q, GroundTop + k * 0.51f, z + Mathf.Sin(a) * q); }, (i, k) => { float a = i * Mathf.PI / 4f; return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); });
            beam.Save(solid, "Beam", UnityEngine.Rendering.ShadowCastingMode.On, inMemory: true).sharedMaterial = _mats["CityBuilt"];
            PlaceBuilt("Monorail_Train", solid, rx, 13f, 0f, 1.62f);
            for (float z = -54f; z < 60f; z += 12f) Tree(solid, new Vector3(rx - 7f, 0f, z), 0.75f, ti++);

            foreach (var z in new[] { -13.5f, 13.5f }) BedTree(flat, solid, sq0 + 0.4f, z, 0.7f, ti++);
            for (float z = -52f; z < 56f; z += 15f) PlaceModel("LampPost", solid, new Vector3(roadE + 0.8f, GroundTop, z), 270f);
            foreach (var z in new[] { -40f, -22f, 24f, 38f }) Car(solid, roadE - 1.3f, z, 180f, ci++);
            foreach (var z in new[] { -30f, 10f, 30f }) Car(solid, roadW + 1.3f, z, 0f, ci++);
            PlaceModel("BikeRack", solid, new Vector3(p.front - 2.2f, GroundTop, -3.8f), 90f);
            return SiteSignAt(land, solid, new Vector3(p.front - 2.2f, 0f, 4f), 90f);
        }

        /// <summary>A model of <c>export_buildings.py</c> that is no house: turned freely, at any height.</summary>
        static void PlaceBuilt(string model, Transform solid, float x, float z, float yaw, float y = 0f)
        {
            Built(solid, model, x, z, Vector3.forward, yaw);
            if (y != 0f) solid.GetChild(solid.childCount - 1).localPosition += Vector3.up * y;
        }

        // ------------------------------------------------------------------ Suburb

        static readonly string[] Villas = { "Villa_Pod", "Villa_Wave", "House_Pebble_B", "Villa_Pod_B", "Villa_Wave_B", "House_Barrel" };

        /// <summary>Rows of parking bays on an asphalt field with round corners; about every fourth bay taken.</summary>
        static void CityCarPark(Transform flat, Transform solid, float x0, float x1, float z0, float z1, (float z, float yaw)[] rows, int every, ref int ci)
        {
            FlatShape(flat, "CarPark", RoundRect(x0, x1, z0, z1, 4f), "Asphalt", 0.013f);
            FlatStrip(flat, "CarParkKerb", RoundRect(x0, x1, z0, z1, 4f), 0.3f, "City", 0.02f, true);
            int bay = 0;
            foreach (var (z, yaw) in rows)
                for (float x = x0 + 5f; x <= x1 - 5f; x += 2.7f)
                {
                    Flat(flat, "Bay", x - 0.05f, x + 0.05f, z - 2.4f, z + 2.4f, "White", 0.018f);
                    if (x + 2.7f <= x1 - 5f && (bay * 7 + bay++ / 5) % every == 0) Car(solid, x + 1.35f, z, yaw, ci++);
                }
        }

        /// <summary>Kingsmead, medium hall: a street along the west with villas in green gardens, a small close with more to the north,
        /// a car park with planted islands south, a sports field east.</summary>
        static SiteSign SuburbLandscape(Transform land, Transform flat, Transform solid, Plot p)
        {
            Ground(flat, "Grass");
            float roadE = p.front - 8f, roadW = roadE - 8f, cx = (roadE + roadW) / 2f; int ci = 0, ti = 0, n = 0;
            Flat(flat, "Road", roadW, roadE, -75f, 75f, "Asphalt", 0.01f);
            LaneMarks(flat, new Vector2(cx, -75f), new Vector2(cx, 75f));
            Flat(flat, "Pavement_E", roadE, roadE + 2.2f, -75f, 75f, "Pavement", 0.012f);
            Flat(flat, "Pavement_W", roadW - 2.2f, roadW, -75f, 75f, "Pavement", 0.012f);
            foreach (var x in new[] { roadE, roadW }) FlatStrip(flat, "Kerb", new[] { new Vector2(x, -75f), new Vector2(x, 75f) }, 0.3f, "City", 0.018f);
            Flat(flat, "Forecourt", roadE + 2f, p.front - 1f, -5.5f, 6.5f, "Pavement", 0.011f);

            float cz1 = p.south - 4f, cz0 = cz1 - 25f;
            CityCarPark(flat, solid, roadE + 4f, p.east + 6f, cz0, cz1, new[] { (cz1 - 3f, 0f), (cz1 - 11.2f, 180f), (cz0 + 3f, 180f) }, 8, ref ci);
            Flat(flat, "Drive", roadE, roadE + 6f, cz0 + 7f, cz0 + 13f, "Asphalt", 0.03f);
            for (float x = roadE + 13f; x < p.east; x += 15f)
            {
                FlatShape(flat, "Island", RoundRect(x - 3.5f, x + 3.5f, cz0 + 13.2f - 2.4f, cz0 + 13.2f - 0.6f, 0.88f), "City", 0.022f);
                FlatShape(flat, "IslandGreen", RoundRect(x - 3.3f, x + 3.3f, cz0 + 13.2f - 2.2f, cz0 + 13.2f - 0.8f, 0.68f), "Grass", 0.03f);
                Tree(solid, new Vector3(x, 0f, cz0 + 11.7f), 0.7f, ti++);
            }

            // Villas west of the street, each with its own bent drive.
            for (float z = -62f; z < 66f; z += 17.5f)
            {
                Built(solid, Villas[n % 6], roadW - 14f - (n % 3) * 1.2f, z, Vector3.right, (n % 3 - 1) * 7f);
                FlatStrip(flat, "Drive", Bend(new Vector2(roadW - 2f, z + 7f), new Vector2(roadW - 5f, z + 6.6f), new Vector2(roadW - 8.5f, z + 3.6f)), 2.8f, "Pavement", 0.012f);
                Hedge(solid, new Vector3(roadW - 3.2f, 0f, z - 7.5f), new Vector3(roadW - 3.2f, 0f, z + 4.2f));
                Tree(solid, new Vector3(roadW - 7f, 0f, z - 6f), 0.75f + (n % 3) * 0.08f, ti++);
                if (n % 3 == 0) Car(solid, roadW - 5f, z + 6.6f, 100f, ci++);
                n++;
            }
            // The close north of the club: a bent lane, villas facing it.
            float nz = p.north + 9f;
            FlatStrip(flat, "Close", Bend(new Vector2(roadE - 0.5f, nz), new Vector2(p.front + 6f, nz + 0.4f), new Vector2(0f, nz + 2f), new Vector2(p.east + 8f, nz + 0.8f), new Vector2(p.east + 24f, nz + 4f)), 5f, "Asphalt", 0.0105f);
            for (float x = p.front + 1f; x < p.east + 24f; x += 15.5f)
            {
                Built(solid, Villas[n % 6], x, nz + 13f + (n % 2) * 1.2f, Vector3.back, (n % 3 - 1) * 6f);
                Hedge(solid, new Vector3(x - 7f, 0f, nz + 5.4f), new Vector3(x + 1f, 0f, nz + 5.4f));
                Tree(solid, new Vector3(x + 7.6f, 0f, nz + 11f), 0.8f, ti++);
                n++;
            }
            for (float x = p.front + 3f; x < p.east; x += 9f) Tree(solid, new Vector3(x, 0f, p.north + 3.8f), 0.62f, ti++);
            // The sports field: a round-ended lawn, white lines, a turquoise running lane.
            float fx0 = p.east + 9f, fx1 = fx0 + 27f;
            FlatStrip(flat, "Lane", RoundRect(fx0, fx1, -27f, 13f, 11f, 9), 2.4f, "City", 0.014f, true, CityColour.Teal);
            FlatShape(flat, "Field", RoundRect(fx0 + 1.2f, fx1 - 1.2f, -25.8f, 11.8f, 9.8f, 9), "Land_FieldGreen", 0.012f);
            FlatStrip(flat, "FieldLine", RoundRect(fx0 + 4f, fx1 - 4f, -21f, 7f, 0.4f, 2), 0.14f, "White", 0.02f, true);
            Flat(flat, "FieldMid", fx0 + 4f, fx1 - 4f, -7.07f, -6.93f, "White", 0.02f);
            FlatStrip(flat, "FieldRing", Enumerable.Range(0, 28).Select(i => new Vector2((fx0 + fx1) / 2f + 3f * Mathf.Cos(i * Mathf.PI / 14f), -7f + 3f * Mathf.Sin(i * Mathf.PI / 14f))).ToList(), 0.14f, "White", 0.02f, true);
            for (float z = -24f; z <= 12f; z += 9f) Tree(solid, new Vector3(p.east + 5.4f, 0f, z), 0.8f, ti++);

            for (float z = -58f; z < 62f; z += 17f) PlaceModel("LampPost", solid, new Vector3(roadE + 0.9f, GroundTop, z), 270f);
            PlaceModel("LampPost", solid, new Vector3(p.front + 8f, GroundTop, cz1 - 7f), 0f); PlaceModel("LampPost", solid, new Vector3(p.east - 6f, GroundTop, cz1 - 7f), 0f);
            foreach (var z in new[] { -30f, 24f }) Car(solid, roadE - 1.4f, z, 180f, ci++);
            foreach (var z in new[] { 2f, 41f }) Car(solid, roadW + 1.4f, z, 0f, ci++);
            PlaceModel("BikeRack", solid, new Vector3(p.front - 2.2f, GroundTop, -3.8f), 90f);
            PlaceModel("Bench_Outdoor", solid, new Vector3(p.front - 2.4f, GroundTop, 8.4f), 270f);
            return SiteSignAt(land, solid, new Vector3(roadE + 3f, 0f, 7.6f), 90f);
        }

        /// <summary>Kingsmead, large hall: a boulevard with a planted middle west, two wavy shopping halls north, an expo dome east, a big
        /// car park south.</summary>
        static SiteSign RetailParkLandscape(Transform land, Transform flat, Transform solid, Plot p)
        {
            Ground(flat, "Grass");
            float roadE = p.front - 9f, mid1 = roadE - 7f, mid0 = mid1 - 4f, roadW = mid0 - 7f; int ci = 0, ti = 0;
            Flat(flat, "Carriageway_E", mid1, roadE, -75f, 75f, "Asphalt", 0.01f);
            Flat(flat, "Carriageway_W", roadW, mid0, -75f, 75f, "Asphalt", 0.01f);
            LaneMarks(flat, new Vector2((mid1 + roadE) / 2f, -75f), new Vector2((mid1 + roadE) / 2f, 75f)); LaneMarks(flat, new Vector2((roadW + mid0) / 2f, -75f), new Vector2((roadW + mid0) / 2f, 75f));
            foreach (var x in new[] { roadE, mid1, mid0, roadW }) FlatStrip(flat, "Kerb", new[] { new Vector2(x, -75f), new Vector2(x, 75f) }, 0.3f, "City", 0.018f);
            for (float z = -68f; z < 72f; z += 11f) Tree(solid, new Vector3((mid0 + mid1) / 2f, 0f, z), 0.75f, ti++);
            for (float z = -62f; z < 72f; z += 22f) PlaceModel("LampPost", solid, new Vector3((mid0 + mid1) / 2f, GroundTop, z), 270f);
            Flat(flat, "Pavement_E", roadE, roadE + 2.4f, -75f, 75f, "Pavement", 0.012f);
            Flat(flat, "Forecourt", roadE + 2f, p.front - 1f, -7f, 8f, "Pavement", 0.011f);
            Flat(flat, "Pavement_W", roadW - 2.4f, roadW, -75f, 75f, "Pavement", 0.012f);
            for (float z = -60f; z < 70f; z += 19f) { Built(solid, Villas[(ti * 5 + 1) % 6], roadW - 15f, z, Vector3.right, (ti % 3 - 1) * 6f); Tree(solid, new Vector3(roadW - 7f, 0f, z + 9f), 0.85f, ti++); }

            float cz1 = p.south - 4f, cz0 = cz1 - 34f;
            CityCarPark(flat, solid, roadE + 4f, p.east + 14f, cz0, cz1, new[] { (cz1 - 3f, 0f), (cz1 - 13f, 180f), (cz1 - 18f, 0f), (cz0 + 3f, 180f) }, 6, ref ci);
            Flat(flat, "Drive", roadE, roadE + 6f, cz1 - 10.5f, cz1 - 6f, "Asphalt", 0.03f);
            for (float x = roadE + 14f; x < p.east + 8f; x += 18f) { PlaceModel("LampPost", solid, new Vector3(x, GroundTop, cz1 - 8.5f), 0f); BedTree(flat, solid, x + 9f, cz0 + 8.6f, 0.75f, ti++); }
            FlatStrip(flat, "ParkLine", new[] { new Vector2(roadE + 8f, cz1 - 15.5f), new Vector2(p.east + 9f, cz1 - 15.5f) }, 0.5f, "City", 0.019f);

            // A plaza joins the shopping halls and the dome.
            float mz = p.north + 21f;
            FlatShape(flat, "Plaza", RoundRect(p.front - 4f, p.east + 42f, p.north + 5f, p.north + 32f, 8f), "Pavement", 0.012f);
            FlatShape(flat, "PlazaEast", RoundRect(p.east + 8f, p.east + 42f, -17f, p.north + 12f, 8f), "Pavement", 0.013f);
            FlatStrip(flat, "PlazaLine", Bend(new Vector2(p.front, p.north + 8f), new Vector2(p.front + 18f, p.north + 9.6f), new Vector2(p.front + 36f, p.north + 7.4f), new Vector2(p.east + 6f, p.north + 8.6f), new Vector2(p.east + 13f, p.north), new Vector2(p.east + 11.5f, -12f)), 0.4f, "City", 0.02f, false, CityColour.Blue);
            Built(solid, "Mall_Wave", p.front + 14f, mz, Vector3.back);
            Built(solid, "Mall_Wave_B", p.front + 46f, mz + 1f, Vector3.back);
            Built(solid, "Expo_Dome", p.east + 26f, -1f, Vector3.left);
            foreach (var x in new[] { p.front + 4f, p.front + 28f, p.front + 34f, p.east + 6f }) BedTree(flat, solid, x, p.north + 10.4f, 0.75f, ti++);
            foreach (var z in new[] { -13.5f, 13f }) BedTree(flat, solid, p.east + 13f, z, 0.8f, ti++);
            PlaceModel("Bench_Outdoor", solid, new Vector3(p.front + 31f, GroundTop, p.north + 10.4f), 0f);
            PlaceBuilt("Sculpture_Bat", solid, roadE + 5.2f, -9.6f, 270f);

            foreach (var z in new[] { -50f, 15f, 44f }) Car(solid, roadE - 2f, z, 180f, ci++);
            foreach (var z in new[] { -35f, 5f, 30f }) Car(solid, roadW + 2f, z, 0f, ci++);
            PlaceModel("BikeRack", solid, new Vector3(p.front - 2.2f, GroundTop, -3.8f), 90f);
            PlaceModel("Bench_Outdoor", solid, new Vector3(p.front - 2.4f, GroundTop, 9.4f), 270f);
            return SiteSignAt(land, solid, new Vector3(p.front - 2.6f, 0f, 5.4f), 90f);
        }

        // ------------------------------------------------------------------ Campus

        /// <summary>An oval lawn or bed with a white edge, a little above the paving.</summary>
        static void Lawn(Transform flat, float x, float z, float rx, float rz, float seed, float lift = 0.022f)
        {
            FlatShape(flat, "LawnRim", Blob(x, z, rx, rz, seed, 0.18f), "City", lift - 0.006f);
            FlatShape(flat, "Lawn", Blob(x, z, rx, rz, seed), "Grass", lift);
        }

        /// <summary>Ashford, medium hall: a paved quad with round lawns and a pond west of the club, terraced teaching blocks north and
        /// west, a round library east, a service road and another block south.</summary>
        static SiteSign CampusLandscape(Transform land, Transform flat, Transform solid, Plot p)
        {
            Ground(flat, "Grass");
            int ti = 0, ci = 0; float q0 = p.front - 31f, q1 = p.front - 2f, qx = (q0 + q1) / 2f;
            // The quad and the paths that leave it.
            FlatShape(flat, "Quad", RoundRect(q0, q1 + 3f, p.south - 5f, 24f, 9f), "Pavement", 0.011f);
            FlatStrip(flat, "Walk", Bend(new Vector2(qx + 2f, -74f), new Vector2(qx - 6f, -46f), new Vector2(qx - 2f, p.south - 13.4f)), 3.4f, "Pavement", 0.0105f);
            FlatStrip(flat, "Walk", Bend(new Vector2(qx, 22f), new Vector2(qx + 5f, 44f), new Vector2(qx - 2f, 74f)), 3.4f, "Pavement", 0.0105f);
            FlatStrip(flat, "Path_North", Bend(new Vector2(q1, 17f), new Vector2(p.front + 10f, p.north + 5f), new Vector2(p.east, p.north + 4.4f), new Vector2(p.east + 9f, 6f)), 2.8f, "Pavement", 0.0105f);
            FlatStrip(flat, "QuadLine", Bend(new Vector2(q1 + 1f, 0f), new Vector2(qx + 5f, -2.4f), new Vector2(qx - 4f, 2.4f), new Vector2(q0 + 1f, 0f)), 0.35f, "City", 0.018f, false, CityColour.Orange);
            Lawn(flat, qx + 1f, 13.6f, 8.6f, 6f, 0.4f); Lawn(flat, qx - 6.5f, -9.5f, 4.8f, 5f, 1.7f); Lawn(flat, qx + 6.5f, -10.5f, 4.4f, 3.9f, 2.9f);
            FlatShape(flat, "Pond", Blob(qx + 0.5f, 14f, 4.6f, 2.9f, 2.2f), "City", 0.03f); RecolourLast(flat, CityColour.Teal);
            foreach (var (x, z) in new[] { (qx - 6f, 11f), (qx + 7.6f, 15.6f), (qx - 5f, 17f), (qx - 6f, -6.4f), (qx - 7.4f, -12f), (qx + 7.8f, -9.6f), (qx + 4.8f, -11.6f) }) Tree(solid, new Vector3(x, 0f, z), 0.72f + (ti % 3) * 0.08f, ti++);
            foreach (var (x, z, yaw) in new[] { (qx + 1f, 5.8f, 0f), (qx - 1.4f, -9f, 90f), (qx + 0.9f, -12f, 270f), (qx + 10.4f, 6.6f, 0f) }) PlaceModel("Bench_Outdoor", solid, new Vector3(x, GroundTop, z), yaw);
            for (float z = -20f; z <= 20f; z += 13.3f) { PlaceModel("LampPost", solid, new Vector3(q0 + 1.2f, GroundTop, z), 90f); PlaceModel("LampPost", solid, new Vector3(q1 + 1.2f, GroundTop, z), 270f); }

            Built(solid, "Campus_Terrace", -4f, p.north + 17f, Vector3.back);
            Built(solid, "Campus_Terrace_B", q0 - 10.5f, 0f, Vector3.right);
            Built(solid, "Campus_Library", p.east + 17f, 1f, Vector3.left);
            FlatShape(flat, "LibraryPlaza", RoundRect(p.east + 4.5f, p.east + 29f, -11.5f, 13.5f, 9f, 8), "Pavement", 0.0115f);
            float roadN = p.south - 7f, roadS = roadN - 6.5f;
            Flat(flat, "ServiceRoad", -75f, 75f, roadS, roadN, "Asphalt", 0.013f);
            foreach (var z in new[] { roadN, roadS }) FlatStrip(flat, "Kerb", new[] { new Vector2(-75f, z), new Vector2(75f, z) }, 0.3f, "City", 0.02f);
            LaneMarks(flat, new Vector2(-75f, (roadN + roadS) / 2f), new Vector2(75f, (roadN + roadS) / 2f));
            Built(solid, "Campus_Terrace_B", 2f, roadS - 11f, Vector3.forward);
            Built(solid, "Student_Homes", 44f, roadS - 9f, Vector3.forward, 6f); Built(solid, "Student_Homes_B", -26f, roadS - 10f, Vector3.forward, -6f);
            foreach (var x in new[] { -24f, 13f, 27f }) Car(solid, x, roadN - 1.4f, 90f, ci++);
            Car(solid, 2f, roadS + 1.4f, 270f, ci++);
            for (float x = p.front + 2f; x < p.east + 24f; x += 8.5f) Tree(solid, new Vector3(x, 0f, p.south - 3.4f - (ti % 2)), 0.74f, ti++);
            foreach (var (x, z) in new[] { (p.east + 8f, 17f), (p.east + 27f, 17f), (p.east + 30f, -9f), (-26f, p.north + 22f), (19f, p.north + 20f), (30f, p.north + 24f), (q0 - 5f, 22f), (q0 - 6f, -23f) }) Tree(solid, new Vector3(x, 0f, z), 0.85f, ti++);
            // Bike racks along the entrance: a student club.
            for (int i = 0; i < 3; i++)
            {
                PlaceModel("BikeRack", solid, new Vector3(p.front - 2.3f, GroundTop, -4.4f - i * 2.6f), 90f);
                if (i < 2) PlaceModel("BikeRack", solid, new Vector3(p.front - 2.3f, GroundTop, 8.6f + i * 2.6f), 90f);
            }
            return SiteSignAt(land, solid, new Vector3(p.front - 2.4f, 0f, 5.2f), 90f);
        }

        /// <summary>The colour of the flat "City" piece made last.</summary>
        static void RecolourLast(Transform flat, CityColour colour)
        {
            var mesh = flat.GetChild(flat.childCount - 1).GetComponent<MeshFilter>().sharedMesh;
            mesh.SetUVs(0, mesh.vertices.Select(_ => CityLook.UV(colour)).ToList());
        }

        /// <summary>A football pitch: a lawn with round corners and white lines.</summary>
        static void CityPitch(Transform flat, float x0, float x1, float z0, float z1)
        {
            FlatShape(flat, "Pitch", RoundRect(x0, x1, z0, z1, 5f), "Land_FieldGreen", 0.012f);
            FlatStrip(flat, "PitchLine", RoundRect(x0 + 2.5f, x1 - 2.5f, z0 + 2.5f, z1 - 2.5f, 0.4f, 2), 0.14f, "White", 0.02f, true);
            float cx = (x0 + x1) / 2f, cz = (z0 + z1) / 2f;
            Flat(flat, "PitchMid", cx - 0.07f, cx + 0.07f, z0 + 2.5f, z1 - 2.5f, "White", 0.02f);
            FlatStrip(flat, "PitchRing", Enumerable.Range(0, 28).Select(i => new Vector2(cx + 3.6f * Mathf.Cos(i * Mathf.PI / 14f), cz + 3.6f * Mathf.Sin(i * Mathf.PI / 14f))).ToList(), 0.14f, "White", 0.02f, true);
            foreach (int s in new[] { -1, 1 })
            {
                float gx = s < 0 ? x0 + 2.5f : x1 - 2.5f;
                FlatStrip(flat, "Box", new[] { new Vector2(gx, cz - 6f), new Vector2(gx - s * 5f, cz - 6f), new Vector2(gx - s * 5f, cz + 6f), new Vector2(gx, cz + 6f) }, 0.14f, "White", 0.02f);
            }
        }

        /// <summary>Ashford, large hall: student homes west across a tree-lined avenue, football pitches north and east, a blue running
        /// track with a grandstand south.</summary>
        static SiteSign PlayingFieldsLandscape(Transform land, Transform flat, Transform solid, Plot p)
        {
            Ground(flat, "Grass");
            float aveE = p.front - 10f, aveW = aveE - 7.5f; int ti = 0, ci = 0, n = 0;
            Flat(flat, "Avenue", aveW, aveE, -75f, 75f, "Asphalt", 0.01f);
            LaneMarks(flat, new Vector2((aveE + aveW) / 2f, -75f), new Vector2((aveE + aveW) / 2f, 75f));
            foreach (var x in new[] { aveE, aveW }) FlatStrip(flat, "Kerb", new[] { new Vector2(x, -75f), new Vector2(x, 75f) }, 0.3f, "City", 0.018f);
            Flat(flat, "Pavement_E", aveE, aveE + 2.4f, -75f, 75f, "Pavement", 0.012f); Flat(flat, "Pavement_W", aveW - 2.4f, aveW, -75f, 75f, "Pavement", 0.012f);
            Flat(flat, "Forecourt", aveE + 2.2f, p.front - 1f, -7.5f, 8.5f, "Pavement", 0.011f);
            for (float z = -66f; z < 70f; z += 11f) { if (z < -9f || z > 10f) Tree(solid, new Vector3(aveE + 4f, 0f, z), 0.8f, ti++); Tree(solid, new Vector3(aveW - 4.2f, 0f, z + 5f), 0.8f, ti++); }
            foreach (var z in new[] { -50f, -25f, 0f, 25f, 50f })
            {
                Built(solid, n++ % 2 == 0 ? "Student_Homes" : "Student_Homes_B", aveW - 14f - (n % 2) * 2f, z, Vector3.right, (n % 2 == 0 ? 5f : -5f));
                FlatStrip(flat, "HomePath", Bend(new Vector2(aveW - 2f, z + 3f), new Vector2(aveW - 5.5f, z + 2.4f), new Vector2(aveW - 9f, z)), 2f, "Pavement", 0.0115f);
            }
            CityPitch(flat, p.front + 1f, p.front + 49f, p.north + 6f, p.north + 37f);
            CityPitch(flat, p.east + 7f, p.east + 38f, -15f, p.north + 1f);
            for (float x = p.front + 3f; x < p.east + 4f; x += 9f) Tree(solid, new Vector3(x, 0f, p.north + 3.6f), 0.62f, ti++);
            // The track: a wide blue ring with white lanes round a lawn, a grandstand on its near side.
            float roadN = p.south - 4f, roadS = roadN - 6f;
            Flat(flat, "ServiceRoad", aveE, 75f, roadS, roadN, "Asphalt", 0.04f);
            foreach (var z in new[] { roadN, roadS }) FlatStrip(flat, "Kerb", new[] { new Vector2(aveE + 0.2f, z), new Vector2(75f, z) }, 0.3f, "City", 0.05f);
            float tz1 = roadS - 11f, tz0 = tz1 - 33f, tx0 = p.front + 1f, tx1 = tx0 + 66f;
            FlatShape(flat, "Infield", RoundRect(tx0 + 6f, tx1 - 6f, tz0 + 6f, tz1 - 6f, 10.4f, 12), "Land_FieldGreen", 0.014f);
            FlatStrip(flat, "Track", RoundRect(tx0 + 3.2f, tx1 - 3.2f, tz0 + 3.2f, tz1 - 3.2f, 13.2f, 12), 6.4f, "City", 0.02f, true, CityColour.Blue);
            for (int lane = 0; lane <= 4; lane++) { float d = 0.1f + lane * 1.55f; FlatStrip(flat, "Lane", RoundRect(tx0 + d, tx1 - d, tz0 + d, tz1 - d, 16.4f - d, 12), 0.12f, "White", 0.03f, true); }
            foreach (var x in new[] { tx0 + 20f, tx0 + 46f }) Built(solid, "Grandstand", x, tz1 + 4.6f, Vector3.back);
            foreach (var x in new[] { -8f, 22f }) Car(solid, x, roadN - 1.4f, 90f, ci++);
            foreach (var z in new[] { -44f, 18f, 39f }) Car(solid, aveE - 1.4f, z, 180f, ci++);
            foreach (var z in new[] { -20f, 28f }) Car(solid, aveW + 1.4f, z, 0f, ci++);
            for (float x = p.front + 4f; x < p.east + 30f; x += 17f) PlaceModel("LampPost", solid, new Vector3(x, GroundTop, roadN + 0.9f), 180f);
            for (int i = 0; i < 4; i++) PlaceModel("BikeRack", solid, new Vector3(p.front - 2.3f, GroundTop, -4.2f - i * 2.5f), 90f);
            PlaceModel("Bench_Outdoor", solid, new Vector3(p.front - 2.4f, GroundTop, 9.8f), 270f);
            return SiteSignAt(land, solid, new Vector3(p.front - 2.6f, 0f, 5.6f), 90f);
        }

        // ------------------------------------------------------------------ City

        /// <summary>Central District, large hall: a four-lane avenue west with towers beyond, glass pods north, an oval car park east, a
        /// plaza with planted islands south, more towers beyond the cross street.</summary>
        static SiteSign CityLandscape(Transform land, Transform flat, Transform solid, Plot p)
        {
            Ground(flat, "Pavement");
            float roadE = p.front - 7f, roadW = roadE - 14f, cx = (roadE + roadW) / 2f; int ci = 0, ti = 0;
            float sN = p.south - 21f, sS = sN - 8f;
            Flat(flat, "Avenue", roadW, roadE, -80f, 80f, "Asphalt", 0.03f);
            Flat(flat, "CrossStreet", roadE - 0.2f, 80f, sS, sN, "Asphalt", 0.03f);
            foreach (var x in new[] { roadE, roadW })
                foreach (var (z0, z1) in x == roadE ? new[] { (-80f, sS), (sN, 80f) } : new[] { (-80f, 80f) }) FlatStrip(flat, "Kerb", new[] { new Vector2(x, z0), new Vector2(x, z1) }, 0.35f, "City", 0.05f);
            foreach (var z in new[] { sS, sN }) FlatStrip(flat, "Kerb", new[] { new Vector2(roadE, z), new Vector2(80f, z) }, 0.35f, "City", 0.05f);
            FlatStrip(flat, "Middle", new[] { new Vector2(cx, -80f), new Vector2(cx, 80f) }, 0.3f, "City", 0.045f, false, CityColour.Orange);
            foreach (var x in new[] { cx - 3.5f, cx + 3.5f }) for (float z = -76f; z < 76f; z += 7f) if (Mathf.Abs(z + 1.3f - 11f) > 4f) Flat(flat, "Lane", x - 0.06f, x + 0.06f, z, z + 2.6f, "White", 0.045f);
            for (float x = roadW + 0.7f; x < roadE - 0.4f; x += 1.1f) if (Mathf.Abs(x + 0.27f - cx) > 0.5f) Flat(flat, "Zebra", x, x + 0.55f, 9.3f, 12.7f, "White", 0.045f);
            FlatStrip(flat, "StreetLine", new[] { new Vector2(roadE + 1.1f, sN + 1f), new Vector2(roadE + 1.1f, 78f) }, 0.18f, "City", 0.02f, false, CityColour.Orange);

            // Towers in green blocks beyond the avenue and the cross street; the lower pods stand nearest.
            foreach (var (z0, z1) in new[] { (-74f, -30f), (-24f, 6f), (16f, 74f) }) FlatShape(flat, "Block", RoundRect(-83f, roadW - 4.5f, z0, z1, 6f), "Grass", 0.06f);
            Built(solid, "City_Leaf", roadW - 19f, -46f, Vector3.right); Built(solid, "City_Disc", roadW - 18f, 32f, Vector3.right); Built(solid, "City_Disc_B", roadW - 17f, 57f, Vector3.right, 20f);
            Built(solid, "City_Pods", roadW - 12f, -9f, Vector3.right, 4f);
            foreach (var z in new[] { -66f, -33f, 20f, 44f, 69f }) Tree(solid, new Vector3(roadW - 7.5f, 0f, z), 0.9f, ti++);
            Built(solid, "City_Pods", p.front + 9f, p.north + 10.5f, Vector3.back, -4f); Built(solid, "Mall_Wave_B", p.front + 34f, p.north + 13f, Vector3.back); Built(solid, "City_Pods", p.east + 21f, p.north + 12f, Vector3.back, 5f);
            FlatShape(flat, "NorthGreen", RoundRect(p.front, 80f, p.north + 26f, 78f, 6f), "Grass", 0.06f);
            Built(solid, "City_Disc", p.front + 18f, p.north + 41f, Vector3.back); Built(solid, "City_Disc_B", p.front + 58f, p.north + 40f, Vector3.back, 30f);
            Built(solid, "City_Garage", p.east + 19f, -1f, Vector3.left);
            FlatStrip(flat, "GarageLine", RoundRect(p.east + 7.5f, p.east + 30.5f, -14f, 12f, 8f), 0.25f, "City", 0.02f, true, CityColour.Blue);
            Car(solid, p.east + 15f, 2f, 90f, ci++, 9f); Car(solid, p.east + 15f, -4f, 90f, ci++, 9f);
            FlatShape(flat, "SouthGreen", RoundRect(roadE + 5f, 80f, -78f, sS - 4f, 6f), "Grass", 0.06f);
            Built(solid, "City_Leaf", p.front + 46f, sS - 22f, Vector3.forward); Built(solid, "City_Pods", p.front + 15f, sS - 13f, Vector3.forward, 3f); Built(solid, "City_Disc_B", p.front + 76f, sS - 17f, Vector3.forward);

            // The plaza: planted islands along a bent blue line, benches, the bat.
            float pz = p.south - 10.5f;
            FlatStrip(flat, "PlazaLine", Bend(new Vector2(p.front - 3f, pz + 4f), new Vector2(p.front + 12f, pz - 3f), new Vector2(0f, pz + 3f), new Vector2(p.east - 6f, pz - 3f), new Vector2(p.east + 14f, pz + 1f)), 0.4f, "City", 0.02f, false, CityColour.Blue);
            for (int i = 0; i < 6; i++)
            {
                float x = p.front + 5f + i * 9.6f, z = pz + (i % 2 == 0 ? 3.6f : -4.2f);
                FlatShape(flat, "IslandRim", Blob(x, z, 3.1f, 1.9f, i, 0.22f), "City", 0.024f); FlatShape(flat, "Island", Blob(x, z, 3.1f, 1.9f, i), "Grass", 0.034f);
                Tree(solid, new Vector3(x - 0.9f, 0f, z), 0.8f, ti++); if (i % 2 == 0) Tree(solid, new Vector3(x + 1.4f, 0f, z + 0.3f), 0.62f, ti++);
                PlaceModel("Bench_Outdoor", solid, new Vector3(x, GroundTop, z + (i % 2 == 0 ? -3f : 3.2f)), i % 2 == 0 ? 180f : 0f);
            }
            PlaceBuilt("Sculpture_Bat", solid, p.front - 2.6f, pz - 4.5f, 300f);
            for (float x = p.front + 3f; x < p.east + 20f; x += 14f) PlaceModel("LampPost", solid, new Vector3(x, GroundTop, sN + 1.2f), 180f);
            for (float z = -20f; z < 70f; z += 15f) PlaceModel("LampPost", solid, new Vector3(roadE + 0.9f, GroundTop, z), 270f);
            foreach (var z in new[] { 24f, 46f }) BedTree(flat, solid, roadE + 3.4f, z, 0.8f, ti++);
            foreach (var z in new[] { -34f, -8f, 34f }) Car(solid, roadE - 1.9f, z, 180f, ci++);
            foreach (var z in new[] { -22f, 26f }) Car(solid, roadW + 1.9f, z, 0f, ci++);
            foreach (var x in new[] { -4f, 19f }) Car(solid, x, sN - 2f, 270f, ci++);
            PlaceModel("BikeRack", solid, new Vector3(p.front - 2.3f, GroundTop, -4.4f), 90f);
            return SiteSignAt(land, solid, new Vector3(p.front - 2.6f, 0f, 5.6f), 90f);
        }

        /// <summary>Central District, medium hall: a street west with towers beyond, a monorail on slim white posts north, a canal with a
        /// promenade east, round shops and pods south.</summary>
        static SiteSign TramDepotLandscape(Transform land, Transform flat, Transform solid, Plot p)
        {
            Ground(flat, "Pavement");
            float roadE = p.front - 7f, roadW = roadE - 8f; int ci = 0, ti = 0, n = 0;
            Flat(flat, "Street", roadW, roadE, -80f, 80f, "Asphalt", 0.03f);
            for (float z = -76f; z < 76f; z += 7f) if (Mathf.Abs(z + 1.3f - 11f) > 4f) Flat(flat, "Lane", (roadE + roadW) / 2f - 0.06f, (roadE + roadW) / 2f + 0.06f, z, z + 2.6f, "White", 0.045f);
            for (float x = roadW + 0.7f; x < roadE - 0.4f; x += 1.1f) Flat(flat, "Zebra", x, x + 0.55f, 9.3f, 12.7f, "White", 0.045f);
            foreach (var x in new[] { roadE, roadW }) FlatStrip(flat, "Kerb", new[] { new Vector2(x, -80f), new Vector2(x, 80f) }, 0.35f, "City", 0.05f);
            foreach (var (z0, z1) in new[] { (-74f, -28f), (-22f, 6f), (16f, 74f) }) FlatShape(flat, "Block", RoundRect(-83f, roadW - 4.5f, z0, z1, 6f), "Grass", 0.06f);
            Built(solid, "City_Disc", roadW - 18f, -44f, Vector3.right); Built(solid, "City_Pods", roadW - 12f, -8f, Vector3.right, -4f); Built(solid, "City_Leaf", roadW - 19f, 36f, Vector3.right); Built(solid, "City_Disc_B", roadW - 16f, 62f, Vector3.right);
            foreach (var z in new[] { -62f, -31f, 20f, 50f }) Tree(solid, new Vector3(roadW - 7.5f, 0f, z), 0.9f, ti++);

            // The monorail: a beam 4.6 m up on posts that open like a Y, a train on it.
            float vz = p.north + 8f; const float deck = 4.6f;
            FlatShape(flat, "Verge", RoundRect(roadE + 3f, p.east + 4f, vz - 3f, vz + 3f, 3f), "Grass", 0.03f);
            var beam = new CityMesh { Colour = CityColour.White };
            var bar = new (float z, float y)[] { (-0.5f, 0f), (0.5f, 0f), (0.5f, 0.6f), (0.3f, 0.75f), (-0.3f, 0.75f), (-0.5f, 0.6f) };
            beam.Grid(bar.Length, 2, (i, k) => new Vector3(k == 0 ? -80f : 80f, GroundTop + deck + bar[i].y, vz + bar[i].z), (i, k) => new Vector3(0f, bar[i].y - 0.35f, bar[i].z));
            for (float x = -76f; x <= 78f; x += 14f)
            {
                if (x > roadW - 1.5f && x < roadE + 1.5f) continue;
                beam.Grid(8, 4, (i, k) => { float a = i * Mathf.PI / 4f, q = k == 0 ? 0.75f : k == 1 ? 0.32f : k == 2 ? 0.34f : 0.95f, y = k == 0 ? 0f : k == 1 ? 0.7f : k == 2 ? 3.2f : deck + 0.05f; return new Vector3(x + Mathf.Cos(a) * q, GroundTop + y, vz + Mathf.Sin(a) * q * (k == 3 ? 0.5f : 1f)); },
                    (i, k) => new Vector3(Mathf.Cos(i * Mathf.PI / 4f), 0f, Mathf.Sin(i * Mathf.PI / 4f)));
            }
            beam.Save(solid, "Beam", UnityEngine.Rendering.ShadowCastingMode.On, inMemory: true).sharedMaterial = _mats["CityBuilt"];
            PlaceBuilt("Monorail_Train", solid, p.east - 4f, vz, 90f, deck + 0.75f);
            for (float x = p.front + 4f; x < p.east + 2f; x += 9f) Tree(solid, new Vector3(x, 0f, vz - 0.2f), 0.55f, ti++);
            // Beyond it a row of shops, green and towers.
            for (float x = p.front + 2f; x < p.east + 2f; x += 8.6f) Built(solid, TownHouses[n++ % 6], x, vz + 13f, Vector3.back);
            FlatShape(flat, "NorthGreen", RoundRect(p.front - 2f, p.east + 3f, vz + 21f, 78f, 6f), "Grass", 0.06f);
            Built(solid, "City_Disc_B", p.front + 14f, vz + 37f, Vector3.back); Built(solid, "City_Disc", p.front + 40f, vz + 40f, Vector3.back);

            // The canal with a promenade, green and pods on its far bank.
            float kx = p.east + 8f;
            Flat(flat, "Canal", kx, kx + 11f, -80f, 80f, "Land_Water", 0.03f);
            foreach (var x in new[] { kx, kx + 11f }) FlatStrip(flat, "Bank", new[] { new Vector2(x, -80f), new Vector2(x, 80f) }, 0.6f, "City", 0.06f);
            FlatStrip(flat, "PromenadeLine", new[] { new Vector2(kx - 2.6f, -78f), new Vector2(kx - 2.6f, 78f) }, 0.2f, "City", 0.02f, false, CityColour.Blue);
            FlatShape(flat, "FarBank", RoundRect(kx + 14f, 83f, -78f, 78f, 6f), "Grass", 0.06f);
            foreach (var (z, k) in new[] { (-42f, 0), (-8f, 1), (38f, 0) }) Built(solid, k == 0 ? "City_Pods" : "Mall_Wave", kx + (k == 0 ? 22f : 24f), z, Vector3.left);
            for (float z = -52f; z < 62f; z += 13f) { BedTree(flat, solid, kx - 5f, z, 0.72f, ti++); PlaceModel("LampPost", solid, new Vector3(kx - 1.2f, GroundTop, z + 6f), 270f); }
            foreach (var z in new[] { -19f, 7f }) PlaceModel("Bench_Outdoor", solid, new Vector3(kx - 4.6f, GroundTop, z), 270f);

            // South: a small square, then shops and pods.
            float sz = p.south - 13f;
            foreach (var (x, i) in new[] { (p.front + 8f, 0), (p.front + 24f, 1), (p.front + 38f, 2) })
            {
                FlatShape(flat, "IslandRim", Blob(x, p.south - 5f, 3.1f, 1.8f, i, 0.22f), "City", 0.024f); FlatShape(flat, "Island", Blob(x, p.south - 5f, 3.1f, 1.8f, i), "Grass", 0.034f);
                Tree(solid, new Vector3(x - 0.8f, 0f, p.south - 5f), 0.78f, ti++); Tree(solid, new Vector3(x + 1.4f, 0f, p.south - 4.8f), 0.6f, ti++);
            }
            Built(solid, "City_Pods", p.front + 7f, sz - 5f, Vector3.forward, 4f);
            for (float x = p.front + 21f; x < p.east + 2f; x += 8.6f) Built(solid, TownHouses[n++ % 6], x, sz - 3f, Vector3.forward);
            FlatShape(flat, "SouthGreen", RoundRect(p.front - 2f, p.east + 3f, -78f, sz - 13f, 6f), "Grass", 0.06f);
            Built(solid, "City_Leaf", p.front + 26f, sz - 30f, Vector3.forward);
            PlaceBuilt("Sculpture_Bat", solid, p.front - 2.6f, p.south - 4f, 300f);
            for (float z = -50f; z < 70f; z += 15f) PlaceModel("LampPost", solid, new Vector3(roadE + 0.9f, GroundTop, z), 270f);
            foreach (var z in new[] { -30f, -6f, 26f }) Car(solid, roadE - 1.7f, z, 180f, ci++);
            foreach (var z in new[] { -16f, 34f }) Car(solid, roadW + 1.7f, z, 0f, ci++);
            PlaceModel("BikeRack", solid, new Vector3(p.front - 2.3f, GroundTop, -4.2f), 90f);
            return SiteSignAt(land, solid, new Vector3(p.front - 2.4f, 0f, 5.2f), 90f);
        }
    }
}
