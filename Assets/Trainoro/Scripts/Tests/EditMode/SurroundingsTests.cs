using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>SITE-001: façade cutaway rules and the car-park bays (decoration logic).</summary>
    public class SurroundingsTests
    {
        static readonly Rect Hall = Rect.MinMaxRect(-11.5f, -7.5f, 11.5f, 7.5f);

        /// <summary>The four hall walls (outer normal, centre) as built.</summary>
        static readonly (Vector3 n, Vector3 c)[] Walls =
        {
            (Vector3.forward, new Vector3(0, 3, 7.35f)), (Vector3.back, new Vector3(0, 3, -7.35f)),
            (Vector3.right, new Vector3(11.35f, 3, 0)), (Vector3.left, new Vector3(-11.35f, 3, 0)),
        };

        [Test]
        public void OpenWing_CutsExactlyTheWallsFacingTheCamera_ForEveryYaw()
        {
            var focus = new Vector3(0, 0.8f, 0);
            for (int i = 0; i < 8; i++)
            {
                float yaw = i * 45f + 10f;
                var cam = focus + Quaternion.Euler(35f, yaw, 0f) * Vector3.back * 20f;
                Assert.IsTrue(FacadeCutawayModel.Open(Hall, focus));
                int stubs = 0;
                foreach (var (n, c) in Walls)
                {
                    bool faces = FacadeCutawayModel.Faces(n, c, cam);
                    FacadeCutawayModel.PanelState(faces, open: true, out bool stub, out bool cap);
                    Assert.AreEqual(faces, stub, "near walls become stubs, far walls are left to the inner faces");
                    Assert.AreNotEqual(stub, cap, "a far wall shows its cap; a near wall's cap would float over the stub");
                    if (stub) stubs++;
                    // A near wall is one the camera is in front of.
                    Assert.AreEqual(Vector3.Dot(n, cam - c) > 0f, stub);
                }
                Assert.That(stubs, Is.InRange(1, 2), $"yaw {yaw}: one or two near walls");
            }
        }

        [Test]
        public void ClosedWing_ShowsNoStubsOrCaps()
        {
            var focus = new Vector3(-30f, 0.8f, 0f); // looking at the car park
            Assert.IsFalse(FacadeCutawayModel.Open(Hall, focus));
            var cam = focus + new Vector3(10f, 15f, -10f);
            foreach (var (n, c) in Walls)
            {
                FacadeCutawayModel.PanelState(FacadeCutawayModel.Faces(n, c, cam), open: false, out bool stub, out bool cap);
                Assert.IsFalse(stub, "the closed wing's combined full walls show instead");
                Assert.IsFalse(cap);
            }
        }

        [Test]
        public void CarPark_NeverGivesATakenBay_AndFillsUp()
        {
            var park = new CarParkModel(5, new[] { 1, 3 });
            Assert.AreEqual(3, park.Free);
            var got = new HashSet<int>();
            for (int i = 0; i < 3; i++)
            {
                int bay = park.Reserve(i * 7 + 2);
                Assert.That(bay, Is.Not.EqualTo(1).And.Not.EqualTo(3));
                Assert.IsTrue(got.Add(bay), "each bay once");
            }
            Assert.AreEqual(-1, park.Reserve(0), "full");
            CollectionAssert.AreEquivalent(new[] { 0, 2, 4 }, got);
            park.Release(2);
            Assert.AreEqual(1, park.Free);
            Assert.AreNotEqual(-1, park.Reserve(-5), "negative picks wrap");
        }

        [Test]
        public void MovingCars_FollowTheQualityTier()
        {
            Assert.AreEqual(2, CarParkModel.MovingCars(QualityTier.High));
            Assert.AreEqual(1, CarParkModel.MovingCars(QualityTier.Medium));
            Assert.AreEqual(0, CarParkModel.MovingCars(QualityTier.Low));
        }
    }
}
