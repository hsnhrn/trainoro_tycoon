using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// GFX-001: a warm phone lowers its clock; the 3D picture then gets a little less fine, in small steps, instead of the game
    /// running unevenly. Plain rules, so that they can be tested; <see cref="GraphicsQuality"/> feeds it every frame.
    /// </summary>
    public sealed class AutoSharpness
    {
        public const float Step = 0.05f, MaxDrop = 0.15f;
        /// <summary>Seconds of missed frames before a step down, and of clear reserve before a step up.</summary>
        public const float DownAfter = 10f, UpAfter = 60f;
        const float Window = 5f;

        float _time, _gpu, _late, _spare;
        int _frames, _gpuFrames;

        /// <summary>How much of the render scale is taken away, 0 to <see cref="MaxDrop"/>.</summary>
        public float Drop { get; private set; }

        public void Reset() { Drop = 0f; _late = _spare = 0f; Clear(); }
        void Clear() { _time = _gpu = 0f; _frames = _gpuFrames = 0; }

        /// <summary>One frame; <paramref name="gpuMs"/> 0 = not known. True when <see cref="Drop"/> changed.</summary>
        public bool Frame(float seconds, float gpuMs, int targetFps)
        {
            if (targetFps <= 0) return false;
            if (seconds > 0.25f) { Clear(); return false; } // loading or back from another app
            _time += seconds; _frames++;
            if (gpuMs > 0f) { _gpu += gpuMs; _gpuFrames++; }
            if (_time < Window) return false;
            float budget = 1000f / targetFps, frame = _time * 1000f / _frames, gpu = _gpuFrames > 0 ? _gpu / _gpuFrames : 0f, length = _time;
            Clear();
            // Only when the graphics chip is what holds the game up: fewer pixels don't help a busy processor.
            _late = frame > budget * 1.03f && gpu > budget * 0.95f ? _late + length : 0f;
            _spare = Drop > 0f && gpu > 0f && gpu < budget * 0.78f ? _spare + length : 0f;
            if (_late >= DownAfter && Drop < MaxDrop - 0.001f) { Drop = Mathf.Min(MaxDrop, Drop + Step); _late = _spare = 0f; return true; }
            if (_spare >= UpAfter) { Drop = Mathf.Max(0f, Drop - Step); _late = _spare = 0f; return true; }
            return false;
        }
    }
}
