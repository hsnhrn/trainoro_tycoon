using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Trainoro.Tests
{
    /// <summary>UI-018: the arcade look: its frames are there, text stays readable on them, windows end at their full size.</summary>
    public class ArcadeLookTests
    {
        static float Lum(Color c) { c = c.linear; return 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b; }
        static float Contrast(Color a, Color b) { float x = Lum(a), y = Lum(b); return (Mathf.Max(x, y) + 0.05f) / (Mathf.Min(x, y) + 0.05f); }

        [Test]
        public void EveryFrameIsThere()
        {
            foreach (var f in new[] { "window", "window_calm", "panel_fill", "edge", "button_gloss", "card_arcade", "ribbon", "round_gloss", "sunburst", "tag", "sticker", "paper", "rule" })
                Assert.IsNotNull(UIKit.Frame(f), f);
            foreach (var p in new[] { "win", "desk" }) Assert.IsNotNull(ArcadeKit.Scene(p), p);
        }

        [Test]
        public void TextColoursAreReadableOnTheWindows()
        {
            var body = new Color(17 / 255f, 40 / 255f, 98 / 255f); // window_calm below its bright top
            var panel = new Color(UIKit.PanelBg.r, UIKit.PanelBg.g, UIKit.PanelBg.b);
            foreach (var bg in new[] { body, panel })
                foreach (var c in new[] { Color.white, UIKit.Muted, UIKit.Accent, UIKit.Gold, UIKit.Positive, UIKit.Negative, UIKit.Warning })
                    Assert.GreaterOrEqual(Contrast(c, bg), 4.5f, $"{c} on {bg}");
            var card = new Color(33 / 255f, 74 / 255f, 164 / 255f); // the middle of a shop card
            foreach (var c in new[] { Color.white, ArcadeKit.OnBlue, ArcadeKit.WarnOnBlue }) Assert.GreaterOrEqual(Contrast(c, card), 4.5f, $"{c} on a card");
            Assert.GreaterOrEqual(Contrast(ArcadeKit.Navy, new Color(1f, 208 / 255f, 62 / 255f)), 4.5f, "price tag");
        }

        [Test]
        public void AWindowPopsToItsFullSize()
        {
            Assert.AreEqual(1f, Pop.SizeAt(1f), 1e-4f);
            Assert.AreEqual(0.8f, Pop.SizeAt(0f), 1e-4f);
        }

        [Test]
        public void CloseButtonsAreRoundAndRed_OthersGlossy()
        {
            var root = new GameObject("Root", typeof(RectTransform));
            try
            {
                var x = UIKit.Btn("Close", root.transform, "X", 22, UIKit.ButtonDark, () => { }, out _).GetComponent<Image>();
                Assert.AreEqual(ArcadeKit.CloseRed, x.color);
                Assert.AreEqual("round_gloss", x.sprite.name);
                var b = UIKit.Btn("Go", root.transform, "Go", 22, UIKit.ButtonBlue, () => { }, out _).GetComponent<Image>();
                Assert.AreEqual("button_gloss", b.sprite.name);
                var t = Title3D.Create(root.transform, "SHOP", 40, TitleLook.Gold);
                t.Text = "CLUB";
                foreach (var l in t.GetComponentsInChildren<TMPro.TMP_Text>()) Assert.AreEqual("CLUB", l.text);
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
