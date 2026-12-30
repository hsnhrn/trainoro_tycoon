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
            BuildSite(System.Array.Find(SiteSpecs, x => x.locality == "crownbay"));
        }

        [MenuItem("Trainoro/Crown Bay/Bake Site")]
        public static void BakeCrownSite() => BakeSites(new List<string> { System.Array.Find(SiteSpecs, x => x.locality == "crownbay").ScenePath });
    }
}
