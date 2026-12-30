using System.Collections.Generic;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// LIFE-001: where cars drive and park and where people come on foot, for every place (metres, x and z of the place, read
    /// off the built sites from above). The part near the building isn't here: <see cref="WayToDoor"/> finds it, because
    /// the player's rooms stand differently in every club.
    /// </summary>
    public sealed class ArrivalRoutes
    {
        public sealed class Bay
        {
            /// <summary>The parked car's centre, and where its nose points (0 = north, 90 = east).</summary>
            public Vector2 at; public float yaw;
            /// <summary>From the road's end to in front of the bay, and from there back to a road's end.</summary>
            public Vector2[] come, go;
            /// <summary>Reverses out of the bay first (car parks); false: pulls away from the kerb forwards.</summary>
            public bool backsOut;
            /// <summary>On foot from the car towards the building.</summary>
            public Vector2[] walk;
        }

        public readonly List<Bay> Bays = new List<Bay>();
        /// <summary>Ways in on foot, from the edge of the place.</summary>
        public readonly List<Vector2[]> Foot = new List<Vector2[]>();

        /// <summary>Lamp posts and tree trunks on the pavement: people walk round them.</summary>
        public readonly List<Vector2> Posts = new List<Vector2>();

        static Vector2 V(float x, float z) => new Vector2(x, z);
        static Vector2[] P(params float[] xz)
        {
            var p = new Vector2[xz.Length / 2];
            for (int i = 0; i < p.Length; i++) p[i] = V(xz[i * 2], xz[i * 2 + 1]);
            return p;
        }

        ArrivalRoutes Walk(params float[] xz) { Foot.Add(P(xz)); return this; }

        ArrivalRoutes Post(float x, float z, int count = 1, float stepX = 0f, float stepZ = 0f)
        {
            for (int i = 0; i < count; i++) Posts.Add(V(x + i * stepX, z + i * stepZ));
            return this;
        }

        /// <summary>A bay at a car-park aisle.</summary>
        ArrivalRoutes Park(float x, float z, float yaw, Vector2[] come, Vector2[] go, Vector2[] walk)
        {
            Bays.Add(new Bay { at = V(x, z), yaw = yaw, come = come, go = go, backsOut = true, walk = walk });
            return this;
        }

        /// <summary>
        /// Along the kerb of a road that runs north–south, in the lane next to the pavement (nose south), or east–west (nose
        /// east). <paramref name="drive"/>: the line cars drive on, past the parked ones; <paramref name="kerb"/>: the middle of a parked car.
        /// </summary>
        ArrivalRoutes Kerb(bool northSouth, float kerb, float drive, float pavement, float from, float to, float[] places, params float[] walk)
        {
            foreach (float a in places)
            {
                float step = northSouth ? -1f : 1f;
                Vector2 At(float across, float along) => northSouth ? V(across, along) : V(along, across);
                var way = new List<Vector2> { At(pavement, a - step * 0.5f) };
                way.AddRange(P(walk));
                Bays.Add(new Bay
                {
                    at = At(kerb, a), yaw = northSouth ? 180f : 90f,
                    come = new[] { At(drive, from), At(drive, a - step * 9f), At(kerb, a - step * 3.5f) },
                    go = new[] { At(kerb, a + step * 3.5f), At(drive, a + step * 9f), At(drive, to) },
                    walk = way.ToArray(),
                });
            }
            return this;
        }

        static ArrivalRoutes Home()
        {
            var r = new ArrivalRoutes().Walk(-74f, -15.5f, -52f, -16.9f, -29.2f, -16.9f, -28.4f, -12.6f).Walk(54f, -15.3f, 26f, -15.3f, -20f, -15.3f, -28f, -12.8f);
            // Free bays of the east row; between the benches and the bike rack at the edge of the square.
            foreach (var (z, walk) in new[] { (-6.25f, P(-30.2f, -6.25f, -28.8f, -5.9f)), (1.25f, P(-30.2f, 1.2f, -28.8f, 0.3f)),
                                              (6.25f, P(-30.2f, 6.4f, -29.9f, 7.2f, -28.2f, 7.2f)), (8.75f, P(-30.2f, 8.6f, -28.2f, 7.3f)) })
                r.Park(-33.5f, z, 90f, P(-74f, -18.4f, -45f, -18.4f, -40f, -15f, -39.5f, z), P(-38.5f, -15f, -43f, -20.6f, -74f, -20.6f), walk);
            return r;
        }

        static ArrivalRoutes Suburb()
        {
            var r = new ArrivalRoutes().Walk(-32.4f, 60f, -32.4f, 1f, -28f, 0f).Walk(-32.4f, -60f, -32.4f, -1.4f, -27f, -1.4f);
            // Not in the car park: a lamp post stands in the middle of its narrow aisle.
            return r.Kerb(true, -35f, -37.3f, -32.4f, 60f, -60f, new[] { 12f, 3f, -7f }, -32.4f, -0.4f, -27.5f, -0.8f).Post(-32.7f, -58f, 8, 0f, 17f);
        }

        static ArrivalRoutes Arena()
        {
            var r = new ArrivalRoutes().Walk(-39.4f, 58f, -39.4f, 1f, -33.5f, -1.5f).Walk(-39.4f, -58f, -39.4f, -1.6f, -33f, -1.6f);
            // The aisle's lamp posts stand at z = −30.1: past them on the near side.
            foreach (float x in new[] { -25f, -19.6f, -11.5f })
                r.Park(x, -24.5f, 0f, P(-45.6f, 60f, -45.6f, -24f, -41f, -28.5f, x, -28.5f), P(-41f, -28.5f, -45.6f, -34f, -45.6f, -60f), P(x, -18.6f));
            return r;
        }

        static ArrivalRoutes Crown()
        {
            var r = new ArrivalRoutes().Walk(-53f, 58f, -53f, 6.2f, -42f, 6.2f, -38.5f, 3f).Walk(-53f, -58f, -53f, -6.2f, -42f, -6.2f, -38.5f, -5f);
            // Each on its own side of the arch and the fountain.
            r.Kerb(true, -55.2f, -57.6f, -53f, 60f, -60f, new[] { 14f }, -53f, 6.2f, -42f, 6.2f, -38.5f, 3f);
            r.Kerb(true, -55.2f, -57.6f, -53f, 60f, -60f, new[] { -9f }, -53f, -6.2f, -42f, -6.2f, -38.5f, -5f);
            r.Park(-20f, -35.7f, 180f, P(-57.6f, 60f, -57.6f, -28f, -53f, -34f, -34f, -31f, -20f, -31f), P(-34f, -31f, -53f, -34f, -57.6f, -39f, -57.6f, -60f), P(-24.6f, -30.8f, -24.6f, -20.5f));
            return r;
        }

        static readonly Dictionary<string, ArrivalRoutes> All = new Dictionary<string, ArrivalRoutes>
        {
            ["home"] = Home(),
            ["village_Small"] = new ArrivalRoutes().Post(-60f, -15.8f, 6, 20f).Post(-27.6f, -8f).Walk(-78f, -15.6f, -27f, -15.6f, -26.6f, -5f, -23.5f, 0f).Walk(58f, -15.6f, -25f, -15.6f, -26.6f, -5f, -23.5f, 0f)
                .Kerb(false, -17.9f, -20.1f, -15.7f, -78f, 58f, new[] { -33f, -12f }, -26f, -15.6f, -26.6f, -5f, -23.5f, 0f),
            ["village_Medium"] = new ArrivalRoutes().Post(-39f, 8.6f).Walk(-39.2f, 58f, -39.2f, 1f, -28f, 0.4f).Walk(-39.2f, -58f, -39.2f, -1f, -28f, -0.4f)
                .Park(-31.4f, 5.1f, 0f, P(-41.2f, 60f, -41.2f, 5f, -37.5f, 0.6f, -32.4f, 0.2f), P(-37.5f, 0.2f, -41.2f, -5f, -41.2f, -60f), P(-29.6f, 1.4f, -27.4f, 0.4f))
                .Park(-31.4f, -5.8f, 180f, P(-41.2f, 60f, -41.2f, 5f, -37.5f, 0.6f, -32.4f, 0.2f), P(-37.5f, 0.2f, -41.2f, -5f, -41.2f, -60f), P(-29.6f, -1.2f, -27.4f, -0.4f)),
            ["smalltown_Small"] = new ArrivalRoutes().Post(-47.8f, -52f, 8, 0f, 15f).Walk(-48f, 58f, -48f, 5.4f, -23f, 5.2f).Walk(-48f, -58f, -48f, -5.4f, -25f, -5.2f, -21.6f, -1.4f, -19.8f, -1.4f)
                .Kerb(true, -50f, -52.6f, -48f, 60f, -60f, new[] { 14f, 5f, -4f }, -46.8f, 5.4f, -23f, 5.2f),
            ["smalltown_Medium"] = new ArrivalRoutes().Post(-30.3f, -14.6f, 6, 0f, 15f).Post(-19.1f, -17.7f, 6, 15f).Walk(-30.4f, 58f, -30.4f, -1.2f, -27f, -1.2f).Walk(-30.4f, -58f, -30.4f, -1.4f, -27f, -1.4f).Walk(56f, -17.7f, -27f, -17.7f, -30.4f, -14f, -30.4f, -1.4f, -27f, -1.4f)
                .Kerb(true, -32.5f, -35f, -30.4f, 60f, -60f, new[] { 20f, 0f, -8f }, -30.4f, -1.2f, -27f, -1.2f),
            ["suburb_Medium"] = Suburb(),
            ["suburb_Large"] = Arena(),
            ["unitown_Medium"] = new ArrivalRoutes().Post(-26.4f, -20f, 4, 0f, 13.3f).Post(-55.4f, -20f).Walk(-74f, -20f, -29.6f, -19.6f, -29.6f, -1f, -26.6f, -1f).Walk(58f, -20f, -27f, -19.8f, -29.6f, -18f, -29.6f, -1f, -26.6f, -1f).Walk(-37f, 58f, -36.5f, 45f, -41f, 25f, -30f, 20f, -29.6f, 0f, -26.6f, -1f)
                .Kerb(false, -22f, -24f, -20.2f, -74f, 58f, new[] { -36f, -12f, -3f }, -29.6f, -19.4f, -29.6f, -1f, -26.6f, -1f),
            ["unitown_Large"] = new ArrivalRoutes().Walk(-40.4f, 58f, -40.4f, 0f, -33f, -1f).Walk(-40.4f, -58f, -40.4f, -2f, -33f, -2f)
                .Kerb(true, -43f, -45.4f, -40.6f, 60f, -60f, new[] { 8f, -1f, -10f }, -40.4f, -1f, -33f, -1f),
            ["city_Medium"] = new ArrivalRoutes().Post(-31.7f, -50f, 8, 0f, 15f).Walk(-31.4f, 58f, -31.4f, -0.6f, -27f, -0.6f).Walk(-31.4f, -58f, -31.4f, -1f, -27f, -1f)
                .Kerb(true, -34.4f, -36.9f, -31.8f, 60f, -60f, new[] { 18f, 4f, -15f }, -31.4f, -0.8f, -27f, -0.8f),
            ["city_Large"] = new ArrivalRoutes().Post(-37.7f, -20f, 6, 0f, 15f).Walk(-37.4f, 58f, -37.4f, -1f, -33f, -1f).Walk(-37.4f, -58f, -37.4f, -2f, -33f, -2f)
                .Kerb(true, -40.7f, -43.2f, -38f, 60f, -60f, new[] { 20f, 3f, -16f }, -37.4f, -1.5f, -33f, -1.5f),
            ["crownbay_Grand"] = Crown(),
        };

        /// <summary>The routes of a built site (null: none). The first hall is <c>home</c>.</summary>
        public static ArrivalRoutes Of(string site, Simulation.HallSize size) =>
            site == null || site == "home" ? All["home"] : All.TryGetValue(site + "_" + size, out var r) ? r : null;

        public static IEnumerable<string> Keys => All.Keys;
        public static ArrivalRoutes ByKey(string key) => All[key];

        /// <summary>A path with its corners cut round (<paramref name="radius"/> m before and after each).</summary>
        public static List<Vector3> Rounded(IReadOnlyList<Vector3> p, float radius)
        {
            var o = new List<Vector3>();
            for (int i = 0; i < p.Count; i++)
            {
                if (i == 0 || i == p.Count - 1) { o.Add(p[i]); continue; }
                Vector3 a = p[i - 1] - p[i], b = p[i + 1] - p[i];
                float r = Mathf.Min(radius, a.magnitude * 0.5f, b.magnitude * 0.5f);
                if (r < 0.05f) { o.Add(p[i]); continue; }
                Vector3 from = p[i] + a.normalized * r, to = p[i] + b.normalized * r;
                for (int k = 0; k <= 6; k++)
                {
                    float t = k / 6f;
                    o.Add((1 - t) * (1 - t) * from + 2 * t * (1 - t) * p[i] + t * t * to);
                }
            }
            return o;
        }

        /// <summary>
        /// Out of the car at the side, and round it if the way leads off on its other side. <paramref name="side"/>: +1 the
        /// car's right, −1 its left. Ends before <paramref name="next"/>.
        /// </summary>
        public static void RoundTheCar(List<Vector2> path, Vector2 car, float yaw, float side, Vector2 next)
        {
            const float Beside = 1.2f, End = 2.7f;
            float a = yaw * Mathf.Deg2Rad;
            Vector2 fwd = new Vector2(Mathf.Sin(a), Mathf.Cos(a)), right = new Vector2(fwd.y, -fwd.x);
            Vector2 W(float x, float z) => car + right * x + fwd * z;
            var d = next - car;
            float nx = Vector2.Dot(d, right), nz = Vector2.Dot(d, fwd);
            path.Add(W(side * Beside, 0.3f)); // the front door
            if (nx * side >= Beside - 0.3f) return; // on this side already
            float end = nz >= 0f ? End : -End;
            path.Add(W(side * Beside, end));
            if (Mathf.Abs(nz) < End) path.Add(W(-side * Beside, end)); // beside the car on the far side
        }
    }

    /// <summary>
    /// LIFE-001: the way on foot round the club's buildings to its street door, whatever rooms stand there. Half-metre squares,
    /// flooded once from the door; every start then only follows its trail back.
    /// </summary>
    public sealed class WayToDoor
    {
        const float Cell = 0.5f, Clearance = 0.45f;
        readonly Rect _area;
        readonly int _w, _h;
        readonly bool[] _solid;
        readonly int[] _next; // the square nearer to the door; −1 = never reached
        readonly Vector2 _door;

        /// <param name="door">A free point outside, in front of the street door.</param>
        public WayToDoor(Rect area, IReadOnlyList<Rect> buildings, Vector2 door)
        {
            _area = area; _door = door;
            _w = Mathf.CeilToInt(area.width / Cell); _h = Mathf.CeilToInt(area.height / Cell);
            _solid = new bool[_w * _h]; _next = new int[_w * _h];
            for (int y = 0; y < _h; y++)
                for (int x = 0; x < _w; x++)
                {
                    var c = Centre(y * _w + x);
                    foreach (var b in buildings)
                        if (c.x > b.xMin - Clearance && c.x < b.xMax + Clearance && c.y > b.yMin - Clearance && c.y < b.yMax + Clearance) { _solid[y * _w + x] = true; break; }
                }
            Flood();
        }

        Vector2 Centre(int i) => new Vector2(_area.xMin + (i % _w + 0.5f) * Cell, _area.yMin + (i / _w + 0.5f) * Cell);
        int Index(Vector2 p)
        {
            int x = Mathf.Clamp(Mathf.FloorToInt((p.x - _area.xMin) / Cell), 0, _w - 1), y = Mathf.Clamp(Mathf.FloorToInt((p.y - _area.yMin) / Cell), 0, _h - 1);
            return y * _w + x;
        }

        void Flood()
        {
            var cost = new float[_next.Length];
            for (int i = 0; i < _next.Length; i++) { _next[i] = -1; cost[i] = float.MaxValue; }
            int start = Index(_door);
            _solid[start] = false; _next[start] = start; cost[start] = 0f;
            var open = new Queue<int>(); open.Enqueue(start);
            while (open.Count > 0) // costs only ever get smaller: ends
            {
                int i = open.Dequeue(), x = i % _w, y = i / _w;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (dx == 0 && dy == 0 || nx < 0 || ny < 0 || nx >= _w || ny >= _h) continue;
                        int n = ny * _w + nx;
                        if (_solid[n] || dx != 0 && dy != 0 && (_solid[y * _w + nx] || _solid[ny * _w + x])) continue;
                        float c = cost[i] + (dx != 0 && dy != 0 ? 1.41421f : 1f);
                        if (c >= cost[n] - 0.001f) continue;
                        cost[n] = c; _next[n] = i; open.Enqueue(n);
                    }
            }
        }

        public bool Blocked(Vector2 p) => _area.Contains(p) && _solid[Index(p)];

        /// <summary>From <paramref name="start"/> to the door point, corners only (both ends included). Null: no way.</summary>
        public List<Vector2> From(Vector2 start)
        {
            int i = Index(start);
            if (_next[i] < 0) return null;
            var trail = new List<Vector2> { start };
            for (int guard = 0; _next[i] != i && guard < _next.Length; guard++) { trail.Add(Centre(i)); i = _next[i]; }
            trail.Add(_door);
            var way = new List<Vector2> { start }; // pull the string tight
            int at = 0;
            while (at < trail.Count - 1)
            {
                int far = at + 1;
                for (int k = trail.Count - 1; k > at + 1; k--) if (Clear(trail[at], trail[k])) { far = k; break; }
                way.Add(trail[far]); at = far;
            }
            return way;
        }

        bool Clear(Vector2 a, Vector2 b)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / 0.2f));
            for (int i = 1; i < n; i++) if (Blocked(Vector2.Lerp(a, b, i / (float)n))) return false;
            return true;
        }
    }
}
