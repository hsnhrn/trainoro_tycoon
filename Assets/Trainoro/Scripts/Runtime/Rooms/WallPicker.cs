using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// KI-215: which wall a tap is on: the first one its ray meets, over every plot and the hall floor, at the height each
    /// wall is shown (the façade cutaway drops outer walls near the camera to a stub). Plain logic in hall-local metres.
    /// </summary>
    public static class WallPicker
    {
        /// <summary>A layout and where its cell (0, 0) lies; <see cref="hallWall"/>: thickness of the hall's wall beside it.</summary>
        public struct Zone
        {
            public RoomLayout layout;
            public Vector2 origin;
            public float hallWall;
        }

        /// <summary>Heights walls are shown at, in metres.</summary>
        public struct Heights
        {
            public float partition, stub, hall;
        }

        const float Outer = 0.25f, HalfPartition = 0.06f;

        /// <summary>
        /// The first wall on the ray. <paramref name="at"/> is the point on its line, floor level. <paramref name="slack"/>
        /// makes every wall that much bigger (a finger is not exact).
        /// </summary>
        public static bool First(Ray ray, IReadOnlyList<Zone> zones, Heights heights, float slack, out RoomLayout layout, out Vector3 at)
        {
            layout = null;
            at = default;
            float best = float.MaxValue;
            foreach (var z in zones)
            {
                var plot = z.layout.Plot;
                foreach (var w in z.layout.Walls) Try(z, w.X, w.Y, w.Vertical, false, ref best, ref layout, ref at);
                if (plot.inHall) continue; // the hall floor's own edge is the plots' hall wall (or no place for a door)
                for (int a = plot.hallY0; a < plot.hallY1; a++)
                    Try(z, plot.AlongX ? a : plot.HallLine, plot.AlongX ? plot.HallLine : a, !plot.AlongX, true, ref best, ref layout, ref at);
            }
            return layout != null;

            void Try(Zone z, int x, int y, bool vertical, bool hallWall, ref float bestD, ref RoomLayout found, ref Vector3 point)
            {
                float line = vertical ? z.origin.x + x : z.origin.y + y;
                float from = vertical ? z.origin.y + y : z.origin.x + x;
                float eye = vertical ? ray.origin.x : ray.origin.z;
                var low = vertical ? z.layout.RoomAt(x - 1, y) : z.layout.RoomAt(x, y - 1); // west / south of the line
                var high = z.layout.RoomAt(x, y);
                float lo = line - HalfPartition, hi = line + HalfPartition, top = heights.partition;
                if (hallWall)
                {
                    bool hallHigh = z.layout.Plot.side == PlotSide.West || z.layout.Plot.side == PlotSide.South; // the hall is east / north
                    lo = hallHigh ? line : line - z.hallWall;
                    hi = hallHigh ? line + z.hallWall : line;
                    if (hallHigh ? eye > hi : eye < lo) top = heights.hall;
                    else if (low == null && high == null) top = heights.stub;
                }
                else if (!z.layout.Plot.inHall && (low == null) != (high == null))
                {
                    bool outHigh = high == null;
                    if (outHigh) { lo = line; hi = line + Outer; } else { lo = line - Outer; hi = line; }
                    if (outHigh ? eye > line : eye < line) top = heights.stub;
                }
                var min = vertical ? new Vector3(lo, 0f, from) : new Vector3(from, 0f, lo);
                var max = vertical ? new Vector3(hi, top, from + 1f) : new Vector3(from + 1f, top, hi);
                var s = new Vector3(slack, 0f, slack);
                if (!Meets(ray, min - s, max + s + Vector3.up * slack, out float d) || d >= bestD) return;
                bestD = d;
                found = z.layout;
                var p = ray.GetPoint(d);
                float along = Mathf.Clamp(vertical ? p.z : p.x, from + 0.01f, from + 0.99f); // stays on this metre of wall
                point = vertical ? new Vector3(line, 0f, along) : new Vector3(along, 0f, line);
            }
        }

        static bool Meets(Ray ray, Vector3 min, Vector3 max, out float distance)
        {
            float near = 0f, far = float.MaxValue;
            distance = 0f;
            for (int i = 0; i < 3; i++)
            {
                float o = ray.origin[i], d = ray.direction[i];
                if (Mathf.Abs(d) < 1e-6f)
                {
                    if (o < min[i] || o > max[i]) return false;
                    continue;
                }
                float a = (min[i] - o) / d, b = (max[i] - o) / d;
                near = Mathf.Max(near, Mathf.Min(a, b));
                far = Mathf.Min(far, Mathf.Max(a, b));
                if (near > far) return false;
            }
            distance = near;
            return true;
        }
    }
}
