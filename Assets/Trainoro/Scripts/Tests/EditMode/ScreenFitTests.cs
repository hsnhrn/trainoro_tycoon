using NUnit.Framework;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>UI-016: the interface fits tablets and foldables and stays as it was on phones.</summary>
    public class ScreenFitTests
    {
        static readonly Vector2 Reference = new Vector2(1920, 1080);

        [TestCase(2340, 1080)] [TestCase(1920, 1080)] [TestCase(2316, 904)]
        public void Phones_KeepTheirScale(int w, int h)
        {
            float usual = Mathf.Sqrt(w / 1920f * (h / 1080f));
            Assert.AreEqual(usual, ScreenFitScaler.ScaleFor(new Vector2(w, h), Reference, 0.5f), 1e-4f);
        }

        [TestCase(2048, 1536)] [TestCase(2560, 1600)] [TestCase(2176, 1812)] [TestCase(1000, 1000)]
        public void SquarerScreens_ShowTheFullWidth(int w, int h)
        {
            float s = ScreenFitScaler.ScaleFor(new Vector2(w, h), Reference, 0.5f);
            Assert.AreEqual(1920f, w / s, 0.1f);
            Assert.GreaterOrEqual(h / s, 1080f, "and more height than usual");
        }

        [Test]
        public void AWindow_ShrinksOnlyWhenItMust()
        {
            var size = new Vector2(1640, 960);
            Assert.AreEqual(1f, FitWindow.ScaleFor(new Vector2(2120, 978), size));
            float s = FitWindow.ScaleFor(new Vector2(2305, 900), size);
            Assert.Less(s * 960f, 900f);
            Assert.Greater(s, 0.9f);
            Assert.AreEqual(1f, FitWindow.ScaleFor(Vector2.zero, size), "not laid out yet");
        }

        [Test]
        public void TheMap_FillsItsWindow()
        {
            foreach (var view in new[] { new Vector2(1598, 890), new Vector2(1394, 1511), new Vector2(1394, 1352), new Vector2(1783, 812) })
            {
                float z = RegionMapUI.LowestZoom(view);
                Assert.GreaterOrEqual(2400f * z, view.x - 0.1f);
                Assert.GreaterOrEqual(1350f * z, view.y - 0.1f);
            }
        }
    }
}
