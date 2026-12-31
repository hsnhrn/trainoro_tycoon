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
    /// GFX-001: the glow round lamps (bloom) belongs to High; edges are smoothed 2× on High only (4× cost 5 ms GPU and
    /// 73 MB in Crown Bay on the SM-A376B). The colours
    /// (ACES), the ceiling and the contact shadows stay on every tier, so that the game looks the same, only less fine.
    /// </summary>
    public class GraphicsQuality : MonoBehaviour
    {
        const string PrefKey = "trainoro.quality";

        public QualityTier Tier { get; private set; } = QualityTier.High;
        public event System.Action Changed;

        UniversalRenderPipelineAsset _asset;
        float _baseScale, _baseShadowDistance;
        int _baseMipLimit, _baseMsaa;
        Bloom _bloom;
        readonly AutoSharpness _auto = new AutoSharpness();
        readonly FrameTiming[] _timing = new FrameTiming[1];

        /// <summary>Off for measurements: the same picture all the time.</summary>
        public bool Automatic { get; set; } = true;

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
                _baseMsaa = _asset.msaaSampleCount;
            }
            _baseMipLimit = QualitySettings.globalTextureMipmapLimit;
            Application.lowMemory += OnLowMemory;
            foreach (var v in FindObjectsByType<Volume>(FindObjectsSortMode.None))
                if (v.isGlobal && v.sharedProfile != null && v.profile.TryGet(out _bloom)) break; // profile = a copy: the asset stays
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
                _auto.Reset();
                SetScale();
                _asset.shadowDistance = tier == QualityTier.Medium ? Mathf.Min(15f, _baseShadowDistance) : _baseShadowDistance;
                _asset.msaaSampleCount = Samples(tier, _baseMsaa);
            }
            if (_bloom != null) _bloom.active = tier == QualityTier.High;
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

        void SetScale() => _asset.renderScale = Scale(Tier, _baseScale, _auto.Drop);

        /// <summary>Render scale of a tier, less what the automatic sharpness takes away (never below half).</summary>
        public static float Scale(QualityTier tier, float high, float drop) =>
            Mathf.Max(0.5f, (tier == QualityTier.High ? high : tier == QualityTier.Medium ? high - 0.1f : high - 0.2f) - drop);

        void Update()
        {
            if (_asset == null || !Automatic || !Application.isMobilePlatform || HallHidden.Now || FrameRate.Saving) return; // an empty or slowed-down picture says nothing about the hall
            FrameTimingManager.CaptureFrameTimings();
            float gpu = FrameTimingManager.GetLatestTimings(1, _timing) > 0 ? (float)_timing[0].gpuFrameTime : 0f;
            if (!_auto.Frame(Time.unscaledDeltaTime, gpu, Application.targetFrameRate)) return;
            SetScale();
            Debug.Log($"[Trainoro] Sharpness of the 3D picture: {_asset.renderScale:0.00}");
        }

        /// <summary>Edge smoothing of a tier (High = the asset as authored; the others go without).</summary>
        public static int Samples(QualityTier tier, int high) => tier == QualityTier.High ? high : 1;

        void Restore()
        {
            QualitySettings.globalTextureMipmapLimit = _baseMipLimit;
            if (_asset != null)
            {
                _asset.renderScale = _baseScale;
                _asset.shadowDistance = _baseShadowDistance;
                _asset.msaaSampleCount = _baseMsaa;
            }
        }

        public static string Describe(QualityTier t) =>
            t == QualityTier.High ? "Full detail: sharpest image, shadows, all lights"
            : t == QualityTier.Medium ? "Slightly softer image, shorter shadows"
            : "Softest image, no shadows or extra lights. Best battery and heat";
    }
}
