using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEditor;
using UnityEngine;

namespace Trainoro.EditorTools
{
    /// <summary>
    /// ROOM-006: furniture for the café, gym, physio room, office, storage and shower room (front = +Z, back against the
    /// footprint's back edge). Uses the ART-007 models from ArtSource/RoomFurniture when present, else boxes at real sizes.
    /// </summary>
    public static partial class TrainingHallBuilder
    {
        const string PlaceholderMeshFolder = "Assets/Trainoro/Art/Meshes/RoomPlaceholders";
        const string RoomFurnitureSource = "ArtSource/RoomFurniture/export";
        const string RoomFurnitureFolder = "Assets/Trainoro/Art/Models/RoomFurniture";

        /// <summary>ART-007 material suffixes: the shared ART-003 palette plus three new flat colours (Blender's linear values).</summary>
        static readonly string[] RoomFurnitureMaterialKeys = { "CafeFabric", "GymMat", "ShowerTile", "LoungeFabric", "Screen", "White", "Rubber", "Metal", "Glass", "Wood" };

        struct PBox
        {
            public Vector3 c, s; public string mat;
            public PBox(float cx, float cy, float cz, float sx, float sy, float sz, string mat)
            { c = new Vector3(cx, cy, cz); s = new Vector3(sx, sy, sz); this.mat = mat; }
        }

