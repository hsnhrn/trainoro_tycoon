using TMPro;
using Trainoro.Simulation;
using UnityEngine;
using UnityEngine.UI;
using static Trainoro.UIKit;

namespace Trainoro
{
    /// <summary>TRAIN-001: a player's 13 attributes as a spider chart, drawn as one mesh.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RadarChart : MaskableGraphic
    {
        static readonly Color Ground = new Color(0f, 0.03f, 0.12f, 0.55f), Line = new Color(0.55f, 0.72f, 1f, 0.28f), Rim = new Color(0.55f, 0.72f, 1f, 0.6f);
        readonly float[] _values = new float[Attributes.Count], _most = new float[Attributes.Count];
        float _edge; // room around the chart for the names

        /// <summary>A chart at a fixed place of a card; with <paramref name="names"/> each corner has its name and value.</summary>
        public static RadarChart At(Transform parent, Athlete p, float x, float y, float w, float h, bool names)
        {
            var rt = NewRect("Radar", parent);
            Place(rt, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -y), new Vector2(w, h));
            var r = rt.gameObject.AddComponent<RadarChart>();
            r.raycastTarget = false;
            r._edge = names ? 52f : 4f;
            for (int i = 0; i < Attributes.Count; i++)
            {
                r._values[i] = p[(PlayerAttribute)i] / 100f;
                r._most[i] = Mathf.Max(r._values[i], p.Ceiling((PlayerAttribute)i) / 100f);
            }
            if (names) r.Names(p, w, h);
            return r;
        }

        void Names(Athlete p, float w, float h)
        {
            var best = p.Strongest; var weak = p.Weakest;
            float radius = Mathf.Min(w, h) * 0.5f - _edge;
            for (int i = 0; i < Attributes.Count; i++)
            {
                var a = (PlayerAttribute)i; var d = Direction(i);
                var t = SingleLine(Txt("Name", transform, 19, TextAnchor.MiddleCenter, FontStyle.Bold, a == best ? Positive : a == weak ? Warning : ArcadeKit.OnBlue));
                t.text = $"{Attributes.Name(a)}  {p[a]:0}";
                const float tw = 190f, th = 28f;
                // Beside the corner: to the left and right the text starts there, above and below it is centred.
                t.alignment = d.x > 0.1f ? TextAlignmentOptions.MidlineLeft : d.x < -0.1f ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.Midline;
                float pivot = d.x > 0.1f ? 0f : d.x < -0.1f ? 1f : 0.5f;
                Place(t.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(pivot, 0.5f), d * (radius + 14f) + new Vector2(0f, d.y * 8f), new Vector2(tw, th));
            }
        }

        static Vector2 Direction(int i)
        {
            float a = Mathf.PI * 2f * i / Attributes.Count;
            return new Vector2(Mathf.Sin(a), Mathf.Cos(a));
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = GetPixelAdjustedRect();
            Vector2 c = r.center;
            float radius = Mathf.Min(r.width, r.height) * 0.5f - _edge;
            if (radius <= 4f) return;
            Fan(vh, c, radius, null, Ground);
            Fan(vh, c, radius, _most, new Color(1f, 1f, 1f, 0.10f)); // what can still be learned
            bool large = radius > 90f;
            for (int ring = 1; ring <= 4; ring++) if (large || ring % 2 == 0) Ring(vh, c, radius * ring / 4f, null, ring == 4 ? Rim : Line, large ? 1.5f : 1.2f);
            if (large) for (int i = 0; i < Attributes.Count; i++) Segment(vh, c, c + Direction(i) * radius, Line, 1.5f);
            var fill = Accent; fill.a = 0.5f;
            Fan(vh, c, radius, _values, fill);
            Ring(vh, c, radius, _values, Gold, large ? 4f : 2.5f);
            if (!large) return;
            for (int i = 0; i < Attributes.Count; i++) Diamond(vh, c + Direction(i) * (radius * _values[i]), 7f, Gold);
        }

        void Fan(VertexHelper vh, Vector2 c, float radius, float[] share, Color color)
        {
            color *= this.color;
            int at = vh.currentVertCount, n = Attributes.Count;
            vh.AddVert(c, color, Vector4.zero);
            for (int i = 0; i < n; i++) vh.AddVert(c + Direction(i) * (radius * (share == null ? 1f : share[i])), color, Vector4.zero);
            for (int i = 0; i < n; i++) vh.AddTriangle(at, at + 1 + i, at + 1 + (i + 1) % n);
        }

