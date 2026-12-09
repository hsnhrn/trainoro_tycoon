using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Trainoro.EditorTools
{
    /// <summary>
    /// ART-009 / KI-076: the table tennis bat the players hold (Codex model: 292 triangles, one material with a 128² atlas).
    /// Sets the imports, makes the material and the prefab, and gives it to the people director of the open TrainingHall
    /// scene. Safe to run again.
    /// </summary>
    public static class BatBuilder
    {
        const string ModelPath = "Assets/Trainoro/Art/Models/Equipment/TableTennisBat.fbx";
        const string TexturePath = "Assets/Trainoro/Art/Textures/Equipment/T_Bat.png";
        const string MaterialPath = "Assets/Trainoro/Materials/TableTennisBat.mat";
        const string PrefabPath = "Assets/Trainoro/Prefabs/Characters/TableTennisBat.prefab";

        [MenuItem("Trainoro/People/Build Table Tennis Bat (ART-009)")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[Trainoro] Leave Play Mode first."); return; }

            // Imports: the model brings no materials (ours is set on the prefab); the atlas stays small and sharp.
            if (AssetImporter.GetAtPath(ModelPath) is ModelImporter mi)
            {
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                mi.importAnimation = false;
                mi.animationType = ModelImporterAnimationType.None;
                mi.importCameras = false;
                mi.importLights = false;
                mi.isReadable = false;
                mi.SaveAndReimport();
            }
            if (AssetImporter.GetAtPath(TexturePath) is TextureImporter ti)
            {
                ti.sRGBTexture = true;
                ti.mipmapEnabled = true;
                ti.maxTextureSize = 128;
                ti.filterMode = FilterMode.Bilinear;
                ti.textureCompression = TextureImporterCompression.Compressed;
                ti.SaveAndReimport();
            }

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
            if (model == null || tex == null) { Debug.LogError("[Trainoro] ART-009 bat: model or atlas missing."); return; }

            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, MaterialPath);
            }
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.25f); // rubber: a soft sheen, not plastic
            mat.SetFloat("_Metallic", 0f);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);

            // Prefab: the root is the grip centre (Codex pivot). Blender +Z (blade) imports as Unity +Y and the faces as ±Z,
            // matching the hand's bat pivot (+Y along the fingers, Z the palm normal).
            var root = new GameObject("TableTennisBat");
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            inst.transform.SetParent(root.transform, false);
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            inst.name = "Model";
            foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true))
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off; // people are lit, not shadowed (KI-049)
                r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.BlendProbes;
            }
            foreach (var tr in root.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(tr.gameObject, 0);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);

            var director = Object.FindFirstObjectByType<ClubLifeDirector>();
            if (director != null)
            {
                Undo.RecordObject(director, "Bat model");
                director.batModel = prefab;
                EditorUtility.SetDirty(director);
                EditorSceneManager.MarkSceneDirty(director.gameObject.scene);
                EditorSceneManager.SaveScene(director.gameObject.scene);
            }
            AssetDatabase.SaveAssets();

            var b = prefab.GetComponentInChildren<MeshFilter>().sharedMesh.bounds;
            Debug.Log($"[Trainoro] ART-009 bat built: prefab {PrefabPath}, mesh bounds {b.size.ToString("F3")} centre {b.center.ToString("F3")}" +
                      (director != null ? ", given to the people director" : " (open the TrainingHall scene to assign it)"));
        }
    }
}
