using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// Keeps a RectTransform inside <see cref="Screen.safeArea"/> (notches, rounded corners, camera cut-outs).
    /// HUD roots sit under one of these (see <see cref="UIKit.SafeRoot"/>). Checks once per frame, cheap compare only.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class SafeAreaFitter : MonoBehaviour
    {
        Rect _applied;
        Vector2Int _screen;

        void OnEnable() => Fit(force: true);
        void Update() => Fit(force: false);

        void Fit(bool force)
        {
            var safe = Screen.safeArea;
            var screen = new Vector2Int(Screen.width, Screen.height);
            if (!force && safe == _applied && screen == _screen) return;
            _applied = safe;
            _screen = screen;
            Anchors(safe, screen, out var min, out var max);
            var rt = (RectTransform)transform;
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        /// <summary>Normalised anchors for a safe rect in pixels (full screen when the size is unknown).</summary>
        public static void Anchors(Rect safe, Vector2Int screen, out Vector2 min, out Vector2 max)
        {
            if (screen.x <= 0 || screen.y <= 0 || safe.width <= 0f || safe.height <= 0f)
            {
                min = Vector2.zero; max = Vector2.one;
                return;
            }
            min = new Vector2(Mathf.Clamp01(safe.xMin / screen.x), Mathf.Clamp01(safe.yMin / screen.y));
            max = new Vector2(Mathf.Clamp01(safe.xMax / screen.x), Mathf.Clamp01(safe.yMax / screen.y));
        }
    }
}
