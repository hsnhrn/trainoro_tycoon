using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Trainoro
{
    /// <summary>
    /// KI-204: sits on a window that covers the whole screen. While one is shown the camera draws nothing of the hall behind it
    /// (the camera itself stays on: it clears the screen, and people, sounds and controls go on asking for it).
    /// </summary>
    public sealed class HallHidden : MonoBehaviour
    {
        static int _windows, _mask;
        static bool _post;
        static CameraClearFlags _clear;
        static Color _colour;
        static Camera _cam;

        /// <summary>The hall is not being drawn.</summary>
        public static bool Now => _windows > 0 && _cam != null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() { _windows = 0; _cam = null; }

        void OnEnable()
        {
            if (_windows++ > 0 && _cam != null) return;
            _cam = Camera.main;
            if (_cam == null) return;
            var data = _cam.GetUniversalAdditionalCameraData();
            _mask = _cam.cullingMask; _clear = _cam.clearFlags; _colour = _cam.backgroundColor; _post = data.renderPostProcessing;
            _cam.cullingMask = 0; _cam.clearFlags = CameraClearFlags.SolidColor; _cam.backgroundColor = Color.black; data.renderPostProcessing = false;
        }

        void OnDisable()
        {
            if (_windows > 0) _windows--;
            if (_windows > 0 || _cam == null) return;
            _cam.cullingMask = _mask; _cam.clearFlags = _clear; _cam.backgroundColor = _colour;
            _cam.GetUniversalAdditionalCameraData().renderPostProcessing = _post;
            _cam = null;
        }
    }
}
