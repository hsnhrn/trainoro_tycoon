using UnityEditor;
using UnityEngine;

namespace Trainoro.EditorTools
{
    /// <summary>
    /// Import preset for models made in Blender (M6, `Assets/Trainoro/Art/Models/`): metres as exported, no embedded
    /// materials (the builder maps mesh parts to the shared project materials by name), no cameras / lights /
    /// animation for static props.
    /// </summary>
    public class ArtModelImporter : AssetPostprocessor
    {
        const string Folder = "Assets/Trainoro/Art/Models/";
        const string CharacterFolder = "Assets/Trainoro/Art/Characters/";
        const string AnimationFolder = "Assets/Trainoro/Art/Animations/";
        const string EnvironmentTextureFolder = "Assets/Trainoro/Art/Textures/Environment/";
        const string SitesTextureFolder = "Assets/Trainoro/Art/Textures/Sites/";

        void OnPreprocessModel()
        {
            if (assetPath.StartsWith(CharacterFolder)) { PreprocessCharacter(); return; }
            if (assetPath.StartsWith(AnimationFolder)) { PreprocessAnimationSet(); return; }
            if (!assetPath.StartsWith(Folder)) return;
            var mi = (ModelImporter)assetImporter;
            mi.globalScale = 1f;
            mi.useFileScale = true;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importBlendShapes = false;
            if (assetPath.StartsWith(Folder + "Equipment/") || assetPath.StartsWith(Folder + "Hall/"))
            {
                mi.animationType = ModelImporterAnimationType.None;
                mi.importAnimation = false;
                mi.generateSecondaryUV = true; // lightmap UVs for the bake (M6 step 8)
            }
            else if (assetPath.StartsWith(Folder + "Environment/"))
            {
                // SITE-001 / ART-005 site props: merged by material by the Surroundings builder, which makes the
                // lightmap UVs of the combined meshes itself.
                mi.animationType = ModelImporterAnimationType.None;
                mi.importAnimation = false;
                mi.generateSecondaryUV = false;
            }
        }

        /// <summary>MPFB characters (M6 step 3): Humanoid avatar from the model, game-engine rig, atlas material made in Unity.</summary>
        void PreprocessCharacter()
        {
            var mi = (ModelImporter)assetImporter;
            mi.globalScale = 1f;
            mi.useFileScale = true;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importBlendShapes = false;
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.optimizeGameObjects = false;
            mi.importAnimation = false;
            mi.skinWeights = ModelImporterSkinWeights.Standard; // 4 bones per vertex (mobile)
        }

        /// <summary>
        /// Humanoid animation sets (M6 step 4: Quaternius UAL1 CC0, own clips): avatar from the file, no materials,
        /// clips retarget to every character through Humanoid.
        /// </summary>
        void PreprocessAnimationSet()
        {
            var mi = (ModelImporter)assetImporter;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.importCameras = false;
            mi.importLights = false;
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.importAnimation = true;
        }

        /// <summary>Loops "*_Loop" clips; root rotation / height / position baked into the pose (NavMesh moves people).</summary>
        void OnPreprocessAnimation()
        {
            if (!assetPath.StartsWith(AnimationFolder)) return;
            var mi = (ModelImporter)assetImporter;
            var clips = mi.defaultClipAnimations;
            if (clips == null || clips.Length == 0) return;
            foreach (var c in clips)
            {
                string n = c.name;
                int bar = n.LastIndexOf('|');
                if (bar >= 0) c.name = n.Substring(bar + 1);  // "Armature|Armature|Walk_Loop" -> "Walk_Loop"
                bool loop = c.name.EndsWith("_Loop") || c.name.StartsWith("TT_") || c.name == "Fixing_Kneeling"; // MAINT-004: repair loop
                c.loopTime = loop;
                c.loopPose = loop;
                c.lockRootRotation = true;
                c.lockRootHeightY = true;
                c.lockRootPositionXZ = true;
                // Own clips come from our rig (forward is right as authored); bought/CC0 packs (UAL1) face the other way
                // in their original root, so they take the root orientation from the body instead.
                c.keepOriginalOrientation = !assetPath.Contains("/UAL1/");
                c.keepOriginalPositionY = true;
                c.keepOriginalPositionXZ = true;
                // ANIM-003: clips whose start and end are only a way in / out loop just their middle (own clips are 25 fps).
                if (CharacterBuilder.LoopPart.TryGetValue(c.name, out var part))
                {
                    float start = c.firstFrame;
                    c.lastFrame = start + Mathf.Round(part.to * 25f);
                    c.firstFrame = start + Mathf.Round(part.from * 25f);
                }
            }
            mi.clipAnimations = clips;
        }

        void OnPreprocessTexture()
        {
            if (assetPath.StartsWith(EnvironmentTextureFolder) || assetPath.StartsWith(SitesTextureFolder))
            {
                // ART-005 / ART-006 tileable surfaces (UVs in metres, tiled by the material).
                var t = (TextureImporter)assetImporter;
                t.wrapMode = UnityEngine.TextureWrapMode.Repeat;
                // The village façade is a 2 m ground strip whose top row is plain render: clamped upwards, the strip
                // shows once at the foot of the wall and plain render continues above (ART-006 review).
                if (assetPath.EndsWith("T_Site_WillowGreen_Facade.png")) t.wrapModeV = UnityEngine.TextureWrapMode.Clamp;
                t.maxTextureSize = 512;
                t.mipmapEnabled = true;
                t.sRGBTexture = true;
                t.alphaSource = TextureImporterAlphaSource.None;
                t.textureCompression = TextureImporterCompression.Compressed;
                return;
            }
            if (!assetPath.StartsWith(CharacterFolder)) return;
            var ti = (TextureImporter)assetImporter;
            ti.maxTextureSize = 1024;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = true;
            // Hair / eyebrow cards are alpha-tested (cutoff 0.5): keep their coverage in the small mips the game camera
            // uses, otherwise hair thins out at a distance and the scalp shows through (M6 fix, KI-047).
            ti.mipMapsPreserveCoverage = true;
            ti.alphaTestReferenceValue = 0.5f;
            ti.textureCompression = TextureImporterCompression.Compressed;
        }
    }
}
