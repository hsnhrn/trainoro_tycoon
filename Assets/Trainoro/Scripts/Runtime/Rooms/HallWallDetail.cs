using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// DR-048: the hall side of a runtime hall wall: its inner face, the glass seen from the hall, window reveals, frames
    /// and door frames. It only shows while the camera is on the hall side of that wall, so a near wall the façade
    /// cutaway has dropped leaves nothing standing and casts no sun shadow (KI-073; culling alone hid the face but kept
    /// its shadow).
    /// </summary>
    public sealed class HallWallDetail : MonoBehaviour
    {
        Renderer[] _renderers;
        Vector3 _point, _inward; // world: a point on the wall's inner face, the direction into the hall
        bool _shown = true;

        public void Init(Renderer[] renderers, Vector3 point, Vector3 inward)
        {
            _renderers = renderers;
            _point = point;
            _inward = inward;
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null || _renderers == null) return;
            bool show = Vector3.Dot(cam.transform.position - _point, _inward) > 0f;
            if (show == _shown) return;
            _shown = show;
            foreach (var r in _renderers) if (r != null) r.enabled = show;
        }
    }
}
