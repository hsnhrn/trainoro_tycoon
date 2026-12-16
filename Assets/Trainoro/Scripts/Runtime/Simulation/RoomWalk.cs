using System;
using System.Collections.Generic;

namespace Trainoro.Simulation
{
    /// <summary>
    /// KI-098: where people can walk in a room, on a fine grid, with the same solid shapes the 3D view gives the NavMesh
    /// (RoomsView): furniture = its footprint less 3 cm a side; a barrier = its thin panel with open ends (a 0.5 m gap is a
    /// way through, barriers end to end are not); mats, showers and wall items are walked over / don't stand in the way.
    /// A person needs <see cref="PersonRadius"/> of free floor round them.
    /// </summary>
    public sealed class RoomWalk
    {
        public const float Step = 0.1f;
        public const float PersonRadius = 0.25f;
        public const float BarrierThickness = 0.12f, BarrierEndGap = 0.2f, Shrink = 0.03f;

        readonly int _n, _m;
        readonly bool[,] _reached;

        /// <summary>Does this item stand in people's way (has a collider in the room's 3D view)?</summary>
        public static bool Solid(EquipmentDefinition d) =>
            d != null && !d.onWall && d.roomRole != RoomRole.DoorMat && d.roomRole != RoomRole.Shower && d.id != "room.gymmat";

        public static bool IsBarrier(EquipmentDefinition d) =>
            d != null && (d.category == EquipmentCategory.Separator || d.roomRole == RoomRole.CourtBarrier);

        /// <summary>The solid box of an item in room metres (minX, minY, maxX, maxY).</summary>
        public static (float, float, float, float) SolidBox(PlacedItem item)
        {
            var r = item.Rect;
            float c = HallLayout.CellSize;
            float x0 = r.x * c, y0 = r.y * c, x1 = r.XMax * c, y1 = r.YMax * c;
            if (!IsBarrier(item.Definition)) return (x0 + Shrink, y0 + Shrink, x1 - Shrink, y1 - Shrink);
            float cx = (x0 + x1) / 2f, cy = (y0 + y1) / 2f, t = BarrierThickness / 2f;
            if (r.w >= r.h) { float half = Math.Max(0.05f, (x1 - x0) / 2f - BarrierEndGap); return (cx - half, cy - t, cx + half, cy + t); }
            float hy = Math.Max(0.05f, (y1 - y0) / 2f - BarrierEndGap);
            return (cx - t, cy - hy, cx + t, cy + hy);
        }

        /// <summary>Everywhere people can walk to from the room's door zones (furniture cells).</summary>
        public RoomWalk(Room room, IEnumerable<GridRect> doorZones)
        {
            float wm = room.Furniture.Width * HallLayout.CellSize, dm = room.Furniture.Depth * HallLayout.CellSize;
            _n = (int)Math.Round(wm / Step); _m = (int)Math.Round(dm / Step);
            var blocked = new bool[_n, _m];
            for (int i = 0; i < _n; i++)
                for (int j = 0; j < _m; j++)
                {
                    float x = (i + 0.5f) * Step, y = (j + 0.5f) * Step;
                    if (x < PersonRadius || y < PersonRadius || x > wm - PersonRadius || y > dm - PersonRadius) blocked[i, j] = true;
                }
            foreach (var item in room.Furniture.Items)
            {
                if (!Solid(item.Definition)) continue;
                var (x0, y0, x1, y1) = SolidBox(item);
                Mark(blocked, x0 - PersonRadius, y0 - PersonRadius, x1 + PersonRadius, y1 + PersonRadius);
            }
            _reached = new bool[_n, _m];
            var queue = new Queue<(int, int)>();
            foreach (var z in doorZones)
            {
                float c = HallLayout.CellSize;
                ForEach(z.x * c, z.y * c, z.XMax * c, z.YMax * c, (i, j) =>
                {
                    if (!blocked[i, j] && !_reached[i, j]) { _reached[i, j] = true; queue.Enqueue((i, j)); }
                    return false;
                });
            }
            while (queue.Count > 0)
            {
                var (i, j) = queue.Dequeue();
                Try(i + 1, j); Try(i - 1, j); Try(i, j + 1); Try(i, j - 1);
                void Try(int a, int b)
                {
                    if (a < 0 || b < 0 || a >= _n || b >= _m || blocked[a, b] || _reached[a, b]) return;
                    _reached[a, b] = true; queue.Enqueue((a, b));
                }
            }
        }

        /// <summary>Can someone stand anywhere in this box (room metres)?</summary>
        public bool ReachesAny(float x0, float y0, float x1, float y1) => ForEach(x0, y0, x1, y1, (i, j) => _reached[i, j]);

        /// <summary>Can someone stand in front of this item (its front by rotation: 0 = +y, 1 = +x, 2 = −y, 3 = −x),
        /// within <paramref name="reach"/> metres of it?</summary>
        public bool ReachesFront(PlacedItem item, float reach)
        {
            var r = item.Rect;
            float c = HallLayout.CellSize;
            float x0 = r.x * c, y0 = r.y * c, x1 = r.XMax * c, y1 = r.YMax * c;
            switch (((item.Rotation % 4) + 4) % 4)
            {
                case 0: return ReachesAny(x0, y1, x1, y1 + reach);
                case 1: return ReachesAny(x1, y0, x1 + reach, y1);
                case 2: return ReachesAny(x0, y0 - reach, x1, y0);
                default: return ReachesAny(x0 - reach, y0, x0, y1);
            }
        }

        /// <summary>Can someone get within <paramref name="reach"/> metres of the item on any side?</summary>
        public bool ReachesAround(PlacedItem item, float reach)
        {
            var r = item.Rect;
            float c = HallLayout.CellSize;
            return ReachesAny(r.x * c - reach, r.y * c - reach, r.XMax * c + reach, r.YMax * c + reach);
        }

        void Mark(bool[,] grid, float x0, float y0, float x1, float y1) => ForEach(x0, y0, x1, y1, (i, j) => { grid[i, j] = true; return false; });

        /// <summary>Calls <paramref name="f"/> for each sample point (cell centre) inside the box; stops at the first true.</summary>
        bool ForEach(float x0, float y0, float x1, float y1, Func<int, int, bool> f)
        {
            int i0 = Math.Max(0, (int)Math.Ceiling(x0 / Step - 0.5f)), i1 = Math.Min(_n - 1, (int)Math.Floor(x1 / Step - 0.5f));
            int j0 = Math.Max(0, (int)Math.Ceiling(y0 / Step - 0.5f)), j1 = Math.Min(_m - 1, (int)Math.Floor(y1 / Step - 0.5f));
            for (int i = i0; i <= i1; i++)
                for (int j = j0; j <= j1; j++)
                    if (f(i, j)) return true;
            return false;
        }
    }
}
