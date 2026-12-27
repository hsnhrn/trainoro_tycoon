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
    /// PERF-001: phones with little memory start on a lower tier (the player can change it) and, like the Low tier, load the
    /// 3D pictures at half size, a quarter of the memory. The UI has no smaller pictures (no mipmaps) and stays sharp.
    /// </summary>
    public class GraphicsQuality : MonoBehaviour
    {
        const string PrefKey = "trainoro.quality";

        public QualityTier Tier { get; private set; } = QualityTier.High;
        public event System.Action Changed;

        UniversalRenderPipelineAsset _asset;
        float _baseScale, _baseShadowDistance;
        int _baseMipLimit;

        /// <summary>Phones sold with 4 GB report about 3,700 MB, with 3 GB about 2,800, with 6 GB about 5,500.</summary>
        const int LittleMemoryMB = 4500, VeryLittleMemoryMB = 3300;

        /// <summary>The tier of a player who never chose one.</summary>
        public static QualityTier DefaultTier(int memoryMB) =>
            memoryMB <= 0 || memoryMB >= LittleMemoryMB ? QualityTier.High : memoryMB >= VeryLittleMemoryMB ? QualityTier.Medium : QualityTier.Low;

        /// <summary>Half-size 3D pictures: on Low, and on every tier when the phone has little memory.</summary>
        public static bool HalfPictures(QualityTier tier, int memoryMB) => tier == QualityTier.Low || memoryMB > 0 && memoryMB < LittleMemoryMB;
        readonly List<(Light light, LightShadows shadows, bool enabled)> _lights = new List<(Light, LightShadows, bool)>();

        void Awake()
        {
            _asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (_asset != null)
            {
                _baseScale = _asset.renderScale;
                _baseShadowDistance = _asset.shadowDistance;
            }
            _baseMipLimit = QualitySettings.globalTextureMipmapLimit;
            Application.lowMemory += OnLowMemory;
            foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                _lights.Add((l, l.shadows, l.enabled));
            Apply((QualityTier)Mathf.Clamp(PlayerPrefs.GetInt(PrefKey, (int)DefaultTier(SystemInfo.systemMemorySize)), 0, 2), save: false);
        }

        void OnDestroy()
        {
            Application.lowMemory -= OnLowMemory;
            Restore();
        }

        /// <summary>PERF-001: the phone is about to close apps: give back what isn't used.</summary>
        static void OnLowMemory()
        {
            Debug.Log("[Trainoro] The phone is low on memory: unused pictures and models are dropped.");
            Resources.UnloadUnusedAssets();
        }

        public void Set(QualityTier tier) => Apply(tier, save: true);

        /// <summary>For measurements: not saved as the player's choice.</summary>
        public void Try(QualityTier tier) => Apply(tier, save: false);

        void Apply(QualityTier tier, bool save)
        {
            Tier = tier;
            if (save) PlayerPrefs.SetInt(PrefKey, (int)tier);

            if (_asset != null)
            {
                _asset.renderScale = tier == QualityTier.High ? _baseScale : tier == QualityTier.Medium ? _baseScale - 0.1f : _baseScale - 0.2f;
                _asset.shadowDistance = tier == QualityTier.Medium ? Mathf.Min(15f, _baseShadowDistance) : _baseShadowDistance;
            }
            QualitySettings.globalTextureMipmapLimit = _baseMipLimit + (HalfPictures(tier, SystemInfo.systemMemorySize) ? 1 : 0);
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
            QualitySettings.globalTextureMipmapLimit = _baseMipLimit;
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
