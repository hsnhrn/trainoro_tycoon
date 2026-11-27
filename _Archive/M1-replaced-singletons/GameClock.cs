using System;
using UnityEngine;

namespace Trainoro
{
    /// <summary>Drives in-game days. One day = <see cref="secondsPerDay"/> real seconds at 1x speed.</summary>
    [DefaultExecutionOrder(-100)]
    public class GameClock : MonoBehaviour
    {
        public static GameClock Instance { get; private set; }

        [Min(0.1f)] public float secondsPerDay = 5f;
        [Tooltip("0 = paused")] public float speed = 1f;

        public int Day { get; private set; } = 1;
        public float DayProgress => Mathf.Clamp01(_elapsed / secondsPerDay);
        public bool IsPaused => speed <= 0f;

        public event Action<int> DayPassed;
        public event Action SpeedChanged;

        float _elapsed;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (IsPaused) return;
            _elapsed += Time.deltaTime * speed;
            while (_elapsed >= secondsPerDay)
            {
                _elapsed -= secondsPerDay;
                Day++;
                DayPassed?.Invoke(Day);
            }
        }

        public void SetSpeed(float value)
        {
            speed = Mathf.Max(0f, value);
            SpeedChanged?.Invoke();
        }
    }
}
