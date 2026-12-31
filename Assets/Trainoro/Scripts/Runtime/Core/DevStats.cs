using System.Text;
using Unity.Profiling;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// Development builds on a device only: every few seconds logs frame time (avg / worst), CPU main / render-thread
    /// and GPU milliseconds (FrameTimingManager), draw calls, batches, SetPass calls, shadow casters and memory as one
    /// "[DevStats]" line (read with `adb logcat -s Unity`). Launch argument <c>-targetFps N</c> overrides the frame
    /// cap for measurements (e.g. <c>adb shell am start ... -e unity "-targetFps 60"</c>). Cost experiments (dev builds
    /// only): <c>-exp noAddLights</c> (point/spot lights off), <c>-exp noShadows</c>, <c>-exp noGlass</c> (transparent
    /// shell off), <c>-exp scale60</c> (render scale 0.6), <c>-exp low|medium|high</c> (graphics tier, not saved). Not created in the editor or in release builds.
    /// </summary>
    public sealed class DevStats : MonoBehaviour
    {
        const float Interval = 5f;

        ProfilerRecorder _drawCalls, _batches, _setPass, _shadowCasters, _usedMemory, _gcMemory, _uiBatch;
        float _timer, _worst;
        int _frames, _timingSamples, _forcedFps;
        double _cpuMain, _cpuRender, _gpu;
        readonly FrameTiming[] _timing = new FrameTiming[1];
        readonly StringBuilder _sb = new StringBuilder(160);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (Application.isEditor || !Debug.isDebugBuild) return;
            var go = new GameObject("DevStats");
            DontDestroyOnLoad(go);
            go.AddComponent<DevStats>();
            Trainoro.Simulation.DayCost.On = true; // KI-142
        }

        void OnEnable()
        {
            _drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            _batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            _setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            _shadowCasters = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Shadow Casters Count");
            _usedMemory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory");
            _gcMemory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Used Memory");
            _uiBatch = ProfilerRecorder.StartNew(ProfilerCategory.Gui, "UGUI.Rendering.UpdateBatches", 300);
            Debug.Log($"[DevStats] device={SystemInfo.deviceModel} gpu={SystemInfo.graphicsDeviceName} api={SystemInfo.graphicsDeviceType} " +
                      $"screen={Screen.width}x{Screen.height} targetFps={Application.targetFrameRate} quality={QualitySettings.names[QualitySettings.GetQualityLevel()]}");
            // Options come from the command line or, more reliably on Android, from <persistentDataPath>/devstats_args.txt
            // (pushed with adb next to the save): e.g. "-targetFps 60 -exp noShadows".
            var list = new System.Collections.Generic.List<string>(System.Environment.GetCommandLineArgs());
            try
            {
                string file = System.IO.Path.Combine(Application.persistentDataPath, "devstats_args.txt");
                if (System.IO.File.Exists(file))
                    list.AddRange(System.IO.File.ReadAllText(file).Split(new[] { ' ', '\n', '\r', '\t' }, System.StringSplitOptions.RemoveEmptyEntries));
            }
            catch (System.Exception ex) { Debug.LogWarning("[DevStats] options file: " + ex.Message); }
            var args = list.ToArray();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-targetFps" && int.TryParse(args[i + 1], out int fps)) _forcedFps = fps;
                if (args[i] == "-exp") _experiments.Add(args[i + 1]);
            }
            Debug.Log($"[DevStats] options: targetFps={_forcedFps} experiments={string.Join(",", _experiments)}");
            if (_experiments.Count > 0) Invoke(nameof(ApplyExperiments), 1f);
        }

        readonly System.Collections.Generic.List<string> _experiments = new System.Collections.Generic.List<string>();

        /// <summary>Turns one rendering cost off at a time so device measurements show what it costs.</summary>
        void ApplyExperiments()
        {
            var rp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            foreach (var e in _experiments)
            {
                switch (e)
                {
                    case "census":
                        Invoke(nameof(LogCensus), 45f); // people are in by then
                        break;
                    case "low": SetTier(QualityTier.Low); break;
                    case "medium": SetTier(QualityTier.Medium); break;
                    case "high": SetTier(QualityTier.High); break;
                    case "noAddLights":
                        foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                            if (l.type != LightType.Directional) l.enabled = false;
                        break;
                    case "noShadows":
                        foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) l.shadows = LightShadows.None;
                        break;
                    case "noGlass":
                        foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                            if (r.sharedMaterial != null && r.sharedMaterial.renderQueue >= 3000 && r.GetComponentInParent<PlacedItemView>() == null)
                                r.enabled = false;
                        break;
                    case "noPost": foreach (var c in Camera.allCameras) UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(c).renderPostProcessing = false; break;
                    case "noBloom":
                        foreach (var v in FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsSortMode.None))
                            if (v.profile.TryGet<UnityEngine.Rendering.Universal.Bloom>(out var bloom)) bloom.active = false;
                        break;
                    case "noMsaa": rp?.GetType().GetProperty("msaaSampleCount")?.SetValue(rp, 1); break;
                    case "msaa2": rp?.GetType().GetProperty("msaaSampleCount")?.SetValue(rp, 2); break;
                    case "noHdr": rp?.GetType().GetProperty("supportsHDR")?.SetValue(rp, false); break;
                    case "noContact": foreach (var c in FindObjectsByType<ContactShadows>(FindObjectsSortMode.None)) { c.Clear(); c.enabled = false; } break;
                    case "noProbe": foreach (var p in FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None)) p.enabled = false; break;
                    case "noRelief":
                        foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                            foreach (var m in r.sharedMaterials) if (m != null) m.DisableKeyword("_NORMALMAP");
                        break;
                    case "noAuto": { var q = FindFirstObjectByType<GraphicsQuality>(); if (q != null) q.Automatic = false; break; }
                    case "noSaver": FrameRate.Allowed = false; break; // PERF-004
                    case "hardShadows":
                        foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.shadows == LightShadows.Soft) l.shadows = LightShadows.Hard;
                        break;
                    case "scale70": rp?.GetType().GetProperty("renderScale")?.SetValue(rp, 0.7f); break;
                    case "scale60":
                        rp?.GetType().GetProperty("renderScale")?.SetValue(rp, 0.6f);
                        break;
                }
            }
            Debug.Log("[DevStats] experiments: " + string.Join(",", _experiments));
        }

        /// <summary>A graphics tier for this run only; the player's saved choice stays.</summary>
        static void SetTier(QualityTier tier)
        {
            var q = FindFirstObjectByType<GraphicsQuality>();
            if (q != null) q.Try(tier);
            Debug.Log($"[DevStats] tier {tier} found={q != null} mipLimit={QualitySettings.globalTextureMipmapLimit} memory={SystemInfo.systemMemorySize}");
        }

        /// <summary>PERF-001: a census whenever <c>devstats_census.txt</c> is pushed next to the save (its text names the census).</summary>
        void CensusOnRequest()
        {
            string file = System.IO.Path.Combine(Application.persistentDataPath, "devstats_census.txt");
            if (!System.IO.File.Exists(file)) return;
            try
            {
                string name = System.IO.File.ReadAllText(file).Trim();
                System.IO.File.Delete(file);
                Debug.Log("[Census] BEGIN " + name);
                LogCensus();
                Debug.Log("[Census] END " + name);
            }
            catch (System.Exception ex) { Debug.LogWarning("[DevStats] census: " + ex.Message); }
        }

        /// <summary>
        /// UI-018: hides or shows parts of the UI while the game runs. <c>devstats_ui.txt</c>: one "hide NAME" or "show NAME" per line
        /// (NAME = the object's name; <c>*</c> = every canvas).
        /// </summary>
        void UiOnRequest()
        {
            string file = System.IO.Path.Combine(Application.persistentDataPath, "devstats_ui.txt");
            if (!System.IO.File.Exists(file)) return;
            try
            {
                var lines = System.IO.File.ReadAllLines(file);
                System.IO.File.Delete(file);
                foreach (var line in lines)
                {
                    string l = line.Trim();
                    if (l.Length < 6) continue;
                    if (l.StartsWith("order ")) { SetOrder(l.Substring(6)); continue; }
                    if (l.StartsWith("set ")) { Switch(l.Split(' ')); continue; }
                    if (l == "profile") { StartCoroutine(Record()); continue; }
                    bool show = l.StartsWith("show");
                    string name = l.Substring(5);
                    int n = 0;
                    if (name == "*") foreach (var c in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None)) n += Hide(c, show);
                    else
                        foreach (var g in FindObjectsByType<UnityEngine.UI.Graphic>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                            if (g.name == name) n += Hide(g, show);
                    Debug.Log($"[DevStats] ui {l}: {n}");
                }
            }
            catch (System.Exception ex) { Debug.LogWarning("[DevStats] ui: " + ex.Message); }
        }

        /// <summary>PERF-003: "set WHAT VALUE" switches one cost while the game runs, so that both states are measured in one session.</summary>
        void Switch(string[] w)
        {
            string what = w[1]; float value = float.Parse(w[2], System.Globalization.CultureInfo.InvariantCulture); bool on = value > 0f;
            var rp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            var q = FindFirstObjectByType<GraphicsQuality>(); if (q != null) q.Automatic = false; // the same picture all the time
            switch (what)
            {
                case "scale": rp.renderScale = value; break;
                case "msaa": rp.msaaSampleCount = (int)value; break;
                case "hdr": rp.supportsHDR = on; break;
                case "fps": _forcedFps = (int)value; break;
                case "time": Time.timeScale = value; break;
                case "post": foreach (var c in Camera.allCameras) UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(c).renderPostProcessing = on; break;
                case "hall": foreach (var c in Camera.allCameras) c.cullingMask = on ? -1 : 0; break;
                case "bloom":
                    foreach (var v in FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsSortMode.None))
                        if (v.profile.TryGet<UnityEngine.Rendering.Universal.Bloom>(out var bloom)) bloom.active = on;
                    break;
                case "contact": foreach (var c in FindObjectsByType<ContactShadows>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { if (!on) c.Clear(); c.enabled = on; c.MarkDirty(); } break;
                case "shadows": foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional) l.shadows = on ? LightShadows.Soft : LightShadows.None; break;
                case "far": FarPeople.On = on; break;
                case "people": foreach (var r in FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)) r.forceRenderingOff = !on; break;
            }
            Debug.Log($"[DevStats] set {what} {w[2]}");
        }

        /// <summary>PERF-003: "profile" writes 200 frames of the CPU profiler to <c>devstats_profile.raw</c> (opened in the editor's Profiler).</summary>
        System.Collections.IEnumerator Record()
        {
            UnityEngine.Profiling.Profiler.maxUsedMemory = 128 << 20;
            UnityEngine.Profiling.Profiler.logFile = System.IO.Path.Combine(Application.persistentDataPath, "devstats_profile.raw");
            UnityEngine.Profiling.Profiler.enableBinaryLog = true;
            UnityEngine.Profiling.Profiler.enabled = true;
            for (int i = 0; i < 200; i++) yield return null;
            UnityEngine.Profiling.Profiler.enabled = false;
            UnityEngine.Profiling.Profiler.logFile = "";
            Debug.Log("[DevStats] profile written");
        }

        /// <summary>"order N TEXT": opaque renderers whose path contains TEXT get sorting order N (higher = drawn later).</summary>
        static void SetOrder(string what)
        {
            int gap = what.IndexOf(' '), order = int.Parse(what.Substring(0, gap)), n = 0;
            string text = what.Substring(gap + 1);
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (r.sharedMaterial == null || r.sharedMaterial.renderQueue > 2500) continue;
                string path = "";
                for (var t = r.transform; t != null; t = t.parent) path = t.name + "/" + path;
                if (path.Contains(text)) { r.sortingOrder = order; n++; }
            }
            Debug.Log($"[DevStats] order {what}: {n}");
        }

        readonly System.Collections.Generic.HashSet<Behaviour> _hidden = new System.Collections.Generic.HashSet<Behaviour>();

        /// <summary>"show" only brings back what "hide" took away; what the game itself had switched off stays off.</summary>
        int Hide(Behaviour b, bool show)
        {
            if (show ? !_hidden.Remove(b) : !b.enabled || !_hidden.Add(b)) return 0;
            b.enabled = show;
            return 1;
        }

        void LogCensus() { foreach (var l in DevCensus.Lines()) Debug.Log("[Census] " + l); }

        void OnDisable()
        {
            _drawCalls.Dispose(); _batches.Dispose(); _setPass.Dispose(); _shadowCasters.Dispose(); _usedMemory.Dispose(); _gcMemory.Dispose(); _uiBatch.Dispose();
        }

        static string AverageMs(ProfilerRecorder r)
        {
            if (!r.Valid || r.Count == 0) return "-";
            double sum = 0;
            for (int i = 0; i < r.Count; i++) sum += r.GetSample(i).Value;
            return (sum / r.Count / 1e6).ToString("0.00");
        }

        int _dayFrames = -1;
        float _day0, _day1;

        /// <summary>KI-142: the day step's costs, and how long that frame and the next two were (rebuilt UI shows there).</summary>
        void LogDay(float dt)
        {
            if (_dayFrames < 0)
            {
                string cost = Trainoro.Simulation.DayCost.Take();
                if (cost.Contains(" day=")) { _dayCost = cost; _dayFrames = 0; }
                return;
            }
            _dayFrames++; // unscaledDeltaTime is the length of the frame before
            if (_dayFrames == 1) _day0 = dt; else if (_dayFrames == 2) _day1 = dt;
            else
            {
                Debug.Log($"[DayCost]{_dayCost} | frames {_day0 * 1000f:0} {_day1 * 1000f:0} {dt * 1000f:0} ms");
                _dayFrames = -1;
            }
        }
        string _dayCost;

        void Update()
        {
            if (_forcedFps > 0 && FrameRate.Chosen != _forcedFps) FrameRate.Choose(_forcedFps);
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, _timing) > 0)
            {
                _cpuMain += _timing[0].cpuMainThreadFrameTime;
                _cpuRender += _timing[0].cpuRenderThreadFrameTime;
                _gpu += _timing[0].gpuFrameTime;
                _timingSamples++;
            }
            float dt = Time.unscaledDeltaTime;
            LogDay(dt);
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
               .Append(" shadowCasters=").Append(_shadowCasters.LastValue)
               .Append(" cpuMainMs=").Append(_timingSamples > 0 ? (_cpuMain / _timingSamples).ToString("0.0") : "-")
               .Append(" cpuRenderMs=").Append(_timingSamples > 0 ? (_cpuRender / _timingSamples).ToString("0.0") : "-")
               .Append(" gpuMs=").Append(_timingSamples > 0 ? (_gpu / _timingSamples).ToString("0.0") : "-")
               .Append(" uiBatchMs=").Append(AverageMs(_uiBatch))
               .Append(" usedMB=").Append(_usedMemory.LastValue / (1024 * 1024))
               .Append(" gcMB=").Append(_gcMemory.LastValue / (1024 * 1024));
            Debug.Log(_sb.ToString());
            CensusOnRequest();
            UiOnRequest();
            _timer = 0f; _frames = 0; _worst = 0f;
            _cpuMain = _cpuRender = _gpu = 0; _timingSamples = 0;
        }
    }
}