        void Ring(VertexHelper vh, Vector2 c, float radius, float[] share, Color color, float width)
        {
            int n = Attributes.Count;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Segment(vh, c + Direction(i) * (radius * (share == null ? 1f : share[i])), c + Direction(j) * (radius * (share == null ? 1f : share[j])), color, width);
            }
        }

        void Segment(VertexHelper vh, Vector2 a, Vector2 b, Color color, float width)
        {
            var d = b - a;
            if (d.sqrMagnitude < 0.01f) return;
            var side = new Vector2(-d.y, d.x).normalized * (width * 0.5f);
            Quad(vh, a - side, a + side, b + side, b - side, color);
        }

        void Diamond(VertexHelper vh, Vector2 c, float s, Color color) =>
            Quad(vh, c + new Vector2(-s, 0f), c + new Vector2(0f, s), c + new Vector2(s, 0f), c + new Vector2(0f, -s), color);

        void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color)
        {
            color *= this.color;
            int at = vh.currentVertCount;
            vh.AddVert(a, color, Vector4.zero); vh.AddVert(b, color, Vector4.zero); vh.AddVert(c, color, Vector4.zero); vh.AddVert(d, color, Vector4.zero);
            vh.AddTriangle(at, at + 1, at + 2); vh.AddTriangle(at, at + 2, at + 3);
        }
    }

    /// <summary>TRAIN-001: a value over time as one line.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class LineChart : MaskableGraphic
    {
        Vector2[] _points; // 0–1

        public static void At(Transform parent, System.Collections.Generic.List<int> days, System.Collections.Generic.List<float> values, float x, float y, float w, float h, out float low, out float high)
        {
            low = float.MaxValue; high = float.MinValue;
            foreach (float v in values) { low = Mathf.Min(low, v); high = Mathf.Max(high, v); }
            low = Mathf.Max(0f, Mathf.Floor(low / 5f) * 5f); high = Mathf.Max(low + 5f, Mathf.Ceil(high / 5f) * 5f);
            var rt = NewRect("Line", parent);
            Place(rt, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -y), new Vector2(w, h));
            var c = rt.gameObject.AddComponent<LineChart>();
            c.raycastTarget = false;
            int n = values.Count; float from = days[0], all = Mathf.Max(1f, days[n - 1] - days[0]);
            c._points = new Vector2[n];
            for (int i = 0; i < n; i++) c._points[i] = new Vector2((days[i] - from) / all, (values[i] - low) / (high - low));
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = GetPixelAdjustedRect();
            void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color col)
            {
                int at = vh.currentVertCount;
                vh.AddVert(a, col, Vector4.zero); vh.AddVert(b, col, Vector4.zero); vh.AddVert(c, col, Vector4.zero); vh.AddVert(d, col, Vector4.zero);
                vh.AddTriangle(at, at + 1, at + 2); vh.AddTriangle(at, at + 2, at + 3);
            }
            Quad(r.min, new Vector2(r.xMin, r.yMax), r.max, new Vector2(r.xMax, r.yMin), new Color(0f, 0.03f, 0.12f, 0.55f));
            for (int i = 1; i < 5; i++) { float y = r.yMin + r.height * i / 5f; Quad(new Vector2(r.xMin, y), new Vector2(r.xMin, y + 1.5f), new Vector2(r.xMax, y + 1.5f), new Vector2(r.xMax, y), new Color(0.55f, 0.72f, 1f, 0.2f)); }
            if (_points == null) return;
            Vector2 P(int i) => new Vector2(r.xMin + 6f + _points[i].x * (r.width - 12f), r.yMin + 6f + _points[i].y * (r.height - 12f));
            var fill = Accent; fill.a = 0.25f;
            for (int i = 0; i + 1 < _points.Length; i++)
            {
                Vector2 a = P(i), b = P(i + 1);
                Quad(new Vector2(a.x, r.yMin), a, b, new Vector2(b.x, r.yMin), fill);
                var d = b - a; if (d.sqrMagnitude < 0.01f) continue;
                var side = new Vector2(-d.y, d.x).normalized * 2f;
                Quad(a - side, a + side, b + side, b - side, Gold);
            }
            var last = P(_points.Length - 1);
            Quad(last + new Vector2(-8f, 0f), last + new Vector2(0f, 8f), last + new Vector2(8f, 0f), last + new Vector2(0f, -8f), Gold);
        }
    }
}
