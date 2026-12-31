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
        }

        readonly List<Group> _groups = new List<Group>();
        public int Count { get; private set; }

        /// <summary>Puts a figure on each of these seats (numbers in <see cref="ArenaInfo.seats"/>).</summary>
        public static CrowdFigures Create(ArenaInfo info, List<int> seats, Transform parent)
        {
            if (seats.Count == 0 || info.crowdSit.Length == 0 || info.crowdMaterial == null) return null;
            var go = new GameObject("CrowdFigures");
            go.transform.SetParent(parent, false);
            var crowd = go.AddComponent<CrowdFigures>();
            crowd.Count = seats.Count;
            var parts = new Dictionary<int, List<(int seat, int body, int variant, float turn)>>();
            foreach (int s in seats)
            {
                int stand = s < info.seatStand.Length ? info.seatStand[s] : 0, key = stand * Groups + Random.Range(0, Groups);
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
                crowd._groups.Add(g);
            }
            return crowd;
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
                bool busy = Time.time < g.until;
                var mesh = !busy ? g.sit : g.cheers ? g.cheer : Mathf.Repeat(t, 2f * ClapBeat) < ClapBeat ? g.clap : g.sit;
                if (g.filter.sharedMesh != mesh) g.filter.sharedMesh = mesh;
                g.at.localPosition = new Vector3(0.012f * Mathf.Sin(t * 0.9f), busy && g.cheers ? 0.07f * Mathf.Abs(Mathf.Sin(t * 7f)) : 0f, 0f);
            }
        }

        void OnDestroy() { foreach (var g in _groups) { Destroy(g.sit); Destroy(g.clap); Destroy(g.cheer); } }
    }
}
