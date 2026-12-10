using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Trainoro.EditorTools
{
    /// <summary>
    /// ART-011: the maintenance crew's repair props (Codex models: toolbox, spanner, warning cone). Copies the FBXs from
    /// <c>ArtSource/RepairProps/export</c> (only when newer), puts their parts on the shared materials by suffix, saves
    /// prefabs and gives them to the people director of the open TrainingHall scene. Safe to run again.
    /// </summary>
    public static class RepairPropsBuilder
    {
        const string Source = "ArtSource/RepairProps/export";
        const string ModelFolder = "Assets/Trainoro/Art/Models/RepairProps";
        const string PrefabFolder = "Assets/Trainoro/Prefabs/Repair";
        const string MaterialFolder = "Assets/Trainoro/Materials";
        static readonly string[] Models = { "Toolbox", "Spanner", "WarningCone" };

        [MenuItem("Trainoro/People/Build Repair Props (ART-011)")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[Trainoro] Leave Play Mode first."); return; }
            Directory.CreateDirectory(ModelFolder);
            Directory.CreateDirectory(PrefabFolder);
            foreach (var m in Models)
            {
                string src = $"{Source}/{m}.fbx", dst = $"{ModelFolder}/{m}.fbx";
                if (!File.Exists(src)) { Debug.LogWarning($"[Trainoro] ART-011: {src} missing"); continue; }
                if (!File.Exists(dst) || File.GetLastWriteTimeUtc(dst) < File.GetLastWriteTimeUtc(src)) File.Copy(src, dst, true);
            }
            AssetDatabase.Refresh();

            var director = Object.FindFirstObjectByType<ClubLifeDirector>();
            var report = new System.Text.StringBuilder("[Trainoro] ART-011 repair props:");
            foreach (var m in Models)
            {
                string path = $"{ModelFolder}/{m}.fbx";
                if (AssetImporter.GetAtPath(path) is ModelImporter mi)
                {
                    mi.materialImportMode = ModelImporterMaterialImportMode.None;
                    mi.importAnimation = false;
                    mi.animationType = ModelImporterAnimationType.None;
                    mi.importCameras = false;
                    mi.importLights = false;
                    mi.isReadable = false;
                    mi.SaveAndReimport();
                }
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (model == null) continue;
                var prefab = MakePrefab(m, model, out int tris, out Bounds b);
                report.Append($" {m} {tris} tris, size {b.size.ToString("F2")};");
                if (director == null) continue;
                Undo.RecordObject(director, "Repair props");
                if (m == "Toolbox") director.toolboxModel = prefab;
                else if (m == "Spanner") director.spannerModel = prefab;
                else director.coneModel = prefab;
            }
            AssetDatabase.SaveAssets();
            if (director != null)
            {
                EditorUtility.SetDirty(director);
                EditorSceneManager.MarkSceneDirty(director.gameObject.scene);
                EditorSceneManager.SaveScene(director.gameObject.scene);
                report.Append(" given to the people director.");
            }
            else report.Append(" (open the TrainingHall scene to assign them)");
            Debug.Log(report.ToString());
        }

        /// <summary>The model under a clean root (its pivot: floor centre, or the spanner's grip), parts on the shared materials.</summary>
        static GameObject MakePrefab(string name, GameObject model, out int tris, out Bounds bounds)
        {
            var root = new GameObject(name);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            inst.transform.SetParent(root.transform, false);
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            inst.name = "Model";
            tris = 0;
            bounds = new Bounds();
            bool first = true;
            foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true))
            {
                string key = r.name.Substring(r.name.LastIndexOf('_') + 1);
                r.sharedMaterial = Material(key);
                r.shadowCastingMode = name == "Spanner" ? ShadowCastingMode.Off : ShadowCastingMode.On;
                r.receiveShadows = name != "Spanner"; // held items are lit like the people (KI-049)
                var mf = r.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null) tris += mf.sharedMesh.triangles.Length / 3;
                if (first) { bounds = r.bounds; first = false; } else bounds.Encapsulate(r.bounds);
            }
            foreach (var c in root.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var tr in root.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(tr.gameObject, 0);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabFolder}/{name}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>The shared materials (ART-007 / ART-010), plus the cone's safety orange.</summary>
        static Material Material(string key)
        {
            string file = key == "Accent" ? "ClubAccent" : key == "Cone" ? "ConeOrange" : key;
            string path = $"{MaterialFolder}/{file}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            if (key != "Cone") Debug.LogWarning($"[Trainoro] ART-011: no material '{key}', made a grey one.");
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", key == "Cone" ? new Color(1f, 0.25f, 0.02f).gamma : Color.grey);
            mat.SetFloat("_Smoothness", 0.35f);
            mat.enableInstancing = true;
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }
    }
}
