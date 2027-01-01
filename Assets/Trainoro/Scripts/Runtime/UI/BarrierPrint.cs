using System.Collections.Generic;
using UnityEngine;

namespace Trainoro
{
    /// <summary>BRAND-001: the two Trainoro barrier prints (Resources/Decor/TrainoroBarrier, one above the other; made by ArtSource/ClubItems/barriers).</summary>
    public static class BarrierPrint
    {
        public const string Texture = "Decor/TrainoroBarrier";

        /// <summary>Adds a print that is read from the side <paramref name="normal"/> points to. <paramref name="print"/>: 0 the name, 1 the address.</summary>
        public static void Quad(Vector3 centre, Vector3 normal, float w, float h, int print, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tris)
        {
            var right = Vector3.Cross(Vector3.up, -normal).normalized * (w / 2f);
            var up = Vector3.up * (h / 2f);
            int b = v.Count;
            v.Add(centre - right - up); v.Add(centre - right + up); v.Add(centre + right + up); v.Add(centre + right - up);
            for (int i = 0; i < 4; i++) n.Add(normal);
            const float inset = 0.004f; // no colour of the other print at the edge
            float y0 = (print == 0 ? 0.5f : 0f) + inset, y1 = y0 + 0.5f - 2f * inset;
            uv.Add(new Vector2(0f, y0)); uv.Add(new Vector2(0f, y1)); uv.Add(new Vector2(1f, y1)); uv.Add(new Vector2(1f, y0));
            tris.Add(b); tris.Add(b + 1); tris.Add(b + 2); tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
        }
    }
}
