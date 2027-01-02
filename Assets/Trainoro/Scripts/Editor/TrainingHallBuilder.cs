using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Trainoro.EditorTools
{
    /// <summary>
    /// Builds the table tennis training hall blockout procedurally, plus the placeable equipment
    /// (prefabs, EquipmentDefinitions, catalog). Courts are no longer part of the hall: the player
    /// buys and places them; the hall starts with one starter court.
    /// Menu: Trainoro/Build Training Hall. Re-running replaces the previous build.
    /// Walls and ceiling are inward-facing quads (two-sided shadows) so the
    /// orbit camera can look in from outside while the interior stays lit correctly.
    /// </summary>
    public static partial class TrainingHallBuilder
    {
        // ---- Hall dimensions (metres) ----
        const float HallLength = 22f;   // X
        const float HallWidth = 14f;    // Z
        const float HallHeight = 6f;
        const float SportsFloorLength = 20f;
        const float SportsFloorWidth = 12f;

        // ---- Court / table (ITTF) ----
        const float CourtLength = 9f;
        const float CourtWidth = 5f;
        const float TableLength = 2.74f;
        const float TableWidth = 1.525f;
        const float TableHeight = 0.76f;
        const float TableThickness = 0.03f;
        const float NetHeight = 0.1525f;
        const float NetOverhang = 0.1525f;
        const float BarrierLength = 1.5f; // 3 grid cells
        const float BarrierHeight = 0.75f;

        const string MaterialFolder = "Assets/Trainoro/Materials";
        const string RootName = "TrainingHall";
        const string VolumeProfilePath = "Assets/Settings/SampleSceneProfile.asset";

        static Dictionary<string, Material> _mats;

        /// <summary>
        /// Regenerates equipment prefabs, definitions and shop icons only, using the existing material assets as they
        /// are (the full build rewrites material settings). Adds missing materials for new equipment.
        /// </summary>
        [MenuItem("Trainoro/Update Equipment (keeps materials and scene)")]
        public static void UpdateEquipment()
        {
            LoadMaterials();
            var catalog = BuildEquipment();
            Debug.Log($"[Trainoro] Equipment updated: {catalog.items.Count} items.");
        }

        static void LoadMaterials()
        {
            EnsureFolder(MaterialFolder);
            _mats = new Dictionary<string, Material>();
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { MaterialFolder }))
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (mat != null) _mats[mat.name] = mat;
            }
            foreach (var kv in NewEquipmentMaterials())
                if (!_mats.ContainsKey(kv.Key)) _mats[kv.Key] = kv.Value();
            AssetDatabase.SaveAssets();
        }

        /// <summary>Materials introduced after the first build (created on demand, never overwritten by UpdateEquipment).</summary>
        static Dictionary<string, System.Func<Material>> NewEquipmentMaterials() => new Dictionary<string, System.Func<Material>>
        {
            ["LoungeFabric"] = () => Mat("LoungeFabric", new Color(0.12f, 0.42f, 0.45f), 0.15f),
            ["Screen"] = () => Mat("Screen", new Color(0.05f, 0.08f, 0.12f), 0.8f, 0f, false, new Color(0.2f, 0.45f, 0.8f) * 0.8f),
        };

        [MenuItem("Trainoro/Build Training Hall")]
        public static void Build()
        {
            CreateMaterials();

            var existing = GameObject.Find(RootName);
            if (existing != null) Undo.DestroyObjectImmediate(existing);

            var root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Build Training Hall");

            BuildShell(Child("Shell", root.transform));
            BuildFurniture(Child("Furniture", root.transform));
            BuildLighting(Child("Lighting", root.transform));
            ApplyHallKit(root.transform); // M6 ART-001: modular walls/ceiling over the blockout colliders (no-op without the kit)
            SetupUpgradeVisuals(root.transform);

            var catalog = BuildEquipment();
            var hall = root.AddComponent<TrainingHallView>();
            hall.definition = GetOrCreateDefinition();
            ConfigureHallGrid(hall, catalog);

            SetupEnvironment();
            SetupCamera();
            SetupGameSystems(hall, catalog);
            ConfigureRoomPlot(root, BuildRoomKit()); // ROOM-001: rooms on a building plot (was the fixed ART-003 annex)
            SetupBakedLighting();      // M6 step 8: baked LED panels, probes, settings (run Trainoro → Bake Lighting to bake)

            var scene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!string.IsNullOrEmpty(scene.path))
            {
                EditorSceneManager.SaveScene(scene);
                AddSceneToBuildSettings(scene.path);
            }
            Selection.activeGameObject = root;
            Debug.Log("[Trainoro] Training hall built. Run Trainoro → Bake Lighting for the lightmaps.");
        }

        // ------------------------------------------------------------------ Tycoon setup

        const string DefinitionPath = "Assets/Trainoro/Data/TrainingHallDefinition.asset";

        /// <summary>Which parts of the hall unlock at which level (paths relative to the root).</summary>
        static void SetupUpgradeVisuals(Transform root)
        {
            // Courts, benches and baskets are placed by the player (equipment); only branding is level-gated.
            Unlock(root, "Furniture/ClubBanner", 5);
        }

        static void Unlock(Transform root, string path, int level)
        {
            var t = root.Find(path);
            if (t == null) { Debug.LogWarning($"[Trainoro] Upgrade visual not found: {path}"); return; }
            t.gameObject.AddComponent<UpgradeLevelVisual>().minLevel = level;
        }

        static FacilityDefinition GetOrCreateDefinition()
        {
            var def = AssetDatabase.LoadAssetAtPath<FacilityDefinition>(DefinitionPath);
            if (def != null)
            {
                // M3a: pre-happiness assets have table-slot levels and no visitor prices: refresh to the new defaults.
                bool stale = def.levels == null || def.levels.Count == 0 || def.happiness == null ||
                             def.levels.Exists(l => l.visitPricePerVisit <= 0 || l.visitorDemand <= 0f ||
                                                    (l.unlocks != null && l.unlocks.Contains("table slot")));
                if (stale)
                {
                    def.ApplyDefaults();
                    EditorUtility.SetDirty(def);
                    AssetDatabase.SaveAssets();
                    Debug.Log("[Trainoro] Facility definition refreshed to M3a defaults (no table limit, visitors, happiness).");
                }
                return def;
            }
            EnsureFolder("Assets/Trainoro/Data");
            def = ScriptableObject.CreateInstance<FacilityDefinition>();
            def.ApplyDefaults();
            AssetDatabase.CreateAsset(def, DefinitionPath);
            AssetDatabase.SaveAssets();
            return def;
        }

        // ------------------------------------------------------------------ Equipment (M2)

        const string PrefabFolder = "Assets/Trainoro/Prefabs/Equipment";
        const string EquipmentDataFolder = "Assets/Trainoro/Data/Equipment";
        const string CatalogPath = "Assets/Trainoro/Data/EquipmentCatalog.asset";

        const float MiniTableLength = 1.8f, MiniTableWidth = 0.9f;

        static EquipmentCatalog BuildEquipment()
        {
            EnsureFolder(PrefabFolder);
            EnsureFolder(EquipmentDataFolder);

            // Three distinct full-size models so the tiers read at a glance (KI-028); mini keeps the rollaway look.
            // M6 (ART-002): Blender models when present in Art/Models/Equipment, else the procedural blockout.
            var tableClub = SavePrefab("Table_Club", t =>
            {
                if (!TryBuildFromModel(t, "Table_Club")) BuildTable(t, TableLength, TableWidth, TableStyle.Club);
                AddObstacle(t.gameObject, new Vector3(0, TableHeight / 2f, 0), new Vector3(TableLength, TableHeight, TableWidth));
            });
            var tableTraining = SavePrefab("Table_Training", t =>
            {
                if (!TryBuildFromModel(t, "Table_Training")) BuildTable(t, TableLength, TableWidth, TableStyle.Training);
                AddObstacle(t.gameObject, new Vector3(0, TableHeight / 2f, 0), new Vector3(TableLength, TableHeight, TableWidth));
            });
            var tableCompetition = SavePrefab("Table_Competition", t =>
            {
                if (!TryBuildFromModel(t, "Table_Competition")) BuildTable(t, TableLength, TableWidth, TableStyle.Competition);
                AddObstacle(t.gameObject, new Vector3(0, TableHeight / 2f, 0), new Vector3(TableLength, TableHeight, TableWidth));
            });
            var tableMini = SavePrefab("Table_Mini", t =>
            {
                if (!TryBuildFromModel(t, "Table_Mini")) BuildTable(t, MiniTableLength, MiniTableWidth, TableStyle.Training);
                AddObstacle(t.gameObject, new Vector3(0, TableHeight / 2f, 0), new Vector3(MiniTableLength, TableHeight, MiniTableWidth));
            });
            var barrier = BarrierPrefab();
            var desk = SavePrefab("ScorerDesk", t =>
            {
                if (!TryBuildFromModel(t, "ScorerDesk", yaw: 0f))
                {
                    var d = Child("Desk", t);
                    BuildScoreboard(d, new Vector2(1f, 1f));
                    d.localPosition = Vector3.zero;
                    d.localRotation = Quaternion.identity;
                }
                AddObstacle(t.gameObject, new Vector3(0, 0.37f, 0), new Vector3(0.75f, 0.74f, 0.45f));
            });
            var bench = SavePrefab("Bench", t =>
            {
                if (!TryBuildFromModel(t, "Bench")) BuildBench(t);
                AddObstacle(t.gameObject, new Vector3(0, 0.22f, 0), new Vector3(2.2f, 0.44f, 0.4f));
            });
            var basket = SavePrefab("BallBasket", t =>
            {
                if (!TryBuildFromModel(t, "BallBasket")) BuildBasket(t);
                AddObstacle(t.gameObject, new Vector3(0, 0.45f, 0), new Vector3(0.5f, 0.9f, 0.5f));
            });
            var lounge = SavePrefab("Lounge", t =>
            {
                if (!TryBuildFromModel(t, "Lounge")) BuildLounge(t);
                AddObstacle(t.gameObject, new Vector3(0, 0.4f, 0.1f), new Vector3(3.4f, 0.8f, 0.6f));
            });

            // BUILD-004 court add-ons: Codex robot (ART-004; exported with the table side along +X, so no turn); the court
            // basket reuses the ball-basket model. Its hopper balls use the shared orange Ball material like the rally ball.
            var robot = SavePrefab("BallRobot", t => { if (!TryBuildFromModel(t, "BallRobot", yaw: 0f)) BuildRobot(t); });
            var courtBasket = SavePrefab("CourtBasket", t =>
            {
                if (!TryBuildFromModel(t, "BallBasket")) BuildBasket(t);
                AddObstacle(t.gameObject, new Vector3(0, 0.45f, 0), new Vector3(0.5f, 0.9f, 0.5f));
            });

            var colours = new List<Material> { _mats["TableTop"], _mats["TableTop_Green"], _mats["TableTop_Black"] };
            var colourNames = new List<string> { "Blue", "Green", "Black" };
            var full = new Vector2Int(6, 4);   // 3 × 2 m incl. a little clearance
            // Play zones per space tier (optimal / medium / small), DR-013.
            var fullZone = new[] { new Vector2Int(14, 8), new Vector2Int(12, 7), new Vector2Int(10, 6) }; // 7×4 / 6×3.5 / 5×3 m
            var mini = new Vector2Int(4, 2);    // 2 × 1 m
            var miniZone = new[] { new Vector2Int(10, 6), new Vector2Int(9, 5), new Vector2Int(8, 4) };   // 5×3 / 4.5×2.5 / 4×2 m

            // Footprints in 0.5 m cells. Economy values apply on first creation only; tune them in the assets afterwards.
            var items = new List<EquipmentDefinition>
            {
                Table("table_club", "Club table", "Solid club table for everyday training.", 400, 1, 1f, 1f, full, fullZone, tableClub, colours, colourNames),
                Table("table_training", "Training table", "Stiffer top and truer bounce: members pay a little more.", 700, 2, 1.1f, 1f, full, fullZone, tableTraining, colours, colourNames),
                Table("table_competition", "Competition table", "Thick 25 mm top. The best training and fees.", 1200, 3, 1.25f, 1f, full, fullZone, tableCompetition, colours, colourNames),
                Table("table_mini", "Mini table", "1.8 × 0.9 m table for juniors and beginners. Needs less space.", 180, 1, 0.9f, 0.5f, mini, miniZone, tableMini, colours, colourNames),
                Equip("barrier", "Separator", "1.5 m court barrier. Drag to build a line.", 25, new Vector2Int(3, 1), 1, EquipmentCategory.Separator, barrier),
                Comfort(Equip("scorer_desk", "Scorer's desk", "Umpire desk with a flip scoreboard.", 60, new Vector2Int(2, 2), 1, EquipmentCategory.Furniture, desk), 0.5f),
                Waiting(Comfort(Equip("bench", "Spectator bench", "Seating for parents and waiting players. 4 waiting places.", 120, new Vector2Int(5, 1), 2, EquipmentCategory.Furniture, bench), 1f), 4),
                Comfort(Equip("ball_basket", "Ball basket", "Multiball basket on a stand.", 150, new Vector2Int(2, 2), 3, EquipmentCategory.Furniture, basket), 1f),
                Addon(Equip("ball_robot", "Ball robot", "Serves balls from the table end so players drill strokes alone. +20 % training on its court.", 800, new Vector2Int(1, 1), 2, EquipmentCategory.Addon, robot), AddonSlot.Robot, 0.20f, 0.5f),
                Addon(Equip("court_basket", "Court basket", "Multiball basket beside the table: less time chasing balls. +5 % training on its court.", 120, new Vector2Int(1, 1), 1, EquipmentCategory.Addon, courtBasket), AddonSlot.Basket, 0.05f, 0.5f),
                Seats(Waiting(Comfort(Equip("lounge", "Waiting lounge", "Sofa and TV corner. 8 waiting places: members above the optimal number wait happier.", 450, new Vector2Int(7, 2), 2, EquipmentCategory.Furniture, lounge), 1.5f), 8), 0.08f, 0.15f, 2.6f),
            };

            var catalog = AssetDatabase.LoadAssetAtPath<EquipmentCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<EquipmentCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }
            // The legacy court_ittf kit is no longer sold (saves convert it, DR-012). BUILD-010: the room furniture stays in
            // the one catalogue, after the hall's equipment.
            foreach (var d in catalog.items) if (d != null && d.id != null && d.id.StartsWith("room.") && !items.Contains(d)) items.Add(d);
            catalog.items = items;
            foreach (var d in items) ShopCatalog.ApplyShared(d, items);
            EditorUtility.SetDirty(catalog);
            GenerateIcons(items);
            AssetDatabase.SaveAssets();
            return catalog;
        }

        const string IconFolder = "Assets/Trainoro/Art/Icons";
        const int IconSize = 512;

        /// <summary>
        /// Renders each item's prefab (3/4 view, transparent background) into Art/Icons/Icon_&lt;id&gt;.png and assigns
        /// it as the shop picture. Uses a temporary camera and light far below the hall; nothing stays in the scene.
        /// </summary>
        static void GenerateIcons(List<EquipmentDefinition> items)
        {
            EnsureFolder(IconFolder);
            var rt = new RenderTexture(IconSize, IconSize, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var camGo = new GameObject("IconCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.enabled = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0, 0, 0, 0);
            cam.allowHDR = false;
            cam.allowMSAA = true;
            cam.fieldOfView = 28f;
            cam.targetTexture = rt;
            var lightGo = new GameObject("IconLight");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 0.9f;
            light.shadows = LightShadows.None;
            lightGo.transform.rotation = Quaternion.Euler(45f, -35f, 0f);
            var origin = new Vector3(0f, -500f, 0f);
            var tex = new Texture2D(IconSize, IconSize, TextureFormat.RGBA32, false);
            try
            {
                foreach (var def in items)
                {
                    if (def == null || def.prefab == null) continue;
                    int variants = def.IsColorable ? def.colorOptions.Count : 1;
                    def.colorIcons = new List<Sprite>();
                    for (int v = 0; v < variants; v++)
                    {
                    var go = (GameObject)PrefabUtility.InstantiatePrefab(def.prefab);
                    go.transform.position = origin;
                    if (def.IsColorable)
                        foreach (var c in go.GetComponentsInChildren<ColorableRenderer>(true)) c.Apply(def.colorOptions[v]);
                    var renderers = go.GetComponentsInChildren<Renderer>();
                    if (renderers.Length == 0) { Object.DestroyImmediate(go); continue; }
                    var bounds = renderers[0].bounds;
                    foreach (var r in renderers) bounds.Encapsulate(r.bounds);

                    var dir = new Vector3(0.75f, 0.85f, def.IsRoomItem ? 1f : -1f).normalized; // room items face +Z (ROOM-002)
                    float radius = bounds.extents.magnitude;
                    float dist = radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.02f;
                    cam.transform.position = bounds.center + dir * dist;
                    cam.transform.LookAt(bounds.center);
                    cam.nearClipPlane = Mathf.Max(0.01f, dist - radius * 2f);
                    cam.farClipPlane = dist + radius * 2f;
                    cam.Render();

                    var prev = RenderTexture.active;
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, IconSize, IconSize), 0, 0);
                    tex.Apply();
                    RenderTexture.active = prev;
                    Object.DestroyImmediate(go);

                    string path = def.IsColorable
                        ? $"{IconFolder}/Icon_{def.id}_{def.ColorName(v).ToLowerInvariant()}.png"
                        : $"{IconFolder}/Icon_{def.id}.png";
                    System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                    var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                    importer.textureType = TextureImporterType.Sprite;
                    importer.alphaIsTransparency = true;
                    importer.mipmapEnabled = false;
                    importer.maxTextureSize = IconSize;
                    importer.SaveAndReimport();
                    var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                    if (def.IsColorable) def.colorIcons.Add(sprite);
                    if (v == 0) def.icon = sprite;
                    }
                    EditorUtility.SetDirty(def);
                }
            }
            finally
            {
                cam.targetTexture = null;
                Object.DestroyImmediate(camGo);
                Object.DestroyImmediate(lightGo);
                Object.DestroyImmediate(tex);
                rt.Release();
                Object.DestroyImmediate(rt);
            }
        }

        static EquipmentDefinition Table(string id, string name, string description, int price, int minLevel, float quality,
                                         float capacityFactor, Vector2Int footprint, Vector2Int[] zones, GameObject prefab,
                                         List<Material> colours, List<string> colourNames)
        {
            var def = Equip(id, name, description, price, footprint, minLevel, EquipmentCategory.Table, prefab, d =>
            {
                d.quality = quality;
                d.capacityFactor = capacityFactor;
            });
            def.zoneOptimal = zones[0];
            def.zoneMedium = zones[1];
            def.zoneSmall = zones[2];
            def.colorOptions = new List<Material>(colours);
            def.colorNames = new List<string>(colourNames);
            // Blue = base price, Green +10 %, Black +20 % (set once; tune in the asset afterwards).
            if (def.colorPriceFactors == null || def.colorPriceFactors.Count != colours.Count)
                def.colorPriceFactors = new List<float> { 1f, 1.1f, 1.2f };
            EditorUtility.SetDirty(def);
            return def;
        }

        /// <summary>
        /// Creates the definition on first build (name, price, level and <paramref name="onCreate"/> values are then
        /// tuned in the asset); always refreshes structural data: category, footprint, prefab.
        /// </summary>
        static EquipmentDefinition Equip(string id, string displayName, string description, int price, Vector2Int footprint,
                                         int minLevel, EquipmentCategory category, GameObject prefab,
                                         System.Action<EquipmentDefinition> onCreate = null)
        {
            string path = $"{EquipmentDataFolder}/Equipment_{id}.asset";
            var def = AssetDatabase.LoadAssetAtPath<EquipmentDefinition>(path);
            if (def == null)
            {
                def = ScriptableObject.CreateInstance<EquipmentDefinition>();
                def.id = id;
                def.displayName = displayName;
                def.description = description;
                def.price = price;
                def.unlockStep = minLevel;
                onCreate?.Invoke(def);
                AssetDatabase.CreateAsset(def, path);
            }
            def.category = category;
            def.footprint = footprint;
            def.prefab = prefab;
            EditorUtility.SetDirty(def);
            return def;
        }

        /// <summary>Sets comfort the first time (0 = never tuned); keeps later tuning.</summary>
        const string ModelFolder = "Assets/Trainoro/Art/Models/Equipment";
        static readonly string[] ModelMaterialKeys = { "City", "TableTop", "White", "Metal", "Rubber", "Net", "Wood", "LoungeFabric", "Screen", "Barrier", "Ball", "Banner" };

        /// <summary>
        /// Instantiates the Blender model (one child mesh per material, named &lt;Model&gt;_&lt;Material&gt;) under
        /// <paramref name="t"/> and maps each part to the shared project material by its name suffix; the TableTop part
        /// stays colourable. Returns false when the model doesn't exist yet (procedural fallback).
        /// </summary>
        /// <param name="yaw">Turn around Y. Blender's Unity FBX export arrives rotated 180° (Blender +Y → Unity −Z), so the
        /// default 180 makes Blender +X/+Y = Unity +X/+Z (lounge back at +Z like the blockout). The scorer's desk was
        /// modelled facing −Y, which already matches the blockout desk facing +Z, so it passes 0.</param>
        static bool TryBuildFromModel(Transform t, string modelName, float yaw = 180f)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelFolder}/{modelName}.fbx");
            if (model == null) return false;
            var inst = (GameObject)Object.Instantiate(model, t);
            inst.name = modelName + "_Model";
            inst.transform.localPosition = Vector3.zero;
            // Keep the file's own root rotation (ART-004's FBX carries the Blender axis conversion on its root).
            inst.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * model.transform.localRotation;
            foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true))
            {
                string key = null;
                foreach (var k in ModelMaterialKeys) if (r.name.EndsWith("_" + k)) key = k;
                if (key == null || !_mats.TryGetValue(key, out var mat))
                {
                    Debug.LogWarning($"[Trainoro] {modelName}: part '{r.name}' has no known material suffix; kept as is.");
                    continue;
                }
                r.sharedMaterial = mat;
                if (key == "TableTop") r.gameObject.AddComponent<ColorableRenderer>();
            }
            return true;
        }

        /// <summary>Waiting places for overflow members (HAP-006); set once, tune in the asset afterwards.</summary>
        /// <summary>
        /// Where people sit (M6 sofa fix): the sitting pose puts the feet ~0.2 m in front of the seat point, so deep seats
        /// move it forward (Person.SitAhead adds 0.22 m). Lounge: 0.08 m forward, 2.6 m of cushions centred 0.15 m from the footprint centre (TV at the other
        /// end; the model is turned 180° by the builder). Set once, tune in the asset afterwards.
        /// </summary>
        static EquipmentDefinition Seats(EquipmentDefinition def, float forward, float alongOffset, float length)
        {
            if (def.seatForward == 0f && def.seatAlongOffset == 0f && def.seatLength == 0f)
            {
                def.seatForward = forward; def.seatAlongOffset = alongOffset; def.seatLength = length;
                EditorUtility.SetDirty(def);
            }
            return def;
        }

        static EquipmentDefinition Waiting(EquipmentDefinition def, int places)
        {
            if (def.waitingPlaces <= 0) { def.waitingPlaces = places; EditorUtility.SetDirty(def); }
            return def;
        }

        /// <summary>BUILD-004: the slot always; training bonus and comfort the first time only (keeps later tuning).</summary>
        static EquipmentDefinition Addon(EquipmentDefinition def, AddonSlot slot, float trainingBonus, float comfort)
        {
            def.addonSlot = slot;
            if (def.trainingBonus <= 0f) def.trainingBonus = trainingBonus;
            if (def.comfort <= 0f) def.comfort = comfort;
            EditorUtility.SetDirty(def);
            return def;
        }

        static EquipmentDefinition Comfort(EquipmentDefinition def, float comfort)
        {
            if (def.comfort <= 0f) { def.comfort = comfort; EditorUtility.SetDirty(def); }
            return def;
        }

        const string MeshFolder = "Assets/Trainoro/Art/Meshes";

        static GameObject SavePrefab(string name, System.Action<Transform> build, bool castShadows = true)
        {
            var go = new GameObject(name);
            build(go.transform);
            MergeByMaterial(go, name, castShadows);
            // Placed at runtime and movable: no static batching flags.
            foreach (var tr in go.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(tr.gameObject, 0);
            go.AddComponent<PlacedItemView>();
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabFolder}/{name}.prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }

        /// <summary>
        /// Mobile draw calls: replaces the many primitive parts of an equipment prefab by one combined mesh per
        /// material (saved under Art/Meshes), keeps the colourable part marked, and swaps the per-part colliders for one
        /// box collider around the whole item (selection raycasts). A table goes from 34 renderers to ~5.
        /// </summary>
        /// <param name="lightmapUVs">
        /// Static, baked parts (hall kit, annex): generate a fresh lightmap UV set on the merged mesh. CombineMeshes copies
        /// each module's own 0–1 lightmap UVs, which overlap once merged and bake garbage (M6 step 8).
        /// </param>
        static void MergeByMaterial(GameObject root, string name, bool castShadows, bool addCollider = true, bool lightmapUVs = false)
        {
            var groups = new Dictionary<Material, List<CombineInstance>>();
            var colourable = new HashSet<Material>();
            var toWorld = root.transform.worldToLocalMatrix;
            bool hadBounds = false;
            var bounds = new Bounds();
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var mr = mf.GetComponent<MeshRenderer>();
                if (mr == null || mf.sharedMesh == null) continue;
                var mat = mr.sharedMaterial;
                if (mf.GetComponent<ColorableRenderer>() != null) colourable.Add(mat);
                if (!groups.TryGetValue(mat, out var list)) groups[mat] = list = new List<CombineInstance>();
                list.Add(new CombineInstance { mesh = mf.sharedMesh, transform = toWorld * mf.transform.localToWorldMatrix });
                var b = mr.bounds;
                b = new Bounds(root.transform.InverseTransformPoint(b.center), b.size);
                if (!hadBounds) { bounds = b; hadBounds = true; } else bounds.Encapsulate(b);
            }
            if (groups.Count == 0) return;

            // Remove the old parts (renderers, primitive colliders); keep components on the root (obstacles).
            for (int i = root.transform.childCount - 1; i >= 0; i--) Object.DestroyImmediate(root.transform.GetChild(i).gameObject);
            foreach (var c in root.GetComponents<Collider>()) Object.DestroyImmediate(c);

            EnsureFolder(MeshFolder);
            int n = 0;
            foreach (var kv in groups)
            {
                string path = $"{MeshFolder}/{name}_{n++}.asset";
                // Rebuild an existing asset in place through the Mesh API: CopySerialized only replaced the saved data and
                // left the editor's GPU copy stale (seen in M6: new table models drew the old procedural shapes).
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                bool isNew = mesh == null;
                if (isNew) mesh = new Mesh();
                mesh.Clear();
                mesh.name = System.IO.Path.GetFileNameWithoutExtension(path); // must match the asset file name
                int verts = 0;
                foreach (var ci in kv.Value) verts += ci.mesh.vertexCount;
                mesh.indexFormat = verts > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
                mesh.CombineMeshes(kv.Value.ToArray(), true, true);
                mesh.RecalculateBounds();
                if (lightmapUVs) Unwrapping.GenerateSecondaryUVSet(mesh); // Unity's default unwrap settings
                mesh.UploadMeshData(false);
                if (isNew) AssetDatabase.CreateAsset(mesh, path);
                else EditorUtility.SetDirty(mesh);

                var part = new GameObject($"Mesh_{kv.Key.name}");
                part.transform.SetParent(root.transform, false);
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = part.AddComponent<MeshRenderer>();
                r.sharedMaterial = kv.Key;
                r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                if (colourable.Contains(kv.Key)) part.AddComponent<ColorableRenderer>();
            }
            if (!addCollider) return;
            var box = root.AddComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = bounds.size;
        }

        /// <summary>People are small: agent radius 0.25 m so 0.5 m gaps between items stay walkable.</summary>
        /// <summary>M6: skinned bodies (CharacterBuilder output, CHAR-002). Missing art leaves the list empty → capsules.</summary>
        public static void AssignCharacters(ClubLifeDirector life)
        {
            var list = new System.Collections.Generic.List<ClubLifeDirector.CharacterBodyAsset>();
            foreach (var name in CharacterBuilder.Bodies)
            {
                string wears = CharacterBuilder.BaseOf(name) ?? name; // CHAR-011: a look wears its base body's clothes
                if (CharacterBuilder.IsCoachBody(name)) wears = name; // CHAR-012: ... a coach's are in their own picture
                string dir = $"Assets/Trainoro/Art/Characters/{wears}/{wears}_";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Trainoro/Prefabs/Characters/{name}.prefab");
                if (prefab == null) continue;
                list.Add(new ClubLifeDirector.CharacterBodyAsset
                {
                    prefab = prefab,
                    coachBody = CharacterBuilder.IsCoachBody(name),
                    coachRole = CharacterBuilder.CoachRoleOf(name),
                    member = AssetDatabase.LoadAssetAtPath<Material>(dir + "Member.mat"),
                    visitor = AssetDatabase.LoadAssetAtPath<Material>(dir + "Visitor.mat"),
                    squad = AssetDatabase.LoadAssetAtPath<Material>(dir + "Squad.mat"),
                    coach = AssetDatabase.LoadAssetAtPath<Material>(dir + "Coach.mat"),
                    staffBody = CharacterBuilder.IsStaffBody(name),
                    hallStaff = CharacterBuilder.HallJobOf(name).HasValue, // CHAR-008 / SYS-002
                    hallJob = CharacterBuilder.HallJobOf(name) ?? StaffJob.Reception,
                    female = CharacterBuilder.IsFemaleBody(name),
                    staff = AssetDatabase.LoadAssetAtPath<Material>(dir + "Staff.mat"),
                    kits = System.Array.FindAll(System.Array.ConvertAll(CharacterBuilder.Kits,
                        k => AssetDatabase.LoadAssetAtPath<Material>(dir + "Kit_" + k.name + ".mat")), m => m != null),
                });
            }
            life.characters = list.ToArray();
            life.characterController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Trainoro/Art/Animations/People.controller");
        }

        static void ConfigureNavMeshAgent()
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/NavMeshAreas.asset");
            if (assets == null || assets.Length == 0) return;
            var so = new SerializedObject(assets[0]);
            var settings = so.FindProperty("m_Settings");
            if (settings == null || settings.arraySize == 0) return;
            var s0 = settings.GetArrayElementAtIndex(0);
            s0.FindPropertyRelative("agentRadius").floatValue = 0.25f;
            s0.FindPropertyRelative("agentHeight").floatValue = 1.8f;
            s0.FindPropertyRelative("agentClimb").floatValue = 0.25f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void AddObstacle(GameObject go, Vector3 center, Vector3 size)
        {
            var o = go.AddComponent<UnityEngine.AI.NavMeshObstacle>();
            o.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
            o.center = center;
            o.size = size;
            o.carving = true;
            o.carveOnlyStationary = true;
        }

        /// <summary>Grid covers the hall floor with a 0.5 m wall margin; the west door keeps a 2 × 2 m clearance.</summary>
        static void ConfigureHallGrid(TrainingHallView hall, EquipmentCatalog catalog)
        {
            hall.gridOrigin = new Vector3(-HallLength / 2f + 0.5f, 0f, -HallWidth / 2f + 0.5f);
            hall.gridSize = new Vector2Int(Mathf.RoundToInt((HallLength - 1f) / HallLayout.CellSize),
                                           Mathf.RoundToInt((HallWidth - 1f) / HallLayout.CellSize));
            int doorZ = Mathf.RoundToInt((HallWidth / 2f - 0.5f) / HallLayout.CellSize); // grid row of z = 0
            hall.blockedAreas = new List<GridRect> { new GridRect(0, doorZ - 2, 4, 4) };
            // Starter court in the north-west (x -9.5..-0.5, z 1..6), clear of the entrance: club table + 16 separators.
            hall.starterItems = new List<TrainingHallView.StarterItem>();
            foreach (var piece in CourtKitLayout.Expand(2, doorZ + 2, 0))
                hall.starterItems.Add(new TrainingHallView.StarterItem
                {
                    equipment = catalog.Find(piece.equipmentId),
                    cell = new Vector2Int(piece.x, piece.y),
                    rotation = piece.rotation,
                });
            hall.zoneMaterial = _mats["ZoneOptimal"];
            hall.zoneMediumMaterial = _mats["ZoneMedium"];
            hall.zoneSmallMaterial = _mats["ZoneSmall"];
        }

        static void SetupGameSystems(TrainingHallView hall, EquipmentCatalog catalog)
        {
            var systems = GameObject.Find("GameSystems");
            if (systems == null)
            {
                systems = new GameObject("GameSystems");
                Undo.RegisterCreatedObjectUndo(systems, "Game Systems");
            }
            // Pre-M1 scenes carried GameClock/Economy singletons; those scripts no longer exist.
            int removed = GameObjectUtility.RemoveMonoBehavioursWithMissingScript(systems);
            if (removed > 0) Debug.Log($"[Trainoro] Removed {removed} missing script(s) from GameSystems.");

            var boot = systems.GetComponent<GameBootstrap>();
            if (boot == null) boot = systems.AddComponent<GameBootstrap>();
            var ui = systems.GetComponent<TrainingHallUI>();
            if (ui == null) ui = systems.AddComponent<TrainingHallUI>();
            var build = systems.GetComponent<BuildModeController>();
            if (build == null) build = systems.AddComponent<BuildModeController>();
            var buildUi = systems.GetComponent<BuildUI>();
            if (buildUi == null) buildUi = systems.AddComponent<BuildUI>();
            var life = systems.GetComponent<ClubLifeDirector>();
            if (life == null) life = systems.AddComponent<ClubLifeDirector>();
            life.skinMaterial = _mats["Skin"];
            life.memberShirt = _mats["ShirtMember"];
            life.visitorShirt = _mats["ShirtVisitor"];
            life.batMaterial = _mats["BatRubber"];
            life.ballMaterial = _mats["Ball"];
            AssignCharacters(life);
            EditorUtility.SetDirty(life);
            ConfigureNavMeshAgent();

            build.ghostValid = _mats["GhostValid"];
            build.ghostMedium = _mats["GhostMedium"];
            build.ghostSmall = _mats["GhostSmall"];
            build.ghostInvalid = _mats["GhostInvalid"];
            build.zoneOptimal = _mats["ZoneOptimal"];
            build.zoneMedium = _mats["ZoneMedium"];
            build.zoneSmall = _mats["ZoneSmall"];
            build.selectionMaterial = _mats["SelectionMarker"];
            ui.hall = hall;
            ui.build = build;
            boot.ui = ui;
            boot.build = build;
            boot.buildUI = buildUi;
            boot.life = life;
            boot.catalog = catalog;
            EditorUtility.SetDirty(boot);
        }

        // ------------------------------------------------------------------ Shell

        static void BuildShell(Transform shell)
        {
            float hx = HallLength / 2f, hz = HallWidth / 2f, h = HallHeight;

            // Exterior ground + wooden base floor + sports floor (split for per-object light limits)
            Box("Ground", shell, new Vector3(0, -0.11f, 0), new Vector3(60, 0.02f, 60), "Ground");
            Box("BaseFloor", shell, new Vector3(0, -0.05f, 0), new Vector3(HallLength, 0.1f, HallWidth), "Wood");
            var floor = Child("SportsFloor", shell);
            float fx = SportsFloorLength / 4f, fz = SportsFloorWidth / 4f;
            int n = 0;
            foreach (var sx in new[] { -1, 1 })
                foreach (var sz in new[] { -1, 1 })
                    Box($"FloorTile_{++n}", floor, new Vector3(sx * fx, 0.005f, sz * fz),
                        new Vector3(SportsFloorLength / 2f, 0.01f, SportsFloorWidth / 2f), "SportsFloor");

            var walls = Child("Walls", shell);
            // North wall (z+), facing -Z
            WallQuad("Wall_North", walls, new Vector3(0, h / 2, hz), HallLength, h, Vector3.back, "Wall");
            WallQuad("Wainscot_North", walls, new Vector3(0, 0.6f, hz - 0.01f), HallLength, 1.2f, Vector3.back, "Wainscot");
            // East wall (x+), facing -X
            WallQuad("Wall_East", walls, new Vector3(hx, h / 2, 0), HallWidth, h, Vector3.left, "Wall");
            WallQuad("Wainscot_East", walls, new Vector3(hx - 0.01f, 0.6f, 0), HallWidth, 1.2f, Vector3.left, "Wainscot");

            // West wall (x-) with door opening at z = 0
            const float doorW = 2.2f, doorH = 2.5f;
            float segW = (HallWidth - doorW) / 2f;
            float segC = doorW / 2f + segW / 2f;
            WallQuad("Wall_West_A", walls, new Vector3(-hx, h / 2, -segC), segW, h, Vector3.right, "Wall");
            WallQuad("Wall_West_B", walls, new Vector3(-hx, h / 2, segC), segW, h, Vector3.right, "Wall");
            WallQuad("Wall_West_Lintel", walls, new Vector3(-hx, doorH + (h - doorH) / 2, 0), doorW, h - doorH, Vector3.right, "Wall");
            WallQuad("Wainscot_West_A", walls, new Vector3(-hx + 0.01f, 0.6f, -segC), segW, 1.2f, Vector3.right, "Wainscot");
            WallQuad("Wainscot_West_B", walls, new Vector3(-hx + 0.01f, 0.6f, segC), segW, 1.2f, Vector3.right, "Wainscot");
            var door = Child("DoorFrame", walls);
            Box("Jamb_L", door, new Vector3(-hx, doorH / 2, -doorW / 2 - 0.05f), new Vector3(0.2f, doorH, 0.1f), "Metal");
            Box("Jamb_R", door, new Vector3(-hx, doorH / 2, doorW / 2 + 0.05f), new Vector3(0.2f, doorH, 0.1f), "Metal");
            Box("Head", door, new Vector3(-hx, doorH + 0.05f, 0), new Vector3(0.2f, 0.1f, doorW + 0.2f), "Metal");
            var leaf = Box("DoorLeaf", door, Vector3.zero, new Vector3(0.05f, doorH - 0.05f, doorW / 2f - 0.02f), "Wood");
            // Leaf hinged at the -z jamb, opened ~70 degrees into the hall
            leaf.transform.localRotation = Quaternion.Euler(0, 70f, 0);
            Box("DoorLeaf_Closed", door, new Vector3(-hx, (doorH - 0.05f) / 2f, doorW / 4f), new Vector3(0.05f, doorH - 0.05f, doorW / 2f - 0.02f), "Wood");
            leaf.transform.localPosition = new Vector3(-hx, (doorH - 0.05f) / 2f, -doorW / 2f)
                                           + leaf.transform.localRotation * new Vector3(0, 0, (doorW / 2f - 0.02f) / 2f);

            // South wall (z-) with window band 1.2 - 4.0 m
            const float winBottom = 1.2f, winTop = 4.0f;
            WallQuad("Wall_South_Lower", walls, new Vector3(0, winBottom / 2, -hz), HallLength, winBottom, Vector3.forward, "Wainscot");
            WallQuad("Wall_South_Upper", walls, new Vector3(0, winTop + (h - winTop) / 2, -hz), HallLength, h - winTop, Vector3.forward, "Wall");
            var windows = Child("Windows", walls);
            var glass = WallQuad("Glass", windows, new Vector3(0, (winBottom + winTop) / 2, -hz), HallLength, winTop - winBottom, Vector3.forward, "Glass");
            glass.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            Box("Sill", windows, new Vector3(0, winBottom, -hz + 0.08f), new Vector3(HallLength, 0.04f, 0.18f), "Metal");
            Box("Transom", windows, new Vector3(0, winTop, -hz), new Vector3(HallLength, 0.08f, 0.1f), "Metal");
            int mullions = 11;
            for (int i = 0; i <= mullions; i++)
            {
                float x = -hx + i * (HallLength / mullions);
                Box($"Mullion_{i}", windows, new Vector3(x, (winBottom + winTop) / 2, -hz),
                    new Vector3(0.1f, winTop - winBottom, 0.1f), "Metal");
            }

            // Ceiling (faces down) + skirting
            WallQuad("Ceiling", shell, new Vector3(0, h, 0), HallLength, HallWidth, Vector3.down, "Ceiling");
        }

        // ------------------------------------------------------------------ Courts

        /// <summary>Table of the given size centred on the origin, long side along X. The top follows the item colour.</summary>
        enum TableStyle { Club, Training, Competition }

        static void BuildTable(Transform t, float length, float width, TableStyle style)
        {
            float hl = length / 2f, hw = width / 2f, top = TableHeight;
            float thickness = style == TableStyle.Competition ? 0.045f : style == TableStyle.Club ? 0.022f : TableThickness;

            var topGo = Box("Top", t, new Vector3(0, top - thickness / 2, 0), new Vector3(length, thickness, width), "TableTop");
            topGo.AddComponent<ColorableRenderer>();

            // Lines (2 cm edges, 1 cm centre: the real 3 mm is less than a pixel on a phone), raised 0.2 mm above the top
            var lines = Child("Lines", t);
            float ly = top + 0.0012f;
            const float lh = 0.002f;
            Box("Side_L", lines, new Vector3(0, ly, hw - 0.01f), new Vector3(length, lh, 0.02f), "White", false);
            Box("Side_R", lines, new Vector3(0, ly, -hw + 0.01f), new Vector3(length, lh, 0.02f), "White", false);
            Box("End_A", lines, new Vector3(hl - 0.01f, ly, 0), new Vector3(0.02f, lh, width), "White", false);
            Box("End_B", lines, new Vector3(-hl + 0.01f, ly, 0), new Vector3(0.02f, lh, width), "White", false);
            Box("Centre", lines, new Vector3(0, ly, 0), new Vector3(length - 0.04f, lh, 0.01f), "White", false);

            var frame = Child("Undercarriage", t);
            if (style == TableStyle.Club) BuildClubUndercarriage(frame, length, width, top - thickness);
            else if (style == TableStyle.Competition) BuildCompetitionUndercarriage(frame, length, width, top - thickness);
            else BuildRollawayUndercarriage(frame, length, width, top - thickness);

            BuildNet(t, top, hw, style == TableStyle.Competition ? 0.04f : 0.025f);
        }

        /// <summary>Club: four slim corner legs on flat feet, light apron — simple and cheap-looking.</summary>
        static void BuildClubUndercarriage(Transform frame, float length, float width, float underTop)
        {
            float hl = length / 2f, hw = width / 2f;
            Box("Apron_L", frame, new Vector3(0, underTop - 0.025f, hw - 0.06f), new Vector3(length - 0.1f, 0.05f, 0.02f), "Metal", false);
            Box("Apron_R", frame, new Vector3(0, underTop - 0.025f, -hw + 0.06f), new Vector3(length - 0.1f, 0.05f, 0.02f), "Metal", false);
            float legH = underTop - 0.02f;
            int leg = 0;
            foreach (var x in new[] { -hl + 0.12f, hl - 0.12f })
                foreach (var z in new[] { -hw + 0.12f, hw - 0.12f })
                {
                    Box($"Leg_{++leg}", frame, new Vector3(x, 0.02f + legH / 2, z), new Vector3(0.035f, legH, 0.035f), "Metal");
                    Box($"Foot_{leg}", frame, new Vector3(x, 0.01f, z), new Vector3(0.08f, 0.02f, 0.08f), "Rubber", false);
                }
        }

        /// <summary>Competition: red branded skirt along both sides, two dark A-frame leg panels with wide feet.</summary>
        static void BuildCompetitionUndercarriage(Transform frame, float length, float width, float underTop)
        {
            float hw = width / 2f;
            Box("Skirt_L", frame, new Vector3(0, underTop - 0.07f, hw - 0.02f), new Vector3(length - 0.06f, 0.14f, 0.015f), "Banner", false);
            Box("Skirt_R", frame, new Vector3(0, underTop - 0.07f, -hw + 0.02f), new Vector3(length - 0.06f, 0.14f, 0.015f), "Banner", false);
            foreach (var x in new[] { -0.3f * length, 0.3f * length })
            {
                float panelH = underTop - 0.1f;
                Box($"LegPanel_{x:0.00}", frame, new Vector3(x, 0.08f + panelH / 2, 0), new Vector3(0.09f, panelH, width - 0.55f), "Rubber");
                Box($"Foot_{x:0.00}", frame, new Vector3(x, 0.04f, 0), new Vector3(0.5f, 0.08f, width - 0.25f), "Rubber", false);
            }
            Box("Spine", frame, new Vector3(0, 0.45f, 0), new Vector3(0.6f * length, 0.08f, 0.08f), "Metal", false);
        }

        /// <summary>Training / mini: rollaway frame — 8 legs, cross braces, castors.</summary>
        static void BuildRollawayUndercarriage(Transform frame, float length, float width, float underTop)
        {
            float hw = width / 2f;
            float apronY = underTop - 0.03f;
            Box("Apron_L", frame, new Vector3(0, apronY, hw - 0.12f), new Vector3(length - 0.2f, 0.06f, 0.03f), "Metal", false);
            Box("Apron_R", frame, new Vector3(0, apronY, -hw + 0.12f), new Vector3(length - 0.2f, 0.06f, 0.03f), "Metal", false);
            float legH = apronY - 0.08f;
            int leg = 0;
            foreach (var x in new[] { -0.42f * length, -0.09f * length, 0.09f * length, 0.42f * length })
            {
                foreach (var z in new[] { -hw + 0.15f, hw - 0.15f })
                {
                    Box($"Leg_{++leg}", frame, new Vector3(x, 0.08f + legH / 2, z), new Vector3(0.045f, legH, 0.045f), "Metal");
                    Cylinder($"Castor_{leg}", frame, new Vector3(x, 0.04f, z), new Vector3(0.07f, 0.015f, 0.07f),
                        Quaternion.Euler(90, 0, 0), "Rubber");
                }
                Box($"Brace_{x:0.00}", frame, new Vector3(x, 0.25f, 0), new Vector3(0.03f, 0.03f, width - 0.3f), "Metal", false);
            }
        }

        static void BuildNet(Transform t, float top, float hw, float postSize)
        {
            float width = hw * 2f;
            var net = Child("Net", t);
            float netZ = hw + NetOverhang;
            float netW = width + 2 * NetOverhang; // 1.83 m
            Box("Mesh", net, new Vector3(0, top + NetHeight / 2, 0), new Vector3(0.004f, NetHeight, netW), "Net");
            Box("TopTape", net, new Vector3(0, top + NetHeight - 0.0075f, 0), new Vector3(0.006f, 0.015f, netW), "White", false);
            foreach (var s in new[] { -1, 1 })
            {
                Box($"Post_{(s > 0 ? "L" : "R")}", net, new Vector3(0, top + NetHeight / 2, s * netZ), new Vector3(postSize, NetHeight + 0.01f, postSize), "Metal", false);
                Box($"Clamp_{(s > 0 ? "L" : "R")}", net, new Vector3(0, top - 0.02f, s * (hw + 0.04f)), new Vector3(0.05f, 0.06f, 0.1f), "Metal", false);
            }
        }

        static GameObject BarrierPrefab()
        {
            return SavePrefab("Barrier", t =>
            {
                if (!TryBuildFromModel(t, "Barrier")) Barrier(t, "Panel", Vector3.zero, 0f);
                AddObstacle(t.gameObject, new Vector3(0, BarrierHeight / 2f, 0), new Vector3(BarrierLength, BarrierHeight, 0.1f));
            }, castShadows: false); // thin panels: shadows cost a lot on mobile (16 per court) for little visual gain
        }

        static void Barrier(Transform parent, string name, Vector3 pos, float yRot)
        {
            var b = Child(name, parent);
            b.localPosition = pos;
            b.localRotation = Quaternion.Euler(0, yRot, 0);
            Box("Panel", b, new Vector3(0, BarrierHeight / 2 + 0.02f, 0), new Vector3(BarrierLength - 0.02f, BarrierHeight - 0.04f, 0.03f), "Barrier");
            Box("Stripe", b, new Vector3(0, BarrierHeight - 0.12f, 0), new Vector3(BarrierLength - 0.04f, 0.04f, 0.032f), "White", false);
            foreach (var s in new[] { -1, 1 })
                Box($"Foot_{s}", b, new Vector3(s * (BarrierLength / 2f - 0.15f), 0.015f, 0), new Vector3(0.04f, 0.03f, 0.35f), "Rubber", false);
        }

        static void BuildScoreboard(Transform t, Vector2 c)
        {
            // Umpire-side table on the outer long side, facing the table
            float outer = Mathf.Sign(c.y);
            t.localPosition = new Vector3(0, 0, outer * (TableWidth / 2f + 0.9f));
            t.localRotation = Quaternion.Euler(0, outer > 0 ? 180f : 0f, 0);
            Box("Desk", t, new Vector3(0, 0.7f, 0), new Vector3(0.7f, 0.03f, 0.4f), "Wood");
            foreach (var x in new[] { -0.3f, 0.3f })
                foreach (var z in new[] { -0.15f, 0.15f })
                    Box($"Leg_{x}_{z}", t, new Vector3(x, 0.345f, z), new Vector3(0.03f, 0.69f, 0.03f), "Metal", false);
            var board = Child("FlipBoard", t);
            board.localPosition = new Vector3(0, 0.715f, 0);
            board.localRotation = Quaternion.Euler(-15f, 0, 0);
            Box("Body", board, new Vector3(0, 0.13f, 0), new Vector3(0.4f, 0.26f, 0.04f), "Rubber", false);
            Box("Score_A", board, new Vector3(-0.1f, 0.14f, 0.021f), new Vector3(0.15f, 0.18f, 0.005f), "White", false);
            Box("Score_B", board, new Vector3(0.1f, 0.14f, 0.021f), new Vector3(0.15f, 0.18f, 0.005f), "Banner", false);
        }

        // ------------------------------------------------------------------ Furniture

        static void BuildFurniture(Transform f)
        {
            // Club banner on the east wall (unlocks at level 5)
            float hx = HallLength / 2f;
            var banner = Child("ClubBanner", f);
            WallQuad("Banner", banner, new Vector3(hx - 0.02f, 4.2f, 0), 6f, 1.6f, Vector3.left, "Banner");
            WallQuad("Stripe", banner, new Vector3(hx - 0.025f, 3.65f, 0), 6f, 0.12f, Vector3.left, "White");
        }

        /// <summary>2.2 m bench centred on the origin, long side along X.</summary>
        static void BuildBench(Transform bench)
        {
            Box("Seat", bench, new Vector3(0, 0.44f, 0), new Vector3(2.2f, 0.04f, 0.38f), "Wood");
            foreach (var lx in new[] { -0.95f, 0.95f })
                Box($"Leg_{lx}", bench, new Vector3(lx, 0.21f, 0), new Vector3(0.05f, 0.42f, 0.34f), "Metal", false);
        }

        /// <summary>
        /// Waiting lounge, 3.5 × 1 m, centred on the origin: 2.6 m sofa (seat on the centre line, facing −Z like a bench)
        /// and a small TV on a stand at the +X end.
        /// </summary>
        static void BuildLounge(Transform t)
        {
            Box("Seat", t, new Vector3(-0.15f, 0.21f, 0.05f), new Vector3(2.6f, 0.42f, 0.75f), "LoungeFabric");
            Box("Back", t, new Vector3(-0.15f, 0.55f, 0.36f), new Vector3(2.6f, 0.5f, 0.16f), "LoungeFabric");
            Box("ArmL", t, new Vector3(-1.5f, 0.32f, 0.08f), new Vector3(0.16f, 0.64f, 0.8f), "LoungeFabric", false);
            Box("ArmR", t, new Vector3(1.2f, 0.32f, 0.08f), new Vector3(0.16f, 0.64f, 0.8f), "LoungeFabric", false);
            for (int i = 0; i < 4; i++)
                Box($"Foot_{i}", t, new Vector3(i < 2 ? -1.5f : 1.2f, 0.03f, i % 2 == 0 ? -0.25f : 0.4f), new Vector3(0.06f, 0.06f, 0.06f), "Metal", false);
            Box("TvStand", t, new Vector3(1.62f, 0.45f, 0.2f), new Vector3(0.06f, 0.9f, 0.06f), "Metal", false);
            Box("TvFoot", t, new Vector3(1.62f, 0.02f, 0.2f), new Vector3(0.3f, 0.04f, 0.3f), "Metal", false);
            var tv = Box("Tv", t, new Vector3(1.62f, 1.0f, 0.2f), new Vector3(0.08f, 0.42f, 0.7f), "Screen", false);
            tv.transform.localRotation = Quaternion.Euler(0f, -25f, 0f);
        }

        /// <summary>Ball basket on a stand, centred on the origin.</summary>
        /// <summary>
        /// BUILD-004 placeholder ball robot (~0.45 m) for the table top's end: clamp base, column, ball hopper and a head
        /// whose nozzle points along +X (the view turns it to face the far end). Replaced by a Codex model later.
        /// </summary>
        static void BuildRobot(Transform r)
        {
            Box("Clamp", r, new Vector3(0f, 0.02f, 0f), new Vector3(0.22f, 0.04f, 0.3f), "Rubber", false);
            Box("ClampLip", r, new Vector3(-0.13f, -0.03f, 0f), new Vector3(0.04f, 0.1f, 0.3f), "Rubber", false); // hooks over the table end (local −X = the end edge after the view turns it 180°)
            Cylinder("Column", r, new Vector3(-0.02f, 0.14f, 0f), new Vector3(0.05f, 0.1f, 0.05f), Quaternion.identity, "Metal", false);
            Box("Head", r, new Vector3(-0.02f, 0.26f, 0f), new Vector3(0.12f, 0.09f, 0.11f), "Rubber", false);
            Cylinder("Nozzle", r, new Vector3(0.06f, 0.26f, 0f), new Vector3(0.035f, 0.05f, 0.035f), Quaternion.Euler(0f, 0f, 90f), "Metal", false);
            Cylinder("Hopper", r, new Vector3(-0.04f, 0.38f, 0f), new Vector3(0.26f, 0.07f, 0.26f), Quaternion.identity, "White", false);
            Balls(r, new Vector3(-0.04f, 0.45f, 0f), 0.1f, 14, 7);
        }

        static void BuildBasket(Transform basket)
        {
            Cylinder("Bowl", basket, new Vector3(0, 0.75f, 0), new Vector3(0.45f, 0.12f, 0.45f), Quaternion.identity, "Metal");
            Box("Pole", basket, new Vector3(0, 0.33f, 0), new Vector3(0.03f, 0.66f, 0.03f), "Metal", false);
            Cylinder("Foot", basket, new Vector3(0, 0.02f, 0), new Vector3(0.4f, 0.02f, 0.4f), Quaternion.identity, "Rubber", false);
            Balls(basket, new Vector3(0, 0.86f, 0), 0.19f, 40, 2);
        }

        static void Balls(Transform parent, Vector3 center, float radius, int count, int seed, bool flat = false)
        {
            var g = Child("Balls", parent);
            var rng = new System.Random(seed);
            for (int i = 0; i < count; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float r = Mathf.Sqrt((float)rng.NextDouble()) * radius;
                float y = flat ? 0f : (float)rng.NextDouble() * 0.05f;
                var p = center + new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                var ball = Primitive(PrimitiveType.Sphere, $"Ball_{i}", g, p, Vector3.one * 0.04f, Quaternion.identity, "Ball", false);
                ball.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        // ------------------------------------------------------------------ Lighting

        /// <summary>
        /// M6 step 8: the hall is lit by baked LED panels + the sun (LightingBuilder, <see cref="SetupBakedLighting"/>);
        /// the old realtime court spots / fill light and emissive panel quads are gone. Only the root stays here.
        /// </summary>
        static void BuildLighting(Transform l) { }

        static void SetupEnvironment()
        {
            // Sun through the south windows
            Light sun = null;
            foreach (var lt in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (lt.type == LightType.Directional) { sun = lt; break; }
            if (sun == null)
            {
                var go = new GameObject("Directional Light");
                Undo.RegisterCreatedObjectUndo(go, "Sun");
                sun = go.AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            sun.transform.rotation = Quaternion.Euler(32f, 20f, 0f);
            sun.intensity = 1.6f;
            sun.color = new Color(1f, 0.95f, 0.85f);
            sun.shadows = LightShadows.Soft;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.42f, 0.44f, 0.48f);
            RenderSettings.ambientEquatorColor = new Color(0.34f, 0.32f, 0.3f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.14f, 0.12f);

            if (Object.FindFirstObjectByType<Volume>() == null)
            {
                var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
                if (profile != null)
                {
                    var vgo = new GameObject("Global Volume");
                    Undo.RegisterCreatedObjectUndo(vgo, "Volume");
                    var vol = vgo.AddComponent<Volume>();
                    vol.isGlobal = true;
                    vol.sharedProfile = profile;
                }
            }
        }

        static void SetupCamera()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                Undo.RegisterCreatedObjectUndo(go, "Camera");
                cam = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
            }
            cam.fieldOfView = 50f;
            cam.nearClipPlane = 0.05f;

            var orbit = cam.GetComponent<OrbitCameraController>();
            if (orbit == null) orbit = Undo.AddComponent<OrbitCameraController>(cam.gameObject);
            orbit.focusPoint = new Vector3(0, 0.8f, 0);
            orbit.focusBoundsMin = new Vector2(-HallLength / 2f + 1f, -HallWidth / 2f + 1f);
            orbit.focusBoundsMax = new Vector2(HallLength / 2f - 1f, HallWidth / 2f - 1f);
            orbit.yaw = 25f;
            orbit.pitch = 38f;
            orbit.distance = 20f;
            orbit.maxDistance = 32f;

            var rot = Quaternion.Euler(orbit.pitch, orbit.yaw, 0);
            cam.transform.SetPositionAndRotation(orbit.focusPoint - rot * Vector3.forward * orbit.distance, rot);
        }

        static void AddSceneToBuildSettings(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (scenes.Exists(s => s.path == path)) return;
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ------------------------------------------------------------------ Materials

        static void CreateMaterials()
        {
            EnsureFolder(MaterialFolder);
            _mats = new Dictionary<string, Material>
            {
                ["Ground"] = Mat("Ground", new Color(0.36f, 0.37f, 0.36f), 0.1f),
                ["Wood"] = Mat("Wood", new Color(0.62f, 0.43f, 0.26f), 0.45f),
                ["SportsFloor"] = Mat("SportsFloor", new Color(0.48f, 0.13f, 0.1f), 0.35f),
                ["Wall"] = Mat("Wall", new Color(0.84f, 0.82f, 0.78f), 0.15f),
                ["Wainscot"] = Mat("Wainscot", new Color(0.11f, 0.15f, 0.24f), 0.25f),
                ["Ceiling"] = Mat("Ceiling", new Color(0.88f, 0.88f, 0.88f), 0.05f),
                ["TableTop"] = Mat("TableTop", new Color(0.06f, 0.2f, 0.48f), 0.35f),
                ["White"] = Mat("White", new Color(0.95f, 0.95f, 0.95f), 0.3f),
                ["Metal"] = Mat("Metal", new Color(0.16f, 0.16f, 0.17f), 0.55f, 0.85f),
                ["Rubber"] = Mat("Rubber", new Color(0.05f, 0.05f, 0.055f), 0.2f),
                ["Net"] = Mat("Net", new Color(0.04f, 0.05f, 0.09f, 0.85f), 0.1f, 0f, true),
                ["Barrier"] = Mat("Barrier", new Color(0.05f, 0.1f, 0.26f), 0.3f),
                ["Glass"] = Mat("Glass", new Color(0.75f, 0.88f, 0.95f, 0.18f), 0.95f, 0f, true),
                ["Ball"] = Mat("Ball", new Color(1f, 0.5f, 0.06f), 0.5f),
                ["Banner"] = Mat("Banner", new Color(0.7f, 0.07f, 0.09f), 0.2f),
                ["LightPanel"] = Mat("LightPanel", Color.white, 0.5f, 0f, false, new Color(1f, 0.97f, 0.92f) * 3f),
                ["GhostValid"] = Mat("GhostValid", new Color(0.2f, 1f, 0.35f, 0.55f), 0.1f, 0f, true),
                ["GhostInvalid"] = Mat("GhostInvalid", new Color(1f, 0.1f, 0.1f, 0.6f), 0.1f, 0f, true),
                ["PlayZone"] = Mat("PlayZone", new Color(0.25f, 0.6f, 1f, 0.18f), 0.1f, 0f, true),
                ["GhostMedium"] = Mat("GhostMedium", new Color(1f, 0.95f, 0.1f, 0.6f), 0.1f, 0f, true),
                ["GhostSmall"] = Mat("GhostSmall", new Color(1f, 0.5f, 0f, 0.6f), 0.1f, 0f, true),
                ["ZoneOptimal"] = Mat("ZoneOptimal", new Color(0.15f, 1f, 0.3f, 0.38f), 0.1f, 0f, true),
                ["ZoneMedium"] = Mat("ZoneMedium", new Color(1f, 1f, 0.1f, 0.45f), 0.1f, 0f, true),
                ["ZoneSmall"] = Mat("ZoneSmall", new Color(1f, 0.45f, 0f, 0.5f), 0.1f, 0f, true),
                ["Skin"] = Mat("Skin", new Color(0.87f, 0.68f, 0.55f), 0.25f),
                ["ShirtMember"] = Mat("ShirtMember", new Color(0.95f, 0.45f, 0.1f), 0.2f),
                ["ShirtVisitor"] = Mat("ShirtVisitor", new Color(0.6f, 0.62f, 0.66f), 0.2f),
                ["BatRubber"] = Mat("BatRubber", new Color(0.75f, 0.08f, 0.08f), 0.3f),
                ["SelectionMarker"] = Mat("SelectionMarker", new Color(0.2f, 0.95f, 1f), 0.6f, 0f, false, new Color(0.2f, 0.95f, 1f) * 2.2f),
                ["TableTop_Green"] = Mat("TableTop_Green", new Color(0.05f, 0.3f, 0.16f), 0.35f),
                ["TableTop_Black"] = Mat("TableTop_Black", new Color(0.03f, 0.03f, 0.035f), 0.4f),
            };
            foreach (var kv in NewEquipmentMaterials()) _mats[kv.Key] = kv.Value();
            AssetDatabase.SaveAssets();
        }

        static Material Mat(string name, Color color, float smoothness, float metallic = 0f,
                            bool transparent = false, Color? emission = null)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);

            if (transparent)
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0f);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)RenderQueue.Transparent;
                mat.SetOverrideTag("RenderType", "Transparent");
            }
            else
            {
                mat.SetFloat("_Surface", 0f);
                mat.SetFloat("_SrcBlend", (float)BlendMode.One);
                mat.SetFloat("_DstBlend", (float)BlendMode.Zero);
                mat.SetFloat("_ZWrite", 1f);
                mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = -1;
                mat.SetOverrideTag("RenderType", "Opaque");
            }

            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }

        // ------------------------------------------------------------------ Helpers

        static Transform Child(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, string mat, bool collider = true)
            => Primitive(PrimitiveType.Cube, name, parent, pos, size, Quaternion.identity, mat, collider);

        static GameObject Cylinder(string name, Transform parent, Vector3 pos, Vector3 scale, Quaternion rot, string mat, bool collider = true)
            => Primitive(PrimitiveType.Cylinder, name, parent, pos, scale, rot, mat, collider);

        /// <summary>Quad whose visible face points along <paramref name="normal"/>. Casts two-sided shadows.</summary>
        static GameObject WallQuad(string name, Transform parent, Vector3 pos, float width, float height, Vector3 normal, string mat)
        {
            Vector3 up = Mathf.Abs(Vector3.Dot(normal, Vector3.up)) > 0.9f ? Vector3.forward : Vector3.up;
            var go = Primitive(PrimitiveType.Quad, name, parent, pos, new Vector3(width, height, 1f),
                Quaternion.LookRotation(-normal, up), mat, true);
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.TwoSided;
            return go;
        }

        static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale,
                                    Quaternion rot, string mat, bool collider)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = _mats[mat];
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            if (mat != "Ball") GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            return go;
        }
    }
}
