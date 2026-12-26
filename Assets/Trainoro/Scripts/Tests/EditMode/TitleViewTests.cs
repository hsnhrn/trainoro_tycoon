using NUnit.Framework;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>ART-030: the moving title on the start screen.</summary>
    public class TitleViewTests
    {
        [Test]
        public void EveryPartStartsHiddenOrAboveAndEndsAtRest()
        {
            for (int i = 0; i < TitleView.PartCount; i++)
            {
                var start = TitleView.Pose(i, 0f);
                Assert.IsTrue(start.y == 0f || start.x > 30f, $"part {i} is visible at once");
                Assert.AreEqual(new Vector3(0f, 1f, 1f), TitleView.Pose(i, TitleView.IntroSeconds - 0.01f), $"part {i} has not landed");
            }
        }

        [Test]
        public void TheTitleNeverJumps()
        {
            for (int i = 0; i < TitleView.PartCount; i++)
                for (float t = 0f; t < 12f; t += 1f / 240f)
                    Assert.Less(Mathf.Abs(TitleView.Pose(i, t + 1f / 240f).x - TitleView.Pose(i, t).x), 2f, $"part {i} at {t:0.00} s");
        }

        [Test]
        public void AllPartsUseTheTitleTexture()
        {
            var root = new GameObject("Root", typeof(RectTransform));
            try
            {
                var view = TitleView.Create(root.transform, 150f);
                var images = view.GetComponentsInChildren<UnityEngine.UI.RawImage>();
                Assert.AreEqual(8, images.Length);
                foreach (var img in images)
                {
                    Assert.AreEqual(1024, img.texture.width); Assert.AreEqual(256, img.texture.height);
                    Assert.IsFalse(img.raycastTarget);
                    Assert.IsTrue(img.uvRect.xMin >= 0f && img.uvRect.yMin >= 0f && img.uvRect.xMax <= 1f && img.uvRect.yMax <= 1f);
                }
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
