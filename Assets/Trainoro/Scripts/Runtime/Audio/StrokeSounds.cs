using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// AUD-006: which sound a ball makes. Each stroke family has its own bat contact (a push is a soft tock, a loop
    /// brushes, a smash cracks); drives, counters, flicks and serves keep AUD-001's ball_bat. A ball landing within
    /// <see cref="EdgeBand"/> of the table's edge clips it.
    /// </summary>
    public static class StrokeSounds
    {
        /// <summary>How close to the edge (m) a landing counts as an edge ball.</summary>
        public const float EdgeBand = 0.03f;

        public static Sfx Contact(StrokeKind kind)
        {
            switch (kind)
            {
                case StrokeKind.FhPush: case StrokeKind.BhPush: return Sfx.HitPush;
                case StrokeKind.FhTopspin: case StrokeKind.BhTopspin: case StrokeKind.FhLob: return Sfx.HitLoop;
                case StrokeKind.FhSmash: return Sfx.HitSmash;
                case StrokeKind.FhBlock: case StrokeKind.BhBlock: return Sfx.HitBlock;
                case StrokeKind.FhChop: case StrokeKind.BhChop: return Sfx.HitChop;
                default: return Sfx.BallBat;
            }
        }

        /// <summary>The bounce at <paramref name="across"/> m from the table's middle line and <paramref name="along"/> m
        /// from the hitter's end line: the table, or its edge.</summary>
        public static Sfx Bounce(float across, float along)
        {
            bool edge = Mathf.Abs(across) > BallPhysics.TableWidth / 2f - EdgeBand
                        || along > BallPhysics.TableLength - EdgeBand || along < EdgeBand;
            return edge ? Sfx.BallEdge : Sfx.BallTable;
        }
    }
}
