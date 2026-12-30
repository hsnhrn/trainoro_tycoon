using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Trainoro.EditorTools
{
    /// <summary>
    /// CITY-001 (DR-119): the playful, futuristic look of the first hall. One shared colour material ("City": every plain
    /// colour, dark glass and light line is one draw call), a few pictures on the hall's own materials, the white wave with the
    /// planted roof, wood ribs, and the even blue floor. Shapes come from <c>ArtSource/Concepts/FutureCity</c>.
    /// The walls stay straight (rooms are attached on every side); the wave stands above the highest room (5 m).
    /// </summary>
    public static partial class TrainingHallBuilder
    {
        const string CityTextures = "Assets/Trainoro/Art/Textures/City";
        /// <summary>How far the wave stands out from the wall; the two wings are 1.3 m apart.</summary>
        const float WaveOut = 0.55f;

        [MenuItem("Trainoro/City Look/Build First Hall (then Bake Lighting)")]
        public static void BuildCityHall()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[Trainoro] Leave Play Mode first."); return; }
            const string scene = "Assets/Trainoro/Scenes/TrainingHall.unity";
            if (EditorSceneManager.GetActiveScene().path != scene) EditorSceneManager.OpenScene(scene);
            AssetDatabase.Refresh();
            LoadMaterials();
            CityMaterials();
            BarrierPrefab();
            var kit = AssetDatabase.LoadAssetAtPath<RoomKit>(RoomKitPath);
            BuildCanopy(kit);
            EditorUtility.SetDirty(kit);
            UpdateHallShell();
            BuildSurroundings();
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            Debug.Log("[Trainoro] City look: first hall built. Run Trainoro → Bake Lighting.");
        }

        /// <summary>For a batch editor: builds the hall, bakes its light with today's lamps and settings, saves and quits.</summary>
        public static void BuildAndBakeCityHall()
        {
            BuildCityHall();
            Lightmapping.bakeCompleted += () => EditorApplication.delayCall += () => EditorApplication.Exit(0);
            BakeLighting();
        }

        // ------------------------------------------------------------------ Materials

        static Texture2D CityTex(string name, int size, bool data = false, bool cells = false, bool clampV = false)
        {
            string path = $"{CityTextures}/{name}.png";
            if (!(AssetImporter.GetAtPath(path) is TextureImporter t)) { Debug.LogWarning($"[Trainoro] {path} missing."); return null; }
            var android = t.GetPlatformTextureSettings("Android");
            var wrapV = cells || clampV ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            var format = cells ? TextureImporterFormat.RGBA32 : TextureImporterFormat.ASTC_6x6;
            if (t.sRGBTexture == data || t.maxTextureSize != size || t.mipmapEnabled == cells || t.wrapModeV != wrapV || !android.overridden || android.format != format)
            {
                t.sRGBTexture = !data;
                t.maxTextureSize = size;
                t.mipmapEnabled = !cells;
                t.filterMode = cells ? FilterMode.Point : FilterMode.Bilinear;
                t.textureCompression = cells ? TextureImporterCompression.Uncompressed : TextureImporterCompression.Compressed;
                t.npotScale = TextureImporterNPOTScale.None;
                t.wrapModeU = cells ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                t.wrapModeV = wrapV;
                t.anisoLevel = cells ? 1 : 4;
                t.alphaIsTransparency = false;
                t.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = size, format = format, compressionQuality = 100 });
                t.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>A picture on a material: colour, shine in its alpha when <paramref name="shine"/> is set, no relief.</summary>
        static void CityPicture(string mat, string tex, Vector2 scale, float smoothness, bool shine, int size, bool clampV = false)
        {
            if (!_mats.TryGetValue(mat, out var m)) _mats[mat] = m = Mat(mat, Color.white, smoothness);
            m.SetTexture("_BaseMap", CityTex(tex, size, clampV: clampV));
            m.SetTextureScale("_BaseMap", scale);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_SmoothnessTextureChannel", shine ? 1f : 0f);
            if (shine) m.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A"); else m.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            m.SetTexture("_BumpMap", null);
            m.DisableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(m);
        }

        /// <summary>
        /// CITY-001 step 2: every piece of furniture and the rooms' materials again, with new shop pictures: the hall's
        /// equipment, the room kit, the shop items and Crown Bay's items (in this order: the kit starts the lists afresh).
        /// </summary>
        [MenuItem("Trainoro/City Look/Build Furniture And Rooms")]
        public static void BuildCityRooms()
        {
            UpdateEquipment();
            BuildRoomKit();
            BuildShopItems();
            BuildCrownKit();
            RenderTemplateIcons();
            AssetDatabase.SaveAssets();
        }

        /// <summary>The shared colour material and the first hall's pictures (on the materials it already used).</summary>
        static void CityMaterials()
        {
            var city = Mat("City", Color.white, 1f);
            city.SetTexture("_BaseMap", CityTex("T_City", 64, cells: true));
            city.SetTexture("_MetallicGlossMap", CityTex("T_CityShine", 64, data: true, cells: true));
            city.EnableKeyword("_METALLICSPECGLOSSMAP");
            city.SetTexture("_EmissionMap", CityTex("T_CityGlow", 64, cells: true));
            city.EnableKeyword("_EMISSION");
            city.SetColor("_EmissionColor", Color.white * 1.5f);
            city.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack; // light lines glow, the bake's lamps stay the same
            EditorUtility.SetDirty(city);
            _mats["City"] = city;
            _mats["CityTop"] = Mat("CityTop", new Color(0.9f, 0.905f, 0.9f), 0.4f);

            CityPicture("CityGlassFront", "T_CityGlassFront", new Vector2(1f / 4f, 1f / 8f), 1f, true, 1024);
            CityPicture("Facade", "T_CityPanelFront", new Vector2(1f / 4f, 1f / 8f), 1f, true, 1024);
            CityPicture("Wall", "T_CityWall", Vector2.one, 0.2f, false, 512);
            CityPicture("Wainscot", "T_CityBand", Vector2.one, 0.3f, false, 256, clampV: true);
            CityPicture("Pavement", "T_CityPaving", new Vector2(0.5f, 0.5f), 0.2f, false, 512);
            if (_mats.TryGetValue("SportsFloor", out var floor))
            {
                floor.SetTexture("_BaseMap", CityTex("T_CityFloor", 1024));
                floor.SetColor("_BaseColor", Color.white);
                EditorUtility.SetDirty(floor);
            }
            if (_mats.TryGetValue("Grass", out var grass)) // ApplySiteTextures puts the older picture on (GFX-001 replaced it)
            {
                grass.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Trainoro/Art/Textures/Look/T_GrassBlades.png"));
                EditorUtility.SetDirty(grass);
            }
            foreach (var paint in new[] { "CarRed", "CarBlue", "CarSilver", "CarDeepGreen" }) if (_mats.ContainsKey(paint)) SiteMaterials()[paint](); // today's colours
            if (_mats.TryGetValue("Barrier", out var barrier)) { barrier.SetColor("_BaseColor", new Color(0.04f, 0.17f, 0.5f)); EditorUtility.SetDirty(barrier); }
        }

        // ------------------------------------------------------------------ Inside

        /// <summary>One even floor from wall to wall, with a thin orange and white line along the walls (outside the build grid's tables).</summary>
        static void CityHallFloor(Transform root)
        {
            var shell = root.Find("Shell");
            var under = shell != null ? shell.Find("BaseFloor") : null;
            if (under == null) return;
            under.GetComponent<MeshRenderer>().sharedMaterial = _mats["SportsFloor"];
            var old = shell.Find("FloorLine");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var m = new CityMesh();
            float hx = HallLength / 2f, hz = HallWidth / 2f;
            void Line(float d, float w, CityColour c)
            {
                m.Colour = c;
                float x = hx - d, z = hz - d;
                void Strip(float x0, float x1, float z0, float z1) => m.Quad(new Vector3(x0, 0.003f, z0), new Vector3(x1, 0.003f, z0), new Vector3(x1, 0.003f, z1), new Vector3(x0, 0.003f, z1), Vector3.up);
                Strip(-x, x, z - w, z); Strip(-x, x, -z, -z + w);
                Strip(-x, -x + w, -z + w, z - w); Strip(x - w, x, -z + w, z - w);
            }
            Line(0.32f, 0.07f, CityColour.Orange);
            Line(0.44f, 0.03f, CityColour.White);
            var r = m.Save(shell, "FloorLine", UnityEngine.Rendering.ShadowCastingMode.Off);
            GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI);
        }

        /// <summary>Two panels of wood ribs on the far wall, round its columns (x ±4): between the bays for the sponsors' signs, their
        /// tops in a wave, 7 cm deep so rooms built against the wall cover them.</summary>
        static void CityWallRibs(Transform kit)
        {
            var m = new CityMesh();
            float z = HallWidth / 2f;
            const float pitch = 0.13f, half = 0.036f, deep = 0.075f;
            foreach (var middle in new[] { -4f, 4f })
            for (int i = -7; i <= 7; i++)
            {
                float x = middle + i * pitch;
                float y0 = 1.22f, y1 = 4.9f + 0.5f * Mathf.Sin(i * 0.42f * Mathf.Sign(middle) + 0.4f) + 0.12f * Mathf.Sin(i * 1.1f);
                m.Colour = CityColour.Wood;
                m.Quad(new Vector3(x - half, y0, z - deep), new Vector3(x + half, y0, z - deep), new Vector3(x + half, y1, z - deep), new Vector3(x - half, y1, z - deep), Vector3.back);
                m.Colour = CityColour.DarkWood;
                m.Quad(new Vector3(x - half, y0, z), new Vector3(x - half, y0, z - deep), new Vector3(x - half, y1, z - deep), new Vector3(x - half, y1, z), Vector3.left);
                m.Quad(new Vector3(x + half, y0, z - deep), new Vector3(x + half, y0, z), new Vector3(x + half, y1, z), new Vector3(x + half, y1, z - deep), Vector3.right);
                m.Quad(new Vector3(x - half, y0, z), new Vector3(x + half, y0, z), new Vector3(x + half, y0, z - deep), new Vector3(x - half, y0, z - deep), Vector3.down);
                m.Quad(new Vector3(x - half, y1, z), new Vector3(x + half, y1, z), new Vector3(x + half, y1, z - deep), new Vector3(x - half, y1, z - deep), Vector3.up);
            }
            m.Save(kit, "Ribs", UnityEngine.Rendering.ShadowCastingMode.Off, inMemory: true); // merged with the kit
        }

        /// <summary>What <see cref="RoomsView"/> needs to build the walls that open at runtime in the same look.</summary>
        static void CityRooms(Transform root)
        {
            var rooms = root.GetComponent<RoomsView>();
            if (rooms == null) return;
            Undo.RecordObject(rooms, "City look");
            rooms.cityMaterial = _mats["City"];
            rooms.hallFrontMaterial = _mats["CityGlassFront"];
            rooms.roofOverride = _mats["Grass"];
            EditorUtility.SetDirty(rooms);
        }

        // ------------------------------------------------------------------ The wave

        /// <summary>
        /// The white wave round a wing's roof with a line of <paramref name="accent"/> under it, the planted roof and its round roof
        /// lights. All of it belongs to <c>wing.roofs</c>: it goes when the camera looks in. <paramref name="low"/> is the lowest
        /// point of its lower edge (rooms beside the hall reach 5.2 m).
        /// </summary>
        static void CityRoof(FacadeCutaway.Wing wing, Transform parent, string name, Rect r, float roofY, float low, float phase, CityColour accent)
        {
            const int side = 14, corner = 7;
            const float radius = 1.75f; // the wall's square corner stays inside the round one
            var path = new List<(Vector2 p, Vector2 n)>();
            var c = r.center;
            float hx = r.width / 2f + WaveOut, hz = r.height / 2f + WaveOut;
            void Arc(float sx, float sz, float start)
            {
                var m0 = c + new Vector2(sx * (hx - radius), sz * (hz - radius));
                for (int i = 0; i < corner; i++)
                {
                    float a = (start + 90f * i / (corner - 1)) * Mathf.Deg2Rad;
                    var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    path.Add((m0 + d * radius, d));
                }
            }
            void Straight(Vector2 a, Vector2 b, Vector2 n) { for (int i = 1; i < side; i++) path.Add((Vector2.Lerp(a, b, i / (float)side), n)); }
            Arc(1f, -1f, -90f); Straight(path[path.Count - 1].p, c + new Vector2(hx, hz - radius), Vector2.right);
            Arc(1f, 1f, 0f); Straight(path[path.Count - 1].p, c + new Vector2(-hx + radius, hz), Vector2.up);
            Arc(-1f, 1f, 90f); Straight(path[path.Count - 1].p, c + new Vector2(-hx, -hz + radius), Vector2.left);
            Arc(-1f, -1f, 180f); Straight(path[path.Count - 1].p, c + new Vector2(hx - radius, -hz), Vector2.down);

            var m = new CityMesh();
            int n0 = path.Count;
            // Heights by direction from the middle, so the wave closes on itself.
            float Lo(Vector2 p) { float a = Mathf.Atan2((p.y - c.y) / hz, (p.x - c.x) / hx) + phase; return low + 0.22f + 0.22f * Mathf.Sin(2f * a + 0.5f); }
            float Hi(Vector2 p) { float a = Mathf.Atan2((p.y - c.y) / hz, (p.x - c.x) / hx) + phase; return roofY + 1.45f + 0.75f * Mathf.Sin(a - 0.6f) + 0.16f * Mathf.Sin(3f * a); }
            // Cross-section: (metres out from the wave's outer line, share of the height); a soft round nose at the top.
            var section = new (float o, float h)[] { (-WaveOut - 0.02f, 0f), (-0.12f, 0f), (0f, 0.06f), (0.05f, 0.45f), (0f, 0.80f), (-0.16f, 0.96f), (-0.42f, 1f), (-0.72f, 0.95f), (-0.82f, 0.84f) };
            Vector3 At(int i, int k)
            {
                var (p, n) = path[i % n0]; var s = section[k];
                float lo = Lo(p), hi = Hi(p);
                var q = p + n * s.o;
                return new Vector3(q.x, k == section.Length - 1 ? roofY - 0.1f : Mathf.Lerp(lo, hi, s.h), q.y);
            }
            m.Colour = CityColour.White;
            m.Grid(n0, section.Length, At, (i, k) => { var (_, n) = path[i % n0]; return new Vector3(n.x, 0f, n.y); });
            // The line of colour hangs just under the front edge.
            m.Colour = accent;
            m.Grid(n0, 4, (i, k) =>
            {
                var (p, n) = path[i % n0]; float lo = Lo(p);
                var q = p + n * (k == 0 ? -0.24f : k == 3 ? -0.10f : k == 1 ? -0.18f : -0.04f);
                return new Vector3(q.x, k == 0 ? lo + 0.01f : k == 3 ? lo + 0.02f : k == 1 ? lo - 0.09f : lo - 0.08f, q.y);
            }, (i, k) => { var (_, n) = path[i % n0]; return new Vector3(n.x, -1f, n.y); });
            // Round roof lights.
            foreach (var (x, z, q) in new[] { (-0.27f, 0.05f, 1.7f), (0.03f, -0.1f, 1.25f), (0.29f, 0.08f, 1.5f) })
                RoofLight(m, new Vector3(c.x + x * r.width, roofY, c.y + z * r.height), q);
            var wave = m.Save(parent, "Wave_" + name, UnityEngine.Rendering.ShadowCastingMode.TwoSided);
            wing.roofs.Add(wave);

            // The planted roof, inside the wave.
            var green = new MeshBuild();
            green.Quad(new Vector3(r.xMin, roofY, r.yMin), new Vector3(r.xMax, roofY, r.yMin), new Vector3(r.xMax, roofY, r.yMax), new Vector3(r.xMin, roofY, r.yMax), Vector3.up);
            wing.roofs.Add(green.Save(parent, "Roof_" + name, "Grass", castShadows: true));
        }

        static void RoofLight(CityMesh m, Vector3 at, float radius)
        {
            const int n = 20;
            m.Colour = CityColour.White;
            var ring = new (float r, float y)[] { (radius + 0.28f, -0.02f), (radius + 0.24f, 0.34f), (radius + 0.06f, 0.4f), (radius, 0.3f) };
            Vector3 P(int i, float r, float y) { float a = i * Mathf.PI * 2f / n; return at + new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r); }
            m.Grid(n, ring.Length, (i, k) => P(i, ring[k].r, ring[k].y), (i, k) => P(i, 1f, 0f) - at);
            m.Colour = CityColour.Sky;
            var dome = new (float r, float y)[] { (radius, 0.3f), (radius * 0.72f, 0.52f), (0.01f, 0.62f) };
            m.Grid(n, dome.Length, (i, k) => P(i, dome[k].r, dome[k].y), (i, k) => Vector3.up);
        }

        /// <summary>A mesh in the City material: every face in one colour of its picture.</summary>
        sealed class CityMesh
        {
            readonly List<Vector3> _v = new List<Vector3>(), _n = new List<Vector3>();
            readonly List<Vector2> _uv = new List<Vector2>();
            readonly List<int> _t = new List<int>();
            public CityColour Colour;
            /// <summary>Another material than "City": then the UVs are metres on the ground plan.</summary>
            public string Material;
            Vector2 UV(Vector3 p) => Material == null ? CityLook.UV(Colour) : new Vector2(p.x, p.z);
            public int Triangles => _t.Count / 3;

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
            {
                int i = _v.Count;
                foreach (var p in new[] { a, b, c, d }) { _v.Add(p); _n.Add(normal); _uv.Add(UV(p)); }
                Face(i, i + 1, i + 2, normal); Face(i, i + 2, i + 3, normal);
            }

            void Face(int a, int b, int c, Vector3 normal)
            {
                var g = Vector3.Cross(_v[b] - _v[a], _v[c] - _v[a]);
                if (g.sqrMagnitude < 1e-12f) return;
                if (Vector3.Dot(g, normal) >= 0f) { _t.Add(a); _t.Add(b); _t.Add(c); } else { _t.Add(a); _t.Add(c); _t.Add(b); }
            }

            /// <summary>A ring (or, not <paramref name="closed"/>, a strip) of <paramref name="around"/> stations with <paramref name="across"/> points each, smoothly shaded.
            /// <paramref name="outward"/> says roughly where the outside is at the middle of the strip.</summary>
            public void Grid(int around, int across, System.Func<int, int, Vector3> at, System.Func<int, int, Vector3> outward, bool closed = true)
            {
                int b = _v.Count;
                for (int i = 0; i < around; i++) for (int k = 0; k < across; k++) { var p = at(i, k); _v.Add(p); _uv.Add(UV(p)); _n.Add(Vector3.zero); }
                int I(int i, int k) => b + (i % around) * across + k;
                // One turning direction for the whole strip, decided at its middle.
                int mid = (across - 1) / 2;
                var g = Vector3.Cross(_v[I(1, mid)] - _v[I(0, mid)], _v[I(1, mid + 1)] - _v[I(0, mid)]);
                bool same = Vector3.Dot(g, outward(0, mid)) >= 0f;
                for (int i = 0; i < (closed ? around : around - 1); i++)
                    for (int k = 0; k < across - 1; k++)
                    {
                        int p = I(i, k), q = I(i + 1, k), s = I(i + 1, k + 1), u = I(i, k + 1);
                        if (same) { _t.AddRange(new[] { p, q, s, p, s, u }); } else { _t.AddRange(new[] { p, s, q, p, u, s }); }
                        var n = Vector3.Cross(_v[s] - _v[p], _v[u] - _v[q]); if (!same) n = -n;
                        foreach (var x in new[] { p, q, s, u }) _n[x] += n;
                    }
                for (int i = b; i < _v.Count; i++) _n[i] = _n[i].normalized;
            }

            public Renderer Save(Transform parent, string name, UnityEngine.Rendering.ShadowCastingMode shadows, bool inMemory = false)
            {
                var mesh = new Mesh();
                string path = $"{SiteMeshFolder}/City_{name}.asset";
                bool isNew = true;
                if (!inMemory)
                {
                    EnsureFolder(SiteMeshFolder);
                    var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if (saved != null) { mesh = saved; isNew = false; mesh.Clear(); }
                }
                mesh.name = "City_" + name;
                mesh.SetVertices(_v); mesh.SetNormals(_n); mesh.SetUVs(0, _uv); mesh.SetTriangles(_t, 0);
                mesh.RecalculateTangents(); mesh.RecalculateBounds();
                if (!inMemory)
                {
                    Unwrapping.GenerateSecondaryUVSet(mesh);
                    if (isNew) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
                    Debug.Log($"[Trainoro] City_{name}: {Triangles} triangles.");
                }
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = _mats[Material ?? "City"];
                r.shadowCastingMode = shadows;
                return r;
            }
        }
    }
}
