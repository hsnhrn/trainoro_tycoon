using System.Collections.Generic;
using Trainoro.Simulation;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Trainoro.EditorTools
{
    /// <summary>
    /// LOC-001 phase B: builds the locality sites. Each site is its own additive scene (hall, entrance block, façade,
    /// landscape, sign, baked lighting) shown by <see cref="HallStage"/> when a hall there is selected. The hall view and
    /// its markers follow the first hall's conventions: hall centred on the origin, door in the middle of the west wall,
    /// entrance block west of it with <c>Annex/EntrancePoint</c>, <c>Annex/ChangingRoom</c> and <c>Annex/Foyer</c>.
    /// Blockout geometry (Claude); ART-006 (Codex) replaces it later.
    /// </summary>
    public static partial class TrainingHallBuilder
    {
        const string SiteSceneFolder = "Assets/Trainoro/Scenes/Sites";
        const string SiteCatalogPath = "Assets/Trainoro/Data/HallSites.asset";
        const string MainScenePath = "Assets/Trainoro/Scenes/TrainingHall.unity";
        const float SiteDoorWidth = 1.8f, SiteDoorTop = 2.5f, SiteWallT = 0.2f;

        sealed class SiteSpec
        {
            public string locality, theme;
            public HallSize size;
            public float w, d, h;                       // hall inside: x length, z width, wall height
            public float blockDepth = 6f, blockZ1, blockHeight = 3.2f; // entrance block: x −w/2−depth … −w/2, z −d/2 … blockZ1
            public bool mirror;                         // entrance block on the north side (changing room north)
            public string Key => $"{locality}_{size}";
            public string SceneName => $"Site_{Key}";
            public string ScenePath => $"{SiteSceneFolder}/{SceneName}.unity";
            /// <summary>The block's z range after mirroring.</summary>
            public float ZLo => mirror ? -blockZ1 : -d / 2f;
            public float ZHi => mirror ? d / 2f : blockZ1;
        }

        static readonly SiteSpec[] SiteSpecs =
        {
            new SiteSpec { locality = "village", size = HallSize.Small, theme = "WillowGreen", w = 14f, d = 10f, h = 5.5f, blockZ1 = 2.5f, blockDepth = 5.5f, blockHeight = 3f },
            new SiteSpec { locality = "village", size = HallSize.Medium, theme = "WillowGreen", w = 22f, d = 14f, h = 6f, blockZ1 = 3f, blockHeight = 3f, mirror = true },
            new SiteSpec { locality = "smalltown", size = HallSize.Small, theme = "Millbrook", w = 14f, d = 10f, h = 6.5f, blockZ1 = 2.5f, blockDepth = 5.5f, mirror = true },
            new SiteSpec { locality = "smalltown", size = HallSize.Medium, theme = "Millbrook", w = 22f, d = 14f, h = 7f, blockZ1 = 3f },
            new SiteSpec { locality = "suburb", size = HallSize.Medium, theme = "Kingsmead", w = 22f, d = 14f, h = 7.5f, blockZ1 = 7f, blockHeight = 3.6f },
            new SiteSpec { locality = "suburb", size = HallSize.Large, theme = "Kingsmead", w = 30f, d = 18f, h = 8f, blockZ1 = 4f, blockHeight = 3.6f, blockDepth = 7f, mirror = true },
            new SiteSpec { locality = "unitown", size = HallSize.Medium, theme = "Ashford", w = 22f, d = 14f, h = 7f, blockZ1 = 3f, mirror = true },
            new SiteSpec { locality = "unitown", size = HallSize.Large, theme = "Ashford", w = 30f, d = 18f, h = 7.5f, blockZ1 = 4f, blockDepth = 7f },
            new SiteSpec { locality = "city", size = HallSize.Medium, theme = "Central", w = 22f, d = 14f, h = 8f, blockZ1 = 3f, blockHeight = 3.4f },
            new SiteSpec { locality = "city", size = HallSize.Large, theme = "Central", w = 30f, d = 18f, h = 8.5f, blockZ1 = 5f, blockHeight = 3.4f, blockDepth = 7f, mirror = true },
        };

        sealed class SiteTheme
        {
            public string name;
            public Color floor, wall, wainscot, tile, facade, roof, trim, windowInside;
            public float floorSmooth = 0.45f;
            // Windows (both long walls): bottom / top (negative = below the wall top), pane width, gap.
            public float winLow = -2.4f, winHigh = -0.8f, paneW = 2.4f, paneGap = 0.6f;
            public bool pitched, radiators = true;
        }

        static SiteTheme ThemeFor(string name) => name switch
        {
            // Old village hall: timber floor, cream walls, brown panelling, low windows, pitched tiled roof.
            "WillowGreen" => new SiteTheme
            {
                name = name,
                floor = new Color(0.66f, 0.46f, 0.27f), wall = new Color(0.9f, 0.87f, 0.77f), wainscot = new Color(0.38f, 0.25f, 0.15f),
                tile = new Color(0.5f, 0.36f, 0.28f), facade = new Color(0.88f, 0.84f, 0.72f), roof = new Color(0.46f, 0.22f, 0.15f),
                trim = new Color(0.32f, 0.22f, 0.14f), windowInside = new Color(0.86f, 0.9f, 0.92f), floorSmooth = 0.55f,
                winLow = 1.3f, winHigh = 3.1f, paneW = 1.3f, paneGap = 2f, pitched = true,
            },
            // Red-brick town sports hall: blue floor, buff painted brick, green dado.
            "Millbrook" => new SiteTheme
            {
                name = name,
                floor = new Color(0.12f, 0.3f, 0.55f), wall = new Color(0.8f, 0.71f, 0.58f), wainscot = new Color(0.13f, 0.27f, 0.2f),
                tile = new Color(0.55f, 0.52f, 0.48f), facade = new Color(0.5f, 0.21f, 0.15f), roof = new Color(0.2f, 0.2f, 0.21f),
                trim = new Color(0.82f, 0.79f, 0.72f), windowInside = new Color(0.78f, 0.86f, 0.94f),
            },
            // Modern leisure centre: light grey floor, white walls, big glass, white panels.
            "Kingsmead" => new SiteTheme
            {
                name = name,
                floor = new Color(0.6f, 0.63f, 0.66f), wall = new Color(0.94f, 0.94f, 0.93f), wainscot = new Color(0.42f, 0.56f, 0.66f),
                tile = new Color(0.78f, 0.78f, 0.76f), facade = new Color(0.9f, 0.91f, 0.9f), roof = new Color(0.3f, 0.31f, 0.33f),
                trim = new Color(0.3f, 0.45f, 0.6f), windowInside = new Color(0.8f, 0.9f, 1f),
                winLow = 1.2f, winHigh = -1.2f, paneW = 3.4f, paneGap = 0.3f, radiators = false,
            },
            // Campus gym: maple floor, fair-faced concrete, navy dado, narrow slot windows.
            "Ashford" => new SiteTheme
            {
                name = name,
                floor = new Color(0.8f, 0.6f, 0.37f), wall = new Color(0.7f, 0.7f, 0.68f), wainscot = new Color(0.14f, 0.18f, 0.32f),
                tile = new Color(0.45f, 0.46f, 0.48f), facade = new Color(0.62f, 0.62f, 0.6f), roof = new Color(0.32f, 0.32f, 0.33f),
                trim = new Color(0.85f, 0.65f, 0.15f), windowInside = new Color(0.82f, 0.88f, 0.95f), floorSmooth = 0.6f,
                winLow = 1.6f, winHigh = -0.9f, paneW = 0.7f, paneGap = 2.3f,
            },
            // Converted warehouse: grey concrete floor, exposed dark brick, steel, tall factory windows.
            "Central" => new SiteTheme
            {
                name = name,
                floor = new Color(0.42f, 0.44f, 0.45f), wall = new Color(0.46f, 0.24f, 0.18f), wainscot = new Color(0.12f, 0.12f, 0.13f),
                tile = new Color(0.3f, 0.3f, 0.31f), facade = new Color(0.4f, 0.22f, 0.16f), roof = new Color(0.17f, 0.17f, 0.18f),
                trim = new Color(0.15f, 0.16f, 0.17f), windowInside = new Color(0.75f, 0.82f, 0.88f), floorSmooth = 0.3f,
                winLow = 2.2f, winHigh = -1f, paneW = 2f, paneGap = 1.4f, radiators = false,
            },
            _ => null,
        };

        // ------------------------------------------------------------------ Menu

        [MenuItem("Trainoro/Sites/Build All Sites")]
        public static void BuildAllSites()
        {
            if (SiteBuildBlocked()) return;
            foreach (var s in SiteSpecs) BuildSite(s);
        }

        [MenuItem("Trainoro/Sites/Build Site: Millbrook Medium")]
        public static void BuildMillbrookMedium() => BuildSite(System.Array.Find(SiteSpecs, x => x.locality == "smalltown" && x.size == HallSize.Medium));

        [MenuItem("Trainoro/Sites/Bake Site Lighting (all built sites)")]
        public static void BakeAllSites()
        {
            var paths = new List<string>();
            foreach (var s in SiteSpecs) if (AssetDatabase.LoadAssetAtPath<SceneAsset>(s.ScenePath) != null) paths.Add(s.ScenePath);
            BakeSites(paths);
        }

        static bool SiteBuildBlocked()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[Trainoro] Leave Play Mode first."); return true; }
            if (Lightmapping.isRunning) { Debug.LogWarning("[Trainoro] A bake is running."); return true; }
            if (SceneManager.GetActiveScene().path != MainScenePath) { Debug.LogError($"[Trainoro] Open {MainScenePath} first."); return true; }
            return false;
        }

        // ------------------------------------------------------------------ Build

        static void BuildSite(SiteSpec s)
        {
            if (SiteBuildBlocked()) return;
            var theme = ThemeFor(s.theme);
            if (theme == null) { Debug.LogError($"[Trainoro] No site theme '{s.theme}'."); return; }
            LoadMaterials();
            foreach (var kv in SiteMaterials()) if (!_mats.ContainsKey(kv.Key)) _mats[kv.Key] = kv.Value();
            CreateAnnexMaterials();
            SiteThemeMaterials(theme);
            LandMaterials();
            EnsureFolder(SiteSceneFolder);
            EnsureFolder(MeshFolder + "/Sites");
            EnsureFolder(SiteMeshFolder);

            var main = SceneManager.GetActiveScene();
            var mainSun = FindMainSun();
            var env = CaptureEnvironment();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            try
            {
                var root = new GameObject(s.SceneName);
                var info = root.AddComponent<SiteInfo>();
                info.localityId = s.locality;
                info.size = s.size;

                var hallGo = new GameObject("Hall");
                hallGo.transform.SetParent(root.transform, false);
                var view = hallGo.AddComponent<TrainingHallView>();
                ConfigureSiteView(view, s);
                info.view = view;

                BuildSiteHall(hallGo.transform, s, theme);
                BuildSiteEntrance(hallGo.transform, s, theme);
                BuildSiteFacade(root.transform, s, theme);
                var sign = BuildSiteLandscape(root.transform, s);
                info.signName = sign.name;
                info.signHall = sign.hall;

                float hx = s.w / 2f, hz = s.d / 2f, bx0 = -hx - s.blockDepth;
                info.entranceWestX = bx0;
                info.focusBoundsMin = new Vector2(bx0 + 1f, -hz + 1f);
                info.focusBoundsMax = new Vector2(hx - 1f, hz - 1f);
                info.focusPoint = new Vector3(0f, 0.8f, 0f);

                info.bakeSun = BakeSun(root.transform, mainSun);
                SiteLightingSetup(root.transform, hallGo.transform, s);
                ApplyEnvironment(env, info.bakeSun);
                Lightmapping.lightingSettings = SiteLightingSettings(s);

                EditorSceneManager.SaveScene(scene, s.ScenePath);
            }
            finally
            {
                SceneManager.SetActiveScene(main);
                EditorSceneManager.CloseScene(scene, true);
            }

            var catalog = UpdateSiteCatalog(s);
            var boot = Object.FindFirstObjectByType<GameBootstrap>();
            if (boot != null && boot.sites != catalog)
            {
                boot.sites = catalog;
                EditorUtility.SetDirty(boot);
                EditorSceneManager.MarkSceneDirty(main);
            }
            AddSiteToBuildSettings(s.ScenePath);
            EditorSceneManager.SaveScene(main);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Trainoro] Site {s.SceneName} built ({s.w}×{s.d} m hall). Bake it: Trainoro → Sites → Bake Site Lighting.");
        }

        static void ConfigureSiteView(TrainingHallView view, SiteSpec s)
        {
            view.facilityId = "site_" + s.Key;
            view.definition = AssetDatabase.LoadAssetAtPath<FacilityDefinition>(DefinitionPath);
            view.startLevel = 1;
            view.startMembers = 0;
            view.gridOrigin = new Vector3(-s.w / 2f + 0.5f, 0f, -s.d / 2f + 0.5f);
            view.gridSize = SiteGrid(s);
            view.blockedAreas = SiteBlocked(s);
            view.starterItems = new List<TrainingHallView.StarterItem>();
            view.zoneMaterial = _mats["ZoneOptimal"];
            view.zoneMediumMaterial = _mats["ZoneMedium"];
            view.zoneSmallMaterial = _mats["ZoneSmall"];
        }

        static Vector2Int SiteGrid(SiteSpec s) =>
            new Vector2Int(Mathf.RoundToInt((s.w - 1f) / HallLayout.CellSize), Mathf.RoundToInt((s.d - 1f) / HallLayout.CellSize));

        /// <summary>A 2 × 2 m clearance inside the west door (the first blocked area is the entrance: stand spots use it).</summary>
        static List<GridRect> SiteBlocked(SiteSpec s)
        {
            int doorZ = Mathf.RoundToInt((s.d / 2f - 0.5f) / HallLayout.CellSize);
            return new List<GridRect> { new GridRect(0, doorZ - 2, 4, 4) };
        }

        static HallSiteCatalog UpdateSiteCatalog(SiteSpec s)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<HallSiteCatalog>(SiteCatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<HallSiteCatalog>();
                AssetDatabase.CreateAsset(catalog, SiteCatalogPath);
            }
            var site = catalog.Find(s.locality, s.size);
            if (site == null) catalog.sites.Add(site = new HallSiteCatalog.Site { localityId = s.locality, size = s.size });
            site.sceneName = s.SceneName;
            site.gridSize = SiteGrid(s);
            site.blockedAreas = SiteBlocked(s);
            EditorUtility.SetDirty(catalog);
            return catalog;
        }

        static void AddSiteToBuildSettings(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (scenes.Exists(x => x.path == path)) return;
            scenes.Add(new EditorBuildSettingsScene(path, true)); // after the main scene (index 0 stays the start scene)
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ------------------------------------------------------------------ Materials

        static string TM(SiteTheme t, string part) => $"Site_{t.name}_{part}";

        static void SiteThemeMaterials(SiteTheme t)
        {
            void Add(string part, Color c, float smooth, Color? emission = null) =>
                _mats[TM(t, part)] = Mat(TM(t, part), c, smooth, 0f, false, emission);
            Add("Floor", t.floor, t.floorSmooth);
            Add("Wall", t.wall, 0.1f);
            Add("Wainscot", t.wainscot, 0.25f);
            Add("Tile", t.tile, 0.3f);
            Add("Facade", t.facade, 0.1f);
            Add("Roof", t.roof, 0.1f);
            Add("Trim", t.trim, 0.2f);
            Add("WindowInside", t.windowInside, 0.6f, t.windowInside * 0.35f);
        }

        /// <summary>Shared landscape materials for the site blockouts (houses, shops, roofs, windows, fields, towers).</summary>
        static void LandMaterials()
        {
            void Add(string name, Color c, float smooth, float metal = 0f) => _mats[name] = Mat(name, c, smooth, metal);
            Add("Land_BrickRed", new Color(0.47f, 0.2f, 0.15f), 0.1f);
            Add("Land_BrickBrown", new Color(0.4f, 0.27f, 0.19f), 0.1f);
            Add("Land_BrickYellow", new Color(0.7f, 0.59f, 0.42f), 0.1f);
            Add("Land_Render", new Color(0.86f, 0.82f, 0.73f), 0.1f);
            Add("Land_Window", new Color(0.09f, 0.11f, 0.14f), 0.85f);
            Add("Land_Door", new Color(0.1f, 0.24f, 0.18f), 0.4f);
            Add("Land_RoofSlate", new Color(0.22f, 0.23f, 0.26f), 0.2f);
            Add("Land_RoofTile", new Color(0.45f, 0.22f, 0.15f), 0.15f);
            Add("Land_Awning", new Color(0.62f, 0.14f, 0.12f), 0.2f);
            Add("Land_AwningB", new Color(0.12f, 0.32f, 0.3f), 0.2f);
            Add("Land_Gravel", new Color(0.62f, 0.58f, 0.5f), 0.05f);
            Add("Land_Field", new Color(0.66f, 0.58f, 0.3f), 0.05f);
            Add("Land_FieldGreen", new Color(0.33f, 0.45f, 0.2f), 0.05f);
            Add("Land_Barn", new Color(0.42f, 0.14f, 0.1f), 0.1f);
            Add("Land_Concrete", new Color(0.66f, 0.65f, 0.62f), 0.1f);
            Add("Land_TowerGlass", new Color(0.22f, 0.3f, 0.38f), 0.85f, 0.3f);
            Add("Land_Paving", new Color(0.7f, 0.68f, 0.64f), 0.1f);
            Add("Land_PanelWhite", new Color(0.9f, 0.9f, 0.88f), 0.3f);
        }

        // ------------------------------------------------------------------ Hall (inside)

        /// <summary>Hall shell: floor, inward wall faces (culled from behind, so the camera looks in), invisible wall
        /// colliders for the NavMesh, windows, lamps. Everything under <c>Shell</c> (the people's NavMesh source).</summary>
        static void BuildSiteHall(Transform hall, SiteSpec s, SiteTheme t)
        {
            float hx = s.w / 2f, hz = s.d / 2f, h = s.h, dw = SiteDoorWidth / 2f;
            var shell = Child("Shell", hall);
            var walls = Child("Walls", shell);
            var cols = Child("Colliders", shell);

            Box("HallFloor", shell, new Vector3(0f, -0.05f, 0f), new Vector3(s.w, 0.1f, s.d), TM(t, "Floor"));
            // Court boundary line 0.6 m in from the walls.
            float li = 0.6f, lw = 0.06f;
            Box("Line_N", shell, new Vector3(0f, 0.003f, hz - li), new Vector3(s.w - 2 * li, 0.006f, lw), "White", false);
            Box("Line_S", shell, new Vector3(0f, 0.003f, -hz + li), new Vector3(s.w - 2 * li, 0.006f, lw), "White", false);
            Box("Line_E", shell, new Vector3(hx - li, 0.003f, 0f), new Vector3(lw, 0.006f, s.d - 2 * li), "White", false);
            Box("Line_W", shell, new Vector3(-hx + li, 0.003f, 0f), new Vector3(lw, 0.006f, s.d - 2 * li), "White", false);

            const float dado = 1.2f;
            void Face(string name, Vector3 pos, float width, float height, Vector3 normal)
            {
                InnerWall($"Wall_{name}", walls, pos, width, height, normal, TM(t, "Wall"));
                if (pos.y - height / 2f < 0.01f)
                    InnerWall($"Dado_{name}", walls, new Vector3(pos.x, dado / 2f, pos.z) + normal * 0.01f, width, dado, normal, TM(t, "Wainscot"));
            }
            Face("North", new Vector3(0f, h / 2f, hz), s.w, h, Vector3.back);
            Face("South", new Vector3(0f, h / 2f, -hz), s.w, h, Vector3.forward);
            Face("East", new Vector3(hx, h / 2f, 0f), s.d, h, Vector3.left);
            float seg = hz - dw;
            Face("West_S", new Vector3(-hx, h / 2f, -(dw + seg / 2f)), seg, h, Vector3.right);
            Face("West_N", new Vector3(-hx, h / 2f, dw + seg / 2f), seg, h, Vector3.right);
            InnerWall("Wall_West_Lintel", walls, new Vector3(-hx, SiteDoorTop + (h - SiteDoorTop) / 2f, 0f), SiteDoorWidth, h - SiteDoorTop, Vector3.right, TM(t, "Wall"));

            // Windows on both long walls (light panes inside; the façade has the glass), same layout as outside.
            foreach (var (x0, x1, y0, y1) in HallPanes(s, t))
            {
                InnerWall("Window_N", walls, new Vector3((x0 + x1) / 2f, (y0 + y1) / 2f, hz - 0.02f), x1 - x0, y1 - y0, Vector3.back, TM(t, "WindowInside"));
                InnerWall("Window_S", walls, new Vector3((x0 + x1) / 2f, (y0 + y1) / 2f, -hz + 0.02f), x1 - x0, y1 - y0, Vector3.forward, TM(t, "WindowInside"));
            }
            if (t.radiators)
                for (float x = -hx + 3f; x <= hx - 2.5f; x += 4f)
                    Box("Radiator", walls, new Vector3(x, 0.45f, -hz + 0.06f), new Vector3(1.4f, 0.6f, 0.08f), TM(t, "Trim"), false);

            // Door frame in the west wall.
            Box("Jamb_S", walls, new Vector3(-hx - SiteWallT / 2f, SiteDoorTop / 2f, -dw - 0.05f), new Vector3(SiteWallT + 0.04f, SiteDoorTop, 0.1f), TM(t, "Trim"), false);
            Box("Jamb_N", walls, new Vector3(-hx - SiteWallT / 2f, SiteDoorTop / 2f, dw + 0.05f), new Vector3(SiteWallT + 0.04f, SiteDoorTop, 0.1f), TM(t, "Trim"), false);

            float tw = SiteWallT;
            ColBox("Col_North", cols, -hx - tw, hx + tw, hz, hz + tw);
            ColBox("Col_South", cols, -hx - tw, hx + tw, -hz - tw, -hz);
            ColBox("Col_East", cols, hx, hx + tw, -hz, hz);
            ColBox("Col_West_S", cols, -hx - tw, -hx, -hz, -dw);
            ColBox("Col_West_N", cols, -hx - tw, -hx, dw, hz);

            // Lamp fittings (the bake's area lights sit just under them).
            foreach (var p in HallPanelSpots(s))
                Box("Lamp", shell, new Vector3(p.x, h - 0.1f, p.z), new Vector3(2.4f, 0.08f, 0.7f), "Metal", false);
        }

        /// <summary>Window panes on a long wall: x range and height range (same for both long walls).</summary>
        static IEnumerable<(float x0, float x1, float y0, float y1)> HallPanes(SiteSpec s, SiteTheme t)
        {
            float y0 = t.winLow < 0f ? s.h + t.winLow : t.winLow, y1 = t.winHigh < 0f ? s.h + t.winHigh : t.winHigh;
            float usable = s.w - 2f;
            int n = Mathf.Max(1, Mathf.FloorToInt((usable + t.paneGap) / (t.paneW + t.paneGap)));
            float total = n * t.paneW + (n - 1) * t.paneGap, x = -total / 2f;
            for (int i = 0; i < n; i++, x += t.paneW + t.paneGap) yield return (x, x + t.paneW, y0, y1);
        }

        static IEnumerable<Vector3> HallPanelSpots(SiteSpec s)
        {
            int nx = Mathf.Max(2, Mathf.RoundToInt(s.w / 7f)), nz = s.d >= 12f ? 2 : 1;
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                    yield return new Vector3(-s.w / 2f + s.w * (i + 0.5f) / nx, 0f, -s.d / 2f + s.d * (j + 0.5f) / nz);
        }

        /// <summary>A one-sided inner wall face without a collider (walking uses the explicit boxes).</summary>
        static GameObject InnerWall(string name, Transform parent, Vector3 pos, float width, float height, Vector3 normal, string mat)
        {
            var go = WallQuad(name, parent, pos, width, height, normal, mat);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        static void ColBox(string name, Transform parent, float x0, float x1, float z0, float z1, float h = 3f)
        {
            if (z1 < z0) (z0, z1) = (z1, z0);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3((x0 + x1) / 2f, h / 2f, (z0 + z1) / 2f);
            go.AddComponent<BoxCollider>().size = new Vector3(Mathf.Max(x1 - x0, 0.1f), h, Mathf.Max(z1 - z0, 0.1f));
        }

        // ------------------------------------------------------------------ Entrance block

        /// <summary>
        /// Entrance block west of the hall: street door on its west wall (z = 0, in line with the hall door), foyer with
        /// reception and waiting chairs, changing room behind a partition (south, or north when mirrored). ART-003 furniture.
        /// Laid out for the south variant; <see cref="SiteSpec.mirror"/> flips z.
        /// </summary>
        static void BuildSiteEntrance(Transform hall, SiteSpec s, SiteTheme t)
        {
            float hx = s.w / 2f, hz = s.d / 2f, dw = SiteDoorWidth / 2f, bh = s.blockHeight, tw = SiteWallT;
            float bx0 = -hx - s.blockDepth, bxi = -hx - tw, bz0 = -hz, bz1 = s.blockZ1;
            float zp = bz0 + 3.5f; // partition: changing room on the bz0 side of it, foyer on the bz1 side
            float pdx = bxi - 0.9f, pdw = 0.45f;
            float m = s.mirror ? -1f : 1f;
            Vector3 F(Vector3 v) => new Vector3(v.x, v.y, v.z * m);
            Vector3 P(float x, float y, float z) => new Vector3(x, y, z * m);

            var annex = Child(AnnexRootName, hall);
            var visual = Child("Visual", annex);
            var cols = Child("Colliders", annex);
            var changing = Child("ChangingRoom", annex);
            var foyer = Child("Foyer", annex);

            var floor = Box("EntranceFloor", annex, P((bx0 - hx) / 2f, -0.05f, (bz0 + bz1) / 2f),
                            new Vector3(s.blockDepth, 0.1f, bz1 - bz0), TM(t, "Tile"));
            floor.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            string wall = TM(t, "Wall");
            // West wall with the street door.
            float segS = -dw - bz0, segN = bz1 - dw;
            InnerWall("Wall_West_A", visual, P(bx0, bh / 2f, bz0 + segS / 2f), segS, bh, Vector3.right, wall);
            InnerWall("Wall_West_B", visual, P(bx0, bh / 2f, dw + segN / 2f), segN, bh, Vector3.right, wall);
            InnerWall("Wall_West_Lintel", visual, new Vector3(bx0, 2.4f + (bh - 2.4f) / 2f, 0f), SiteDoorWidth, bh - 2.4f, Vector3.right, wall);
            InnerWall("Wall_Far", visual, P((bx0 + bxi) / 2f, bh / 2f, bz1), bxi - bx0, bh, F(Vector3.back), wall);
            InnerWall("Wall_Near", visual, P((bx0 + bxi) / 2f, bh / 2f, bz0), bxi - bx0, bh, F(Vector3.forward), wall);
            // The hall's west wall seen from the block (hall door in it).
            if (segS > 0.05f) InnerWall("Wall_East_A", visual, P(bxi, bh / 2f, bz0 + segS / 2f), segS, bh, Vector3.left, wall);
            if (segN > 0.05f) InnerWall("Wall_East_B", visual, P(bxi, bh / 2f, dw + segN / 2f), segN, bh, Vector3.left, wall);
            InnerWall("Wall_East_Lintel", visual, new Vector3(bxi, SiteDoorTop + (bh - SiteDoorTop) / 2f, 0f), SiteDoorWidth, bh - SiteDoorTop, Vector3.left, wall);
            // Partition with the changing-room door.
            Box("Partition_W", visual, P((bx0 + pdx - pdw) / 2f, 1.2f, zp), new Vector3(pdx - pdw - bx0, 2.4f, 0.12f), wall, false);
            Box("Partition_E", visual, P((pdx + pdw + bxi) / 2f, 1.2f, zp), new Vector3(bxi - pdx - pdw, 2.4f, 0.12f), wall, false);

            ColBox("Col_West_A", cols, bx0 - tw, bx0, (bz0 - tw) * m, -dw * m);
            ColBox("Col_West_B", cols, bx0 - tw, bx0, dw * m, (bz1 + tw) * m);
            ColBox("Col_Far", cols, bx0 - tw, bxi, bz1 * m, (bz1 + tw) * m);
            ColBox("Col_Near", cols, bx0 - tw, bxi, (bz0 - tw) * m, bz0 * m);
            ColBox("Col_Partition_W", cols, bx0, pdx - pdw, (zp - 0.06f) * m, (zp + 0.06f) * m, 2.4f);
            ColBox("Col_Partition_E", cols, pdx + pdw, bxi, (zp - 0.06f) * m, (zp + 0.06f) * m, 2.4f);

            // ART-003 furniture.
            var models = new Dictionary<string, GameObject>();
            foreach (var mdl in AnnexModels)
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>($"{AnnexModelFolder}/{mdl}.fbx");
                if (go != null) models[mdl] = go;
            }
            var front = models.TryGetValue("Annex_Wall_Plain", out var plain)
                ? Quaternion.Inverse(FaceRotation(plain, "_Wall", Vector3.forward)) * Vector3.forward : Vector3.forward;
            void Prop(string model, float x, float z, Vector3 want)
            {
                if (!models.TryGetValue(model, out var asset)) { Debug.LogWarning($"[Trainoro] Site: missing annex model {model}."); return; }
                want = F(want);
                var rot = Quaternion.Euler(0f, Vector3.SignedAngle(front, want, Vector3.up), 0f);
                var pos = P(x, 0f, z);
                PlaceAnnex(asset, visual, pos, rot, model);
                if (AnnexSolidProps.Contains(model)) AnnexPropCollider(cols, asset, pos, rot, model);
                if (model == "ChangingBench" || model == "LockerBank") ChangingSpots(changing, model, pos, want);
                if (model == "WaitingChairs") WaitingChairSeats(foyer, pos, want);
            }
            Prop("ReceptionDesk", bx0 + 3.8f, bz1 - 0.8f, Vector3.back);
            Prop("WaitingChairs", bx0 + 1.4f, bz1 - 0.45f, Vector3.back);
            Prop("PlantPot", bxi - 0.45f, bz1 - 0.45f, Vector3.back);
            Prop("TrophyCabinet", bx0 + 3.4f, zp + 0.35f, Vector3.forward);
            if (bz1 - 2.4f > 1.2f) Prop("NoticeBoard", bx0 + 0.05f, 1.6f, Vector3.right);
            Prop("DoorMat", bx0 + 0.5f, 0f, Vector3.right);
            Prop("ChangingBench", bx0 + 2.4f, zp - 1.9f, Vector3.forward);
            Prop("LockerBank", bx0 + 0.3f, zp - 1.7f, Vector3.right);
            Prop("LockerBank", bxi - 1.9f, bz0 + 0.3f, Vector3.forward);
            foreach (var x in new[] { 0.7f, 1.4f, 2.1f })
            {
                var stand = Child($"Wait_Stand_{foyer.childCount}", foyer);
                stand.localPosition = P(bx0 + x, 0f, zp + 0.55f);
                stand.localRotation = Quaternion.LookRotation(F(Vector3.forward), Vector3.up);
            }

            var entrance = Child(AnnexEntranceName, annex);
            entrance.localPosition = new Vector3(bx0 + 0.6f, 0f, 0f);

            foreach (var p in EntrancePanelSpots(s))
                Box("Lamp", annex, new Vector3(p.x, bh - 0.06f, p.z), new Vector3(1.6f, 0.06f, 0.6f), "Metal", false);

            MergeByMaterial(visual.gameObject, $"Sites/{s.Key}_Entrance", castShadows: true, addCollider: false, lightmapUVs: true);
            foreach (var r in visual.GetComponentsInChildren<MeshRenderer>())
                r.shadowCastingMode = r.sharedMaterial == _mats["Glass"] ? ShadowCastingMode.Off : ShadowCastingMode.TwoSided;
        }

        static IEnumerable<Vector3> EntrancePanelSpots(SiteSpec s)
        {
            float bx = -s.w / 2f - s.blockDepth / 2f, zp = -s.d / 2f + 3.5f, m = s.mirror ? -1f : 1f;
            yield return new Vector3(bx, 0f, (zp + s.blockZ1) / 2f * m);
            yield return new Vector3(bx, 0f, (-s.d / 2f + zp) / 2f * m);
        }

        // ------------------------------------------------------------------ Façade

        /// <summary>Outer walls and roofs (one cut-away wing over hall and entrance block), in the theme's materials.</summary>
        static void BuildSiteFacade(Transform root, SiteSpec s, SiteTheme t)
        {
            var go = new GameObject("Facade");
            go.transform.SetParent(root, false);
            var facade = go.AddComponent<FacadeCutaway>();
            var tr = go.transform;
            const float o = FacadeT;
            float hx = s.w / 2f, hz = s.d / 2f, h = s.h, bh = s.blockHeight;
            float ax0 = -hx - s.blockDepth - o, ax1 = -hx - o, zLo = s.ZLo, zHi = s.ZHi;
            string k = s.Key + "_";

            // Side() and Roof() use the "Facade" / "Roof" material keys: point them at the theme while building.
            var keepFacade = _mats["Facade"]; var keepRoof = _mats["Roof"];
            _mats["Facade"] = _mats[TM(t, "Facade")];
            _mats["Roof"] = _mats[TM(t, "Roof")];
            try
            {
                var walls = new MeshBuild();
                var wing = new FacadeCutaway.Wing { name = "Club", openArea = Rect.MinMaxRect(ax0 - 0.5f, -hz - o - 0.5f, hx + o + 0.5f, hz + o + 0.5f) };
                wing.panels.Add(Side(tr, walls, k + "Hall_North", new Vector3(hx + o, 0f, hz + o), Vector3.left, s.w + 2 * o, Vector3.forward, 0f, h, true, null));
                wing.panels.Add(Side(tr, walls, k + "Hall_East", new Vector3(hx + o, 0f, -hz - o), Vector3.forward, s.d + 2 * o, Vector3.right, 0f, h, true, null));
                wing.panels.Add(Side(tr, walls, k + "Hall_South", new Vector3(-hx - o, 0f, -hz - o), Vector3.right, s.w + 2 * o, Vector3.back, 0f, h, true, null));
                // West wall (runs from +z to −z): full height beside the block, above the block roof over it.
                float zTop = hz + o, zBot = -hz - o, bTop = zHi + o, bBot = zLo - o;
                if (zTop - bTop > 0.05f)
                    wing.panels.Add(Side(tr, walls, k + "Hall_West_N", new Vector3(-hx - o, 0f, zTop), Vector3.back, zTop - bTop, Vector3.left, 0f, h, true, null));
                if (bBot - zBot > 0.05f)
                    wing.panels.Add(Side(tr, walls, k + "Hall_West_S", new Vector3(-hx - o, 0f, bBot), Vector3.back, bBot - zBot, Vector3.left, 0f, h, true, null));
                wing.panels.Add(Side(tr, walls, k + "Hall_West", new Vector3(-hx - o, 0f, bTop), Vector3.back, bTop - bBot, Vector3.left, bh + RoofLift, h, false, null));

                float blockLen = ax1 - ax0;
                wing.panels.Add(Side(tr, walls, k + "Block_North", new Vector3(ax1, 0f, bTop), Vector3.left, blockLen, Vector3.forward, 0f, bh, true, null));
                wing.panels.Add(Side(tr, walls, k + "Block_South", new Vector3(ax0, 0f, bBot), Vector3.right, blockLen, Vector3.back, 0f, bh, true, null));
                float du = bTop; // the street door (z = 0) is bTop along the west wall
                var door = new List<Opening> { new Opening { u0 = du - SiteDoorWidth / 2f - 0.1f, u1 = du + SiteDoorWidth / 2f + 0.1f, top = 2.5f } };
                wing.panels.Add(Side(tr, walls, k + "Block_West", new Vector3(ax0, 0f, bTop), Vector3.back, bTop - bBot, Vector3.left, 0f, bh, true, door));

                wing.closedWalls.Add(walls.Save(tr, k + "Walls", "Facade", castShadows: true));

                // Windows: the hall's panes on both long walls, two on the block's street side.
                var win = new MeshBuild();
                float n = hz + o + 0.01f;
                foreach (var (x0, x1, y0, y1) in HallPanes(s, t))
                {
                    win.Quad(new Vector3(x1, y0, n), new Vector3(x0, y0, n), new Vector3(x0, y1, n), new Vector3(x1, y1, n), Vector3.forward);
                    win.Quad(new Vector3(x0, y0, -n), new Vector3(x1, y0, -n), new Vector3(x1, y1, -n), new Vector3(x0, y1, -n), Vector3.back);
                }
                float wx = ax0 - 0.01f;
                foreach (var zc in new[] { zLo + 1.4f, zHi - 1.4f })
                    if (Mathf.Abs(zc) > SiteDoorWidth / 2f + 1f)
                        win.Quad(new Vector3(wx, 1f, zc - 0.6f), new Vector3(wx, 1f, zc + 0.6f), new Vector3(wx, 2.2f, zc + 0.6f), new Vector3(wx, 2.2f, zc - 0.6f), Vector3.left);
                wing.closedWalls.Add(win.Save(tr, k + "Windows", "Land_Window", castShadows: false));

                if (t.pitched)
                {
                    // Tiled gable roof over the hall (ridge along x), sitting on the parapet.
                    var pr = GableRoofMesh(new Vector3(0f, h + ParapetHeight + 0.02f, 0f), s.w + 2 * o + 0.8f, s.d + 2 * o + 0.8f, 0.32f * s.d, false);
                    wing.roofs.Add(pr.Save(tr, k + "Roof_Hall", "Roof", castShadows: true));
                }
                else wing.roofs.Add(Roof(tr, k + "Roof_Hall", -hx - o, hx + o, -hz - o, hz + o, h + RoofLift));
                wing.roofs.Add(Roof(tr, k + "Roof_Block", ax0, ax1, bBot, bTop, bh + RoofLift));
                facade.wings.Add(wing);
            }
            finally
            {
                _mats["Facade"] = keepFacade;
                _mats["Roof"] = keepRoof;
            }
            foreach (var r in tr.GetComponentsInChildren<MeshRenderer>(true)) Static(r, 0.12f);
            EditorUtility.SetDirty(facade);
        }

        // ------------------------------------------------------------------ Landscape

        struct SiteSign { public TMP_Text name, hall; }

        /// <summary>Street-side measures shared by the landscapes.</summary>
        struct Plot
        {
            public float hx, hz, front, south, north, east; // club outline (façade planes); front = the street (west) face
        }

        static SiteSign BuildSiteLandscape(Transform root, SiteSpec s)
        {
            var land = Child("Landscape", root);
            var flat = Child("Flat", land);
            var solid = Child("Solid", land);
            const float o = FacadeT;
            var p = new Plot
            {
                hx = s.w / 2f, hz = s.d / 2f, front = -s.w / 2f - s.blockDepth - o,
                south = -s.d / 2f - o, north = s.d / 2f + o, east = s.w / 2f + o,
            };
            SiteSign sign = s.locality switch
            {
                "village" => VillageLandscape(land, flat, solid, p),
                "suburb" => SuburbLandscape(land, flat, solid, p),
                "unitown" => CampusLandscape(land, flat, solid, p),
                "city" => CityLandscape(land, flat, solid, p),
                _ => SmallTownLandscape(land, flat, solid, p),
            };
            // Club entrance canopy, bike rack (every site).
            PlaceModel("Canopy_Entrance", solid, new Vector3(p.front, GroundTop, 0f), 270f);
            MergeSurroundings(flat.gameObject, $"Site_{s.Key}_Flat", 0.08f, castShadows: false);
            MergeSurroundings(solid.gameObject, $"Site_{s.Key}_Solid", 0.1f, castShadows: true);
            return sign;
        }

        static readonly string[] CarModels = { "Car_Hatchback", "Car_Saloon", "Car_Estate" };
        static readonly string[] CarPaints = { "CarBlue", "CarSilver", "CarRed" };
        static void Car(Transform parent, float x, float z, float yaw, int i, float y = 0f) =>
            PlaceModel(CarModels[i % 3], parent, new Vector3(x, GroundTop + y, z), yaw, null, CarPaints[(i / 3 + i) % 3]);

        static void Flat(Transform flat, string name, float x0, float x1, float z0, float z1, string mat, float lift = 0.005f) =>
            Box(name, flat, new Vector3((x0 + x1) / 2f, GroundTop + lift - 0.005f, (z0 + z1) / 2f), new Vector3(Mathf.Abs(x1 - x0), 0.01f, Mathf.Abs(z1 - z0)), mat, false);

        static void Ground(Transform flat, string mat) =>
            Box("Ground", flat, new Vector3(0f, GroundTop - 0.05f, 0f), new Vector3(170f, 0.1f, 150f), mat, false);

        static void Fence(Transform solid, Vector3 a, Vector3 b)
        {
            var mid = (a + b) / 2f; float len = Vector3.Distance(a, b);
            bool alongZ = Mathf.Abs(b.z - a.z) > Mathf.Abs(b.x - a.x);
            foreach (var y in new[] { 0.5f, 0.95f })
                Box("Rail", solid, new Vector3(mid.x, GroundTop + y, mid.z), alongZ ? new Vector3(0.06f, 0.1f, len) : new Vector3(len, 0.1f, 0.06f), "Wood", false);
            int posts = Mathf.Max(2, Mathf.RoundToInt(len / 3f) + 1);
            for (int i = 0; i < posts; i++)
            {
                var at = Vector3.Lerp(a, b, i / (posts - 1f));
                Box("Post", solid, new Vector3(at.x, GroundTop + 0.55f, at.z), new Vector3(0.1f, 1.1f, 0.1f), "Wood", false);
            }
        }

        /// <summary>A flat-roofed block with a window band per floor on all four faces.</summary>
        static void Building(Transform solid, Transform flat, Vector3 c, Vector3 size, string body, float floorH, string windowMat = "Land_Window", float firstY = 1f, float band = 1.4f)
        {
            Box("Building", solid, new Vector3(c.x, GroundTop + size.y / 2f, c.z), size, body, false);
            int floors = Mathf.Max(1, Mathf.FloorToInt((size.y - firstY - 0.5f) / floorH) + 1);
            for (int f = 0; f < floors; f++)
            {
                float y = GroundTop + firstY + f * floorH + band / 2f;
                if (y + band / 2f > GroundTop + size.y - 0.3f) break;
                foreach (var face in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
                {
                    float half = Mathf.Abs(face.x) > 0.5f ? size.x / 2f : size.z / 2f, len = Mathf.Abs(face.x) > 0.5f ? size.z : size.x;
                    Primitive(PrimitiveType.Quad, "Band", flat, new Vector3(c.x, y, c.z) + face * (half + 0.02f), new Vector3(len - 1.2f, band, 1f),
                              Quaternion.LookRotation(-face, Vector3.up), windowMat, false);
                }
            }
        }

        // ---- Willow Green (village)

        /// <summary>Village: country lane west, gravel car park by the entrance, orchard north, fields with fences,
        /// a farmhouse and a barn south-east, conifers along the lane.</summary>
        static SiteSign VillageLandscape(Transform land, Transform flat, Transform solid, Plot p)
        {
            Ground(flat, "Grass");
            float lane1 = p.front - 14f, lane0 = lane1 - 5f;
            Flat(flat, "Lane", lane0, lane1, -75f, 75f, "Asphalt", 0.01f);
            Flat(flat, "Lot", lane1, p.front - 1.5f, -9f, 7f, "Land_Gravel", 0.008f);
            Flat(flat, "Path", p.front - 1.5f, p.front, -1.5f, 1.5f, "Pavement", 0.008f);
            Hedge(solid, new Vector3(lane1 + 1f, 0f, -9.6f), new Vector3(p.front - 1f, 0f, -9.6f));
            Hedge(solid, new Vector3(lane1 + 1f, 0f, 7.6f), new Vector3(p.front - 1f, 0f, 7.6f));
            int ci = 0;
            foreach (var z in new[] { -7f, -4.4f, 4.6f }) Car(solid, lane1 + 3f, z, 270f, ci++);

            // Orchard north of the hall.
            int ti = 0;
            for (float x = -p.hx + 1f; x <= p.hx - 1f; x += 4.5f)
                for (float z = p.north + 5f; z <= p.north + 22f; z += 4.5f)
                    Tree(solid, new Vector3(x + (ti % 2) * 0.8f, 0f, z), 0.5f, ti++);
            Fence(solid, new Vector3(-p.hx - 1f, 0f, p.north + 2.5f), new Vector3(p.hx + 1f, 0f, p.north + 2.5f));

            // Fields east (wheat and pasture), with fences.
            float fx0 = p.east + 6f;
            Flat(flat, "Wheat", fx0, fx0 + 45f, -28f, 8f, "Land_Field");
            Flat(flat, "Pasture", fx0, fx0 + 45f, 10f, 45f, "Land_FieldGreen");
            Fence(solid, new Vector3(fx0 - 0.5f, 0f, -28.5f), new Vector3(fx0 - 0.5f, 0f, 45.5f));
            Fence(solid, new Vector3(fx0 - 0.5f, 0f, 9f), new Vector3(fx0 + 45f, 0f, 9f));
            Flat(flat, "FieldWest", lane0 - 50f, lane0 - 4f, -45f, 45f, "Land_FieldGreen");
            Fence(solid, new Vector3(lane0 - 4f, 0f, -45f), new Vector3(lane0 - 4f, 0f, 45f));

            // Farmyard south-east: farmhouse and barn.
            Flat(flat, "Farmyard", p.east + 2f, p.east + 32f, -56f, -34f, "Land_Gravel", 0.008f);
            Flat(flat, "FarmTrack", p.east - 2f, p.east + 2f, -56f, p.south - 3f, "Land_Gravel", 0.008f);
            House(solid, flat, new Vector3(p.east + 8f, 0f, -45f), 9f, 7f, 5.6f, Vector3.left, "Land_Render", "Land_RoofTile", false, 0);
            Box("Barn", solid, new Vector3(p.east + 23f, GroundTop + 3.5f, -45f), new Vector3(10f, 7f, 16f), "Land_Barn", false);
            GableRoof(solid, "BarnRoof", new Vector3(p.east + 23f, GroundTop + 7f, -45f), 10.6f, 16.6f, 3.4f, true, "Land_RoofSlate");
            Car(solid, p.east + 14f, -38f, 0f, ci++);

            // Conifers along the lane, a few broadleaf trees by the hall.
            for (float z = -66f; z < 66f; z += 7f) PlaceModel("Tree_Conifer", solid, new Vector3(lane0 - 2f, GroundTop, z), z * 11f, Vector3.one * 0.85f);
            Tree(solid, new Vector3(p.front - 3f, 0f, -12f), 0.8f, ti++);
            Tree(solid, new Vector3(p.east + 3f, 0f, p.north + 2f), 0.9f, ti++);
            PlaceModel("Bench_Outdoor", solid, new Vector3(p.front - 1f, GroundTop, 3.2f), 90f);
            PlaceModel("BikeRack", solid, new Vector3(p.front - 1.1f, GroundTop, -3.6f), 90f);
            PlaceModel("LampPost", solid, new Vector3(lane1 + 0.6f, GroundTop, 8.4f), 270f);
            return SiteSignAt(land, solid, new Vector3(lane1 + 1.2f, 0f, -12.2f), 90f);
        }

        // ---- Millbrook (small town)

        /// <summary>
        /// Millbrook: the hall on a street corner. High street along the west (entrance side) with terraced houses and
        /// shops opposite, a side street along the south with a row of shops, more houses north, back gardens east.
        /// </summary>
        static SiteSign SmallTownLandscape(Transform land, Transform flat, Transform solid, Plot p)
        {
            float front = p.front, hz = p.hz;
            float roadE = front - 5.5f, roadW = roadE - 8f; // high street (west)
            float roadN = p.south - 5f, roadS = roadN - 8f;  // side street (south)
            const float y = GroundTop, top = PavedTop;

            Box("Ground", flat, new Vector3(0f, y - 0.05f, 0f), new Vector3(140f, 0.1f, 120f), "Pavement", false);
            Box("Road_High", flat, new Vector3((roadE + roadW) / 2f, top - 0.01f, 0f), new Vector3(8f, 0.02f, 120f), "Asphalt", false);
            Box("Road_Side_E", flat, new Vector3((roadE + 70f) / 2f, top - 0.01f, (roadN + roadS) / 2f), new Vector3(70f - roadE, 0.02f, 8f), "Asphalt", false);
            Box("Road_Side_W", flat, new Vector3((roadW - 70f) / 2f, top - 0.01f, (roadN + roadS) / 2f), new Vector3(roadW + 70f, 0.02f, 8f), "Asphalt", false);
            float cx = (roadE + roadW) / 2f, cz = (roadN + roadS) / 2f;
            for (float z = -58f; z < 58f; z += 6f)
                if (z + 3f < roadS || z > roadN) Box("Dash", flat, new Vector3(cx, top + 0.003f, z + 1.5f), new Vector3(0.12f, 0.006f, 3f), "White", false);
            for (float x = roadE + 2f; x < 68f; x += 6f) Box("Dash", flat, new Vector3(x + 1.5f, top + 0.003f, cz), new Vector3(3f, 0.006f, 0.12f), "White", false);
            for (float x = roadW - 4f; x > -68f; x -= 6f) Box("Dash", flat, new Vector3(x - 1.5f, top + 0.003f, cz), new Vector3(3f, 0.006f, 0.12f), "White", false);
            for (int i = 0; i < 6; i++)
                Box("Zebra", flat, new Vector3(roadE + 3f, top + 0.003f, roadS + 0.8f + i * 1.3f), new Vector3(3f, 0.006f, 0.6f), "White", false);

            string[] bricks = { "Land_BrickRed", "Land_BrickBrown", "Land_Render", "Land_BrickYellow" };
            int n = 0;
            float wf = roadW - 2.5f;
            for (float z = -56f; z < 56f; z += 5.5f)
            {
                if (z + 5.5f > roadS - 2.5f && z < roadN + 2.5f) continue;
                bool shop = Mathf.Abs(z - roadN) < 20f;
                House(solid, flat, new Vector3(wf - 4.5f, 0f, z + 2.75f), 5.3f, 9f, 6.6f + (n % 3) * 0.5f, Vector3.right, bricks[n % bricks.Length], n % 2 == 0 ? "Land_RoofSlate" : "Land_RoofTile", shop, n);
                n++;
            }
            float sf = roadS - 2.5f;
            for (float x = roadE + 2.5f; x < 60f; x += 6f)
            {
                House(solid, flat, new Vector3(x + 3f, 0f, sf - 4.5f), 5.8f, 9f, 7f + (n % 2) * 0.6f, Vector3.forward, bricks[n % bricks.Length], "Land_RoofSlate", true, n);
                n++;
            }
            for (float z = p.north + 6f; z < 56f; z += 5.5f) // a yard between the club and the terrace keeps the view open
            {
                House(solid, flat, new Vector3(front + 4.5f, 0f, z + 2.75f), 5.3f, 9f, 6.8f + (n % 3) * 0.4f, Vector3.left, bricks[(n + 1) % bricks.Length], n % 3 == 0 ? "Land_RoofTile" : "Land_RoofSlate", false, n);
                Box("Garden", flat, new Vector3(front + 15f, y + 0.005f, z + 2.75f), new Vector3(12f, 0.01f, 5.2f), "Grass", false);
                Box("Fence", solid, new Vector3(front + 15f, 0.55f + y, z + 0.1f), new Vector3(12f, 1.1f, 0.06f), "Wood", false);
                n++;
            }
            float east = p.east;
            Box("Lane", flat, new Vector3(east + 2f, top - 0.01f, (roadN + 40f) / 2f), new Vector3(4f, 0.02f, 40f - roadN), "Asphalt", false);
            Box("Gardens", flat, new Vector3(east + 12f, y + 0.005f, 0f), new Vector3(16f, 0.01f, 2f * (-roadN) - 2f), "Grass", false);
            Box("Fence_E", solid, new Vector3(east + 4.1f, 0.6f + y, 0f), new Vector3(0.06f, 1.2f, 2f * (-roadN) - 2f), "Wood", false);
            int ti = 0;
            for (float z = roadN + 4f; z < hz + 4f; z += 6f) Tree(solid, new Vector3(east + 9f + (ti % 2) * 5f, 0f, z), 0.85f + (ti % 3) * 0.1f, ti++);

            for (float z = roadN + 2f; z < 56f; z += 14f) PlaceModel("LampPost", solid, new Vector3(roadE + 0.6f, y, z), 270f);
            for (float x = roadE + 10f; x < 60f; x += 14f) PlaceModel("LampPost", solid, new Vector3(x, y, roadN + 0.6f), 180f);
            for (float z = hz + 6f; z < 56f; z += 14f) Tree(solid, new Vector3(roadE + 1.4f, 0f, z), 0.7f, ti++);
            Tree(solid, new Vector3(roadE + 1.6f, 0f, -hz - 2f), 0.75f, ti++);
            Tree(solid, new Vector3(4f, 0f, roadN + 1.6f), 0.75f, ti++);
            PlaceModel("BikeRack", solid, new Vector3(front - 1.1f, y, -3.6f), 90f);
            PlaceModel("Bench_Outdoor", solid, new Vector3(-p.hx + 5f, y, p.south - 1f), 0f);

            int ci = 0;
            foreach (var z in new[] { -30f, 6f, 12.5f, 24f, 37f }) Car(solid, roadE - 1.2f, z, 180f, ci++);
            foreach (var z in new[] { -40f, -4f, 9f, 21f, 33f }) Car(solid, roadW + 1.2f, z, 0f, ci++);
            foreach (var x in new[] { -2f, 5f, 21f, 35f }) Car(solid, x, roadN - 1.2f, 270f, ci++);

            return SiteSignAt(land, solid, new Vector3(front - 2.2f, 0f, 4f), 90f);
        }

        // ---- Kingsmead (suburb)

        /// <summary>Suburb: a two-lane road west with detached houses in hedged gardens opposite and to the north, a big
        /// modern car park south with tree islands, a playing field east.</summary>
        static SiteSign SuburbLandscape(Transform land, Transform flat, Transform solid, Plot p)
        {
            Ground(flat, "Grass");
            float roadE = p.front - 8f, roadW = roadE - 8f, cx = (roadE + roadW) / 2f;
            Flat(flat, "Road", roadW, roadE, -75f, 75f, "Asphalt", 0.012f);
            for (float z = -72f; z < 72f; z += 6f) Flat(flat, "Dash", cx - 0.06f, cx + 0.06f, z, z + 3f, "White", 0.016f);
            Flat(flat, "Pavement_W", roadE, roadE + 2f, -75f, 75f, "Pavement", 0.01f);
            Flat(flat, "Pavement_E", roadW - 2f, roadW, -75f, 75f, "Pavement", 0.01f);
            Flat(flat, "Forecourt", roadE + 2f, p.front, p.south - 2f, p.north + 2f, "Land_Paving", 0.01f);

            // Car park south: three rows of 5 m bays, 2.5 m wide.
            float cz1 = p.south - 2f, cz0 = cz1 - 26f, cxa = roadE + 2f, cxb = p.east + 12f;
            Flat(flat, "CarPark", cxa, cxb, cz0, cz1, "Asphalt", 0.012f);
            int ci = 0;
            var rows = new[] { (cz1 - 5f, cz1, 0f), (cz0 + 8f, cz0 + 13f, 180f), (cz0 + 13f, cz0 + 18f, 0f), (cz0, cz0 + 5f, 180f) };
            foreach (var (z0, z1, yaw) in rows)
            {
                for (float x = cxa + 3f; x <= cxb - 5f; x += 2.5f)
                {
                    Flat(flat, "Bay", x - 0.05f, x + 0.05f, z0, z1, "White", 0.016f);
                    if ((Mathf.RoundToInt(x * 3f + z0) & 3) == 1 && x + 2.5f <= cxb - 5f) Car(solid, x + 1.25f, (z0 + z1) / 2f, yaw, ci++);
                }
            }
            int ti = 0;
            foreach (var x in new[] { cxa + 1.2f, cxb - 2.5f })
            {
                Flat(flat, "Island", x - 1.2f, x + 1.2f, cz0 + 8f, cz0 + 18f, "Grass", 0.02f);
                Tree(solid, new Vector3(x, 0f, cz0 + 11f), 0.7f, ti++);
                Tree(solid, new Vector3(x, 0f, cz0 + 15.5f), 0.7f, ti++);
            }
            for (float x = cxa + 8f; x < cxb - 4f; x += 14f) PlaceModel("LampPost", solid, new Vector3(x, GroundTop, cz0 + 13f), 0f);

            // Detached houses: west of the road (facing east) and north (facing south), in hedged gardens.
            string[] walls = { "Land_Render", "Land_BrickBrown", "Land_BrickYellow", "Land_PanelWhite" };
            int n = 0;
            for (float z = -64f; z < 66f; z += 17f)
            {
                float hxc = roadW - 2f - 9f;
                House(solid, flat, new Vector3(hxc, 0f, z), 10f, 8f, 6.2f, Vector3.right, walls[n % 4], n % 2 == 0 ? "Land_RoofTile" : "Land_RoofSlate", false, n);
                Hedge(solid, new Vector3(roadW - 2.5f, 0f, z - 8f), new Vector3(roadW - 2.5f, 0f, z + 2f));
                Flat(flat, "Drive", roadW - 6.5f, roadW - 2f, z + 3f, z + 6f, "Pavement", 0.01f);
                if (n % 2 == 0) Car(solid, roadW - 4.5f, z + 4.5f, 90f, ci++);
                Tree(solid, new Vector3(hxc - 8f, 0f, z + 5f), 0.7f, ti++);
                n++;
            }
            float nz = p.north + 18f;
            Flat(flat, "Close", -40f, p.east + 30f, nz - 9f, nz - 4f, "Asphalt", 0.012f);
            for (float x = -32f; x < p.east + 26f; x += 17f)
            {
                House(solid, flat, new Vector3(x, 0f, nz + 4f), 10f, 8f, 6f, Vector3.back, walls[n % 4], n % 2 == 0 ? "Land_RoofSlate" : "Land_RoofTile", false, n);
                Hedge(solid, new Vector3(x - 7f, 0f, nz - 3f), new Vector3(x + 3f, 0f, nz - 3f));
                n++;
            }
            Hedge(solid, new Vector3(p.front, 0f, p.north + 3f), new Vector3(p.east + 4f, 0f, p.north + 3f));
            // Playing field east.
            Flat(flat, "Field", p.east + 8f, p.east + 48f, -20f, 20f, "Land_FieldGreen");
            Flat(flat, "FieldLine", p.east + 27.95f, p.east + 28.05f, -18f, 18f, "White", 0.012f);
            for (float z = -4f; z <= 20f; z += 8f) Tree(solid, new Vector3(p.east + 5f, 0f, z), 0.8f, ti++);

            PlaceModel("BikeRack", solid, new Vector3(p.front - 1.1f, GroundTop, -3.6f), 90f);
            PlaceModel("Bench_Outdoor", solid, new Vector3(p.front - 1.2f, GroundTop, 3.6f), 90f);
            return SiteSignAt(land, solid, new Vector3(roadE + 1f, 0f, p.south - 3f), 90f);
        }

        // ---- Ashford (university town)

        /// <summary>Campus: concrete teaching blocks around a lawn quad with paths and trees, a library across the service
        /// road, lots of bike racks.</summary>
        static SiteSign CampusLandscape(Transform land, Transform flat, Transform solid, Plot p)
        {
            Ground(flat, "Grass");
            // Paths: entrance axis west across the quad, a north–south walk, along the club's north side.
            Flat(flat, "Path_Axis", p.front - 30f, p.front, -1.6f, 1.6f, "Land_Paving", 0.01f);
            Flat(flat, "Path_Walk", p.front - 19f, p.front - 16f, -60f, 60f, "Land_Paving", 0.01f);
            Flat(flat, "Path_North", p.front - 16f, p.east + 4f, p.north + 1f, p.north + 4f, "Land_Paving", 0.01f);
            Flat(flat, "Forecourt", p.front - 6f, p.front, -6f, 6f, "Land_Paving", 0.012f);

            Building(solid, flat, new Vector3(-2f, 0f, p.north + 16f), new Vector3(38f, 13f, 14f), "Land_Concrete", 4f);
            Building(solid, flat, new Vector3(p.front - 37f, 0f, 6f), new Vector3(14f, 16.5f, 42f), "Land_Concrete", 4f);
            Building(solid, flat, new Vector3(p.east + 15f, 0f, -2f), new Vector3(14f, 11f, 30f), "Land_BrickYellow", 3.6f);
            float roadN = p.south - 8f, roadS = roadN - 6f;
            Flat(flat, "ServiceRoad", -75f, 75f, roadS, roadN, "Asphalt", 0.012f);
            Building(solid, flat, new Vector3(0f, 0f, roadS - 12f), new Vector3(40f, 9f, 18f), "Land_BrickYellow", 4f, "Land_Window", 1.2f, 2.4f);
            int ci = 0;
            foreach (var x in new[] { -24f, -15f, 9f, 27f }) Car(solid, x, roadN - 1.2f, 90f, ci++);

            int ti = 0;
            foreach (var x in new[] { p.front - 8f, p.front - 27f })
                foreach (var z in new[] { -24f, -12f, 12f, 24f })
                    Tree(solid, new Vector3(x, 0f, z), 0.9f, ti++);
            for (float z = -40f; z <= 40f; z += 10f) PlaceModel("LampPost", solid, new Vector3(p.front - 19.6f, GroundTop, z + 5f), 90f);
            foreach (var z in new[] { -18f, 8f, 30f }) PlaceModel("Bench_Outdoor", solid, new Vector3(p.front - 15.6f, GroundTop, z), 90f);
            // Bike racks along the forecourt: a student club.
            for (int i = 0; i < 4; i++)
            {
                PlaceModel("BikeRack", solid, new Vector3(p.front - 1.5f - i * 1.4f, GroundTop, -4.6f), 0f);
                PlaceModel("BikeRack", solid, new Vector3(p.front - 1.5f - i * 1.4f, GroundTop, 4.6f), 180f);
            }
            return SiteSignAt(land, solid, new Vector3(p.front - 8.5f, 0f, -3.5f), 90f);
        }

        // ---- Central District (city)

        /// <summary>City: a four-lane avenue west with glass towers beyond, brick warehouses north, a multi-storey car
        /// park east, a paved plaza with planters south.</summary>
        static SiteSign CityLandscape(Transform land, Transform flat, Transform solid, Plot p)
        {
            Ground(flat, "Land_Paving");
            float roadE = p.front - 7f, roadW = roadE - 15f, cx = (roadE + roadW) / 2f;
            Flat(flat, "Avenue", roadW, roadE, -80f, 80f, "Asphalt", 0.012f);
            Flat(flat, "Centre_A", cx - 0.25f, cx - 0.13f, -80f, 80f, "White", 0.016f);
            Flat(flat, "Centre_B", cx + 0.13f, cx + 0.25f, -80f, 80f, "White", 0.016f);
            foreach (var lx in new[] { cx - 3.7f, cx + 3.7f })
                for (float z = -78f; z < 78f; z += 6f) Flat(flat, "Dash", lx - 0.06f, lx + 0.06f, z, z + 3f, "White", 0.016f);
            int ci = 0;
            foreach (var z in new[] { -33f, -20f, 12f, 26f, 40f }) Car(solid, roadE - 1.3f, z, 180f, ci++);
            foreach (var z in new[] { -40f, -12f, 5f, 33f }) Car(solid, roadW + 1.3f, z, 0f, ci++);

            // Towers across the avenue: glass with concrete floor bands.
            var towers = new[] { (-42f, 38f), (-6f, 46f), (30f, 31f) };
            foreach (var (z, ht) in towers)
            {
                var c = new Vector3(roadW - 4f - 11f, 0f, z);
                Box("Tower", solid, new Vector3(c.x, GroundTop + ht / 2f, c.z), new Vector3(20f, ht, 24f), "Land_TowerGlass", false);
                for (float y = 3.6f; y < ht - 1f; y += 3.6f)
                    Box("Floor", solid, new Vector3(c.x, GroundTop + y, c.z), new Vector3(20.3f, 0.45f, 24.3f), "Land_Concrete", false);
            }
            // Warehouses north.
            Building(solid, flat, new Vector3(p.front + 13f, 0f, p.north + 10f), new Vector3(26f, 12f, 16f), "Land_BrickBrown", 4f, "Land_Window", 1.5f, 2.2f);
            Building(solid, flat, new Vector3(p.east + 12f, 0f, p.north + 10f), new Vector3(22f, 16f, 16f), "Land_BrickRed", 4f, "Land_Window", 1.5f, 2.2f);

            // Multi-storey car park east: three decks on columns, parapets, cars.
            float gx0 = p.east + 4f, gx1 = gx0 + 22f, gz0 = p.south - 2f, gz1 = p.north;
            for (int lvl = 1; lvl <= 3; lvl++)
            {
                float y = lvl * 3f;
                Box("Deck", solid, new Vector3((gx0 + gx1) / 2f, GroundTop + y - 0.15f, (gz0 + gz1) / 2f), new Vector3(gx1 - gx0, 0.3f, gz1 - gz0), "Land_Concrete", false);
                foreach (var z in new[] { gz0 + 0.1f, gz1 - 0.1f })
                    Box("Parapet", solid, new Vector3((gx0 + gx1) / 2f, GroundTop + y + 0.5f, z), new Vector3(gx1 - gx0, 1f, 0.2f), "Land_Concrete", false);
                foreach (var x in new[] { gx0 + 0.1f, gx1 - 0.1f })
                    Box("Parapet", solid, new Vector3(x, GroundTop + y + 0.5f, (gz0 + gz1) / 2f), new Vector3(0.2f, 1f, gz1 - gz0), "Land_Concrete", false);
                for (float z = gz0 + 2f; z < gz1 - 2f; z += 3.2f)
                    if (((int)(z * 7f) + lvl) % 3 != 0) Car(solid, gx0 + 3f + (lvl % 2) * 13f, z, 90f, ci++, y);
            }
            for (float x = gx0 + 1f; x < gx1; x += 6.5f)
                for (float z = gz0 + 1f; z < gz1; z += 6.5f)
                    Box("Column", solid, new Vector3(x, GroundTop + 4.5f, z), new Vector3(0.5f, 9f, 0.5f), "Land_Concrete", false);

            // Plaza south: planters with trees, benches, lamps; a cross street beyond.
            int ti = 0;
            for (float x = p.front + 2f; x < p.east - 1f; x += 7f)
                foreach (var z in new[] { p.south - 6f, p.south - 13f })
                {
                    Box("Planter", solid, new Vector3(x, GroundTop + 0.25f, z), new Vector3(2f, 0.5f, 2f), "Land_Concrete", false);
                    Tree(solid, new Vector3(x, 0.5f, z), 0.6f, ti++);
                }
            for (float x = p.front + 5.5f; x < p.east - 1f; x += 14f)
                PlaceModel("Bench_Outdoor", solid, new Vector3(x, GroundTop, p.south - 9.5f), 0f);
            for (float x = p.front + 1f; x < p.east; x += 12f) PlaceModel("LampPost", solid, new Vector3(x, GroundTop, p.south - 16.5f), 180f);
            float sN = p.south - 19f;
            Flat(flat, "CrossStreet", roadE, 80f, sN - 9f, sN, "Asphalt", 0.012f);
            foreach (var x in new[] { -6f, 4f, 18f }) Car(solid, x, sN - 1.3f, 270f, ci++);
            for (float z = -60f; z < 60f; z += 12f) PlaceModel("LampPost", solid, new Vector3(roadE + 0.6f, GroundTop, z), 270f);

            PlaceModel("BikeRack", solid, new Vector3(p.front - 1.1f, GroundTop, -3.6f), 90f);
            return SiteSignAt(land, solid, new Vector3(p.front - 2.4f, 0f, 4.5f), 90f);
        }

        /// <summary>A terraced or detached house / shop: body, gable roof (ridge along the street), windows and a door on the
        /// street face; shops get a shopfront and an awning.</summary>
        static void House(Transform solid, Transform flat, Vector3 c, float width, float depth, float height, Vector3 face,
                          string wallMat, string roofMat, bool shop, int i)
        {
            bool alongZ = Mathf.Abs(face.x) > 0.5f; // street face points ±x: the house runs along z
            var size = alongZ ? new Vector3(depth, height, width) : new Vector3(width, height, depth);
            Box("House", solid, new Vector3(c.x, height / 2f + GroundTop, c.z), size, wallMat, false);
            GableRoof(solid, "HouseRoof", new Vector3(c.x, height + GroundTop, c.z), size.x + 0.3f, size.z + 0.3f, 2.2f, alongZ, roofMat);
            var along = Vector3.Cross(Vector3.up, face).normalized;
            var f0 = c + face * (depth / 2f + 0.02f);
            void Pane(Vector3 at, float w, float h, string mat) =>
                Primitive(PrimitiveType.Quad, "Pane", flat, at, new Vector3(w, h, 1f), Quaternion.LookRotation(-face, Vector3.up), mat, false);
            int cols = Mathf.Max(1, Mathf.FloorToInt(width / 2f));
            for (int k = 0; k < cols; k++)
            {
                float u = -width / 2f + width * (k + 0.5f) / cols;
                Pane(f0 + along * u + Vector3.up * (height - 2.3f + GroundTop), 1f, 1.3f, "Land_Window");
            }
            if (shop)
            {
                Pane(f0 + along * 0.4f + Vector3.up * (1.35f + GroundTop), width - 1.8f, 2.1f, "Land_Window");
                Pane(f0 - along * (width / 2f - 0.6f) + Vector3.up * (1.1f + GroundTop), 0.9f, 2.1f, "Land_Door");
                Box("Awning", solid, f0 + face * 0.5f + Vector3.up * (2.75f + GroundTop), alongZ ? new Vector3(1f, 0.12f, width - 0.4f) : new Vector3(width - 0.4f, 0.12f, 1f),
                    i % 2 == 0 ? "Land_Awning" : "Land_AwningB", false);
            }
            else
            {
                Pane(f0 + along * (width / 2f - 1.2f) + Vector3.up * (1.6f + GroundTop), 1.4f, 1.3f, "Land_Window");
                Pane(f0 - along * (width / 2f - 1.1f) + Vector3.up * (1.05f + GroundTop), 0.95f, 2.1f, "Land_Door");
            }
        }

        static MeshBuild GableRoofMesh(Vector3 c, float sx, float sz, float rise, bool ridgeAlongZ)
        {
            var m = new MeshBuild();
            float x0 = c.x - sx / 2f, x1 = c.x + sx / 2f, z0 = c.z - sz / 2f, z1 = c.z + sz / 2f, y = c.y, t = y + rise;
            if (ridgeAlongZ)
            {
                m.Quad(new Vector3(x0, y, z1), new Vector3(x0, y, z0), new Vector3(c.x, t, z0), new Vector3(c.x, t, z1), new Vector3(-rise, sx / 2f, 0f).normalized);
                m.Quad(new Vector3(x1, y, z0), new Vector3(x1, y, z1), new Vector3(c.x, t, z1), new Vector3(c.x, t, z0), new Vector3(rise, sx / 2f, 0f).normalized);
                m.Quad(new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(c.x, t, z0), new Vector3(c.x, t, z0), Vector3.back);
                m.Quad(new Vector3(x1, y, z1), new Vector3(x0, y, z1), new Vector3(c.x, t, z1), new Vector3(c.x, t, z1), Vector3.forward);
            }
            else
            {
                m.Quad(new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x1, t, c.z), new Vector3(x0, t, c.z), new Vector3(0f, sz / 2f, -rise).normalized);
                m.Quad(new Vector3(x1, y, z1), new Vector3(x0, y, z1), new Vector3(x0, t, c.z), new Vector3(x1, t, c.z), new Vector3(0f, sz / 2f, rise).normalized);
                m.Quad(new Vector3(x0, y, z1), new Vector3(x0, y, z0), new Vector3(x0, t, c.z), new Vector3(x0, t, c.z), Vector3.left);
                m.Quad(new Vector3(x1, y, z0), new Vector3(x1, y, z1), new Vector3(x1, t, c.z), new Vector3(x1, t, c.z), Vector3.right);
            }
            return m;
        }

        static void GableRoof(Transform parent, string name, Vector3 c, float sx, float sz, float rise, bool ridgeAlongZ, string mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = GableRoofMesh(c, sx, sz, rise, ridgeAlongZ).ToMesh(name);
            go.AddComponent<MeshRenderer>().sharedMaterial = _mats[mat];
        }

        /// <summary>The club sign (ART-005 board, merged with the landscape) with the club name and hall name texts;
        /// <paramref name="yaw"/> turns the readable face from −z (0) towards the street.</summary>
        static SiteSign SiteSignAt(Transform land, Transform parts, Vector3 at, float yaw)
        {
            var sign = Child("Sign", land);
            sign.localPosition = at;
            sign.localRotation = Quaternion.Euler(0f, yaw, 0f);
            if (PlaceModel("Sign_Club", parts, new Vector3(at.x, PavedTop, at.z), 180f + yaw) == null)
                Primitive(PrimitiveType.Cube, "SignBoard", parts, at + new Vector3(0f, 1.5f, 0f), new Vector3(3.6f, 1.4f, 0.25f), Quaternion.Euler(0f, yaw, 0f), "Roof", false);
            Text(sign, "Name", "TRAINORO TTC", new Vector3(0f, 1.72f, -0.14f), 0.55f, new Color(1f, 0.6f, 0.15f));
            Text(sign, "Hall", "HALL", new Vector3(0f, 1.22f, -0.14f), 0.28f, Color.white);
            GameObjectUtility.SetStaticEditorFlags(sign.gameObject, StaticEditorFlags.BatchingStatic);
            return new SiteSign { name = sign.Find("Name").GetComponent<TMP_Text>(), hall = sign.Find("Hall").GetComponent<TMP_Text>() };
        }

        // ------------------------------------------------------------------ Lighting

        static Light FindMainSun()
        {
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional && l.gameObject.scene == SceneManager.GetActiveScene()) return l;
            return null;
        }

        /// <summary>The site's own sun for its bake, matching the main scene's (disabled at runtime by HallStage).</summary>
        static Light BakeSun(Transform root, Light main)
        {
            var go = new GameObject("BakeSun");
            go.transform.SetParent(root, false);
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            if (main != null)
            {
                go.transform.rotation = main.transform.rotation;
                l.color = main.color;
                l.intensity = main.intensity;
                l.colorTemperature = main.colorTemperature;
                l.useColorTemperature = main.useColorTemperature;
                l.shadows = main.shadows;
            }
            else
            {
                go.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
                l.shadows = LightShadows.Soft;
            }
            l.lightmapBakeType = LightmapBakeType.Mixed;
            return l;
        }

        static void SiteLightingSetup(Transform root, Transform hall, SiteSpec s)
        {
            var lighting = Child("Lighting", hall);
            int n = 0;
            // Light falls off with the ceiling height: low halls get dimmer panels (no hot spot on the floor).
            float k = Mathf.Clamp((s.h / 7f) * (s.h / 7f), 0.55f, 1.15f);
            foreach (var p in HallPanelSpots(s))
                Panel(lighting, $"{PanelPrefix}Hall_{++n}", new Vector3(p.x, s.h - 0.2f, p.z), new Vector2(4f, 2f), HallPanelIntensity * k);
            n = 0;
            foreach (var p in EntrancePanelSpots(s))
                Panel(lighting, $"{PanelPrefix}Entrance_{++n}", new Vector3(p.x, s.blockHeight - 0.15f, p.z), new Vector2(2.4f, 1.5f), AnnexPanelIntensity);
            MarkStaticForBake(root);

            var go = new GameObject("Probes");
            go.transform.SetParent(lighting, false);
            var pts = new List<Vector3>();
            float hx = s.w / 2f, hz = s.d / 2f;
            int nx = Mathf.CeilToInt((s.w - 1f) / 1.5f), nz = Mathf.CeilToInt((s.d - 1f) / 1.6f);
            for (int i = 0; i <= nx; i++)
                for (int j = 0; j <= nz; j++)
                    foreach (var y in new[] { 0.3f, 1.3f, 2.5f })
                        pts.Add(new Vector3(-hx + 0.5f + (s.w - 1f) * i / nx, y, -hz + 0.5f + (s.d - 1f) * j / nz));
            float bx0 = -hx - s.blockDepth, bxi = -hx - SiteWallT, zLo = s.ZLo, zHi = s.ZHi;
            for (int i = 0; i <= 4; i++)
                for (int j = 0; j <= 6; j++)
                    foreach (var y in new[] { 0.3f, 1.3f, 2.4f })
                        pts.Add(new Vector3(bx0 + 0.4f + (bxi - bx0 - 0.8f) * i / 4f, y, zLo + 0.4f + (zHi - zLo - 0.8f) * j / 6f));
            go.AddComponent<LightProbeGroup>().probePositions = pts.ToArray();
        }

        sealed class SceneEnvironment
        {
            public Material skybox;
            public AmbientMode ambientMode;
            public Color sky, equator, ground, flat;
            public float ambientIntensity, reflectionIntensity;
            public DefaultReflectionMode reflectionMode;
        }

        static SceneEnvironment CaptureEnvironment() => new SceneEnvironment
        {
            skybox = RenderSettings.skybox,
            ambientMode = RenderSettings.ambientMode,
            sky = RenderSettings.ambientSkyColor,
            equator = RenderSettings.ambientEquatorColor,
            ground = RenderSettings.ambientGroundColor,
            flat = RenderSettings.ambientLight,
            ambientIntensity = RenderSettings.ambientIntensity,
            reflectionIntensity = RenderSettings.reflectionIntensity,
            reflectionMode = RenderSettings.defaultReflectionMode,
        };

        /// <summary>The site bakes with the main scene's sky and ambient (applied to the active scene: the site).</summary>
        static void ApplyEnvironment(SceneEnvironment e, Light sun)
        {
            RenderSettings.skybox = e.skybox;
            RenderSettings.ambientMode = e.ambientMode;
            RenderSettings.ambientSkyColor = e.sky;
            RenderSettings.ambientEquatorColor = e.equator;
            RenderSettings.ambientGroundColor = e.ground;
            RenderSettings.ambientLight = e.flat;
            RenderSettings.ambientIntensity = e.ambientIntensity;
            RenderSettings.reflectionIntensity = e.reflectionIntensity;
            RenderSettings.defaultReflectionMode = e.reflectionMode;
            RenderSettings.sun = sun;
        }

        static LightingSettings SiteLightingSettings(SiteSpec s)
        {
            string path = $"{SiteSceneFolder}/{s.SceneName}_Lighting.lighting";
            var existing = AssetDatabase.LoadAssetAtPath<LightingSettings>(path);
            if (existing != null) AssetDatabase.DeleteAsset(path);
            var copy = Object.Instantiate(GetOrCreateLightingSettings());
            copy.name = $"{s.SceneName}_Lighting";
            copy.lightmapMaxSize = 512;
            AssetDatabase.CreateAsset(copy, path);
            return copy;
        }

        // ------------------------------------------------------------------ Bake (one site scene at a time, alone)

        static readonly Queue<string> _siteBakeQueue = new Queue<string>();

        static void BakeSites(List<string> paths)
        {
            if (SiteBuildBlocked()) return;
            if (paths.Count == 0) { Debug.LogWarning("[Trainoro] No site scenes built yet."); return; }
            EditorSceneManager.SaveOpenScenes();
            _siteBakeQueue.Clear();
            foreach (var p in paths) _siteBakeQueue.Enqueue(p);
            BakeNextSite();
        }

        static void BakeNextSite()
        {
            Lightmapping.bakeCompleted -= OnSiteBakeCompleted;
            if (_siteBakeQueue.Count == 0)
            {
                EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
                Debug.Log("[Trainoro] Site bakes done; main scene reopened.");
                return;
            }
            string path = _siteBakeQueue.Dequeue();
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            SceneManager.SetActiveScene(scene);
            Lightmapping.bakeCompleted += OnSiteBakeCompleted;
            _bakeStart = EditorApplication.timeSinceStartup;
            if (!Lightmapping.BakeAsync())
            {
                Debug.LogError($"[Trainoro] Bake of {path} did not start.");
                BakeNextSite();
            }
            else Debug.Log($"[Trainoro] Baking {path}…");
        }

        static void OnSiteBakeCompleted()
        {
            Lightmapping.bakeCompleted -= OnSiteBakeCompleted;
            var scene = SceneManager.GetActiveScene();
            var sizes = new List<string>();
            foreach (var m in LightmapSettings.lightmaps)
                if (m.lightmapColor != null) sizes.Add($"{m.lightmapColor.width}×{m.lightmapColor.height}");
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Trainoro] {scene.name} baked in {EditorApplication.timeSinceStartup - _bakeStart:F0} s: " +
                      $"{sizes.Count} lightmap(s) [{string.Join(", ", sizes)}]. Saved.");
            EditorApplication.delayCall += BakeNextSite;
        }
    }
}
