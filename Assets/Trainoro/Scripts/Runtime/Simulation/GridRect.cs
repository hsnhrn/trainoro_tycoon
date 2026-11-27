using System;

namespace Trainoro.Simulation
{
    /// <summary>Axis-aligned rectangle of grid cells: x/y = min corner, w/h = size in cells. Zero size = empty.</summary>
    [Serializable]
    public struct GridRect : IEquatable<GridRect>
    {
        public int x, y, w, h;

        public GridRect(int x, int y, int w, int h)
        {
            this.x = x; this.y = y; this.w = w; this.h = h;
        }

        public int XMax => x + w;
        public int YMax => y + h;
        public bool IsEmpty => w <= 0 || h <= 0;

        /// <summary>True when the rectangles share area (touching edges do not overlap).</summary>
        public bool Overlaps(GridRect o) =>
            !IsEmpty && !o.IsEmpty && x < o.XMax && o.x < XMax && y < o.YMax && o.y < YMax;

        public bool IsInside(int width, int depth) => x >= 0 && y >= 0 && XMax <= width && YMax <= depth;

        public bool Equals(GridRect o) => x == o.x && y == o.y && w == o.w && h == o.h;
        public override bool Equals(object obj) => obj is GridRect o && Equals(o);
        public override int GetHashCode() => ((x * 397 ^ y) * 397 ^ w) * 397 ^ h;
        public override string ToString() => $"({x},{y} {w}x{h})";
    }
}
