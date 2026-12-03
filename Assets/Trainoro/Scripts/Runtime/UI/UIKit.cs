using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Trainoro
{
    /// <summary>
    /// Code-built uGUI helpers and palette shared by the HUDs. Text is TextMeshPro (M6 UI polish, DR-031) with the
    /// TMP default font (Liberation Sans SDF, SIL OFL); prefabs are still UI-003.
    /// </summary>
    public static class UIKit
    {
        public static readonly Color PanelBg = new Color(0.07f, 0.09f, 0.13f, 0.92f);
        public static readonly Color Accent = new Color(1f, 0.58f, 0.15f);
        public static readonly Color Gold = new Color(1f, 0.84f, 0.35f);
        public static readonly Color Positive = new Color(0.45f, 0.9f, 0.5f);
        public static readonly Color Negative = new Color(1f, 0.4f, 0.38f);
        public static readonly Color Muted = new Color(0.7f, 0.74f, 0.8f);
        public static readonly Color ButtonBlue = new Color(0.18f, 0.45f, 0.88f);
        public static readonly Color ButtonDark = new Color(0.2f, 0.23f, 0.3f);
        public static readonly Color Warning = new Color(1f, 0.85f, 0.3f);
        public static readonly Color Orange = new Color(1f, 0.55f, 0.2f);

        /// <summary>Green ≥ 70, yellow ≥ 50, orange ≥ 35, red below.</summary>
        public static Color HappinessColor(float h) => h >= 70f ? Positive : h >= 50f ? Warning : h >= 35f ? Orange : Negative;

        public static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        /// <summary>Smallest text size at the 1920×1080 reference (readable on a 6.5" phone at arm's length).</summary>
        public const int MinTextSize = 18;

        public static Canvas CreateCanvas(string name, Transform parent, int sortingOrder)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            return canvas;
        }

        /// <summary>Full-screen child of <paramref name="canvas"/> that follows <see cref="Screen.safeArea"/>; build HUDs under it.</summary>
        public static RectTransform SafeRoot(Canvas canvas)
        {
            var existing = canvas.transform.Find("SafeArea");
            if (existing != null) return (RectTransform)existing;
            var rt = NewRect("SafeArea", canvas.transform);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.gameObject.AddComponent<SafeAreaFitter>();
            return rt;
        }

        public static VerticalLayoutGroup VerticalPanel(Image panel, int padding, float spacing)
        {
            var v = panel.gameObject.AddComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(padding, padding, padding - 4, padding);
            v.spacing = spacing;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            panel.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return v;
        }

        public static HorizontalLayoutGroup Row(string name, Transform parent, float spacing)
        {
            var rt = NewRect(name, parent);
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            return h;
        }


        public static void EnsureEventSystem()
        {
            if (UnityEngine.Object.FindFirstObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            es.transform.SetParent(null);
        }

        public static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static Image Img(string name, Transform parent, Color color)
        {
            var img = NewRect(name, parent).gameObject.AddComponent<Image>();
            img.color = color;
            return img;
        }

        /// <summary>
        /// A TextMeshPro label. Sizes below <see cref="MinTextSize"/> are raised to it. Wraps at word boundaries;
        /// use <see cref="SingleLine"/> for labels that must stay on one line (buttons, titles, tabs).
        /// </summary>
        public static TMP_Text Txt(string name, Transform parent, int size, TextAnchor anchor, FontStyle style, Color color)
        {
            var t = NewRect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
            t.fontSize = Mathf.Max(size, MinTextSize);
            t.fontStyle = Style(style);
            t.alignment = Align(anchor);
            t.color = color;
            t.richText = true;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            return t;
        }

        /// <summary>
        /// Keeps <paramref name="t"/> on one line: shrinks to fit (down to <paramref name="minScale"/>), then cuts off.
        /// (No "…": the static Liberation Sans atlas lacks it and TMP would warn per label.)
        /// </summary>
        public static TMP_Text SingleLine(TMP_Text t, float minScale = 0.65f)
        {
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.fontSizeMax = t.fontSize;
            t.fontSizeMin = Mathf.Max(12f, t.fontSize * minScale);
            t.enableAutoSizing = true;
            t.overflowMode = TextOverflowModes.Truncate;
            return t;
        }

        public static TextAlignmentOptions Align(TextAnchor a)
        {
            switch (a)
            {
                case TextAnchor.UpperLeft: return TextAlignmentOptions.TopLeft;
                case TextAnchor.UpperCenter: return TextAlignmentOptions.Top;
                case TextAnchor.UpperRight: return TextAlignmentOptions.TopRight;
                case TextAnchor.MiddleLeft: return TextAlignmentOptions.Left;
                case TextAnchor.MiddleCenter: return TextAlignmentOptions.Center;
                case TextAnchor.MiddleRight: return TextAlignmentOptions.Right;
                case TextAnchor.LowerLeft: return TextAlignmentOptions.BottomLeft;
                case TextAnchor.LowerCenter: return TextAlignmentOptions.Bottom;
                default: return TextAlignmentOptions.BottomRight;
            }
        }

        public static FontStyles Style(FontStyle s)
        {
            switch (s)
            {
                case FontStyle.Bold: return FontStyles.Bold;
                case FontStyle.Italic: return FontStyles.Italic;
                case FontStyle.BoldAndItalic: return FontStyles.Bold | FontStyles.Italic;
                default: return FontStyles.Normal;
            }
        }

        /// <param name="sound">Click sound: UiClick by default; UiBack for close / cancel, UiConfirm for "done / start";
        /// null = silent (the handler plays its own result sound).</param>
        public static Button Btn(string name, Transform parent, string label, int fontSize, Color color, Action onClick, out TMP_Text labelText,
                                 Sfx? sound = Sfx.UiClick)
        {
            var img = Img(name, parent, color);
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => { if (sound.HasValue) ClubAudio.Ui(sound.Value); onClick(); });
            labelText = SingleLine(Txt("Label", img.transform, fontSize, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white));
            labelText.text = label;
            var lrt = labelText.rectTransform;
            lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(8, 0); lrt.offsetMax = new Vector2(-8, 0);
            return btn;
        }

        public static RectTransform ProgressBar(string name, Transform parent, float width, float height, Color fillColor, out Image background)
        {
            var holder = NewRect(name, parent);
            Size(holder.gameObject, width, height);
            background = holder.gameObject.AddComponent<Image>();
            background.color = new Color(1, 1, 1, 0.12f);
            var fill = Img("Fill", holder, fillColor).rectTransform;
            SetFill(fill, 0f);
            return fill;
        }

        public static void SetFill(RectTransform fill, float t)
        {
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(Mathf.Clamp01(t), 1f);
            fill.offsetMin = fill.offsetMax = Vector2.zero;
        }

        public static void Separator(Transform parent)
        {
            var sep = Img("Separator", parent, new Color(1, 1, 1, 0.1f));
            sep.gameObject.AddComponent<LayoutElement>().preferredHeight = 2;
        }

        /// <summary>One-line text field (TMP_InputField built in code): plain text, no rich-text tags.</summary>
        public static TMP_InputField InputField(string name, Transform parent, float width, float height, int fontSize,
                                                string placeholderText, int characterLimit)
        {
            var field = Img(name, parent, new Color(1f, 1f, 1f, 0.1f));
            Size(field.gameObject, width, height);
            var area = NewRect("TextArea", field.transform);
            area.anchorMin = Vector2.zero; area.anchorMax = Vector2.one;
            area.offsetMin = new Vector2(16, 6); area.offsetMax = new Vector2(-16, -6);
            area.gameObject.AddComponent<RectMask2D>();
            TMP_Text Stretch(TMP_Text t)
            {
                var r = t.rectTransform;
                r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
                t.textWrappingMode = TextWrappingModes.NoWrap;
                return t;
            }
            var placeholder = Stretch(Txt("Placeholder", area, fontSize, TextAnchor.MiddleLeft, FontStyle.Italic, Muted));
            placeholder.text = placeholderText;
            var text = Stretch(Txt("Text", area, fontSize, TextAnchor.MiddleLeft, FontStyle.Normal, Color.white));
            text.richText = false;
            var input = field.gameObject.AddComponent<TMP_InputField>();
            input.targetGraphic = field;
            input.textViewport = area;
            input.textComponent = text;
            input.placeholder = placeholder;
            input.pointSize = fontSize;
            input.characterLimit = characterLimit;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.richText = false;
            return input;
        }

        /// <summary>A text field has the keyboard focus: keyboard hotkeys (pause, camera keys) must not fire.</summary>
        public static bool IsTyping()
        {
            var es = EventSystem.current;
            var go = es != null ? es.currentSelectedGameObject : null;
            return go != null && go.TryGetComponent<TMP_InputField>(out var field) && field.isFocused;
        }

        public static void Size(GameObject go, float w, float h)
        {
            var le = go.GetComponent<LayoutElement>();
            if (le == null) le = go.AddComponent<LayoutElement>();
            le.preferredWidth = w;
            le.preferredHeight = h;
        }

        public static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }
    }
}
