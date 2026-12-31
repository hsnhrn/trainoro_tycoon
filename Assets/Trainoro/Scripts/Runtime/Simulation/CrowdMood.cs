using System;

namespace Trainoro.Simulation
{
    /// <summary>MATCH-007: what a spectator can do.</summary>
    public enum FanAction { Clap, Cheer, Flag }

    /// <summary>How the hall takes it.</summary>
    public enum FanEffect
    {
        /// <summary>At the right moment: the crowd joins in.</summary>
        Joined,
        /// <summary>Nobody minds, nobody joins in.</summary>
        Alone,
        /// <summary>Noise in a rally: the umpire asks for quiet.</summary>
        TooLoud,
        /// <summary>The mood is full: a wave goes through the hall.</summary>
        Wave,
    }

    /// <summary>
    /// MATCH-007 (DR-134): the mood in the hall, 0–1. Just after a point clapping, cheering and the flag lift it (each once per
    /// point), more when our team won it; noise during a rally lowers it, as in real table tennis. It changes nothing in the match.
    /// </summary>
    public sealed class CrowdMood
    {
        public const float Start = 0.3f, Clap = 0.09f, Cheer = 0.13f, Flag = 0.11f, OursFactor = 1.5f, GameFactor = 1.5f, Noise = 0.15f;
        /// <summary>The right moment lasts so long (s) after a point; the mood sinks by this much a second; after a wave it is here.</summary>
        public const float Moment = 3f, Sinks = 0.004f, AfterWave = 0.4f;

        public float Value { get; private set; } = Start;
        public int Waves { get; private set; }
        bool _rally;
        float _left, _factor;
        int _done; // what was done after this point

        /// <summary>Is it the moment to be loud?</summary>
        public bool RightMoment => !_rally && _left > 0f;

        public void RallyStarts() { _rally = true; _left = 0f; }

        /// <summary>The ball is dead.</summary>
        public void PointOver(bool ours, bool endsGame)
        {
            _rally = false; _left = Moment; _done = 0;
            _factor = (ours ? OursFactor : 1f) * (endsGame ? GameFactor : 1f);
        }

        public FanEffect Do(FanAction a)
        {
            if (_rally) { Value = Math.Max(0f, Value - Noise); return FanEffect.TooLoud; }
            int bit = 1 << (int)a;
            if (_left <= 0f || (_done & bit) != 0) return FanEffect.Alone;
            _done |= bit;
            Value += (a == FanAction.Clap ? Clap : a == FanAction.Cheer ? Cheer : Flag) * _factor;
            if (Value < 1f) return FanEffect.Joined;
            Value = AfterWave; Waves++;
            return FanEffect.Wave;
        }

        public void Tick(float seconds)
        {
            if (seconds <= 0f) return;
            _left = Math.Max(0f, _left - seconds);
            Value = Math.Max(0f, Value - Sinks * seconds);
        }
    }
}
