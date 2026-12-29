using NUnit.Framework;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>TECH-010: the rally ball flies straight (seen from above) and keeps its speed smooth through the bounce.</summary>
    public class FlightPathTests
    {
        // PLAY-002: the balls of your own game.
        static float TurnAtBounce(BallLine l)
        {
            var into = l.Before(1f) - l.Before(0.999f);
            var on = new Vector2(l.After(l.land.y + 0.5f) - l.land.x, 0.5f);
            return Vector2.Angle(into, on);
        }

        [Test]
        public void YourGame_NoBallTurnsAtTheBounce()
        {
            foreach (float x0 in new[] { -0.6f, 0f, 0.5f })
                foreach (float x1 in new[] { -0.55f, 0.1f, 0.55f })
                {
                    float y0 = -0.3f, y1 = 3.1f, y = 2.08f;
                    var from = new Vector2(x0, y0);
                    var straight = new BallLine(from, new Vector2(FlightPath.AcrossAt(x0, y0, x1, y1, y), y), new Vector2(x1, y1));
                    Assert.Less(TurnAtBounce(straight), 0.5f);
                    Assert.AreEqual(x1, straight.After(y1), 1e-3f);
                    float mid = FlightPath.AcrossAt(x0, y0, x1, y1, 1f);
                    float k = Mathf.InverseLerp(y0, y, 1f);
                    Assert.AreEqual(mid, straight.Before(k).x, 0.01f, "straight all the way");
                    // A trick ball seems to go to the other side: it curves in the air, not at the bounce.
                    float land = FlightPath.TrickLand(x0, y0, x1, x1 - Mathf.Sign(x1) * 0.55f, y1, y);
                    var trick = new BallLine(from, new Vector2(land, y), new Vector2(x1, y1));
                    Assert.Less(TurnAtBounce(trick), 0.5f);
                    Assert.AreEqual(x1, trick.After(y1), 1e-3f);
                    Assert.LessOrEqual(Mathf.Abs(land), BallPhysics.TableWidth / 2f);
                }
        }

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
