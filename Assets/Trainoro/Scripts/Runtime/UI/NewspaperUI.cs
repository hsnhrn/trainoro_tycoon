using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>One front page of "The Daily Bounce".</summary>
    public sealed class FrontPage
    {
        public string picture, date, headline, caption, story;
        /// <summary>UI-021: the real people for the photo (null: only the drawn picture).</summary>
        public Simulation.PictureCast cast;
        /// <summary>The results column on the right: what, value.</summary>
        public readonly List<(string what, string value)> results = new List<(string, string)>();
        /// <summary>BRAND-003: what the button says and opens (null: CONTINUE, just closes).</summary>
        public string button;
        public Action then;
    }

    /// <summary>UI-018: big club news as a newspaper that lands on a desk. The clock stands still.</summary>
    public sealed class NewspaperUI : MonoBehaviour
    {
        const float Width = 1290f, Height = 900f;
        static NewspaperUI _open;
        static TMP_FontAsset _serif;
        public static bool IsOpen => _open != null;
        public static int ClosedFrame { get; private set; } = -1;
        GameBootstrap _boot;
        float _speedBefore;
        Sprite _desk, _photo;
        Action _then;

        public static void Show(GameBootstrap boot, FrontPage page, Action then = null)
        {
            if (_open != null || boot == null || boot.Simulation == null || page == null) return;
            _open = new GameObject("NewspaperUI").AddComponent<NewspaperUI>();
            _open._boot = boot;
            _open._then = then ?? page.then;
            _open._speedBefore = boot.Clock.Speed;
            boot.Clock.SetSpeed(0f);
            _open.Build(page);
        }

        /// <summary>The paper's serif letters, filled as they are needed (no asset that changes in the editor).</summary>
        internal static TMP_FontAsset Serif()
        {
            if (_serif != null) return _serif;
            var font = Resources.Load<Font>("UI/Fonts/NotoSerif-Bold");
            if (font == null) return null;
            _serif = TMP_FontAsset.CreateFontAsset(font, 72, 7, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024);
            _serif.hideFlags = HideFlags.HideAndDontSave;
            _serif.fallbackFontAssetTable = new List<TMP_FontAsset> { TMP_Settings.defaultFontAsset };
            return _serif;
        }

        void Build(FrontPage p)
        {
            EnsureEventSystem();
            var canvas = CreateCanvas("NewspaperCanvas", transform, 48);
            var back = Img("Back", canvas.transform, Color.black).rectTransform;
            back.anchorMin = Vector2.zero; back.anchorMax = Vector2.one; back.offsetMin = back.offsetMax = Vector2.zero;
            ArcadeKit.Cover(back, _desk = ArcadeKit.Scene("desk"));
            canvas.gameObject.AddComponent<HallHidden>();
            var root = SafeRoot(canvas);

            var sheet = Skin(Img("Paper", root, Color.white), "paper");
            Place(sheet.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-40f, 0f), new Vector2(Width, Height));
            sheet.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 1.2f);
            var t = sheet.transform;
            const float L = 58f, W = Width - 2f * L; // text area
            var ink = ArcadeKit.Ink;

            Text(t, "Name", "THE DAILY BOUNCE", 76, TextAlignmentOptions.Center, true, L, 30f, W, 92f);
            Rule(t, L, 126f, W, 4f);
            Text(t, "Date", p.date, 22, TextAlignmentOptions.Left, false, L, 131f, W * 0.6f, 32f);
            Text(t, "Price", "Price: one ball", 22, TextAlignmentOptions.Right, false, L + W * 0.6f, 131f, W * 0.4f, 32f);
            Rule(t, L, 165f, W, 2f);
            Text(t, "Headline", p.headline, 74, TextAlignmentOptions.Center, true, L, 174f, W, 100f);

            int n = Mathf.Min(p.results.Count, 8), rows = n > 4 ? 2 : 1, per = (n + rows - 1) / rows; // two rows: the season edition
            float photoW = 720f, photoH = rows == 2 ? 316f : 400f, top = 288f, line = top + photoH + 46f;
            var frame = Img("Photo", t, ink);
            At(frame.rectTransform, L, top, photoW, photoH);
            var club = ClubPicture.Photo(p.cast, transform, (photoW - 6f) / (photoH - 6f), 480); // UI-021
            var photo = club != null ? ArcadeKit.Photo(frame.transform, club.Picture) : ArcadeKit.Crop(frame.transform, _photo = ArcadeKit.Scene(p.picture), photoW - 6f, photoH - 6f);
            photo.color = new Color(1f, 0.97f, 0.9f);
            photo.rectTransform.anchorMin = Vector2.zero; photo.rectTransform.anchorMax = Vector2.one;
            photo.rectTransform.offsetMin = new Vector2(3f, 3f); photo.rectTransform.offsetMax = new Vector2(-3f, -3f);
            Text(t, "Caption", p.caption, 20, TextAlignmentOptions.Left, false, L, top + photoH + 4f, photoW, 30f).fontStyle = FontStyles.Italic;

            float rx = L + photoW + 28f, rw = W - photoW - 28f;
            var story = Text(t, "Story", p.story, 30, TextAlignmentOptions.TopLeft, false, rx, top - 4f, rw, photoH + 34f);
            story.textWrappingMode = TextWrappingModes.Normal;
            story.enableAutoSizing = true; story.fontSizeMin = 18f; story.fontSizeMax = 30f; story.lineSpacing = 6f;

            for (int r = 0; r < rows; r++) Rule(t, L, line + r * 84f, W, 2f);
            for (int i = 0; i < n; i++)
            {
                int row = i / per, inRow = row == rows - 1 ? n - row * per : per;
                float cw = W / inRow, x = L + i % per * cw, y = line + row * 84f;
                Text(t, "What", p.results[i].what, 20, TextAlignmentOptions.Center, false, x + 6f, y + 8f, cw - 12f, 28f);
                Text(t, "Value", p.results[i].value, 34, TextAlignmentOptions.Center, true, x + 6f, y + 34f, cw - 12f, 46f);
                if (i % per > 0) { var bar = Img("Bar", t, new Color(ink.r, ink.g, ink.b, 0.5f)); At(bar.rectTransform, x, y + 10f, 2f, 64f); }
            }
            Pop.In(sheet, 0.45f, 200f);

            var b = ArcadeKit.Gloss(Btn("Continue", root, p.button ?? "CONTINUE", 32, Accent, Close, out _, Sfx.UiConfirm), Accent);
            Place((RectTransform)b.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-36f, 36f), new Vector2(340f, 96f));
        }

        static TMP_Text Text(Transform t, string name, string text, int size, TextAlignmentOptions align, bool serif, float x, float y, float w, float h)
        {
            var l = SingleLine(Txt(name, t, size, TextAnchor.MiddleCenter, FontStyle.Normal, ArcadeKit.Ink), 0.5f);
            if (serif && Serif() != null) l.font = Serif();
            l.alignment = align;
            l.text = text;
            At(l.rectTransform, x, y, w, h);
            return l;
        }

        static void Rule(Transform t, float x, float y, float w, float h) => At(Skin(Img("Rule", t, ArcadeKit.Ink), "rule").rectTransform, x, y - 2f, w, h + 4f);

        /// <summary>From the sheet's upper left corner.</summary>
        static void At(RectTransform rt, float x, float y, float w, float h) => Place(rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -y), new Vector2(w, h));

        void Update()
        {
            if (_boot == null || _boot.Simulation == null) { Destroy(gameObject); return; }
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) Close();
        }

        void Close()
        {
            if (_boot != null) _boot.Clock.SetSpeed(_speedBefore);
            ClosedFrame = Time.frameCount;
            _open = null;
            Destroy(gameObject);
            _then?.Invoke();
        }

        void OnDestroy() { if (_open == this) _open = null; ArcadeKit.Drop(_desk); ArcadeKit.Drop(_photo); }
    }
}
