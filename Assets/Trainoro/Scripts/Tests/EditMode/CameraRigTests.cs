using NUnit.Framework;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>CAM-001: the camera's maths (grab the floor, zoom about a point, tilt that follows zoom, glide).</summary>
    public class CameraRigTests
    {
        const float Fov = 28f, Aspect = 16f / 9f, Reach = 80f;
        static readonly Vector3 Focus = new Vector3(2f, 0.8f, -1f);

        static Vector3 Under(Vector3 focus, float yaw, float pitch, float dist, Vector2 vp) =>
            CameraRigMath.GroundUnder(focus, yaw, pitch, dist, Fov, Aspect, vp, Reach);

        [Test]
        public void ScreenCentre_LooksAtTheFocus()
        {
            foreach (float yaw in new[] { 0f, 35f, 200f })
                foreach (float pitch in new[] { 15f, 40f, 80f })
                {
                    var p = Under(Focus, yaw, pitch, 20f, new Vector2(0.5f, 0.5f));
                    Assert.Less((p - Focus).magnitude, 1e-3f, $"yaw {yaw} pitch {pitch}");
                }
        }

        [Test]
        public void Grab_PutsTheGrabbedFloorUnderTheFinger()
        {
            foreach (float yaw in new[] { 0f, 35f, 140f, 300f })
                foreach (float pitch in new[] { 15f, 38f, 70f })
                    foreach (float dist in new[] { 3f, 16f, 30f })
                    {
                        var press = new Vector2(0.3f, 0.4f);
                        var grabbed = Under(Focus, yaw, pitch, dist, press);
                        var now = new Vector2(0.65f, 0.7f);
                        var f = CameraRigMath.Grab(Focus, yaw, pitch, dist, Fov, Aspect, grabbed, now, Reach);
                        Assert.AreEqual(Focus.y, f.y, 1e-5f, "panning keeps the focus height");
                        var after = Under(f, yaw, pitch, dist, now);
                        Assert.Less((after - grabbed).magnitude, 1e-3f, $"yaw {yaw} pitch {pitch} dist {dist}");
                    }
        }

        [Test]
        public void ZoomAbout_KeepsTheFloorUnderTheCursor()
        {
            var cursor = new Vector2(0.8f, 0.3f);
            foreach (var (from, to) in new[] { (20f, 8f), (8f, 25f), (3f, 2f) })
            {
                float p0 = CameraRigMath.AutoPitch(from, 2f, 32f, 18f, 50f, 0f, 8f, 85f);
                float p1 = CameraRigMath.AutoPitch(to, 2f, 32f, 18f, 50f, 0f, 8f, 85f);
                var before = Under(Focus, 35f, p0, from, cursor);
                var f = CameraRigMath.ZoomAbout(Focus, 35f, p0, from, p1, to, Fov, Aspect, cursor, Reach);
                var after = Under(f, 35f, p1, to, cursor);
                Assert.Less((after - before).magnitude, 1e-3f, $"{from} → {to}");
            }
        }

        [Test]
        public void ZoomAbout_TheCentre_KeepsTheFocus()
        {
            var f = CameraRigMath.ZoomAbout(Focus, 35f, 40f, 20f, 30f, 10f, Fov, Aspect, new Vector2(0.5f, 0.5f), Reach);
            Assert.Less((f - Focus).magnitude, 1e-3f);
        }

        [Test]
        public void AutoPitch_LooksDownFarAway_AndAcrossCloseIn()
        {
            float prev = -1f;
            for (float d = 2f; d <= 32f; d += 1f)
            {
                float p = CameraRigMath.AutoPitch(d, 2f, 32f, 18f, 50f, 0f, 8f, 85f);
                Assert.GreaterOrEqual(p, prev, "tilt grows with distance");
                prev = p;
            }
            Assert.AreEqual(18f, CameraRigMath.AutoPitch(2f, 2f, 32f, 18f, 50f, 0f, 8f, 85f), 1e-4f);
            Assert.AreEqual(50f, CameraRigMath.AutoPitch(32f, 2f, 32f, 18f, 50f, 0f, 8f, 85f), 1e-4f);
            Assert.AreEqual(8f, CameraRigMath.AutoPitch(2f, 2f, 32f, 18f, 50f, -30f, 8f, 85f), 1e-4f, "kept above the minimum");
            Assert.AreEqual(85f, CameraRigMath.AutoPitch(32f, 2f, 32f, 18f, 50f, 60f, 8f, 85f), 1e-4f, "kept below the maximum");
        }

        [Test]
        public void OffsetFor_GivesBackTheStartTilt()
        {
            float off = CameraRigMath.OffsetFor(38f, 20f, 2f, 32f, 18f, 50f);
            Assert.AreEqual(38f, CameraRigMath.AutoPitch(20f, 2f, 32f, 18f, 50f, off, 8f, 85f), 1e-4f);
        }

        [Test]
        public void GroundPoint_NearTheHorizon_IsCutOffAtTheReach()
        {
            var ray = new Ray(new Vector3(0f, 10f, 0f), new Vector3(1f, 0.05f, 0f)); // looking slightly up
            var p = CameraRigMath.GroundPoint(ray, 0.8f, Reach);
            Assert.AreEqual(0.8f, p.y, 1e-5f);
            Assert.AreEqual(Reach, new Vector2(p.x, p.z).magnitude, 1e-3f);
        }

        [Test]
        public void Decay_SlowsDownAndNeverReverses()
        {
            var v = new Vector3(6f, 0f, -3f);
            for (int i = 0; i < 120; i++)
            {
                var next = CameraRigMath.Decay(v, 4f, 1f / 60f);
                Assert.LessOrEqual(next.magnitude, v.magnitude);
                Assert.GreaterOrEqual(Vector3.Dot(next, v), 0f);
                v = next;
            }
            Assert.Less(v.magnitude, 0.2f, "about stopped after 2 s");
        }
    }
}
