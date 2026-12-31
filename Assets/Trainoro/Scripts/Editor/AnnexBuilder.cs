using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Trainoro.EditorTools
{
    /// <summary>
    /// M6 step 7 (ART-003, models by Codex): the entrance annex west of the hall: glass entrance, reception / foyer and
    /// changing room (x −17 … −11, z −7 … +7, 3 m walls, no ceiling). Placements come from Codex's
    /// <c>ArtSource/Annex/layout.json</c> as is. Visuals are merged into one mesh per material; walking is driven by
    /// invisible box colliders (walls, partition, furniture) that the runtime NavMesh bake picks up.
    /// People enter and leave at <c>Annex/EntrancePoint</c> (just inside the glass doors).
    /// </summary>
    public static partial class TrainingHallBuilder
    {
        const string AnnexSource = "ArtSource/Annex";
        const string AnnexModelFolder = "Assets/Trainoro/Art/Models/Annex";
        const string AnnexTextureFolder = "Assets/Trainoro/Art/Textures/Annex";
        public const string AnnexRootName = "Annex";
        public const string AnnexEntranceName = "EntrancePoint";

        // Annex inside bounds (game metres).
        const float AnnexXMin = -17f, AnnexXMax = -11f, AnnexZMin = -7f, AnnexZMax = 7f, AnnexHeight = 3f;
        const float AnnexEntranceZ = -4f, AnnexEntranceWidth = 1.8f;
        const float PartitionZ = 1f, PartitionDoorX = -14f, PartitionDoorWidth = 0.9f, PartitionHeight = 2.4f;
        const float HallDoorWidth = 1.8f, HallDoorTop = 2.56f; // ART-001 Wall_Door: 1.8 m opening, metal frame to 2.56 m

        static readonly string[] AnnexModels =
        {
            "Annex_Wall_Plain", "Annex_Wall_Window", "Annex_Entrance", "Annex_Corner", "Annex_Partition", "Annex_Partition_Door",
            "ReceptionDesk", "ReceptionSet", "WaitingChairs", "TrophyCabinet", "NoticeBoard", "PlantPot", "LockerBank", "ChangingBench",
            "CoatRail", "Sign_Reception", "Sign_Changing", "DoorMat",
        };

        /// <summary>Free-standing furniture: gets a box collider so people walk around it (walls get explicit boxes).</summary>
        static readonly HashSet<string> AnnexSolidProps = new HashSet<string>
            { "ReceptionDesk", "WaitingChairs", "TrophyCabinet", "PlantPot", "LockerBank", "ChangingBench" };

        static readonly string[] AnnexMaterialKeys =
            { "City", "LoungeFabric", "Locker", "Trophy", "Signs", "Plant", "Screen", "White", "Banner", "Rubber", "Wall", "Metal", "Glass", "Wood" };

        static readonly string[] AnnexTextures = { "T_AnnexFloor.png", "T_Signs.png", "T_Plant.png" };

        [System.Serializable] class AnnexLayout { public List<AnnexItem> items; }
        [System.Serializable] class AnnexItem { public string model; public float x, z; public string front; }

        [MenuItem("Trainoro/Update Annex (keeps materials and scene)")]
        public static void UpdateAnnex()
        {
            LoadMaterials();
            var root = GameObject.Find(RootName);
            if (root == null) { Debug.LogError($"[Trainoro] No '{RootName}' in the open scene."); return; }
            if (!ApplyHallKit(root.transform)) Debug.LogWarning("[Trainoro] Hall kit missing: hall shell unchanged.");
            if (!ApplyAnnex(root.transform)) { Debug.LogWarning("[Trainoro] Annex kit not found in ArtSource/Annex: annex unchanged."); return; }
            ReopenHallWallIfBuiltAtRuntime(root.transform);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
            Debug.Log("[Trainoro] Entrance annex built.");
        }

        /// <summary>Imports the ART-003 models and builds the annex under the hall root. False if the kit is missing.</summary>
        static bool ApplyAnnex(Transform root)
        {
            string layoutPath = $"{AnnexSource}/layout.json";
            if (!File.Exists(layoutPath)) return false;
            ImportAnnexKit();
            var models = new Dictionary<string, GameObject>();
            foreach (var m in AnnexModels)
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>($"{AnnexModelFolder}/{m}.fbx");
                if (go == null) return false;
                models[m] = go;
            }
            var layout = JsonUtility.FromJson<AnnexLayout>(File.ReadAllText(layoutPath));
            if (layout?.items == null || layout.items.Count == 0) return false;
            CreateAnnexMaterials();

            var old = root.Find(AnnexRootName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var annex = Child(AnnexRootName, root);
            var visual = Child("Visual", annex);
            var colliders = Child("Colliders", annex);
            var changing = Child("ChangingRoom", annex);
            var foyer = Child("Foyer", annex);

            // Every Codex model shares one export convention, so its front (Blender −Y) is measured once on a wall face.
            var front = Quaternion.Inverse(FaceRotation(models["Annex_Wall_Plain"], "_Wall", Vector3.forward)) * Vector3.forward;
            foreach (var item in layout.items)
            {
                if (!models.TryGetValue(item.model, out var model)) { Debug.LogWarning($"[Trainoro] Annex layout: unknown model '{item.model}'."); continue; }
                var want = item.front switch { "+x" => Vector3.right, "-x" => Vector3.left, "-z" => Vector3.back, _ => Vector3.forward };
                var rot = Quaternion.Euler(0f, Vector3.SignedAngle(front, want, Vector3.up), 0f);
                var pos = new Vector3(item.x, 0f, item.z);
                PlaceAnnex(model, visual, pos, rot, item.model);
                if (AnnexSolidProps.Contains(item.model)) AnnexPropCollider(colliders, model, pos, rot, item.model);
                if (item.model == "ChangingBench" || item.model == "LockerBank") ChangingSpots(changing, item.model, pos, want);
                if (item.model == "WaitingChairs") WaitingChairSeats(foyer, pos, want);
            }

            FoyerStandingSpots(foyer);
            BuildHallSideSkin(visual);
            BuildAnnexColliders(colliders);

            var floor = Box("AnnexFloor", annex, new Vector3((AnnexXMin + AnnexXMax) / 2f, -0.05f, (AnnexZMin + AnnexZMax) / 2f),
                            new Vector3(AnnexXMax - AnnexXMin, 0.1f, AnnexZMax - AnnexZMin), "AnnexFloor");
            floor.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            var entrance = Child(AnnexEntranceName, annex);
            entrance.localPosition = new Vector3(AnnexXMin + 0.6f, 0f, AnnexEntranceZ - 0.14f); // on the door mat

            MergeByMaterial(visual.gameObject, "Annex", castShadows: true, addCollider: false, lightmapUVs: true);
            foreach (var r in visual.GetComponentsInChildren<MeshRenderer>())
            {
                var m = r.sharedMaterial;
                r.shadowCastingMode = m == _mats["Glass"] ? ShadowCastingMode.Off : ShadowCastingMode.TwoSided;
            }
            GameObjectUtility.SetStaticEditorFlags(visual.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI);
            foreach (Transform c in visual) GameObjectUtility.SetStaticEditorFlags(c.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI);

            OpenHallDoorForAnnex(root);
            WidenCameraForAnnex();
            return true;
        }

        static void ImportAnnexKit()
        {
            EnsureFolder(AnnexModelFolder);
            EnsureFolder(AnnexTextureFolder);
            void Copy(string src, string dst)
            {
                if (!File.Exists(src)) return;
                if (File.Exists(dst) && File.GetLastWriteTimeUtc(dst) >= File.GetLastWriteTimeUtc(src)) return;
                File.Copy(src, dst, true);
            }
            foreach (var m in AnnexModels) Copy(ModelSource($"{AnnexSource}/export", "Annex", m), $"{AnnexModelFolder}/{m}.fbx");
            foreach (var t in AnnexTextures) Copy($"{AnnexSource}/export/textures/{t}", $"{AnnexTextureFolder}/{t}");
            AssetDatabase.Refresh();
        }

        /// <summary>CITY-001: the futuristic model of a piece of furniture if there is one (same name and size), else the earlier one.</summary>
        static string ModelSource(string earlier, string folder, string model)
        {
            string city = $"ArtSource/Concepts/FutureCity/export/{folder}/{model}.fbx";
            return File.Exists(city) ? city : $"{earlier}/{model}.fbx";
        }

        /// <summary>New ART-003 materials (created once, then only their textures are refreshed).</summary>
        static void CreateAnnexMaterials()
        {
            Material Ensure(string name, System.Func<Material> make)
            {
                if (!_mats.TryGetValue(name, out var m) || m == null) _mats[name] = m = make();
                return m;
            }
            Ensure("Locker", () => Mat("Locker", new Color(0.56f, 0.66f, 0.72f), 0.45f, 0.3f));
            Ensure("Trophy", () => Mat("Trophy", new Color(0.86f, 0.68f, 0.26f), 0.75f, 0.9f));
            var signs = Ensure("Signs", () => Mat("Signs", Color.white, 0.2f));
            var plant = Ensure("Plant", () => Mat("Plant", Color.white, 0.1f));
            var floor = Ensure("AnnexFloor", () => Mat("AnnexFloor", Color.white, 0.35f));

            Texture2D Tex(string file, int maxSize, bool alpha)
            {
                string path = $"{AnnexTextureFolder}/{file}";
                if (AssetImporter.GetAtPath(path) is TextureImporter ti)
                {
                    var wrap = file == "T_AnnexFloor.png" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                    if (ti.maxTextureSize != maxSize || ti.wrapMode != wrap || ti.alphaIsTransparency != alpha)
                    {
                        ti.maxTextureSize = maxSize;
                        ti.wrapMode = wrap;
                        ti.alphaIsTransparency = alpha;
                        ti.SaveAndReimport();
                    }
                }
                return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            void Apply(Material m, Texture2D t, Vector2 scale)
            {
                if (t == null) return;
                m.SetTexture("_BaseMap", t);
                m.SetTextureScale("_BaseMap", scale);
                if (m.HasProperty("_MainTex")) { m.SetTexture("_MainTex", t); m.SetTextureScale("_MainTex", scale); }
                m.SetColor("_BaseColor", Color.white);
                EditorUtility.SetDirty(m);
            }
            Apply(signs, Tex("T_Signs.png", 256, false), Vector2.one);
            Apply(plant, Tex("T_Plant.png", 128, true), Vector2.one);
            // The floor is a cube (0–1 UVs per face): 6 × 14 m at 2 m per tile.
            Apply(floor, Tex("T_AnnexFloor.png", 512, false), new Vector2((AnnexXMax - AnnexXMin) / 2f, (AnnexZMax - AnnexZMin) / 2f));

            // Leaves: alpha clip, both sides (cards seen from behind).
            plant.SetFloat("_AlphaClip", 1f);
            plant.SetFloat("_Cutoff", 0.5f);
            plant.EnableKeyword("_ALPHATEST_ON");
            plant.SetFloat("_Cull", (float)CullMode.Off);
            plant.renderQueue = (int)RenderQueue.AlphaTest;
            plant.doubleSidedGI = true;
            EditorUtility.SetDirty(plant);
            AssetDatabase.SaveAssets();
        }

        static void PlaceAnnex(GameObject model, Transform parent, Vector3 pos, Quaternion rot, string name)
        {
            var inst = (GameObject)Object.Instantiate(model, parent);
            inst.name = name;
            inst.transform.localPosition = pos;
            inst.transform.localRotation = rot;
            foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true))
            {
                string key = null;
                foreach (var k in AnnexMaterialKeys) if (r.name.EndsWith("_" + k)) { key = k; break; }
                if (key != null && _mats.TryGetValue(key, out var mat)) r.sharedMaterial = mat;
                else Debug.LogWarning($"[Trainoro] Annex {name}: part '{r.name}' has no known material suffix.");
            }
        }

        /// <summary>
        /// Changing-room markers read by <c>ClubLifeDirector</c> (M6 step 8). Benches: two seats in front, one behind (no backrest, 1.6 m
        /// long), marker on the bench's centre line (the seat point; the pose's feet land ~0.2 m in front, at the edge),
        /// forward = the way the person faces. Lockers: two standing spots 0.7 m in front of the bank (front 0.28 m from
        /// its pivot), forward = towards the locker.
        /// </summary>
        static void ChangingSpots(Transform parent, string model, Vector3 pos, Vector3 front)
        {
            var along = Vector3.Cross(Vector3.up, front).normalized;
            void Marker(string name, Vector3 at, Vector3 facing)
            {
                // Two banks meeting in a corner would put spots on top of each other: keep the first.
                if (name == "Locker")
                    foreach (Transform o in parent)
                        if (o.name.StartsWith("Locker") && (o.localPosition - at).sqrMagnitude < 0.55f * 0.55f) return;
                var t = Child($"{name}_{parent.childCount}", parent);
                t.localPosition = at;
                t.localRotation = Quaternion.LookRotation(facing, Vector3.up);
            }
            if (model == "ChangingBench")
            {
                // Front side: two seats; back side: one in the middle, staggered so back-to-back sitters don't overlap.
                foreach (var off in new[] { -0.4f, 0.4f }) Marker("Seat", pos + along * off, front);
                Marker("Seat", pos, -front);
            }
            else
            {
                foreach (var off in new[] { -0.3f, 0.3f })
                    Marker("Locker", pos + front * 0.7f + along * off, -front);
            }
        }

        /// <summary>
        /// Foyer queue for the changing room (DR-027): the three seats of the waiting chairs (1.7 m beam, seat point on the
        /// centre line, facing the chairs' front).
        /// </summary>
        static void WaitingChairSeats(Transform parent, Vector3 pos, Vector3 front)
        {
            var along = Vector3.Cross(Vector3.up, front).normalized;
            foreach (var off in new[] { -0.57f, 0f, 0.57f })
            {
                var t = Child($"Wait_Seat_{parent.childCount}", parent);
                t.localPosition = pos + along * off;
                t.localRotation = Quaternion.LookRotation(front, Vector3.up);
            }
        }

        /// <summary>
        /// Foyer queue standing spots: along the plain west wall north of the entrance (z −2.6 … +0.2), 0.55 m off the
        /// wall, facing into the foyer. Kept clear of ART-003's walking strips (entrance → hall door ≥ 1.4 m away).
        /// </summary>
        static void FoyerStandingSpots(Transform parent)
        {
            foreach (var z in new[] { -2.6f, -1.9f, -1.2f, -0.5f, 0.2f })
            {
                var t = Child($"Wait_Stand_{parent.childCount}", parent);
                t.localPosition = new Vector3(AnnexXMin + 0.55f, 0f, z);
                t.localRotation = Quaternion.LookRotation(Vector3.right, Vector3.up);
            }
        }

        static void AnnexPropCollider(Transform parent, GameObject model, Vector3 pos, Quaternion rot, string name)
        {
            var b = LocalBounds(model);
            var go = new GameObject($"Col_{name}");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            var box = go.AddComponent<BoxCollider>();
            box.center = b.center;
            box.size = b.size;
        }

        /// <summary>Invisible walls for walking: outer walls with the entrance gap, partition with its door gap.</summary>
        static void BuildAnnexColliders(Transform parent)
        {
            const float t = 0.12f;
            void Wall(string name, float x0, float x1, float z0, float z1, float h)
            {
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.transform.localPosition = new Vector3((x0 + x1) / 2f, h / 2f, (z0 + z1) / 2f);
                go.AddComponent<BoxCollider>().size = new Vector3(Mathf.Max(x1 - x0, t), h, Mathf.Max(z1 - z0, t));
            }
            float e0 = AnnexEntranceZ - AnnexEntranceWidth / 2f, e1 = AnnexEntranceZ + AnnexEntranceWidth / 2f;
            Wall("Col_West_S", AnnexXMin - t, AnnexXMin, AnnexZMin - t, e0, AnnexHeight);
            Wall("Col_West_N", AnnexXMin - t, AnnexXMin, e1, AnnexZMax + t, AnnexHeight);
            Wall("Col_North", AnnexXMin - t, AnnexXMax, AnnexZMax, AnnexZMax + t, AnnexHeight);
            Wall("Col_South", AnnexXMin - t, AnnexXMax, AnnexZMin - t, AnnexZMin, AnnexHeight);
            float d0 = PartitionDoorX - PartitionDoorWidth / 2f, d1 = PartitionDoorX + PartitionDoorWidth / 2f;
            Wall("Col_Partition_W", AnnexXMin, d0, PartitionZ - 0.02f, PartitionZ + 0.12f, PartitionHeight);
            Wall("Col_Partition_E", d1, AnnexXMax, PartitionZ - 0.02f, PartitionZ + 0.12f, PartitionHeight);
        }

        /// <summary>
        /// The hall's west wall faces only into the hall, so the annex gets its own 3 m skin on x = −11 facing west,
        /// with the hall door opening (UVs in metres like the kit walls; metal skirting like Annex_Wall_Plain).
        /// </summary>
        static void BuildHallSideSkin(Transform parent)
        {
            const float x = AnnexXMax - 0.005f, skirt = 0.1f;
            float d = HallDoorWidth / 2f;
            var wall = new List<(float z0, float z1, float y0, float y1)>
            {
                (AnnexZMin, -d, skirt, AnnexHeight), (d, AnnexZMax, skirt, AnnexHeight), (-d, d, HallDoorTop, AnnexHeight),
            };
            var skirting = new List<(float z0, float z1, float y0, float y1)> { (AnnexZMin, -d, 0f, skirt), (d, AnnexZMax, 0f, skirt) };
            SkinMesh("HallSide_Wall", parent, x, wall, "Wall");
            SkinMesh("HallSide_Metal", parent, x, skirting, "Metal");
        }

        static void SkinMesh(string name, Transform parent, float x, List<(float z0, float z1, float y0, float y1)> quads, string mat)
        {
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            foreach (var q in quads)
            {
                int i = verts.Count;
                // Facing −x: seen from the annex, +z is to the left, so wind (z1→z0) for a front face toward −x.
                verts.Add(new Vector3(x, q.y0, q.z1)); verts.Add(new Vector3(x, q.y0, q.z0));
                verts.Add(new Vector3(x, q.y1, q.z0)); verts.Add(new Vector3(x, q.y1, q.z1));
                uvs.Add(new Vector2(-q.z1, q.y0)); uvs.Add(new Vector2(-q.z0, q.y0));
                uvs.Add(new Vector2(-q.z0, q.y1)); uvs.Add(new Vector2(-q.z1, q.y1));
                tris.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals(); mesh.RecalculateTangents(); mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = _mats[mat];
        }

        /// <summary>
        /// The hall door had one closed leaf (blockout collider + ART-001 wood). People now walk in through it, so the
        /// closed leaf goes: its collider is removed and its triangles (all within 10 cm of the wall plane) are cut from
        /// the merged hall-kit wood and glass meshes. The open leaf (swung into the hall) stays.
        /// </summary>
        static void OpenHallDoorForAnnex(Transform root)
        {
            var closed = root.Find("Shell/Walls/DoorFrame/DoorLeaf_Closed");
            if (closed != null) Object.DestroyImmediate(closed.gameObject);

            var kit = root.Find("Shell/HallKit");
            if (kit == null) return;
            foreach (var mf in kit.GetComponentsInChildren<MeshFilter>())
            {
                var mat = mf.GetComponent<MeshRenderer>()?.sharedMaterial;
                if ((mat != _mats["Wood"] && mat != _mats["Glass"]) || mf.sharedMesh == null) continue; // leaf + its window
                var mesh = mf.sharedMesh;
                var v = mesh.vertices;
                var toWorld = mf.transform.localToWorldMatrix;
                var keep = new List<int>();
                var tris = mesh.triangles;
                int removed = 0;
                for (int i = 0; i < tris.Length; i += 3)
                {
                    bool leaf = true;
                    for (int k = 0; k < 3; k++)
                    {
                        var p = toWorld.MultiplyPoint3x4(v[tris[i + k]]);
                        // Closed leaf: lies in the west wall's plane inside the door opening (the open leaf sticks out).
                        if (Mathf.Abs(p.x - AnnexXMax) > 0.1f || Mathf.Abs(p.z) > HallDoorWidth / 2f + 0.05f || p.y > HallDoorTop) leaf = false;
                    }
                    if (leaf) { removed++; continue; }
                    keep.Add(tris[i]); keep.Add(tris[i + 1]); keep.Add(tris[i + 2]);
                }
                if (removed == 0) continue;
                mesh.SetTriangles(keep, 0);
                mesh.RecalculateBounds();
                EditorUtility.SetDirty(mesh);
                Debug.Log($"[Trainoro] Hall door: removed the closed leaf ({removed} triangles) from {mesh.name}.");
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>Lets the orbit camera pan over the annex.</summary>
        static void WidenCameraForAnnex()
        {
            var orbit = Object.FindFirstObjectByType<OrbitCameraController>();
            if (orbit == null) return;
            orbit.focusBoundsMin = new Vector2(AnnexXMin + 1f, orbit.focusBoundsMin.y);
            EditorUtility.SetDirty(orbit);
        }
    }
}
