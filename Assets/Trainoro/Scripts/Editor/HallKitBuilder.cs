using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Trainoro.EditorTools
{
    /// <summary>
    /// M6 step 6 (ART-001, modules by Codex): dresses the hall shell with the modular kit from
    /// <c>ArtSource/Hall/export/</c>. The blockout stays underneath as invisible colliders, so the NavMesh, the door
    /// opening and tap picking are unchanged (quad colliders are one-sided: taps from the outside camera pass through).
    /// The modules are merged into one mesh per material (few draw calls). Walls and ceiling are single-sided facing in,
    /// so the orbit camera keeps seeing through the near walls; they cast two-sided shadows so the sun doesn't shine
    /// through their culled backs.
    /// </summary>
    public static partial class TrainingHallBuilder
    {
        const string HallKitSource = "ArtSource/Hall/export";
        const string HallKitFolder = "Assets/Trainoro/Art/Models/Hall";
        const string HallTextureFolder = "Assets/Trainoro/Art/Textures/Hall";
        const float HallModule = 2f;

        /// <summary>Placed modules. Ceiling_Panel / Ceiling_Light exist in ArtSource but are not used (they blocked the camera view).</summary>
        static readonly string[] HallKitModels =
            { "Wall_Plain", "Wall_Plain_Vent", "Wall_Plain_Column", "Wall_Window", "Wall_Door", "Wall_Corner" };

        // Module patterns per wall, listed along the wall's +X (north/south) or +Z (east/west) direction.
        // P plain, V vent, C column, W window, D door. East keeps its middle (club banner, 3.4–5 m) free of vents.
        const string NorthWalls = "PVPCPVPCPVP";
        const string SouthWalls = "WWWWWWWWWWW";
        const string EastWalls = "VPPPPPV";
        const string WestWalls = "PVPDPVP";

        [MenuItem("Trainoro/Update Hall Shell (keeps materials and scene)")]
        public static void UpdateHallShell()
        {
            LoadMaterials();
            var root = GameObject.Find(RootName);
            if (root == null) { Debug.LogError($"[Trainoro] No '{RootName}' in the open scene."); return; }
            if (!ApplyHallKit(root.transform)) { Debug.LogWarning("[Trainoro] Hall kit not found in ArtSource/Hall/export: shell unchanged."); return; }
            ReopenHallWallIfBuiltAtRuntime(root.transform);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
            Debug.Log("[Trainoro] Hall shell updated with the modular kit.");
        }

        /// <summary>Imports the kit, textures the shared materials and replaces the shell's visuals. False if the kit is missing.</summary>
        static bool ApplyHallKit(Transform root)
        {
            ImportHallKit();
            var models = new Dictionary<string, GameObject>();
            foreach (var m in HallKitModels)
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>($"{HallKitFolder}/{m}.fbx");
                if (go == null) return false;
                models[m] = go;
            }
            ApplyHallTextures();
            CityHallFloor(root);

            var shell = root.Find("Shell");
            var lighting = root.Find("Lighting");
            if (shell == null) return false;

            // Blockout: keep the colliders, drop the visuals.
            StripRenderers(shell.Find("Walls"));
            StripRenderers(shell.Find("Ceiling"));
            if (lighting != null)
                for (int i = lighting.childCount - 1; i >= 0; i--)
                    if (lighting.GetChild(i).name.StartsWith("LightPanel_")) Object.DestroyImmediate(lighting.GetChild(i).gameObject);

            var old = shell.Find("HallKit");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var kit = new GameObject("HallKit");
            kit.transform.SetParent(shell, false);

            float hx = HallLength / 2f, hz = HallWidth / 2f;
            void Wall(string pattern, Vector3 start, Vector3 along, Vector3 inward)
            {
                for (int i = 0; i < pattern.Length; i++)
                {
                    string model = pattern[i] switch
                    {
                        'V' => "Wall_Plain_Vent", 'C' => "Wall_Plain_Column", 'W' => "Wall_Window", 'D' => "Wall_Door", _ => "Wall_Plain",
                    };
                    var pos = start + along * (HallModule * (i + 0.5f));
                    Place(models[model], kit.transform, pos, FaceRotation(models[model], "_Wall", inward), model);
                }
            }
            Wall(NorthWalls, new Vector3(-hx, 0, hz), Vector3.right, Vector3.back);
            Wall(SouthWalls, new Vector3(-hx, 0, -hz), Vector3.right, Vector3.forward);
            Wall(EastWalls, new Vector3(hx, 0, -hz), Vector3.forward, Vector3.left);
            Wall(WestWalls, new Vector3(-hx, 0, -hz), Vector3.forward, Vector3.right);

            CityWallRibs(kit.transform); // CITY-001

            // Inside corners: centre the trim's footprint 3.5 cm in from both walls.
            var corner = models["Wall_Corner"];
            var cb = LocalBounds(corner);
            foreach (var sx in new[] { -1f, 1f })
                foreach (var sz in new[] { -1f, 1f })
                {
                    var target = new Vector3(sx * (hx - 0.035f), 0f, sz * (hz - 0.035f));
                    Place(corner, kit.transform, target - new Vector3(cb.center.x, 0f, cb.center.z), Quaternion.identity, "Wall_Corner");
                }

            // No ceiling and no hanging light fixtures (user, 2026-11-30): the fixtures sat in the orbit camera's view
            // into the hall. The hall stays open at the top; the court spot lights are unchanged.

            MergeByMaterial(kit, "HallKit", castShadows: true, addCollider: false, lightmapUVs: true);
            foreach (var r in kit.GetComponentsInChildren<MeshRenderer>())
            {
                var m = r.sharedMaterial;
                bool glowOrGlass = m == _mats["Glass"] || m == _mats["LightPanel"];
                r.shadowCastingMode = glowOrGlass ? ShadowCastingMode.Off : ShadowCastingMode.TwoSided;
            }
            GameObjectUtility.SetStaticEditorFlags(kit, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI);
            foreach (Transform c in kit.transform)
                GameObjectUtility.SetStaticEditorFlags(c.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI);
            return true;
        }

        static void ImportHallKit()
        {
            if (!Directory.Exists(HallKitSource)) return;
            EnsureFolder(HallKitFolder);
            EnsureFolder(HallTextureFolder);
            void Copy(string src, string dst)
            {
                if (File.Exists(dst) && File.GetLastWriteTimeUtc(dst) >= File.GetLastWriteTimeUtc(src)) return;
                File.Copy(src, dst, true);
            }
            foreach (var m in HallKitModels)
                if (File.Exists($"{HallKitSource}/{m}.fbx")) Copy($"{HallKitSource}/{m}.fbx", $"{HallKitFolder}/{m}.fbx");
            foreach (var t in HallTextures)
                if (File.Exists($"{HallKitSource}/textures/{t}")) Copy($"{HallKitSource}/textures/{t}", $"{HallTextureFolder}/{t}");
            AssetDatabase.Refresh();
        }

        /// <summary>Tiling albedo textures on the shared materials (colours now come from the texture).</summary>
        static void ApplyHallTextures()
        {
            void Tex(string mat, string file, Vector2 scale)
            {
                if (!_mats.TryGetValue(mat, out var m)) return;
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>($"{HallTextureFolder}/{file}");
                if (t == null) return;
                var ti = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(t));
                if (ti != null && (ti.maxTextureSize != 512 || ti.wrapMode != TextureWrapMode.Repeat))
                {
                    ti.maxTextureSize = 512;
                    ti.wrapMode = TextureWrapMode.Repeat;
                    ti.SaveAndReimport();
                }
                m.SetTexture("_BaseMap", t);
                m.SetTextureScale("_BaseMap", scale);
                if (m.HasProperty("_MainTex")) { m.SetTexture("_MainTex", t); m.SetTextureScale("_MainTex", scale); }
                m.SetColor("_BaseColor", Color.white);
                EditorUtility.SetDirty(m);
            }
            // Kit UVs are in tile units already; the floor boxes (10 × 6 m tiles, 0–1 UVs) need 4 m tiles → 2.5 × 1.5.
            Tex("Wall", "T_Wall_Block.png", Vector2.one);
            Tex("Wainscot", "T_Wainscot.png", Vector2.one);
            Tex("SportsFloor", "T_SportsFloor.png", new Vector2(SportsFloorLength / 2f / 4f, SportsFloorWidth / 2f / 4f));
            CityMaterials(); // CITY-001: the futuristic pictures on the same materials
        }

        static void Place(GameObject model, Transform parent, Vector3 pos, Quaternion rot, string name)
        {
            var inst = (GameObject)Object.Instantiate(model, parent);
            inst.name = name;
            inst.transform.localPosition = pos;
            inst.transform.localRotation = rot;
            foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true))
            {
                string key = null;
                foreach (var k in HallMaterialKeys) if (r.name.EndsWith("_" + k)) key = k;
                if (key != null && _mats.TryGetValue(key, out var mat)) r.sharedMaterial = mat;
                else Debug.LogWarning($"[Trainoro] {name}: part '{r.name}' has no known material suffix.");
            }
        }

        static readonly string[] HallTextures = { "T_Wall_Block.png", "T_Wainscot.png", "T_SportsFloor.png" };

        static readonly string[] HallMaterialKeys = { "Wall", "Wainscot", "Ceiling", "Metal", "Glass", "Wood", "LightPanel" };

        /// <summary>
        /// Yaw-only (walls) or full (ceiling parts) rotation that turns the part's average face normal to <paramref name="want"/>.
        /// Measured from the imported mesh, so the Blender → FBX axis flip doesn't have to be guessed.
        /// </summary>
        static Quaternion FaceRotation(GameObject model, string partSuffix, Vector3 want)
        {
            Vector3 n = Vector3.zero;
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!mf.name.EndsWith(partSuffix) || mf.sharedMesh == null) continue;
                var m = mf.sharedMesh;
                var normals = m.normals;
                var toRoot = model.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                foreach (var v in normals) n += toRoot.MultiplyVector(v);
            }
            if (n.sqrMagnitude < 1e-6f) return Quaternion.identity;
            n.Normalize();
            if (Mathf.Abs(want.y) > 0.5f) return Quaternion.FromToRotation(n, want);
            var flat = new Vector3(n.x, 0f, n.z);
            if (flat.sqrMagnitude < 1e-6f) return Quaternion.identity;
            return Quaternion.Euler(0f, Vector3.SignedAngle(flat.normalized, want, Vector3.up), 0f);
        }

        static Bounds LocalBounds(GameObject model)
        {
            bool has = false;
            var b = new Bounds();
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var toRoot = model.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                foreach (var v in mf.sharedMesh.vertices)
                {
                    var p = toRoot.MultiplyPoint3x4(v);
                    if (!has) { b = new Bounds(p, Vector3.zero); has = true; } else b.Encapsulate(p);
                }
            }
            return b;
        }

        /// <summary>Removes MeshRenderers/MeshFilters below <paramref name="t"/> but keeps every collider (NavMesh, picking).</summary>
        static void StripRenderers(Transform t)
        {
            if (t == null) return;
            foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true)) Object.DestroyImmediate(r);
            foreach (var f in t.GetComponentsInChildren<MeshFilter>(true)) Object.DestroyImmediate(f); // colliders keep their own mesh
        }
    }
}
