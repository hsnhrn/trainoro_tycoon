using UnityEditor;
using UnityEngine;

namespace Trainoro.EditorTools
{
    /// <summary>CON-001: collects the ART-013 models and clips into <see cref="ConstructionKit"/> in Resources.</summary>
    public static class ConstructionKitBuilder
    {
        const string Models = "Assets/Trainoro/Art/Models/ConstructionSite/", Clips = "Assets/Trainoro/Art/Animations/Own/Member_A@TT_Build_";

        [MenuItem("Trainoro/Rooms/Build Construction Kit (ART-013)")]
        public static void Build()
        {
            string path = "Assets/Trainoro/Resources/" + ConstructionKit.ResourcePath + ".asset";
            var kit = AssetDatabase.LoadAssetAtPath<ConstructionKit>(path);
            if (kit == null) { kit = ScriptableObject.CreateInstance<ConstructionKit>(); AssetDatabase.CreateAsset(kit, path); }
            kit.scaffold = Model("ScaffoldBay"); kit.barrier = Model("SiteBarrier"); kit.pallet = Model("BrickPallet");
            kit.mixer = Model("CementMixer"); kit.wheelbarrow = Model("Wheelbarrow"); kit.sign = Model("SiteSign");
            kit.hardHat = Model("HardHat"); kit.hammer = Model("Hammer");
            kit.builders = new[] { Load<GameObject>("Assets/Trainoro/Prefabs/Characters/Staff_A.prefab"), Load<GameObject>("Assets/Trainoro/Prefabs/Characters/Staff_B.prefab") };
            kit.hammerClip = Clip("Hammer"); kit.plasterClip = Clip("Plaster");
            kit.chipMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx"); kit.chipMaterial = Shared("Plaster");
            EditorUtility.SetDirty(kit);
            AssetDatabase.SaveAssets();
        }

        /// <summary>The model as a prefab with its parts on the shared materials (by name suffix).</summary>
        static GameObject Model(string name)
        {
            const string folder = "Assets/Trainoro/Prefabs/ConstructionSite";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/Trainoro/Prefabs", "ConstructionSite");
            var root = new GameObject(name);
            var inst = Object.Instantiate(Load<GameObject>(Models + name + ".fbx"), root.transform, false);
            inst.name = "Model";
            foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true))
                r.sharedMaterial = Shared(r.name.Substring(r.name.LastIndexOf('_') + 1));
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{folder}/{name}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        static Material Shared(string key)
        {
            if (key == "Accent") key = "SiteRed"; // barrier panels are red whatever the club colour
            string path = $"Assets/Trainoro/Materials/{key}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit")) { enableInstancing = true };
            var linear = key == "SiteYellow" ? new Color(0.9f, 0.6f, 0.02f) : key == "SiteRed" ? new Color(0.6f, 0.03f, 0.02f)
                       : key == "Brick" ? new Color(0.36f, 0.11f, 0.06f) : key == "Plaster" ? new Color(0.7f, 0.66f, 0.58f) : Color.grey;
            if (linear == Color.grey) Debug.LogWarning("ART-013: no material '" + key + "', made a grey one.");
            mat.SetColor("_BaseColor", linear.gamma);
            mat.SetFloat("_Smoothness", 0.3f);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        static AnimationClip Clip(string name)
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(Clips + name + ".fbx"))
                if (o is AnimationClip c && !c.name.StartsWith("__")) return c;
            Debug.LogError("Clip missing: " + name);
            return null;
        }

        static T Load<T>(string path) where T : Object
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a == null) Debug.LogError("Missing: " + path);
            return a;
        }
    }
}
