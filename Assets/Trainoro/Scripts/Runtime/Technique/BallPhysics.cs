using System;

namespace Trainoro
{
    /// <summary>
    /// TECH-001: the table tennis ball of the user's Trainoro app (kill_time_skill_check_animation.dart,
    /// BallPhysicsState), ported 1:1. Gravity, drag, the Magnus force, table restitution and the spin / friction bounce
    /// law: a backspin serve checks short, topspin kicks forward and low, sidespin swerves.
    /// Table frame, metres: +x right of the centre line (seen from the far end), +y from the far end line (y = 0)
    /// to the near one (y = 2.74), +z above the playing surface. Spin in rad/s; wx &lt; 0 is topspin travelling +y.
    /// Plain C#, no scene access.
    /// </summary>
    public struct BallPhysics
    {
        public const float TableLength = 2.74f, TableWidth = 1.525f, NetHeight = 0.1525f, BallRadius = 0.02f;
        public const float Gravity = 9.81f, Drag = 0.126f, Magnus = 3.4e-3f, Restitution = 0.80f;
        public const float GripFactor = 0.85f, SlideFriction = 0.25f, SideBounceKick = 0.05f, SpinAirDecay = 0.40f;
        public const float MaxStep = 1f / 480f;

        public float x, y, z, vx, vy, vz, wx, wy, wz;
        public float elapsed;
        public int bounces;
        public bool netHit, bouncedThisStep, hitNetThisStep;
        /// <summary>False: the table is an endless plane and the net is ignored (only for the launch solver).</summary>
        public bool unbounded;
        /// <summary>Where the last bounce was (table frame).</summary>
        public float lastBounceX, lastBounceY;

        public float Speed => (float)Math.Sqrt(vx * vx + vy * vy + vz * vz);

        bool OverTable => y >= -0.02f && y <= TableLength + 0.02f && Math.Abs(x) <= TableWidth / 2f + 0.02f;

        /// <summary>Advances <paramref name="dt"/> seconds in steps of at most <see cref="MaxStep"/>.</summary>
        public void Advance(float dt)
        {
            bool bounced = false, net = false;
            while (dt > 1e-6f)
            {
                float h = dt < MaxStep ? dt : MaxStep;
                Step(h);
                bounced |= bouncedThisStep; net |= hitNetThisStep;
                dt -= h;
            }
            bouncedThisStep = bounced; hitNetThisStep = net;
        }

        /// <summary>One integration step (call with ≤ <see cref="MaxStep"/>; the tests are per step, not swept).</summary>
        public void Step(float dt)
        {
            bouncedThisStep = false; hitNetThisStep = false;
            elapsed += dt;
            float sd = (float)Math.Exp(-SpinAirDecay * dt);
            wx *= sd; wy *= sd; wz *= sd;
            float v = Speed;
            float ax = -Drag * v * vx + Magnus * (wy * vz - wz * vy);
            float ay = -Drag * v * vy + Magnus * (wz * vx - wx * vz);
            float az = -Drag * v * vz - Gravity + Magnus * (wx * vy - wy * vx);
            vx += ax * dt; vy += ay * dt; vz += az * dt;
            float prevY = y;
            x += vx * dt; y += vy * dt; z += vz * dt;
            if (!unbounded) HitNet(prevY);
            Bounce();
        }

        void HitNet(float prevY)
        {
            if (netHit) return;
            const float netY = TableLength / 2f;
            if ((prevY - netY) * (y - netY) >= 0f) return;
            if (z - BallRadius > NetHeight) return;
            if (Math.Abs(x) > TableWidth / 2f + 0.08f) return;
            netHit = true; hitNetThisStep = true;
            // A ball that catches the cord drops back on the side it came from.
            float incoming = vy;
            y = netY - (incoming > 0f ? 1f : -1f) * BallRadius * 1.5f;
            vy = -incoming * 0.12f; vx *= 0.35f; vz = Math.Abs(vz) * 0.25f;
            wx *= 0.25f; wy *= 0.25f; wz *= 0.25f;
        }

