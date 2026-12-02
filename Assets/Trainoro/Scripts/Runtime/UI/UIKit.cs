using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Trainoro
{
    /// <summary>
    /// Code-built uGUI helpers and palette shared by the prototype HUDs.
    /// Temporary: replaced by prefabs + TextMeshPro with UI-003.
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

        static Font _font;
        public static Font DefaultFont => _font != null ? _font : (_font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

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

        public static Text Txt(string name, Transform parent, int size, TextAnchor anchor, FontStyle style, Color color)
        {
            var t = NewRect(name, parent).gameObject.AddComponent<Text>();
            t.font = DefaultFont;
            t.fontSize = size;
            t.fontStyle = style;
            t.alignment = anchor;
            t.color = color;
            t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        public static Button Btn(string name, Transform parent, string label, int fontSize, Color color, Action onClick, out Text labelText)
        {
            var img = Img(name, parent, color);
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => { ClubAudio.Ui(Sfx.UiClick); onClick(); });
            labelText = Txt("Label", img.transform, fontSize, TextAnchor.MiddleCenter, FontStyle.Bold, Color.white);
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
