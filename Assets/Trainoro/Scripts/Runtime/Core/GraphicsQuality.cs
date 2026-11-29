using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Trainoro
{
    public enum QualityTier { Low = 0, Medium = 1, High = 2 }

    /// <summary>
    /// Player-selectable graphics tier (MOB-002), saved in PlayerPrefs. Scales relative to the active URP asset
    /// (High = the asset as authored): Medium lowers render scale and shadow distance; Low also turns shadows and
    /// point/spot lights off. Measured savings on the SM-A376B: extra lights −1.5 ms GPU, shadows −0.8 ms CPU,
    /// render scale 0.6 −1.6 ms GPU (MobilePerformance.md). The asset is restored when this component is destroyed,
    /// so Play Mode never changes the project's settings.
    /// </summary>
    public class GraphicsQuality : MonoBehaviour
    {
        const string PrefKey = "trainoro.quality";

        public QualityTier Tier { get; private set; } = QualityTier.High;
        public event System.Action Changed;

        UniversalRenderPipelineAsset _asset;
        float _baseScale, _baseShadowDistance;
        readonly List<(Light light, LightShadows shadows, bool enabled)> _lights = new List<(Light, LightShadows, bool)>();

        void Awake()
        {
            _asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (_asset != null)
            {
                _baseScale = _asset.renderScale;
                _baseShadowDistance = _asset.shadowDistance;
            }
            foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                _lights.Add((l, l.shadows, l.enabled));
            Apply((QualityTier)Mathf.Clamp(PlayerPrefs.GetInt(PrefKey, (int)QualityTier.High), 0, 2), save: false);
        }

        void OnDestroy() => Restore();

        public void Set(QualityTier tier) => Apply(tier, save: true);

        void Apply(QualityTier tier, bool save)
        {
            Tier = tier;
            if (save) PlayerPrefs.SetInt(PrefKey, (int)tier);

            if (_asset != null)
            {
                _asset.renderScale = tier == QualityTier.High ? _baseScale : tier == QualityTier.Medium ? _baseScale - 0.1f : _baseScale - 0.2f;
                _asset.shadowDistance = tier == QualityTier.Medium ? Mathf.Min(15f, _baseShadowDistance) : _baseShadowDistance;
            }
            foreach (var (light, shadows, enabled) in _lights)
            {
                if (light == null) continue;
                bool directional = light.type == LightType.Directional;
                light.shadows = tier == QualityTier.Low ? LightShadows.None : shadows;
                light.enabled = enabled && (directional || tier != QualityTier.Low);
            }
            Changed?.Invoke();
        }

        void Restore()
        {
            if (_asset != null)
            {
                _asset.renderScale = _baseScale;
                _asset.shadowDistance = _baseShadowDistance;
            }
        }

        public static string Describe(QualityTier t) =>
            t == QualityTier.High ? "Full detail: sharpest image, shadows, all lights"
            : t == QualityTier.Medium ? "Slightly softer image, shorter shadows"
            : "Softest image, no shadows or extra lights. Best battery and heat";
    }
}
