using System;

namespace Trainoro.Simulation
{
    /// <summary>
    /// Small deterministic RNG (xorshift32) whose whole state is one <see cref="uint"/>, so it can be saved and a
    /// loaded game continues with exactly the same rolls. Not for security.
    /// </summary>
    public sealed class SimRandom
    {
        public uint State { get; private set; }

        public SimRandom(uint seed) => State = seed == 0 ? 0x9E3779B9u : seed;

        public uint NextUInt()
        {
            uint x = State;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            State = x;
            return x;
        }

        /// <summary>0 ≤ value &lt; 1.</summary>
        public float NextFloat() => (NextUInt() >> 8) * (1f / 16777216f);

        /// <summary>min ≤ value &lt; maxExclusive (returns min when the range is empty).</summary>
        public int Range(int min, int maxExclusive) =>
            maxExclusive <= min ? min : min + (int)(NextUInt() % (uint)(maxExclusive - min));

        public float Range(float min, float max) => min + (max - min) * NextFloat();

        public T Pick<T>(T[] items) => items[Range(0, items.Length)];

        internal void Restore(uint state) => State = state == 0 ? 0x9E3779B9u : state;

        public static uint SeedFromTime() => (uint)(DateTime.UtcNow.Ticks ^ (DateTime.UtcNow.Ticks >> 32)) | 1u;
    }
}