        /// <summary>Model key, id, name, role, places, price, description, boxes (z = 0 is the back; +Z the front).</summary>
        static readonly (string model, string id, string name, RoomRole role, int units, int price, string description, PBox[] boxes)[] PlaceholderItems =
        {
            ("CafeCounter", "room.cafecounter", "Café counter", RoomRole.CafeCounter, 0, 900, "A café needs one: drinks and snacks are served here.", new[]
            {
                new PBox(0f, 0.5f, 0.35f, 1.9f, 1.0f, 0.6f, "Wood"), new PBox(0f, 1.03f, 0.35f, 2.0f, 0.06f, 0.7f, "Dark"),
                new PBox(-0.55f, 1.2f, 0.2f, 0.35f, 0.3f, 0.3f, "Metal"), new PBox(0.5f, 1.15f, 0.25f, 0.5f, 0.18f, 0.3f, "Light"),
            }),
            ("CafeTable", "room.cafetable", "Café table + 4 chairs", RoomRole.CafeTable, 4, 300, "4 café seats: more guests a day.", new[]
            {
                new PBox(0f, 0.37f, 0.72f, 0.08f, 0.74f, 0.08f, "Metal"), new PBox(0f, 0.75f, 0.72f, 0.75f, 0.04f, 0.75f, "Wood"),
                new PBox(-0.6f, 0.23f, 0.72f, 0.42f, 0.46f, 0.42f, "Fabric"), new PBox(0.6f, 0.23f, 0.72f, 0.42f, 0.46f, 0.42f, "Fabric"),
                new PBox(0f, 0.23f, 0.12f, 0.42f, 0.46f, 0.42f, "Fabric"), new PBox(0f, 0.23f, 1.32f, 0.42f, 0.46f, 0.42f, "Fabric"),
            }),
            ("ExerciseBike", "room.bike", "Exercise bike", RoomRole.GymMachine, 1, 700, "1 gym machine: players warm up and train fitness.", new[]
            {
                new PBox(0f, 0.06f, 0.45f, 0.5f, 0.12f, 0.9f, "Dark"), new PBox(0f, 0.45f, 0.25f, 0.08f, 0.7f, 0.08f, "Metal"),
                new PBox(0f, 0.85f, 0.25f, 0.3f, 0.08f, 0.28f, "Fabric"), new PBox(0f, 0.6f, 0.75f, 0.08f, 1.0f, 0.08f, "Metal"),
                new PBox(0f, 1.1f, 0.75f, 0.5f, 0.06f, 0.1f, "Dark"), new PBox(0f, 0.35f, 0.55f, 0.06f, 0.4f, 0.4f, "Light"),
            }),
            ("WeightBench", "room.weightbench", "Weight bench", RoomRole.GymMachine, 1, 500, "1 gym machine: strength training.", new[]
            {
                new PBox(0f, 0.43f, 0.7f, 0.32f, 0.1f, 1.2f, "Fabric"), new PBox(0f, 0.2f, 0.7f, 0.1f, 0.4f, 1.0f, "Metal"),
                new PBox(-0.5f, 0.6f, 0.15f, 0.06f, 1.2f, 0.06f, "Metal"), new PBox(0.5f, 0.6f, 0.15f, 0.06f, 1.2f, 0.06f, "Metal"),
                new PBox(0f, 1.05f, 0.15f, 1.4f, 0.04f, 0.04f, "Metal"), new PBox(-0.6f, 1.05f, 0.15f, 0.05f, 0.35f, 0.35f, "Dark"),
                new PBox(0.6f, 1.05f, 0.15f, 0.05f, 0.35f, 0.35f, "Dark"),
            }),
            ("GymMat", "room.gymmat", "Gym mat", RoomRole.GymMachine, 1, 150, "1 gym place: stretching and core work.", new[]
            {
                new PBox(0f, 0.015f, 0.9f, 0.9f, 0.03f, 1.8f, "Mat"),
            }),
            ("TreatmentBed", "room.physiobed", "Treatment bed", RoomRole.TreatmentBed, 1, 800, "A physio room needs one: the squad recovers better.", new[]
            {
                new PBox(0f, 0.6f, 0.4f, 1.9f, 0.12f, 0.7f, "Fabric"), new PBox(-0.8f, 0.27f, 0.4f, 0.06f, 0.54f, 0.6f, "Metal"),
                new PBox(0.8f, 0.27f, 0.4f, 0.06f, 0.54f, 0.6f, "Metal"), new PBox(-0.82f, 0.7f, 0.4f, 0.3f, 0.08f, 0.5f, "Light"),
            }),
            ("OfficeDesk", "room.officedesk", "Office desk", RoomRole.OfficeDesk, 1, 400, "An office needs one: a base for the coaches.", new[]
            {
                new PBox(0f, 0.74f, 0.35f, 1.4f, 0.04f, 0.7f, "Wood"), new PBox(-0.65f, 0.36f, 0.35f, 0.05f, 0.72f, 0.65f, "Metal"),
                new PBox(0.65f, 0.36f, 0.35f, 0.05f, 0.72f, 0.65f, "Metal"), new PBox(0.25f, 0.95f, 0.2f, 0.5f, 0.35f, 0.04f, "Dark"),
                new PBox(0f, 0.25f, 1.0f, 0.48f, 0.5f, 0.48f, "Fabric"),
            }),
            ("StorageShelf", "room.shelf", "Storage shelf", RoomRole.StorageShelf, 1, 250, "Storage needs one: kit is stored properly and wears slower.", new[]
            {
                new PBox(-0.48f, 1.0f, 0.22f, 0.04f, 2.0f, 0.42f, "Metal"), new PBox(0.48f, 1.0f, 0.22f, 0.04f, 2.0f, 0.42f, "Metal"),
                new PBox(0f, 0.1f, 0.22f, 0.96f, 0.03f, 0.42f, "Metal"), new PBox(0f, 0.75f, 0.22f, 0.96f, 0.03f, 0.42f, "Metal"),
                new PBox(0f, 1.4f, 0.22f, 0.96f, 0.03f, 0.42f, "Metal"), new PBox(0f, 1.98f, 0.22f, 0.96f, 0.03f, 0.42f, "Metal"),
                new PBox(-0.2f, 0.28f, 0.22f, 0.4f, 0.32f, 0.36f, "Light"), new PBox(0.2f, 0.92f, 0.22f, 0.45f, 0.3f, 0.36f, "Mat"),
            }),
            ("ShowerStall", "room.shower", "Shower stall", RoomRole.Shower, 1, 600, "1 shower (in a shower room or a changing room): members like a shower after playing.", new[]
            {
                new PBox(0f, 0.04f, 0.45f, 0.9f, 0.08f, 0.9f, "Tile"), new PBox(0f, 1.05f, 0.03f, 0.9f, 2.1f, 0.06f, "Tile"),
                new PBox(-0.42f, 1.05f, 0.45f, 0.06f, 2.1f, 0.9f, "Tile"), new PBox(0.42f, 1.05f, 0.45f, 0.06f, 2.1f, 0.9f, "Tile"),
                new PBox(0f, 1.95f, 0.18f, 0.18f, 0.04f, 0.18f, "Metal"),
            }),
        };

