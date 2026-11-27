using System;
using System.Collections.Generic;
using UnityEngine;

namespace Trainoro.Simulation
{
    /// <summary>Turns a drag between two grid cells into a straight row of separator segments.</summary>
    public static class BarrierLine
    {
        /// <summary>
        /// Segments covering the drag from <paramref name="start"/> to <paramref name="end"/> (cells under the pointer),
        /// snapped to the dominant axis. Returns each segment's min corner; <paramref name="rotation"/> is 0 along X, 1 along Z.
        /// </summary>
        /// <param name="footprint">Segment footprint at rotation 0 (long side along X), e.g. 3×1.</param>
        public static List<Vector2Int> Segments(Vector2Int start, Vector2Int end, Vector2Int footprint, out int rotation, int maxSegments = 64)
        {
            int dx = end.x - start.x, dy = end.y - start.y;
            bool alongX = Math.Abs(dx) >= Math.Abs(dy);
            rotation = alongX ? 0 : 1;
            int len = Math.Max(1, footprint.x);
            int depth = Math.Max(1, footprint.y);
            int d = alongX ? dx : dy;
            int sign = d < 0 ? -1 : 1;
            int count = Math.Min(maxSegments, (Math.Abs(d) + len / 2) / len + 1);

            var result = new List<Vector2Int>(count);
            // First segment is centred on the start cell along the line and across it.
            int along0 = (alongX ? start.x : start.y) - len / 2;
            int across = (alongX ? start.y : start.x) - depth / 2;
            for (int i = 0; i < count; i++)
            {
                int along = along0 + sign * i * len;
                result.Add(alongX ? new Vector2Int(along, across) : new Vector2Int(across, along));
            }
            return result;
        }
    }
}
