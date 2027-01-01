using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Trainoro.EditorTools
{
    /// <summary>
    /// MATCH-006 (DR-131): builds the arenas of the coached league matches: Trainoro → Arenas. Each is a scene of its own
    /// (Scenes/Arenas), far from the club, with baked light. The table stands along x; the coach's strip is at −z, the crowd
    /// at +z. Only the court, the strip and the places behind the ends have a floor collider: nobody walks elsewhere.
    /// </summary>
    public static partial class TrainingHallBuilder
    {
        const string ArenaFolder = "Assets/Trainoro/Scenes/Arenas";
        const float ArenaX = 2000f; // out of the main camera's reach
        const float CourtX = 5f, CourtZ = 3f; // half the court (m), to the barriers

        [MenuItem("Trainoro/Arenas/Build Regional (then bake)")]
        public static void BuildRegionalArena() => BuildArena("Arena_Regional", "Regional league", RegionalHall);

        /// <summary>For a batch editor: builds and bakes the arenas, saves and quits.</summary>
        public static void BuildAndBakeArenas()
        {
            if (SceneManagerPath() != MainScenePath) EditorSceneManager.OpenScene(MainScenePath);
            AssetDatabase.Refresh();
            // "-arenas National,International" on the command line: only these.
            var args = System.Environment.GetCommandLineArgs();
            int at = System.Array.IndexOf(args, "-arenas");
            var which = at >= 0 && at + 1 < args.Length ? args[at + 1].Split(',') : new[] { "Regional", "National", "International" };
            var paths = new List<string>();
            foreach (var w in which)
            {
                if (w == "Regional") BuildRegionalArena(); else if (w == "National") BuildNationalArena(); else BuildInternationalArena();
                paths.Add($"{ArenaFolder}/Arena_{w}.unity");
            }
            _siteBakesDone = () => EditorApplication.delayCall += () => EditorApplication.Exit(0);
            BakeSites(paths);
        }

        sealed class ArenaParts
        {
            public Transform root, shell, props, colliders, places, lighting;
            public ArenaInfo info;
            public readonly List<Transform> seats = new List<Transform>();
            public readonly List<int> stands = new List<int>();
            /// <summary>Glowing advertising boards round the court instead of the club's barriers.</summary>
            public bool led;
            /// <summary>Half the hall (m), its height, and the box the light probes fill.</summary>
            public float halfX, halfZ0, halfZ1, height;
        }

        static void BuildArena(string name, string title, System.Action<ArenaParts> hall, bool led = false)
        {
            if (SiteBuildBlocked()) return;
            LoadMaterials();
            EnsureFolder(ArenaFolder);
            EnsureFolder(SiteMeshFolder);
            ArenaMaterials();
            var main = SceneManager.GetActiveScene();
            var env = CaptureEnvironment();
            string path = $"{ArenaFolder}/{name}.unity";
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            try
            {
                var root = new GameObject(name).transform;
                var a = new ArenaParts { root = root, info = root.gameObject.AddComponent<ArenaInfo>(), led = led };
                a.shell = Child("Shell", root); a.props = Child("Props", root); a.colliders = Child("Colliders", root);
                a.places = Child("Places", root); a.lighting = Child("Lighting", root);
                a.info.title = title;
                Court(a);
                hall(a);
                a.info.seats = a.seats.ToArray();
                a.info.seatStand = a.stands.ToArray();
                ArenaProbes(a);
                MetreUVsUnder(a.shell);
                MarkStaticForBake(root);
                root.position = new Vector3(ArenaX, 0f, 0f);
                ApplyEnvironment(env, null);
                Lightmapping.lightingSettings = ArenaLighting(name);
                EditorSceneManager.SaveScene(scene, path);
            }
            finally
            {
                SceneManager.SetActiveScene(main);
                EditorSceneManager.CloseScene(scene, true);
            }
            AddSiteToBuildSettings(path);
            foreach (var m in _mats.Values) if (m != null && AssetDatabase.Contains(m) && m.name.StartsWith("Arena_")) EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Trainoro] {name} built. Bake it: Trainoro → Arenas, or BuildAndBakeArenas.");
        }

        static LightingSettings ArenaLighting(string name)
        {
            string path = $"{ArenaFolder}/{name}_Lighting.lighting";
            if (AssetDatabase.LoadAssetAtPath<LightingSettings>(path) != null) AssetDatabase.DeleteAsset(path);
            var copy = Object.Instantiate(GetOrCreateLightingSettings());
            copy.name = $"{name}_Lighting";
            copy.lightmapMaxSize = 1024;
            AssetDatabase.CreateAsset(copy, path);
            return copy;
        }

        static void ArenaMaterials()
        {
            void M(string n, Color c, float smooth = 0.2f, Color? glow = null) => _mats[n] = Mat(n, c, smooth, 0f, false, glow);
            M("Arena_Wall", new Color(0.86f, 0.84f, 0.79f));
            M("Arena_Beam", new Color(0.32f, 0.36f, 0.42f), 0.3f);
            M("Arena_Ceiling", new Color(0.7f, 0.72f, 0.74f));
            M("Arena_Board", new Color(0.03f, 0.035f, 0.05f), 0.1f);
            M("Arena_Banner", new Color(0.1f, 0.25f, 0.62f), 0.1f);
            M("Arena_BannerB", new Color(0.82f, 0.3f, 0.1f), 0.1f);
            M("Arena_Window", new Color(0.75f, 0.87f, 1f), 0.6f, new Color(0.55f, 0.7f, 0.9f));
            M("Arena_Lamp", Color.white, 0.2f, new Color(1.6f, 1.55f, 1.45f));
            M("Arena_LineBlue", new Color(0.12f, 0.3f, 0.7f), 0.4f);
            M("Arena_LineRed", new Color(0.72f, 0.14f, 0.12f), 0.4f);
        }

        static Transform Place(ArenaParts a, string name, Vector3 at, Vector3 facing)
        {
            var t = Child(name, a.places);
            t.localPosition = at;
            t.localRotation = Quaternion.LookRotation(facing, Vector3.up);
            return t;
        }

        static GameObject Prop(ArenaParts a, string prefab, Vector3 at, float yaw, Vector3? collider = null)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Trainoro/Prefabs/Rooms/{prefab}.prefab");
            if (asset == null) { Debug.LogError($"[Trainoro] No prefab {prefab}."); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, a.props);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            if (collider.HasValue)
            {
                var c = go.AddComponent<BoxCollider>();
                c.size = collider.Value; c.center = Vector3.up * collider.Value.y / 2f;
            }
            return go;
        }

        static void Solid(ArenaParts a, string name, Vector3 centre, Vector3 size)
        {
            var c = Child(name, a.colliders);
            c.localPosition = centre;
            c.gameObject.AddComponent<BoxCollider>().size = size;
        }

        /// <summary>The same in every arena: table, barriers, officials, benches, and everybody's place.</summary>
        static void Court(ArenaParts a)
        {
            var i = a.info;
            i.courtHalfX = CourtX; i.courtHalfZ = CourtZ;
            Prop(a, "CompetitionTable", Vector3.zero, 0f, new Vector3(2.74f, 0.9f, 1.6f));
            for (int k = 0; k < 5; k++)
                foreach (float s in new[] { -1f, 1f })
                    Barrier(a, new Vector3(-4f + 2f * k, 0f, s * CourtZ), s < 0f ? 180f : 0f, k);
            for (int k = 0; k < 3; k++)
                foreach (float s in new[] { -1f, 1f })
                    Barrier(a, new Vector3(s * CourtX, 0f, -2f + 2f * k), 90f * s, k);
            BrandBarriers(a.props, a.led); // BRAND-001

            // Floor to walk on: the court, the coach's strip, and the corner of the other coach.
            Solid(a, "Court", new Vector3(0f, -0.05f, 0f), new Vector3(2f * CourtX, 0.1f, 2f * CourtZ));
            Solid(a, "Strip", new Vector3(0f, -0.05f, -4.2f), new Vector3(12.4f, 0.1f, 2.2f));
            Solid(a, "Corner", new Vector3(6.4f, -0.05f, -1.6f), new Vector3(2.4f, 0.1f, 2.4f));

            const float spot = 1.37f + 0.55f;
            i.spotA = Place(a, "Player_A", new Vector3(-spot, 0f, 0f), Vector3.right);
            i.spotB = Place(a, "Player_B", new Vector3(spot, 0f, 0f), Vector3.left);
            i.coach = Place(a, "Coach", new Vector3(-2.7f, 0f, -3.75f), new Vector3(2.9f, 0f, 3.75f));
            i.otherCoach = Place(a, "OtherCoach", new Vector3(5.9f, 0f, -1.6f), new Vector3(-1f, 0f, 0.4f));

            Prop(a, "UmpireChair", new Vector3(0f, 0f, 2.1f), 180f);
            i.umpire = Place(a, "Umpire", new Vector3(0f, 0.7f, 2.2f), Vector3.back);
            Prop(a, "ScorerTable", new Vector3(1.7f, 0f, 2.35f), 180f);
            i.benchUs = Bench(a, "Us", -6.3f, 90f); i.benchThem = Bench(a, "Them", 6.3f + 0.4f, 270f);

            i.shotFrom = Place(a, "Shot_From", new Vector3(-6.5f, 4.3f, -6.6f), Vector3.forward);
            i.shotTo = Place(a, "Shot_To", new Vector3(-1.5f, 2.3f, -5.4f), Vector3.forward);
            i.shotLook = Place(a, "Shot_Look", new Vector3(0.2f, 1f, 0.3f), Vector3.forward);

            var light = new GameObject("CourtLight").AddComponent<Light>();
            light.transform.SetParent(a.lighting, false);
            light.transform.localRotation = Quaternion.Euler(58f, 25f, 0f);
            light.type = LightType.Directional;
            light.lightmapBakeType = LightmapBakeType.Realtime;
            light.shadows = LightShadows.None;
            light.color = new Color(1f, 0.97f, 0.92f);
            light.intensity = 0.7f;
            light.enabled = false; // MatchArena switches it on and the club's sun off
            i.courtLight = light;
        }

        static Transform[] Bench(ArenaParts a, string who, float x, float yaw)
        {
            const float z = 1.2f;
            Prop(a, "TeamBench", new Vector3(x, 0f, z), yaw);
            var front = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            var seats = new Transform[3];
            for (int k = 0; k < 3; k++) seats[k] = Place(a, $"Bench_{who}_{k}", new Vector3(x, 0f, z + (k - 1) * 0.62f) + front * 0.05f, front);
            return seats;
        }

        /// <summary>A stand for 15 with its seats, front row first in the list's order of <paramref name="row"/>.</summary>
        static void Stands(ArenaParts a, IEnumerable<Vector3> at, float yaw)
        {
            var spots = new List<Vector3>(at);
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Trainoro/Prefabs/Rooms/SpectatorStand.prefab");
            var model = asset != null && asset.transform.childCount > 0 ? asset.transform.GetChild(0).localPosition : Vector3.zero;
            var r = Quaternion.Euler(0f, yaw, 0f);
            foreach (var p in spots) Prop(a, "SpectatorStand", p, yaw);
            float[] rowZ = { 0.7f, 0f, -0.7f }, rowY = { 0f, 0.4f, 0.8f };
            for (int row = 0; row < 3; row++)
                foreach (var p in spots)
                    for (int k = 0; k < 5; k++)
                        a.seats.Add(Place(a, $"Seat_{a.seats.Count}", p + r * new Vector3(model.x - 1.12f + 0.56f * k, 0f, model.z + rowZ[row]) + Vector3.up * rowY[row], r * Vector3.forward));
        }

        static TextMeshPro WallText(Transform parent, string name, Vector3 at, float yaw, Vector2 size, float fontSize, Color color, string text, TextAlignmentOptions align)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var t = go.AddComponent<TextMeshPro>();
            t.rectTransform.sizeDelta = size;
            t.enableAutoSizing = true; t.fontSizeMin = 1f; t.fontSizeMax = fontSize;
            // The bold font itself: a bold style is drawn by a helper object that TextMeshPro switches off with its (empty) parent.
            var bold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Trainoro/Fonts/NotoSans/NotoSans-Bold SDF.asset");
            if (bold != null) t.font = bold;
            t.color = color; t.text = text; t.alignment = align;
            return t;
        }

        /// <summary>The board with names, games and points; it faces −z.</summary>
        static void ScoreWall(ArenaParts a, Vector3 at, float scale = 1f)
        {
            var g = Child("ScoreBoard", a.props);
            g.localPosition = at;
            g.localScale = Vector3.one * scale;
            Box("Panel", g, Vector3.zero, new Vector3(4.4f, 1.5f, 0.12f), "Arena_Board", false);
            Box("Frame", g, new Vector3(0f, 0f, 0.03f), new Vector3(4.56f, 1.66f, 0.1f), "Metal", false);
            a.info.boardNames = WallText(g, "Names", new Vector3(-0.75f, 0f, -0.12f), 0f, new Vector2(2.6f, 1.3f), 6f, Color.white, "", TextAlignmentOptions.Left);
            a.info.boardGames = WallText(g, "Games", new Vector3(0.95f, 0f, -0.12f), 0f, new Vector2(0.6f, 1.3f), 6f, new Color(1f, 0.78f, 0.25f), "", TextAlignmentOptions.Center);
            a.info.boardPoints = WallText(g, "Points", new Vector3(1.65f, 0f, -0.12f), 0f, new Vector2(0.8f, 1.3f), 6f, Color.white, "", TextAlignmentOptions.Center);
        }

        static void ArenaProbes(ArenaParts a)
        {
            var go = new GameObject("Probes");
            go.transform.SetParent(a.lighting, false);
            var pts = new List<Vector3>();
            for (float x = -a.halfX + 0.6f; x <= a.halfX - 0.5f; x += 1.8f)
                for (float z = -a.halfZ0 + 0.6f; z <= a.halfZ1 - 0.5f; z += 1.7f)
                    foreach (float y in new[] { 0.3f, 1.4f, 3f })
                        pts.Add(new Vector3(x, y, z));
            go.AddComponent<LightProbeGroup>().probePositions = pts.ToArray();
        }

        // ------------------------------------------------------------------ Regional: a sports hall

        static void RegionalHall(ArenaParts a)
        {
            const float X = 11f, Z0 = 8.5f, Z1 = 8f, H = 6.8f; // half length, depth behind the coach and behind the crowd, height
            a.halfX = X; a.halfZ0 = Z0; a.halfZ1 = Z1; a.height = H;
            float depth = Z0 + Z1, mid = (Z1 - Z0) / 2f;
            var s = a.shell;
            Box("Floor", s, new Vector3(0f, -0.05f, mid), new Vector3(2f * X, 0.1f, depth), "Room_Floor_Wood", false);
            // Lines of the other sports, as in every school hall.
            void Line(string mat, float x0, float x1, float z0, float z1) =>
                Box("Line", s, new Vector3((x0 + x1) / 2f, 0.003f, (z0 + z1) / 2f), new Vector3(x1 - x0, 0.006f, z1 - z0), mat, false);
            foreach (var (mat, lx, lz) in new[] { ("White", 10f, 7.3f), ("Arena_LineBlue", 9f, 4.5f), ("Arena_LineRed", 6.7f, 6.1f) })
            {
                Line(mat, -lx, lx, -lz - 0.025f, -lz + 0.025f); Line(mat, -lx, lx, lz - 0.025f, lz + 0.025f);
                Line(mat, -lx - 0.025f, -lx + 0.025f, -lz, lz); Line(mat, lx - 0.025f, lx + 0.025f, -lz, lz);
            }

            // Walls: wood panels below, plaster above, windows high up at the crowd's side.
            void Wall(string n, Vector3 c, Vector3 size, float into, bool alongX)
            {
                Box(n, s, new Vector3(c.x, H / 2f, c.z), new Vector3(size.x, H, size.z), "Arena_Wall");
                var off = alongX ? new Vector3(0f, 0f, into * 0.13f) : new Vector3(into * 0.13f, 0f, 0f);
                Box(n + "_Panel", s, new Vector3(c.x, 1.1f, c.z) + off, new Vector3(alongX ? size.x : 0.06f, 2.2f, alongX ? 0.06f : size.z), "Wainscot", false);
            }
            Wall("Wall_N", new Vector3(0f, 0f, Z1 + 0.1f), new Vector3(2f * X, 0f, 0.2f), -1f, true);
            Wall("Wall_S", new Vector3(0f, 0f, -Z0 - 0.1f), new Vector3(2f * X, 0f, 0.2f), 1f, true);
            Wall("Wall_W", new Vector3(-X - 0.1f, 0f, mid), new Vector3(0.2f, 0f, depth), 1f, false);
            Wall("Wall_E", new Vector3(X + 0.1f, 0f, mid), new Vector3(0.2f, 0f, depth), -1f, false);
            for (int k = 0; k < 6; k++)
            {
                float x = -8.75f + 3.5f * k;
                Box("WindowFrame", s, new Vector3(x, 5.5f, Z1 - 0.02f), new Vector3(2.7f, 1.3f, 0.06f), "Metal", false);
                Box("Window", s, new Vector3(x, 5.5f, Z1 - 0.05f), new Vector3(2.5f, 1.1f, 0.04f), "Arena_Window", false);
            }
            // Wall bars at the west end.
            for (int k = 0; k < 3; k++)
            {
                float z = -4f + 2.2f * k;
                foreach (float e in new[] { -0.95f, 0.95f }) Box("BarPost", s, new Vector3(-X + 0.22f, 1.35f, z + e), new Vector3(0.1f, 2.7f, 0.06f), "Wood", false);
                for (int b = 0; b < 12; b++) Box("Bar", s, new Vector3(-X + 0.25f, 0.25f + 0.21f * b, z), new Vector3(0.04f, 0.04f, 1.9f), "Wood", false);
            }

            Box("Ceiling", s, new Vector3(0f, H + 0.05f, mid), new Vector3(2f * X, 0.1f, depth), "Arena_Ceiling", false);
            for (int k = 0; k < 5; k++)
                Box("Beam", s, new Vector3(-8.8f + 4.4f * k, H - 0.25f, mid), new Vector3(0.28f, 0.5f, depth), "Arena_Beam", false);
            int n = 0;
            foreach (float x in new[] { -6.6f, -2.2f, 2.2f, 6.6f })
                foreach (float z in new[] { -5f, 0f, 5f })
                {
                    Box("Lamp", s, new Vector3(x, H - 0.35f, z), new Vector3(2.4f, 0.1f, 0.5f), "Arena_Lamp", false);
                    Panel(a.lighting, $"{PanelPrefix}Arena_{++n}", new Vector3(x, H - 0.45f, z), new Vector2(2.4f, 0.8f), z == 0f ? 7f : 4.5f);
                }

            Stands(a, new[] { new Vector3(-1.6f, 0f, 5.2f), new Vector3(1.6f, 0f, 5.2f), new Vector3(-4.8f, 0f, 5.2f), new Vector3(4.8f, 0f, 5.2f) }, 180f);
            ScoreWall(a, new Vector3(0f, 3.2f, Z1 - 0.12f)); // below the score line of the screen
            foreach (var (x, mat, text) in new[] { (-5.6f, "Arena_Banner", "REGIONAL LEAGUE"), (5.6f, "Arena_BannerB", "TABLE TENNIS") })
            {
                Box("Banner", a.props, new Vector3(x, 3.2f, Z1 - 0.06f), new Vector3(4.6f, 1.1f, 0.04f), mat, false);
                WallText(a.props, "BannerText", new Vector3(x, 3.2f, Z1 - 0.14f), 0f, new Vector2(4.3f, 0.9f), 6f, Color.white, text, TextAlignmentOptions.Center);
            }

            // The east end, which you see beside the court: a door, a basketball goal, banners, drinks, mats and spare barriers.
            foreach (var (z, mat, text) in new[] { (4.6f, "Arena_Banner", "REGIONAL LEAGUE"), (-3.6f, "Arena_BannerB", "TABLE TENNIS") })
            {
                Box("Banner", a.props, new Vector3(X - 0.06f, 3.2f, z), new Vector3(0.04f, 1.1f, 4.6f), mat, false);
                WallText(a.props, "BannerText", new Vector3(X - 0.14f, 3.2f, z), 90f, new Vector2(4.3f, 0.9f), 6f, Color.white, text, TextAlignmentOptions.Center);
            }
            Box("DoorFrame", s, new Vector3(X - 0.02f, 1.1f, 2.4f), new Vector3(0.3f, 2.2f, 2f), "Metal", false);
            foreach (float e in new[] { -0.47f, 0.47f }) Box("Door", s, new Vector3(X - 0.16f, 1.05f, 2.4f + e), new Vector3(0.08f, 2.06f, 0.9f), "Arena_LineBlue", false);
            Box("Goal_Arm", s, new Vector3(X - 0.6f, 3.6f, 0f), new Vector3(1.2f, 0.1f, 0.1f), "Metal", false);
            Box("Goal_Board", s, new Vector3(X - 1.2f, 3.5f, 0f), new Vector3(0.05f, 1.05f, 1.8f), "White", false);
            Box("Goal_Square", s, new Vector3(X - 1.235f, 3.35f, 0f), new Vector3(0.02f, 0.45f, 0.6f), "Arena_LineRed", false);
            Box("Goal_Inner", s, new Vector3(X - 1.245f, 3.35f, 0f), new Vector3(0.02f, 0.37f, 0.52f), "White", false);
            for (int k = 0; k < 12; k++) // the ring
            {
                float w = k * Mathf.PI / 6f;
                var seg = Box("Goal_Ring", s, new Vector3(X - 1.5f + 0.225f * Mathf.Cos(w), 3.05f, 0.225f * Mathf.Sin(w)), new Vector3(0.03f, 0.03f, 0.125f), "Arena_LineRed", false);
                seg.transform.localRotation = Quaternion.Euler(0f, -k * 30f, 0f);
            }
            Prop(a, "VendingDrinks", new Vector3(X - 0.5f, 0f, 4.4f), 270f);
            Prop(a, "WaterCooler", new Vector3(X - 0.35f, 0f, 5.5f), 270f);
            for (int k = 0; k < 4; k++) Box("Mat", a.props, new Vector3(X - 0.75f, 0.1f + 0.2f * k, -2.6f), new Vector3(1.2f, 0.18f, 2.2f), k % 2 == 0 ? "Arena_LineBlue" : "Arena_LineRed", false);
            for (int k = 0; k < 3; k++) Prop(a, "CourtBarrier", new Vector3(X - 0.35f - 0.14f * k, 0f, -5.4f), 90f);
        }
    }
}
