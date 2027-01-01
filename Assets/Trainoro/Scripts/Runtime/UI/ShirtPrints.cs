using Trainoro.Simulation;
using TMPro;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// BRAND-001: the sponsors' names on one team's shirts, as one small picture with a strip (3 : 1) per place, white where the
    /// ink goes. Trainoro is its logo, everybody else the name. Drawn once by a hidden camera when the names change; the
    /// shader Trainoro/Character puts the strips on the cloth.
    /// </summary>
    public sealed class ShirtPrints
    {
        const int W = 384, H = 128, Layer = 31;
        const float Wide = 3f, ChestWide = 2.7f; // width : height on the shirt; the chest place is taller (its strip is stretched to fit)
        static readonly int TexId = Shader.PropertyToID("_PrintTex"), OnId = Shader.PropertyToID("_PrintOn"), ColorId = Shader.PropertyToID("_PrintColor"), Color2Id = Shader.PropertyToID("_PrintColor2");

        readonly string _name;
        RenderTexture _tex;
        string _shown;
        Vector4 _on;

        public ShirtPrints(string name) => _name = name;
        public Texture Picture => _tex;

        /// <summary>Draws the names if they are new. Returns whether they changed.</summary>
        public bool Show(string[] places)
        {
            string key = places == null ? "" : string.Join("|", places);
            if (key == _shown && (_tex == null || _tex.IsCreated())) return false;
            _shown = key;
            _on = Vector4.zero;
            for (int i = 0; places != null && i < 4 && i < places.Length; i++) _on[i] = string.IsNullOrEmpty(places[i]) ? 0f : 1f;
            if (_on != Vector4.zero) Draw(places);
            return true;
        }

        /// <summary>Puts the picture on a shirt material; the ink is white or dark, whichever can be read on <paramref name="cloth"/>, and on parts in the <paramref name="second"/> colour.</summary>
        public void PutOn(Material m, Color cloth, Color second)
        {
            if (!m.HasProperty(OnId)) return;
            m.SetTexture(TexId, _tex);
            m.SetVector(OnId, _tex != null ? _on : Vector4.zero);
            m.SetColor(ColorId, Ink(cloth));
            m.SetColor(Color2Id, Ink(second));
        }

        public static Color Ink(Color cloth) => 0.299f * cloth.r + 0.587f * cloth.g + 0.114f * cloth.b > 0.62f ? new Color(0.07f, 0.07f, 0.12f) : Color.white;

        public void Release()
        {
            if (_tex != null) { _tex.Release(); Object.Destroy(_tex); }
            _tex = null; _shown = null;
        }

        void Draw(string[] places)
        {
            if (_tex == null) _tex = new RenderTexture(W, H * 4, 16, RenderTextureFormat.ARGB32) { name = "ShirtPrints " + _name, useMipMap = true, autoGenerateMips = true, anisoLevel = 4, wrapMode = TextureWrapMode.Clamp };
            _tex.Create();
            var root = new GameObject("ShirtPrintStage");
            root.transform.position = new Vector3(40f, -500f, 0f);
            Material logo = null;
            for (int i = 0; i < 4; i++)
            {
                if (_on[i] == 0f) continue;
                float y = i - 1.5f; // place 0 is the lowest strip
                float wide = i == 0 ? ChestWide : Wide, stretch = Wide / wide;
                if (places[i] == SponsorBook.Trainoro)
                {
                    if (logo == null)
                    {
                        logo = SponsorVisibility.NewUnlit("ShirtLogo");
                        if (logo == null) continue;
                        logo.SetTexture("_BaseMap", Resources.Load<Texture2D>("Decor/TrainoroShirt"));
                    }
                    var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Object.DestroyImmediate(q.GetComponent<Collider>());
                    q.layer = Layer;
                    q.transform.SetParent(root.transform, false);
                    q.transform.localPosition = new Vector3(0f, y, 1f);
                    q.transform.localScale = new Vector3(Wide, wide / Wide, 1f);
                    q.GetComponent<MeshRenderer>().sharedMaterial = logo;
                    continue;
                }
                var go = new GameObject("Name") { layer = Layer };
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = new Vector3(0f, y, 0.5f);
                var t = go.AddComponent<TextMeshPro>();
                t.rectTransform.sizeDelta = new Vector2(wide * 0.9f, i == 0 ? 0.9f : 0.84f);
                t.transform.localScale = new Vector3(stretch, 1f, 1f);
                t.text = TwoLines(places[i].ToUpperInvariant(), i == 0 ? 7 : 13); // the chest has room for two lines
                t.fontStyle = FontStyles.Bold;
                t.alignment = TextAlignmentOptions.Center;
                t.color = Color.white;
                t.enableAutoSizing = true; t.fontSizeMin = 1f; t.fontSizeMax = 9f;
                t.lineSpacing = -14f;
                t.textWrappingMode = TextWrappingModes.NoWrap;
                t.ForceMeshUpdate();
            }
            var camGo = new GameObject("ShirtPrintCamera");
            camGo.transform.SetParent(root.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 0f, -5f);
            var cam = camGo.AddComponent<Camera>();
            cam.enabled = false;
            cam.orthographic = true;
            cam.orthographicSize = 2f;
            cam.aspect = Wide / 4f;
            cam.cullingMask = 1 << Layer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 20f;
            cam.targetTexture = _tex;
            cam.Render();
            cam.targetTexture = null;
            root.SetActive(false);
            Object.Destroy(root);
            if (logo != null) Object.Destroy(logo);
        }

        /// <summary>A long name in two lines of about the same length: bigger letters on the same strip.</summary>
        public static string TwoLines(string name, int from = 13)
        {
            if (name.Length < from) return name;
            int best = -1;
            for (int i = 0; i < name.Length; i++)
                if (name[i] == ' ' && (best < 0 || Mathf.Abs(i * 2 - name.Length) < Mathf.Abs(best * 2 - name.Length))) best = i;
            return best < 0 ? name : name.Substring(0, best) + "\n" + name.Substring(best + 1);
        }
    }
}
