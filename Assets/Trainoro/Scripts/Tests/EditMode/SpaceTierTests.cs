using NUnit.Framework;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>
    /// M3a space tiers. Club table 6×4 cells; zones optimal 14×8 (offset 4,2), medium 12×7 (offset 3,1),
    /// small 10×6 (offset 2,1). Table A sits at (4,5), so its zones start at x 0 / 1 / 2.
    /// </summary>
    public class SpaceTierTests
    {
        TestData _data;

        [SetUp] public void SetUp() => _data = new TestData();
        [TearDown] public void TearDown() => _data.Dispose();

        HallLayout LayoutWithA(out PlacedItem a)
        {
            var layout = new HallLayout(TestData.GridWidth, TestData.GridDepth);
            Assert.IsTrue(layout.TryPlace(_data.Table, 4, 5, 0, out a, out var e), e.ToString());
            return layout;
        }

        [Test]
        public void LoneTable_HasOptimalSpace()
        {
            LayoutWithA(out var a);
            Assert.AreEqual(SpaceTier.Optimal, a.Space);
            Assert.AreEqual(new GridRect(0, 3, 14, 8), a.Zone);
        }

        [TestCase(18, SpaceTier.Optimal)] // optimal zones touch (x 14)
        [TestCase(17, SpaceTier.Medium)]
        [TestCase(16, SpaceTier.Medium)]  // medium zones touch (x 13)
        [TestCase(15, SpaceTier.Small)]
        [TestCase(14, SpaceTier.Small)]   // small zones touch (x 12)
        [TestCase(13, SpaceTier.None)]    // too cramped: cannot be placed
        public void TwoTables_ShareTheSpaceBetweenThem(int bx, SpaceTier expected)
        {
            var layout = LayoutWithA(out var a);
            Assert.AreEqual(expected, layout.SpaceTierAt(_data.Table, bx, 5, 0), "ghost preview");
            bool placed = layout.TryPlace(_data.Table, bx, 5, 0, out var b, out var error);
            if (expected == SpaceTier.None)
            {
                Assert.IsFalse(placed);
                Assert.AreEqual(PlacementError.InPlayZone, error);
                Assert.AreEqual(SpaceTier.Optimal, a.Space);
                return;
            }
            Assert.IsTrue(placed, error.ToString());
            Assert.AreEqual(expected, b.Space);
            Assert.AreEqual(expected, a.Space, "tiers are symmetric");
        }

        [Test]
        public void Furniture_InMediumOrOptimalArea_DowngradesTable_InSmallZone_IsRejected()
        {
            var layout = LayoutWithA(out var a);
            // Bench turned upright (1×5) at x 0: inside the optimal zone (x 0..14), outside the medium one (x 1..13).
            Assert.AreEqual(1, layout.PreviewDowngrades(_data.Bench, 0, 4, 1));
            Assert.IsTrue(layout.TryPlace(_data.Bench, 0, 4, 1, out var bench, out var e), e.ToString());
            Assert.AreEqual(SpaceTier.Medium, a.Space);

            // Bench along y 10: inside the medium zone (y 4..11), outside the small one (y 4..10).
            Assert.IsTrue(layout.TryMove(bench.Id, 4, 10, 0, out e), e.ToString());
            Assert.AreEqual(SpaceTier.Small, a.Space);

            Assert.AreEqual(PlacementError.InPlayZone, layout.Check(_data.Bench, 4, 9, 0)); // inside the small zone
        }

        [Test]
        public void Removing_TheObstacle_RestoresSpace_AndRaisesSpaceChanged()
        {
            var layout = LayoutWithA(out var a);
            layout.TryPlace(_data.Bench, 0, 4, 1, out var bench, out _);
            int events = 0;
            layout.SpaceChanged += () => events++;
            Assert.IsTrue(layout.Remove(bench.Id, out _));
            Assert.AreEqual(SpaceTier.Optimal, a.Space);
            Assert.AreEqual(1, events);
        }

        [Test]
        public void SeparatorOnTheOptimalEdge_DoesNotReduceSpace()
        {
            var layout = LayoutWithA(out var a); // optimal zone y 3..11
            Assert.AreEqual(0, layout.PreviewDowngrades(_data.Barrier, 3, 11, 0));
            Assert.IsTrue(layout.TryPlace(_data.Barrier, 3, 11, 0, out _, out var e), e.ToString());
            Assert.AreEqual(SpaceTier.Optimal, a.Space);
        }

        [Test]
        public void WallAndEntrance_LimitTheZone()
        {
            var layout = new HallLayout(TestData.GridWidth, TestData.GridDepth);
            layout.Block(new GridRect(0, 0, 1, 26)); // blocked strip at x 0
            Assert.IsTrue(layout.TryPlace(_data.Table, 4, 5, 0, out var a, out var e), e.ToString());
            Assert.AreEqual(SpaceTier.Medium, a.Space); // optimal zone would start at x 0
            Assert.AreEqual(SpaceTier.Small, layout.SpaceTierAt(_data.Table, 3, 12, 0)); // optimal x -1, medium x 0 blocked
        }

        [Test]
        public void MovingATable_IgnoresItsOwnZone_AndRecomputesNeighbours()
        {
            var layout = LayoutWithA(out var a);
            layout.TryPlace(_data.Table, 14, 5, 0, out var b, out _);
            Assert.AreEqual(SpaceTier.Small, a.Space);
            Assert.AreEqual(SpaceTier.Optimal, layout.SpaceTierAt(_data.Table, 20, 5, 0, ignoreId: b.Id));
            Assert.IsTrue(layout.TryMove(b.Id, 20, 5, 0, out var e), e.ToString());
            Assert.AreEqual(SpaceTier.Optimal, a.Space);
            Assert.AreEqual(SpaceTier.Optimal, b.Space);
        }
    }
}
