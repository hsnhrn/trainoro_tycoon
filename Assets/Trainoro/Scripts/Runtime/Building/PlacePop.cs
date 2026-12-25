using UnityEngine;

namespace Trainoro
{
    /// <summary>CON-001: a freshly placed item grows to full size with a small overshoot, then this removes itself.</summary>
    public sealed class PlacePop : MonoBehaviour
    {
        const float Duration = 0.35f;
        float _t;
        Vector3 _full;

        void Awake() { _full = transform.localScale; Apply(); }

        void Update()
        {
            _t += Time.unscaledDeltaTime / Duration; // also while the game is paused for building
            if (_t >= 1f) { transform.localScale = _full; Destroy(this); return; }
            Apply();
        }

        /// <summary>Full size now: it can join the merged meshes (KI-127).</summary>
        void OnDestroy()
        {
            if (!TryGetComponent<PlacedItemView>(out var v) || v.Hall == null || v.Hall.State == null) return;
            v.Hall.MarkMerged(true); v.Hall.MarkMerged(false);
        }

        void Apply() => transform.localScale = _full * Scale(_t);

        /// <summary>0.6 at the start, about 1.06 near the end, 1 at t = 1.</summary>
        public static float Scale(float t)
        {
            const float back = 2.6f;
            float u = Mathf.Clamp01(t) - 1f;
            return 0.6f + 0.4f * (1f + (back + 1f) * u * u * u + back * u * u);
        }
    }
}
