using System.Linq;
using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Trainoro.EditorTools
{
    /// <summary>
    /// ROOM-001: the room kit (prop prefabs facing +Z with readable meshes, so <see cref="RoomsView"/> can merge them at
    /// runtime, and the room materials) and the switch of the first hall from the fixed annex to a building plot.
    /// </summary>
    public static partial class TrainingHallBuilder
    {
        const string RoomKitPath = "Assets/Trainoro/Data/RoomKit.asset";
        const string RoomPrefabFolder = "Assets/Trainoro/Prefabs/Rooms";

        /// <summary>
        /// ROOM-002 room furniture from the ART-003 props (key = model name): id, name, role, places it gives, price,
        /// whether it hangs on a wall (no clear zone, people walk past). Name, price and units are set on first build only.
        /// </summary>
        static readonly (string model, string id, string name, RoomRole role, int units, int price, bool onWall, string description)[] RoomItems =
        {
            ("LockerBank", "room.locker", "Locker bank", RoomRole.Locker, 2, 300, false, "2 lockers. A changing room needs at least one."),
            ("ChangingBench", "room.bench", "Changing bench", RoomRole.Bench, 3, 150, false, "Somewhere to sit while changing."),
            ("CoatRail", "room.coatrail", "Coat rail", RoomRole.CoatRail, 0, 120, true, "Coats and bags off the floor."),
            ("ReceptionDesk", "room.desk", "Reception desk", RoomRole.ReceptionDesk, 0, 800, false, "A reception needs one: visitors sign in here."),
            ("WaitingChairs", "room.chairs", "Waiting chairs", RoomRole.WaitingChairs, 3, 250, false, "3 waiting places: more visitors a day."),
            ("TrophyCabinet", "room.trophies", "Trophy cabinet", RoomRole.TrophyCabinet, 0, 600, false, "Shows off the club's cups."),
            ("NoticeBoard", "room.noticeboard", "Notice board", RoomRole.NoticeBoard, 0, 80, true, "Fixtures, results and club news, on a wall."),
            ("PlantPot", "room.plant", "Plant", RoomRole.Plant, 0, 60, false, "A bit of green."),
            ("DoorMat", "room.doormat", "Door mat", RoomRole.DoorMat, 0, 40, false, "Goes inside a door; people walk over it."),
        };

        static readonly (string name, Color colour)[] WallPalette =
        {
            ("White", new Color(0.93f, 0.93f, 0.91f)), ("Warm grey", new Color(0.78f, 0.75f, 0.71f)), ("Pale blue", new Color(0.72f, 0.82f, 0.9f)),
            ("Mint", new Color(0.74f, 0.88f, 0.8f)), ("Sand", new Color(0.9f, 0.83f, 0.68f)), ("Soft yellow", new Color(0.95f, 0.9f, 0.62f)),
            ("Club red", new Color(0.72f, 0.25f, 0.22f)), ("Slate", new Color(0.36f, 0.4f, 0.46f)),
        };

        /// <summary>The first hall's plot: 16 × 20 m west of the hall's façade (x −27.35 … −11.35, z −12 … 8).</summary>
        public static readonly RoomPlot FirstHallPlot = new RoomPlot
        {
            width = 16, depth = 20, hallY0 = 5, hallY1 = 19, doorY0 = 11, doorY1 = 13, streetSide = PlotSide.West, starterDepth = 6,
        };
        public static readonly Vector2 FirstHallPlotOrigin = new Vector2(-27.35f, -12f);

        /// <summary>DR-048: the first hall's other free sides (the badminton wing closes the north): an east plot 12 m wide
        /// over the hall's east wall (z −7…7, open grass before) and a south plot 5 m deep along its south wall (x −11…11, up
        /// to the road's tree line). Hall grid cell of plot cell 0 along the wall: (−7 − −6.5) / 0.5 = −1, (−11 − −10.5) / 0.5 = −1.</summary>
        public static readonly SidePlotSpec[] FirstHallSidePlots =
        {
            new SidePlotSpec
            {
                plot = new RoomPlot { side = PlotSide.East, width = 12, depth = 14, hallY0 = 0, hallY1 = 14, doorY0 = 0, doorY1 = 1, streetSide = PlotSide.East },
                origin = new Vector2(11.35f, -7f), hallShift = -1,
            },
            new SidePlotSpec
            {
                plot = new RoomPlot { side = PlotSide.South, width = 22, depth = 5, hallY0 = 0, hallY1 = 22, doorY0 = 0, doorY1 = 1, streetSide = PlotSide.South },
                origin = new Vector2(-11f, -12.35f), hallShift = -1,
            },
        };

        [MenuItem("Trainoro/Rooms/Build Room Kit")]
        public static RoomKit BuildRoomKit()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[Trainoro] Leave Play Mode first."); return null; }
            LoadMaterials();
            foreach (var kv in SiteMaterials()) if (!_mats.ContainsKey(kv.Key)) _mats[kv.Key] = kv.Value();
            ImportAnnexKit();
            CreateAnnexMaterials();
            EnsureFolder(RoomPrefabFolder);

            var kit = AssetDatabase.LoadAssetAtPath<RoomKit>(RoomKitPath);
            if (kit == null) { kit = ScriptableObject.CreateInstance<RoomKit>(); AssetDatabase.CreateAsset(kit, RoomKitPath); }

            // Materials: the annex's wall, the site's façade and roof; floors tile at 2 m with metre UVs.
            kit.interiorWall = _mats["Wall"];
            kit.city = _mats["City"]; // CITY-001
            kit.facade = _mats["Facade"];
            kit.roof = _mats["Roof"];
            kit.metal = _mats["Metal"];
            kit.floor = RoomFloor("Room_Floor", Color.white);
            kit.buildingSite = Mat("Room_BuildingSite", new Color(0.55f, 0.53f, 0.5f), 0.05f);
            // Floor finishes in RoomSettings.floors order: Concrete, Tiles, Sports vinyl, Wood, Carpet.
            kit.floorFinishes = new List<Material>
            {
                CityFloor("Room_Floor_Concrete", "T_CityScreed", 0.4f),
                CityFloor("Room_Floor_Tiles", "T_CityTerrazzo", 0.5f),
                CityFloor("Room_Floor_Vinyl", "T_CityFloor", 0.35f),
                CityFloor("Room_Floor_Wood", "T_CityPlanks", 0.4f),
                CityFloor("Room_Floor_Carpet", "T_CityCarpet", 0.03f),
            };
            ImportCrownTextures();
            CrownFloors(kit); // REGION-001: marble, black and gold, LED court
            kit.wallColours = new List<Material>();
            kit.wallColourNames = new List<string>();
            foreach (var (name, colour) in WallPalette)
            {
                kit.wallColours.Add(WallColour($"Room_Wall_{name.Replace(" ", "")}", colour, kit.interiorWall));
                kit.wallColourNames.Add(name);
            }
            kit.doorFrame = Mat("Room_DoorFrame", new Color(0.88f, 0.87f, 0.84f), 0.4f);
            kit.glass = Mat("Room_Glass", new Color(0.62f, 0.76f, 0.86f, 0.32f), 0.92f, 0f, true);
            kit.plate = Mat("Room_Plate", new Color(0.12f, 0.14f, 0.18f), 0.45f);
            kit.plateFont = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");

            // Every ART-003 model shares one export convention: measure its front once on a wall face.
            var wall = AssetDatabase.LoadAssetAtPath<GameObject>($"{AnnexModelFolder}/Annex_Wall_Plain.fbx");
            var front = wall != null ? Quaternion.Inverse(FaceRotation(wall, "_Wall", Vector3.forward)) * Vector3.forward : Vector3.forward;
            var toPlusZ = Quaternion.Euler(0f, Vector3.SignedAngle(front, Vector3.forward, Vector3.up), 0f);

            // Room furniture: prefab pivot = centre of its 0.5 m footprint, back against the footprint's back edge, front = +Z.
            kit.props = new List<RoomKit.Prop>();
            var furniture = new List<EquipmentDefinition>();
            foreach (var it in RoomItems)
            {
                bool set = it.role == RoomRole.ReceptionDesk; // STAFF-009: sold as a set, desk and cabinet wall with floor between
                if (set) BuildSmallDesk(toPlusZ);
                string path = $"{AnnexModelFolder}/{(set ? "ReceptionSet" : it.model)}.fbx";
                MakeReadable(path);
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset == null) { Debug.LogWarning($"[Trainoro] Room kit: {it.model} missing (ART-003)."); continue; }
                var root = new GameObject(it.model);
                try
                {
                    PlaceAnnex(asset, root.transform, Vector3.zero, toPlusZ, it.model);
                    var b = Measure(root);
                    var fp = new Vector2Int(Mathf.Max(1, Mathf.CeilToInt(b.size.x / HallLayout.CellSize - 0.1f)),
                                            Mathf.Max(1, Mathf.CeilToInt(b.size.z / HallLayout.CellSize - 0.1f)));
                    // Centred across; along its depth the back touches the footprint's back edge (a mat sits centred).
                    float shiftZ = it.role == RoomRole.DoorMat ? b.center.z : b.min.z + fp.y * HallLayout.CellSize / 2f;
                    foreach (Transform child in root.transform)
                        child.localPosition -= new Vector3(b.center.x, 0f, shiftZ);
                    var prop = SaveRoomProp(root, it.model, !it.onWall && it.role != RoomRole.DoorMat);
                    kit.props.Add(prop);
                    var def = Equip(it.id, it.name, it.description, it.price, fp, 1, EquipmentCategory.Room, prop.prefab, d => d.roomUnits = it.units);
                    def.roomRole = it.role;
                    def.onWall = it.onWall;
                    def.heightRange = new Vector2(Mathf.Max(0f, b.min.y), b.max.y); // KI-086
                    if (set)
                    {
                        def.staffAisle = DeskAisle;
                        def.smaller = AssetDatabase.LoadAssetAtPath<EquipmentDefinition>(SmallDeskPath);
                    }
                    // ROOM-003: on the hall floor (hall shop) these count like hall furniture: comfort and waiting places.
                    (def.comfort, def.waitingPlaces) = HallFloorEffect(it.role);
                    EditorUtility.SetDirty(def);
                    furniture.Add(def);
                }
                finally { Object.DestroyImmediate(root); }
            }

            BuildPlaceholderItems(kit, furniture, toPlusZ); // ROOM-006: café, gym, physio, office, storage, showers (ART-007 models)

            // The hall definition: shells + purposes (ROOM-002) and the furniture list.
            var hallDef = AssetDatabase.LoadAssetAtPath<FacilityDefinition>(DefinitionPath);
            if (hallDef != null)
            {
                if (hallDef.rooms == null) hallDef.rooms = new RoomSettings();
                hallDef.rooms.types = RoomSettings.Defaults();
                hallDef.rooms.furniture = furniture;
                if (hallDef.rooms.floors == null || hallDef.rooms.floors.Count == 0) hallDef.rooms.floors = RoomSettings.DefaultFloors();
                var defaults = RoomSettings.DefaultFloors(); // floors added since the asset was saved
                for (int i = hallDef.rooms.floors.Count; i < defaults.Count; i++) hallDef.rooms.floors.Add(defaults[i]);
                hallDef.rooms.wallColours = kit.wallColours.Count;
                EditorUtility.SetDirty(hallDef);
            }
            GenerateIcons(furniture); // ROOM-003: shop pictures (the hall's shop sells them for the hall floor)
            SyncCatalog(); // BUILD-010: one catalogue, the families' shared data

            BuildCanopy(kit);

            EditorUtility.SetDirty(kit);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Trainoro] Room kit: {kit.props.Count} props.");
            RenderTemplateIcons(); // ROOM-008: ready-made room pictures
            return kit;
        }

        /// <summary>STAFF-009: the reception set from its back edge: cabinets to 0.25 m, the staff's floor to 1.2 m, then the desk
        /// (measures of ReceptionSet in ArtSource/Concepts/FutureCity/scripts/export_furniture.py).</summary>
        static readonly Vector2 DeskAisle = new Vector2(0.25f, 1.2f);
        const string SmallDeskPath = EquipmentDataFolder + "/Equipment_room.desk.small.asset";

        /// <summary>STAFF-008: the desk alone, for saved receptions with no room for more (not in the shop).</summary>
        static void BuildSmallDesk(Quaternion toPlusZ)
        {
            string path = $"{AnnexModelFolder}/ReceptionDesk.fbx";
            MakeReadable(path);
            var root = new GameObject("ReceptionDesk_Small");
            try
            {
                PlaceAnnex(AssetDatabase.LoadAssetAtPath<GameObject>(path), root.transform, Vector3.zero, toPlusZ, "ReceptionDesk");
                var b = Measure(root);
                var fp = new Vector2Int(5, 2);
                foreach (Transform child in root.transform)
                    child.localPosition -= new Vector3(b.center.x, 0f, b.min.z + fp.y * HallLayout.CellSize / 2f);
                var prop = SaveRoomProp(root, root.name, true);
                var def = Equip("room.desk.small", "Reception desk", "A reception needs one: visitors sign in here.", 800, fp, 1, EquipmentCategory.Room, prop.prefab);
                def.roomRole = RoomRole.ReceptionDesk;
                def.heightRange = new Vector2(Mathf.Max(0f, b.min.y), b.max.y);
                EditorUtility.SetDirty(def);
            }
            finally { Object.DestroyImmediate(root); }
        }

        /// <summary>CITY-001: a room floor with one of our own 2 x 2 m pictures (one even colour, no patches).</summary>
        static Material CityFloor(string name, string picture, float smoothness)
        {
            CityTex(picture, picture == "T_CityFloor" ? 1024 : 512);
            var m = RoomFloor(name, Color.white, $"{CityTextures}/{picture}.png", 0.5f, smoothness);
            m.SetTexture("_BumpMap", null); // the relief of the earlier slabs
            m.DisableKeyword("_NORMALMAP");
            return m;
        }

        /// <summary>A floor material on metre UVs: <paramref name="texture"/> (default: the annex floor) repeating every 1 ÷ scale m.</summary>
        static Material RoomFloor(string name, Color tint, string texture = "", float scale = 0.5f, float smoothness = 0.35f)
        {
            var m = Mat(name, tint, smoothness);
            if (texture == "") texture = $"{AnnexTextureFolder}/T_AnnexFloor.png";
            var tex = texture != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(texture) : null;
            m.SetTexture("_BaseMap", tex);
            m.SetTextureScale("_BaseMap", Vector2.one * scale);
            if (m.HasProperty("_MainTex")) { m.SetTexture("_MainTex", tex); m.SetTextureScale("_MainTex", Vector2.one * scale); }
            m.SetColor("_BaseColor", tint);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>A copy of the annex's wall material in another colour.</summary>
        static Material WallColour(string name, Color colour, Material source)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = source != null ? new Material(source) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            else if (source != null) m.CopyPropertiesFromMaterial(source);
            m.SetColor("_BaseColor", colour);
            if (m.HasProperty("_Color")) m.SetColor("_Color", colour);
            EditorUtility.SetDirty(m);
            return m;
        }

        static void MakeReadable(string path)
        {
            if (AssetImporter.GetAtPath(path) is ModelImporter mi && !mi.isReadable)
            {
                mi.isReadable = true;
                mi.SaveAndReimport();
            }
        }

        static Bounds Measure(GameObject root)
        {
            bool has = false;
            var b = new Bounds();
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var toRoot = root.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                foreach (var v in mf.sharedMesh.vertices)
                {
                    var p = toRoot.MultiplyPoint3x4(v);
                    if (!has) { b = new Bounds(p, Vector3.zero); has = true; } else b.Encapsulate(p);
                }
            }
            return b;
        }

        /// <summary>The entrance ring over a street door (replaces the one the kit has).</summary>
        static void BuildCanopy(RoomKit kit)
        {
            // The entrance canopy (ART-005, front = +Z at yaw 0).
            if (HasModel("Canopy_Entrance"))
            {
                MakeReadable($"{EnvModelFolder}/Canopy_Entrance.fbx");
                var root = new GameObject("Canopy_Entrance");
                try
                {
                    var inst = PlaceModel("Canopy_Entrance", root.transform, Vector3.zero, 0f);
                    // Pivot on the floor at the canopy's back edge centre.
                    var b = Measure(root);
                    inst.transform.localPosition -= new Vector3(b.center.x, 0f, b.min.z);
                    kit.props.RemoveAll(p => p.key == "Canopy_Entrance");
                    kit.props.Add(SaveRoomProp(root, "Canopy_Entrance", false));
                }
                finally { Object.DestroyImmediate(root); }
            }
        }

        static RoomKit.Prop SaveRoomProp(GameObject root, string key, bool solid)
        {
            var b = Measure(root);
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{RoomPrefabFolder}/{key}.prefab");
            return new RoomKit.Prop { key = key, prefab = prefab, center = b.center, size = b.size, solid = solid };
        }

        /// <summary>
        /// The first hall gets its building plot: the fixed annex goes, the rooms are built at runtime from the plot
        /// (starter rooms = reception + changing room where the annex was). Then the surroundings are rebuilt around the plot.
        /// Run Trainoro → Bake Lighting afterwards.
        /// </summary>
        /// <summary>ROOM-003: renders the room items' shop pictures (Art/Icons/Icon_room.*.png) without rebuilding the kit.</summary>
        /// <summary>
        /// BUILD-010 / DR-063: the equipment catalogue holds every item (the hall's equipment, then the room furniture), and
        /// both looks of a family (Separator / Court barrier…) get the data they share (<see cref="ShopCatalog.ApplyShared"/>).
        /// </summary>
        [MenuItem("Trainoro/Sync Equipment Catalogue (BUILD-010)")]
        public static void SyncCatalog()
        {
            const string catalogPath = "Assets/Trainoro/Data/EquipmentCatalog.asset";
            var catalog = AssetDatabase.LoadAssetAtPath<EquipmentCatalog>(catalogPath);
            var hallDef = AssetDatabase.LoadAssetAtPath<FacilityDefinition>(DefinitionPath);
            if (catalog == null) { Debug.LogError("[Trainoro] No equipment catalogue."); return; }
            var all = new List<EquipmentDefinition>();
            foreach (var d in catalog.items) if (d != null && !all.Contains(d)) all.Add(d);
            if (hallDef != null && hallDef.rooms != null && hallDef.rooms.furniture != null)
                foreach (var d in hallDef.rooms.furniture) if (d != null && !all.Contains(d)) all.Add(d);
            foreach (var d in all) { ShopCatalog.ApplyShared(d, all); EditorUtility.SetDirty(d); }
            catalog.items = all;
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Trainoro] BUILD-010: catalogue has {all.Count} items.");
        }

        [MenuItem("Trainoro/Rooms/Render Room Item Icons")]
        public static void RenderRoomItemIcons()
        {
            var hallDef = AssetDatabase.LoadAssetAtPath<FacilityDefinition>(DefinitionPath);
            if (hallDef == null || hallDef.rooms == null || hallDef.rooms.furniture == null) { Debug.LogError("[Trainoro] No room furniture on the hall definition."); return; }
            GenerateIcons(hallDef.rooms.furniture);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Trainoro] Room item icons: {hallDef.rooms.furniture.Count(d => d != null && d.icon != null)} of {hallDef.rooms.furniture.Count}.");
        }

        [MenuItem("Trainoro/Rooms/Use Building Plot In First Hall")]
        public static void UseRoomPlotInFirstHall()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[Trainoro] Leave Play Mode first."); return; }
            var root = GameObject.Find(RootName);
            if (root == null) { Debug.LogError($"[Trainoro] No '{RootName}' in the open scene."); return; }
            var kit = BuildRoomKit();
            ConfigureRoomPlot(root, kit);
            BuildSurroundings();
            EditorSceneManager.MarkSceneDirty(root.scene);
            EditorSceneManager.SaveScene(root.scene);
            Debug.Log("[Trainoro] First hall uses its building plot. Run Trainoro → Bake Lighting.");
        }

        /// <summary>Removes the fixed annex, opens the hall door and gives the hall view its plot and a <see cref="RoomsView"/>.</summary>
        static void ConfigureRoomPlot(GameObject root, RoomKit kit)
        {
            var annex = root.transform.Find(AnnexRootName);
            if (annex != null) Object.DestroyImmediate(annex.gameObject);
            LoadMaterials();
            OpenHallDoorForAnnex(root.transform);
            var view = root.GetComponent<TrainingHallView>();
            if (view == null) return;
            view.hasRoomPlot = true;
            view.roomPlot = FirstHallPlot;
            view.plotOrigin = FirstHallPlotOrigin;
            var rooms = root.GetComponent<RoomsView>();
            if (rooms == null) rooms = root.AddComponent<RoomsView>();
            rooms.kit = kit != null ? kit : AssetDatabase.LoadAssetAtPath<RoomKit>(RoomKitPath);
            EditorUtility.SetDirty(view);
            EditorUtility.SetDirty(rooms);
        }
            /// <summary>ROOM-003: comfort and waiting places a room item gives when it stands on the hall floor.</summary>
        static (float comfort, int waiting) HallFloorEffect(RoomRole role)
        {
            switch (role)
            {
                case RoomRole.Bench: return (1f, 3);
                case RoomRole.WaitingChairs: return (0.5f, 3);
                case RoomRole.TrophyCabinet: return (1.5f, 0);
                case RoomRole.Plant: return (0.5f, 0);
                case RoomRole.CoatRail: return (0.5f, 0);
                default: return (0f, 0);
            }
        }
}
}
