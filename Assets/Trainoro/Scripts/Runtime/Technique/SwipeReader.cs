using UnityEngine;

namespace Trainoro
{
    /// <summary>PLAY-001: one hit as the player swiped it.</summary>
    public struct Swipe
    {
        /// <summary>−1 (far left) … 1 (far right).</summary>
        public float aim;
        /// <summary>0 (soft) … 1 (as hard as it goes).</summary>
        public float power;
        /// <summary>Swiped down: a chop, slow and with backspin.</summary>
        public bool chop;
    }

    /// <summary>
    /// PLAY-001: turns finger (or mouse) positions into hits. The hit counts as soon as the finger has moved far enough, not
    /// when it is lifted; for a moment after that the direction and the speed are still read, so a short start doesn't
    /// decide them. A quick tap is a hit to the middle. One hit per touch. Plain C#, no input access.
    /// </summary>
    public sealed class SwipeReader
    {
        public enum Read { None, Hit, Refined }

        const int Keep = 16;
        readonly PlaySettings _s;
        readonly Vector2[] _pos = new Vector2[Keep];
        readonly float[] _at = new float[Keep];
        int _count;
        bool _down, _done;
        float _pressedAt, _hitAt;

        public Swipe Last { get; private set; }
        /// <summary>How long before now the hit was meant (a tap counts from the press).</summary>
        public float Age { get; private set; }

        public SwipeReader(PlaySettings s) { _s = s; }

        public void Reset() { _down = _done = false; _count = 0; }

        /// <summary>Call once per frame. <paramref name="pressed"/>: the touch began this frame (and not on a button).</summary>
        public Read Feed(float now, bool pressed, bool down, Vector2 position, float screenHeight)
        {
            if (screenHeight <= 0f) return Read.None;
            if (pressed) { _down = true; _done = false; _count = 0; _pressedAt = now; }
            if (!_down) return Read.None;
            Add(now, position);
            var read = Read.None;
            var way = Travel(now, out float seconds) / screenHeight;
            float far = way.magnitude;
            if (!_done && far >= _s.swipeTravel)
            {
                _done = true; _hitAt = now; Age = 0f;
                Last = Make(way, far / seconds, 0f, way.y < -0.5f * far);
                read = Read.Hit;
            }
            else if (_done && now - _hitAt <= _s.swipeRefineSeconds && far >= _s.swipeTravel)
            {
                Last = Make(way, far / seconds, Last.power, Last.chop); // chop or drive is settled: the swing has begun
                read = Read.Refined;
            }
            if (!down)
            {
                _down = false;
                if (!_done && now - _pressedAt <= _s.tapSeconds) { Last = default; Age = now - _pressedAt; read = Read.Hit; }
            }
            return read;
        }

        Swipe Make(Vector2 way, float speed, float atLeast, bool chop) => new Swipe
        {
            aim = Mathf.Clamp(way.x / way.magnitude * 1.3f, -1f, 1f), // about 50° to the side is as wide as it goes
            power = Mathf.Max(atLeast, Mathf.InverseLerp(_s.slowSwipe, _s.fastSwipe, speed)),
            chop = chop,
        };

        void Add(float now, Vector2 p)
        {
            if (_count == Keep)
            {
                for (int i = 1; i < Keep; i++) { _pos[i - 1] = _pos[i]; _at[i - 1] = _at[i]; }
                _count--;
            }
            _pos[_count] = p; _at[_count++] = now;
        }

        /// <summary>The way moved within the reading time (a finger that rested first starts from where it rested).</summary>
        Vector2 Travel(float now, out float seconds)
        {
            int first = _count - 1;
            while (first > 0 && now - _at[first - 1] <= _s.swipeReadSeconds) first--;
            seconds = Mathf.Max(0.008f, now - _at[first]);
            return _pos[_count - 1] - _pos[first];
        }
    }
}
