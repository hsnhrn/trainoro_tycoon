using UnityEditor;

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
                bool loop = c.name.EndsWith("_Loop") || c.name.StartsWith("TT_");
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
            }
            mi.clipAnimations = clips;
        }

        void OnPreprocessTexture()
        {
            if (assetPath.StartsWith(EnvironmentTextureFolder))
            {
                // ART-005 tileable surfaces (UVs in metres, tiled by the material).
                var t = (TextureImporter)assetImporter;
                t.wrapMode = UnityEngine.TextureWrapMode.Repeat;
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
