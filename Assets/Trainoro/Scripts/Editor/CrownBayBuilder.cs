using System.Collections.Generic;
using System.Linq;
using Trainoro.Simulation;
using UnityEditor;
using UnityEngine;

namespace Trainoro.EditorTools
{
    /// <summary>
    /// REGION-001: Crown Bay: its own furniture, floors and robots (models and textures: ArtSource/CrownBay) and its
    /// waterfront site. Trainoro → Crown Bay → Build Kit, then Build Site, then Bake Site.
    /// </summary>
    public static partial class TrainingHallBuilder
    {
        const string CrownSource = "ArtSource/CrownBay/export", CrownTextureSource = "ArtSource/CrownBay/textures";
        const string CrownFolder = "Assets/Trainoro/Art/Models/CrownBay", CrownTextureFolder = "Assets/Trainoro/Art/Textures/CrownBay";
        const string RobotPrefabPath = "Assets/Trainoro/Resources/Characters/Robot.prefab";

        static readonly (string model, string id, string name, RoomRole role, int units, int price, float comfort, string description)[] CrownItems =
        {
            ("TableBar", "room.crown.bar", "Table tennis bar", RoomRole.VipSeat, 4, 45000, 0f, "A bar shaped like a table tennis table, with ball stools: 4 VIP places in the VIP lounge."),
            ("BallChair", "room.crown.ballchair", "Ball chair", RoomRole.VipSeat, 1, 9000, 1f, "A giant ball to sit in: 1 VIP place in the VIP lounge, comfort in the hall."),
            ("TableCoffee", "room.crown.coffeetable", "Mini-table coffee table", RoomRole.CrownDecor, 0, 6500, 1f, "A small table tennis table to put your cup on."),
            ("HotTub", "room.crown.hottub", "Hot tub", RoomRole.SpaPool, 4, 38000, 0f, "4 VIP places in the VIP lounge & spa. A spa needs a hot tub or a sauna."),
            ("Sauna", "room.crown.sauna", "Sauna", RoomRole.SpaPool, 3, 42000, 0f, "3 VIP places in the VIP lounge & spa. A spa needs a hot tub or a sauna."),
            ("StudioDesk", "room.crown.studiodesk", "Studio desk", RoomRole.StudioDesk, 0, 60000, 0f, "The presenters' desk and its LED set. A TV studio needs one."),
            ("StudioCamera", "room.crown.camera", "TV camera", RoomRole.StudioCamera, 1, 35000, 0f, "The TV studio earns its full pay with a camera."),
            ("LedWall", "room.crown.ledwall", "LED wall", RoomRole.LedWall, 0, 80000, 2f, "A 4 m screen: +5 % visitors. Works in the hall and in any room."),
            ("RobotDock", "room.crown.robotdock", "Robot dock", RoomRole.RobotDock, 1, 120000, 0f, "Home of one humanoid robot that plays table tennis in the hall. Works in a robot lab."),
            ("BatSculpture", "room.crown.sculpture", "Giant bat and ball", RoomRole.CrownDecor, 0, 55000, 4f, "A 2.5 m sculpture on marble: comfort for the whole hall."),
            ("AcademyStation", "room.crown.academydesk", "Academy desk", RoomRole.AcademyDesk, 1, 40000, 0f, "Ball tracking and match video on three screens. A star academy needs one."),
        };

        static readonly string[] CrownSiteModels = { "Palm", "Fountain_Ball", "Flagpole", "Yacht" };

