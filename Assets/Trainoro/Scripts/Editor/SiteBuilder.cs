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
    /// LOC-001 phase B: builds the locality sites. Each site is its own additive scene (hall, façade, landscape, sign,
    /// baked lighting) shown by <see cref="HallStage"/> when a hall there is selected. The hall view follows the first
    /// hall's conventions: hall centred on the origin, hall door in the middle of the west wall. ROOM-001 step 4: west of
    /// the hall is the site's building plot (as wide as the hall is deep is not enough: 12 / 14 / 16 m for Small / Medium /
    /// Large); <see cref="RoomsView"/> builds the rooms there at runtime, the hall's west wall with the player's hall doors
    /// included, and the people's <c>Annex/…</c> markers with them. Blockout geometry (Claude); ART-006 (Codex) replaces it later.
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
            /// <summary>DR-047: which of the locality's two landscapes (0 / 1): every site looks different.</summary>
            public int layout;
            public float w, d, h;                       // hall inside: x length, z width, wall height
            public string Key => $"{locality}_{size}";
            public string SceneName => $"Site_{Key}";
            public string ScenePath => $"{SiteSceneFolder}/{SceneName}.unity";
            /// <summary>ROOM-001 step 4: the building plot's width (x, west of the hall's façade); its depth is the hall's.</summary>
            public int PlotW => size == HallSize.Grand ? 18 : size == HallSize.Small ? 12 : size == HallSize.Medium ? 14 : 16;
            /// <summary>Hall-local x of the plot's west edge (the street side).</summary>
            public float PlotX0 => -w / 2f - FacadeT - PlotW;
            /// <summary>DR-048: the east plot's width (x) and the south / north plots' depth (z).</summary>
            public int PlotE => size == HallSize.Grand ? 14 : size == HallSize.Small ? 8 : size == HallSize.Medium ? 10 : 12;
            public int PlotNS => size == HallSize.Grand ? 9 : size == HallSize.Large ? 8 : 6;
        }

        static readonly SiteSpec[] SiteSpecs =
        {
            // DR-047: ten designed halls, each its own building (theme) in its own surroundings (landscape layout).
            new SiteSpec { locality = "village", size = HallSize.Small, theme = "WillowChapel", layout = 1, w = 14f, d = 10f, h = 5.5f },
            new SiteSpec { locality = "village", size = HallSize.Medium, theme = "WillowGreen", w = 22f, d = 14f, h = 6f },
            new SiteSpec { locality = "smalltown", size = HallSize.Small, theme = "MillbrookDrill", layout = 1, w = 14f, d = 10f, h = 6.5f },
            new SiteSpec { locality = "smalltown", size = HallSize.Medium, theme = "Millbrook", w = 22f, d = 14f, h = 7f },
            new SiteSpec { locality = "suburb", size = HallSize.Medium, theme = "Kingsmead", w = 22f, d = 14f, h = 7.5f },
            new SiteSpec { locality = "suburb", size = HallSize.Large, theme = "KingsmeadArena", layout = 1, w = 30f, d = 18f, h = 8f },
            new SiteSpec { locality = "unitown", size = HallSize.Medium, theme = "Ashford", w = 22f, d = 14f, h = 7f },
            new SiteSpec { locality = "unitown", size = HallSize.Large, theme = "AshfordHall", layout = 1, w = 30f, d = 18f, h = 7.5f },
            new SiteSpec { locality = "city", size = HallSize.Medium, theme = "CentralTramShed", layout = 1, w = 22f, d = 14f, h = 8f },
            new SiteSpec { locality = "city", size = HallSize.Large, theme = "Central", w = 30f, d = 18f, h = 8.5f },
            new SiteSpec { locality = "crownbay", size = HallSize.Grand, theme = "Crown", w = 36f, d = 22f, h = 9.5f }, // REGION-001
        };

        sealed class SiteTheme
        {
            public string name;
            public Color floor, wall, wainscot, tile, facade, roof, trim, windowInside;
            public float floorSmooth = 0.45f;
            // Windows (both long walls): bottom / top (negative = below the wall top), pane width, gap.
            public float winLow = -2.4f, winHigh = -0.8f, paneW = 2.4f, paneGap = 0.6f;
            public bool pitched, radiators = true;
            /// <summary>DR-047: textures borrowed from another theme / the landscape set (file names; null = the theme's
            /// own T_Site_&lt;name&gt;_*), and whether the theme's colour tints them (so a borrowed texture looks its own).</summary>
            public string facadeTex, roofTex, floorTex;
            public string plinthTex; // ART-008: a plinth strip at the foot of the façade (RoomsView.facadePlinthMaterial)
            public bool tintFacade, tintRoof, tintFloor;
            public (float facade, float roof, float floor) tiles = (0f, 0f, 0f);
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
                plinthTex = "T_Site_WillowGreen_FacadePlinth",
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
            // ---- DR-047: the second hall of each locality, a building of its own.
            // Chapel hall: red brick, steep slate roof, tall narrow windows, dark timber floor, pale green walls.
            "WillowChapel" => new SiteTheme
            {
                name = name,
                floor = new Color(0.62f, 0.45f, 0.32f), wall = new Color(0.78f, 0.84f, 0.74f), wainscot = new Color(0.24f, 0.3f, 0.22f),
                tile = new Color(0.4f, 0.32f, 0.28f), facade = new Color(1f, 1f, 1f), roof = new Color(1f, 1f, 1f),
                trim = new Color(0.9f, 0.88f, 0.82f), windowInside = new Color(0.9f, 0.92f, 0.86f), floorSmooth = 0.5f,
                winLow = 1.6f, winHigh = -0.6f, paneW = 0.9f, paneGap = 1.7f, pitched = true,
                tiles = (2f, 2f, 2f), // ART-008: own flint-and-brick façade, small slate, dark pine boards
            },
            // Drill hall: yellow stock brick, slate roof, red sports floor, cream walls, maroon dado, round-the-wall windows.
            "MillbrookDrill" => new SiteTheme
            {
                name = name,
                floor = new Color(0.85f, 0.42f, 0.36f), wall = new Color(0.92f, 0.88f, 0.78f), wainscot = new Color(0.42f, 0.12f, 0.14f),
                tile = new Color(0.5f, 0.45f, 0.4f), facade = new Color(1f, 1f, 1f), roof = new Color(1f, 1f, 1f),
                trim = new Color(0.42f, 0.12f, 0.14f), windowInside = new Color(0.86f, 0.9f, 0.94f),
                winLow = 2.4f, winHigh = -1.2f, paneW = 1.6f, paneGap = 1f, pitched = true,
                tiles = (2f, 2f, 4f), // ART-008: own yellow stock brick, Welsh slate, red sports floor
            },
            // Sports arena: pale blue panels, wide glazing, green sports floor, white walls, teal dado.
            "KingsmeadArena" => new SiteTheme
            {
                name = name,
                floor = new Color(0.5f, 0.78f, 0.58f), wall = new Color(0.95f, 0.96f, 0.96f), wainscot = new Color(0.1f, 0.45f, 0.48f),
                tile = new Color(0.7f, 0.74f, 0.76f), facade = new Color(0.74f, 0.84f, 0.95f), roof = new Color(1f, 1f, 1f),
                trim = new Color(0.1f, 0.45f, 0.48f), windowInside = new Color(0.82f, 0.92f, 1f),
                winLow = 2f, winHigh = -0.8f, paneW = 4.2f, paneGap = 0.4f, radiators = false,
                tiles = (3f, 4f, 4f), // ART-008: own pale-blue cladding, membrane with rooflights, green sports floor
            },
            // University sports hall: red brick, high clerestory band, terracotta floor, light grey walls, maroon dado.
            "AshfordHall" => new SiteTheme
            {
                name = name,
                floor = new Color(0.9f, 0.55f, 0.42f), wall = new Color(0.86f, 0.86f, 0.84f), wainscot = new Color(0.38f, 0.1f, 0.14f),
                tile = new Color(0.45f, 0.42f, 0.42f), facade = new Color(1f, 1f, 1f), roof = new Color(1f, 1f, 1f),
                trim = new Color(0.38f, 0.1f, 0.14f), windowInside = new Color(0.84f, 0.9f, 0.96f), floorSmooth = 0.55f,
                winLow = -2.3f, winHigh = -0.6f, paneW = 3f, paneGap = 1f,
                tiles = (3f, 4f, 4f), // ART-008: own 1960s brick with concrete bands, felt roof, terracotta floor
            },
            // Tram shed: sooty buff brick, slate roof, tall shed windows, light concrete floor, white-painted brick walls.
            "CentralTramShed" => new SiteTheme
            {
                name = name,
                floor = new Color(0.72f, 0.74f, 0.76f), wall = new Color(0.9f, 0.9f, 0.88f), wainscot = new Color(0.16f, 0.24f, 0.3f),
                tile = new Color(0.35f, 0.35f, 0.36f), facade = new Color(0.72f, 0.66f, 0.56f), roof = new Color(1f, 1f, 1f),
                trim = new Color(0.16f, 0.24f, 0.3f), windowInside = new Color(0.8f, 0.86f, 0.9f), floorSmooth = 0.35f,
                winLow = 1.2f, winHigh = -1f, paneW = 1.7f, paneGap = 1.3f, radiators = false, pitched = true,
                tiles = (3f, 3f, 4f), // ART-008: own sooty buff brick with blue piers, slate with glazed ridge, floor with old tram rails
            },
            // REGION-001 Crown Bay: championship-red floor with gold inlay, ivory walls, black and gold dado, wide glazing,
            // limestone façade, dark metal roof.
            "Crown" => new SiteTheme
            {
                name = name,
                floor = new Color(0.45f, 0.06f, 0.08f), wall = new Color(0.94f, 0.91f, 0.84f), wainscot = new Color(0.08f, 0.08f, 0.1f),
                tile = new Color(0.7f, 0.68f, 0.63f), facade = new Color(0.88f, 0.84f, 0.75f), roof = new Color(0.15f, 0.17f, 0.21f),
                trim = new Color(0.76f, 0.57f, 0.22f), windowInside = new Color(0.8f, 0.92f, 1f), floorSmooth = 0.6f,
                winLow = 1.8f, winHigh = -1f, paneW = 4.4f, paneGap = 0.5f, radiators = false,
                tiles = (3f, 4f, 4f),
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
            _siteLuxuryShare = LuxuryCars.Share(0.5f, s.locality);
            SiteThemeMaterials(theme);
            LandMaterials();
            EnsureFolder(SiteSceneFolder);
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
                ConfigureSiteView(view, s, theme);
                info.view = view;

                BuildSiteHall(hallGo.transform, s, theme);
                BuildSiteFacade(root.transform, s, theme);
                var sign = BuildSiteLandscape(root.transform, s);
                info.signName = sign.name;
                info.signHall = sign.hall;

                float hx = s.w / 2f, hz = s.d / 2f, bx0 = s.PlotX0;
                info.entranceWestX = bx0;
                info.focusBoundsMin = new Vector2(bx0 + 1f, -hz - FacadeT - s.PlotNS + 1f);
                info.focusBoundsMax = new Vector2(hx + FacadeT + s.PlotE - 1f, hz + FacadeT + s.PlotNS - 1f);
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
            // Mat() edits existing materials without marking them dirty: mark every one this build touched, so what the
            // scene shows is what lands on disk (ART-008 materials were once saved with stale textures).
            foreach (var m in _mats.Values) if (m != null && AssetDatabase.Contains(m)) EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Trainoro] Site {s.SceneName} built ({s.w}×{s.d} m hall). Bake it: Trainoro → Sites → Bake Site Lighting.");
        }

        static void ConfigureSiteView(TrainingHallView view, SiteSpec s, SiteTheme t)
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

            // ROOM-001 step 4: the building plot west of the hall, and the rooms view that builds on it (the hall's
            // west wall with the player's hall doors included), in the site's own façade / roof / hall wall look.
            view.hasRoomPlot = true;
            view.roomPlot = SitePlot(s);
            view.plotOrigin = new Vector2(s.PlotX0, -s.d / 2f);
            var rooms = view.GetComponent<RoomsView>();
            if (rooms == null) rooms = view.gameObject.AddComponent<RoomsView>();
            rooms.kit = AssetDatabase.LoadAssetAtPath<RoomKit>(RoomKitPath);
            rooms.facadeOverride = _mats[TM(t, "Facade")];
            rooms.facadePlinthMaterial = _mats.TryGetValue(TM(t, "FacadePlinth"), out var plinth) ? plinth : null;
            rooms.facadePlinthHeight = 0.5f;
            rooms.roofOverride = _mats[TM(t, "Roof")];
            rooms.buildHallWall = true;
            rooms.hallWallMaterial = _mats[TM(t, "Wall")];
            rooms.hallWainscotMaterial = _mats[TM(t, "Wainscot")];
            rooms.hallSkirtingMaterial = _mats[TM(t, "Wainscot")];
            rooms.hallHeight = s.h;
            rooms.hallParapetTop = s.h + ParapetHeight;
            rooms.hallWainscotTop = 1.2f;
            rooms.hallSkirtingTop = 0.1f;
            rooms.hallWallVents = new List<Vector4>();

            // DR-048: plots on the other three sides too; RoomsView builds all four hall walls, the long walls with
            // the theme's windows (they give way where a room stands against them).
            view.sidePlots = new List<SidePlotSpec>(SiteSidePlots(s));
            rooms.builtHallWalls = new List<PlotSide> { PlotSide.East, PlotSide.South, PlotSide.North };
            rooms.hallWallOpenings = new List<RoomsView.HallWallOpening>();
            foreach (var (x0, x1, y0, y1) in HallPanes(s, t))
                foreach (var side in new[] { PlotSide.South, PlotSide.North })
                    rooms.hallWallOpenings.Add(new RoomsView.HallWallOpening { side = side, centre = (x0 + x1) / 2f, width = x1 - x0, sill = y0, head = y1 });
            rooms.hallGlassMaterial = _mats.ContainsKey("Site_WindowFrame") ? _mats["Site_WindowFrame"] : _mats["Land_Window"];
            rooms.hallWindowInsideMaterial = _mats[TM(t, "WindowInside")];
            rooms.hallWindowFrameMaterial = _mats[TM(t, "Trim")];
        }

        /// <summary>DR-048: the east, south and north plots (hall-local origins; their cell 0 along the hall wall sits on
        /// the hall's inner corner, one 0.5 m cell before the hall grid's origin).</summary>
        static SidePlotSpec[] SiteSidePlots(SiteSpec s)
        {
            float hx = s.w / 2f, hz = s.d / 2f, o = FacadeT;
            int w = Mathf.RoundToInt(s.w), d = Mathf.RoundToInt(s.d);
            RoomPlot P(PlotSide side, int width, int depth, int along) => new RoomPlot
            {
                side = side, width = width, depth = depth, hallY0 = 0, hallY1 = along, doorY0 = 0, doorY1 = 1, streetSide = side,
            };
            return new[]
            {
                new SidePlotSpec { plot = P(PlotSide.East, s.PlotE, d, d), origin = new Vector2(hx + o, -hz), hallShift = -1 },
                new SidePlotSpec { plot = P(PlotSide.South, w, s.PlotNS, w), origin = new Vector2(-hx, -hz - o - s.PlotNS), hallShift = -1 },
                new SidePlotSpec { plot = P(PlotSide.North, w, s.PlotNS, w), origin = new Vector2(-hx, hz + o), hallShift = -1 },
            };
        }

        /// <summary>The site's plot on the 1 m grid: as deep as the hall (the hall's west wall runs its whole east edge),
        /// starter reception + changing room along the hall wall, their hall door in line with the middle of the hall.</summary>
        static RoomPlot SitePlot(SiteSpec s)
        {
            int depth = Mathf.RoundToInt(s.d), mid = depth / 2;
            return new RoomPlot
            {
                width = s.PlotW, depth = depth, hallY0 = 0, hallY1 = depth, doorY0 = mid - 1, doorY1 = mid + 1,
                streetSide = PlotSide.West, starterDepth = s.size == HallSize.Large || s.size == HallSize.Grand ? 7 : 6,
            };
        }

        /// <summary>Hall grid row (0.5 m cells) of plot row 0 (see <see cref="TrainingHallView.Plot"/>).</summary>
        static int SitePlotHallShift(SiteSpec s) =>
            Mathf.RoundToInt((-s.d / 2f - (-s.d / 2f + 0.5f)) / HallLayout.CellSize);

        static Vector2Int SiteGrid(SiteSpec s) =>
            new Vector2Int(Mathf.RoundToInt((s.w - 1f) / HallLayout.CellSize), Mathf.RoundToInt((s.d - 1f) / HallLayout.CellSize));

        /// <summary>None, like the first hall since ROOM-003: the floor in front of each hall door the player builds is kept
        /// free as the doors change (a fixed patch here would read as "something in front of the door" and block it).
        /// The people's standing spots fall back to the same 2 × 2 m inside the middle of the west wall.</summary>
        static List<GridRect> SiteBlocked(SiteSpec s) => new List<GridRect>();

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
            site.hasRoomPlot = true;
            site.roomPlot = SitePlot(s);
            site.roomPlotHallShift = SitePlotHallShift(s);
            site.sidePlots = new List<SidePlotSpec>(SiteSidePlots(s));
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

            // ART-006 textures (white base colour: the maps carry the theme's colour). Tile sizes from the manifest.
            var tiles = t.tiles.facade > 0f ? t.tiles : ThemeTiles(t.name);
            // The village strip's small timber panels read as dark slots along every wall at game distance (ART-006
            // integration check): plain render, with ART-008's plinth strip at the foot (plinthTex).
            SiteTex(TM(t, "Facade"), t.facadeTex ?? (t.name == "WillowGreen" ? "T_Land_Render" : $"T_Site_{t.name}_Facade"), tiles.facade);
            SiteTex(TM(t, "Roof"), t.roofTex ?? $"T_Site_{t.name}_Roof", tiles.roof);
            SiteTex(TM(t, "Floor"), t.floorTex ?? $"T_Site_{t.name}_Floor", tiles.floor);
            // DR-047: a borrowed texture tinted with the theme's colour.
            void Tint(string part, Color c) { if (_mats.TryGetValue(TM(t, part), out var m)) { m.SetColor("_BaseColor", c); EditorUtility.SetDirty(m); } }
            if (t.tintFacade) Tint("Facade", t.facade);
            if (t.tintRoof) Tint("Roof", t.roof);
            if (t.tintFloor) Tint("Floor", t.floor);
            if (t.plinthTex != null)
            {
                Add("FacadePlinth", t.facade, 0.1f);
                SiteTex(TM(t, "FacadePlinth"), t.plinthTex, 2f); // V from the ground: the band in the bottom 0.5 m
            }
            // Hall window glass (outside): the frame texture stretched once over each pane (UV 0–1).
            _mats["Site_WindowFrame"] = Mat("Site_WindowFrame", new Color(0.2f, 0.27f, 0.32f), 0.8f);
            SiteTex("Site_WindowFrame", "T_Site_WindowFrame", 1f);
        }

        const string SiteTextureFolder = "Assets/Trainoro/Art/Textures/Sites";

        /// <summary>Façade / roof / floor tile sizes in metres per theme (ART-006 texture_manifest.json).</summary>
        static (float facade, float roof, float floor) ThemeTiles(string theme) => theme switch
        {
            "WillowGreen" => (2f, 2f, 2f),
            "Millbrook" => (2f, 4f, 4f),
            "Kingsmead" => (3f, 4f, 4f),
            "Ashford" => (3f, 4f, 2f),
            _ => (3f, 4f, 4f), // Central
        };

        /// <summary>An ART-006 texture on a site material: white base colour, tiling 1 / tile size (UVs in metres).
        /// Leaves the flat colour if the texture is missing.</summary>
        static void SiteTex(string mat, string file, float tileX, float tileY = 0f)
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{SiteTextureFolder}/{file}.png");
            if (tex == null || !_mats.TryGetValue(mat, out var m)) return;
            m.SetTexture("_BaseMap", tex);
            m.SetTextureScale("_BaseMap", new Vector2(1f / tileX, 1f / (tileY > 0f ? tileY : tileX)));
            m.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(m);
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
            Add("Land_WindowBand", new Color(0.12f, 0.15f, 0.2f), 0.85f);
            Add("Land_Water", new Color(0.16f, 0.27f, 0.3f), 0.92f);   // DR-047: pond, canal
            Add("Land_Track", new Color(0.62f, 0.27f, 0.2f), 0.15f);   // running track
            Add("Land_Rail", new Color(0.35f, 0.33f, 0.31f), 0.6f, 0.6f);

            // ART-006 textures. Land_Window stays plain dark glass (model windows, house panes).
            SiteTex("Land_BrickRed", "T_Land_BrickRed", 2f);
            SiteTex("Land_BrickBrown", "T_Land_BrickBrown", 2f);
            SiteTex("Land_BrickYellow", "T_Land_BrickYellow", 2f);
            SiteTex("Land_Render", "T_Land_Render", 2f);
            SiteTex("Land_Concrete", "T_Land_Concrete", 3f);
            SiteTex("Land_PanelWhite", "T_Land_PanelWhite", 3f);
            SiteTex("Land_TowerGlass", "T_Land_TowerGlass", 3f, 3.6f);
            SiteTex("Land_RoofSlate", "T_Land_RoofSlate", 2f);
            SiteTex("Land_RoofTile", "T_Land_RoofTile", 2f);
            SiteTex("Land_Gravel", "T_Land_Gravel", 4f);
            SiteTex("Land_Field", "T_Land_Field", 8f);
            SiteTex("Land_FieldGreen", "T_Land_FieldGreen", 8f);
            SiteTex("Land_Paving", "T_Land_Paving", 2.4f);
            // Window bands: u in metres (one pane per 1.5 m), v stretched once over the band's height.
            SiteTex("Land_WindowBand", "T_Land_WindowBand", 1.5f, 1f);
        }

        // ------------------------------------------------------------------ Hall (inside)

        /// <summary>Hall shell: floor, inward wall faces (culled from behind, so the camera looks in), invisible wall
        /// colliders for the NavMesh, windows, lamps. Everything under <c>Shell</c> (the people's NavMesh source).</summary>
        /// <summary>
        /// ART-006: gives a cube / quad primitive UVs in metres, planar by each face's direction in the parent's space
        /// (so tileable textures keep their real size and line up between neighbouring boxes; v = height above 0, which
        /// the clamped village façade strip relies on). In memory for parts the merge combines; saved (with lightmap UVs)
        /// under <paramref name="saveAs"/> for parts that stay on their own.
        /// </summary>
        static void MetreUVs(GameObject go, string saveAs = null)
        {
            var mf = go.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;
            var src = mf.sharedMesh;
            var tr = go.transform;
            var v = src.vertices; var n = src.normals;
            var uv = new Vector2[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                var p = tr.localPosition + tr.localRotation * Vector3.Scale(v[i], tr.localScale);
                var d = tr.localRotation * n[i];
                uv[i] = Mathf.Abs(d.y) > 0.5f ? new Vector2(p.x, p.z) : Mathf.Abs(d.x) > 0.5f ? new Vector2(p.z, p.y) : new Vector2(p.x, p.y);
            }
            Mesh mesh;
            if (saveAs != null)
            {
                string path = $"{SiteMeshFolder}/{saveAs}.asset";
                mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                bool isNew = mesh == null;
                if (isNew) mesh = new Mesh();
                mesh.Clear();
                mesh.vertices = v; mesh.normals = n; mesh.uv = uv; mesh.triangles = src.triangles;
                mesh.RecalculateTangents(); mesh.RecalculateBounds();
                mesh.name = saveAs;
                Unwrapping.GenerateSecondaryUVSet(mesh);
                if (isNew) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
            }
            else
            {
                mesh = Object.Instantiate(src);
                mesh.name = src.name + "_m";
                mesh.uv = uv;
            }
            mf.sharedMesh = mesh;
        }

        /// <summary>Metre UVs on every built-in cube / quad under <paramref name="root"/> (before the merge).</summary>
        static void MetreUVsUnder(Transform root)
        {
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var m = mf.sharedMesh;
                if (m != null && (m.name == "Cube" || m.name == "Quad") && !AssetDatabase.GetAssetPath(m).StartsWith("Assets/"))
                    MetreUVs(mf.gameObject);
            }
        }

        static void BuildSiteHall(Transform hall, SiteSpec s, SiteTheme t)
        {
            float hx = s.w / 2f, hz = s.d / 2f, h = s.h;
            var shell = Child("Shell", hall);
            var walls = Child("Walls", shell);
            var cols = Child("Colliders", shell);

            var floor = Box("HallFloor", shell, new Vector3(0f, -0.05f, 0f), new Vector3(s.w, 0.1f, s.d), TM(t, "Floor"));
            MetreUVs(floor, $"Site_{s.Key}_HallFloor"); // ART-006 floor texture tiles in metres
            // Court boundary line 0.6 m in from the walls.
            float li = 0.6f, lw = 0.06f;
            var lineN = Box("Line_N", shell, new Vector3(0f, 0.003f, hz - li), new Vector3(s.w - 2 * li, 0.006f, lw), "White", false);
            var lineS = Box("Line_S", shell, new Vector3(0f, 0.003f, -hz + li), new Vector3(s.w - 2 * li, 0.006f, lw), "White", false);
            var lineE = Box("Line_E", shell, new Vector3(hx - li, 0.003f, 0f), new Vector3(lw, 0.006f, s.d - 2 * li), "White", false);
            var lineW = Box("Line_W", shell, new Vector3(-hx + li, 0.003f, 0f), new Vector3(lw, 0.006f, s.d - 2 * li), "White", false);
            // KI-074: RoomsView breaks the line in front of the player's hall doors (PlotSide order: W, S, N, E).
            shell.gameObject.AddComponent<Trainoro.HallBoundaryLines>().lines = new Renderer[]
            {
                lineW.GetComponent<Renderer>(), lineS.GetComponent<Renderer>(), lineN.GetComponent<Renderer>(), lineE.GetComponent<Renderer>(),
            };

            // DR-048: all four hall walls (with their windows and the player's hall doors) are built at runtime by
            // RoomsView, as every side has a plot.

            // ROOM-001 step 4 / DR-048: the plots' ground, walkable up to the hall floor (the people's NavMesh is baked
            // from colliders; the paving drawn there has none, and RoomsView's room floors are visual only).
            var ground = new GameObject("PlotGround");
            ground.transform.SetParent(cols, false);
            float gx0 = s.PlotX0 - 0.5f, gx1 = hx + FacadeT + s.PlotE + 0.5f, gz = hz + FacadeT + s.PlotNS + 0.5f;
            ground.transform.localPosition = new Vector3((gx0 + gx1) / 2f, -0.05f, 0f);
            ground.AddComponent<BoxCollider>().size = new Vector3(gx1 - gx0, 0.1f, 2f * gz);

            // Lamp fittings (the bake's area lights sit just under them).
            // No shadows: under the roof they never see the sun, and with the roof cut away they would drop
            // floating sun shadows onto the paving outside (KI-073).
            foreach (var p in HallPanelSpots(s))
                Box("Lamp", shell, new Vector3(p.x, h - 0.1f, p.z), new Vector3(2.4f, 0.08f, 0.7f), "Metal", false)
                    .GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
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

        // ------------------------------------------------------------------ Façade

        /// <summary>Outer walls and roofs of the hall (one cut-away wing), in the theme's materials. The west face and the
        /// rooms on the plot join the wing at runtime (<see cref="RoomsView"/>).</summary>
        static void BuildSiteFacade(Transform root, SiteSpec s, SiteTheme t)
        {
            var go = new GameObject("Facade");
            go.transform.SetParent(root, false);
            var facade = go.AddComponent<FacadeCutaway>();
            var tr = go.transform;
            const float o = FacadeT;
            float hx = s.w / 2f, hz = s.d / 2f, h = s.h;
            float ax0 = s.PlotX0 - 0.25f; // the plot's west edge (rooms' outer walls stand 0.25 m beyond it)
            string k = s.Key + "_";

            // Side() and Roof() use the "Facade" / "Roof" material keys: point them at the theme while building.
            var keepFacade = _mats["Facade"]; var keepRoof = _mats["Roof"];
            _mats["Facade"] = _mats[TM(t, "Facade")];
            _mats["Roof"] = _mats[TM(t, "Roof")];
            try
            {
                // DR-048: no baked walls: RoomsView builds all four (hall doors, windows that give way to rooms) and
                // joins them, with the plots' rooms, to this wing; its open area grows over the plots at runtime.
                var wing = new FacadeCutaway.Wing { name = "Club", openArea = Rect.MinMaxRect(ax0 - 0.5f, -hz - o - 0.5f, hx + o + 0.5f, hz + o + 0.5f) };

                if (t.pitched)
                {
                    // Tiled gable roof over the hall (ridge along x), sitting on the parapet.
                    var pr = GableRoofMesh(new Vector3(0f, h + ParapetHeight + 0.02f, 0f), s.w + 2 * o + 0.8f, s.d + 2 * o + 0.8f, 0.32f * s.d, false);
                    wing.roofs.Add(pr.Save(tr, k + "Roof_Hall", "Roof", castShadows: true));
                }
                else wing.roofs.Add(Roof(tr, k + "Roof_Hall", -hx - o, hx + o, -hz - o, hz + o, h + RoofLift));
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
                hx = s.w / 2f, hz = s.d / 2f, front = s.PlotX0 - 0.25f, // the plot's street edge (room walls stand 0.25 m out)
                // DR-048: the plots on the other sides push the landscape out (rooms' outer walls 0.25 m beyond them).
                south = -s.d / 2f - o - s.PlotNS - 0.25f, north = s.d / 2f + o + s.PlotNS + 0.25f, east = s.w / 2f + o + s.PlotE + 0.25f,
            };
            SiteSign sign = (s.locality, s.layout) switch
            {
                ("crownbay", _) => CrownLandscape(land, flat, solid, p), // REGION-001
                ("village", 1) => ChapelLandscape(land, flat, solid, p),
                ("village", _) => VillageLandscape(land, flat, solid, p),
                ("smalltown", 1) => MarketSquareLandscape(land, flat, solid, p),
                ("suburb", 1) => RetailParkLandscape(land, flat, solid, p),
                ("suburb", _) => SuburbLandscape(land, flat, solid, p),
                ("unitown", 1) => PlayingFieldsLandscape(land, flat, solid, p),
                ("unitown", _) => CampusLandscape(land, flat, solid, p),
                ("city", 1) => TramDepotLandscape(land, flat, solid, p),
                ("city", _) => CityLandscape(land, flat, solid, p),
                _ => SmallTownLandscape(land, flat, solid, p),
            };
            // ROOM-001 step 4 / DR-048: the building plots round the hall are paved (rooms stand on them).
            Flat(flat, "Plot", p.front, p.east, p.south, p.north, "Land_Paving", 0.012f);
            // ART-006: the boxes and quads get UVs in metres so the tileable textures keep their real size.
            MetreUVsUnder(flat);
            MetreUVsUnder(solid);
            MergeSurroundings(flat.gameObject, $"Site_{s.Key}_Flat", 0.08f, castShadows: false);
            MergeSurroundings(solid.gameObject, $"Site_{s.Key}_Solid", 0.1f, castShadows: true);
            return sign;
        }

        static readonly string[] CarModels = { "Car_Hatchback", "Car_Saloon", "Car_Estate" };
        static readonly string[] CarPaints = { "CarBlue", "CarSilver", "CarRed" };
        /// <summary>ART-021 / DR-072: luxury share of this site's street cars (fixed at build time, for a mid-rated club).</summary>
        static float _siteLuxuryShare;

        static void Car(Transform parent, float x, float z, float yaw, int i, float y = 0f)
        {
            bool luxury = (i * 37 + 11) % 100 < _siteLuxuryShare * 100f && HasModel(LuxuryModels[0]);
            if (luxury) PlaceModel(LuxuryModels[i % LuxuryModels.Length], parent, new Vector3(x, GroundTop + y, z), yaw, null, LuxuryPaints[(i / 2 + i) % LuxuryPaints.Length]);
            else PlaceModel(CarModels[i % 3], parent, new Vector3(x, GroundTop + y, z), yaw, null, CarPaints[(i / 3 + i) % 3]);
        }

        static void Flat(Transform flat, string name, float x0, float x1, float z0, float z1, string mat, float lift = 0.005f) =>
            Box(name, flat, new Vector3((x0 + x1) / 2f, GroundTop + lift - 0.005f, (z0 + z1) / 2f), new Vector3(Mathf.Abs(x1 - x0), 0.01f, Mathf.Abs(z1 - z0)), mat, false);

        static void Ground(Transform flat, string mat) =>
            Box("Ground", flat, new Vector3(0f, GroundTop - 0.05f, 0f), new Vector3(170f, 0.1f, 150f), mat, false);

        static void Fence(Transform solid, Vector3 a, Vector3 b)
        {
            var mid = (a + b) / 2f; float len = Vector3.Distance(a, b);
            bool alongZ = Mathf.Abs(b.z - a.z) > Mathf.Abs(b.x - a.x);
            // ART-006: 3 m post-and-rail segments, stretched a little to fit the run exactly.
            int segs = Mathf.Max(1, Mathf.RoundToInt(len / 3f));
            float segLen = len / segs;
            var dir = (b - a).normalized;
            bool placed = false;
            for (int i = 0; i < segs; i++)
            {
                var at = a + dir * (segLen * (i + 0.5f));
                placed |= PlaceModel("Fence_Wood_3m", solid, new Vector3(at.x, GroundTop, at.z), alongZ ? 90f : 0f, new Vector3(segLen / 3f, 1f, 1f)) != null;
            }
            if (placed) return;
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
            // ART-006: window bands with the band texture (u in metres, v once over the band) when the window material
            // is the default; other window materials keep the plain quads.
            bool textured = windowMat == "Land_Window" && _mats.ContainsKey("Land_WindowBand");
            var bands = new MeshBuild();
            int floors = Mathf.Max(1, Mathf.FloorToInt((size.y - firstY - 0.5f) / floorH) + 1);
            for (int f = 0; f < floors; f++)
            {
                float y = GroundTop + firstY + f * floorH + band / 2f;
                if (y + band / 2f > GroundTop + size.y - 0.3f) break;
                foreach (var face in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
                {
                    float half = Mathf.Abs(face.x) > 0.5f ? size.x / 2f : size.z / 2f, len = Mathf.Abs(face.x) > 0.5f ? size.z : size.x;
                    var mid = new Vector3(c.x, y, c.z) + face * (half + 0.02f);
                    if (!textured)
                    {
                        Primitive(PrimitiveType.Quad, "Band", flat, mid, new Vector3(len - 1.2f, band, 1f),
                                  Quaternion.LookRotation(-face, Vector3.up), windowMat, false);
                        continue;
                    }
                    // Whole panes only: the band's length rounded down to 1.5 m steps, centred on the face.
                    float l = Mathf.Max(1.5f, Mathf.Floor((len - 1.2f) / 1.5f) * 1.5f);
                    var along = Vector3.Cross(Vector3.up, face).normalized; // left to right seen from outside
                    var a = mid - along * (l / 2f) - Vector3.up * (band / 2f);
                    var b = mid + along * (l / 2f) - Vector3.up * (band / 2f);
                    bands.QuadUV(a, b, b + Vector3.up * band, a + Vector3.up * band, face,
                                 new Vector2(0f, 0f), new Vector2(l, 0f), new Vector2(l, 1f), new Vector2(0f, 1f));
                }
            }
            if (textured)
            {
                var go = new GameObject("Bands");
                go.transform.SetParent(flat, false);
                go.AddComponent<MeshFilter>().sharedMesh = bands.ToMesh("Bands");
                go.AddComponent<MeshRenderer>().sharedMaterial = _mats["Land_WindowBand"];
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
                // ART-006 roof-top plant on the flat roof.
                PlaceModel("RoofUnits", solid, new Vector3(c.x + size.x * 0.2f, GroundTop + size.y, c.z - size.z * 0.15f), 0f);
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
            House(solid, flat, new Vector3(p.east + 8f, 0f, -45f), 9f, 7f, 5.6f, Vector3.left, "Land_Render", "Land_RoofTile", false, 0, "Farmhouse");
            if (PlaceSiteModel("Barn", solid, new Vector3(p.east + 23f, 0f, -45f), Vector3.forward, 10f, 16f, 7f, null, null) == null)
            {
                Box("Barn", solid, new Vector3(p.east + 23f, GroundTop + 3.5f, -45f), new Vector3(10f, 7f, 16f), "Land_Barn", false);
                GableRoof(solid, "BarnRoof", new Vector3(p.east + 23f, GroundTop + 7f, -45f), 10.6f, 16.6f, 3.4f, true, "Land_RoofSlate");
            }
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
                    if (PlaceModel("Planter_Tree", solid, new Vector3(x, GroundTop, z), 0f) == null)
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

        // ---- DR-047: the second landscape of each locality

        /// <summary>Willow Green chapel hall: the lane runs along the south with cottages beyond it, a village green with
        /// a pond west of the entrance, the old church north-west, allotments east.</summary>
        static SiteSign ChapelLandscape(Transform land, Transform flat, Transform solid, Plot p)
        {
            Ground(flat, "Grass");
            float laneN = p.south - 5f, laneS = laneN - 6f;
            Flat(flat, "Lane", -80f, 80f, laneS, laneN, "Asphalt", 0.01f);
            Flat(flat, "Verge", -80f, 80f, laneN, laneN + 1.5f, "Land_Gravel", 0.008f);
            Flat(flat, "Green", p.front - 34f, p.front - 3f, laneN + 1.5f, p.north + 12f, "Land_FieldGreen", 0.006f);
            Flat(flat, "Pond", p.front - 24f, p.front - 12f, -3f, 6f, "Land_Water", 0.014f);
            Flat(flat, "Path", p.front - 12f, p.front, -1.2f, 1.2f, "Land_Gravel", 0.01f);
            Flat(flat, "PathLane", p.front - 4f, p.front - 2f, laneN, -1.2f, "Land_Gravel", 0.01f);
            int ti = 0, n = 0, ci = 0;
            foreach (var (x, z) in new[] { (-30f, 9f), (-27f, -6f), (-14f, 11f), (-9f, -8f), (-34f, 2f) })
                Tree(solid, new Vector3(p.front + x + 4f, 0f, z), 0.95f, ti++);
            PlaceModel("Bench_Outdoor", solid, new Vector3(p.front - 18f, GroundTop, -4.6f), 0f);
            PlaceModel("Bench_Outdoor", solid, new Vector3(p.front - 18f, GroundTop, 7.6f), 180f);

            // The church: nave with a slate roof, a square tower with a steep cap.
            var cc = new Vector3(p.front - 22f, 0f, p.north + 20f);
            Box("Nave", solid, new Vector3(cc.x, GroundTop + 4f, cc.z), new Vector3(9f, 8f, 20f), "Land_BrickBrown", false);
            GableRoof(solid, "NaveRoof", new Vector3(cc.x, GroundTop + 8f, cc.z), 9.6f, 20.6f, 4.2f, true, "Land_RoofSlate");
            Box("Tower", solid, new Vector3(cc.x, GroundTop + 8f, cc.z - 12.5f), new Vector3(5f, 16f, 5f), "Land_BrickBrown", false);
            GableRoof(solid, "Spire", new Vector3(cc.x, GroundTop + 16f, cc.z - 12.5f), 5.4f, 5.4f, 5f, true, "Land_RoofSlate");
            for (float z = cc.z - 8f; z < cc.z + 9f; z += 3f)
                foreach (var dx in new[] { -4.55f, 4.55f })
                    Box("ChurchWindow", solid, new Vector3(cc.x + dx, GroundTop + 3.5f, z), new Vector3(0.05f, 2.6f, 0.9f), "Land_Window", false);
            for (float x = cc.x - 10f; x <= cc.x + 10f; x += 2.2f)
                for (float z = cc.z - 4f; z <= cc.z + 10f; z += 2.4f)
                    if (Mathf.Abs(x - cc.x) > 5.5f) Box("Gravestone", solid, new Vector3(x, GroundTop + 0.4f, z), new Vector3(0.6f, 0.8f, 0.15f), "Land_Concrete", false);
            Hedge(solid, new Vector3(cc.x - 13f, 0f, cc.z - 16f), new Vector3(cc.x + 13f, 0f, cc.z - 16f));

            // Cottages beyond the lane, facing it; farmhouses north of the club.
            string[] walls = { "Land_Render", "Land_BrickRed", "Land_Render", "Land_BrickYellow" };
            for (float x = -66f; x < 66f; x += 11f)
            {
                House(solid, flat, new Vector3(x, 0f, laneS - 6.5f), 9f, 7f, 5.4f, Vector3.forward, walls[n % 4], n % 2 == 0 ? "Land_RoofTile" : "Land_RoofSlate", false, n, "Farmhouse");
                Hedge(solid, new Vector3(x - 4.5f, 0f, laneS - 1.5f), new Vector3(x + 2.5f, 0f, laneS - 1.5f));
                n++;
            }
            for (float x = p.front + 4f; x < p.east + 30f; x += 13f)
            {
                House(solid, flat, new Vector3(x, 0f, p.north + 11f), 9f, 7f, 5.4f, Vector3.back, walls[(n + 1) % 4], "Land_RoofTile", false, n, "Farmhouse");
                n++;
            }
            // Allotments east: strips of beds behind a fence.
            float ax = p.east + 5f;
            for (int i = 0; i < 8; i++)
                Flat(flat, "Bed", ax + i * 4f, ax + i * 4f + 3f, laneN + 3f, p.north, i % 2 == 0 ? "Land_Field" : "Land_FieldGreen", 0.006f);
            Fence(solid, new Vector3(ax - 1f, 0f, laneN + 2.5f), new Vector3(ax + 33f, 0f, laneN + 2.5f));
            Fence(solid, new Vector3(ax - 1f, 0f, laneN + 2.5f), new Vector3(ax - 1f, 0f, p.north));
            foreach (var x in new[] { -20f, 6f, 30f }) Car(solid, x, laneN - 1.4f, 90f, ci++);
            for (float x = -60f; x < 60f; x += 20f) PlaceModel("LampPost", solid, new Vector3(x, GroundTop, laneN + 0.8f), 180f);
            PlaceModel("BikeRack", solid, new Vector3(p.front - 1.1f, GroundTop, -3.6f), 90f);
            return SiteSignAt(land, solid, new Vector3(p.front - 2.2f, 0f, 3.6f), 90f);
        }

        /// <summary>Millbrook drill hall: a market square with stalls west of the entrance, terraces round it, the
        /// high street beyond, a railway line on an embankment east.</summary>
        static SiteSign MarketSquareLandscape(Transform land, Transform flat, Transform solid, Plot p)
        {
            const float y = GroundTop, top = PavedTop;
            Box("Ground", flat, new Vector3(0f, y - 0.05f, 0f), new Vector3(150f, 0.1f, 130f), "Pavement", false);
            float sq0 = p.front - 26f, roadE = sq0 - 2f, roadW = roadE - 8f;
            Flat(flat, "Square", sq0, p.front, -15f, 15f, "Land_Paving", 0.01f);
            Box("Road", flat, new Vector3((roadE + roadW) / 2f, top - 0.01f, 0f), new Vector3(8f, 0.02f, 130f), "Asphalt", false);
            for (float z = -62f; z < 62f; z += 6f) Box("Dash", flat, new Vector3((roadE + roadW) / 2f, top + 0.003f, z + 1.5f), new Vector3(0.12f, 0.006f, 3f), "White", false);
            // Stalls: tables under striped awnings in two rows.
            int k = 0;
            for (float x = sq0 + 4f; x < p.front - 4f; x += 3.6f)
                foreach (var z in new[] { -6f, 6f })
                {
                    Box("Stall", solid, new Vector3(x, y + 0.45f, z), new Vector3(2.4f, 0.9f, 1.2f), "Wood", false);
                    Box("Awning", solid, new Vector3(x, y + 2.4f, z), new Vector3(2.8f, 0.12f, 1.9f), k++ % 2 == 0 ? "Land_Awning" : "Land_AwningB", false);
                    foreach (var dx in new[] { -1.3f, 1.3f }) Box("Pole", solid, new Vector3(x + dx, y + 1.2f, z + 0.85f), new Vector3(0.06f, 2.4f, 0.06f), "Metal", false);
                }
            // Terraces facing the square (north and south sides), shops on the ground floor; more beyond the road.
            string[] bricks = { "Land_BrickRed", "Land_BrickYellow", "Land_BrickBrown", "Land_Render" };
            int n = 0;
            for (float x = sq0; x < p.front - 2f; x += 5.6f)
            {
                House(solid, flat, new Vector3(x + 2.8f, 0f, 19.5f), 5.4f, 9f, 7f, Vector3.back, bricks[n % 4], "Land_RoofSlate", n % 2 == 0, n); n++;
                House(solid, flat, new Vector3(x + 2.8f, 0f, -19.5f), 5.4f, 9f, 7f, Vector3.forward, bricks[n % 4], "Land_RoofTile", n % 3 == 0, n); n++;
            }
            for (float z = -58f; z < 58f; z += 5.6f) { House(solid, flat, new Vector3(roadW - 7f, 0f, z), 5.4f, 9f, 6.8f, Vector3.right, bricks[n % 4], "Land_RoofSlate", n % 4 == 0, n); n++; }
            for (float x = p.front + 2f; x < p.east + 4f; x += 5.6f) { House(solid, flat, new Vector3(x + 2.8f, 0f, p.north + 8f), 5.4f, 9f, 6.6f, Vector3.back, bricks[n % 4], "Land_RoofSlate", false, n); n++; }
            Flat(flat, "Yard", p.front, p.east + 4f, p.south - 10f, p.south, "Land_Gravel", 0.008f);
            // Railway east: a grass embankment, ballast, two tracks.
            float rx = p.east + 8f;
            Box("Embankment", solid, new Vector3(rx + 5f, y + 0.6f, 0f), new Vector3(14f, 1.2f, 140f), "Grass", false);
            Box("Ballast", solid, new Vector3(rx + 5f, y + 1.25f, 0f), new Vector3(8f, 0.1f, 140f), "Land_Gravel", false);
            foreach (var tx in new[] { rx + 2.3f, rx + 3.7f, rx + 6.3f, rx + 7.7f })
                Box("Rail", solid, new Vector3(tx, y + 1.38f, 0f), new Vector3(0.08f, 0.16f, 140f), "Land_Rail", false);
            Fence(solid, new Vector3(rx - 2.5f, 0f, -65f), new Vector3(rx - 2.5f, 0f, 65f));
            int ti = 0;
            for (float z = -50f; z < 50f; z += 9f) Tree(solid, new Vector3(rx - 1.2f, 0f, z), 0.75f, ti++);
            foreach (var z in new[] { -12f, 12f }) Tree(solid, new Vector3(sq0 + 1.5f, 0f, z), 0.7f, ti++);
            for (float z = -50f; z < 50f; z += 14f) PlaceModel("LampPost", solid, new Vector3(roadE + 0.6f, y, z), 270f);
            int ci = 0;
            foreach (var z in new[] { -40f, -22f, 24f, 38f }) Car(solid, roadE - 1.2f, z, 180f, ci++);
            foreach (var z in new[] { -30f, 10f, 30f }) Car(solid, roadW + 1.2f, z, 0f, ci++);
            PlaceModel("BikeRack", solid, new Vector3(p.front - 1.1f, y, -3.6f), 90f);
            return SiteSignAt(land, solid, new Vector3(p.front - 2.2f, 0f, 3.6f), 90f);
        }

        /// <summary>Kingsmead sports arena: a dual carriageway west, the arena's big car park south, a retail park of
        /// big sheds north and east.</summary>
        static SiteSign RetailParkLandscape(Transform land, Transform flat, Transform solid, Plot p)
        {
            Ground(flat, "Grass");
            float roadE = p.front - 9f, mid1 = roadE - 7f, mid0 = mid1 - 3f, roadW = mid0 - 7f;
            Flat(flat, "Carriageway_E", mid1, roadE, -80f, 80f, "Asphalt", 0.012f);
            Flat(flat, "Carriageway_W", roadW, mid0, -80f, 80f, "Asphalt", 0.012f);
            Hedge(solid, new Vector3((mid0 + mid1) / 2f, 0f, -78f), new Vector3((mid0 + mid1) / 2f, 0f, 78f));
            Flat(flat, "Forecourt", roadE, p.front, p.south, p.north, "Land_Paving", 0.01f);
            int ci = 0, ti = 0;
            foreach (var z in new[] { -50f, -20f, 15f, 44f }) Car(solid, roadE - 2f, z, 180f, ci++);
            foreach (var z in new[] { -35f, 5f, 30f }) Car(solid, roadW + 2f, z, 0f, ci++);
            for (float z = -70f; z < 70f; z += 12f) Tree(solid, new Vector3(roadW - 3f, 0f, z), 0.85f, ti++);

            // Car park south: long rows, lamps, a planted edge.
            float cz1 = p.south - 1f, cz0 = cz1 - 34f, cx0 = roadE, cx1 = p.east + 30f;
            Flat(flat, "CarPark", cx0, cx1, cz0, cz1, "Asphalt", 0.012f);
            for (int r = 0; r < 3; r++)
            {
                float z0 = cz1 - 6f - r * 11f;
                for (float x = cx0 + 2f; x < cx1 - 3f; x += 2.5f)
                {
                    Flat(flat, "Bay", x - 0.05f, x + 0.05f, z0, z0 + 5f, "White", 0.016f);
                    if (((int)(x * 5f) + r) % 3 == 0) Car(solid, x + 1.25f, z0 + 2.5f, r % 2 == 0 ? 0f : 180f, ci++);
                }
                for (float x = cx0 + 8f; x < cx1; x += 16f) PlaceModel("LampPost", solid, new Vector3(x, GroundTop, z0 - 0.8f), 0f);
            }
            Hedge(solid, new Vector3(cx0, 0f, cz0 - 1f), new Vector3(cx1, 0f, cz0 - 1f));
            // Retail sheds: one north, one east (white cladding, a coloured fascia band, a loading yard).
            void Shed(Vector3 c, Vector3 size, string fascia, Vector3 face)
            {
                Building(solid, flat, c, size, "Land_PanelWhite", 6f, "Land_Window", 2f, 1.2f);
                var f = new Vector3(c.x, GroundTop + size.y - 1.2f, c.z) + Vector3.Scale(face, size * 0.5f) + face * 0.06f;
                Box("Fascia", solid, f, Mathf.Abs(face.x) > 0.5f ? new Vector3(0.1f, 1.4f, size.z - 2f) : new Vector3(size.x - 2f, 1.4f, 0.1f), fascia, false);
            }
            Shed(new Vector3((p.front + p.east) / 2f, 0f, p.north + 16f), new Vector3(p.east - p.front + 4f, 9f, 22f), "Land_Awning", Vector3.back);
            Shed(new Vector3(p.east + 22f, 0f, 2f), new Vector3(24f, 8f, 36f), "Land_AwningB", Vector3.left);
            Flat(flat, "Yard", p.east + 3f, p.east + 10f, p.south, p.north + 4f, "Asphalt", 0.012f);
            PlaceModel("BikeRack", solid, new Vector3(p.front - 1.1f, GroundTop, -3.6f), 90f);
            PlaceModel("Bench_Outdoor", solid, new Vector3(p.front - 1.2f, GroundTop, 3.6f), 90f);
            return SiteSignAt(land, solid, new Vector3(roadE + 1.2f, 0f, p.south + 2f), 90f);
        }

        /// <summary>Ashford university sports hall: playing fields with pitches north, a running track south beyond the
        /// service road, halls of residence west across the campus avenue.</summary>
        static SiteSign PlayingFieldsLandscape(Transform land, Transform flat, Transform solid, Plot p)
        {
            Ground(flat, "Grass");
            float aveE = p.front - 10f, aveW = aveE - 7f;
            Flat(flat, "Avenue", aveW, aveE, -80f, 80f, "Asphalt", 0.012f);
            Flat(flat, "Forecourt", aveE, p.front, -7f, 7f, "Land_Paving", 0.01f);
            int ti = 0, ci = 0;
            for (float z = -70f; z < 70f; z += 9f) { Tree(solid, new Vector3(aveE + 1.5f, 0f, z), 0.85f, ti++); Tree(solid, new Vector3(aveW - 1.5f, 0f, z + 4f), 0.85f, ti++); }
            // Halls of residence: three tall blocks west.
            foreach (var z in new[] { -32f, 0f, 32f })
                Building(solid, flat, new Vector3(aveW - 14f, 0f, z), new Vector3(12f, 18f, 24f), z == 0f ? "Land_BrickRed" : "Land_BrickYellow", 3f);
            // Pitches north: two football pitches with white lines.
            void Pitch(float x0, float x1, float z0, float z1)
            {
                Flat(flat, "Pitch", x0, x1, z0, z1, "Land_FieldGreen", 0.008f);
                Flat(flat, "Line", x0 + 1f, x1 - 1f, z0 + 1f, z0 + 1.1f, "White", 0.012f);
                Flat(flat, "Line", x0 + 1f, x1 - 1f, z1 - 1.1f, z1 - 1f, "White", 0.012f);
                Flat(flat, "Line", x0 + 1f, x0 + 1.1f, z0 + 1f, z1 - 1f, "White", 0.012f);
                Flat(flat, "Line", x1 - 1.1f, x1 - 1f, z0 + 1f, z1 - 1f, "White", 0.012f);
                Flat(flat, "Line", (x0 + x1) / 2f - 0.05f, (x0 + x1) / 2f + 0.05f, z0 + 1f, z1 - 1f, "White", 0.012f);
            }
            Pitch(p.front + 2f, p.front + 50f, p.north + 6f, p.north + 38f);
            Pitch(p.east + 6f, p.east + 40f, -18f, 22f);
            Fence(solid, new Vector3(p.front, 0f, p.north + 4f), new Vector3(p.east + 4f, 0f, p.north + 4f));
            // Service road and a running track south.
            float roadN = p.south - 5f, roadS = roadN - 6f;
            Flat(flat, "ServiceRoad", aveE, 80f, roadS, roadN, "Asphalt", 0.012f);
            foreach (var x in new[] { -8f, 4f, 22f }) Car(solid, x, roadN - 1.3f, 90f, ci++);
            float tz1 = roadS - 4f, tz0 = tz1 - 40f, tx0 = p.front - 4f, tx1 = tx0 + 80f;
            Flat(flat, "Track", tx0, tx1, tz0, tz1, "Land_Track", 0.01f);
            Flat(flat, "Infield", tx0 + 8f, tx1 - 8f, tz0 + 8f, tz1 - 8f, "Land_FieldGreen", 0.014f);
            for (int lane = 1; lane < 6; lane++)
            {
                float d = lane * 1.25f;
                Flat(flat, "Lane", tx0 + d, tx1 - d, tz1 - d - 0.04f, tz1 - d + 0.04f, "White", 0.016f);
                Flat(flat, "Lane", tx0 + d, tx1 - d, tz0 + d - 0.04f, tz0 + d + 0.04f, "White", 0.016f);
            }
            for (float x = p.front; x < p.east + 30f; x += 18f) PlaceModel("LampPost", solid, new Vector3(x, GroundTop, roadN + 0.8f), 180f);
            for (int i = 0; i < 5; i++) PlaceModel("BikeRack", solid, new Vector3(p.front - 1.5f - i * 1.4f, GroundTop, -5.6f), 0f);
            PlaceModel("Bench_Outdoor", solid, new Vector3(p.front - 4f, GroundTop, 5.6f), 180f);
            return SiteSignAt(land, solid, new Vector3(aveE + 1.5f, 0f, -8.5f), 90f);
        }

        /// <summary>Central tram shed: a street with tram tracks west, a railway viaduct on brick arches north, old
        /// low warehouses south, a canal with a towpath east.</summary>
        static SiteSign TramDepotLandscape(Transform land, Transform flat, Transform solid, Plot p)
        {
            Ground(flat, "Land_Paving");
            float roadE = p.front - 6f, roadW = roadE - 12f, cx = (roadE + roadW) / 2f;
            Flat(flat, "Street", roadW, roadE, -80f, 80f, "Asphalt", 0.012f);
            foreach (var tx in new[] { cx - 2.2f, cx - 0.8f, cx + 0.8f, cx + 2.2f })
                Flat(flat, "TramRail", tx - 0.05f, tx + 0.05f, -80f, 80f, "Land_Rail", 0.016f);
            // Tram tracks curve into the shed's forecourt (straight stubs).
            foreach (var tz in new[] { -0.7f, 0.7f }) Flat(flat, "Spur", roadE, p.front, tz - 0.05f, tz + 0.05f, "Land_Rail", 0.016f);
            for (float z = -70f; z < 70f; z += 14f)
                Box("TramPole", solid, new Vector3(roadE + 0.4f, GroundTop + 3.5f, z), new Vector3(0.18f, 7f, 0.18f), "Metal", false);
            Box("Wire", solid, new Vector3(cx, GroundTop + 6.3f, 0f), new Vector3(0.03f, 0.03f, 160f), "Metal", false);
            int ci = 0, ti = 0;
            foreach (var z in new[] { -38f, -10f, 26f }) Car(solid, roadW + 1.3f, z, 0f, ci++);
            // Brick terraces west of the street (old city blocks).
            for (float z = -66f; z < 66f; z += 16f)
                Building(solid, flat, new Vector3(roadW - 10f, 0f, z), new Vector3(14f, 13f + (Mathf.Abs(z) % 3f) * 2f, 14f), (int)z % 2 == 0 ? "Land_BrickBrown" : "Land_BrickRed", 3.6f);
            // Railway viaduct north: brick piers carrying a deck, a train-height parapet.
            float vz = p.north + 9f;
            Box("ViaductDeck", solid, new Vector3(0f, GroundTop + 7.4f, vz), new Vector3(170f, 1.2f, 9f), "Land_BrickBrown", false);
            foreach (var dz in new[] { -4.3f, 4.3f }) Box("ViaductParapet", solid, new Vector3(0f, GroundTop + 8.5f, vz + dz), new Vector3(170f, 1f, 0.4f), "Land_BrickBrown", false);
            for (float x = -82f; x <= 82f; x += 9f) Box("Pier", solid, new Vector3(x, GroundTop + 3.4f, vz), new Vector3(2f, 6.8f, 9f), "Land_BrickBrown", false);
            Flat(flat, "Underpass", -80f, 80f, vz - 4.5f, vz + 4.5f, "Asphalt", 0.012f);
            // Old warehouses south: long low sheds with saw-tooth roofs.
            for (float x = p.front; x < p.east + 30f; x += 18f)
            {
                var c = new Vector3(x + 8f, 0f, p.south - 13f);
                Building(solid, flat, c, new Vector3(16f, 7f, 18f), "Land_BrickRed", 3.5f, "Land_Window", 2f, 1.8f);
                for (float dz = -7.5f; dz < 9f; dz += 5f) GableRoof(solid, "SawTooth", new Vector3(c.x, GroundTop + 7f, c.z + dz), 16.4f, 4.6f, 1.6f, false, "Land_RoofSlate");
            }
            Flat(flat, "Yard", p.front, p.east, p.south - 3f, p.south, "Land_Paving", 0.012f);
            // Canal east with a towpath, bollards and trees.
            float kx = p.east + 6f;
            Flat(flat, "Towpath", p.east + 1f, kx, -80f, vz - 5f, "Land_Gravel", 0.01f);
            Flat(flat, "Canal", kx, kx + 10f, -80f, vz - 5f, "Land_Water", 0.004f);
            Box("CanalEdge", solid, new Vector3(kx - 0.15f, GroundTop + 0.1f, (vz - 5f - 80f) / 2f), new Vector3(0.3f, 0.2f, vz - 5f + 80f), "Land_Concrete", false);
            for (float z = -60f; z < vz - 8f; z += 10f) Tree(solid, new Vector3(kx + 13f, 0f, z), 0.8f, ti++);
            for (float z = -50f; z < vz - 8f; z += 12f) PlaceModel("LampPost", solid, new Vector3(kx - 0.8f, GroundTop, z), 90f);
            PlaceModel("BikeRack", solid, new Vector3(p.front - 1.1f, GroundTop, -3.6f), 90f);
            return SiteSignAt(land, solid, new Vector3(p.front - 2.4f, 0f, 4.5f), 90f);
        }

        /// <summary>A terraced or detached house / shop: body, gable roof (ridge along the street), windows and a door on the
        /// street face; shops get a shopfront and an awning.</summary>
        static void House(Transform solid, Transform flat, Vector3 c, float width, float depth, float height, Vector3 face,
                          string wallMat, string roofMat, bool shop, int i, string model = null)
        {
            // ART-006: the real models when imported (terrace / shop with A/B variants, detached house, farmhouse),
            // scaled to this house's size; the box blockout below otherwise.
            model ??= shop ? (i % 2 == 0 ? "Shop_Terrace" : "Shop_Terrace_B")
                    : width >= 8f ? "House_Detached" : (i % 2 == 0 ? "House_Terrace" : "House_Terrace_B");
            if (PlaceSiteModel(model, solid, c, face, width, depth, height, wallMat, roofMat) != null) return;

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

        /// <summary>ART-006 model sizes: width × depth and wall height (eaves) as delivered.</summary>
        static readonly Dictionary<string, Vector3> SiteModelSize = new Dictionary<string, Vector3>
        {
            { "House_Terrace", new Vector3(5.4f, 6.6f, 9f) }, { "House_Terrace_B", new Vector3(5.4f, 6.6f, 9f) },
            { "Shop_Terrace", new Vector3(5.8f, 7f, 9f) }, { "Shop_Terrace_B", new Vector3(5.8f, 7f, 9f) },
            { "House_Detached", new Vector3(10f, 6.2f, 8f) }, { "Farmhouse", new Vector3(9f, 5.6f, 7f) },
            { "Barn", new Vector3(10f, 7f, 16f) },
        };

        /// <summary>
        /// Places an ART-006 building model centred on <paramref name="c"/>, its street face towards
        /// <paramref name="face"/>, scaled to width × height × depth (small stretches only), with the wall colour and
        /// roof material swapped in. Null if the model isn't imported.
        /// </summary>
        static GameObject PlaceSiteModel(string model, Transform parent, Vector3 c, Vector3 face, float width, float depth, float height,
                                         string wallMat, string roofMat)
        {
            if (!SiteModelSize.TryGetValue(model, out var size)) return null;
            float yaw = Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg;
            var go = PlaceModel(model, parent, new Vector3(c.x, GroundTop, c.z), yaw);
            if (go == null) return null;
            // The FBX root carries Blender's axes (−90° about x): turn the wanted width / height / depth stretch into the
            // root's own axes.
            var want = new Vector3(width / size.x, height / size.y, depth / size.z);
            var rootRot = Quaternion.Inverse(Quaternion.Euler(0f, yaw, 0f)) * go.transform.localRotation;
            float Axis(Vector3 e) { var d = rootRot * e; return Mathf.Abs(d.x) * want.x + Mathf.Abs(d.y) * want.y + Mathf.Abs(d.z) * want.z; }
            go.transform.localScale = Vector3.Scale(go.transform.localScale, new Vector3(Axis(Vector3.right), Axis(Vector3.up), Axis(Vector3.forward)));
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.name.EndsWith("_Wall") && wallMat != null) r.sharedMaterial = _mats[wallMat];
                else if (roofMat != null && (r.name.EndsWith("_Land_RoofSlate") || r.name.EndsWith("_Land_RoofTile"))) r.sharedMaterial = _mats[roofMat];
            }
            return go;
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
            // ROOM-001 step 4: the plot (rooms are built at runtime: people and rooms use these probes).
            for (float x = s.PlotX0 + 0.75f; x < -hx - FacadeT; x += 1.5f)
                for (float z = -hz + 0.75f; z < hz; z += 1.5f)
                    foreach (var y in new[] { 0.3f, 1.3f, 2.5f })
                        pts.Add(new Vector3(x, y, z));
            foreach (var sp in SiteSidePlots(s)) // DR-048
                for (float x = sp.origin.x + 0.75f; x < sp.origin.x + sp.plot.width; x += 1.5f)
                    for (float z = sp.origin.y + 0.75f; z < sp.origin.y + sp.plot.depth; z += 1.5f)
                        foreach (var y in new[] { 0.3f, 1.3f, 2.5f })
                            pts.Add(new Vector3(x, y, z));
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
