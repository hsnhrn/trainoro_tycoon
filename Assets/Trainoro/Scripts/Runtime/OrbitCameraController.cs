using UnityEngine;
using UnityEngine.InputSystem;

namespace Trainoro
{
    /// <summary>
    /// CAM-001 (DR-050): tycoon-style camera for looking round the club.
    /// Mouse: right-drag grabs the floor (pan) · middle-drag turns (sideways) and tilts (up/down) · scroll zooms towards the
    /// cursor · double-click the floor zooms in there · WASD / arrows pan · Q/E turn · Home goes back to the hall's view.
    /// Touch: one finger grabs the floor (unless build mode owns that finger) · pinch zooms about the fingers · two-finger
    /// twist turns · two fingers up/down tilt · double-tap zooms in there · a flick glides on.
    /// Tilt follows zoom (far: looking down, near: looking across), plus the player's own tilt.
    /// On-screen buttons use <see cref="ZoomBy"/>, <see cref="RotateBy"/> and <see cref="GoHome"/>.
    /// The maths lives in <see cref="CameraRigMath"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public class OrbitCameraController : MonoBehaviour
    {
        [Header("Target")]
        public Vector3 focusPoint = new Vector3(0f, 0.8f, 0f);
        public Vector2 focusBoundsMin = new Vector2(-9f, -5f);
        public Vector2 focusBoundsMax = new Vector2(9f, 5f);

        [Header("Turn")]
        public float yaw = 35f;
        [Tooltip("Degrees per pixel of middle-drag (turn and tilt).")]
        public float orbitSpeed = 0.25f;
        public float keyRotateSpeed = 90f;
        [Tooltip("Step of the on-screen turn buttons.")]
        public float rotateStep = 45f;

        [Header("Tilt (follows zoom)")]
        [Tooltip("Start tilt; turned into the player's offset from the automatic tilt at the start distance.")]
        public float pitch = 35f;
        public float minPitch = 8f;
        public float maxPitch = 85f;
        [Tooltip("Automatic tilt when fully zoomed in (looking across the hall).")]
        public float nearPitch = 18f;
        [Tooltip("Automatic tilt when fully zoomed out (looking down).")]
        public float farPitch = 50f;
        [Tooltip("How far the player may tilt away from the automatic tilt.")]
        public float maxTiltOffset = 25f;

        [Header("Zoom")]
        public float distance = 16f;
        public float minDistance = 2f;
        public float maxDistance = 28f;
        public float zoomSpeed = 0.01f;
        [Tooltip("Double-tap / double-click: distance multiplier when zooming in on a spot.")]
        public float doubleTapZoom = 0.55f;

        [Header("Pan")]
        [Tooltip("Keyboard pan speed at 16 m distance (scales with zoom).")]
        public float keyPanSpeed = 8f;
        [Tooltip("How far (flat metres) a pointer near the horizon may reach.")]
        public float groundReach = 80f;

        [Header("Glide")]
        [Tooltip("How fast a flick slows down (1/s).")]
        public float glideDamping = 4f;
        [Tooltip("A release faster than this × distance per second glides on.")]
        public float minGlideSpeed = 0.25f;

        [Header("Touch")]
        [Tooltip("Degrees of tilt per pixel of two-finger vertical movement.")]
        public float touchTiltSpeed = 0.15f;

        [Header("Smoothing")]
        public float smoothing = 12f;

        float _yaw, _pitch, _distance;
        Vector3 _focus;
        Camera _camera;
        float _tiltOffset;

        // home view (⌂ button)
        Vector3 _homeFocus;
        float _homeYaw, _homeDistance, _homeOffset;

        // glide
        Vector3 _velocity, _glide, _lastFocus;

        // mouse
        bool _rightDrag, _middleDrag;
        Vector3 _grab;

        // touch
        bool _touchOnWorld, _grabValid, _twoFingers;
        int _grabTouchId = -1;
        Vector2 _prevA, _prevB;

        // double tap / click
        Vector2 _tapPressPos, _lastTapPos;
        float _tapPressTime, _lastTapTime = -10f;
        bool _tapCandidate;
        BuildModeController _build;

        public bool IsGesturing => _rightDrag || _middleDrag || _grabValid || _twoFingers;

        float Fov => _camera != null ? _camera.fieldOfView : 60f;
        float Aspect => _camera != null ? _camera.aspect : 16f / 9f;

        void Awake()
        {
            _camera = GetComponent<Camera>();
            _tiltOffset = Mathf.Clamp(CameraRigMath.OffsetFor(pitch, distance, minDistance, maxDistance, nearPitch, farPitch),
                -maxTiltOffset, maxTiltOffset);
            pitch = TargetPitch(distance);
            _homeFocus = focusPoint; _homeYaw = yaw; _homeDistance = distance; _homeOffset = _tiltOffset;
            _yaw = yaw; _pitch = pitch; _distance = distance; _focus = _lastFocus = focusPoint;
            Apply(1f);
        }

        // ---------------------------------------------------------------- Public API

        /// <summary>LOC-001: moves the focus at once (another hall's site), without gliding there.</summary>
        public void JumpTo(Vector3 focus)
        {
            StopGlide();
            focusPoint = focus;
            _focus = _lastFocus = focus;
        }

        /// <summary>Glides to a focus (and optionally a zoom distance).</summary>
        public void GlideTo(Vector3 focus, float? newDistance = null)
        {
            StopGlide();
            focusPoint = focus;
            if (newDistance.HasValue) distance = Mathf.Clamp(newDistance.Value, minDistance, maxDistance);
        }

        /// <summary>Multiplies the zoom distance (&lt; 1 zooms in) about the screen centre.</summary>
        public void ZoomBy(float factor) => distance = Mathf.Clamp(distance * factor, minDistance, maxDistance);

        /// <summary>Turns to the next multiple of <see cref="rotateStep"/> in that direction (on-screen buttons).</summary>
        public void RotateBy(float degrees)
        {
            float step = Mathf.Max(1f, Mathf.Abs(degrees));
            float k = yaw / step;
            yaw = degrees > 0f ? (Mathf.Floor(k + 0.01f) + 1f) * step : (Mathf.Ceil(k - 0.01f) - 1f) * step;
        }

        /// <summary>The view ⌂ returns to: this focus with the scene's start turn, zoom and tilt (HallStage per hall).</summary>
        public void SetHome(Vector3 focus) => _homeFocus = focus;

        /// <summary>
        /// CAM-002: back from walk mode. Carries on from where the camera is now (no jump) and glides out to the
        /// tycoon view of <paramref name="focus"/>, turned to <paramref name="newYaw"/>, at the zoom it had before.
        /// </summary>
        public void ResumeFrom(Vector3 focus, float newYaw)
        {
            var rot = transform.rotation;
            var pos = transform.position;
            float d = Mathf.Max(0.5f, (focus - pos).magnitude);
            _yaw = rot.eulerAngles.y;
            _pitch = Mathf.DeltaAngle(0f, rot.eulerAngles.x);
            _distance = d;
            _focus = pos + rot * Vector3.forward * d; // the same pose as now
            focusPoint = focus;
            yaw = _yaw + Mathf.DeltaAngle(_yaw, newYaw);
            _rightDrag = _middleDrag = _grabValid = _twoFingers = _touchOnWorld = false;
            StopGlide();
        }

        /// <summary>Glides back to the shown hall's start view.</summary>
        public void GoHome()
        {
            StopGlide();
            focusPoint = _homeFocus;
            distance = _homeDistance;
            _tiltOffset = _homeOffset;
            yaw = _yaw + Mathf.DeltaAngle(_yaw, _homeYaw); // the short way round
        }

        // ---------------------------------------------------------------- Frame

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            if (PointerInput.TouchMode) HandleTouch();
            else HandleMouse();
            HandleKeyboard(dt);
            HandleDoubleTap();

            ClampFocus();
            Glide(dt);
            pitch = TargetPitch(distance);
            // A finger or a dragging mouse moves the view directly (the floor stays under it); everything else glides.
            Apply(IsGesturing ? 1f : 1f - Mathf.Exp(-smoothing * dt));
        }