        [MenuItem("Trainoro/Crown Bay/Build Kit (items, floors, robot)")]
        public static void BuildCrownKit()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[Trainoro] Leave Play Mode first."); return; }
            var kit = AssetDatabase.LoadAssetAtPath<RoomKit>(RoomKitPath);
            var hallDef = AssetDatabase.LoadAssetAtPath<FacilityDefinition>(DefinitionPath);
            if (kit == null || hallDef == null) { Debug.LogError("[Trainoro] Build the room kit first."); return; }
            LoadMaterials();
            var made = BuildCrownItems(kit, RoomModelsToPlusZ());
            foreach (var d in made) if (!hallDef.rooms.furniture.Contains(d)) hallDef.rooms.furniture.Add(d);
            CrownFloors(kit);
            var floors = RoomSettings.DefaultFloors();
            for (int i = hallDef.rooms.floors.Count; i < floors.Count; i++) hallDef.rooms.floors.Add(floors[i]);
            EditorUtility.SetDirty(kit);
            EditorUtility.SetDirty(hallDef);
            GenerateIcons(made);
            SyncCatalog();
            BuildRobot();
            AssetDatabase.SaveAssets();
            RenderTemplateIcons(t => t.id.StartsWith("crown."));
            Debug.Log($"[Trainoro] Crown Bay kit: {made.Count} items, {hallDef.rooms.floors.Count} floors.");
        }

        /// <summary>Every ART-003 style model shares one export convention: its front, measured once on a wall face, to +Z.</summary>
        static Quaternion RoomModelsToPlusZ()
        {
            var wall = AssetDatabase.LoadAssetAtPath<GameObject>($"{AnnexModelFolder}/Annex_Wall_Plain.fbx");
            var front = wall != null ? Quaternion.Inverse(FaceRotation(wall, "_Wall", Vector3.forward)) * Vector3.forward : Vector3.forward;
            return Quaternion.Euler(0f, Vector3.SignedAngle(front, Vector3.forward, Vector3.up), 0f);
        }

