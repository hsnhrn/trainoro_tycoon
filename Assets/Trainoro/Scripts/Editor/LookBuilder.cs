using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Trainoro.EditorTools
{
    /// <summary>
    /// GFX-001: makes the assets of the graphics upgrade and sets the main scene to them: the colour profile (ACES, light bloom,
    /// vignette), the sky and its haze, the ceiling's materials. Can be run again at any time. Menu: Trainoro → Build Look.
    /// </summary>
    public static class LookBuilder
    {
        const string Folder = "Assets/Trainoro/Resources/Look", Textures = "Assets/Trainoro/Art/Textures/Look";
        const string ProfilePath = "Assets/Settings/ClubLook.asset", MainScene = "Assets/Trainoro/Scenes/TrainingHall.unity";
        /// <summary>The colour of the haze and of the sky's horizon (sRGB).</summary>
        static readonly Color Haze = new Color(0.74f, 0.82f, 0.89f);

        [MenuItem("Trainoro/Build Look")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[Trainoro] Leave Play Mode first."); return; }
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Trainoro/Resources", "Look");
            AssetDatabase.Refresh();
            Materials();
            Surfaces();
            var profile = Profile();
            var scene = SceneManager.GetActiveScene();
            if (scene.path != MainScene) scene = EditorSceneManager.OpenScene(MainScene);
            RenderSettings.skybox = Sky();
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Haze;
            RenderSettings.fogStartDistance = 45f;
            RenderSettings.fogEndDistance = 330f;
            foreach (var v in Object.FindObjectsByType<Volume>(FindObjectsSortMode.None)) if (v.isGlobal) { v.sharedProfile = profile; EditorUtility.SetDirty(v); }
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) { l.intensity = 1.4f; l.shadowStrength = 0.75f; EditorUtility.SetDirty(l); }
            var cam = Camera.main;
            if (cam != null)
            {
                var data = cam.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = true;
                data.dithering = false;
                EditorUtility.SetDirty(cam.gameObject);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[Trainoro] Look built.");
        }

        static Material Mat(string name, string shader)
        {
            string path = $"{Folder}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, path); }
            else m.shader = Shader.Find(shader);
            EditorUtility.SetDirty(m);
            return m;
        }

        static void Lit(Material m, Color color, float smoothness, float metallic, Color? glow = null)
        {
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_EnvironmentReflections", 1f);
            if (glow.HasValue) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", glow.Value); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive; }
        }

        static void Materials()
        {
            Mat("ContactShadow", "Trainoro/ContactShadow");
            const string lit = "Universal Render Pipeline/Lit";
            var deck = Mat("CeilingDeck", lit);
            deck.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Textures + "/T_CeilingDeck.png"));
            Lit(deck, new Color(0.88f, 0.89f, 0.9f), 0.15f, 0f, new Color(0.1f, 0.1f, 0.1f)); // a little own light: no lightmap up there
            Lit(Mat("CeilingSteel", lit), new Color(0.55f, 0.58f, 0.62f), 0.3f, 0f);
            Lit(Mat("CeilingLamp", lit), Color.white, 0f, 0f, new Color(1f, 0.97f, 0.92f) * 2.6f);
            Lit(Mat("CeilingSkylight", lit), new Color(0.8f, 0.88f, 0.95f), 0.2f, 0f, new Color(0.62f, 0.78f, 0.95f) * 1.15f);
        }

        static Texture2D Tex(string name, bool normal, int size = 1024, bool data = false)
        {
            string path = $"{Textures}/{name}.png";
            if (AssetImporter.GetAtPath(path) is TextureImporter t)
            {
                t.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                t.sRGBTexture = !normal && !data;
                t.anisoLevel = 4;
                t.maxTextureSize = size;
                t.wrapMode = TextureWrapMode.Repeat;
                t.SetPlatformTextureSettings(new TextureImporterPlatformSettings
                    { name = "Android", overridden = true, maxTextureSize = size, format = TextureImporterFormat.ASTC_6x6, compressionQuality = 100 });
                t.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static void Relief(Material m, Texture2D normal, float strength)
        {
            m.SetTexture("_BumpMap", normal);
            m.SetFloat("_BumpScale", strength);
            m.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(m);
        }

        /// <summary>Relief and shine for the surfaces that fill the picture: floors, block walls, paving, grass.</summary>
        static void Surfaces()
        {
            Texture2D block = Tex("N_WallBlock", true, 512), paving = Tex("N_Pavement", true, 512), vinyl = Tex("N_Vinyl", true, 512);
            Tex("T_CeilingDeck", false, 256);
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/Trainoro" }))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (m == null || !m.HasProperty("_BumpMap") || !m.HasProperty("_BaseMap")) continue;
                string picture = m.GetTexture("_BaseMap") != null ? m.GetTexture("_BaseMap").name : "";
                if (picture == "T_Wall_Block")
                {
                    if (m.name.StartsWith("Room_Wall_")) m.SetTextureScale("_BaseMap", new Vector2(0.5f, 0.5f)); // blocks of 0.4 x 0.2 m, as in the hall
                    Relief(m, block, 1f);
                }
                else if (picture == "T_Pavement") Relief(m, paving, 1f);
                else if (m.name.StartsWith("Site_") && m.name.EndsWith("_Floor")) { Relief(m, vinyl, 0.1f); m.SetFloat("_Smoothness", 0.45f); } // more mirrors the ceiling and looks pale
                else if (m.name.StartsWith("TableTop") && m.name != "TableTop_Old") { m.SetFloat("_Smoothness", 0.3f); EditorUtility.SetDirty(m); }
            }
            var floor = AssetDatabase.LoadAssetAtPath<Material>("Assets/Trainoro/Materials/SportsFloor.mat");
            floor.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Trainoro/Art/Textures/City/T_CityFloor.png")); // CITY-001: blue
            floor.SetTextureScale("_BaseMap", new Vector2(2.5f, 1.5f)); // 4 m
            floor.SetColor("_BaseColor", Color.white);
            floor.SetFloat("_SmoothnessTextureChannel", 1f);
            floor.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            floor.SetFloat("_Smoothness", 0.64f);
            Relief(floor, vinyl, 0.1f);
            var grass = AssetDatabase.LoadAssetAtPath<Material>("Assets/Trainoro/Materials/Grass.mat");
            grass.SetTexture("_BaseMap", Tex("T_GrassBlades", false));
            EditorUtility.SetDirty(grass);
            var leaves = AssetDatabase.LoadAssetAtPath<Material>("Assets/Trainoro/Materials/Leaves.mat");
            leaves.shader = Shader.Find("Trainoro/Foliage");
            leaves.renderQueue = -1;
            leaves.SetColor("_BaseColor", new Color(0.2f, 0.36f, 0.13f));
            leaves.SetTexture("_Leaves", Tex("T_Leaves", false, 256, true));
            EditorUtility.SetDirty(leaves);
        }

        static Material Sky()
        {
            var m = Mat("Sky", "Trainoro/Sky");
            m.SetColor("_Horizon", Haze);
            return m;
        }

        static T Get<T>(VolumeProfile p) where T : VolumeComponent
        {
            if (!p.TryGet<T>(out var c)) { c = p.Add<T>(false); c.name = typeof(T).Name; AssetDatabase.AddObjectToAsset(c, p); }
            c.active = true;
            EditorUtility.SetDirty(c);
            return c;
        }

        static VolumeProfile Profile()
        {
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (p == null) { p = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(p, ProfilePath); }
            Get<Tonemapping>(p).mode.Override(TonemappingMode.ACES);
            var c = Get<ColorAdjustments>(p);
            c.postExposure.Override(1.1f); // ACES darkens the middle tones
            c.contrast.Override(-8f);
            c.saturation.Override(6f);
            var b = Get<Bloom>(p);
            b.threshold.Override(1.05f);
            b.intensity.Override(0.22f);
            b.scatter.Override(0.55f);
            b.highQualityFiltering.Override(false);
            b.downscale.Override(BloomDownscaleMode.Quarter);
            b.maxIterations.Override(4);
            var v = Get<Vignette>(p);
            v.intensity.Override(0.18f);
            v.smoothness.Override(0.45f);
            EditorUtility.SetDirty(p);
            return p;
        }
    }
}
