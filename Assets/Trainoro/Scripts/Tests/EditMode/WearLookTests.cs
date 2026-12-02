using NUnit.Framework;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>ART-003 (KI-037): worn equipment looks worn below 60 % and more below 30 %.</summary>
    public class WearLookTests
    {
        [Test]
        public void Stages_At60And30()
        {
            Assert.AreEqual(0, WearLook.Stage(100f));
            Assert.AreEqual(0, WearLook.Stage(60f));
            Assert.AreEqual(1, WearLook.Stage(59.9f));
            Assert.AreEqual(1, WearLook.Stage(30f));
            Assert.AreEqual(2, WearLook.Stage(29.9f));
        }

        [Test]
        public void Fade_DullsAndDarkens_MoreWhenVeryWorn()
        {
            var blue = new Color(0.06f, 0.2f, 0.48f, 1f);
            Assert.AreEqual(blue, WearLook.Fade(blue, 0));
            float Sat(Color c) { Color.RGBToHSV(c, out _, out float s, out _); return s; }
            var worn = WearLook.Fade(blue, 1);
            var very = WearLook.Fade(blue, 2);
            Assert.Less(Sat(worn), Sat(blue), "worn colours fade");
            Assert.Less(Sat(very), Sat(worn), "very worn fades more");
            Assert.AreEqual(1f, very.a, 1e-5, "opacity kept");
            Assert.Less(WearLook.Smoothness(0.35f, 2), WearLook.Smoothness(0.35f, 1));
            Assert.AreEqual(0.35f, WearLook.Smoothness(0.35f, 0), 1e-6);
        }

        [Test]
        public void Variants_AreSharedAndMapBackToTheOriginal()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            Assume.That(shader, Is.Not.Null);
            var m = new Material(shader) { name = "TestTop" };
            m.SetColor("_BaseColor", Color.blue);
            var w1 = WearLook.For(m, 1);
            Assert.AreSame(w1, WearLook.For(m, 1), "one shared variant per material and stage");
            Assert.AreSame(w1, WearLook.For(w1, 1), "a worn material asked again stays the same variant");
            Assert.AreSame(m, WearLook.Original(w1));
            Assert.AreSame(m, WearLook.For(w1, 0), "repaired: back to the original");
            Assert.AreNotEqual(m.GetColor("_BaseColor"), w1.GetColor("_BaseColor"));
            Object.DestroyImmediate(WearLook.For(m, 2));
            Object.DestroyImmediate(w1);
            Object.DestroyImmediate(m);
        }
    }
}
