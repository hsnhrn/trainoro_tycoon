using NUnit.Framework;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>CAM-002: the walk mode's maths (direction from the camera, speeds, follow camera, stick).</summary>
    public class ThirdPersonMathTests
    {
        [Test]
        public void Forward_WalksWhereTheCameraLooks()
        {
            foreach (float yaw in new[] { 0f, 35f, 90f, 200f, -60f })
            {
                var d = ThirdPersonMath.MoveDirection(Vector2.up, yaw);
                var look = Quaternion.Euler(30f, yaw, 0f) * Vector3.forward;
                look.y = 0f;
                Assert.Less((d - look.normalized).magnitude, 1e-4f, $"yaw {yaw}");
                Assert.AreEqual(0f, d.y, 1e-6f);
            }
            // Right is the camera's right.
            var r = ThirdPersonMath.MoveDirection(Vector2.right, 90f);
            Assert.Less((r - Vector3.back).magnitude, 1e-4f);
        }

        [Test]
        public void Diagonal_IsNoFasterThanStraight()
        {
            var d = ThirdPersonMath.MoveDirection(new Vector2(1f, 1f), 10f);
            Assert.AreEqual(1f, d.magnitude, 1e-4f);
            var half = ThirdPersonMath.MoveDirection(new Vector2(0f, 0.5f), 10f);
            Assert.AreEqual(0.5f, half.magnitude, 1e-4f, "a light push keeps its strength");
        }

        [Test]
        public void Speed_DeadZoneWalkAndRun()
        {
            Assert.AreEqual(0f, ThirdPersonMath.Speed(0.05f, false, 1.4f, 2.6f));
            Assert.AreEqual(1.4f, ThirdPersonMath.Speed(1f, false, 1.4f, 2.6f), 1e-4f);
            Assert.AreEqual(2.6f, ThirdPersonMath.Speed(1f, true, 1.4f, 2.6f), 1e-4f);
            float slow = ThirdPersonMath.Speed(0.4f, false, 1.4f, 2.6f);
            Assert.Greater(slow, 0f);
            Assert.Less(slow, 1.4f);
            Assert.Less(ThirdPersonMath.Speed(0.4f, false, 1.4f, 2.6f), ThirdPersonMath.Speed(0.8f, false, 1.4f, 2.6f));
        }

        [Test]
        public void Follow_SitsBehindAndAboveLookingAtThePivot()
        {
            var feet = new Vector3(3f, 0f, -2f);
            foreach (float yaw in new[] { 0f, 120f, 270f })
            {
                var pivot = ThirdPersonMath.Pivot(feet, yaw, 1.6f, 0f);
                var pose = ThirdPersonMath.Follow(pivot, yaw, 20f, 3.5f);
                Assert.AreEqual(3.5f, (pose.position - pivot).magnitude, 1e-4f);
                Assert.Greater(pose.position.y, pivot.y, "looking down: the camera is higher");
                var fwd = pose.rotation * Vector3.forward;
                Assert.Less(Vector3.Angle(fwd, pivot - pose.position), 0.01f, "looks at the pivot");
                var flatBack = Quaternion.Euler(0f, yaw, 0f) * Vector3.back;
                var flatCam = pose.position - pivot; flatCam.y = 0f;
                Assert.Less(Vector3.Angle(flatBack, flatCam), 0.01f, "behind, seen along the yaw");
            }
        }

        [Test]
        public void Pivot_ShoulderOffsetGoesToTheCameraRight()
        {
            var p = ThirdPersonMath.Pivot(Vector3.zero, 90f, 1.6f, 0.4f);
            Assert.Less((p - new Vector3(0f, 1.6f, -0.4f)).magnitude, 1e-4f);
        }

        [Test]
        public void Unblocked_PullsInFrontOfAWall()
        {
            Assert.AreEqual(3.5f, ThirdPersonMath.Unblocked(3.5f, null, 0.2f, 0.6f));
            Assert.AreEqual(3.5f, ThirdPersonMath.Unblocked(3.5f, 5f, 0.2f, 0.6f));
            Assert.AreEqual(1.8f, ThirdPersonMath.Unblocked(3.5f, 2f, 0.2f, 0.6f), 1e-5f);
            Assert.AreEqual(0.6f, ThirdPersonMath.Unblocked(3.5f, 0.3f, 0.2f, 0.6f), 1e-5f, "never closer than the minimum");
        }

        [Test]
        public void Pitch_IsClamped()
        {
            Assert.AreEqual(60f, ThirdPersonMath.ClampPitch(85f, -20f, 60f));
            Assert.AreEqual(-20f, ThirdPersonMath.ClampPitch(-50f, -20f, 60f));
            Assert.AreEqual(15f, ThirdPersonMath.ClampPitch(15f, -20f, 60f));
        }

        [Test]
        public void Turn_GoesTheShortWayRound()
        {
            Assert.AreEqual(380f, ThirdPersonMath.TurnTowards(350f, 20f, 90f), 1e-4f);
            Assert.AreEqual(340f, ThirdPersonMath.TurnTowards(350f, 200f, 10f), 1e-4f);
            Assert.AreEqual(90f, ThirdPersonMath.Heading(Vector3.right), 1e-4f);
            Assert.AreEqual(0f, ThirdPersonMath.Heading(Vector3.forward), 1e-4f);
        }

        [Test]
        public void Stick_IsCappedAtTheRim()
        {
            var c = new Vector2(100f, 100f);
            Assert.AreEqual(Vector2.zero, ThirdPersonMath.Stick(c, c, 80f));
            Assert.Less((ThirdPersonMath.Stick(c, new Vector2(140f, 100f), 80f) - new Vector2(0.5f, 0f)).magnitude, 1e-5f);
            Assert.AreEqual(1f, ThirdPersonMath.Stick(c, new Vector2(400f, 400f), 80f).magnitude, 1e-5f);
        }
    }
}