        /// <summary>A drag starts from the view as it is now, even if it was still gliding somewhere.</summary>
        void BeginGesture()
        {
            yaw = _yaw;
            distance = _distance;
            focusPoint = _focus;
            StopGlide();
        }

        float TargetPitch(float dist) =>
            CameraRigMath.AutoPitch(dist, minDistance, maxDistance, nearPitch, farPitch, _tiltOffset, minPitch, maxPitch);

        Vector2 Viewport(Vector2 screen) =>
            new Vector2(screen.x / Mathf.Max(1, Screen.width), screen.y / Mathf.Max(1, Screen.height));

        Vector3 GroundAt(Vector2 screen) =>
            CameraRigMath.GroundUnder(focusPoint, yaw, TargetPitch(distance), distance, Fov, Aspect, Viewport(screen), groundReach);

        /// <summary>Moves the focus so <paramref name="grabbed"/> is under the screen point.</summary>
        void GrabTo(Vector3 grabbed, Vector2 screen) =>
            focusPoint = CameraRigMath.Grab(focusPoint, yaw, TargetPitch(distance), distance, Fov, Aspect, grabbed, Viewport(screen), groundReach);

        /// <summary>Zooms to <paramref name="newDistance"/> keeping the floor under the screen point where it is.</summary>
        void ZoomAt(float newDistance, Vector2 screen)
        {
            newDistance = Mathf.Clamp(newDistance, minDistance, maxDistance);
            focusPoint = CameraRigMath.ZoomAbout(focusPoint, yaw, TargetPitch(distance), distance, TargetPitch(newDistance), newDistance,
                Fov, Aspect, Viewport(screen), groundReach);
            distance = newDistance;
        }

