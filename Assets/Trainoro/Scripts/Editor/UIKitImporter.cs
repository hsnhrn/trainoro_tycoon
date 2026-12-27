using System.IO;
using UnityEditor;
using UnityEngine;

namespace Trainoro.EditorTools
{
    /// <summary>
    /// UI-003 / ART-019: the UI kit under Resources/UI/Kit imports as UI sprites: no mipmaps, clamped, uncompressed
    /// (small, and compression smears the thin rounded edges). Frames get their 9-slice border from Codex's
    /// frames/slices.json (left, bottom, right, top in px), so the corners never stretch.
    /// </summary>
    public class UIKitImporter : AssetPostprocessor
    {
        const string Root = "Assets/Trainoro/Resources/UI/Kit/";
        const string Scenes = "Assets/Trainoro/Resources/UI/Scenes/";

        [System.Serializable] class Border { public float left, bottom, right, top; }

        void OnPreprocessTexture()
        {
            var ti = (TextureImporter)assetImporter;
            if (assetPath.StartsWith(Scenes)) // UI-018: large pictures, loaded when shown; compressed
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.mipmapEnabled = false;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 2048, format = TextureImporterFormat.ASTC_6x6 });
                return;
            }
            if (!assetPath.StartsWith(Root)) return;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.spritePixelsPerUnit = 100f;
            ti.spriteBorder = assetPath.Contains("/frames/") ? BorderOf(Path.GetFileName(assetPath)) : Vector4.zero;
        }

        /// <summary>The border (Unity order: left, bottom, right, top) of <paramref name="file"/> from slices.json.</summary>
        static Vector4 BorderOf(string file)
        {
            var json = Root + "frames/slices.json";
            if (!File.Exists(json)) return Vector4.zero;
            string text = File.ReadAllText(json);
            // slices.json is { "panel.png": { "left": 25, ... }, ... }: cut out this file's object and read it.
            int at = text.IndexOf("\"" + file + "\"");
            if (at < 0) return Vector4.zero;
            int open = text.IndexOf('{', at), close = text.IndexOf('}', open);
            if (open < 0 || close < 0) return Vector4.zero;
            var b = JsonUtility.FromJson<Border>(text.Substring(open, close - open + 1));
            return new Vector4(b.left, b.bottom, b.right, b.top);
        }
    }
}
