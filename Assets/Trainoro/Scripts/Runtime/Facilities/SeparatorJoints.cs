using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// BUILD-008: makes separator lines read as one barrier. Every 1.5 m separator has its own posts at both ends, so a
    /// straight line showed double posts at each joint and corners stayed 25 cm open on both sides. This adds, as one
    /// combined mesh in the separators' own three materials (+3 draw calls for the whole hall):
    /// <list type="bullet">
    /// <item>a joint post with a base where two separators meet in line;</item>
    /// <item>a corner post plus two short filler panels where two separators meet at a right angle.</item>
    /// </list>
    /// REGION-001 (performance): the separators themselves are drawn from one merged mesh too, one draw per material
    /// (worn ones have their own). Their own renderers only stop drawing: picking, NavMesh and wear work as before.
    /// Visual only: walking, NavMesh and the build rules are unchanged (the 25 cm corner gaps were too narrow to walk
    /// through anyway). Rebuilt when the layout changes; the 1 m walkway gaps stay open.
    /// </summary>
    public sealed class SeparatorJoints : MonoBehaviour
    {
        const float Half = 0.75f;          // separator half length
        const float Height = 0.75f;        // top of the rail
        const float SameEnd = 0.05f;       // ends this close meet in line
        const float CornerReach = 0.45f;   // perpendicular ends this close form a corner (measured: 0.35)

        TrainingHallView _hall;
        MeshFilter _filter;
        MeshRenderer _renderer;
        Mesh _mesh;
        bool _dirty = true;

        readonly List<Vector3> _v = new List<Vector3>();
        readonly List<Vector3> _n = new List<Vector3>();
        readonly List<int>[] _tris = { new List<int>(), new List<int>(), new List<int>() }; // Rubber, Barrier, White

        public static SeparatorJoints For(TrainingHallView hall)
        {
            var j = hall.GetComponent<SeparatorJoints>();
            if (j == null) { j = hall.gameObject.AddComponent<SeparatorJoints>(); j._hall = hall; }
            return j;
        }

        public void MarkDirty() => _dirty = true;

        void LateUpdate()
        {
            if (!_dirty || _hall == null || _hall.State == null) return;
            _dirty = false;
            Rebuild();
        }

        struct End { public Vector3 p, outward, side; public int owner; }

        void Rebuild()
        {
            var ends = new List<End>();
            if (_merged == null) _merged = new MergedMesh("SeparatorsMerged", transform, false);
            _merged.Begin();
            Material[] mats = null;
            int owner = 0;
            foreach (var item in _hall.State.Layout.Items)
            {
                if (item.Definition.category != EquipmentCategory.Separator) continue;
                var view = _hall.GetItemView(item.Id);
                if (view == null || !view.activeInHierarchy) continue; // e.g. hidden while being moved
                if (mats == null) mats = MaterialsOf(view);
                Collect(view);
                var t = view.transform;
                var dir = FlatDir(t.right);
                var centre = OnFloor(t.position);
                ends.Add(new End { p = centre + dir * Half, outward = dir, side = FlatDir(t.forward), owner = owner });
                ends.Add(new End { p = centre - dir * Half, outward = -dir, side = FlatDir(t.forward), owner = owner });
                owner++;
            }

            _v.Clear(); _n.Clear();
            foreach (var l in _tris) l.Clear();
            var used = new bool[ends.Count];
            for (int i = 0; i < ends.Count; i++)
            {
                if (used[i]) continue;
                for (int j = i + 1; j < ends.Count; j++)
                {
                    if (used[j] || ends[i].owner == ends[j].owner) continue;
                    var a = ends[i]; var b = ends[j];
                    float dist = (a.p - b.p).magnitude;
                    bool inline = Mathf.Abs(Vector3.Dot(a.outward, b.outward)) > 0.9f;
                    if (inline && dist <= SameEnd)
                    {
                        Post((a.p + b.p) * 0.5f);
                        used[i] = used[j] = true;
                        break;
                    }
                    if (!inline && dist <= CornerReach)
                    {
                        // Corner: where the two lines cross, each end continues to it with a short filler panel.
                        float ta = Vector3.Dot(b.p - a.p, a.outward);
                        float tb = Vector3.Dot(a.p - b.p, b.outward);
                        // On this grid one separator usually stops 25 cm short of the other's line while the other
                        // already reaches 25 cm past the crossing (t = +0.25 / −0.25): only the short side needs a filler.
                        if (ta < -0.01f && tb < -0.01f) continue; // both run past the crossing: already closed
                        var corner = a.p + a.outward * ta;
                        if (ta > 0.02f) Panel(a.p, a.outward, ta, a.side);
                        if (tb > 0.02f) Panel(b.p, b.outward, tb, b.side);
                        Post(corner);
                        used[i] = used[j] = true;
                        break;
                    }
                }
            }
            Apply(mats);
            _merged.Apply();
        }

        // ---------------------------------------------------------------- The separators as one mesh

        MergedMesh _merged;
        readonly List<MeshRenderer> _found = new List<MeshRenderer>();

        /// <summary>Takes a separator's parts into the merged mesh; a new one draws itself until it has popped up.</summary>
        void Collect(GameObject view)
        {
            bool popping = view.TryGetComponent<PlacePop>(out _);
            view.GetComponentsInChildren(false, _found);
            foreach (var r in _found) if (popping) r.forceRenderingOff = false; else _merged.Add(r);
        }

        /// <summary>KI-127: frees the meshes while another hall is shown.</summary>
        public void Clear()
        {
            _merged?.Clear();
            if (_mesh != null) _mesh.Clear();
            _dirty = true;
        }

        void OnDestroy()
        {
            _merged?.Clear();
            if (_mesh != null) Destroy(_mesh);
        }

        static Vector3 FlatDir(Vector3 v) => new Vector3(v.x, 0f, v.z).normalized;
        Vector3 OnFloor(Vector3 p) => new Vector3(p.x, _hall.FloorPlane.ClosestPointOnPlane(p).y, p.z);

        static Material[] MaterialsOf(GameObject view)
        {
            Material rubber = null, fabric = null, white = null;
            foreach (var r in view.GetComponentsInChildren<MeshRenderer>(true))
                foreach (var worn in r.sharedMaterials)
                {
                    var m = WearLook.Original(worn); // joints don't copy one separator's wear
                    if (m == null) continue;
                    if (rubber == null && m.name.StartsWith("Rubber")) rubber = m;
                    else if (fabric == null && (m.name.StartsWith("Barrier") || m.name.StartsWith("CourtBarrier"))) fabric = m;
                    else if (white == null && m.name.StartsWith("White")) white = m;
                }
            return new[] { rubber, fabric, white };
        }

        // ---------------------------------------------------------------- Geometry (world space; the root sits at the origin)

        void Post(Vector3 p)
        {
            Box(0, p + Vector3.up * (Height / 2f), Vector3.right, Vector3.forward, new Vector3(0.05f, Height, 0.05f));       // post
            Box(0, p + Vector3.up * 0.0125f, Vector3.right, Vector3.forward, new Vector3(0.14f, 0.025f, 0.14f));             // base plate
        }

        /// <summary>A short separator panel from <paramref name="from"/> along <paramref name="dir"/> (same layers as the model).</summary>
        void Panel(Vector3 from, Vector3 dir, float length, Vector3 side)
        {
            var c = from + dir * (length / 2f);
            Box(0, c + Vector3.up * (Height - 0.01f), dir, side, new Vector3(length, 0.02f, 0.02f));     // top rail
            Box(1, c + Vector3.up * 0.395f, dir, side, new Vector3(length, 0.668f, 0.008f));             // fabric
            Box(2, c + Vector3.up * 0.62f, dir, side, new Vector3(length, 0.045f, 0.012f));              // print band
        }

        void Box(int sub, Vector3 centre, Vector3 xAxis, Vector3 zAxis, Vector3 size)
        {
            var x = xAxis.normalized * (size.x / 2f);
            var y = Vector3.up * (size.y / 2f);
            var z = zAxis.normalized * (size.z / 2f);
            Face(sub, centre + x, x.normalized, y, z);  Face(sub, centre - x, -x.normalized, y, -z);
            Face(sub, centre + y, Vector3.up, z, x);    Face(sub, centre - y, Vector3.down, x, z);
            Face(sub, centre + z, z.normalized, x, y);  Face(sub, centre - z, -z.normalized, y, x);
        }

        void Face(int sub, Vector3 c, Vector3 normal, Vector3 u, Vector3 v)
        {
            int i = _v.Count;
            _v.Add(c - u - v); _v.Add(c - u + v); _v.Add(c + u + v); _v.Add(c + u - v);
            for (int k = 0; k < 4; k++) _n.Add(normal);
            // Wind so the face points along its normal.
            if (Vector3.Dot(Vector3.Cross(_v[i + 1] - _v[i], _v[i + 2] - _v[i]), normal) >= 0f)
                _tris[sub].AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            else
                _tris[sub].AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
        }

        void Apply(Material[] mats)
        {
            if (_mesh == null)
            {
                _mesh = new Mesh { name = "SeparatorJoints" };
                var go = new GameObject("SeparatorJoints");
                go.transform.SetParent(transform, false);
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                go.transform.localScale = Vector3.one;
                _filter = go.AddComponent<MeshFilter>();
                _renderer = go.AddComponent<MeshRenderer>();
                _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // like the separators (mobile)
                _filter.sharedMesh = _mesh;
            }
            _mesh.Clear();
            bool any = _v.Count > 0 && mats != null;
            _renderer.enabled = any;
            if (!any) return;
            _mesh.SetVertices(_v);
            _mesh.SetNormals(_n);
            _mesh.subMeshCount = 3;
            for (int s = 0; s < 3; s++) _mesh.SetTriangles(_tris[s], s);
            _mesh.RecalculateBounds();
            _renderer.sharedMaterials = mats;
            // World-space geometry under a child of the hall: undo the hall's transform once.
            _filter.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        }
    }
}
