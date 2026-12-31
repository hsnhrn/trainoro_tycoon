using System.Collections.Generic;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// MATCH-006 step 3: the back rows of a big arena. Figures of about 450 triangles in one mesh per stand and group; a group
    /// sits, claps or cheers together, and neighbours belong to different groups, so it looks like single people.
    /// </summary>
    public sealed class CrowdFigures : MonoBehaviour
    {
        const int Groups = 3, Variants = 8;
        const float ClapBeat = 0.17f;

        sealed class Group
        {
            public Transform at;
            public MeshFilter filter;
            public Mesh sit, clap, cheer;
            public bool cheers;
            public float until, phase;
            /// <summary>MATCH-007: when the wave reaches them, and where they sit (degrees round the court).</summary>
            public float wave = -10f, angle;
        }

        readonly List<Group> _groups = new List<Group>();
        public int Count { get; private set; }

        /// <summary>Puts a figure on each of these seats (numbers in <see cref="ArenaInfo.seats"/>).</summary>
        /// <param name="slices">MATCH-007: parts a stand is cut into from left to right, for a wave (more parts are more draw calls).</param>
        public static CrowdFigures Create(ArenaInfo info, List<int> seats, Transform parent, int slices = 1)
        {
            if (seats.Count == 0 || info.crowdSit.Length == 0 || info.crowdMaterial == null) return null;
            var go = new GameObject("CrowdFigures");
            go.transform.SetParent(parent, false);
            var crowd = go.AddComponent<CrowdFigures>();
            crowd.Count = seats.Count;
            var parts = new Dictionary<int, List<(int seat, int body, int variant, float turn)>>();
            var ends = new Dictionary<int, (float from, float to)>(); // each stand's angles round the court
            if (slices > 1)
                foreach (int s in seats)
                {
                    int stand = StandOf(info, s); float at = Angle(info, info.seats[s].position);
                    ends[stand] = ends.TryGetValue(stand, out var e) ? (Mathf.Min(e.from, at), Mathf.Max(e.to, at)) : (at, at);
                }
            int groups = slices > 1 ? Groups - 1 : Groups;
            foreach (int s in seats)
            {
                int stand = StandOf(info, s), slice = 0;
                if (slices > 1) { var e = ends[stand]; slice = Mathf.Clamp(Mathf.FloorToInt((Angle(info, info.seats[s].position) - e.from) / Mathf.Max(1f, e.to - e.from) * slices), 0, slices - 1); }
                int key = (stand * slices + slice) * groups + Random.Range(0, groups);
                if (!parts.TryGetValue(key, out var list)) parts[key] = list = new List<(int, int, int, float)>();
                list.Add((s, Random.Range(0, info.crowdSit.Length), Random.Range(0, 1 << 15), Random.Range(-14f, 14f)));
            }
            foreach (var part in parts)
            {
                var g = new Group { phase = Random.value * 10f, sit = Merge(info, info.crowdSit, part.Value), clap = Merge(info, info.crowdClap, part.Value), cheer = Merge(info, info.crowdCheer, part.Value) };
                var o = new GameObject("Group_" + part.Key);
                o.transform.SetParent(go.transform, false);
                g.at = o.transform;
                g.filter = o.AddComponent<MeshFilter>();
                g.filter.sharedMesh = g.sit;
                var r = o.AddComponent<MeshRenderer>();
                r.sharedMaterial = info.crowdMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                foreach (var who in part.Value) g.angle += Angle(info, info.seats[who.seat].position) / part.Value.Count;
                crowd._groups.Add(g);
            }
            return crowd;
        }

        static int StandOf(ArenaInfo info, int seat) => seat < info.seatStand.Length ? info.seatStand[seat] : 0;

        /// <summary>A place round the court, clockwise from your side (−180 … 180, 0: opposite you), for the wave.</summary>
        public static float Angle(ArenaInfo info, Vector3 at)
        {
            var p = info.transform.InverseTransformVector(at - info.Centre);
            return Mathf.Atan2(p.x, p.z) * Mathf.Rad2Deg;
        }

        /// <summary>MATCH-007: everybody stands up when the wave passes them: <paramref name="when"/> gives the time for an angle.</summary>
        public void Wave(System.Func<float, float> when) { foreach (var g in _groups) g.wave = when(g.angle); }
        public const float WaveSeconds = 0.9f;

        public (float from, float to) Angles()
        {
            float from = 180f, to = -180f;
            foreach (var g in _groups) { from = Mathf.Min(from, g.angle); to = Mathf.Max(to, g.angle); }
            return (from, to);
        }

        static Mesh Merge(ArenaInfo info, Mesh[] bodies, List<(int seat, int body, int variant, float turn)> who)
        {
            var verts = new List<Vector3>(); var normals = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            var v = new List<Vector3>(); var n = new List<Vector3>(); var u = new List<Vector2>();
            var root = info.transform;
            foreach (var (seat, body, variant, turn) in who)
            {
                var m = bodies[body]; var at = info.seats[seat];
                m.GetVertices(v); m.GetNormals(n); m.GetUVs(0, u);
                var pos = root.InverseTransformPoint(at.position);
                var rot = Quaternion.Inverse(root.rotation) * at.rotation * Quaternion.Euler(0f, turn, 0f);
                int first = verts.Count;
                for (int i = 0; i < v.Count; i++)
                {
                    verts.Add(pos + rot * v[i]); normals.Add(rot * n[i]);
                    // The palette has a column for each part of the body and a row for each colour; every part has its own.
                    int part = Mathf.FloorToInt(u[i].x * 8f);
                    uvs.Add(new Vector2(u[i].x, ((variant >> (part * 3) & (Variants - 1)) + 0.5f) / Variants));
                }
                foreach (int t in m.triangles) tris.Add(first + t);
            }
            var mesh = new Mesh { name = "Crowd", indexFormat = verts.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.SetVertices(verts); mesh.SetNormals(normals); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        /// <summary>About this share of the figures claps or cheers.</summary>
        public void React(bool cheer, float seconds, float share)
        {
            foreach (var g in _groups)
            {
                if (Time.time < g.until || Random.value >= share) continue;
                g.cheers = cheer;
                g.until = Time.time + seconds * Random.Range(0.8f, 1.2f);
            }
        }

        void Update()
        {
            foreach (var g in _groups)
            {
                float t = Time.time + g.phase;
                float up = (Time.time - g.wave) / WaveSeconds;
                bool wave = up > 0f && up < 1f;
                bool busy = Time.time < g.until;
                var mesh = wave ? g.cheer : !busy ? g.sit : g.cheers ? g.cheer : Mathf.Repeat(t, 2f * ClapBeat) < ClapBeat ? g.clap : g.sit;
                if (g.filter.sharedMesh != mesh) g.filter.sharedMesh = mesh;
                g.at.localPosition = new Vector3(0.012f * Mathf.Sin(t * 0.9f), wave ? 0.38f * Mathf.Sin(up * Mathf.PI) : busy && g.cheers ? 0.07f * Mathf.Abs(Mathf.Sin(t * 7f)) : 0f, 0f);
            }
        }

        void OnDestroy() { foreach (var g in _groups) { Destroy(g.sit); Destroy(g.clap); Destroy(g.cheer); } }
    }
}
