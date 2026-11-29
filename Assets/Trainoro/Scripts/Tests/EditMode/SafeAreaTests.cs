using NUnit.Framework;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>MOB: safe-area anchors for notched / rounded phones.</summary>
    public class SafeAreaTests
    {
        [Test]
        public void FullScreen_GivesFullAnchors()
        {
            SafeAreaFitter.Anchors(new Rect(0, 0, 2408, 1080), new Vector2Int(2408, 1080), out var min, out var max);
            Assert.AreEqual(Vector2.zero, min);
            Assert.AreEqual(Vector2.one, max);
        }

        [Test]
        public void LandscapeNotch_InsetsTheLeftEdgeOnly()
        {
            // Camera cut-out on the left in landscape: 80 px unsafe.
            SafeAreaFitter.Anchors(new Rect(80, 0, 2328, 1080), new Vector2Int(2408, 1080), out var min, out var max);
            Assert.AreEqual(80f / 2408f, min.x, 1e-5);
            Assert.AreEqual(0f, min.y, 1e-5);
            Assert.AreEqual(1f, max.x, 1e-5);
            Assert.AreEqual(1f, max.y, 1e-5);
        }

        [Test]
        public void UnknownSize_FallsBackToFullScreen()
        {
            SafeAreaFitter.Anchors(new Rect(0, 0, 0, 0), new Vector2Int(0, 0), out var min, out var max);
            Assert.AreEqual(Vector2.zero, min);
            Assert.AreEqual(Vector2.one, max);
        }
    }
}
