using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// Stand-in sounds made from a few decaying sine partials and noise (M6 step 8), so the audio system can be built
    /// and tested before Codex's recorded / designed set (AUD-001) arrives. A sound with real clips never uses these.
    /// </summary>
    public static class PlaceholderSounds
    {
        public const int Rate = 24000;

        /// <summary>Samples (mono, peak ≤ 0.9) for variant <paramref name="variant"/> of <paramref name="id"/>.</summary>
        public static float[] Samples(Sfx id, int variant)
        {
            var rng = new System.Random(((int)id + 1) * 7919 + variant * 104729);
            float v = 1f + ((float)rng.NextDouble() - 0.5f) * 0.12f; // ±6 % pitch per variant
            switch (id)
            {
                case Sfx.BallBat:
                case Sfx.HitPush: case Sfx.HitLoop: case Sfx.HitSmash: case Sfx.HitBlock: case Sfx.HitChop: // AUD-006 files missing
                    return Partials(0.12f, rng, v, new[] { 950f, 1750f, 2700f }, new[] { 1f, 0.5f, 0.25f }, new[] { 0.012f, 0.008f, 0.005f }, 0.6f, 0.004f);
                case Sfx.BallTable:
                case Sfx.BallNet: case Sfx.BallEdge:
                    return Mix(Partials(0.15f, rng, v, new[] { 2300f, 3900f, 5600f }, new[] { 1f, 0.55f, 0.3f }, new[] { 0.02f, 0.012f, 0.008f }, 0.4f, 0.003f),
                               Partials(0.15f, rng, v, new[] { 430f }, new[] { 0.35f }, new[] { 0.03f }, 0f, 0.01f));
                case Sfx.BallFloor:
                    return Bounces(rng, v);
                case Sfx.Step:
                    return Noise(0.12f, rng, 0.03f, 0.12f, 0.002f);
                case Sfx.DoorOpen:
                case Sfx.DoorClose:
                    return Mix(Swish(0.5f, rng), Delay(Partials(0.2f, rng, v, new[] { 85f, 170f }, new[] { 1f, 0.4f }, new[] { 0.06f, 0.04f }, 0.3f, 0.01f), id == Sfx.DoorClose ? 0.35f : 0.05f, 0.6f));
                case Sfx.LockerOpen:
                case Sfx.LockerClose:
                    return Partials(0.35f, rng, v * (id == Sfx.LockerClose ? 0.9f : 1f), new[] { 1200f, 1870f, 2950f, 4100f }, new[] { 1f, 0.7f, 0.5f, 0.3f }, new[] { 0.08f, 0.06f, 0.05f, 0.04f }, 0.5f, 0.006f);
                case Sfx.UiClick:
                    return Partials(0.06f, rng, 1f, new[] { 1800f }, new[] { 1f }, new[] { 0.01f }, 0.3f, 0.002f);
                case Sfx.UiConfirm:
                    return Notes(new[] { 660f, 990f }, 0.09f);
                case Sfx.UiBack:
                    return Notes(new[] { 700f, 520f }, 0.08f);
                case Sfx.UiError:
                    return Notes(new[] { 300f, 240f }, 0.12f);
                case Sfx.UiCash:
                    return Notes(new[] { 2400f, 3200f }, 0.07f);
                case Sfx.UiPlace:
                    return Partials(0.25f, rng, 1f, new[] { 140f, 900f }, new[] { 1f, 0.3f }, new[] { 0.05f, 0.01f }, 0.3f, 0.005f);
                case Sfx.PlayPerfect: case Sfx.PlayPointYou: // AUD-007 files missing
                    return Notes(new[] { 784f, 1175f }, 0.09f);
                case Sfx.PlayGood:
                    return Notes(new[] { 659f }, 0.1f);
                case Sfx.PlayMiss: case Sfx.PlayPointThem:
                    return Notes(new[] { 392f, 330f }, 0.1f);
                case Sfx.PlayRingTick:
                    return Partials(0.04f, rng, 1f, new[] { 1400f }, new[] { 1f }, new[] { 0.006f }, 0.2f, 0.002f);
                case Sfx.MatchGamePoint: // AUD-008 files missing
                    return Notes(new[] { 587f, 784f }, 0.12f);
                case Sfx.MatchGameWon: case Sfx.MatchWon:
                    return Notes(new[] { 523f, 659f, 784f, 1046f }, 0.12f);
                case Sfx.MatchGameLost: case Sfx.MatchLost:
                    return Notes(new[] { 523f, 440f, 392f }, 0.14f);
                case Sfx.MatchCheer:
                case Sfx.WatchClap:
                    return Noise(0.12f, rng, 0.03f, 0.12f, 0.002f);
                case Sfx.UiGoal:
                    return Notes(new[] { 523f, 659f, 784f, 1046f }, 0.12f);
                case Sfx.AmbHall:
                    return RoomTone(8f, rng);
                case Sfx.Tool: // MAINT-002: two or three quick metallic ratchet clicks
                {
                    var outS = new float[(int)(0.32f * Rate)];
                    int clicks = 2 + variant % 2;
                    for (int c = 0; c < clicks; c++)
                    {
                        var hit = Partials(0.06f, rng, v, new[] { 2600f, 4100f, 6300f }, new[] { 1f, 0.6f, 0.35f }, new[] { 0.012f, 0.008f, 0.005f }, 0.7f, 0.002f);
                        int o = (int)(c * 0.09f * Rate);
                        for (int i = 0; i < hit.Length && o + i < outS.Length; i++) outS[o + i] += hit[i] * (1f - c * 0.15f);
                    }
                    return Normalize(outS);
                }
                case Sfx.BuildHammer: case Sfx.BuildDrill: case Sfx.BuildSaw: case Sfx.BuildTrowel: case Sfx.BuildMixer: case Sfx.BuildDone:
                case Sfx.ToolKnock: // AUD-003 fallback: a dull knock
                case Sfx.GymBike: case Sfx.GymTreadmill: case Sfx.GymRow: case Sfx.GymWeight: case Sfx.CafeCup: case Sfx.CafeCoffee: case Sfx.Shower: case Sfx.VendingDrop: // AUD-005 files missing
                case Sfx.CrowdMurmur: case Sfx.CrowdApplause: case Sfx.CrowdCheer:
                    return Partials(0.12f, rng, v, new[] { 180f, 620f }, new[] { 1f, 0.4f }, new[] { 0.04f, 0.015f }, 0.4f, 0.003f);
                case Sfx.ToolboxDown:
                    return Partials(0.3f, rng, v, new[] { 110f, 1800f, 2900f }, new[] { 1f, 0.25f, 0.2f }, new[] { 0.06f, 0.02f, 0.015f }, 0.4f, 0.004f);
                case Sfx.ToolboxUp:
                    return Partials(0.2f, rng, v, new[] { 1500f, 2600f }, new[] { 1f, 0.5f }, new[] { 0.02f, 0.012f }, 0.5f, 0.002f);
            }
            return new float[1];
        }

        public static AudioClip Clip(Sfx id, int variant)
        {
            var s = Samples(id, variant);
            var clip = AudioClip.Create($"placeholder_{id}_{variant}", s.Length, 1, Rate, false);
            clip.SetData(s, 0);
            return clip;
        }

        // ---------------------------------------------------------------- Building blocks

        static float[] Partials(float seconds, System.Random rng, float pitch, float[] freqs, float[] amps, float[] decays, float noise, float noiseDecay)
        {
            int n = Mathf.Max(1, (int)(seconds * Rate));
            var s = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float x = 0f;
                for (int k = 0; k < freqs.Length; k++)
                    x += amps[k] * Mathf.Sin(2f * Mathf.PI * freqs[k] * pitch * t) * Mathf.Exp(-t / decays[k]);
                if (noise > 0f) x += noise * ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t / noiseDecay);
                s[i] = x * Mathf.Clamp01(t / 0.0008f); // 0.8 ms attack: no click
            }
            return Normalize(s);
        }

        /// <summary>Low-passed noise burst (steps).</summary>
        static float[] Noise(float seconds, System.Random rng, float decay, float smooth, float attack)
        {
            int n = (int)(seconds * Rate);
            var s = new float[n];
            float y = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                y += smooth * (((float)rng.NextDouble() * 2f - 1f) - y);
                s[i] = y * Mathf.Exp(-t / decay) * Mathf.Clamp01(t / attack);
            }
            return Normalize(s);
        }

        static float[] Swish(float seconds, System.Random rng)
        {
            int n = (int)(seconds * Rate);
            var s = new float[n];
            float y = 0f;
            for (int i = 0; i < n; i++)
            {
                float u = (float)i / n;
                y += 0.05f * (((float)rng.NextDouble() * 2f - 1f) - y);
                s[i] = y * Mathf.Sin(u * Mathf.PI) * 0.5f;
            }
            return Normalize(s, 0.35f);
        }

        static float[] Bounces(System.Random rng, float pitch)
        {
            var outS = new float[(int)(1.0f * Rate)];
            float at = 0f, gap = 0.32f, amp = 1f;
            for (int b = 0; b < 7 && at < 0.95f; b++)
            {
                var hit = Partials(0.08f, rng, pitch, new[] { 2000f, 3500f }, new[] { 1f, 0.5f }, new[] { 0.015f, 0.01f }, 0.3f, 0.003f);
                int o = (int)(at * Rate);
                for (int i = 0; i < hit.Length && o + i < outS.Length; i++) outS[o + i] += hit[i] * amp;
                at += gap; gap *= 0.72f; amp *= 0.7f;
            }
            return Normalize(outS);
        }

        static float[] Notes(float[] freqs, float each)
        {
            int per = (int)(each * Rate);
            var s = new float[per * freqs.Length + per];
            for (int k = 0; k < freqs.Length; k++)
                for (int i = 0; i < per * 2 && k * per + i < s.Length; i++)
                {
                    float t = (float)i / Rate;
                    s[k * per + i] += (Mathf.Sin(2f * Mathf.PI * freqs[k] * t) + 0.25f * Mathf.Sin(4f * Mathf.PI * freqs[k] * t))
                                      * Mathf.Exp(-t / (each * 0.6f)) * Mathf.Clamp01(t / 0.003f);
                }
            return Normalize(s, 0.6f);
        }

        /// <summary>Quiet ventilation rumble; the end is crossfaded into the start so it loops without a click.</summary>
        static float[] RoomTone(float seconds, System.Random rng)
        {
            int n = (int)(seconds * Rate), fade = Rate / 2;
            var raw = new float[n + fade];
            float y = 0f, z = 0f;
            for (int i = 0; i < raw.Length; i++)
            {
                y += 0.02f * (((float)rng.NextDouble() * 2f - 1f) - y);
                z += 0.2f * (y - z);
                float t = (float)i / Rate;
                raw[i] = z * 3f + 0.02f * Mathf.Sin(2f * Mathf.PI * 100f * t);
            }
            var s = new float[n];
            for (int i = 0; i < n; i++) s[i] = raw[i];
            for (int i = 0; i < fade; i++)
            {
                float w = (float)i / fade;
                s[i] = raw[n + i] * (1f - w) + raw[i] * w; // tail fades into the head
            }
            return Normalize(s, 0.5f);
        }

        static float[] Mix(float[] a, float[] b)
        {
            var s = new float[Mathf.Max(a.Length, b.Length)];
            for (int i = 0; i < s.Length; i++) s[i] = (i < a.Length ? a[i] : 0f) + (i < b.Length ? b[i] : 0f);
            return Normalize(s);
        }

        static float[] Delay(float[] a, float seconds, float gain)
        {
            int o = (int)(seconds * Rate);
            var s = new float[a.Length + o];
            for (int i = 0; i < a.Length; i++) s[o + i] = a[i] * gain;
            return s;
        }

        static float[] Normalize(float[] s, float peak = 0.9f)
        {
            float m = 0f;
            foreach (var x in s) m = Mathf.Max(m, Mathf.Abs(x));
            if (m < 1e-6f) return s;
            float k = peak / m;
            for (int i = 0; i < s.Length; i++) s[i] *= k;
            return s;
        }
    }
}
