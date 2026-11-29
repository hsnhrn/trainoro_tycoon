using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Trainoro.EditorTools
{
    /// <summary>
    /// M6 step 4: role-coloured materials for the MPFB characters and the shared people AnimatorController.
    /// Role colours keep the hall readable (DR-014 / DR-018): members orange, visitors grey, squad blue, coaches red.
    /// Only the blue sportswear fabric in the atlas is recoloured; skin, hair, leggings and shoes stay as baked.
    /// </summary>
    public static class CharacterBuilder
    {
        const string CharacterFolder = "Assets/Trainoro/Art/Characters";
        const string ControllerPath = "Assets/Trainoro/Art/Animations/People.controller";

        public static readonly (string role, Color colour)[] Roles =
        {
            ("Member", new Color(0.95f, 0.45f, 0.1f)),
            ("Visitor", new Color(0.6f, 0.62f, 0.66f)),
            ("Squad", new Color(0.2f, 0.45f, 0.95f)),
            ("Coach", new Color(0.78f, 0.12f, 0.16f)),
        };

        [MenuItem("Trainoro/Build Character Assets")]
        public static void Build()
        {
            BuildRoleMaterials("Member_A");
            BuildController();
            AssetDatabase.SaveAssets();
            Debug.Log("[Trainoro] Character assets built (role materials + People.controller).");
        }

        /// <summary>Writes &lt;name&gt;_Atlas_&lt;Role&gt;.png and &lt;name&gt;_&lt;Role&gt;.mat next to the base atlas.</summary>
        public static void BuildRoleMaterials(string character)
        {
            string dir = $"{CharacterFolder}/{character}";
            string basePng = $"{dir}/{character}_Atlas.png";
            var src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            src.LoadImage(File.ReadAllBytes(basePng));
            var basePixels = src.GetPixels32();
            int w = src.width, h = src.height;
            var baseMat = AssetDatabase.LoadAssetAtPath<Material>($"{dir}/{character}.mat");

            foreach (var (role, colour) in Roles)
            {
                var px = (Color32[])basePixels.Clone();
                Color.RGBToHSV(colour, out float th, out float ts, out float tv);
                // Sportswear lives in the top-right quarter of the atlas (u 0.5–1, v 0.5–1; see build notes in Sprint_M6.md).
                for (int y = h / 2; y < h; y++)
                    for (int x = w / 2; x < w; x++)
                    {
                        int i = y * w + x;
                        Color c = px[i];
                        if (c.a < 0.5f) continue;
                        Color.RGBToHSV(c, out float hh, out float ss, out float vv);
                        bool blueFabric = hh > 0.53f && hh < 0.72f && ss > 0.25f;
                        if (!blueFabric) continue;
                        // keep the fabric's shading (value), take the role's hue / saturation
                        var n = Color.HSVToRGB(th, Mathf.Lerp(ss, ts, 0.85f), Mathf.Clamp01(vv * (0.55f + tv * 0.6f)));
                        n.a = c.a;
                        px[i] = n;
                    }
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                tex.SetPixels32(px);
                tex.Apply();
                string png = $"{dir}/{character}_Atlas_{role}.png";
                File.WriteAllBytes(png, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(png, ImportAssetOptions.ForceUpdate);

                string matPath = $"{dir}/{character}_{role}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null)
                {
                    mat = baseMat != null ? new Material(baseMat) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    AssetDatabase.CreateAsset(mat, matPath);
                }
                mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(png));
                EditorUtility.SetDirty(mat);
            }
            Object.DestroyImmediate(src);
        }

        /// <summary>One shared controller; states are driven from code with CrossFade (no transition graph to maintain).</summary>
        public static void BuildController()
        {
            var ual = "Assets/Trainoro/Art/Animations/UAL1/UAL1_Standard.fbx";
            var own = "Assets/Trainoro/Art/Animations/Own/Member_A@TT_Rally_Forehand.fbx";
            AssetDatabase.DeleteAsset(ControllerPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            ctrl.AddParameter("WalkSpeed", AnimatorControllerParameterType.Float);
            ctrl.parameters[0].defaultFloat = 1f;
            var sm = ctrl.layers[0].stateMachine;
            void State(string name, string file, string clip, bool walk = false)
            {
                var motion = Clip(file, clip);
                if (motion == null) { Debug.LogWarning($"[Trainoro] Clip {clip} not found in {file}"); return; }
                var st = sm.AddState(name);
                st.motion = motion;
                st.writeDefaultValues = true;
                if (walk) { st.speedParameterActive = true; st.speedParameter = "WalkSpeed"; }
                if (name == "Idle") sm.defaultState = st;
            }
            State("Idle", ual, "Idle_Loop");
            State("Walk", ual, "Walk_Loop", walk: true);
            State("Sit", ual, "Sitting_Idle_Loop");
            State("Play", own, "TT_Rally_Forehand");
            State("Talk", ual, "Idle_Talking_Loop");
            State("Celebrate", ual, "Dance_Loop");
            State("PickUp", ual, "PickUp_Table");
            EditorUtility.SetDirty(ctrl);
        }

        static AnimationClip Clip(string file, string name)
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(file))
                if (o is AnimationClip c && c.name == name) return c;
            return null;
        }
    }
}
