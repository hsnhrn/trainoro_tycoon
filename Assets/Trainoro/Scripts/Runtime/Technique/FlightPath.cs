using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// TECH-010: a rally ball's path as a real ball flies it. Seen from above it goes in a straight line from the bat to
    /// the other bat: the bounce lies on that line (a bounce doesn't turn a ball). It loses a little speed at the bounce
    /// but never jumps. Distances in the hitter's table frame (x across from the middle line, y along from their end line).
    /// </summary>
    public static class FlightPath
    {
        /// <summary>Share of its speed along the table the ball keeps through the bounce.</summary>
        public const float BounceKeep = 0.85f;
        /// <summary>A bounce stays on the table: at most the ball's radius from its side (that close, it clips the edge).</summary>
        public const float SideMargin = BallPhysics.BallRadius;

        /// <summary>Across position at <paramref name="y"/> on the straight line from (x0, y0) to (x1, y1), kept on the table.</summary>
        public static float AcrossAt(float x0, float y0, float x1, float y1, float y)
        {
            float k = Mathf.Abs(y1 - y0) > 1e-3f ? (y - y0) / (y1 - y0) : 0.5f;
            float half = BallPhysics.TableWidth / 2f - SideMargin;
            return Mathf.Clamp(Mathf.Lerp(x0, x1, k), -half, half);
        }

        /// <summary>The flight time (0–1, from <paramref name="start"/>) of the bounce, so the ball keeps
        /// <see cref="BounceKeep"/> of its speed: <paramref name="before"/> and <paramref name="after"/> are the distances
        /// (m, seen from above) from the hit to the bounce and from the bounce to the next bat.</summary>
        public static float BounceU(float start, float before, float after)
        {
            float a = BounceKeep * Mathf.Max(before, 1e-3f), b = Mathf.Max(after, 1e-3f);
            float span = 1f - start;
            return Mathf.Clamp((a + b * start) / (a + b), start + 0.35f * span, start + 0.9f * span);
        }
    }
}
