using System;

namespace Trainoro.Simulation
{
    /// <summary>
    /// Converts real time into in-game days. One day = <see cref="SecondsPerDay"/> seconds at 1x.
    /// Plain C#: the owner feeds it delta time and advances the simulation by the returned day count.
    /// </summary>
    public sealed class SimulationClock
    {
        public float SecondsPerDay { get; }
        public float Speed { get; private set; } = 1f;
        public bool IsPaused => Speed <= 0f;
        public float DayProgress => Math.Min(1f, Math.Max(0f, _elapsed / SecondsPerDay));

        public event Action SpeedChanged;

        float _elapsed;

        public SimulationClock(float secondsPerDay)
        {
            if (secondsPerDay <= 0f) throw new ArgumentOutOfRangeException(nameof(secondsPerDay), "Must be > 0.");
            SecondsPerDay = secondsPerDay;
        }

        /// <summary>Advances time and returns how many whole days elapsed (0 when paused).</summary>
        public int Tick(float deltaSeconds)
        {
            if (IsPaused || deltaSeconds <= 0f) return 0;
            _elapsed += deltaSeconds * Speed;
            int days = 0;
            while (_elapsed >= SecondsPerDay)
            {
                _elapsed -= SecondsPerDay;
                days++;
            }
            return days;
        }

        public void SetSpeed(float value)
        {
            Speed = Math.Max(0f, value);
            SpeedChanged?.Invoke();
        }
    }
}