        void Bounce()
        {
            if (z > BallRadius || vz >= 0f) return;
            if (!unbounded && !OverTable) return; // off the edge: it keeps falling
            float down = -vz;
            z = BallRadius;
            vz = down * Restitution;
            float ux = vx - BallRadius * wy, uy = vy + BallRadius * wx;
            float ut = (float)Math.Sqrt(ux * ux + uy * uy);
            if (ut > 1e-9f)
            {
                float noSlip = GripFactor * 0.4f * ut, slipCap = SlideFriction * (1f + Restitution) * down;
                float scale = Math.Min(noSlip, slipCap) / ut;
                vx -= scale * ux; vy -= scale * uy;
                float s = 3f / (2f * BallRadius) * scale; // the same impulse spins the ball
                wx -= s * uy; wy += s * ux;
            }
            wz *= 0.9f;
            vx -= SideBounceKick * wz * BallRadius * (vy < 0f ? -1f : 1f);
            bounces++; bouncedThisStep = true;
            lastBounceX = x; lastBounceY = y;
        }

        /// <summary>
        /// A launch from (x, y, z) that first lands at along-table <paramref name="toY"/>, peaking <paramref name="apex"/>
        /// above the table (or struck with <paramref name="vzStart"/> when given). Spin in rev/s relative to the direction
        /// of travel (the app's SkillCheckShot.aimed): topspin &gt; 0, backspin &lt; 0; sidespin curves the flight.
        /// Only the along-table speed is corrected, so sidespin really moves the landing.
        /// </summary>
        public static BallPhysics Aimed(float x, float y, float z, float toY, float apex, float lateral = 0f,
                                        float topspin = 0f, float sidespin = 0f, float corkscrew = 0f, float? vzStart = null)
        {
            float dyTarget = toY - y, dir = dyTarget < 0f ? -1f : 1f;
            const float tau = 2f * (float)Math.PI;
            float wx = -tau * topspin * dir, wy = tau * corkscrew * dir, wz = tau * sidespin * dir;
            float top = Math.Max(apex, z);
            float vz0 = vzStart ?? (float)Math.Sqrt(2f * Gravity * Math.Max(top - z, 0f));
            float tUp = Math.Max(vz0, 0f) / Gravity, peak = vz0 >= 0f ? top : z;
            float tDown = (float)Math.Sqrt(2f * Math.Max(peak - BallRadius, 0.001f) / Gravity);
            float vy0 = dyTarget / Math.Max(tUp + tDown, 0.05f);
            for (int i = 0; i < 4; i++)
            {
                float dy = FirstLandingDy(x, y, z, lateral, vy0, vz0, wx, wy, wz);
                if (Math.Abs(dy - dyTarget) < 1e-3f || Math.Abs(dy) < 1e-4f) break;
                vy0 *= dyTarget / dy;
            }
            return new BallPhysics { x = x, y = y, z = z, vx = lateral, vy = vy0, vz = vz0, wx = wx, wy = wy, wz = wz };
        }

        static float FirstLandingDy(float x, float y, float z, float vx, float vy, float vz, float wx, float wy, float wz)
        {
            var s = new BallPhysics { x = x, y = y, z = z, vx = vx, vy = vy, vz = vz, wx = wx, wy = wy, wz = wz, unbounded = true };
            while (s.elapsed < 6f)
            {
                s.Step(MaxStep * 2f);
                if (s.bouncedThisStep) return s.y - y;
            }
            return s.y - y;
        }

        /// <summary>Runs a copy until it has bounced <paramref name="count"/> times (or 4 s): where it was then.</summary>
        public static (float x, float y, float t, bool net) Landing(BallPhysics b, int count)
        {
            while (b.elapsed < 4f && b.bounces < count && b.z > -1f) b.Step(MaxStep);
            return (b.x, b.y, b.elapsed, b.netHit);
        }
    }
}
