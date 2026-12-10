using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// CAM-002: the walk mode's maths without a Camera or NavMesh, so it can be tested. The follow camera orbits a
    /// point above the manager's head at a yaw (degrees, 0 = looking along +Z) and a pitch (positive = looking down).
    /// </summary>
    public static class ThirdPersonMath
    {
        /// <summary>
        /// World-space walk direction for a stick / WASD input (x = right, y = forward, each −1..1) seen from a camera
        /// at <paramref name="cameraYaw"/>. Flat (y = 0); its length is the input's, capped at 1.
        /// </summary>
        public static Vector3 MoveDirection(Vector2 input, float cameraYaw)
        {
            if (input.sqrMagnitude > 1f) input.Normalize();
            var rot = Quaternion.Euler(0f, cameraYaw, 0f);
            var d = rot * new Vector3(input.x, 0f, input.y);
            d.y = 0f;
            return d;
        }

        /// <summary>
        /// Walking speed for an input strength (0..1): a light push walks slowly, a full push walks at
        /// <paramref name="walkSpeed"/>, and running goes up to <paramref name="runSpeed"/>. Below the dead zone: 0.
        /// </summary>
        public static float Speed(float strength, bool run, float walkSpeed, float runSpeed, float deadZone = 0.12f)
        {
            strength = Mathf.Clamp01(strength);
            if (strength < deadZone) return 0f;
            float t = (strength - deadZone) / (1f - deadZone);
            return Mathf.Lerp(0.35f * walkSpeed, run ? runSpeed : walkSpeed, t);
        }

        /// <summary>The point the camera looks at: above the manager, moved sideways for an over-the-shoulder view.</summary>
        public static Vector3 Pivot(Vector3 feet, float yaw, float height, float shoulder)
        {
            var right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            return feet + Vector3.up * height + right * shoulder;
        }

        /// <summary>The camera's pose: <paramref name="distance"/> behind the pivot, looking at it.</summary>
        public static CameraRigMath.Pose Follow(Vector3 pivot, float yaw, float pitch, float distance) =>
            CameraRigMath.OrbitPose(pivot, yaw, pitch, distance);

        /// <summary>
        /// How far the camera may stay from the pivot when something is in the way at <paramref name="hitDistance"/>
        /// (null = nothing in the way): just in front of the hit, never closer than <paramref name="minDistance"/>.
        /// </summary>
        public static float Unblocked(float wanted, float? hitDistance, float margin, float minDistance)
        {
            if (!hitDistance.HasValue || hitDistance.Value >= wanted) return wanted;
            return Mathf.Clamp(hitDistance.Value - margin, minDistance, wanted);
        }

        public static float ClampPitch(float pitch, float min, float max) => Mathf.Clamp(pitch, min, max);

        /// <summary>
        /// Turns <paramref name="current"/> (degrees) towards <paramref name="target"/> the short way round, at most
        /// <paramref name="maxDegrees"/>.
        /// </summary>
        public static float TurnTowards(float current, float target, float maxDegrees) =>
            current + Mathf.Clamp(Mathf.DeltaAngle(current, target), -maxDegrees, maxDegrees);

        /// <summary>Heading (yaw, degrees) of a flat direction; 0 = +Z.</summary>
        public static float Heading(Vector3 direction) => Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;

        /// <summary>
        /// Virtual stick: the input for a thumb at <paramref name="thumb"/> on a stick centred at
        /// <paramref name="centre"/> with this <paramref name="radius"/> (pixels). Length capped at 1.
        /// </summary>
        public static Vector2 Stick(Vector2 centre, Vector2 thumb, float radius)
        {
            if (radius <= 0f) return Vector2.zero;
            var v = (thumb - centre) / radius;
            return v.sqrMagnitude > 1f ? v.normalized : v;
        }
    }
}