        static readonly Dictionary<string, (Color colour, float smooth, float metal)> PlaceholderMats = new Dictionary<string, (Color, float, float)>
        {
            { "Wood", (new Color(0.6f, 0.44f, 0.3f), 0.35f, 0f) },
            { "Dark", (new Color(0.16f, 0.17f, 0.19f), 0.4f, 0f) },
            { "Metal", (new Color(0.7f, 0.72f, 0.74f), 0.6f, 0.7f) },
            { "Light", (new Color(0.9f, 0.9f, 0.88f), 0.4f, 0f) },
            { "Fabric", (new Color(0.22f, 0.36f, 0.55f), 0.15f, 0f) },
            { "Mat", (new Color(0.2f, 0.55f, 0.5f), 0.2f, 0f) },
            { "Tile", (new Color(0.86f, 0.9f, 0.92f), 0.7f, 0f) },
        };

        /// <summary>Builds the ROOM-006 props and their equipment (added to <paramref name="furniture"/> and the kit).</summary>
        static void BuildPlaceholderItems(RoomKit kit, List<EquipmentDefinition> furniture, Quaternion toPlusZ)
        {
            EnsureFolder(PlaceholderMeshFolder);
            ImportRoomFurniture();
            foreach (var it in PlaceholderItems)
            {
                var root = new GameObject(it.model);
                try
                {
                    var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{RoomFurnitureFolder}/{it.model}.fbx");
                    if (model != null) PlaceRoomFurniture(model, root.transform, toPlusZ, it.model);
                    else BuildBoxes(root, it.model, it.boxes);
                    var bounds = Measure(root);
                    var fp = new Vector2Int(Mathf.Max(1, Mathf.CeilToInt(bounds.size.x / HallLayout.CellSize - 0.1f)),
                                            Mathf.Max(1, Mathf.CeilToInt(bounds.size.z / HallLayout.CellSize - 0.1f)));
                    float shiftZ = bounds.min.z + fp.y * HallLayout.CellSize / 2f;
                    foreach (Transform child in root.transform) child.localPosition -= new Vector3(bounds.center.x, 0f, shiftZ);
                    var prop = SaveRoomProp(root, it.model, true);
                    kit.props.RemoveAll(p => p.key == it.model);
                    kit.props.Add(prop);
                    var def = Equip(it.id, it.name, it.description, it.price, fp, 1, EquipmentCategory.Room, prop.prefab, d => d.roomUnits = it.units);
                    def.roomRole = it.role;
                    def.onWall = false;
                    def.prefab = prop.prefab;
                    def.footprint = fp;
                    EditorUtility.SetDirty(def);
                    furniture.Add(def);
                }
                finally { Object.DestroyImmediate(root); }
            }
        }

        /// <summary>Copies the ART-007 FBXs into the project (only when newer) and makes them readable (merged at runtime).</summary>
        static void ImportRoomFurniture()
        {
            if (!System.IO.Directory.Exists(RoomFurnitureSource)) return;
            EnsureFolder(RoomFurnitureFolder);
            foreach (var it in PlaceholderItems)
            {
                string src = $"{RoomFurnitureSource}/{it.model}.fbx", dst = $"{RoomFurnitureFolder}/{it.model}.fbx";
                if (!System.IO.File.Exists(src)) continue;
                if (!System.IO.File.Exists(dst) || System.IO.File.GetLastWriteTimeUtc(dst) < System.IO.File.GetLastWriteTimeUtc(src))
                    System.IO.File.Copy(src, dst, true);
            }
            AssetDatabase.Refresh();
            foreach (var it in PlaceholderItems) MakeReadable($"{RoomFurnitureFolder}/{it.model}.fbx");
        }

