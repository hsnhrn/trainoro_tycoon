using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    /// <summary>MATCH-007: who visits an arena as a spectator.</summary>
    public sealed class ArenaVisit
    {
        public WatchTicket ticket;
        public string home, away;
        public int homeId, awayId;
        public ClubEmblemDesign homeLogo, awayLogo;
        /// <summary>Squad players who come along.</summary>
        public List<string> squad = new List<string>();
        public ClubEmblemDesign OurFlag => ticket.ForHome ? homeLogo : awayLogo;
    }

    /// <summary>
    /// MATCH-007: the spectator's own seats in an arena, made while the visit lasts (the arena scenes stay as they are): a small
    /// stand on the coach's side, or a row of chairs at the barrier. You look at the court, the crowd and the scoreboard.
    /// </summary>
    public sealed class WatchSeats : MonoBehaviour
    {
        public struct View { public string name; public Vector3 from, at; }

        const float Pitch = 0.62f, SeatHeight = 0.42f;

        /// <summary>Yours is the first; then your squad's, to your right.</summary>
        public readonly List<Transform> mine = new List<Transform>();
        /// <summary>Places for a few more spectators.</summary>
        public readonly List<Transform> others = new List<Transform>();
        public readonly List<View> views = new List<View>();

        readonly List<Object> _made = new List<Object>();
        readonly List<Vector3> _v = new List<Vector3>(), _n = new List<Vector3>();
        readonly List<int> _t = new List<int>();

        public static WatchSeats Create(ArenaInfo info, WatchSeat seat)
        {
            var go = new GameObject("WatchSeats");
            go.transform.SetParent(info.transform, false);
            go.transform.position = info.Centre;
            var s = go.AddComponent<WatchSeats>();
            if (seat == WatchSeat.Court) s.AtTheCourt(); else s.Stand();
            return s;
        }

        void AtTheCourt()
        {
            const float z = -4.35f;
            for (int k = 0; k < 4; k++) mine.Add(Chair(new Vector3(-0.5f + Pitch * k, 0f, z)));
            Part("Chairs", new Color(0.12f, 0.24f, 0.55f));
            Look("Your seat", new Vector3(-1.1f, 1.72f, z - 1.45f), new Vector3(0.15f, 0.85f, 0f));
            Look("Behind the table", new Vector3(-6.9f, 1.75f, -1.15f), new Vector3(0.6f, 0.85f, 0.1f));
            Look("From above", new Vector3(0f, 5.5f, -5.7f), new Vector3(0f, 0.5f, 0.25f));
        }

        void Stand()
        {
            const float front = -5.9f, deep = 0.9f, wide = 9f;
            for (int row = 0; row < 2; row++)
            {
                float top = 0.4f * (row + 1);
                Box(new Vector3(0f, top / 2f, front - deep * (row + 0.5f)), new Vector3(wide, top, deep));
            }
            Part("Steps", new Color(0.42f, 0.45f, 0.5f));
            const float y = 0.8f, z = front - deep - 0.5f;
            for (int k = 0; k < 4; k++) mine.Add(Chair(new Vector3(-0.9f + Pitch * k, y, z)));
            foreach (float x in new[] { -3.6f, -2.9f, 3.0f, 3.7f }) others.Add(Chair(new Vector3(x, 0.4f, front - 0.5f)));
            foreach (float x in new[] { -3.3f, 2.4f, 3.9f }) others.Add(Chair(new Vector3(x, y, z)));
            for (int k = -2; k <= 2; k++) Chair(new Vector3(k * Pitch, 0.4f, front - 0.5f), false); // stays free: nobody sits in your view
            Part("Chairs", new Color(0.12f, 0.24f, 0.55f));
            Look("Your seat", new Vector3(-1.45f, y + 1.6f, z - 0.98f), new Vector3(0.1f, 0.7f, 0f));
            Look("From above", new Vector3(0f, 5.5f, -5.7f), new Vector3(0f, 0.5f, 0.25f));
        }

        void Look(string name, Vector3 from, Vector3 at) => views.Add(new View { name = name, from = transform.TransformPoint(from), at = transform.TransformPoint(at) });

        Transform Chair(Vector3 floor, bool place = true)
        {
            Box(floor + new Vector3(0f, SeatHeight, 0f), new Vector3(0.46f, 0.05f, 0.42f));
            Box(floor + new Vector3(0f, SeatHeight + 0.24f, -0.22f), new Vector3(0.46f, 0.38f, 0.05f));
            foreach (float x in new[] { -0.19f, 0.19f }) Box(floor + new Vector3(x, SeatHeight / 2f, -0.02f), new Vector3(0.04f, SeatHeight, 0.34f));
            if (!place) return null;
            var t = new GameObject("Place").transform;
            t.SetParent(transform, false);
            t.localPosition = floor;
            return t;
        }

        void Box(Vector3 c, Vector3 size)
        {
            foreach (var d in new[] { Vector3.up, Vector3.down, Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
            {
                var u = d.y != 0f ? Vector3.forward : Vector3.up; var w = Vector3.Cross(u, d);
                int i = _v.Count;
                foreach (var (x, y) in new[] { (-1f, -1f), (-1f, 1f), (1f, 1f), (1f, -1f) }) { _v.Add(c + Vector3.Scale(d + w * x + u * y, size) / 2f); _n.Add(d); }
                bool cw = Vector3.Dot(Vector3.Cross(_v[i + 1] - _v[i], _v[i + 2] - _v[i]), d) > 0f; // clockwise seen from outside
                _t.AddRange(cw ? new[] { i, i + 1, i + 2, i, i + 2, i + 3 } : new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            }
        }

        /// <summary>What was built so far becomes one object of one colour.</summary>
        void Part(string name, Color color)
        {
            var m = new Mesh { name = name };
            m.SetVertices(_v); m.SetNormals(_n); m.SetTriangles(_t, 0); m.RecalculateBounds();
            var mat = new Material(Resources.Load<Material>("TrophyCup")) { name = name, color = color };
            mat.SetFloat("_Metallic", 0f); mat.SetFloat("_Smoothness", 0.25f);
            _made.Add(m); _made.Add(mat);
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _v.Clear(); _n.Clear(); _t.Clear();
        }

        void OnDestroy() { foreach (var o in _made) Destroy(o); }
    }
}
