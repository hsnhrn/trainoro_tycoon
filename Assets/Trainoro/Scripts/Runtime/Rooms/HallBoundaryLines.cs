using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEngine;
using UnityEngine.Rendering;

namespace Trainoro
{
    /// <summary>
    /// KI-074: the hall's floor boundary line (0.6 m in from each wall, baked by the site builder) breaks in front of the
    /// player's hall doors; drawn straight past them, it read as a bar across the doorway. A wall with hall doors gets
    /// its baked line hidden and redrawn here in pieces.
    /// </summary>
    public sealed class HallBoundaryLines : MonoBehaviour
    {
        [Tooltip("Baked lines, in PlotSide order: West, South, North, East.")]
        public Renderer[] lines = new Renderer[4];
        /// <summary>Clear floor either side of a door's opening (m): as wide as the line's inset from the wall, so the
        /// doorway seen at an angle stays clear and the break reads as the door's own entrance.</summary>
        const float DoorMargin = 0.6f;

        GameObject _cut;
        Mesh _mesh;

        /// <summary>Hides the baked line on walls with hall doors and draws it with a gap at each door.
        /// <paramref name="doors"/>: wall, the door's centre in world space, the opening's width.</summary>
        public void Cut(IReadOnlyList<(PlotSide wall, Vector3 centre, float width)> doors)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            Material mat = null;
            for (int i = 0; i < lines.Length; i++)
            {
                var r = lines[i];
                if (r == null) continue;
                var gaps = new List<(float a, float b)>();
                bool alongX = (PlotSide)i == PlotSide.South || (PlotSide)i == PlotSide.North;
                if (doors != null)
                    foreach (var (wall, centre, width) in doors)
                    {
                        if ((int)wall != i) continue;
                        var c = transform.InverseTransformPoint(centre);
                        float m = (alongX ? c.x : c.z), hw = width / 2f + DoorMargin;
                        gaps.Add((m - hw, m + hw));
                    }
                r.enabled = gaps.Count == 0;
                if (gaps.Count == 0) continue;
                mat = r.sharedMaterial;

                // The baked line's box, in this transform's space (the lines are its children, unrotated).
                var lt = r.transform;
                var p = lt.localPosition; var s = lt.localScale;
                float top = p.y + s.y / 2f + 0.0005f;
                float half = (alongX ? s.x : s.z) / 2f, across = (alongX ? s.z : s.x) / 2f;
                float along0 = alongX ? p.x : p.z, side = alongX ? p.z : p.x;
                gaps.Sort((x, y) => x.a.CompareTo(y.a));
                float from = along0 - half, end = along0 + half;
                foreach (var (a, b) in gaps)
                {
                    if (a > from) Strip(from, Mathf.Min(a, end));
                    from = Mathf.Max(from, b);
                }
                if (from < end) Strip(from, end);

                void Strip(float s0, float s1)
                {
                    if (s1 - s0 < 0.01f) return;
                    int v = verts.Count;
                    if (alongX)
                    {
                        verts.Add(new Vector3(s0, top, side - across)); verts.Add(new Vector3(s0, top, side + across));
                        verts.Add(new Vector3(s1, top, side + across)); verts.Add(new Vector3(s1, top, side - across));
                    }
                    else
                    {
                        verts.Add(new Vector3(side - across, top, s0)); verts.Add(new Vector3(side - across, top, s1));
                        verts.Add(new Vector3(side + across, top, s1)); verts.Add(new Vector3(side + across, top, s0));
                    }
                    tris.Add(v); tris.Add(v + 1); tris.Add(v + 2); tris.Add(v); tris.Add(v + 2); tris.Add(v + 3);
                }
            }

            if (verts.Count == 0)
            {
                if (_cut != null) _cut.SetActive(false);
                return;
            }
            if (_cut == null)
            {
                _cut = new GameObject("BoundaryLines_Cut");
                _cut.transform.SetParent(transform, false);
                _mesh = new Mesh { name = "BoundaryLines_Cut" };
                _cut.AddComponent<MeshFilter>().sharedMesh = _mesh;
                var mr = _cut.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }
            _cut.SetActive(true);
            _cut.GetComponent<MeshRenderer>().sharedMaterial = mat;
            _mesh.Clear();
            _mesh.SetVertices(verts);
            _mesh.SetTriangles(tris, 0);
            var normals = new Vector3[verts.Count];
            for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
            _mesh.normals = normals;
            _mesh.uv = new Vector2[verts.Count];
            _mesh.RecalculateBounds();
        }

        void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
        }
    }
}
