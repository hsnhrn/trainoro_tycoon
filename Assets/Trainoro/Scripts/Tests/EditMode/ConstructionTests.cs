using NUnit.Framework;

namespace Trainoro.Tests
{
    public class ConstructionTests
    {
        [Test]
        public void WallsRise_AsTheDaysCountDown()
        {
            float last = 0f;
            for (int days = 6; days >= 1; days--)
            {
                float h = ConstructionSite.WallHeight(days);
                Assert.GreaterOrEqual(h, last);
                last = h;
            }
            Assert.Greater(last, ConstructionSite.WallHeight(6));
        }

        [Test]
        public void PlacePop_StartsSmall_EndsAtFullSize()
        {
            Assert.AreEqual(0.6f, PlacePop.Scale(0f), 1e-4f);
            Assert.AreEqual(1f, PlacePop.Scale(1f), 1e-4f);
            for (float t = 0f; t <= 1f; t += 0.05f) Assert.That(PlacePop.Scale(t), Is.InRange(0.59f, 1.12f));
        }
    }
}
