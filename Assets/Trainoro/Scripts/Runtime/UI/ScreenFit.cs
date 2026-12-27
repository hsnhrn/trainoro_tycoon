using UnityEngine;
using UnityEngine.UI;

namespace Trainoro
{
    /// <summary>
    /// UI-016: the canvas scale for every screen shape. As before (halfway between width and height) on phones; on squarer
    /// screens (tablets, unfolded foldables) small enough that the full width the screens are laid out for fits.
    /// </summary>
    public sealed class ScreenFitScaler : CanvasScaler
    {
        /// <summary>Canvas units the top bar and the wide windows need.</summary>
        public const float MinWidth = 1920f;

        protected override void HandleScaleWithScreenSize()
        {
            float s = ScaleFor(GetComponent<Canvas>().renderingDisplaySize, referenceResolution, matchWidthOrHeight);
            if (s <= 0f) return;
            SetScaleFactor(s);
            SetReferencePixelsPerUnit(referencePixelsPerUnit);
        }

        /// <summary>Pixels per canvas unit.</summary>
        public static float ScaleFor(Vector2 screen, Vector2 reference, float match)
        {
            if (screen.x <= 0f || screen.y <= 0f) return 0f;
            float usual = Mathf.Pow(screen.x / reference.x, 1f - match) * Mathf.Pow(screen.y / reference.y, match);
            return Mathf.Min(usual, screen.x / MinWidth);
        }
    }

    /// <summary>UI-016: a window of a fixed size gets smaller where its parent (the safe area) has less room.</summary>
    public sealed class FitWindow : MonoBehaviour
    {
        const float Margin = 8f;
        Vector2 _for;

        void OnEnable() { _for = Vector2.zero; LateUpdate(); }

        void LateUpdate()
        {
            var rt = (RectTransform)transform;
            if (!(rt.parent is RectTransform p)) return;
            var room = p.rect.size;
            if (room == _for) return;
            _for = room;
            float s = ScaleFor(room, rt.rect.size);
            rt.localScale = new Vector3(s, s, 1f);
        }

        public static float ScaleFor(Vector2 room, Vector2 size) =>
            room.x <= 0f || room.y <= 0f || size.x <= 0f || size.y <= 0f ? 1f
            : Mathf.Min(1f, (room.x - 2f * Margin) / size.x, (room.y - 2f * Margin) / size.y);
    }
}
