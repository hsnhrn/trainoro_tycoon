using UnityEngine;
using UnityEngine.InputSystem;

namespace Trainoro
{
    /// <summary>
    /// Free-orbit camera for inspecting facilities.
    /// Right-drag: orbit. Middle-drag / WASD: pan. Scroll: zoom. Q/E: rotate.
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

        [Header("Smoothing")]
        public float smoothing = 12f;

        float _yaw, _pitch, _distance;
        Vector3 _focus;

        void Awake()
        {
            _yaw = yaw; _pitch = pitch; _distance = distance; _focus = focusPoint;
            Apply(1f);
        }

        void LateUpdate()
        {
            var mouse = Mouse.current;
            var kb = Keyboard.current;
            float dt = Time.unscaledDeltaTime;

            bool overUI = UnityEngine.EventSystems.EventSystem.current != null &&
                          UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();
            if (mouse != null && !overUI)
            {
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

            if (kb != null)
            {
                Vector2 move = Vector2.zero;
                if (kb.wKey.isPressed) move.y += 1f;
                if (kb.sKey.isPressed) move.y -= 1f;
                if (kb.dKey.isPressed) move.x += 1f;
                if (kb.aKey.isPressed) move.x -= 1f;
                if (move != Vector2.zero) Pan(move.normalized * keyPanSpeed * dt);
                if (kb.qKey.isPressed) yaw += keyRotateSpeed * dt;
                if (kb.eKey.isPressed) yaw -= keyRotateSpeed * dt;
            }

            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
            distance = Mathf.Clamp(distance, minDistance, maxDistance);
            focusPoint.x = Mathf.Clamp(focusPoint.x, focusBoundsMin.x, focusBoundsMax.x);
            focusPoint.z = Mathf.Clamp(focusPoint.z, focusBoundsMin.y, focusBoundsMax.y);

            Apply(1f - Mathf.Exp(-smoothing * dt));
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
