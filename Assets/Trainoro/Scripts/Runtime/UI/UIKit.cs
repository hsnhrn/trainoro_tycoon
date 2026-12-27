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
    /// TMP default font (Noto Sans SDF, SIL OFL, UI-003; Liberation Sans as the fallback). UI-003 skin: ART-019 rounded
    /// frames and line icons from Resources/UI/Kit (see <see cref="Skin"/>, <see cref="Panel"/>, <see cref="IconOn"/>).
    /// </summary>
    public static class UIKit
    {
        public static readonly Color PanelBg = new Color(0.06f, 0.125f, 0.32f, 0.98f);
        public static readonly Color Accent = new Color(1f, 0.58f, 0.15f);
        public static readonly Color Gold = new Color(1f, 0.84f, 0.35f);
        public static readonly Color Positive = new Color(0.45f, 0.9f, 0.5f);
        public static readonly Color Negative = new Color(1f, 0.5f, 0.46f);
        public static readonly Color Muted = new Color(0.75f, 0.82f, 0.93f);
        public static readonly Color ButtonBlue = new Color(0.18f, 0.45f, 0.88f);
        public static readonly Color ButtonDark = new Color(0.25f, 0.34f, 0.58f);
        public static readonly Color Warning = new Color(1f, 0.85f, 0.3f);
        public static readonly Color Orange = new Color(1f, 0.55f, 0.2f);

        /// <summary>Green ≥ 70, yellow ≥ 50, orange ≥ 35, red below.</summary>
        // ------------------------------------------------------------------ UI-003 skin (ART-019)

        static readonly System.Collections.Generic.Dictionary<string, Sprite> _kit = new System.Collections.Generic.Dictionary<string, Sprite>();

        /// <summary>A sprite of the UI kit (Resources/UI/Kit/<paramref name="path"/>), or null without the kit.</summary>
        public static Sprite Kit(string path)
        {
            if (_kit.TryGetValue(path, out var s)) return s;
            s = Resources.Load<Sprite>("UI/Kit/" + path);
            _kit[path] = s;
            return s;
        }

        /// <summary>A white 9-slice frame (panel, card, button, button_outline, pill, circle, field, bar_track, bar_fill, toast, focus_ring).</summary>
        public static Sprite Frame(string name) => Kit("frames/" + name);

        /// <summary>A white line icon (ART-019 names: money, shop, talk, play_tt, turn_left …).</summary>
        public static Sprite Icon(string name) => Kit("icons/icon_" + name);

        /// <summary>Gives <paramref name="img"/> the rounded <paramref name="frame"/> (tinted by its colour). Without the kit it stays flat.</summary>
        public static Image Skin(Image img, string frame, float cornerScale = 1f)
        {
            var s = Frame(frame);
            if (img == null || s == null) return img;
            img.sprite = s;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 1f / Mathf.Max(0.1f, cornerScale);
            return img;
        }

        /// <summary>A rounded panel with a soft drop shadow (the panel's own shape, offset down).</summary>
        public static Image Panel(Image img, bool shadow = true)
        {
            Skin(img, "panel_fill"); // UI-018
            if (shadow && img != null && img.GetComponent<Shadow>() == null && Frame("panel") != null)
            {
                var sh = img.gameObject.AddComponent<Shadow>();
                sh.effectColor = new Color(0f, 0f, 0f, 0.35f);
                sh.effectDistance = new Vector2(0f, -6f);
            }
            if (img != null && Frame("edge") != null) // UI-018: the orange edge, over whatever colour the panel has
            {
                var edge = Skin(Img("Edge", img.transform, Color.white), "edge");
                edge.raycastTarget = false; edge.fillCenter = false;
                edge.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                edge.rectTransform.anchorMin = Vector2.zero; edge.rectTransform.anchorMax = Vector2.one;
                edge.rectTransform.offsetMin = edge.rectTransform.offsetMax = Vector2.zero;
            }
            return img;
        }

        /// <summary>
        /// Puts icon <paramref name="icon"/> on a button: left of its label, or centred when the label is empty (or
        /// null). Returns the icon image (null without the kit).
        /// </summary>
        public static Image IconOn(Button b, TMP_Text label, string icon, float size = 30f)
        {
            var s = Icon(icon);
            if (b == null || s == null) return null;
            var img = Img("Icon", b.transform, Color.white);
            img.sprite = s; img.preserveAspect = true; img.raycastTarget = false;
            var rt = img.rectTransform;
            bool alone = label == null || string.IsNullOrEmpty(label.text);
            rt.anchorMin = rt.anchorMax = alone ? new Vector2(0.5f, 0.5f) : new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = alone ? Vector2.zero : new Vector2(10f + size * 0.5f, 0f);
            if (!alone)
            {
                var lrt = label.rectTransform;
                lrt.offsetMin = new Vector2(10f + size + 4f, lrt.offsetMin.y);
                lrt.offsetMax = new Vector2(-6f, lrt.offsetMax.y);
            }
            if (alone && label != null) label.gameObject.SetActive(false);
            return img;
        }

        /// <summary>A small icon in a layout row (top bar: money, day, reputation).</summary>
        public static Image IconIn(Transform row, string icon, float size, Color color)
        {
            var s = Icon(icon);
            if (s == null) return null;
            var img = Img("Icon_" + icon, row, color);
            img.sprite = s; img.preserveAspect = true; img.raycastTarget = false;
            Size(img.gameObject, size, size);
            return img;
        }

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
            var scaler = go.AddComponent<ScreenFitScaler>(); // UI-016: tablets and foldables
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
            t.textPreprocessor = Loc.Shared; // LANG-001: German, when chosen
            return t;
        }

        /// <summary>LANG-001: switches between English and German at once; shows the language it switches to.</summary>
        public static Button LanguageButton(Transform parent, int size)
        {
            return Btn("Language", parent, "Deutsch", size, ButtonDark, () => Loc.Choose(!Loc.German), out _); // the table says "English"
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
            bool close = label == "X";
            var img = Img(name, parent, close ? ArcadeKit.CloseRed : color);
            if (close) { img.sprite = Frame("round_gloss"); img.preserveAspect = true; } else Skin(img, "button_gloss"); // UI-018
            img.gameObject.AddComponent<PressSink>();
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => { if (sound.HasValue) ClubAudio.Ui(sound.Value); onClick(); });
            labelText = SingleLine(Txt("Label", img.transform, fontSize, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white));
            labelText.text = label;
            var lrt = labelText.rectTransform;
            lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(8, 0); lrt.offsetMax = new Vector2(-8, 0);
            // UI-003: close and stepper buttons everywhere get their icon instead of the character.
            string glyph = label == "X" ? "close" : label == "+" ? "plus" : label == "−" ? "minus" : null;
            if (glyph != null && IconOn(btn, null, glyph, Mathf.Max(20f, fontSize * 1.1f)) != null) labelText.gameObject.SetActive(false);
            return btn;
        }

        public static RectTransform ProgressBar(string name, Transform parent, float width, float height, Color fillColor, out Image background)
        {
            var holder = NewRect(name, parent);
            Size(holder.gameObject, width, height);
            background = holder.gameObject.AddComponent<Image>();
            background.color = new Color(1, 1, 1, 0.12f);
            Skin(background, "bar_track", Mathf.Clamp01(height / 24f)); // UI-003: round ends at any height
            var fill = Skin(Img("Fill", holder, fillColor), "bar_fill", Mathf.Clamp01(height / 24f)).rectTransform;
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
            var field = Skin(Img(name, parent, new Color(1f, 1f, 1f, 0.1f)), "field");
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
            text.textPreprocessor = null; // LANG-001: what the player types stays as typed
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
