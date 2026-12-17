using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// CAM-001: white icons for the camera buttons (turn left / right, home), drawn once at runtime: the static
    /// Liberation Sans atlas has no such glyphs. 64 × 64, 4 × 4 supersampled.
    /// </summary>
    public static class CameraIcons
    {
        const int Size = 64;
        static Sprite _turnLeft, _turnRight, _home;

        /// <summary>A circular arrow, turning clockwise or anticlockwise (seen on screen).</summary>
        public static Sprite Turn(bool clockwise)
        {
            var kit = UIKit.Icon(clockwise ? "turn_right" : "turn_left"); // UI-003: the ART-019 icon when present
            if (kit != null) return kit;
            if (clockwise) return _turnRight != null ? _turnRight : (_turnRight = Make("Clockwise", TurnShape));
            return _turnLeft != null ? _turnLeft : (_turnLeft = Make("Anticlockwise", (x, y) => TurnShape(Size - x, y)));
        }

        public static Sprite Home() => UIKit.Icon("home_view") ?? (_home != null ? _home : (_home = Make("Home", HomeShape)));

        static Sprite _walker, _overview, _disc;

        /// <summary>CAM-002: a filled circle (the touch stick's base and knob).</summary>
        public static Sprite Disc() => _disc != null ? _disc : (_disc = Make("Disc", (x, y) => (x - 32f) * (x - 32f) + (y - 32f) * (y - 32f) <= 31f * 31f));

        /// <summary>CAM-002: a walking figure (switch to walk mode).</summary>
        public static Sprite Walker() => UIKit.Icon("walk") ?? (_walker != null ? _walker : (_walker = Make("Walker", WalkerShape)));

        /// <summary>CAM-002: the floor seen from above with an arrow down onto it (back to the tycoon view).</summary>
        public static Sprite Overview() => UIKit.Icon("overview") ?? (_overview != null ? _overview : (_overview = Make("Overview", OverviewShape)));

        static Sprite _spanner;

        /// <summary>MAINT-001: a spanner (worn equipment marker).</summary>
        public static Sprite Spanner() => _spanner != null ? _spanner : (_spanner = Make("Spanner", SpannerShape));

        static bool SpannerShape(float x, float y)
        {
            var p = new Vector2(x, y);
            var head = new Vector2(43f, 43f);
            float r = (p - head).magnitude;
            bool jaw = r <= 13f && r >= 0f;
            // the open mouth: a slot from the head's centre out to the upper right
            var u = new Vector2(0.7071f, 0.7071f);
            var d = p - head;
            bool mouth = Vector2.Dot(d, u) > -2f && Mathf.Abs(Cross(u, d)) < 5f;
            if (jaw && !mouth) return true;
            return Seg(p, new Vector2(12f, 12f), new Vector2(36f, 36f)) <= 5.5f; // handle
        }

        delegate bool Shape(float x, float y);

        static Sprite Make(string name, Shape inside)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { name = "CameraIcon_" + name, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    int hits = 0;
                    for (int sy = 0; sy < 4; sy++)
                        for (int sx = 0; sx < 4; sx++)
                            if (inside(x + (sx + 0.5f) / 4f, y + (sy + 0.5f) / 4f)) hits++;
                    px[y * Size + x] = new Color32(255, 255, 255, (byte)(hits * 255 / 16));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f);
        }

        // A clockwise arrow: an arc round the centre from 20° (right) down round the bottom to 120° (upper left), with
        // the arrowhead at the 120° end pointing on, clockwise, into the gap at the top. Mirrored for anticlockwise.
        static bool TurnShape(float x, float y)
        {
            const float cx = 32f, cy = 30f, r = 19f, w = 6f;
            float dx = x - cx, dy = y - cy;
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            float a = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg; // −180..180, 0 = right, 90 = up
            if (a < 0f) a += 360f;
            bool arc = Mathf.Abs(d - r) <= w * 0.5f && (a >= 120f || a <= 20f);
            if (arc) return true;
            float ea = 120f * Mathf.Deg2Rad;
            var end = new Vector2(cx + Mathf.Cos(ea) * r, cy + Mathf.Sin(ea) * r);
            var tangent = new Vector2(Mathf.Sin(ea), -Mathf.Cos(ea)); // clockwise tangent: the way the arc goes on
            var normal = new Vector2(Mathf.Cos(ea), Mathf.Sin(ea));
            var tip = end + tangent * 11f;
            var b1 = end + normal * 10f;
            var b2 = end - normal * 10f;
            return InTriangle(new Vector2(x, y), tip, b1, b2);
        }

        static bool HomeShape(float x, float y)
        {
            var p = new Vector2(x, y);
            bool roof = InTriangle(p, new Vector2(8f, 32f), new Vector2(56f, 32f), new Vector2(32f, 56f));
            bool body = x >= 16f && x <= 48f && y >= 8f && y <= 33f;
            bool door = x >= 27f && x <= 37f && y >= 8f && y <= 23f;
            return roof || (body && !door);
        }

        static bool WalkerShape(float x, float y)
        {
            var p = new Vector2(x, y);
            if ((p - new Vector2(35f, 53f)).sqrMagnitude <= 6.5f * 6.5f) return true; // head
            const float w = 3.4f; // half the limb thickness
            return Seg(p, new Vector2(33f, 43f), new Vector2(28f, 26f)) <= w + 0.8f  // body
                || Seg(p, new Vector2(28f, 26f), new Vector2(19f, 8f)) <= w      // back leg
                || Seg(p, new Vector2(28f, 26f), new Vector2(36f, 17f)) <= w     // front thigh
                || Seg(p, new Vector2(36f, 17f), new Vector2(38f, 6f)) <= w      // front shin
                || Seg(p, new Vector2(32f, 40f), new Vector2(22f, 31f)) <= w     // back arm
                || Seg(p, new Vector2(32f, 40f), new Vector2(42f, 33f)) <= w;    // front arm
        }

        static bool OverviewShape(float x, float y)
        {
            var p = new Vector2(x, y);
            // The floor: a diamond outline.
            float d = Mathf.Abs(x - 32f) / 26f + Mathf.Abs(y - 20f) / 13f;
            bool floor = d <= 1f && d >= 0.72f;
            bool stem = x >= 29f && x <= 35f && y >= 44f && y <= 60f;
            bool head = InTriangle(p, new Vector2(21f, 46f), new Vector2(43f, 46f), new Vector2(32f, 31f));
            return floor || stem || head;
        }

        static float Seg(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * t)).magnitude;
        }

        static bool InTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float s1 = Cross(b - a, p - a), s2 = Cross(c - b, p - b), s3 = Cross(a - c, p - c);
            bool neg = s1 < 0f || s2 < 0f || s3 < 0f, pos = s1 > 0f || s2 > 0f || s3 > 0f;
            return !(neg && pos);
        }

        static float Cross(Vector2 u, Vector2 v) => u.x * v.y - u.y * v.x;
    }
}
