using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

namespace Trainoro.Simulation
{
    /// <summary>
    /// KI-142: where the time of a day change goes. Off (and free) except in development builds on a device, where DevStats
    /// logs one "[DayCost]" line per day: name, ms, calls. Costs nest: a listener's time is also in the step that woke it.
    /// </summary>
    public static class DayCost
    {
        public static bool On;
        static readonly List<string> Names = new List<string>();
        static readonly List<long> Ticks = new List<long>();
        static readonly List<int> Calls = new List<int>();

        public static long Begin() => On ? Stopwatch.GetTimestamp() : 0L;

        public static void End(string name, long begun)
        {
            if (!On || begun == 0L) return;
            long t = Stopwatch.GetTimestamp() - begun;
            int i = Names.IndexOf(name);
            if (i < 0) { Names.Add(name); Ticks.Add(t); Calls.Add(1); }
            else { Ticks[i] += t; Calls[i]++; }
        }

        /// <summary>The costs since the last call, as text; starts over.</summary>
        public static string Take()
        {
            var sb = new StringBuilder();
            for (int i = 0; i < Names.Count; i++)
                sb.Append(' ').Append(Names[i]).Append('=').Append((Ticks[i] * 1000.0 / Stopwatch.Frequency).ToString("0.0")).Append('x').Append(Calls[i]);
            Names.Clear(); Ticks.Clear(); Calls.Clear();
            return sb.ToString();
        }
    }
}