        void TiltBy(float degrees) => _tiltOffset = Mathf.Clamp(_tiltOffset + degrees, -maxTiltOffset, maxTiltOffset);

        // ---------------------------------------------------------------- Mouse

        void HandleMouse()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            Vector2 pos = mouse.position.ReadValue();
            _ = PointerInput.RightClicked; // read every frame so a right press is seen (build mode cancels on a click, not a drag)

            // A drag belongs to what it started on: over UI it never moves the camera, on the world it goes on over UI.
            if (mouse.rightButton.wasPressedThisFrame && !PointerInput.IsOverUI(pos))
            {
                BeginGesture();
                _rightDrag = true;
                _grab = GroundAt(pos);
            }
            if (_rightDrag)
            {
                if (mouse.rightButton.isPressed) GrabTo(_grab, pos);
                else { _rightDrag = false; ReleaseGlide(); }
            }

            if (mouse.middleButton.wasPressedThisFrame && !PointerInput.IsOverUI(pos)) { BeginGesture(); _middleDrag = true; }
            if (_middleDrag)
            {
                if (!mouse.middleButton.isPressed) _middleDrag = false;
                else
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    yaw += delta.x * orbitSpeed;
                    TiltBy(-delta.y * orbitSpeed);
                }
            }

            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f && !PointerInput.IsOverUI(pos))
            {
                StopGlide();
                ZoomAt(distance * Mathf.Clamp(1f - scroll * zoomSpeed, 0.5f, 2f), pos);
                if (_rightDrag) _grab = GroundAt(pos);
            }
        }

        // ---------------------------------------------------------------- Touch

        void HandleTouch()
        {
            var ts = Touchscreen.current;
            if (ts == null) return;

            int n = 0, idA = -1;
            Vector2 a = default, b = default;
            foreach (var t in ts.touches)
            {
                if (!t.isInProgress) continue;
                if (n == 0) { a = t.position.ReadValue(); idA = t.touchId.ReadValue(); }
                else if (n == 1) b = t.position.ReadValue();
                n++;
            }

            if (n == 0)
            {
                if (_grabValid || _twoFingers) ReleaseGlide();
                _touchOnWorld = _grabValid = _twoFingers = false;
                _grabTouchId = -1;
                return;
            }

            var primary = ts.primaryTouch;
            if (primary.press.wasPressedThisFrame && n == 1)
            {
                _touchOnWorld = !PointerInput.IsOverUI(primary.position.ReadValue());
                if (_touchOnWorld) BeginGesture();
            }
            if (!_touchOnWorld) return;

            if (n >= 2)
            {
                _grabValid = false;
                if (!_twoFingers)
                {
                    _twoFingers = true;
                    _prevA = a; _prevB = b;
                    return;
                }
                TwoFingers(a, b);
                return;
            }
            if (_twoFingers) { _twoFingers = false; _grabValid = false; } // one finger left: grab again under it, no jump

            if (PointerInput.ClaimedRecently) { _grabValid = false; return; } // build mode owns this finger
            if (!_grabValid || _grabTouchId != idA)
            {
                _grab = GroundAt(a);
                _grabValid = true;
                _grabTouchId = idA;
                return;
            }
            GrabTo(_grab, a);
        }

        void TwoFingers(Vector2 a, Vector2 b)
        {
            Vector2 prevMid = (_prevA + _prevB) * 0.5f, mid = (a + b) * 0.5f;
            Vector3 anchor = GroundAt(prevMid);

            // Both fingers moving up or down together: tilt (and don't pan with it).
            Vector2 da = a - _prevA, db = b - _prevB;
            bool tilt = da.y * db.y > 0f && Mathf.Abs(da.y) > Mathf.Abs(da.x) && Mathf.Abs(db.y) > Mathf.Abs(db.x);
            if (tilt) TiltBy(-(mid.y - prevMid.y) * touchTiltSpeed);

            float prevSpan = (_prevB - _prevA).magnitude, span = (b - a).magnitude;
            if (prevSpan > 1f && span > 1f) distance = Mathf.Clamp(distance * prevSpan / span, minDistance, maxDistance); // pinch

            float prevAngle = Mathf.Atan2(_prevB.y - _prevA.y, _prevB.x - _prevA.x) * Mathf.Rad2Deg;
            float angle = Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;
            yaw -= Mathf.DeltaAngle(prevAngle, angle); // twist

            // Zoom and twist about the fingers, and the floor between them follows them.
            GrabTo(anchor, tilt ? prevMid : mid);
            _prevA = a; _prevB = b;
        }

        // ---------------------------------------------------------------- Double tap / click

        void HandleDoubleTap()
        {
            var ptr = PointerInput.Current;
            if (!ptr.active) return;
            float now = Time.unscaledTime;
            if (ptr.pressedThisFrame)
            {
                _tapCandidate = ptr.touchCount <= 1 && !PointerInput.IsOverUI(ptr.position);
                _tapPressPos = ptr.position;
                _tapPressTime = now;
            }
            if (_tapCandidate && (ptr.touchCount > 1 || (ptr.position - _tapPressPos).magnitude > PointerInput.DragThreshold))
                _tapCandidate = false;
            if (!ptr.releasedThisFrame || !_tapCandidate) return;
            _tapCandidate = false;
            if (now - _tapPressTime > 0.3f || PointerInput.ClaimedRecently || BuildingOrRooms()) { _lastTapTime = -10f; return; }

            float near = PointerInput.DragThreshold * 3f;
            if (now - _lastTapTime <= 0.35f && (ptr.position - _lastTapPos).magnitude <= near)
            {
                _lastTapTime = -10f;
                var spot = GroundAt(ptr.position);
                GlideTo(spot, Mathf.Max(minDistance, distance * doubleTapZoom));
                return;
            }
            _lastTapTime = now;
            _lastTapPos = ptr.position;
        }

        bool BuildingOrRooms()
        {
            if (RoomsUI.AnyOpen) return true;
            if (_build == null) _build = FindFirstObjectByType<BuildModeController>();
            return _build != null && _build.IsActive;
        }

        // ---------------------------------------------------------------- Keyboard

        void HandleKeyboard(float dt)
        {
            var kb = Keyboard.current;
            if (kb == null || UIKit.IsTyping()) return;
            Vector2 move = Vector2.zero;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move.y += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move.y -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move.x += 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move.x -= 1f;
            if (move != Vector2.zero)
            {
                StopGlide();
                Pan(move.normalized * keyPanSpeed * Mathf.Max(0.4f, distance / 16f) * dt);
            }
            if (kb.qKey.isPressed) yaw += keyRotateSpeed * dt;
            if (kb.eKey.isPressed) yaw -= keyRotateSpeed * dt;
            if (kb.homeKey.wasPressedThisFrame) GoHome();
        }

        void Pan(Vector2 screenMove)
        {
            Quaternion flatRot = Quaternion.Euler(0f, yaw, 0f);
            focusPoint += flatRot * Vector3.right * screenMove.x + flatRot * Vector3.forward * screenMove.y;
        }

        // ---------------------------------------------------------------- Glide + bounds

        void ClampFocus()
        {
            distance = Mathf.Clamp(distance, minDistance, maxDistance);
            focusPoint.x = Mathf.Clamp(focusPoint.x, focusBoundsMin.x, focusBoundsMax.x);
            focusPoint.z = Mathf.Clamp(focusPoint.z, focusBoundsMin.y, focusBoundsMax.y);
        }

        void Glide(float dt)
        {
            if (dt <= 0f) return;
            if (IsGesturing)
            {
                // Measure the drag's speed (smoothed: a finger that stops before lifting doesn't glide).
                var v = (focusPoint - _lastFocus) / dt;
                _velocity = Vector3.Lerp(_velocity, v, 0.35f);
            }
            else if (_glide != Vector3.zero)
            {
                focusPoint += _glide * dt;
                var before = focusPoint;
                ClampFocus();
                if (before.x != focusPoint.x) _glide.x = 0f; // stop at the edge
                if (before.z != focusPoint.z) _glide.z = 0f;
                _glide = CameraRigMath.Decay(_glide, glideDamping, dt);
                if (_glide.sqrMagnitude < 0.01f) _glide = Vector3.zero;
            }
            _lastFocus = focusPoint;
        }

        void ReleaseGlide()
        {
            var v = _velocity;
            v.y = 0f;
            _velocity = Vector3.zero;
            _glide = v.magnitude > minGlideSpeed * distance ? v : Vector3.zero;
        }

        void StopGlide()
        {
            _glide = _velocity = Vector3.zero;
            _lastFocus = focusPoint;
        }

        void Apply(float t)
        {
            _yaw = Mathf.LerpAngle(_yaw, yaw, t);
            _pitch = Mathf.Lerp(_pitch, pitch, t);
            _distance = Mathf.Lerp(_distance, distance, t);
            _focus = Vector3.Lerp(_focus, focusPoint, t);

            var pose = CameraRigMath.OrbitPose(_focus, _yaw, _pitch, _distance);
            transform.SetPositionAndRotation(pose.position, pose.rotation);
        }
    }
}
