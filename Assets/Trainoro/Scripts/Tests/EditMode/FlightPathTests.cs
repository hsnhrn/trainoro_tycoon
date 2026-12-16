using NUnit.Framework;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>TECH-010: the rally ball flies straight (seen from above) and keeps its speed smooth through the bounce.</summary>
    public class FlightPathTests
    {
        [Test]
        public void AcrossAt_LiesOnTheStraightLineBetweenTheBats()
        {
            // From the hitter's backhand (x −0.4, 0.3 m behind the end line) to the receiver's forehand (x +0.5, 3.1 m).
            float x = FlightPath.AcrossAt(-0.4f, -0.3f, 0.5f, 3.1f, 2.3f);
            Assert.AreEqual(-0.4f + 0.9f * (2.6f / 3.4f), x, 1e-4f);
            // Seen from above, the turn at the bounce is zero.
            var a = new Vector2(x - -0.4f, 2.3f - -0.3f); var b = new Vector2(0.5f - x, 3.1f - 2.3f);
            Assert.Less(Vector2.Angle(a, b), 0.01f);
        }

        [Test]
        public void AcrossAt_StaysOnTheTable()
        {
            float half = BallPhysics.TableWidth / 2f;
            Assert.LessOrEqual(Mathf.Abs(FlightPath.AcrossAt(0f, 0f, 3f, 3f, 2.5f)), half - FlightPath.SideMargin + 1e-5f);
            Assert.LessOrEqual(Mathf.Abs(FlightPath.AcrossAt(0f, 0f, -3f, 3f, 2.5f)), half - FlightPath.SideMargin + 1e-5f);
            // That close to the side it is an edge ball.
            Assert.AreEqual(Sfx.BallEdge, StrokeSounds.Bounce(FlightPath.AcrossAt(0f, 0f, 3f, 3f, 2.5f), 2.5f));
        }

        [Test]
        public void BounceU_KeepsTheSpeedSmoothThroughTheBounce()
        {
            foreach (var (start, before, after) in new[] { (0f, 2.6f, 0.8f), (0f, 2.0f, 1.3f), (0.2f, 1.9f, 0.7f), (0f, 2.9f, 0.5f) })
            {
                float u = FlightPath.BounceU(start, before, after);
                Assert.Greater(u, start); Assert.Less(u, 1f);
                float vBefore = before / (u - start), vAfter = after / (1f - u);
                Assert.AreEqual(FlightPath.BounceKeep, vAfter / vBefore, 0.02f, $"{start} {before} {after}");
            }
        }
    }
}
