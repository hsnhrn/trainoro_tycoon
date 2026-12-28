using UnityEngine;

namespace Trainoro
{
    public enum Stroke { Forehand, Backhand, Smash }

    /// <summary>
    /// Plain rules of a shown rally (ANIM-002): which stroke comes next, how long a rally lasts, and how the ball flies.
    /// No scene access, so it can be tested.
    /// </summary>
    public static class RallyModel
    {
        /// <summary>Bat-blade centre at contact, from the player's root (x right, y up, z forward), on Member_A: measured by
        /// ANIM-004 (technique from the Trainoro app). Each body type is measured again at runtime.</summary>
        public static Vector3 Contact(Stroke s) => s == Stroke.Backhand ? new Vector3(-0.002f, 0.875f, 0.276f)
                                                 : s == Stroke.Smash ? new Vector3(0.47f, 1.124f, 0.078f)
                                                 : new Vector3(0.48f, 0.862f, 0.331f);
        /// <summary>The pendulum serve, from the backhand corner, sideways on.</summary>
        public static readonly Vector3 ServeContact = new Vector3(-0.169f, 0.828f, 0.14f);
        public static readonly Vector3 ServeRelease = new Vector3(-0.163f, 1.026f, 0.093f); // palm + ball radius
        /// <summary>Seconds into TT_Serve: the ball leaves the palm; the bat meets it. Before: two steps to the corner.</summary>
        public const float ReleaseAt = 1.32f, ServeHitAt = 2.0f, ServeSeconds = 2.76f;
        public const float StrokeSeconds = 1.6f;
        /// <summary>The receiver leaves the ready stance this long before the server hits, so their first stroke is in time.</summary>
        public const float ReceiverLead = 0.05f;
        /// <summary>Seconds a missed ball flies on and the players wait before the next serve.</summary>
        public const float MissSeconds = 1.3f;
        public const float BounceAt = 0.72f, ServeBounceAt = 0.2f, TableY = 0.78f;

        /// <summary><paramref name="roll"/> 0–1: about half forehands, the odd smash (never in a robot drill).</summary>
        public static Stroke Next(float roll, bool smashes)
        {
            if (smashes && roll >= 0.92f) return Stroke.Smash;
            return roll < 0.52f ? Stroke.Forehand : Stroke.Backhand;
        }

        /// <summary>Hits in a rally, the serve not counted: 5–16.</summary>
        public static int Length(float roll) => 5 + Mathf.Clamp(Mathf.FloorToInt(roll * 12f), 0, 11);

        /// <summary>
        /// KI-102: hits in a match rally, the serve not counted: 1–5. Match points are short (real rallies average about 4
        /// shots), so the games of a home match fit their play time at the match table.
        /// </summary>
        public static int MatchLength(float roll) => 1 + Mathf.Clamp(Mathf.FloorToInt(roll * 5f), 0, 4);

        /// <summary>The tossed ball <paramref name="t"/> seconds after it left the palm (free fall, meets the bat on time).</summary>
        public static Vector3 Toss(Vector3 release, Vector3 hit, float t)
        {
            const float total = ServeHitAt - ReleaseAt, g = 9.81f;
            float k = Mathf.Clamp01(t / total);
            t = k * total;
            return Vector3.Lerp(release, hit, k) + Vector3.up * (0.5f * g * t * (total - t));
        }

        /// <summary>The ball at <paramref name="u"/> (0 = hit, 1 = at the other bat). <paramref name="floor"/>: height under the table.</summary>
        public static Vector3 Flight(Vector3 from, Vector3 to, float floor, float u, bool serve)
        {
            var bounce = Vector3.Lerp(from, to, BounceAt);
            bounce.y = floor + TableY;
            if (u >= BounceAt)
            {
                float k = (u - BounceAt) / (1f - BounceAt);
                return Vector3.Lerp(bounce, to, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.12f);
            }
            float start = 0f;
            float arc = from.y - floor > 1.4f ? 0.03f : to.y - floor > 1.4f ? 0.5f : 0.28f; // a smash is flat, a lob gets smashed
            if (serve)
            {
                // A serve bounces on the server's own side first.
                var own = Vector3.Lerp(from, to, ServeBounceAt);
                own.y = floor + TableY;
                if (u < ServeBounceAt) return Vector3.Lerp(from, own, u / ServeBounceAt);
                from = own; start = ServeBounceAt; arc = 0.28f;
            }
            float f = (u - start) / (BounceAt - start);
            return Vector3.Lerp(from, bounce, f) + Vector3.up * (Mathf.Sin(f * Mathf.PI) * arc);
        }

        /// <summary>A missed ball <paramref name="t"/> seconds past the player: it drops to the floor and rolls out.</summary>
        public static Vector3 Missed(Vector3 from, Vector3 direction, float floor, float t, float speed = 1.6f)
        {
            const float ballRadius = 0.035f;
            float fall = Mathf.Sqrt(2f * Mathf.Max(0.01f, from.y - floor - ballRadius) / 9.81f);
            var flat = new Vector3(direction.x, 0f, direction.z).normalized;
            float along = t < fall ? speed * t : speed * fall + 0.5f * (1f - Mathf.Exp(-2f * (t - fall)));
            var p = from + flat * along;
            p.y = t < fall ? from.y - 0.5f * 9.81f * t * t : floor + ballRadius;
            return p;
        }
    }
}
