using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Trainoro
{
    /// <summary>The primary pointer for one frame: mouse (left button) on desktop, first finger on touch devices.</summary>
    public struct PointerFrame
    {
        public bool active;
        public Vector2 position, delta;
        public bool isDown, pressedThisFrame, releasedThisFrame;
        /// <summary>Fingers on the screen (mouse: 1 while the left button is held).</summary>
        public int touchCount;
    }

    /// <summary>
    /// One place that decides mouse vs touch and answers "is this screen point over UI?". Build mode reads the
    /// primary pointer; the camera reads gestures and skips one-finger panning while build mode claims the pointer.
    /// </summary>
    public static class PointerInput
    {
        /// <summary>Editor testing of the touch flow (with Input System touch simulation).</summary>
        public static bool ForceTouch;
        public static bool TouchMode => ForceTouch || Application.isMobilePlatform;

        /// <summary>Set by build mode each frame it owns the primary pointer (drag, line, ghost); the camera then ignores it.</summary>
        public static bool WorldPointerClaimed { get; private set; }
        static int _claimFrame = -1;

        public static void ClaimWorldPointer()
        {
            WorldPointerClaimed = true;
            _claimFrame = Time.frameCount;
        }

        /// <summary>True if build mode claimed the pointer this frame or the previous one (camera runs in LateUpdate).</summary>
        public static bool ClaimedRecently => WorldPointerClaimed && Time.frameCount - _claimFrame <= 1;

        static int _frame = -1;
        static PointerFrame _cached;

        public static PointerFrame Current
        {
            get
            {
                if (_frame != Time.frameCount) { _cached = Read(); _frame = Time.frameCount; }
                return _cached;
            }
        }

        static PointerFrame Read()
        {
            var f = new PointerFrame();
            if (TouchMode)
            {
                var ts = Touchscreen.current;
                if (ts == null) return f;
                int count = 0;
                foreach (var t in ts.touches) if (t.isInProgress) count++;
                var p = ts.primaryTouch;
                f.active = true;
                f.touchCount = count;
                f.position = p.position.ReadValue();
                f.delta = p.delta.ReadValue();
                f.isDown = p.press.isPressed;
                f.pressedThisFrame = p.press.wasPressedThisFrame;
                f.releasedThisFrame = p.press.wasReleasedThisFrame;
                return f;
            }
            var m = Mouse.current;
            if (m == null) return f;
            f.active = true;
            f.position = m.position.ReadValue();
            f.delta = m.delta.ReadValue();
            f.isDown = m.leftButton.isPressed;
            f.pressedThisFrame = m.leftButton.wasPressedThisFrame;
            f.releasedThisFrame = m.leftButton.wasReleasedThisFrame;
            f.touchCount = f.isDown ? 1 : 0;
            return f;
        }

        /// <summary>
        /// CAM-001: the right mouse button was clicked (released this frame without dragging, held briefly). Right-drag pans
        /// the camera, so build mode cancels on this instead of on the press.
        /// </summary>
        public static bool RightClicked
        {
            get
            {
                if (_rightFrame != Time.frameCount) { _rightClicked = ReadRight(); _rightFrame = Time.frameCount; }
                return _rightClicked;
            }
        }
        static int _rightFrame = -1;
        static bool _rightClicked, _rightValid;
        static Vector2 _rightPressPos;
        static float _rightPressTime;

        static bool ReadRight()
        {
            if (TouchMode) return false;
            var m = Mouse.current;
            if (m == null) return false;
            var pos = m.position.ReadValue();
            if (m.rightButton.wasPressedThisFrame) { _rightValid = true; _rightPressPos = pos; _rightPressTime = Time.unscaledTime; }
            if (_rightValid && (pos - _rightPressPos).magnitude > DragThreshold) _rightValid = false;
            if (!m.rightButton.wasReleasedThisFrame) return false;
            bool click = _rightValid && Time.unscaledTime - _rightPressTime <= 0.35f;
            _rightValid = false;
            return click;
        }

        /// <summary>Pixels a press may travel before it counts as a drag (bigger on high-dpi phones).</summary>
        public static float DragThreshold => Mathf.Max(8f, Screen.dpi > 0 ? Screen.dpi * 0.06f : 8f);

        static readonly List<RaycastResult> Hits = new List<RaycastResult>();
        static PointerEventData _ped;

        /// <summary>Is there a UI element under this screen point (works for mouse and every finger)?</summary>
        public static bool IsOverUI(Vector2 screenPos)
        {
            var es = EventSystem.current;
            if (es == null) return false;
            if (_ped == null || _lastEs != es) { _ped = new PointerEventData(es); _lastEs = es; }
            _ped.position = screenPos;
            Hits.Clear();
            es.RaycastAll(_ped, Hits);
            return Hits.Count > 0;
        }
        static EventSystem _lastEs;
    }
}
