using System;
using Trainoro.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>UI-022: the building blocks of the CLUB pages: cards, portraits, bars.</summary>
    public partial class ClubUI
    {
        const float CardHeight = 322f;
        float _cardWidth = 284f;

        /// <summary>The page's width, worked out from the window (its layout is not there yet when it opens).</summary>
        float PageWidth(bool side) => Mathf.Max(600f, _frame.rect.width - 60f - (side ? SideWidth + 18f : 0f));
        float PageHeight => Mathf.Max(400f, _frame.rect.height - 46f - 62f - 50f - 2f - 30f);

        /// <summary>As many cards beside each other as fit, each at least <paramref name="least"/> wide; together they fill the row.</summary>
        static float FitWidth(float width, float least) { int n = Mathf.Max(1, Mathf.FloorToInt((width + 12f) / (least + 12f))); return Mathf.Floor((width - 12f * (n - 1)) / n); }

        static void Stretch(RectTransform rt, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom); rt.offsetMax = new Vector2(-right, -top);
        }

        /// <summary>Cards side by side, as many as fit.</summary>
        Transform CardGrid(float width, float height = CardHeight)
        {
            var g = NewRect("Cards", _into).gameObject.AddComponent<GridLayoutGroup>();
            g.cellSize = new Vector2(width, height); g.spacing = new Vector2(12f, 12f);
            return g.transform;
        }

        /// <summary>A blue card; with <paramref name="tap"/> it is a button.</summary>
        static RectTransform Card(string name, Transform parent, Action tap)
        {
            var img = Skin(Img(name, parent, Color.white), "card_arcade");
            if (tap == null) return img.rectTransform;
            img.gameObject.AddComponent<PressSink>();
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.onClick.AddListener(() => { ClubAudio.Ui(Sfx.UiClick); tap(); });
            return img.rectTransform;
        }

        /// <summary>The orange ring of the chosen card.</summary>
        static void Ring(Transform card)
        {
            var r = Skin(Img("Chosen", card, Color.white), "edge", 1.1f);
            r.fillCenter = false; r.raycastTarget = false;
            Stretch(r.rectTransform, -1f, 2f, -1f, -1f);
        }

        static TMP_Text Label(Transform parent, string text, int size, TextAnchor anchor, FontStyle style, Color color, float x, float y, float w, float h)
        {
            var t = SingleLine(Txt("Label", parent, size, anchor, style, color));
            t.text = text;
            Place(t.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -y), new Vector2(w, h));
            return t;
        }

        static Image IconAt(Transform parent, string icon, Color color, float x, float y, float size)
        {
            var i = Img("Icon", parent, color);
            i.sprite = Icon(icon); i.preserveAspect = true; i.raycastTarget = false;
            Place(i.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -y), new Vector2(size, size));
            return i;
        }

        static RectTransform BarAt(Transform parent, float x, float y, float w, float h, Color color, float share, float behind = 0f)
        {
            var fill = ProgressBar("Bar", parent, w, h, color, out var track);
            var rt = track.rectTransform;
            Place(rt, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -y), new Vector2(w, h));
            track.color = new Color(0f, 0.03f, 0.12f, 0.55f);
            if (behind > 0f) // what can still be learned
            {
                var b = Skin(Img("Behind", rt, new Color(color.r, color.g, color.b, 0.35f)), "bar_fill", Mathf.Clamp01(h / 24f)).rectTransform;
                b.SetAsFirstSibling(); SetFill(b, behind);
            }
            SetFill(fill, share);
            return rt;
        }

        /// <summary>A portrait with a rounded edge at a fixed place of a card.</summary>
        static RawImage FaceAt(Transform parent, PictureActor who, RivalClub team, float x, float y, float w, float h)
        {
            var img = Portraits.Show(parent, who, team);
            Place(img.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -y), new Vector2(w, h));
            float cut = 1f - (w / h) / ((float)Portraits.Width / Portraits.Height); // never stretched: cut above and below, or at the sides
            img.uvRect = cut < 0f ? new Rect(0f, -cut * 0.45f / (1f - cut), 1f, 1f / (1f - cut)) : new Rect(cut * 0.5f, 0f, 1f - cut, 1f);
            var edge = Skin(Img("Edge", img.transform, new Color(0.45f, 0.66f, 1f)), "button_outline");
            edge.fillCenter = false; edge.raycastTarget = false; Stretch(edge.rectTransform, -2f, -2f, -2f, -2f);
            return img;
        }

        /// <summary>KI-238: a tag on a person's picture ("Tired"): at its lower edge, over the shirt and never over the face.</summary>
        void FaceBadge(Transform card, string text, Color color, float w) =>
            Badge(card, text, color, 20f, FaceBadgeY, Mathf.Min(w, _cardWidth - 40f - (card.Find("Skills") != null ? 72f : 0f))); // the skills button is in the right corner

        internal const float FaceBadgeY = 14f + Face - 32f - 6f;

        /// <summary>A coloured tag over a card's picture.</summary>
        static void Badge(Transform card, string text, Color color, float x, float y, float w)
        {
            var p = Skin(Img("Badge", card, color), "pill", 0.7f);
            p.raycastTarget = false;
            Place(p.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -y), new Vector2(w, 32f));
            var t = SingleLine(Txt("Text", p.transform, 18, TextAnchor.MiddleCenter, FontStyle.Bold, ArcadeKit.Ink));
            t.text = text; Stretch(t.rectTransform, 10f, 0f, 10f, 0f);
        }

        static string MoodIcon(float morale, ClubSettings s) => morale < s.career.low ? "mood_bad" : morale > s.career.high ? "mood_good" : "mood_ok";

        /// <summary>One value of the person in the side panel: icon, name, bar (or none), value.</summary>
        void MoodRow(ClubPlayer p)
        {
            string text = MoraleText(p).Replace($"Mood {p.Morale:0}", "").Trim().Replace("\n", "  ·  ");
            ValueRow(MoodIcon(p.Morale, C.Settings), "Mood", $"{p.Morale:0}", p.Morale / 100f, MoraleColour(p) == Color.white ? Warning : MoraleColour(p), text.Length > 0 ? text : null);
        }

        void ValueRow(string icon, string label, string value, float share, Color color, string hint = null)
        {
            var row = NewRow(hint == null ? 36f : 54f);
            IconIn(row.transform, icon, 28f, color);
            var l = Cell(row, hint == null ? label : $"{label}\n<size=18><color=#{Hex(Muted)}>{hint}</color></size>", 0f, 20, FontStyle.Normal, Color.white);
            var le = l.GetComponent<LayoutElement>(); le.flexibleWidth = 1; le.minWidth = 0;
            if (share >= 0f) { var f = ProgressBar("Bar", row.transform, 190, 16, color, out var track); SetFill(f, share); track.GetComponent<LayoutElement>().flexibleHeight = 0; row.childForceExpandHeight = false; }
            Cell(row, value, 130, 20, FontStyle.Bold, Color.white, TextAnchor.MiddleRight);
        }

        /// <summary>Two or three wide buttons beside each other in the side panel.</summary>
        HorizontalLayoutGroup ButtonRow() { var r = NewRow(60f); r.spacing = 10f; return r; }

        static Button WideButton(HorizontalLayoutGroup row, string label, string icon, Color color, bool can, Action tap, Sfx? sound = Sfx.UiClick)
        {
            var b = SmallButton(row, label, 120, color, can, tap, sound);
            var le = b.GetComponent<LayoutElement>(); le.flexibleWidth = 1; le.minWidth = 0;
            var t = b.GetComponentInChildren<TMP_Text>(); t.fontSizeMax = 21f;
            if (icon != null) IconOn(b, t, icon, 28f);
            return b;
        }

        // ------------------------------------------------------------------ Steps 2 to 4: boards, cards at fixed places, small pictures

        /// <summary>A strip of the page on which cards are placed by hand.</summary>
        RectTransform Board(float height)
        {
            var b = NewRect("Board", _into);
            var le = b.gameObject.AddComponent<LayoutElement>(); le.preferredHeight = le.minHeight = height;
            return b;
        }

        static RectTransform CardAt(Transform board, string name, float x, float w, float h, Action tap = null, float y = 0f)
        {
            var c = Card(name, board, tap);
            Place(c, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -y), new Vector2(w, h));
            return c;
        }

        /// <summary>Two columns beside each other, each filled by its own builder.</summary>
        void Columns(float left, Action a, Action b)
        {
            var row = Row("Columns", _into, 18); row.childAlignment = TextAnchor.UpperLeft;
            var from = _into;
            RectTransform Column(string name, float w)
            {
                var c = NewRect(name, row.transform);
                var v = c.gameObject.AddComponent<VerticalLayoutGroup>();
                v.spacing = 8f; v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
                var le = c.gameObject.AddComponent<LayoutElement>(); le.preferredWidth = le.minWidth = w; le.flexibleWidth = 0f;
                return c;
            }
            var l = Column("Left", left); var r = Column("Right", PageWidth(false) - left - 18f);
            _into = l; a(); _into = r; b(); _into = from;
        }

        /// <summary>Text over several lines that gets a little smaller before it is cut off.</summary>
        static TMP_Text Lines(Transform parent, string text, int size, Color color, float x, float y, float w, float h, TextAnchor anchor = TextAnchor.UpperLeft, FontStyle style = FontStyle.Normal)
        {
            var t = Txt("Lines", parent, size, anchor, style, color);
            t.textWrappingMode = TextWrappingModes.Normal;
            t.fontSizeMax = t.fontSize; t.fontSizeMin = 15f; t.enableAutoSizing = true; t.overflowMode = TextOverflowModes.Ellipsis;
            t.text = text; t.raycastTarget = false;
            Place(t.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -y), new Vector2(w, h));
            return t;
        }

        static Button CardButton(Transform card, string label, string icon, Color color, bool can, Action tap, float x, float w, float bottom = 16f, Sfx? sound = Sfx.UiClick)
        {
            var b = Btn("Button", card, label, 20, color, tap, out var t, sound);
            Place((RectTransform)b.transform, Vector2.zero, Vector2.zero, new Vector2(x, bottom), new Vector2(w, 50f));
            b.interactable = can;
            var c = b.colors; c.disabledColor = new Color(0.45f, 0.45f, 0.5f, 0.5f); b.colors = c;
            if (icon != null) IconOn(b, t, icon, 26f);
            return b;
        }

        static void StarsAt(Transform card, int stars, float x, float y, float size)
        {
            for (int i = 0; i < 5; i++) IconAt(card, "star", i < stars ? Gold : new Color(1f, 1f, 1f, 0.18f), x + i * (size + 3f), y, size);
        }

        static Image DotAt(Transform card, Color color, float x, float y, float size)
        {
            var d = Img("Dot", card, color); d.sprite = Frame("circle"); d.raycastTarget = false;
            Place(d.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -y), new Vector2(size, size));
            return d;
        }

        /// <summary>Last results as dots, newest on the right: green won, red lost.</summary>
        static void FormDots(Transform card, System.Collections.Generic.List<int> form, float x, float y, float size = 18f)
        {
            for (int i = 0; i < 5; i++)
            {
                int k = form.Count - 5 + i;
                DotAt(card, k < 0 ? new Color(1f, 1f, 1f, 0.14f) : form[k] > 0 ? Positive : Negative, x + i * (size + 5f), y, size);
            }
        }

        static RawImage LogoAt(Transform card, ClubEmblemDesign d, float x, float y, float size)
        {
            var l = EmblemArt.LogoSoon(card, "Logo", d); l.raycastTarget = false;
            Place(l.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -y), new Vector2(size, size));
            return l;
        }

        ClubEmblemDesign EmblemOf(int clubId) => clubId == League.Us ? C.Emblem.Design : _sim.EmblemOf(_sim.League.Rival(clubId));
        string ClubName(int clubId) => clubId == League.Us ? C.Name : _sim.League.Rival(clubId)?.Name ?? "";

        /// <summary>A number with its icon and what it means.</summary>
        static RectTransform NumberTile(Transform board, string icon, string value, string label, Color color, float x, float w, float h = 104f)
        {
            var c = CardAt(board, "Number", x, w, h);
            IconAt(c, icon, color, 18f, 20f, 54f);
            Label(c, value, 34, TextAnchor.MiddleLeft, FontStyle.Bold, color, 86f, 14f, w - 100f, 42f);
            Lines(c, label, 18, ArcadeKit.OnBlue, 86f, 56f, w - 100f, h - 64f);
            return c;
        }

        void NumberTiles(params (string icon, string value, string label, Color color)[] all)
        {
            var b = Board(104f); float w = (PageWidth(false) - 12f * (all.Length - 1)) / all.Length;
            for (int i = 0; i < all.Length; i++) NumberTile(b, all[i].icon, all[i].value, all[i].label, all[i].color, (w + 12f) * i, w);
        }

        /// <summary>A wide card for a page that has nothing to show yet, or a first step to take.</summary>
        void Hero(string icon, string title, string text, string button = null, string buttonIcon = null, bool can = true, Action tap = null, Sfx? sound = Sfx.UiClick)
        {
            float w = PageWidth(false), h = button == null ? 190f : 260f;
            var c = CardAt(Board(h), "Hero", 0f, w, h);
            IconAt(c, icon, Gold, 40f, 36f, 118f);
            Label(c, title, 32, TextAnchor.MiddleLeft, FontStyle.Bold, Color.white, 196f, 28f, w - 236f, 44f);
            Lines(c, text, 22, ArcadeKit.OnBlue, 196f, 76f, Mathf.Min(1100f, w - 236f), 92f);
            if (button != null) CardButton(c, button, buttonIcon, Accent, can, tap, 196f, 440f, 24f, sound);
        }

        /// <summary>A text in a head row, exactly as wide as it is in the player's language.</summary>
        static void HeadCell(HorizontalLayoutGroup row, string text, int size, FontStyle style, Color color)
        {
            var t = SingleLine(Txt("Cell", row.transform, size, TextAnchor.MiddleLeft, style, color));
            t.text = text; // (measured through the label, so in German as well)
            var le = t.gameObject.AddComponent<LayoutElement>(); le.preferredWidth = le.minWidth = Mathf.Ceil(t.GetPreferredValues(Loc.T(text)).x) + 24f;
        }

        /// <summary>The "i" that keeps long explanations off the page.</summary>
        void InfoButton(HorizontalLayoutGroup row, string title, string text)
        {
            var b = Btn("Info", row.transform, "", 20, ButtonDark, () => AskOver(title, text, null, "OK", ButtonBlue, true, () => { }), out var t);
            IconOn(b, t, "info", 30f); Size(b.gameObject, 58f, 48f); b.GetComponent<LayoutElement>().minWidth = 58f;
        }
    }
}