        /// <summary>One ART-007 model under <paramref name="parent"/>, turned to face +Z, parts on the shared materials.</summary>
        static void PlaceRoomFurniture(GameObject model, Transform parent, Quaternion toPlusZ, string name)
        {
            var inst = (GameObject)Object.Instantiate(model, parent);
            inst.name = name;
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = toPlusZ;
            foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true))
            {
                string key = null;
                foreach (var k in RoomFurnitureMaterialKeys) if (r.name.EndsWith("_" + k)) { key = k; break; }
                if (key != null) r.sharedMaterial = RoomFurnitureMaterial(key);
                else Debug.LogWarning($"[Trainoro] Room furniture {name}: part '{r.name}' has no known material suffix.");
            }
        }

        static Material RoomFurnitureMaterial(string key)
        {
            // ART-007 uses "Screen" for dark upholstery too (office chair): no glow, the screens read as switched off.
            if (key == "Screen") key = "RoomFurnitureDark";
            if (_mats.TryGetValue(key, out var m) && m != null) return m;
            // New ART-007 colours: Blender's linear values, converted so they look like the review renders.
            switch (key)
            {
                case "CafeFabric": m = Mat("CafeFabric", new Color(0.54f, 0.199f, 0.101f).gamma, 0.15f); break;
                case "GymMat": m = Mat("GymMat", new Color(0.038f, 0.169f, 0.181f).gamma, 0.2f); break;
                case "RoomFurnitureDark": m = Mat("RoomFurnitureDark", new Color(0.05f, 0.08f, 0.12f).gamma, 0.5f); break;
                case "ShowerTile": m = Mat("ShowerTile", new Color(0.69f, 0.81f, 0.80f).gamma, 0.7f); break;
                default: m = Mat("RoomPH_Light", new Color(0.9f, 0.9f, 0.88f), 0.4f); Debug.LogWarning($"[Trainoro] Room furniture: no material '{key}'."); break;
            }
            return _mats[key] = m;
        }

        /// <summary>The placeholder: one child per material, boxes merged into one mesh each.</summary>
        static void BuildBoxes(GameObject root, string model, PBox[] boxes)
        {
            var byMat = new Dictionary<string, List<PBox>>();
            foreach (var b in boxes)
            {
                if (!byMat.TryGetValue(b.mat, out var l)) byMat[b.mat] = l = new List<PBox>();
                l.Add(b);
            }
            foreach (var kv in byMat)
            {
                var (colour, smooth, metal) = PlaceholderMats[kv.Key];
                var go = new GameObject(kv.Key);
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = SaveBoxMesh($"{model}_{kv.Key}", kv.Value);
                go.AddComponent<MeshRenderer>().sharedMaterial = Mat($"RoomPH_{kv.Key}", colour, smooth, metal);
            }
        }

        /// <summary>One readable mesh of boxes (24 vertices each, flat normals, metre UVs), saved as an asset.</summary>
        static Mesh SaveBoxMesh(string name, List<PBox> boxes)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            var dirs = new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (var b in boxes)
            {
                foreach (var d in dirs)
                {
                    var u = Mathf.Abs(d.y) > 0.5f ? Vector3.right : Vector3.Cross(Vector3.up, d).normalized;
                    var w = Vector3.Cross(d, u);
                    var h = b.s * 0.5f;
                    Vector3 P(float a, float c) => b.c + Vector3.Scale(d, h) + Vector3.Scale(u * a, h) + Vector3.Scale(w * c, h);
                    int i = v.Count;
                    foreach (var (a, c) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) })
                    {
                        var p = P(a, c);
                        v.Add(p); n.Add(d); uv.Add(new Vector2(Vector3.Dot(p, u), Vector3.Dot(p, w)));
                    }
                    // Front faces point along d: cross(p1 − p0, p2 − p0) must point along d.
                    bool along = Vector3.Dot(Vector3.Cross(v[i + 1] - v[i], v[i + 2] - v[i]), d) > 0f;
                    if (along) t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
                    else t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
                }
            }
            string path = $"{PlaceholderMeshFolder}/{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool created = mesh == null;
            if (created) mesh = new Mesh { name = name };
            mesh.Clear();
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            if (created) AssetDatabase.CreateAsset(mesh, path);
            else EditorUtility.SetDirty(mesh);
            return mesh;
        }
    }
}
