using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEngine;
using UnityEngine.Rendering;

namespace Trainoro
{
    /// <summary>
    /// KEEP-001: the rooms' keep-free floor, seen. Red patches: floor a rule needs free but furniture, a wall or the room's
    /// edge is in it (a door's 1 m, the ways into a café counter's aisle, where staff stand, café table sides, a staff seat's
    /// front); the furniture in the way gets a red frame. Green patches: the same floor where it is free, shown only while
    /// the rooms editor is open, so a working club stays clean. Built from <see cref="RoomLayout.KeepFreeZones"/> after
    /// every room rebuild: one mesh per colour (2 draw calls, no shadows), nothing per frame.
    /// </summary>
    [RequireComponent(typeof(RoomsView))]
    public sealed class KeepFreeOverlay : MonoBehaviour
    {
        const float Lift = 0.025f, FrameW = 0.06f;

        RoomsView _rooms;
        RoomsUI _ui;
        MeshRenderer _red, _green;
        Mesh _redMesh, _greenMesh;
        float _nextUiCheck;
        int _stamp; // WARN-001: the hall floor as drawn

        void Awake() => _rooms = GetComponent<RoomsView>();

        void OnEnable()
        {
            if (_rooms == null) _rooms = GetComponent<RoomsView>();
            _rooms.Rebuilt += OnRebuilt;
            OnRebuilt(_rooms);
        }

        void OnDisable()
        {
            if (_rooms != null) _rooms.Rebuilt -= OnRebuilt;
        }

        void OnDestroy()
        {
            if (_redMesh != null) Destroy(_redMesh);
            if (_greenMesh != null) Destroy(_greenMesh);
        }

        void Update()
        {
            if (_green == null || Time.unscaledTime < _nextUiCheck) return;
            _nextUiCheck = Time.unscaledTime + 0.25f;
            if (_ui == null) _ui = FindFirstObjectByType<RoomsUI>();
            bool editing = _ui != null && _ui.IsOpen;
            if (_green.enabled != editing) _green.enabled = editing;
            var hall = _rooms.View != null ? _rooms.View.State : null;
            if (hall != null && hall.HallStamp != _stamp) OnRebuilt(_rooms); // WARN-001: something moved in front of a hall door
        }

        void OnRebuilt(RoomsView view)
        {
            var state = view != null && view.View != null ? view.View.State : null;
            if (!Ensure()) return;
            var red = new Quads();
            var green = new Quads();
            if (state != null)
                foreach (var layout in state.RoomLayouts)
                    foreach (var room in layout.Rooms)
                    {
                        if (!room.IsBuilt) continue;
                        var framed = new HashSet<int>();
                        _redCells.Clear(); _greenCells.Clear();
                        foreach (var z in layout.KeepFreeZones(room))
                        {
                            Cells(z.Blocked ? _redCells : _greenCells, room, z.Cells);
                            if (!z.Blocked) continue;
                            foreach (var id in z.Blockers)
                            {
                                if (!framed.Add(id)) continue;
                                var item = room.Furniture.Find(id);
                                if (item != null) Frame(red, view, room, item.Rect);
                            }
                        }
                        _greenCells.ExceptWith(_redCells); // red wins where a free patch and a blocked one meet
                        Runs(red, view, room, _redCells);
                        Runs(green, view, room, _greenCells);
                    }
            if (state != null) { _stamp = state.HallStamp; HallFronts(red, view, state); }
            red.Fill(_redMesh);
            green.Fill(_greenMesh);
            _red.enabled = red.Count > 0;
            _nextUiCheck = 0f;
        }

        /// <summary>The two renderers, with the build mode's ghost materials (they ship in the build).</summary>
        bool Ensure()
        {
            if (_red != null) return true;
            var build = FindFirstObjectByType<BuildModeController>();
            if (build == null) return false;
            _redMesh = new Mesh { name = "KeepFree_Red" };
            _greenMesh = new Mesh { name = "KeepFree_Green" };
            _red = Renderer("KeepFree_Blocked", _redMesh, build.GhostMaterial(0));
            _green = Renderer("KeepFree_Free", _greenMesh, build.ZoneMaterial(SpaceTier.Optimal));
            _green.enabled = false;
            return true;
        }

        MeshRenderer Renderer(string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        readonly HashSet<Vector2Int> _redCells = new HashSet<Vector2Int>(), _greenCells = new HashSet<Vector2Int>();

        /// <summary>A patch's cells inside the room's furniture grid (cells past a wall are not drawn); overlaps count once.</summary>
        static void Cells(HashSet<Vector2Int> set, Room room, GridRect c)
        {
            int x0 = Mathf.Max(0, c.x), y0 = Mathf.Max(0, c.y);
            int x1 = Mathf.Min(room.Furniture.Width, c.XMax), y1 = Mathf.Min(room.Furniture.Depth, c.YMax);
            for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++) set.Add(new Vector2Int(x, y));
        }

