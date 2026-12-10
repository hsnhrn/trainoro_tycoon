using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// CAM-001: the camera's maths without a Camera, so it can be tested. An orbit pose is a focus point, a yaw, a pitch
    /// and a distance; screen points are given as viewport coordinates (0..1, origin bottom-left).
    /// </summary>
    public static class CameraRigMath
    {
        public struct Pose
        {
            public Vector3 position;
            public Quaternion rotation;
        }

        public static Pose OrbitPose(Vector3 focus, float yaw, float pitch, float distance)
        {
            var rot = Quaternion.Euler(pitch, yaw, 0f);
            return new Pose { position = focus - rot * Vector3.forward * distance, rotation = rot };
        }

        /// <summary>The ray through a viewport point for a perspective camera (vertical field of view in degrees).</summary>
        public static Ray ViewRay(Pose pose, float fovDeg, float aspect, Vector2 viewport)
        {
            float h = Mathf.Tan(fovDeg * 0.5f * Mathf.Deg2Rad);
            var local = new Vector3((viewport.x * 2f - 1f) * h * aspect, (viewport.y * 2f - 1f) * h, 1f);
            return new Ray(pose.position, (pose.rotation * local).normalized);
        }

        /// <summary>
        /// Where a ray meets the horizontal plane at <paramref name="planeY"/>. A ray that looks up or almost along the
        /// plane is cut off at <paramref name="maxDistance"/> (measured flat), so panning near the horizon stays sane.
        /// </summary>
        public static Vector3 GroundPoint(Ray ray, float planeY, float maxDistance)
        {
            Vector3 d = ray.direction;
            float dy = d.y;
            Vector3 flat = new Vector3(d.x, 0f, d.z);
            float flatLen = flat.magnitude;
            if (dy < -1e-4f)
            {
                float t = (planeY - ray.origin.y) / dy;
                if (t >= 0f && t * flatLen <= maxDistance) return ray.origin + d * t;
            }
            Vector3 dir = flatLen > 1e-5f ? flat / flatLen : Vector3.forward;
            var p = ray.origin + dir * maxDistance;
            p.y = planeY;
            return p;
        }

        public static Vector3 GroundUnder(Vector3 focus, float yaw, float pitch, float distance, float fovDeg, float aspect,
            Vector2 viewport, float maxDistance)
        {
            var pose = OrbitPose(focus, yaw, pitch, distance);
            return GroundPoint(ViewRay(pose, fovDeg, aspect, viewport), focus.y, maxDistance);
        }

        /// <summary>
        /// The focus that puts <paramref name="grabbed"/> (on the focus plane) under <paramref name="viewport"/>: the floor
        /// follows the finger. Panning moves the whole rig, so the offset is exact for a flat floor.
        /// </summary>
        public static Vector3 Grab(Vector3 focus, float yaw, float pitch, float distance, float fovDeg, float aspect,
            Vector3 grabbed, Vector2 viewport, float maxDistance)
        {
            var now = GroundUnder(focus, yaw, pitch, distance, fovDeg, aspect, viewport, maxDistance);
            var move = grabbed - now;
            move.y = 0f;
            return focus + move;
        }

        /// <summary>
        /// The focus after zooming to <paramref name="newDistance"/> (and <paramref name="newPitch"/>) such that the floor point
        /// under <paramref name="viewport"/> stays under it: zoom towards the cursor / the pinch.
        /// </summary>
        public static Vector3 ZoomAbout(Vector3 focus, float yaw, float pitch, float distance, float newPitch, float newDistance,
            float fovDeg, float aspect, Vector2 viewport, float maxDistance)
        {
            var before = GroundUnder(focus, yaw, pitch, distance, fovDeg, aspect, viewport, maxDistance);
            return Grab(focus, yaw, newPitch, newDistance, fovDeg, aspect, before, viewport, maxDistance);
        }

        /// <summary>
        /// Tilt that follows zoom: <paramref name="farPitch"/> at the farthest zoom (looking down), <paramref name="nearPitch"/>
        /// close in (looking across), plus the player's own offset, kept within <paramref name="minPitch"/>..<paramref name="maxPitch"/>.
        /// </summary>
        public static float AutoPitch(float distance, float minDistance, float maxDistance, float nearPitch, float farPitch,
            float offset, float minPitch, float maxPitch)
        {
            float t = maxDistance > minDistance ? Mathf.Clamp01((distance - minDistance) / (maxDistance - minDistance)) : 1f;
            t = Mathf.Sqrt(t); // most of the change happens close in
            return Mathf.Clamp(Mathf.Lerp(nearPitch, farPitch, t) + offset, minPitch, maxPitch);
        }

        /// <summary>The offset that gives <paramref name="pitch"/> at <paramref name="distance"/> (seeds the scene's stored tilt).</summary>
        public static float OffsetFor(float pitch, float distance, float minDistance, float maxDistance, float nearPitch, float farPitch)
            => pitch - AutoPitch(distance, minDistance, maxDistance, nearPitch, farPitch, 0f, -90f, 90f);

        /// <summary>Glide velocity after <paramref name="dt"/> seconds of exponential slowing; it never reverses.</summary>
        public static Vector3 Decay(Vector3 velocity, float damping, float dt)
            => velocity * Mathf.Exp(-Mathf.Max(0f, damping) * Mathf.Max(0f, dt));
    }
}
