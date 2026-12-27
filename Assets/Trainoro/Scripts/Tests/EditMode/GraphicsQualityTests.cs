using NUnit.Framework;

namespace Trainoro.Tests
{
    /// <summary>PERF-001: phones with little memory start lighter; the others keep the full look.</summary>
    public class GraphicsQualityTests
    {
        [TestCase(2800, QualityTier.Low)]     // sold with 3 GB
        [TestCase(3700, QualityTier.Medium)]  // 4 GB
        [TestCase(5500, QualityTier.High)]    // 6 GB
        [TestCase(0, QualityTier.High)]       // unknown
        public void DefaultTier_FollowsTheMemory(int memoryMB, QualityTier tier) =>
            Assert.AreEqual(tier, GraphicsQuality.DefaultTier(memoryMB));

        [Test]
        public void HalfPictures_OnLowOrWithLittleMemory()
        {
            Assert.IsTrue(GraphicsQuality.HalfPictures(QualityTier.High, 3700));
            Assert.IsTrue(GraphicsQuality.HalfPictures(QualityTier.Low, 8000));
            Assert.IsFalse(GraphicsQuality.HalfPictures(QualityTier.High, 5500));
            Assert.IsFalse(GraphicsQuality.HalfPictures(QualityTier.Medium, 0));
        }
    }
}