        static List<EquipmentDefinition> BuildCrownItems(RoomKit kit, Quaternion toPlusZ)
        {
            ImportCrownTextures();
            ImportModels(CrownSource, CrownFolder, CrownItems.Select(c => c.model));
            var list = new List<EquipmentDefinition>();
            foreach (var it in CrownItems)
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>($"{CrownFolder}/{it.model}.fbx") == null) { Debug.LogWarning($"[Trainoro] Crown Bay: {it.model} missing."); continue; }
                var def = BuildRoomItem(kit, toPlusZ, CrownFolder, it.model, it.id, it.name, it.role, it.units, it.price, false, it.description, null);
                def.crownOnly = true;
                def.comfort = it.comfort;
                if (it.model == "BallChair") { def.waitingPlaces = 1; def.seatForward = 0.04f; def.seatLength = 0.45f; }
                // The screens' picture: one quad just in front of the glass (prefab space: the back edge is at −depth / 2).
                if (it.model == "LedWall") Picture(def.prefab, new Vector3(0f, 1.35f, 0.213f), new Vector2(3.86f, 2.04f), def.footprint.y);
                if (it.model == "StudioDesk") Picture(def.prefab, new Vector3(0f, 1.55f, 0.118f), new Vector2(1.86f, 1.03f), def.footprint.y);
                EditorUtility.SetDirty(def);
                list.Add(def);
            }
            return list;
        }

        static void Picture(GameObject prefab, Vector3 at, Vector2 size, int depthCells)
        {
            string path = AssetDatabase.GetAssetPath(prefab);
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var old = root.transform.Find("Picture");
                if (old != null) Object.DestroyImmediate(old.gameObject);
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = "Picture";
                Object.DestroyImmediate(q.GetComponent<Collider>());
                q.transform.SetParent(root.transform, false);
                q.transform.localPosition = new Vector3(at.x, at.y, at.z - depthCells * HallLayout.CellSize / 2f);
                q.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // a quad is seen from its −Z side
                q.transform.localScale = new Vector3(size.x, size.y, 1f);
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{CrownTextureFolder}/T_LedPicture.png");
                var m = Mat("Crown_LedPicture", new Color(0.25f, 0.25f, 0.25f), 0.3f, 0f, false, Color.white);
                m.SetTexture("_BaseMap", tex); m.SetTexture("_EmissionMap", tex);
                EditorUtility.SetDirty(m);
                var r = q.GetComponent<MeshRenderer>();
                r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        /// <summary>Copies the textures into the project (room ones to CrownBay, T_Site_* to the site textures; only when newer).</summary>
        static void ImportCrownTextures()
        {
            if (!System.IO.Directory.Exists(CrownTextureSource)) return;
            EnsureFolder(CrownTextureFolder);
            foreach (var src in System.IO.Directory.GetFiles(CrownTextureSource, "*.png"))
            {
                string file = System.IO.Path.GetFileName(src);
                string dst = $"{(file.StartsWith("T_Site_") ? SiteTextureFolder : CrownTextureFolder)}/{file}";
                if (System.IO.File.Exists(dst) && System.IO.File.GetLastWriteTimeUtc(dst) >= System.IO.File.GetLastWriteTimeUtc(src)) continue;
                System.IO.File.Copy(src, dst, true);
                AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceUpdate);
                if (AssetImporter.GetAtPath(dst) is TextureImporter ti)
                {
                    ti.maxTextureSize = 1024;
                    ti.wrapMode = TextureWrapMode.Repeat;
                    ti.anisoLevel = 4;
                    ti.SaveAndReimport();
                }
            }
        }

        /// <summary>The three floors after the five every club has (RoomSettings.floors order).</summary>
        static void CrownFloors(RoomKit kit)
        {
            while (kit.floorFinishes.Count > 5) kit.floorFinishes.RemoveAt(5);
            if (kit.floorFinishes.Count < 5) { Debug.LogError("[Trainoro] The room kit has fewer than 5 floors."); return; }
            kit.floorFinishes.Add(RoomFloor("Room_Floor_Marble", Color.white, $"{CrownTextureFolder}/T_Room_Marble.png", 0.5f, 0.75f));
            kit.floorFinishes.Add(RoomFloor("Room_Floor_BlackGold", Color.white, $"{CrownTextureFolder}/T_Room_BlackGold.png", 0.5f, 0.75f));
            var led = RoomFloor("Room_Floor_LedCourt", Color.white, $"{CrownTextureFolder}/T_Room_LedCourt.png", 0.5f, 0.7f);
            led.EnableKeyword("_EMISSION");
            led.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            led.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{CrownTextureFolder}/T_Room_LedCourt_Emission.png"));
            led.SetTextureScale("_EmissionMap", Vector2.one * 0.5f);
            led.SetColor("_EmissionColor", Color.white * 1.4f);
            EditorUtility.SetDirty(led);
            kit.floorFinishes.Add(led);
        }

        // ------------------------------------------------------------------ Robot

        /// <summary>
        /// The robot's rigid parts (named after bones) on the skeleton of Member_B: one skinned mesh, each part following its
        /// own bone, so every clip of the club's people works. Loaded by <see cref="ClubLifeDirector"/> at Crown Bay only.
        /// </summary>
        static void BuildRobot()
        {
            ImportModels(CrownSource, CrownFolder, new[] { "Robot" });
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{CrownFolder}/Robot.fbx");
            var person = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Trainoro/Prefabs/Characters/Member_B.prefab");
            if (model == null || person == null) { Debug.LogWarning("[Trainoro] Robot: model or Member_B missing."); return; }
            var root = Object.Instantiate(person);
            var parts = new GameObject("Parts");
            try
            {
                root.name = "Robot";
                root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                foreach (var r in root.GetComponentsInChildren<Renderer>(true)) Object.DestroyImmediate(r.gameObject);
                var bones = new Dictionary<string, Transform>();
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) bones[t.name.ToLowerInvariant()] = t;
                PlaceRoomFurniture(model, parts.transform, RoomModelsToPlusZ(), "Robot");

                var used = new List<Transform>();
                var mats = new List<Material>();
                var tris = new List<List<int>>();
                var v = new List<Vector3>(); var n = new List<Vector3>(); var w = new List<BoneWeight>();
                foreach (var mf in parts.GetComponentsInChildren<MeshFilter>(true))
                {
                    var toWorld = mf.transform.localToWorldMatrix;
                    var pts = mf.sharedMesh.vertices; var ns = mf.sharedMesh.normals;
                    float x = 0f;
                    foreach (var p in pts) x += toWorld.MultiplyPoint3x4(p).x;
                    string bone = null;
                    foreach (var b in RobotBones) if (mf.name.Contains(b)) { bone = b; break; }
                    if (bone == null) { Debug.LogWarning($"[Trainoro] Robot part {mf.name}: no bone."); continue; }
                    if (System.Array.IndexOf(RobotBones, bone) >= RobotSided) bone += x < 0f ? "_l" : "_r"; // facing +Z the left side is −X
                    if (!bones.TryGetValue(bone, out var tr)) { Debug.LogWarning($"[Trainoro] Robot: no bone {bone} on Member_B."); continue; }
                    int bi = used.IndexOf(tr); if (bi < 0) { bi = used.Count; used.Add(tr); }
                    var mat = mf.GetComponent<MeshRenderer>().sharedMaterial;
                    int mi = mats.IndexOf(mat); if (mi < 0) { mi = mats.Count; mats.Add(mat); tris.Add(new List<int>()); }
                    int start = v.Count;
                    for (int i = 0; i < pts.Length; i++)
                    {
                        v.Add(toWorld.MultiplyPoint3x4(pts[i])); n.Add(toWorld.MultiplyVector(ns[i]).normalized);
                        w.Add(new BoneWeight { boneIndex0 = bi, weight0 = 1f });
                    }
                    bool flip = toWorld.determinant < 0f;
                    var ti = mf.sharedMesh.triangles;
                    for (int i = 0; i < ti.Length; i += 3)
                    { tris[mi].Add(start + ti[i]); tris[mi].Add(start + ti[flip ? i + 2 : i + 1]); tris[mi].Add(start + ti[flip ? i + 1 : i + 2]); }
                }
                string meshPath = $"{CrownFolder}/Robot_Skinned.asset";
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                bool created = mesh == null;
                if (created) mesh = new Mesh { name = "Robot_Skinned" };
                mesh.Clear();
                mesh.SetVertices(v); mesh.SetNormals(n);
                mesh.subMeshCount = mats.Count;
                for (int i = 0; i < mats.Count; i++) mesh.SetTriangles(tris[i], i);
                mesh.boneWeights = w.ToArray();
                mesh.bindposes = used.Select(b => b.worldToLocalMatrix * root.transform.localToWorldMatrix).ToArray();
                mesh.RecalculateBounds();
                if (created) AssetDatabase.CreateAsset(mesh, meshPath); else EditorUtility.SetDirty(mesh);

                var body = new GameObject("Robot_Body");
                body.transform.SetParent(root.transform, false);
                var smr = body.AddComponent<SkinnedMeshRenderer>();
                smr.sharedMesh = mesh; smr.bones = used.ToArray(); smr.rootBone = bones["pelvis"]; smr.sharedMaterials = mats.ToArray();
                smr.localBounds = new Bounds(Vector3.zero, Vector3.one * 2.4f);
                smr.quality = SkinQuality.Bone1;
                EnsureFolder("Assets/Trainoro/Resources/Characters");
                PrefabUtility.SaveAsPrefabAsset(root, RobotPrefabPath);
                Debug.Log($"[Trainoro] Robot: {v.Count} vertices, {tris.Sum(t => t.Count) / 3} triangles, {used.Count} bones, {mats.Count} materials.");
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(parts); }
        }

        /// <summary>Part names; from <see cref="RobotSided"/> on there is a left and a right one.</summary>
        static readonly string[] RobotBones = { "pelvis", "spine_01", "spine_03", "neck_01", "head", "upperarm", "lowerarm", "hand", "thigh", "calf", "foot" };
        const int RobotSided = 5;

        // ------------------------------------------------------------------ Site

        [MenuItem("Trainoro/Crown Bay/Build Site")]
        public static void BuildCrownSite()
        {
            ImportCrownTextures();
            ImportModels(CrownSource, $"{EnvModelFolder}/Sites", CrownSiteModels);
            BuildSite(System.Array.Find(SiteSpecs, x => x.locality == "crownbay"));
        }

        [MenuItem("Trainoro/Crown Bay/Bake Site")]
        public static void BakeCrownSite() => BakeSites(new List<string> { System.Array.Find(SiteSpecs, x => x.locality == "crownbay").ScenePath });

        /// <summary>
        /// Crown Bay: the club on the seafront. West, in front of the entrance: a paved forecourt with the ball fountain and
        /// flags, the palm boulevard, the promenade and the sea with yachts. South: gardens and a court of luxury cars.
        /// East and north: white hotels and glass towers behind palms.
        /// </summary>
        static SiteSign CrownLandscape(Transform land, Transform flat, Transform solid, Plot p)
        {
            Ground(flat, "Grass");
            float courtW = p.front - 17f, roadE = courtW, roadW = roadE - 9f, quay = roadW - 6f;
            const float far = 95f;
            Flat(flat, "Forecourt", courtW, p.front, -17f, 17f, "Land_Paving", 0.010f);
            Flat(flat, "Boulevard", roadW, roadE, -far, far, "Asphalt", 0.012f);
            for (float z = -far; z < far; z += 6f) Flat(flat, "Dash", (roadE + roadW) / 2f - 0.07f, (roadE + roadW) / 2f + 0.07f, z, z + 3f, "White", 0.016f);
            Flat(flat, "Promenade", quay, roadW, -far, far, "Land_Paving", 0.014f);
            Box("QuayWall", solid, new Vector3(quay - 0.2f, GroundTop + 0.25f, 0f), new Vector3(0.4f, 0.6f, 2f * far), "White", false);
            Flat(flat, "Sea", quay - 110f, quay - 0.2f, -130f, 130f, "Land_Water", 0.006f);

            // Forecourt: the fountain on the way in, flags and clipped hedges either side.
            PlaceModel("Fountain_Ball", solid, new Vector3(p.front - 9f, GroundTop, 0f), 0f);
            string[] flags = { "CarRed", "CarPearl", "CarBlue", "CarDeepGreen", "CarRed" };
            for (int i = 0; i < flags.Length; i++)
                foreach (var side in new[] { -1f, 1f })
                    PlaceModel("Flagpole", solid, new Vector3(p.front - 2.5f - i * 3f, GroundTop, side * 15f), 0f, null, flags[i]);
            foreach (var side in new[] { -1f, 1f })
            {
                Hedge(solid, new Vector3(courtW + 1f, 0f, side * 17.6f), new Vector3(p.front - 1f, 0f, side * 17.6f));
                foreach (var x in new[] { p.front - 5f, p.front - 13f }) PlaceModel("Bench_Outdoor", solid, new Vector3(x, GroundTop, side * 9f), side > 0f ? 180f : 0f);
            }

            // Palms along the boulevard and the promenade; lamps between them.
            int ti = 0;
            for (float z = -88f; z <= 88f; z += 11f)
            {
                PlaceModel("Palm", solid, new Vector3(quay + 1.3f, GroundTop, z), ti * 47f, Vector3.one * (0.95f + (ti % 3) * 0.08f));
                if (Mathf.Abs(z) > 18f) PlaceModel("Palm", solid, new Vector3(roadE + 1.6f, GroundTop, z + 5f), ti * 71f, Vector3.one * (0.9f + (ti % 4) * 0.07f));
                PlaceModel("LampPost", solid, new Vector3(roadW - 0.7f, GroundTop, z + 5.5f), 90f);
                if (ti % 2 == 0) PlaceModel("Bench_Outdoor", solid, new Vector3(quay + 2.4f, GroundTop, z + 3f), 270f);
                ti++;
            }
            foreach (var (x, z, yaw, s) in new[] { (-16f, -34f, 80f, 1.1f), (-13f, 30f, 95f, 1f), (-38f, 8f, 60f, 1.35f), (-52f, -62f, 110f, 1.2f), (-30f, 70f, 85f, 1.15f) })
                PlaceModel("Yacht", solid, new Vector3(quay + x, GroundTop + 0.1f, z), yaw, Vector3.one * s);

            // Luxury cars: along the boulevard and in the court south of the club.
            int ci = 0;
            void Lux(float x, float z, float yaw) =>
                PlaceModel(LuxuryModels[ci % LuxuryModels.Length], solid, new Vector3(x, GroundTop, z), yaw, null, LuxuryPaints[(ci / 2 + ci++) % LuxuryPaints.Length]);
            foreach (var z in new[] { -44f, -30f, -23f, 24f, 38f, 52f }) Lux(roadE - 1.4f, z, 180f);
            foreach (var z in new[] { -52f, -14f, 6f, 31f }) Lux(roadW + 1.5f, z, 0f);
            float cz1 = p.south - 3f, cz0 = cz1 - 13f, cx0 = p.front + 4f, cx1 = p.east - 6f;
            Flat(flat, "CarCourt", cx0, cx1, cz0, cz1, "Land_Paving", 0.010f);
            Flat(flat, "Drive", roadE, cx0, cz0 + 3.5f, cz0 + 9.5f, "Land_Paving", 0.011f);
            for (float x = cx0 + 3f; x < cx1 - 3f; x += 5.2f)
            {
                Lux(x, cz1 - 2.8f, 0f);
                if (ci % 4 != 1) Lux(x + 1f, cz0 + 2.8f, 180f); else ci++;
            }
            Hedge(solid, new Vector3(cx0, 0f, cz0 - 0.8f), new Vector3(cx1, 0f, cz0 - 0.8f));
            for (float x = cx0; x <= cx1; x += 9f) PlaceModel("Palm", solid, new Vector3(x, GroundTop, cz0 - 4f), x * 13f);

            // Formal garden beyond the car court: lawns, gravel walks, round hedges.
            float gz = cz0 - 8f;
            for (int i = 0; i < 4; i++)
            {
                float x0 = cx0 + 2f + i * 15f;
                Flat(flat, "Parterre", x0, x0 + 12f, gz - 16f, gz, "Land_FieldGreen", 0.010f);
                Hedge(solid, new Vector3(x0, 0f, gz), new Vector3(x0 + 12f, 0f, gz));
                Hedge(solid, new Vector3(x0, 0f, gz - 16f), new Vector3(x0 + 12f, 0f, gz - 16f));
                Tree(solid, new Vector3(x0 + 6f, 0f, gz - 8f), 0.8f, ti++);
            }

            // Hotels: white with window bands, and two glass towers behind.
            float hx = p.east + 16f;
            Building(solid, flat, new Vector3(hx, 0f, -10f), new Vector3(16f, 21f, 40f), "Land_PanelWhite", 3.4f);
            Building(solid, flat, new Vector3(6f, 0f, p.north + 19f), new Vector3(44f, 17f, 14f), "Land_PanelWhite", 3.4f);
            foreach (var (x, z, ht) in new[] { (p.east + 14f, 30f, 44f), (-26f, p.north + 40f, 36f) })
            {
                Box("Tower", solid, new Vector3(x, GroundTop + ht / 2f, z), new Vector3(17f, ht, 17f), "Land_TowerGlass", false);
                for (float y = 3.6f; y < ht - 1f; y += 3.6f) Box("Floor", solid, new Vector3(x, GroundTop + y, z), new Vector3(17.4f, 0.4f, 17.4f), "White", false);
            }
            Flat(flat, "NorthWalk", p.front, p.east + 6f, p.north + 2f, p.north + 6f, "Land_Paving", 0.010f);
            for (float x = p.front + 3f; x < p.east + 4f; x += 10f) PlaceModel("Palm", solid, new Vector3(x, GroundTop, p.north + 8f), x * 17f, Vector3.one * 0.95f);
            for (float z = -28f; z < 24f; z += 10f) PlaceModel("Palm", solid, new Vector3(p.east + 4f, GroundTop, z), z * 19f);
            return SiteSignAt(land, solid, new Vector3(courtW + 1.6f, 0f, 11f), 90f);
        }
    }
}
