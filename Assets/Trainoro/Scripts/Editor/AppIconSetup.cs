using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEngine;

namespace Trainoro.EditorTools
{
    /// <summary>ART-030: the app's name and Android icon (two layers; the phone cuts its own shape). Also headless: -executeMethod Trainoro.EditorTools.AppIconSetup.Apply.</summary>
    public static class AppIconSetup
    {
        const string Dir = "Assets/Trainoro/Art/AppIcon/";

        [MenuItem("Trainoro/Set App Name and Icon")]
        public static void Apply()
        {
            PlayerSettings.productName = "Table Tennis Tycoon";
            var back = Import(Dir + "icon_background_hall_432.png", TextureImporterCompression.Uncompressed);
            var front = Import(Dir + "icon_foreground_player_432.png", TextureImporterCompression.Uncompressed);
            Import("Assets/Trainoro/Resources/UI/TitleParts.png", TextureImporterCompression.CompressedHQ);
            Set(AndroidPlatformIconKind.Adaptive, back, front);
            // Android 7.1 has no layered icons
            Set(AndroidPlatformIconKind.Legacy, Import(Dir + "icon_legacy_player_512.png", TextureImporterCompression.Uncompressed));
            Set(AndroidPlatformIconKind.Round, Import(Dir + "icon_round_player_512.png", TextureImporterCompression.Uncompressed));
            AssetDatabase.SaveAssets();
            Debug.Log("[Trainoro] App name and icon set");
        }

        static void Set(PlatformIconKind kind, params Texture2D[] layers)
        {
            var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
            foreach (var icon in icons) icon.SetTextures(layers);
            PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
        }

        static Texture2D Import(string path, TextureImporterCompression compression)
        {
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Default;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.textureCompression = compression;
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
