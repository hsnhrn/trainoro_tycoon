using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Trainoro.EditorTools
{
    /// <summary>
    /// SITE-001 (DR-037): the sports centre around the club, decoration only. Blockout shapes until Codex delivers ART-005.
    /// <list type="bullet">
    /// <item>Site: grass, road (south), car park with 20 bays west of the annex entrance, paths, trees, hedges, lamps, sign.</item>
    /// <item>Façade: outer walls 0.35 m outside the club wing (hall + annex) and the neighbour wing, parapets and roofs;
    /// <see cref="FacadeCutaway"/> opens the wing the camera looks into (near walls → 1.2 m stubs, roof off).</item>
    /// <item>Neighbour wing north of the hall (22 × 18 m, 7 m): two badminton courts; <see cref="NeighbourHallLife"/>.</item>
    /// <item>Cars: 12 parked (static) + moving cars (<see cref="CarParkLife"/>).</item>
    /// </list>
    /// Built under the hall root (hall-local metres). Menu: Trainoro → Build Surroundings; re-run Bake Lighting afterwards.
    /// </summary>
    public static partial class TrainingHallBuilder
    {
        public const string SurroundingsRootName = "Surroundings";
        const string SiteMeshFolder = "Assets/Trainoro/Art/Meshes/Surroundings";
        const float FacadeT = 0.35f, StubHeight = 1.2f, ParapetHeight = 0.6f, RoofLift = 0.15f;
        const float GroundTop = -0.1f, PavedTop = -0.09f;
        // Neighbour wing (inside).
        const float NXMin = -11f, NXMax = 11f, NZMin = 9f, NZMax = 27f, NHeight = 7f;
        const float NDoorZ = 12f, NDoorWidth = 1.8f, NDoorTop = 2.5f;
        // Car park.
        // ROOM-001: 10 m further west than SITE-001, so the building plot (x −27.35 … −11.35) stays free.
        const float BayDepth = 5f, BayWidth = 2.5f, AisleX = -39f, EastBayX = -33.5f, WestBayX = -44.5f;
        static readonly int[] ParkedBays = { 0, 1, 3, 4, 6, 9, 10, 12, 13, 15, 17, 19 };

        static Dictionary<string, System.Func<Material>> SiteMaterials() => new Dictionary<string, System.Func<Material>>
        {
            ["Grass"] = () => Mat("Grass", new Color(0.25f, 0.42f, 0.18f), 0.05f),
            ["Asphalt"] = () => Mat("Asphalt", new Color(0.17f, 0.17f, 0.18f), 0.15f),
            ["Pavement"] = () => Mat("Pavement", new Color(0.62f, 0.6f, 0.56f), 0.1f),
            ["Facade"] = () => Mat("Facade", new Color(0.56f, 0.61f, 0.67f), 0.3f, 0.15f),
            ["Roof"] = () => Mat("Roof", new Color(0.24f, 0.25f, 0.27f), 0.1f),
            ["Bark"] = () => Mat("Bark", new Color(0.3f, 0.22f, 0.15f), 0.1f),
            ["Leaves"] = () => Mat("Leaves", new Color(0.19f, 0.37f, 0.14f), 0.05f),
            ["CarRed"] = () => Mat("CarRed", new Color(0.88f, 0.32f, 0.05f), 0.75f, 0.1f),
            ["CarBlue"] = () => Mat("CarBlue", new Color(0.05f, 0.22f, 0.66f), 0.75f, 0.1f),
            ["CarSilver"] = () => Mat("CarSilver", new Color(0.88f, 0.89f, 0.9f), 0.75f, 0.05f),
            ["CarGlass"] = () => Mat("CarGlass", new Color(0.06f, 0.08f, 0.1f), 0.9f),
            // ART-021 luxury cars: bright chrome trim and four deep paints.
            ["CarChrome"] = () => Mat("CarChrome", new Color(0.82f, 0.84f, 0.87f), 0.9f, 1f),
            ["CarBlack"] = () => Mat("CarBlack", new Color(0.025f, 0.025f, 0.03f), 0.85f, 0.4f),
            ["CarPearl"] = () => Mat("CarPearl", new Color(0.86f, 0.85f, 0.8f), 0.8f, 0.3f),
            ["CarGraphite"] = () => Mat("CarGraphite", new Color(0.2f, 0.21f, 0.23f), 0.8f, 0.6f),
            ["CarDeepGreen"] = () => Mat("CarDeepGreen", new Color(0.05f, 0.45f, 0.44f), 0.85f, 0.2f),
            ["CourtGreen"] = () => Mat("CourtGreen", new Color(0.12f, 0.42f, 0.3f), 0.35f),
            ["LampHead"] = () => Mat("LampHead", new Color(0.95f, 0.95f, 0.9f), 0.5f, 0f, false, new Color(1f, 0.95f, 0.85f) * 1.2f),
        };

        [MenuItem("Trainoro/Build Surroundings (sports centre, car park)")]
        public static void BuildSurroundings()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[Trainoro] Leave Play Mode first."); return; }
            LoadMaterials();
            foreach (var kv in SiteMaterials()) if (!_mats.ContainsKey(kv.Key)) _mats[kv.Key] = kv.Value();
            ApplySiteTextures();
            CityMaterials(); // CITY-001
            AssetDatabase.SaveAssets();
            var root = GameObject.Find(RootName);
            if (root == null) { Debug.LogError($"[Trainoro] No '{RootName}' in the open scene."); return; }

            var old = root.transform.Find(SurroundingsRootName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var sur = Child(SurroundingsRootName, root.transform);
            EnsureFolder(SiteMeshFolder);

            // The old 60 m ground box stays for its collider; its visual is replaced by the site.
            var oldGround = root.transform.Find("Shell/Ground");
            if (oldGround != null && oldGround.TryGetComponent<MeshRenderer>(out var og))
            {
                og.enabled = false;
                GameObjectUtility.SetStaticEditorFlags(oldGround.gameObject, StaticEditorFlags.BatchingStatic);
            }

            BuildSite(Child("Site", sur));
            var facade = Child("Facade", sur).gameObject.AddComponent<FacadeCutaway>();
            BuildFacades(facade);
            BuildNeighbourWing(Child("Neighbour", sur), facade);
            BuildCarPark(Child("CarPark", sur));
            WidenCamera();
            CityRooms(root.transform);
            ReopenHallWallIfBuiltAtRuntime(root.transform);

            EditorSceneManager.MarkSceneDirty(root.scene);
            Debug.Log("[Trainoro] Surroundings built. Run Trainoro → Bake Lighting.");
        }

        static void WidenCamera()
        {
            var cam = Camera.main;
            var orbit = cam != null ? cam.GetComponent<OrbitCameraController>() : null;
            if (orbit == null) return;
            Undo.RecordObject(orbit, "Camera bounds");
            orbit.focusBoundsMin = new Vector2(-36f, -14f); // ROOM-001: plot and car park
            orbit.focusBoundsMax = new Vector2(24f, 25f);   // DR-048: the east plot
            EditorUtility.SetDirty(orbit);
        }

        // ------------------------------------------------------------------ Site

        static void BuildSite(Transform site)
        {
            var parts = Child("Parts", site);
            // Metre UVs so the ART-005 textures tile at their real size.
            void Slab(string name, float x0, float x1, float z0, float z1, float top, string mat) =>
                MetreBox(name, parts, new Vector3((x0 + x1) / 2f, top - 0.01f, (z0 + z1) / 2f), new Vector3(x1 - x0, 0.02f, z1 - z0), mat);

            Slab("Grass", -75f, 55f, -45f, 60f, GroundTop, "Grass");
            Slab("Road", -75f, 55f, -23f, -16f, PavedTop, "Asphalt");
            Slab("CarPark", -48f, -30f, -16f, 14f, PavedTop, "Asphalt");
            Slab("Apron_Club", -30f, 13.5f, -12.5f, 8f, PavedTop, "Pavement"); // incl. the building plot (and DR-048 the south plot)
            Slab("Apron_East", 13.5f, 24.5f, -12.5f, 8f, PavedTop, "Pavement");  // DR-048: the east plot (x 11.35 … 23.35)
            Slab("Apron_Neighbour", -13.5f, 13.5f, 8f, 29.5f, PavedTop, "Pavement");
            Slab("Path_Neighbour", -30f, -13.5f, 11f, 13f, PavedTop, "Pavement");

            // Road markings: dashed centre line.
            for (float x = -73f; x < 54f; x += 6f)
                Box("RoadDash", parts, new Vector3(x, PavedTop + 0.002f, -19.5f), new Vector3(3f, 0.004f, 0.15f), "White", false);

            // Bays: dividers, back lines, kerbs.
            foreach (var (bx, sign) in new[] { (EastBayX, 1f), (WestBayX, -1f) })
            {
                for (int k = 0; k <= 10; k++)
                    Box("BayLine", parts, new Vector3(bx, PavedTop + 0.002f, -12.5f + k * BayWidth), new Vector3(BayDepth, 0.004f, 0.1f), "White", false);
                float kerbX = bx + sign * (BayDepth / 2f + 0.1f);
                MetreBox("Kerb", parts, new Vector3(kerbX, PavedTop + 0.07f, 0f), new Vector3(0.2f, 0.16f, 25f), "Pavement");
            }

            // Lamps along the aisle, arms over the aisle.
            foreach (var x in new[] { AisleX + 3.2f, AisleX - 3.2f })
                foreach (var z in new[] { -10f, 0f, 10f })
                {
                    if (PlaceModel("LampPost", parts, new Vector3(x, PavedTop, z), x > AisleX ? -90f : 90f) != null) continue;
                    Cylinder("LampPole", parts, new Vector3(x, 3f, z), new Vector3(0.14f, 3f, 0.14f), Quaternion.identity, "Metal", false);
                    Box("LampHead", parts, new Vector3(x, 6.02f, z), new Vector3(0.5f, 0.12f, 0.9f), "LampHead", false);
                }

            // Hedges round the car park (gap for the path to the neighbour wing), trees round the site.
            Hedge(parts, new Vector3(-48.6f, 0f, -16f), new Vector3(-48.6f, 0f, 14f));
            Hedge(parts, new Vector3(-48f, 0f, 14.6f), new Vector3(-30f, 0f, 14.6f));
            Hedge(parts, new Vector3(-48.1f, 0f, -15.6f), new Vector3(-43.5f, 0f, -15.6f));
            Hedge(parts, new Vector3(-35.2f, 0f, -15.6f), new Vector3(-30f, 0f, -15.6f));
            var trees = new List<Vector3>();
            // DR-048: none in front of the south plot (x −11 … 11) or beside the east plot: their rooms reach the paving's edge.
            for (float x = -70f; x <= 50f; x += 9f) if (x < -50f || x > 26f) trees.Add(new Vector3(x, 0f, -13.5f));
            for (float x = -70f; x <= 50f; x += 9f) trees.Add(new Vector3(x, 0f, -27f));
            for (float z = -6f; z <= 52f; z += 9f) { trees.Add(new Vector3(-56f, 0f, z)); trees.Add(new Vector3(30f, 0f, z)); }
            for (float x = -40f; x <= 25f; x += 9f) trees.Add(new Vector3(x, 0f, 42f));
            int n = 0;
            foreach (var p in trees) Tree(parts, p, 0.85f + 0.3f * Mathf.PerlinNoise(p.x * 0.31f, p.z * 0.27f), n++);

            // ROOM-001: the entrance canopy now comes with the reception's street door (RoomsView). Glass link between the wings.
            var link = PlaceModel("GlassLink", parts, new Vector3(7.5f, PavedTop, 8f), 0f);
            if (link != null) CentreOn(link, new Vector3(7.5f, 0f, 8f));
            else
            {
                Box("Link_Glass_W", parts, new Vector3(6f, 1.5f, 8f), new Vector3(0.05f, 3f, 1.3f), "Glass", false);
                Box("Link_Glass_E", parts, new Vector3(9f, 1.5f, 8f), new Vector3(0.05f, 3f, 1.3f), "Glass", false);
                Box("Link_Roof", parts, new Vector3(7.5f, 3.05f, 8f), new Vector3(3.2f, 0.1f, 1.4f), "Roof", false);
            }

            // By the entrance: a bike rack and two benches facing out (ART-005 only).
            // Between the car park and the building plot: a bike rack and two benches facing the car park.
            var rack = PlaceModel("BikeRack", parts, new Vector3(-28.7f, PavedTop, 2f), 90f);
            if (rack != null) CentreOn(rack, new Vector3(-28.7f, 0f, 2f));
            foreach (var z in new[] { -8f, 5.5f })
            {
                var bench = PlaceModel("Bench_Outdoor", parts, new Vector3(-28.8f, PavedTop, z), -90f);
                if (bench != null) CentreOn(bench, new Vector3(-28.8f, 0f, z));
            }

            Sign(site, parts, new Vector3(-46f, 0f, -16.9f));

            MergeSurroundings(parts.gameObject, "Site", lightmapScale: 0.03f, castShadows: true);
        }

        /// <summary>A hedge from <paramref name="a"/> to <paramref name="b"/> (axis-aligned): ART-005 2 m segments stretched to
        /// fit exactly, or one blockout box.</summary>
        static void Hedge(Transform parent, Vector3 a, Vector3 b)
        {
            float len = Vector3.Distance(a, b);
            bool alongZ = Mathf.Abs(b.z - a.z) > Mathf.Abs(b.x - a.x);
            if (HasModel("Hedge_2m"))
            {
                int count = Mathf.Max(1, Mathf.RoundToInt(len / 2f));
                float stretch = len / (count * 2f);
                for (int i = 0; i < count; i++)
                {
                    var at = Vector3.Lerp(a, b, (i + 0.5f) / count);
                    PlaceModel("Hedge_2m", parent, new Vector3(at.x, GroundTop, at.z), alongZ ? 90f : 0f, new Vector3(stretch, 1f, 1f));
                }
                return;
            }
            var mid = (a + b) / 2f;
            Box("Hedge", parent, new Vector3(mid.x, 0.45f, mid.z), alongZ ? new Vector3(0.9f, 1.1f, len) : new Vector3(len, 1.1f, 0.9f), "Leaves", false);
        }

        /// <summary>
        /// A small prefab (racket, shuttle) from an ART-005 model for the neighbour's players: shared materials, no shadows,
        /// one mesh asset per part (doubled faces for <paramref name="twoSided"/>). Null if the model is missing.
        /// </summary>
        static GameObject HandPropPrefab(string model, params string[] twoSided)
        {
            // A neutral root (identity rotation) around the model, so code can turn the prop freely without losing the
            // FBX root's axis conversion.
            var root = new GameObject(model);
            try
            {
                var inst = PlaceModel(model, root.transform, Vector3.zero, 0f, null, "CarRed", twoSided);
                if (inst == null) return null;
                foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true))
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    var mf = r.GetComponent<MeshFilter>();
                    if (AssetDatabase.Contains(mf.sharedMesh)) continue;
                    // A doubled in-memory mesh must be an asset for the prefab to keep it.
                    string path = $"{SiteMeshFolder}/{model}_{r.name}.asset";
                    // Update an existing asset in place: replacing it broke the prefab's reference on rebuilds.
                    var src = mf.sharedMesh;
                    var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    bool isNew = saved == null;
                    if (isNew) saved = new Mesh();
                    saved.Clear();
                    saved.vertices = src.vertices; saved.normals = src.normals; saved.uv = src.uv; saved.triangles = src.triangles;
                    saved.RecalculateBounds();
                    saved.name = System.IO.Path.GetFileNameWithoutExtension(path);
                    if (isNew) AssetDatabase.CreateAsset(saved, path); else EditorUtility.SetDirty(saved);
                    mf.sharedMesh = saved;
                }
                EnsureFolder(EnvPrefabFolder);
                AssetDatabase.SaveAssets(); // write new mesh assets first, or the prefab loads with a missing mesh
                return PrefabUtility.SaveAsPrefabAsset(root, $"{EnvPrefabFolder}/{model}.prefab");
            }
            finally { Object.DestroyImmediate(root); }
        }

        static void Tree(Transform parent, Vector3 at, float scale, int i)
        {
            // ART-005: two broadleaf shapes and a conifer, mixed by position; random turn.
            string[] kinds = { "Tree_Deciduous_A", "Tree_Deciduous_B", "Tree_Deciduous_A", "Tree_Conifer", "Tree_Deciduous_B" };
            int pick = Mathf.Abs(Mathf.RoundToInt(at.x * 7f + at.z * 13f)) % kinds.Length;
            if (PlaceModel(kinds[pick], parent, new Vector3(at.x, GroundTop, at.z), i * 37f, Vector3.one * scale) != null) return;
            Cylinder($"Trunk_{i}", parent, at + new Vector3(0f, 1.3f * scale, 0f), new Vector3(0.3f, 1.3f, 0.3f) * scale, Quaternion.identity, "Bark", false);
            Primitive(PrimitiveType.Sphere, $"Crown_{i}", parent, at + new Vector3(0f, 3.6f * scale, 0f),
                new Vector3(3.4f, 3.0f, 3.4f) * scale, Quaternion.Euler(0f, i * 37f, 0f), "Leaves", false);
        }

        /// <summary>Club sign by the car-park gate (south face, readable from the road). Board and posts go into the merged
        /// site parts (no extra draw calls); only the two texts are their own renderers.</summary>
        static void Sign(Transform site, Transform parts, Vector3 at)
        {
            var sign = Child("Sign", site);
            sign.localPosition = at;
            // ART-005 sign: blank face 0.125 m in front of the pivot, turned to face the road (−z); the text floats 0.14 m out.
            if (PlaceModel("Sign_Club", parts, new Vector3(at.x, PavedTop, at.z), 180f) == null)
            {
                Box("SignBoard", parts, at + new Vector3(0f, 1.5f, 0f), new Vector3(3.6f, 1.4f, 0.25f), "Roof", false);
                foreach (var dx in new[] { -1.4f, 1.4f })
                    Box("SignPost", parts, at + new Vector3(dx, 0.4f, 0f), new Vector3(0.15f, 0.8f, 0.15f), "Metal", false);
            }
            Text(sign, "Name", "TRAINORO TTC", new Vector3(0f, 1.72f, -0.14f), 0.55f, new Color(1f, 0.6f, 0.15f));
            Text(sign, "Line", "TABLE TENNIS · BADMINTON", new Vector3(0f, 1.22f, -0.14f), 0.28f, Color.white);
            GameObjectUtility.SetStaticEditorFlags(sign.gameObject, StaticEditorFlags.BatchingStatic);
        }

        static void Text(Transform parent, string name, string text, Vector3 pos, float size, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var t = go.AddComponent<TextMeshPro>();
            t.text = text;
            t.fontSize = size * 10f;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.fontStyle = FontStyles.Bold;
            t.rectTransform.sizeDelta = new Vector2(3.4f, size * 1.4f);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
        }

        // ------------------------------------------------------------------ Façades

        /// <summary>Rect of a wall's outer face to leave open (a door): along-wall u range, from the ground to <c>top</c>.</summary>
        struct Opening { public float u0, u1, top; }

        /// <summary>
        /// One outer wall: <paramref name="start"/> is its bottom corner on the façade plane, it runs <paramref name="length"/>
        /// along <paramref name="along"/>, its outer face points along <paramref name="normal"/>; the hall's inner wall is
        /// <see cref="FacadeT"/> behind it. Walls from <paramref name="bottom"/> (above the annex roof for the hall's west wall)
        /// to <paramref name="height"/> + parapet. The full wall goes into the wing's combined <paramref name="full"/> mesh;
        /// returns the panel with its own stub (optional) and wall-top cap.
        /// </summary>
        static FacadeCutaway.Panel Side(Transform parent, MeshBuild full, string name, Vector3 start, Vector3 along, float length,
                                        Vector3 normal, float bottom, float height, bool stub, List<Opening> openings)
        {
            float top = height + ParapetHeight;
            // Outer face, around the openings.
            foreach (var (u0, u1, y0) in Spans(length, openings, bottom))
                full.Quad(P(start, along, normal, u0, y0, 0f), P(start, along, normal, u1, y0, 0f),
                          P(start, along, normal, u1, top, 0f), P(start, along, normal, u0, top, 0f), normal);
            // Parapet: inner face over the roof, and its top.
            full.Quad(P(start, along, normal, 0f, height, FacadeT), P(start, along, normal, length, height, FacadeT),
                      P(start, along, normal, length, top, FacadeT), P(start, along, normal, 0f, top, FacadeT), -normal);
            full.Quad(P(start, along, normal, 0f, top, FacadeT), P(start, along, normal, length, top, FacadeT),
                      P(start, along, normal, length, top, 0f), P(start, along, normal, 0f, top, 0f), Vector3.up);

            var panel = new FacadeCutaway.Panel
            {
                normal = normal,
                centre = start + along * (length / 2f) + Vector3.up * ((bottom + top) / 2f),
            };
            // Cap: the top of the inner wall out to the façade, shown over a far wall of an open wing.
            var cap = new MeshBuild();
            cap.Quad(P(start, along, normal, 0f, height, FacadeT), P(start, along, normal, length, height, FacadeT),
                     P(start, along, normal, length, height, 0f), P(start, along, normal, 0f, height, 0f), Vector3.up);
            // Stubs and caps stay enabled in the scene so the lighting bake covers them; FacadeCutaway switches them at runtime.
            panel.cap = cap.Save(parent, name + "_Cap", _cityWing ? "CityTop" : "Facade", castShadows: false);
            if (stub)
            {
                var s = new MeshBuild();
                foreach (var (u0, u1, y0) in Spans(length, openings, 0f))
                {
                    if (y0 >= StubHeight) continue; // inside a door: nothing below the stub top
                    s.Quad(P(start, along, normal, u0, 0f, 0f), P(start, along, normal, u1, 0f, 0f),
                           P(start, along, normal, u1, StubHeight, 0f), P(start, along, normal, u0, StubHeight, 0f), normal);
                    s.Quad(P(start, along, normal, u0, StubHeight, FacadeT), P(start, along, normal, u1, StubHeight, FacadeT),
                           P(start, along, normal, u1, StubHeight, 0f), P(start, along, normal, u0, StubHeight, 0f), Vector3.up);
                }
                panel.stub = s.Save(parent, name + "_Stub", _cityWing ? "CityGlassFront" : "Facade", castShadows: false);
            }
            return panel;
        }

        /// <summary>Along-wall spans of the outer face: full height outside openings, above the door inside them.</summary>
        static IEnumerable<(float u0, float u1, float y0)> Spans(float length, List<Opening> openings, float bottom)
        {
            var cuts = new List<Opening>(openings ?? new List<Opening>());
            cuts.Sort((a, b) => a.u0.CompareTo(b.u0));
            float u = 0f;
            foreach (var o in cuts)
            {
                if (o.u0 > u) yield return (u, o.u0, bottom);
                yield return (o.u0, o.u1, Mathf.Max(bottom, o.top));
                u = o.u1;
            }
            if (u < length) yield return (u, length, bottom);
        }

        static Vector3 P(Vector3 start, Vector3 along, Vector3 normal, float u, float y, float inward) =>
            start + along * u + Vector3.up * y - normal * inward;

        static Renderer Roof(Transform parent, string name, float x0, float x1, float z0, float z1, float y)
        {
            var m = new MeshBuild();
            m.Quad(new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x1, y, z1), new Vector3(x0, y, z1), Vector3.up);
            return m.Save(parent, name, "Roof", castShadows: true);
        }

        /// <summary>CITY-001: <see cref="Side"/> gives its stubs and caps the first hall's new materials (the sites still use their own façade).</summary>
        static bool _cityWing;

        static void BuildFacades(FacadeCutaway facade)
        {
            _cityWing = true;
            var t = facade.transform;
            const float o = FacadeT;
            float hx = HallLength / 2f, hz = HallWidth / 2f, h = HallHeight;
            var clubWalls = new MeshBuild();
            // ROOM-001: the rooms on the plot west of the hall join this wing at runtime (RoomsView) and widen where it opens.
            var club = new FacadeCutaway.Wing { name = "Club", openArea = Rect.MinMaxRect(-hx - o - 0.5f, -hz - 0.5f, hx + 0.5f, hz + 0.5f) };

            // Hall: four full-height walls; the west one with the hall door, which leads onto the building plot.
            club.panels.Add(Side(t, clubWalls, "Hall_North", new Vector3(hx + o, 0f, hz + o), Vector3.left, HallLength + 2 * o, Vector3.forward, 0f, h, true, null));
            club.panels.Add(Side(t, clubWalls, "Hall_East", new Vector3(hx + o, 0f, -hz - o), Vector3.forward, HallWidth + 2 * o, Vector3.right, 0f, h, true, null));
            club.panels.Add(Side(t, clubWalls, "Hall_South", new Vector3(-hx - o, 0f, -hz - o), Vector3.right, HallLength + 2 * o, Vector3.back, 0f, h, true, null));
            // West wall runs from z +7.35 to −7.35 (along −z): the hall door at z = 0 is u = 7.35.
            var hallDoor = new List<Opening> { new Opening { u0 = hz + o - HallDoorWidth / 2f, u1 = hz + o + HallDoorWidth / 2f, top = HallDoorTop } };
            club.panels.Add(Side(t, clubWalls, "Hall_West", new Vector3(-hx - o, 0f, hz + o), Vector3.back, HallWidth + 2 * o, Vector3.left, 0f, h, true, hallDoor));

            club.closedWalls.Add(clubWalls.Save(t, "Club_Walls", "CityGlassFront", castShadows: true));
            CityRoof(club, t, "Hall", new Rect(-hx - o, -hz - o, HallLength + 2f * o, HallWidth + 2f * o), h + RoofLift, 5.55f, 0f, CityColour.Orange);
            facade.wings.Add(club);

            // Neighbour wing.
            var nb = new FacadeCutaway.Wing { name = "Neighbour", openArea = Rect.MinMaxRect(NXMin - 0.5f, NZMin - 0.5f, NXMax + 0.5f, NZMax + 0.5f) };
            float nl = NXMax - NXMin + 2 * o, nw = NZMax - NZMin + 2 * o;
            var ndu = NZMax + o - NDoorZ;
            var nbWalls = new MeshBuild();
            var nDoor = new List<Opening> { new Opening { u0 = ndu - NDoorWidth / 2f, u1 = ndu + NDoorWidth / 2f, top = NDoorTop } };
            nb.panels.Add(Side(t, nbWalls, "Neighbour_North", new Vector3(NXMax + o, 0f, NZMax + o), Vector3.left, nl, Vector3.forward, 0f, NHeight, true, null));
            nb.panels.Add(Side(t, nbWalls, "Neighbour_East", new Vector3(NXMax + o, 0f, NZMin - o), Vector3.forward, nw, Vector3.right, 0f, NHeight, true, null));
            nb.panels.Add(Side(t, nbWalls, "Neighbour_South", new Vector3(NXMin - o, 0f, NZMin - o), Vector3.right, nl, Vector3.back, 0f, NHeight, true, null));
            nb.panels.Add(Side(t, nbWalls, "Neighbour_West", new Vector3(NXMin - o, 0f, NZMax + o), Vector3.back, nw, Vector3.left, 0f, NHeight, true, nDoor));
            nb.closedWalls.Add(nbWalls.Save(t, "Neighbour_Walls", "CityGlassFront", castShadows: true));
            CityRoof(nb, t, "Neighbour", Rect.MinMaxRect(NXMin - o, NZMin - o, NXMax + o, NZMax + o), NHeight + RoofLift, 6.45f, 2.2f, CityColour.Blue);
            facade.wings.Add(nb);

            _cityWing = false;
            foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true)) Static(r, 0.12f);
            EditorUtility.SetDirty(facade);
        }

        // ------------------------------------------------------------------ Neighbour wing

        static void BuildNeighbourWing(Transform wing, FacadeCutaway facade)
        {
            var parts = Child("Parts", wing);
            float cx = (NXMin + NXMax) / 2f, cz = (NZMin + NZMax) / 2f, w = NXMax - NXMin, d = NZMax - NZMin;
            // Floor with a collider: the wing's own NavMesh (NeighbourHallLife) is baked from it.
            // The collider box stays invisible; the visible floor has metre UVs for the tiled sports-vinyl texture.
            var floor = Box("Floor", wing, new Vector3(cx, -0.05f, cz), new Vector3(w, 0.1f, d), "CourtGreen", true);
            Object.DestroyImmediate(floor.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(floor.GetComponent<MeshFilter>());
            var floorView = MetreBox("FloorView", wing, new Vector3(cx, -0.05f, cz), new Vector3(w, 0.1f, d), "CourtGreen", saveAs: "Neighbour_Floor");
            Static(floorView.GetComponent<MeshRenderer>(), 0.4f);
            floorView.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // Inner walls (single-sided, facing in) with a wainscot band; the west wall leaves the door open.
            var walls = Child("Walls", wing);
            void Wall(string name, Vector3 centre, float width, Vector3 inward)
            {
                WallQuad(name, walls, centre + Vector3.up * (NHeight / 2f), width, NHeight, inward, "Wall");
                WallQuad(name + "_Wainscot", walls, centre + Vector3.up * 0.6f + inward * 0.01f, width, 1.2f, inward, "Wainscot");
            }
            Wall("North", new Vector3(cx, 0f, NZMax), w, Vector3.back);
            Wall("South", new Vector3(cx, 0f, NZMin), w, Vector3.forward);
            Wall("East", new Vector3(NXMax, 0f, cz), d, Vector3.left);
            float doorS = NDoorZ - NDoorWidth / 2f, doorN = NDoorZ + NDoorWidth / 2f;
            Wall("West_S", new Vector3(NXMin, 0f, (NZMin + doorS) / 2f), doorS - NZMin, Vector3.right);
            Wall("West_N", new Vector3(NXMin, 0f, (doorN + NZMax) / 2f), NZMax - doorN, Vector3.right);
            WallQuad("West_Lintel", walls, new Vector3(NXMin, (NDoorTop + NHeight) / 2f, NDoorZ), NDoorWidth, NHeight - NDoorTop, Vector3.right, "Wall");
            // One mesh per material (wall, wainscot) instead of 11 quads; no colliders needed (the NavMesh comes from the floor).
            MergeByMaterial(walls.gameObject, "Surroundings/NeighbourWalls", castShadows: true, addCollider: false, lightmapUVs: true);
            foreach (var r in walls.GetComponentsInChildren<MeshRenderer>())
            {
                Static(r, 0.3f);
                r.shadowCastingMode = ShadowCastingMode.TwoSided; // single-sided quads: the sun comes from outside
            }

            // Two badminton courts along z, nets, benches.
            var courts = new List<NeighbourHallLife.Court>();
            foreach (var x in new[] { -5f, 5f })
            {
                CourtLines(parts, new Vector3(x, 0f, cz));
                // ART-005 net and posts (open ribbons: both faces drawn).
                if (PlaceModel("Badminton_NetPosts", parts, new Vector3(x, 0f, cz), 0f, null, "CarRed", "Net") == null)
                {
                    foreach (var s in new[] { -1f, 1f })
                        Cylinder("NetPost", parts, new Vector3(x + s * 3.05f, 0.775f, cz), new Vector3(0.05f, 0.775f, 0.05f), Quaternion.identity, "Metal", false);
                    Box("Net", parts, new Vector3(x, 1.17f, cz), new Vector3(6.1f, 0.76f, 0.01f), "Net", false);
                    Box("NetTape", parts, new Vector3(x, 1.53f, cz), new Vector3(6.1f, 0.04f, 0.014f), "White", false);
                }
                courts.Add(new NeighbourHallLife.Court { spotA = new Vector3(x, 0f, cz - 4.2f), spotB = new Vector3(x, 0f, cz + 4.2f) });
            }
            foreach (var z in new[] { NZMin + 0.6f, NZMax - 0.6f })
            {
                // Benches along the end walls, facing the courts.
                var bench = PlaceModel("Bench_Outdoor", parts, new Vector3(cx, 0f, z), z < cz ? 0f : 180f);
                if (bench != null) CentreOn(bench, new Vector3(cx, 0f, z));
                else Box("Bench", parts, new Vector3(cx, 0.23f, z), new Vector3(3f, 0.45f, 0.4f), "Wood", false);
            }
            MergeSurroundings(parts.gameObject, "Neighbour", lightmapScale: 0.3f, castShadows: true);

            // Nothing inside is drawn while the wing's roof is on (saves its draw calls and shadow casters).
            var nb = facade.wings.Find(x => x.name == "Neighbour");
            if (nb != null)
                foreach (var r in wing.GetComponentsInChildren<MeshRenderer>(true)) nb.interior.Add(r);

            var life = wing.gameObject.AddComponent<NeighbourHallLife>();
            life.courts = courts;
            life.door = new Vector3(NXMin + 0.7f, 0f, NDoorZ);
            life.navCentre = new Vector3(cx, 1f, cz);
            life.navSize = new Vector3(w + 0.4f, 3f, d + 0.4f);
            life.shuttleMaterial = _mats["White"];
            life.racketModel = HandPropPrefab("Badminton_Racket", "White"); // string bed seen from both sides
            life.shuttleModel = HandPropPrefab("Shuttle");
            EditorUtility.SetDirty(life);
        }

        /// <summary>Badminton lines (doubles 13.4 × 6.1 m) around <paramref name="c"/>, long axis along z.</summary>
        static void CourtLines(Transform parent, Vector3 c)
        {
            const float lw = 0.04f, y = 0.003f, L = 13.4f, W = 6.1f;
            void Line(Vector3 centre, Vector3 size) => Box("Line", parent, centre + Vector3.up * y, size, "White", false);
            foreach (var sx in new[] { -W / 2f, -W / 2f + 0.46f, W / 2f - 0.46f, W / 2f })
                Line(c + new Vector3(sx, 0f, 0f), new Vector3(lw, 0.004f, L));
            foreach (var sz in new[] { -L / 2f, -L / 2f + 0.76f, -1.98f, 1.98f, L / 2f - 0.76f, L / 2f })
                Line(c + new Vector3(0f, 0f, sz), new Vector3(W, 0.004f, lw));
            foreach (var s in new[] { -1f, 1f })
                Line(c + new Vector3(0f, 0f, s * (1.98f + L / 2f) / 2f), new Vector3(lw, 0.004f, L / 2f - 1.98f));
        }

        // ------------------------------------------------------------------ Car park

        static void BuildCarPark(Transform park)
        {
            var bays = Child("Bays", park);
            var list = new List<Transform>();
            for (int row = 0; row < 2; row++)
                for (int k = 0; k < 10; k++)
                {
                    var b = Child($"Bay_{row * 10 + k}", bays);
                    b.localPosition = new Vector3(row == 0 ? EastBayX : WestBayX, PavedTop, -11.25f + k * BayWidth);
                    b.localRotation = Quaternion.LookRotation(row == 0 ? Vector3.right : Vector3.left);
                    list.Add(b);
                }

            var paints = new[] { "CarRed", "CarBlue", "CarSilver" };
            var parked = Child("Parked", park);
            // ART-021 / DR-072: every other parked bay holds a regular and a luxury car; CarParkLife shows the luxury
            // one in as many of them as the club rating asks for. The rest stay one merged static group.
            var swap = Child("ParkedSwap", park);
            var swapRegular = new List<GameObject>();
            var swapLuxury = new List<GameObject>();
            bool luxury = HasModel(LuxuryModels[0]);
            for (int i = 0; i < ParkedBays.Length; i++)
            {
                var b = list[ParkedBays[i]];
                var turn = b.localRotation * Quaternion.Euler(0f, (i % 3 - 1) * 2f, 0f);
                bool swaps = luxury && i % 2 == 1;
                var car = Car(swaps ? swap : parked, paints[i % paints.Length], i * 2 + i / 3);
                car.localPosition = b.localPosition;
                car.localRotation = turn;
                if (!swaps) continue;
                int k = swapRegular.Count;
                car.name = $"Bay{ParkedBays[i]}_Regular";
                MergeSurroundings(car.gameObject, $"ParkedSwap_{k}_Regular", lightmapScale: 0f, castShadows: true);
                var lux = LuxuryCar(swap, LuxuryPaints[(k * 3 + 1) % LuxuryPaints.Length], k);
                lux.name = $"Bay{ParkedBays[i]}_Luxury";
                lux.localPosition = b.localPosition;
                lux.localRotation = turn;
                MergeSurroundings(lux.gameObject, $"ParkedSwap_{k}_Luxury", lightmapScale: 0f, castShadows: true);
                lux.gameObject.SetActive(false);
                swapRegular.Add(car.gameObject);
                swapLuxury.Add(lux.gameObject);
            }
            MergeSurroundings(parked.gameObject, "ParkedCars", lightmapScale: 0f, castShadows: true);

            var template = Car(park, "CarRed");
            template.name = "CarTemplate";
            MergeSurroundings(template.gameObject, "MovingCar", lightmapScale: 0f, castShadows: true, isStatic: false);
            template.gameObject.SetActive(false);

            var life = park.gameObject.AddComponent<CarParkLife>();
            life.bays = list;
            life.parkedBays = new List<int>(ParkedBays);
            life.carTemplate = template.gameObject;
            life.paints = new List<Material>(System.Array.ConvertAll(paints, p => _mats[p]));
            life.swapRegular = swapRegular;
            life.swapLuxury = swapLuxury;
            life.luxuryTemplates = new List<GameObject>();
            life.luxuryPaints = new List<Material>();
            if (luxury)
            {
                for (int m = 0; m < LuxuryModels.Length; m++)
                {
                    var t = LuxuryCar(park, LuxuryPaints[0], m);
                    t.name = "LuxuryTemplate_" + LuxuryModels[m];
                    MergeSurroundings(t.gameObject, "MovingLuxuryCar_" + m, lightmapScale: 0f, castShadows: true, isStatic: false);
                    t.gameObject.SetActive(false);
                    life.luxuryTemplates.Add(t.gameObject);
                }
                life.luxuryPaints = new List<Material>(System.Array.ConvertAll(LuxuryPaints, p => _mats[p]));
            }
            life.roadWest = new Vector3(-75f, PavedTop, -20.5f);
            life.roadEast = new Vector3(55f, PavedTop, -18.5f);
            life.gateRoad = new Vector3(AisleX, PavedTop, -19.5f);
            life.gateInside = new Vector3(AisleX, PavedTop, -14f);
            life.aisleX = AisleX;
            EditorUtility.SetDirty(life);
        }

        /// <summary>Placeholder car (4.3 m), origin on the ground at its centre, nose along +z.</summary>
        static Transform Car(Transform parent, string paint, int shape = 0)
        {
            var car = Child("Car", parent);
            // ART-005: hatchback / saloon / estate, front along +z, CarPaint takes the paint.
            string[] shapes = { "Car_Hatchback", "Car_Saloon", "Car_Estate" };
            var model = PlaceModel(shapes[((shape % 3) + 3) % 3], car, Vector3.zero, 0f, null, paint);
            if (model != null)
            {
                // Trim (mirrors, handles, grille) shares the dark glass/tyre draw call instead of adding Metal per car group.
                foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true))
                    if (r.name.EndsWith("_Metal")) r.sharedMaterial = _mats["CarGlass"];
                CentreOn(model, Vector3.zero);
                return car;
            }
            Box("Body", car, new Vector3(0f, 0.62f, 0f), new Vector3(1.8f, 0.62f, 4.3f), paint, false);
            Box("Cabin", car, new Vector3(0f, 1.18f, -0.25f), new Vector3(1.6f, 0.52f, 2.3f), "CarGlass", false);
            foreach (var x in new[] { -0.82f, 0.82f })
                foreach (var z in new[] { -1.35f, 1.35f })
                    Cylinder("Wheel", car, new Vector3(x, 0.33f, z), new Vector3(0.66f, 0.11f, 0.66f), Quaternion.Euler(0f, 0f, 90f), "CarGlass", false); // dark: shares the glass draw call
            return car;
        }

        // ART-021: original luxury cars (front along +z), the paints they come in.
        static readonly string[] LuxuryModels = { "Car_LuxurySaloon", "Car_LuxuryCoupe", "Car_LuxurySUV", "Car_Roadster" };
        static readonly string[] LuxuryPaints = { "CarBlack", "CarPearl", "CarGraphite", "CarDeepGreen" };

        /// <summary>ART-021 luxury car <paramref name="model"/> (wrapped), origin on the ground at its centre, nose along +z.</summary>
        static Transform LuxuryCar(Transform parent, string paint, int model)
        {
            var car = Child("Car", parent);
            var go = PlaceModel(LuxuryModels[((model % LuxuryModels.Length) + LuxuryModels.Length) % LuxuryModels.Length], car, Vector3.zero, 0f, null, paint);
            if (go != null) CentreOn(go, Vector3.zero);
            return car;
        }

        // ------------------------------------------------------------------ Helpers

        // ART-005 (Codex): site models and tileable textures. Missing files fall back to the blockout shapes.
        const string EnvModelFolder = "Assets/Trainoro/Art/Models/Environment";
        const string EnvTextureFolder = "Assets/Trainoro/Art/Textures/Environment";
        const string EnvPrefabFolder = "Assets/Trainoro/Prefabs/Environment";

        /// <summary>Material suffixes the ART-005 models use (child <c>&lt;Model&gt;_&lt;Material&gt;</c>); CarPaint takes the car's paint.</summary>
        static readonly string[] EnvMaterialKeys =
            { "City", "CarPaint", "CarGlass", "CarChrome", "LampHead", "CourtGreen", "Metal", "White", "Net", "Wood", "Glass", "Roof", "Bark", "Leaves", "Rubber",
              // ART-006 site models (the Land_* materials exist only while a site is built)
              "Wall", "Land_Window", "Land_RoofSlate", "Land_RoofTile", "Land_AwningB", "Land_Awning", "Land_Barn", "Land_Concrete",
              "Land_Paving", "Land_Water" }; // REGION-001 Crown Bay

        static bool HasModel(string model) => AssetDatabase.LoadAssetAtPath<GameObject>($"{EnvModelFolder}/{model}.fbx") != null;

        /// <summary>
        /// Places an ART-005 model (exported facing Blender −Y, which arrives as +Z: yaw 0 = front along +Z) with the
        /// project's shared materials. <paramref name="twoSided"/>: material keys whose faces are doubled (the net's open
        /// ribbons, the racket's string bed; the shared materials cull back faces). Null if the model is missing.
        /// </summary>
        static GameObject PlaceModel(string model, Transform parent, Vector3 pos, float yaw, Vector3? scale = null,
                                     string paint = "CarRed", params string[] twoSided)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{EnvModelFolder}/{model}.fbx")
                        ?? AssetDatabase.LoadAssetAtPath<GameObject>($"{EnvModelFolder}/Sites/{model}.fbx"); // ART-006
            if (asset == null) return null;
            var inst = (GameObject)Object.Instantiate(asset, parent);
            inst.name = model;
            inst.transform.localPosition = pos;
            inst.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * asset.transform.localRotation;
            if (scale.HasValue) inst.transform.localScale = Vector3.Scale(asset.transform.localScale, scale.Value);
            foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true))
            {
                string key = null;
                foreach (var k in EnvMaterialKeys) if (r.name.EndsWith("_" + k)) { key = k; break; }
                if (key == null) { Debug.LogWarning($"[Trainoro] {model}: part '{r.name}' has no known material suffix."); continue; }
                if (key == "Wall") continue; // ART-006: the colour variant, set by the caller (PlaceSiteModel)
                r.sharedMaterial = _mats[key == "CarPaint" ? paint : key];
                if (System.Array.IndexOf(twoSided, key) >= 0)
                {
                    var mf = r.GetComponent<MeshFilter>();
                    mf.sharedMesh = DoubleSided(mf.sharedMesh);
                }
            }
            return inst;
        }

        /// <summary>A copy of the mesh with every triangle also facing the other way (in memory; merged or saved later).</summary>
        static Mesh DoubleSided(Mesh src)
        {
            var v = src.vertices; var n = src.normals; var uv = src.uv; var t = src.triangles;
            int c = v.Length;
            var v2 = new Vector3[c * 2]; var n2 = new Vector3[c * 2]; var uv2 = new Vector2[c * 2];
            for (int i = 0; i < c; i++)
            {
                v2[i] = v2[i + c] = v[i];
                n2[i] = n.Length == c ? n[i] : Vector3.up; n2[i + c] = -n2[i];
                uv2[i] = uv2[i + c] = uv.Length == c ? uv[i] : Vector2.zero;
            }
            var t2 = new int[t.Length * 2];
            for (int i = 0; i < t.Length; i += 3)
            {
                t2[i] = t[i]; t2[i + 1] = t[i + 1]; t2[i + 2] = t[i + 2];
                t2[t.Length + i] = t[i] + c; t2[t.Length + i + 1] = t[i + 2] + c; t2[t.Length + i + 2] = t[i + 1] + c;
            }
            var m = new Mesh { name = src.name + "_2s", vertices = v2, normals = n2, uv = uv2, triangles = t2 };
            m.RecalculateBounds();
            return m;
        }

        /// <summary>Moves a placed model so its renderers' bounds are centred on <paramref name="centre"/> (x, z).</summary>
        static void CentreOn(GameObject go, Vector3 centre)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return;
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            var local = go.transform.parent.InverseTransformPoint(b.center);
            go.transform.localPosition += new Vector3(centre.x - local.x, 0f, centre.z - local.z);
        }

        /// <summary>World-space bounds of a placed model (hall root at the origin, unrotated: same as hall-local).</summary>
        static Bounds ModelBounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        /// <summary>A box with UVs in metres on its top and sides (tileable textures), no bottom. In-memory mesh unless
        /// <paramref name="saveAs"/> is given (parts that are not merged).</summary>
        static GameObject MetreBox(string name, Transform parent, Vector3 centre, Vector3 size, string mat, string saveAs = null)
        {
            var h = size / 2f;
            var m = new MeshBuild();
            Vector3 P(float x, float y, float z) => centre + new Vector3(x * h.x, y * h.y, z * h.z);
            m.Quad(P(-1, 1, -1), P(1, 1, -1), P(1, 1, 1), P(-1, 1, 1), Vector3.up);
            m.Quad(P(-1, -1, -1), P(1, -1, -1), P(1, 1, -1), P(-1, 1, -1), Vector3.back);
            m.Quad(P(1, -1, 1), P(-1, -1, 1), P(-1, 1, 1), P(1, 1, 1), Vector3.forward);
            m.Quad(P(-1, -1, 1), P(-1, -1, -1), P(-1, 1, -1), P(-1, 1, 1), Vector3.left);
            m.Quad(P(1, -1, -1), P(1, -1, 1), P(1, 1, 1), P(1, 1, -1), Vector3.right);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = saveAs != null ? m.SaveMesh(saveAs) : m.ToMesh(name);
            go.AddComponent<MeshRenderer>().sharedMaterial = _mats[mat];
            return go;
        }

        /// <summary>ART-005 textures on the site materials (white base colour: the maps carry the colour). UVs are metres,
        /// so the tiling is 1 / tile size.</summary>
        static void ApplySiteTextures()
        {
            void Tex(string mat, string file, float tileMetres)
            {
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{EnvTextureFolder}/{file}.png");
                if (tex == null || !_mats.TryGetValue(mat, out var m)) return;
                m.SetTexture("_BaseMap", tex);
                m.SetTextureScale("_BaseMap", Vector2.one / tileMetres);
                m.SetColor("_BaseColor", Color.white);
                EditorUtility.SetDirty(m);
            }
            Tex("Facade", "T_Facade", 2f);
            Tex("Roof", "T_Roof", 4f);
            Tex("Asphalt", "T_Asphalt", 4f);
            Tex("Pavement", "T_Pavement", 2f);
            Tex("Grass", "T_Grass", 4f);
            Tex("CourtGreen", "T_CourtGreen", 4f);
        }

        /// <summary>Merges a group by material (meshes saved under Art/Meshes/Surroundings via the shared merge).</summary>
        static void MergeSurroundings(GameObject group, string name, float lightmapScale, bool castShadows, bool isStatic = true)
        {
            MergeByMaterial(group, "Surroundings/" + name, castShadows, addCollider: false, lightmapUVs: isStatic && lightmapScale > 0f);
            foreach (var r in group.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (NoShadow(r.sharedMaterial)) r.shadowCastingMode = ShadowCastingMode.Off;
                if (!isStatic) { GameObjectUtility.SetStaticEditorFlags(r.gameObject, 0); continue; }
                if (lightmapScale > 0f && !r.sharedMaterial.name.Contains("Glass")) Static(r, lightmapScale);
                else GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.BatchingStatic);
            }
        }

        /// <summary>
        /// Flat ground surfaces, paint lines, glass and wheels cast no shadow worth a shadow-pass draw call on a phone
        /// (each caster costs one draw per cascade).
        /// </summary>
        static bool NoShadow(Material m)
        {
            if (m == null) return false;
            string n = m.name;
            // ART-005 pass: thin metal poles, lamp heads and benches too (two cascades each; trees, cars, roofs keep theirs).
            return n.Contains("Glass") || n == "Grass" || n == "Asphalt" || n == "Pavement" || n == "White" || n == "CourtGreen"
                || n == "Metal" || n == "LampHead" || n == "Wood" || n == "City";
        }

        static void Static(MeshRenderer r, float lightmapScale)
        {
            GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI);
            r.receiveGI = ReceiveGI.Lightmaps;
            var so = new SerializedObject(r);
            so.FindProperty("m_ScaleInLightmap").floatValue = lightmapScale;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Small mesh writer: quads wound to face a given normal, UVs in metres (planar by the normal).</summary>
        sealed class MeshBuild
        {
            readonly List<Vector3> _v = new List<Vector3>();
            readonly List<Vector2> _uv = new List<Vector2>();
            readonly List<int> _t = new List<int>();

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
            {
                if ((b - a).sqrMagnitude < 1e-6f || (d - a).sqrMagnitude < 1e-6f) return;
                int i = _v.Count;
                _v.Add(a); _v.Add(b); _v.Add(c); _v.Add(d);
                foreach (var p in new[] { a, b, c, d })
                    _uv.Add(Mathf.Abs(normal.y) > 0.5f ? new Vector2(p.x, p.z) : Mathf.Abs(normal.x) > 0.5f ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y));
                bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f;
                if (flip) _t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
                else _t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }

            /// <summary>A quad with its own UVs per corner (a, b, c, d), e.g. a window texture stretched once over a pane.</summary>
            public void QuadUV(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Vector2 uvA, Vector2 uvB, Vector2 uvC, Vector2 uvD)
            {
                if ((b - a).sqrMagnitude < 1e-6f || (d - a).sqrMagnitude < 1e-6f) return;
                int i = _v.Count;
                _v.Add(a); _v.Add(b); _v.Add(c); _v.Add(d);
                _uv.Add(uvA); _uv.Add(uvB); _uv.Add(uvC); _uv.Add(uvD);
                bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f;
                if (flip) _t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
                else _t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }

            /// <summary>An in-memory mesh (metre UVs): for parts that the merge combines and saves.</summary>
            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name };
                Fill(mesh);
                return mesh;
            }

            void Fill(Mesh mesh)
            {
                mesh.Clear();
                mesh.SetVertices(_v); mesh.SetUVs(0, _uv); mesh.SetTriangles(_t, 0);
                mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            }

            /// <summary>Saves the mesh as an asset (with lightmap UVs) and returns it.</summary>
            public Mesh SaveMesh(string name)
            {
                if (_v.Count == 0) return null;
                string path = $"{SiteMeshFolder}/{name}.asset";
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                bool isNew = mesh == null;
                if (isNew) mesh = new Mesh();
                Fill(mesh);
                mesh.name = name;
                Unwrapping.GenerateSecondaryUVSet(mesh);
                if (isNew) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
                return mesh;
            }

            public Renderer Save(Transform parent, string name, string material, bool castShadows)
            {
                var mesh = SaveMesh(name);
                if (mesh == null) return null;
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = _mats[material];
                r.shadowCastingMode = castShadows ? ShadowCastingMode.TwoSided : ShadowCastingMode.Off;
                return r;
            }
        }
    }
}
