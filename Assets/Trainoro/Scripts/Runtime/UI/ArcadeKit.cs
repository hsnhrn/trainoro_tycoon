using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>
    /// UI-018: the arcade look on top of <see cref="UIKit"/>: orange-edged blue windows, glossy buttons, ribbons, price tags,
    /// 3D lettering like the logo. The frames are drawn by ArtSource/UI/Kit/source/arcade.py in full colour (tint white).
    /// </summary>
    public static class ArcadeKit
    {
        public static readonly Color TabBlue = new Color(0.17f, 0.42f, 0.86f);
        public static readonly Color CloseRed = new Color(0.9f, 0.2f, 0.17f);
        public static readonly Color Ink = new Color(0.1f, 0.09f, 0.08f);
        public static readonly Color Navy = new Color(0.03f, 0.07f, 0.2f);
        /// <summary>Small text on the blue cards (contrast at least 4.5 : 1).</summary>
        public static readonly Color OnBlue = new Color(0.86f, 0.92f, 1f), WarnOnBlue = new Color(1f, 0.76f, 0.7f);

        /// <summary>The blue window with the orange edge.</summary>
        public static Image Window(Image img, bool calm = true, bool pop = true)
        {
            img.color = Color.white;
            if (pop) img.gameObject.AddComponent<Pop>();
            return Skin(img, calm ? "window_calm" : "window");
        }

        /// <summary>
        /// The window's name on a ribbon at the left end of its header row. The ribbon reaches out over the window's edge:
        /// <paramref name="left"/> and <paramref name="top"/> are the window's paddings.
        /// </summary>
        public static Title3D HeaderRibbon(Transform header, string title, float width, float height, float left, float top)
        {
            var place = NewRect("Title", header);
            Size(place.gameObject, width, height * 0.62f);
            place.GetComponent<LayoutElement>().minWidth = width;
            var img = Ribbon(place, title, Mathf.RoundToInt(height * 0.44f));
            img.pixelsPerUnitMultiplier = 88f / height;
            Place(img.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(6f - left, top - 2f), new Vector2(width + left - 6f, height));
            var rt = (RectTransform)img.transform.GetChild(0);
            rt.offsetMin = new Vector2(height * 0.46f, height * 0.16f); rt.offsetMax = new Vector2(-height * 0.46f, -height * 0.02f);
            return img.GetComponentInChildren<Title3D>();
        }

        /// <summary>Gives a button another colour.</summary>
        public static Button Gloss(Button b, Color color)
        {
            var img = b.GetComponent<Image>();
            img.color = color;
            return b;
        }

        /// <summary>The round red close button.</summary>
        public static Button RoundClose(Transform parent, System.Action onClick)
        {
            return Btn("Close", parent, "X", 30, CloseRed, onClick, out _, Sfx.UiBack);
        }

        /// <summary>An orange ribbon with the window's name in lettering.</summary>
        public static Image Ribbon(Transform parent, string title, int size)
        {
            var img = Skin(Img("Ribbon", parent, Color.white), "ribbon");
            img.raycastTarget = false;
            var t = Title3D.Create(img.transform, title, size, TitleLook.White);
            var rt = (RectTransform)t.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = new Vector2(48f, 16f); rt.offsetMax = new Vector2(-48f, -2f);
            return img;
        }

        /// <summary>The icon on a button of the EDIT HALL and ROOMS bars.</summary>
        public static string BarIcon(string name) => name switch
        {
            "Rotate" => "rotate", "Cancel" => "cancel", "DoneLine" => "confirm", "Sell" => "sell",
            "Remove" => "close", "Demolish" => "close", _ => null,
        };

        /// <summary>A picture that fills its parent and keeps its shape (cut at the edges).</summary>
        public static Image Cover(Transform parent, Sprite sprite)
        {
            var img = Img("Picture", parent, Color.white);
            img.sprite = sprite; img.raycastTarget = false;
            var fit = img.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = sprite != null ? sprite.rect.width / sprite.rect.height : 2f;
            return img;
        }

        /// <summary>The middle of a picture, cut to width : height without a mask (a RectMask2D cannot be tilted).</summary>
        public static RawImage Crop(Transform parent, Sprite sprite, float width, float height)
        {
            var img = NewRect("Picture", parent).gameObject.AddComponent<RawImage>();
            img.raycastTarget = false;
            if (sprite == null) { img.color = Navy; return img; }
            img.texture = sprite.texture;
            float have = sprite.rect.width / sprite.rect.height, want = width / height, w = Mathf.Min(1f, want / have), h = Mathf.Min(1f, have / want);
            img.uvRect = new Rect((1f - w) * 0.5f, (1f - h) * 0.5f, w, h);
            return img;
        }

        /// <summary>UI-021: a finished club photo.</summary>
        public static RawImage Photo(Transform parent, Texture picture)
        {
            var img = NewRect("Picture", parent).gameObject.AddComponent<RawImage>();
            img.texture = picture; img.raycastTarget = false;
            return img;
        }

        /// <summary>UI-021: pixels for a picture over the whole screen: its shape, at most 1600 wide.</summary>
        public static (int w, int h) ScreenPicture()
        {
            float k = Mathf.Min(1f, 1600f / Mathf.Max(1, Screen.width));
            return (Mathf.Max(16, Mathf.RoundToInt(Screen.width * k)), Mathf.Max(16, Mathf.RoundToInt(Screen.height * k)));
        }

        /// <summary>UI-021: a live picture over the whole parent, darker at the foot for the lettering and the button.</summary>
        public static void Live(Transform parent, Texture picture)
        {
            var img = NewRect("Picture", parent).gameObject.AddComponent<RawImage>();
            img.texture = picture; img.raycastTarget = false;
            Fill(img.rectTransform);
            var foot = NewRect("Foot", parent).gameObject.AddComponent<RawImage>();
            foot.texture = Foot(); foot.raycastTarget = false; foot.color = new Color(0.02f, 0.05f, 0.17f);
            Fill(foot.rectTransform);
            foot.rectTransform.anchorMax = new Vector2(1f, 0.42f);
        }

        static void Fill(RectTransform rt) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; }

        static Texture2D _foot;
        static Texture2D Foot()
        {
            if (_foot != null) return _foot;
            const int n = 32; var px = new Color32[n];
            for (int i = 0; i < n; i++) px[i] = new Color32(255, 255, 255, (byte)(215f * Mathf.Pow(1f - i / (n - 1f), 1.2f)));
            _foot = new Texture2D(1, n, TextureFormat.RGBA32, false) { name = "PictureFoot", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            _foot.SetPixels32(px); _foot.Apply(false, true);
            return _foot;
        }

        /// <summary>A large picture of Resources/UI/Scenes. Give it back with <see cref="Drop"/> when it is no longer shown.</summary>
        public static Sprite Scene(string name) => Resources.Load<Sprite>("UI/Scenes/" + name);
        public static void Drop(Sprite s) { if (s != null) Resources.UnloadAsset(s.texture); }
    }

    public enum TitleLook { Gold, White }

    /// <summary>
    /// UI-018: lettering like the logo from normal text, so every title can be translated: a light front with a colour run, its side
    /// below it and a thick dark edge behind. The edge only uses the font shader's face dilation (no extra shader variant).
    /// </summary>
    public sealed class Title3D : MonoBehaviour
    {
        static Material _edge;
        readonly TMP_Text[] _layers = new TMP_Text[4];

        public string Text { get => _layers[3].text; set { foreach (var l in _layers) l.text = value; } }
        public TMP_Text Front => _layers[3];

        public static Title3D Create(Transform parent, string text, int size, TitleLook look)
        {
            var t = NewRect("Title3D", parent).gameObject.AddComponent<Title3D>();
            float u = size / 60f;
            Color side = look == TitleLook.Gold ? new Color(0.72f, 0.22f, 0.02f) : new Color(0.55f, 0.64f, 0.85f);
            for (int i = 0; i < 4; i++)
            {
                var l = SingleLine(Txt("Layer" + i, t.transform, size, TextAnchor.MiddleCenter, FontStyle.Bold, i < 2 ? ArcadeKit.Navy : i == 2 ? side : Color.white), 0.4f);
                var rt = l.rectTransform;
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
                float down = (i == 0 ? -8f : i == 2 ? -4f : 0f) * u;
                rt.offsetMin = rt.offsetMax = new Vector2(0f, down);
                l.characterSpacing = 3f;
                if (i < 2) l.fontSharedMaterial = Edge(l);
                t._layers[i] = l;
            }
            var f = t._layers[3];
            f.enableVertexGradient = true;
            Color top = look == TitleLook.Gold ? new Color(1f, 0.93f, 0.42f) : Color.white, low = look == TitleLook.Gold ? new Color(1f, 0.6f, 0.1f) : new Color(0.86f, 0.92f, 1f);
            f.colorGradient = new VertexGradient(top, top, low, low);
            t.Text = text;
            return t;
        }

        static Material Edge(TMP_Text l)
        {
            if (_edge != null) return _edge;
            _edge = new Material(l.fontSharedMaterial) { name = "Title edge", hideFlags = HideFlags.HideAndDontSave };
            _edge.SetFloat(ShaderUtilities.ID_FaceDilate, 0.75f);
            ShaderUtilities.UpdateShaderRatios(_edge);
            return _edge;
        }
    }

    /// <summary>UI-018: a button that sinks a little under the finger.</summary>
    public sealed class PressSink : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public void OnPointerDown(PointerEventData e) => transform.localScale = new Vector3(0.96f, 0.94f, 1f);
        public void OnPointerUp(PointerEventData e) => transform.localScale = Vector3.one;
        void OnDisable() => transform.localScale = Vector3.one;
    }

    /// <summary>UI-018: a window pops in within 0.2 s (also while the game is paused); a newspaper also spins in.</summary>
    public sealed class Pop : MonoBehaviour
    {
        const float Seconds = 0.2f;
        float _time, _length = Seconds, _spin, _end;

        public static void In(Component c, float seconds = Seconds, float spin = 0f)
        {
            var p = c.GetComponent<Pop>();
            if (p == null) { p = c.gameObject.AddComponent<Pop>(); p._end = c.transform.localEulerAngles.z; }
            p._time = 0f; p._length = seconds; p._spin = spin;
            p.Show();
        }

        /// <summary>Size at time t (0…1): from 0.8 a little over 1 and back.</summary>
        public static float SizeAt(float t) { t = Mathf.Clamp01(t) - 1f; return 0.8f + 0.2f * (1f + t * t * (2.7f * t + 1.7f)); }

        void OnEnable() { _time = 0f; Show(); }

        void Update()
        {
            if (_time >= _length) return;
            _time += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            Show();
        }

        void Show()
        {
            float t = Mathf.Clamp01(_time / _length);
            transform.localScale = Vector3.one * SizeAt(t);
            transform.localRotation = Quaternion.Euler(0f, 0f, _end + _spin * (1f - t) * (1f - t));
        }

    }
}
