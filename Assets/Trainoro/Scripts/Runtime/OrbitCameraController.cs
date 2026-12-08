using UnityEngine;
using UnityEngine.InputSystem;

namespace Trainoro
{
    /// <summary>
    /// Free-orbit camera for inspecting facilities.
    /// Mouse: right-drag orbit · middle-drag / WASD pan · scroll zoom · Q/E rotate.
    /// Touch: one finger drags the floor (pan) unless build mode owns that finger · pinch zoom · two-finger twist
    /// rotate · two fingers moved up/down tilt. <see cref="ZoomBy"/> serves on-screen zoom buttons.
    /// </summary>
    [DisallowMultipleComponent]
    public class OrbitCameraController : MonoBehaviour
    {
        [Header("Target")]
        public Vector3 focusPoint = new Vector3(0f, 0.8f, 0f);
        public Vector2 focusBoundsMin = new Vector2(-9f, -5f);
        public Vector2 focusBoundsMax = new Vector2(9f, 5f);

        [Header("Orbit")]
        public float yaw = 35f;
        public float pitch = 35f;
        public float minPitch = 8f;
        public float maxPitch = 85f;
        public float orbitSpeed = 0.25f;
        public float keyRotateSpeed = 90f;

        [Header("Zoom")]
        public float distance = 16f;
        public float minDistance = 2f;
        public float maxDistance = 28f;
        public float zoomSpeed = 0.01f;

        [Header("Pan")]
        public float panSpeed = 0.02f;
        public float keyPanSpeed = 8f;

        [Header("Touch")]
        [Tooltip("Degrees of tilt per pixel of two-finger vertical movement.")]
        public float touchTiltSpeed = 0.15f;

        [Header("Smoothing")]
        public float smoothing = 12f;

        float _yaw, _pitch, _distance;
        Vector3 _focus;
        Camera _camera;

        // touch gesture state
        bool _oneFingerPan;          // the current single-finger touch started on the world (not UI)
        bool _twoFingers;
        Vector2 _prevA, _prevB;

        void Awake()
        {
            _camera = GetComponent<Camera>();
            _yaw = yaw; _pitch = pitch; _distance = distance; _focus = focusPoint;
            Apply(1f);
        }

        /// <summary>LOC-001: moves the focus at once (another hall's site), without gliding there.</summary>
        public void JumpTo(Vector3 focus)
        {
            focusPoint = focus;
            _focus = focus;
        }

        /// <summary>Multiplies the zoom distance (&lt; 1 zooms in).</summary>
        public void ZoomBy(float factor) => distance = Mathf.Clamp(distance * factor, minDistance, maxDistance);

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            if (PointerInput.TouchMode) HandleTouch();
            else HandleMouse();
            HandleKeyboard(dt);

            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
            distance = Mathf.Clamp(distance, minDistance, maxDistance);
            focusPoint.x = Mathf.Clamp(focusPoint.x, focusBoundsMin.x, focusBoundsMax.x);
            focusPoint.z = Mathf.Clamp(focusPoint.z, focusBoundsMin.y, focusBoundsMax.y);

            Apply(1f - Mathf.Exp(-smoothing * dt));
        }

        void HandleMouse()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            if (PointerInput.IsOverUI(mouse.position.ReadValue())) return;
            Vector2 delta = mouse.delta.ReadValue();
            if (mouse.rightButton.isPressed)
            {
                yaw += delta.x * orbitSpeed;
                pitch -= delta.y * orbitSpeed;
            }
            if (mouse.middleButton.isPressed)
            {
                float scale = panSpeed * distance * 0.1f;
                Pan(new Vector2(-delta.x, -delta.y) * scale);
            }
            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f)
                distance *= 1f - scroll * zoomSpeed;
        }

        void HandleTouch()
        {
            var ts = Touchscreen.current;
            if (ts == null) return;

            // Collect up to two active fingers.
            int n = 0;
            Vector2 a = default, b = default;
            foreach (var t in ts.touches)
            {
                if (!t.isInProgress) continue;
                if (n == 0) a = t.position.ReadValue();
                else if (n == 1) b = t.position.ReadValue();
                n++;
            }

            if (n >= 2)
            {
                _oneFingerPan = false;
                if (!_twoFingers)
                {
                    _twoFingers = true;
                    _prevA = a; _prevB = b;
                    return;
                }
                float prevSpan = (_prevB - _prevA).magnitude, span = (b - a).magnitude;
                if (prevSpan > 1f && span > 1f) distance *= prevSpan / span;           // pinch

                float prevAngle = Mathf.Atan2(_prevB.y - _prevA.y, _prevB.x - _prevA.x) * Mathf.Rad2Deg;
                float angle = Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;
                yaw -= Mathf.DeltaAngle(prevAngle, angle);                               // twist

                Vector2 mid = (a + b) * 0.5f, prevMid = (_prevA + _prevB) * 0.5f;
                pitch -= (mid.y - prevMid.y) * touchTiltSpeed;                          // two-finger tilt
                _prevA = a; _prevB = b;
                return;
            }
            _twoFingers = false;

            var p = ts.primaryTouch;
            if (n == 0 || !p.press.isPressed) { _oneFingerPan = false; return; }
            if (p.press.wasPressedThisFrame)
                _oneFingerPan = !PointerInput.IsOverUI(p.position.ReadValue());
            if (!_oneFingerPan || PointerInput.ClaimedRecently) return;

            // Drag the floor: the world under the finger follows it.
            Vector2 d = p.delta.ReadValue();
            float fov = _camera != null ? _camera.fieldOfView : 60f;
            float worldPerPixel = 2f * _distance * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad) / Mathf.Max(1, Screen.height);
            float tilt = Mathf.Max(0.35f, Mathf.Sin(_pitch * Mathf.Deg2Rad));
            Pan(new Vector2(-d.x * worldPerPixel, -d.y * worldPerPixel / tilt));
        }

        void HandleKeyboard(float dt)
        {
            var kb = Keyboard.current;
            if (kb == null || UIKit.IsTyping()) return;
            Vector2 move = Vector2.zero;
            if (kb.wKey.isPressed) move.y += 1f;
            if (kb.sKey.isPressed) move.y -= 1f;
            if (kb.dKey.isPressed) move.x += 1f;
            if (kb.aKey.isPressed) move.x -= 1f;
            if (move != Vector2.zero) Pan(move.normalized * keyPanSpeed * dt);
            if (kb.qKey.isPressed) yaw += keyRotateSpeed * dt;
            if (kb.eKey.isPressed) yaw -= keyRotateSpeed * dt;
        }

        void Pan(Vector2 screenMove)
        {
            Quaternion flatRot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 right = flatRot * Vector3.right;
            Vector3 forward = flatRot * Vector3.forward;
            focusPoint += right * screenMove.x + forward * screenMove.y;
        }

        void Apply(float t)
        {
            _yaw = Mathf.LerpAngle(_yaw, yaw, t);
            _pitch = Mathf.Lerp(_pitch, pitch, t);
            _distance = Mathf.Lerp(_distance, distance, t);
            _focus = Vector3.Lerp(_focus, focusPoint, t);

            Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
            transform.SetPositionAndRotation(_focus - rot * Vector3.forward * _distance, rot);
        }
    }
}
