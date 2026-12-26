using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>SETTINGS → Licences (the texts the fonts' licence, SIL OFL, asks us to show) and → Privacy (Google asks for it in the game). Texts: Resources/Licences.</summary>
    public sealed class LicencesUI : MonoBehaviour
    {
        static LicencesUI _open;
        public static bool IsOpen => _open != null;
        public static int ClosedFrame { get; private set; } = -1;

        public static void Show() => Open("LICENCES", "licences");
        public static void ShowPrivacy() => Open("PRIVACY", "privacy");

        static void Open(string heading, string textFile)
        {
            if (_open != null) return;
            _open = new GameObject("LicencesUI").AddComponent<LicencesUI>();
            _open.Build(heading, textFile);
        }

        void Build(string heading, string textFile)
        {
            EnsureEventSystem();
            var root = SafeRoot(CreateCanvas("LicencesCanvas", transform, 50));
            var shade = Img("Shade", root, new Color(0f, 0f, 0f, 0.6f)); // blocks SETTINGS behind it
            var srt = shade.rectTransform;
            srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one; srt.offsetMin = srt.offsetMax = Vector2.zero;
            var img = Panel(Img("Panel", shade.transform, new Color(PanelBg.r, PanelBg.g, PanelBg.b, 1f)));
            Place(img.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1300, 820));
            var v = img.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(28, 28, 18, 22); v.spacing = 10;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;

            var header = Row("Header", img.transform, 10);
            var title = Txt("Title", header.transform, 28, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white);
            title.text = heading;
            title.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            Size(Btn("Close", header.transform, "X", 22, ButtonDark, Close, out _, Sfx.UiBack).gameObject, 56, 56);
            Separator(img.transform);

            var viewport = NewRect("Viewport", img.transform);
            viewport.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.001f);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;
            var text = Txt("Text", viewport, 18, TextAnchor.UpperLeft, FontStyle.Normal, Color.white);
            text.richText = false;
            text.textPreprocessor = null;
            var file = Loc.German ? Resources.Load<TextAsset>("Licences/" + textFile + "_de") : null; // LANG-001: the privacy page; the licences stay as they were given
            if (file == null) file = Resources.Load<TextAsset>("Licences/" + textFile);
            text.text = file != null ? file.text : "";
            var rt = text.rectTransform;
            rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(0.5f, 1);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            text.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = rt; scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) Close();
        }

        void Close()
        {
            ClosedFrame = Time.frameCount;
            _open = null;
            Destroy(gameObject);
        }

        void OnDestroy() { if (_open == this) _open = null; }
    }
}