        /// <summary>The cells as one quad per run along each row: one even colour, however many patches overlap.</summary>
        static void Runs(Quads q, RoomsView view, Room room, HashSet<Vector2Int> cells)
        {
            int w = room.Furniture.Width, d = room.Furniture.Depth;
            for (int y = 0; y < d; y++)
                for (int x = 0; x < w; x++)
                {
                    if (!cells.Contains(new Vector2Int(x, y))) continue;
                    int end = x + 1;
                    while (end < w && cells.Contains(new Vector2Int(end, y))) end++;
                    q.Add(view.RoomCellPoint(room, x, y) + Vector3.up * Lift, view.RoomCellPoint(room, end, y + 1) + Vector3.up * Lift);
                    x = end;
                }
        }

        /// <summary>WARN-001: the hall floor in front of a hall door, red while something is in it, with a frame round what stands there.</summary>
        static void HallFronts(Quads q, RoomsView view, FacilityState state)
        {
            var origin = view.View.gridOrigin;
            Vector3 At(float x, float y, float lift) => new Vector3(origin.x + x * HallLayout.CellSize, lift, origin.z + y * HallLayout.CellSize);
            var framed = new HashSet<int>();
            foreach (var layout in state.RoomLayouts)
                foreach (var o in layout.Openings)
                {
                    if (!o.IsDoor || !layout.LeadsToHall(o) || layout.HallSideFree == null || layout.HallSideFree(o)) continue;
                    layout.RoomsOf(o, out var a, out var b);
                    if ((a == null || !a.IsBuilt) && (b == null || !b.IsBuilt)) continue;
                    var z = state.HallFrontOf(layout, o);
                    if (z.IsEmpty) continue;
                    q.Add(At(z.x, z.y, Lift), At(z.XMax, z.YMax, Lift));
                    foreach (var i in state.Layout.Items)
                    {
                        var r = i.Rect;
                        if (!r.Overlaps(z) || !framed.Add(i.Id)) continue;
                        Vector3 c = At(r.x, r.y, Lift + 0.005f), d = At(r.XMax, r.YMax, Lift + 0.005f);
                        q.Add(c, new Vector3(d.x, c.y, c.z + FrameW)); q.Add(new Vector3(c.x, c.y, d.z - FrameW), d);
                        q.Add(new Vector3(c.x, c.y, c.z + FrameW), new Vector3(c.x + FrameW, c.y, d.z - FrameW));
                        q.Add(new Vector3(d.x - FrameW, c.y, c.z + FrameW), new Vector3(d.x, c.y, d.z - FrameW));
                    }
                }
        }

        /// <summary>A red frame round a piece of furniture standing where it shouldn't.</summary>
        static void Frame(Quads q, RoomsView view, Room room, GridRect r)
        {
            var a = view.RoomCellPoint(room, r.x, r.y) + Vector3.up * (Lift + 0.005f);
            var b = view.RoomCellPoint(room, r.XMax, r.YMax) + Vector3.up * (Lift + 0.005f);
            q.Add(a, new Vector3(b.x, a.y, a.z + FrameW));
            q.Add(new Vector3(a.x, a.y, b.z - FrameW), b);
            q.Add(new Vector3(a.x, a.y, a.z + FrameW), new Vector3(a.x + FrameW, a.y, b.z - FrameW));
            q.Add(new Vector3(b.x - FrameW, a.y, a.z + FrameW), new Vector3(b.x, a.y, b.z - FrameW));
        }

        /// <summary>Flat floor quads (min / max corners), facing up.</summary>
        sealed class Quads
        {
            readonly List<Vector3> _v = new List<Vector3>();
            readonly List<int> _t = new List<int>();
            public int Count => _v.Count / 4;

            public void Add(Vector3 min, Vector3 max)
            {
                int i = _v.Count;
                float y = min.y;
                _v.Add(new Vector3(min.x, y, min.z));
                _v.Add(new Vector3(min.x, y, max.z));
                _v.Add(new Vector3(max.x, y, max.z));
                _v.Add(new Vector3(max.x, y, min.z));
                _t.Add(i); _t.Add(i + 1); _t.Add(i + 2);
                _t.Add(i); _t.Add(i + 2); _t.Add(i + 3);
            }

            public void Fill(Mesh m)
            {
                m.Clear();
                m.SetVertices(_v);
                m.SetTriangles(_t, 0);
                var n = new Vector3[_v.Count];
                for (int k = 0; k < n.Length; k++) n[k] = Vector3.up;
                m.normals = n;
                m.RecalculateBounds();
            }
        }
    }
}
