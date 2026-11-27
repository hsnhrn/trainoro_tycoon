using System.Text;
using Unity.Profiling;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// Development builds on a device only: every few seconds logs frame time (avg / worst), draw calls, batches,
    /// SetPass calls and memory as one "[DevStats]" line (read with `adb logcat -s Unity`). Not created in the editor
    /// or in release builds.
    /// </summary>
    public sealed class DevStats : MonoBehaviour
    {
        const float Interval = 5f;

        ProfilerRecorder _drawCalls, _batches, _setPass, _usedMemory, _gcMemory;
        float _timer, _worst;
        int _frames;
        readonly StringBuilder _sb = new StringBuilder(160);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (Application.isEditor || !Debug.isDebugBuild) return;
            var go = new GameObject("DevStats");
            DontDestroyOnLoad(go);
            go.AddComponent<DevStats>();
        }

        void OnEnable()
        {
            _drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            _batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            _setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            _usedMemory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory");
            _gcMemory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Used Memory");
            Debug.Log($"[DevStats] device={SystemInfo.deviceModel} gpu={SystemInfo.graphicsDeviceName} api={SystemInfo.graphicsDeviceType} " +
                      $"screen={Screen.width}x{Screen.height} targetFps={Application.targetFrameRate} quality={QualitySettings.names[QualitySettings.GetQualityLevel()]}");
        }

        void OnDisable()
        {
            _drawCalls.Dispose(); _batches.Dispose(); _setPass.Dispose(); _usedMemory.Dispose(); _gcMemory.Dispose();
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _timer += dt;
            _frames++;
            if (dt > _worst) _worst = dt;
            if (_timer < Interval) return;

            _sb.Clear();
            _sb.Append("[DevStats] fps=").Append((_frames / _timer).ToString("0.0"))
               .Append(" worstMs=").Append((_worst * 1000f).ToString("0"))
               .Append(" drawCalls=").Append(_drawCalls.LastValue)
               .Append(" batches=").Append(_batches.LastValue)
               .Append(" setPass=").Append(_setPass.LastValue)
               .Append(" usedMB=").Append(_usedMemory.LastValue / (1024 * 1024))
               .Append(" gcMB=").Append(_gcMemory.LastValue / (1024 * 1024));
            Debug.Log(_sb.ToString());
            _timer = 0f; _frames = 0; _worst = 0f;
        }
    }
}
