using System;
using System.Collections.Generic;
using TMPro;
using Trainoro.Simulation;
using UnityEngine;
using UnityEngine.Rendering;

namespace Trainoro
{
    /// <summary>
    /// ROOM-001/002: draws the rooms on a hall's building plot (sits next to the <see cref="TrainingHallView"/>). Rebuilds
    /// everything when the rooms change: each room's floor finish and wall colour, partitions and outer walls with the
    /// player's doors and windows, roofs, the placed furniture, name plates, colliders for the people's NavMesh and their
    /// markers (from the furniture of rooms that work). The result lives under "Annex" with the same marker paths
    /// as the old fixed annex (EntrancePoint, ChangingRoom/Seat_* · Locker_*, Foyer/Wait_*), so the people logic is unchanged.
    /// Outer walls and roofs join the façade's "Club" wing, so they cut away like the hall's.
    /// </summary>
    [RequireComponent(typeof(TrainingHallView))]
    public sealed class RoomsView : MonoBehaviour
    {
        public const string RootName = "Annex";

        public RoomKit kit;
        [Tooltip("Optional: this site's façade / roof / wall / floor look (else the kit's).")]
        public Material facadeOverride, roofOverride, wallOverride, floorOverride;
        [Tooltip("Height of the partitions between rooms (lower than the outer walls, so the camera sees in).")]
        public float partitionHeight = 2.6f;

        [Header("ROOM-003: the hall's wall towards the plot (built here, with the hall doors)")]
        [Tooltip("On once the baked wall was taken out of the scene (Trainoro → Rooms → Open Hall Wall Towards The Plot).")]
        public bool buildHallWall;
        public Material hallWallMaterial, hallWainscotMaterial, hallSkirtingMaterial;
        public float hallHeight = 6f, hallParapetTop = 6.6f, hallWainscotTop = 1.2f, hallSkirtingTop = 0.1f;
        [Tooltip("Holes in the hall's inner face for fittings that stay baked (x = centre z, y = width, z = bottom, w = top): the vent grilles.")]
        public List<Vector4> hallWallVents = new List<Vector4> { new Vector4(-4f, 0.9f, 4.72f, 5.28f), new Vector4(4f, 0.9f, 4.72f, 5.28f) };

        /// <summary>Raised after the rooms were rebuilt (the people re-bake their NavMesh).</summary>
        public event Action<RoomsView> Rebuilt;

        public TrainingHallView View { get; private set; }
        public RoomLayout Rooms => View != null && View.State != null ? View.State.Rooms : null;
        /// <summary>ROOM-003: rooms on the hall floor (null: none possible).</summary>
        public RoomLayout HallRooms => View != null && View.State != null ? View.State.HallRooms : null;

        /// <summary>The layout the UI works in (plot or hall floor): the cell / plot queries use its grid.</summary>
        public RoomLayout Zone { get; set; }

        /// <summary>Hall-local x / z of the hall floor's room grid origin.</summary>
        public Vector2 HallOrigin => new Vector2(View.gridOrigin.x, View.gridOrigin.z);

        Vector2 OriginOf(RoomLayout l) => l != null && l.Plot.inHall ? HallOrigin : View.plotOrigin;
        Vector2 OriginOf(Room r) => r != null && r.Id > RoomLayout.HallIdBase ? HallOrigin : View.plotOrigin;
        Vector2 ZoneOrigin => Zone != null ? OriginOf(Zone) : View.plotOrigin;

        const float OuterT = 0.25f, PartitionT = 0.12f, StubH = 1.2f;
        const float StreetDoorTop = 2.5f, InnerDoorTop = 2.1f, WindowSill = 0.9f, WindowTop = 2.1f, OpeningInset = 0.1f, FrameW = 0.05f;
        const float HallDoorW = 1.8f, HallDoorTop = 2.56f, BuildingWallH = 1f;

        RoomLayout _subscribed, _subscribedHall;
        Vector2 _origin;
        bool _hallPass;
        bool _dirty;
        readonly List<Mesh> _meshes = new List<Mesh>();
        FacadeCutaway _facade;

        void Awake() => View = GetComponent<TrainingHallView>();

        void OnEnable()
        {
            if (View == null) View = GetComponent<TrainingHallView>();
            View.Rebound += OnRebound;
            if (View.State != null) OnRebound(View.State);
        }

        void OnDisable()
        {
            if (View != null) View.Rebound -= OnRebound;
            Subscribe(null);
            SubscribeHall(null);
        }

        void OnDestroy() => FreeMeshes();

        void OnRebound(FacilityState state)
        {
            Subscribe(state != null ? state.Rooms : null);
            SubscribeHall(state != null ? state.HallRooms : null);
            Zone = state != null ? state.Rooms : null;
            Rebuild();
        }

        void Subscribe(RoomLayout rooms)
        {
            if (_subscribed == rooms) return;
            if (_subscribed != null) _subscribed.Changed -= MarkDirty;
            _subscribed = rooms;
            if (_subscribed != null) _subscribed.Changed += MarkDirty;
        }

        void SubscribeHall(RoomLayout rooms)
        {
            if (_subscribedHall == rooms) return;
            if (_subscribedHall != null) _subscribedHall.Changed -= MarkDirty;
            _subscribedHall = rooms;
            if (_subscribedHall != null) _subscribedHall.Changed += MarkDirty;
        }

        void MarkDirty() => _dirty = true;

        void LateUpdate()
        {
            if (!_dirty) return;
            Rebuild();
        }

        /// <summary>Hall-local x / z of cell (x, y) of the layout being built (the plot, or the hall floor's room grid).
        /// On the hall floor, the grid's edge lines (0 and width / depth) move out to the hall's real walls, which stand
        /// <see cref="HallMargin"/> beyond the grid: rooms and walls there meet the hall's wall instead of stopping short.</summary>
        Vector2 P(float x, float y) => _origin + new Vector2(Edge(x, _edgeW), Edge(y, _edgeD));
        float Edge(float u, int n) => !_hallPass ? u : u <= 0f ? u - HallMargin : u >= n ? u + HallMargin : u;
        int _edgeW, _edgeD;
        Transform _visits;
        readonly List<(float at, int length)> _plotHallDoors = new List<(float, int)>(); // hall-floor y of the plot's hall doors
        const float HallMargin = 0.5f; // TrainingHallBuilder: gridOrigin = hall inner corner + 0.5 m

        Material Facade => facadeOverride != null ? facadeOverride : kit != null ? kit.facade : null;
        Material Roof => roofOverride != null ? roofOverride : kit != null ? kit.roof : null;
        Material Wall => wallOverride != null ? wallOverride : kit != null ? kit.interiorWall : null;
        Material WallOf(Room r) => kit != null && kit.wallColours != null && kit.wallColours.Count > 0 ? kit.WallColour(r.Wall) : Wall;
        Material FloorOf(Room r) => kit != null && kit.floorFinishes != null && kit.floorFinishes.Count > 0 ? kit.FloorFinish(r.Floor)
                                  : floorOverride != null ? floorOverride : kit != null ? kit.floor : null;
        Material Frame => kit != null && kit.doorFrame != null ? kit.doorFrame : kit != null ? kit.metal : null;

        // ---------------------------------------------------------------- Build

        /// <summary>Rebuilds the rooms now (normally the frame after a change).</summary>
        public void Rebuild()
        {
            _dirty = false;
            var old = transform.Find(RootName);
            if (old != null) { old.name = RootName + "_Old"; old.gameObject.SetActive(false); Destroy(old.gameObject); }
            FreeMeshes();
            _origin = View.plotOrigin;
            _hallPass = false;
            var rooms = Rooms;
            if (_facade == null) _facade = FindFacade();
            if (rooms == null || kit == null)
            {
                _facade?.SetRuntimeParts("Club", null, null, null, null);
                Rebuilt?.Invoke(this);
                return;
            }

            var root = new GameObject(RootName).transform;
            root.SetParent(transform, false);
            var visual = Child("Visual", root);
            var colliders = Child("Colliders", root);
            var changing = Child("ChangingRoom", root);
            var foyer = Child("Foyer", root);
            _visits = Child("RoomSpots", root); // ROOM-006: café seats, gym, physio, office, showers
            var facadeRoot = Child("Facade", root);

            var inside = new RoomMeshes();
            var closed = new RoomMeshes();
            var full = new Dictionary<PlotSide, RoomMeshes>();
            var stub = new Dictionary<PlotSide, RoomMeshes>();
            var sideCentre = new Dictionary<PlotSide, (Vector3 sum, int n)>();
            foreach (PlotSide s in Enum.GetValues(typeof(PlotSide))) { full[s] = new RoomMeshes(); stub[s] = new RoomMeshes(); }
            var roofs = new RoomMeshes();

            var plot = rooms.Plot;
            var doors = rooms.Doors();
            var windows = rooms.Windows();
            float hallWallX = View.gridOrigin.x - 0.5f; // the hall's inner west wall

            // Who owns each plot cell.
            var owner = Owners(rooms);

            int index = 0;
            foreach (var room in rooms.Rooms)
            {
                var def = rooms.Settings.Find(room.Type);
                bool built = room.IsBuilt;
                float h = built ? (def != null ? def.height : 3.2f) : BuildingWallH;
                var g = room.Rect;
                var a = P(g.x, g.y);
                var b = P(g.XMax, g.YMax);
                var rect = Rect.MinMaxRect(a.x, a.y, b.x, b.y);

                // Floor (top at 0, over the ground / paving), strip by strip of the room's shape.
                FloorStrips(room, built, inside, 0.002f);

                BuildSides(room, h, built, plot, owner, doors, windows, hallWallX, inside, closed, full, stub, sideCentre, colliders);

                if (built)
                {
                    // Roof over each square metre, past the walls where the room ends.
                    float y = h + 0.1f + 0.002f * index;
                    for (int cy = g.y; cy < g.YMax; cy++)
                        for (int cx = g.x; cx < g.XMax; cx++)
                        {
                            if (!room.Contains(cx, cy)) continue;
                            float w0 = room.Contains(cx - 1, cy) ? 0f : OuterT, e0 = room.Contains(cx + 1, cy) ? 0f : OuterT;
                            float s0 = room.Contains(cx, cy - 1) ? 0f : OuterT, n0 = room.Contains(cx, cy + 1) ? 0f : OuterT;
                            var c0 = P(cx, cy); var c1 = P(cx + 1, cy + 1);
                            roofs.Quad(Roof, new Vector3(c0.x - w0, y, c0.y - s0), new Vector3(c1.x + e0, y, c0.y - s0),
                                       new Vector3(c1.x + e0, y, c1.y + n0), new Vector3(c0.x - w0, y, c1.y + n0), Vector3.up);
                        }
                    Furnish(rooms, room, rect, doors, inside, colliders, changing, foyer, root);
                    NamePlate(rooms, room, rect, doors, inside, root);
                }
                index++;
            }

            LooseWalls(rooms, owner, doors, windows, inside, colliders);

            var hallStub = new RoomMeshes();
            if (buildHallWall) BuildHallWall(rooms, plot, doors, owner, hallWallX, inside, closed, hallStub, colliders);

            // Door reveals: floor and sides through the hall wall (façade plane → hall inner wall).
            foreach (var d in doors)
            {
                if (d.otherId != -2) continue;
                float z = P(0, d.at).y, x0 = P(plot.width, 0).x, hw = (d.length - 2f * OpeningInset) / 2f;
                float x1 = hallWallX;
                if (x1 <= x0) break;
                inside.Box(FloorOf(rooms.Find(d.roomId)), new Vector3(x0, -0.1f, z - hw), new Vector3(x1, 0.002f, z + hw));
                inside.Quad(Wall, new Vector3(x0, 0f, z - hw), new Vector3(x1, 0f, z - hw), new Vector3(x1, HallDoorTop, z - hw), new Vector3(x0, HallDoorTop, z - hw), Vector3.forward);
                inside.Quad(Wall, new Vector3(x1, 0f, z + hw), new Vector3(x0, 0f, z + hw), new Vector3(x0, HallDoorTop, z + hw), new Vector3(x1, HallDoorTop, z + hw), Vector3.back);
                inside.Quad(Wall, new Vector3(x0, HallDoorTop, z - hw), new Vector3(x1, HallDoorTop, z - hw), new Vector3(x1, HallDoorTop, z + hw), new Vector3(x0, HallDoorTop, z + hw), Vector3.down);
            }

            // ROOM-003: rooms on the hall floor: thin walls all round (lower, so the camera sees in), no roof or façade.
            var hallRooms = HallRooms;
            if (hallRooms != null && hallRooms.Rooms.Count > 0)
            {
                _origin = HallOrigin;
                _hallPass = true;
                var hp = hallRooms.Plot;
                _edgeW = hp.width; _edgeD = hp.depth;
                // The plot's hall doors open through the hall's west wall: a hall room lining that wall leaves them open.
                _plotHallDoors.Clear();
                foreach (var d in doors)
                    if (d.otherId == -2) _plotHallDoors.Add((View.plotOrigin.y + d.at - HallOrigin.y, d.length));
                var hDoors = hallRooms.Doors();
                var hWindows = hallRooms.Windows();
                var hOwner = Owners(hallRooms);
                foreach (var room in hallRooms.Rooms)
                {
                    bool built = room.IsBuilt;
                    float h = built ? partitionHeight : BuildingWallH;
                    var g = room.Rect;
                    // Furniture and plates use the room's own grid (not stretched to the hall's walls).
                    var a = _origin + new Vector2(g.x, g.y);
                    var b = _origin + new Vector2(g.XMax, g.YMax);
                    var rect = Rect.MinMaxRect(a.x, a.y, b.x, b.y);
                    FloorStrips(room, built, inside, 0.004f);
                    BuildSides(room, h, built, hp, hOwner, hDoors, hWindows, hallWallX, inside, closed, full, stub, sideCentre, colliders);
                    if (built)
                    {
                        Furnish(hallRooms, room, rect, hDoors, inside, colliders, changing, foyer, root);
                        NamePlate(hallRooms, room, rect, hDoors, inside, root);
                    }
                }
                LooseWalls(hallRooms, hOwner, hDoors, hWindows, inside, colliders);
                _origin = View.plotOrigin;
                _hallPass = false;
            }

            Keep(inside.Save(visual, "Rooms"));
            var closedR = Keep(closed.Save(facadeRoot, "Closed"));
            var roofR = Keep(roofs.Save(facadeRoot, "Roof"));
            var panels = new List<FacadeCutaway.Panel>();
            var space = _facade != null ? _facade.transform : transform;
            foreach (PlotSide s in Enum.GetValues(typeof(PlotSide)))
            {
                if (full[s].IsEmpty) continue;
                var fr = Keep(full[s].Save(facadeRoot, $"Full_{s}"));
                var sr = Keep(stub[s].Save(facadeRoot, $"Stub_{s}", false));
                var c = sideCentre.TryGetValue(s, out var acc) && acc.n > 0 ? acc.sum / acc.n : Vector3.zero;
                var normal = -Inward(s);
                // A side may need several renderers (one per material): one panel each, sharing normal and centre.
                int n = Mathf.Max(fr.Count, sr.Count);
                for (int i = 0; i < n; i++)
                    panels.Add(new FacadeCutaway.Panel
                    {
                        cap = i < fr.Count ? fr[i] : null,
                        stub = i < sr.Count ? sr[i] : null,
                        normal = space.InverseTransformDirection(transform.TransformDirection(normal)),
                        centre = space.InverseTransformPoint(transform.TransformPoint(c)),
                    });
            }
            if (!hallStub.IsEmpty)
            {
                var x0 = P(plot.width, 0).x;
                foreach (var r in Keep(hallStub.Save(facadeRoot, "Stub_HallWall", false)))
                    panels.Add(new FacadeCutaway.Panel
                    {
                        stub = r,
                        normal = space.InverseTransformDirection(transform.TransformDirection(Vector3.left)),
                        centre = space.InverseTransformPoint(transform.TransformPoint(new Vector3(x0, StubH / 2f, P(0, (plot.hallY0 + plot.hallY1) / 2f).y))),
                    });
            }
            foreach (var r in closedR) r.shadowCastingMode = ShadowCastingMode.On;

            if (_facade != null)
            {
                var pa = P(0, 0); var pb = P(plot.width, plot.depth);
                var w0 = space.InverseTransformPoint(transform.TransformPoint(new Vector3(pa.x - 0.5f, 0f, pa.y - 0.5f)));
                var w1 = space.InverseTransformPoint(transform.TransformPoint(new Vector3(pb.x + 0.5f, 0f, pb.y + 0.5f)));
                var area = Rect.MinMaxRect(Mathf.Min(w0.x, w1.x), Mathf.Min(w0.z, w1.z), Mathf.Max(w0.x, w1.x), Mathf.Max(w0.z, w1.z));
                _facade.SetRuntimeParts("Club", panels, new List<Renderer>(closedR), new List<Renderer>(roofR), area);
            }
            else foreach (var r in roofR) r.enabled = false; // no cutaway here: keep the rooms visible

            Rebuilt?.Invoke(this);
        }

        // ---------------------------------------------------------------- The hall's wall (ROOM-003)

        bool _bakedStubOff;

        /// <summary>
        /// The hall's wall along the plot (its baked one was taken out): the inner face (wall, wainscot, skirting) with a gap
        /// at every hall door and holes for the vent grilles; the façade face (shown while the wing is closed); a low stub
        /// where no room stands in front (shown while it is open and the camera is outside); colliders; door frames.
        /// </summary>
        void BuildHallWall(RoomLayout rooms, RoomPlot plot, List<RoomDoor> doors, Room[,] owner, float hallWallX,
                           RoomMeshes inside, RoomMeshes closed, RoomMeshes stub, Transform colliders)
        {
            float x0 = P(plot.width, 0).x, t = hallWallX - x0; // façade plane → inner face
            if (t <= 0.01f) return;
            float z0 = P(0, plot.hallY0).y, z1 = P(0, plot.hallY1).y;
            Vector3 W(float z, float y, float o) => new Vector3(hallWallX - o, y, z); // o: metres from the inner face towards the plot

            var doorGaps = new List<Gap>();
            foreach (var d in doors)
                if (d.otherId == -2) doorGaps.Add(new Gap { c = P(0, d.at).y, w = d.length - 2f * OpeningInset, top = HallDoorTop });
            var innerGaps = new List<Gap>(doorGaps);
            foreach (var v in hallWallVents) innerGaps.Add(new Gap { c = v.x, w = v.y, bottom = v.z, top = v.w, window = true });

            // Inner face, in its three bands.
            var bands = new[] { (hallSkirtingMaterial, 0f, hallSkirtingTop), (hallWainscotMaterial, hallSkirtingTop, hallWainscotTop), (hallWallMaterial, hallWainscotTop, hallHeight) };
            foreach (var sp in Spans(z0, z1, innerGaps))
            {
                float top = sp.cap < 0f ? hallHeight : Mathf.Min(sp.cap, hallHeight);
                foreach (var (mat, l0, l1) in bands)
                {
                    var m = mat != null ? mat : hallWallMaterial;
                    float y0 = Mathf.Max(sp.y0, l0), y1 = Mathf.Min(top, l1);
                    if (y1 > y0 + 0.001f) inside.Quad(m, W(sp.s0, y0, 0f), W(sp.s1, y0, 0f), W(sp.s1, y1, 0f), W(sp.s0, y1, 0f), Vector3.right);
                }
            }
            // Vent holes: the baked grilles sit in them; line their sides so the wall reads as thick.
            foreach (var v in hallWallVents)
            {
                float a = v.x - v.y / 2f, b = v.x + v.y / 2f;
                inside.Quad(hallWallMaterial, W(a, v.z, t), W(a, v.z, 0f), W(a, v.w, 0f), W(a, v.w, t), Vector3.forward);
                inside.Quad(hallWallMaterial, W(b, v.z, 0f), W(b, v.z, t), W(b, v.w, t), W(b, v.w, 0f), Vector3.back);
                inside.Quad(hallWallMaterial, W(a, v.z, 0f), W(b, v.z, 0f), W(b, v.z, t), W(a, v.z, t), Vector3.up);
                inside.Quad(hallWallMaterial, W(a, v.w, t), W(b, v.w, t), W(b, v.w, 0f), W(a, v.w, 0f), Vector3.down);
                inside.Quad(Facade, W(a, v.z, t), W(b, v.z, t), W(b, v.w, t), W(a, v.w, t), Vector3.right); // back of the hole
            }
            // Door frames (through the wall) on the hall side.
            foreach (var gp in doorGaps) FrameAround(inside, W, gp, gp.top, -0.01f, t + 0.01f);

            // Façade face (to the parapet top, past the corners like the other façades) and the low stub where no room is in front.
            float f0 = z0 - t, f1 = z1 + t;
            foreach (var sp in Spans(f0, f1, doorGaps))
            {
                float top = sp.cap < 0f ? hallParapetTop : Mathf.Min(sp.cap, hallParapetTop);
                if (top > sp.y0) closed.Quad(Facade, W(sp.s0, sp.y0, t), W(sp.s1, sp.y0, t), W(sp.s1, top, t), W(sp.s0, top, t), Vector3.left);
            }
            float runStart = f0;
            bool open = true;
            for (int y = plot.hallY0; y <= plot.hallY1; y++)
            {
                bool free = y >= plot.hallY1 || owner[plot.width - 1, y] == null;
                float z = y >= plot.hallY1 ? f1 : P(0, y).y;
                if (free == open) continue;
                if (open && z > runStart) StubRun(runStart, z);
                runStart = y == plot.hallY0 ? f0 : z;
                open = free;
            }
            if (open && f1 > runStart) StubRun(runStart, f1);
            void StubRun(float a, float b)
            {
                stub.Quad(Facade, W(a, 0f, t), W(b, 0f, t), W(b, StubH, t), W(a, StubH, t), Vector3.left);
                stub.Quad(Facade, W(a, StubH, 0f), W(b, StubH, 0f), W(b, StubH, t), W(a, StubH, t), Vector3.up);
            }

            // Colliders: the wall between the hall doors.
            foreach (var sp in Spans(z0, z1, doorGaps))
            {
                if (sp.y0 > 0.01f) continue;
                Collider(colliders, Vector3.Min(W(sp.s0, 0f, 0f), W(sp.s1, hallHeight, t)), Vector3.Max(W(sp.s0, 0f, 0f), W(sp.s1, hallHeight, t)));
            }

            // The baked low stub had the old door in it: the runtime one replaces it.
            if (!_bakedStubOff && _facade != null)
            {
                _bakedStubOff = true;
                foreach (var wing in _facade.wings)
                    foreach (var p in wing.panels)
                        if (p.stub != null && p.stub.name == "Hall_West_Stub") { p.stub.enabled = false; p.stub = null; }
            }
        }

        List<MeshRenderer> Keep(List<MeshRenderer> renderers)
        {
            foreach (var r in renderers) _meshes.Add(r.GetComponent<MeshFilter>().sharedMesh);
            return renderers;
        }

        void FreeMeshes()
        {
            foreach (var m in _meshes) if (m != null) Destroy(m);
            _meshes.Clear();
        }

        FacadeCutaway FindFacade()
        {
            foreach (var f in FindObjectsByType<FacadeCutaway>(FindObjectsSortMode.None))
                if (f.gameObject.scene == gameObject.scene) return f;
            return null;
        }

        static Transform Child(string name, Transform parent)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        static Vector3 Inward(PlotSide s) => s == PlotSide.West ? Vector3.right : s == PlotSide.East ? Vector3.left : s == PlotSide.South ? Vector3.forward : Vector3.back;

        // ---------------------------------------------------------------- Walls

        enum Beyond { Outside, Hall, Room }

        /// <summary>Who owns each cell of a layout (null: no room).</summary>
        static Room[,] Owners(RoomLayout rooms)
        {
            var p = rooms.Plot;
            var owner = new Room[p.width, p.depth];
            foreach (var r in rooms.Rooms)
                for (int x = Math.Max(0, r.Rect.x); x < Math.Min(p.width, r.Rect.XMax); x++)
                    for (int y = Math.Max(0, r.Rect.y); y < Math.Min(p.depth, r.Rect.YMax); y++)
                        if (r.Contains(x, y)) owner[x, y] = r;
            return owner;
        }

        /// <summary>A room's floor, one box per row strip of its shape (a building site while its walls go up).</summary>
        void FloorStrips(Room room, bool built, RoomMeshes inside, float top)
        {
            var mat = built ? FloorOf(room) : (kit.buildingSite != null ? kit.buildingSite : FloorOf(room));
            foreach (var st in room.Strips())
            {
                var a = P(st.x, st.y); var b = P(st.XMax, st.YMax);
                inside.Box(mat, new Vector3(a.x, -0.1f, a.y), new Vector3(b.x, top, b.y));
            }
        }

        /// <summary>
        /// ROOM-004: every wall round a room of any shape: its outline edges grouped by side and line into runs of the
        /// same neighbour (another room = a partition, the hall's wall = an inner skin, outside = an outer wall).
        /// </summary>
        void BuildSides(Room room, float h, bool built, RoomPlot plot, Room[,] owner, List<RoomDoor> doors, List<RoomDoor> windows, float hallWallX,
                        RoomMeshes inside, RoomMeshes closed, Dictionary<PlotSide, RoomMeshes> full, Dictionary<PlotSide, RoomMeshes> stub,
                        Dictionary<PlotSide, (Vector3 sum, int n)> centres, Transform colliders)
        {
            var g = room.Rect;
            (Beyond kind, Room other) At(int x, int y)
            {
                if (!_hallPass && x >= plot.width) return plot.HallAt(y) ? (Beyond.Hall, null) : (Beyond.Outside, null);
                // Hall floor: past the grid edge is the hall's own wall: the room lines it (inner skin).
                if (x < 0 || y < 0 || x >= plot.width || y >= plot.depth) return (_hallPass ? Beyond.Hall : Beyond.Outside, null);
                var o = owner[x, y];
                return o != null ? (Beyond.Room, o) : (Beyond.Outside, null);
            }
            foreach (PlotSide side in new[] { PlotSide.West, PlotSide.South, PlotSide.North, PlotSide.East })
            {
                bool alongX = side == PlotSide.South || side == PlotSide.North;
                int dx = side == PlotSide.West ? -1 : side == PlotSide.East ? 1 : 0, dy = side == PlotSide.South ? -1 : side == PlotSide.North ? 1 : 0;
                int lines = alongX ? g.h : g.w, cells = alongX ? g.w : g.h;
                for (int k = 0; k < lines; k++)
                {
                    int start = -1;
                    (Beyond kind, Room other) cur = default;
                    for (int c = 0; c <= cells; c++)
                    {
                        int x = alongX ? g.x + c : g.x + k, y = alongX ? g.y + k : g.y + c;
                        bool edge = c < cells && room.Contains(x, y) && !room.Contains(x + dx, y + dy);
                        var here = edge ? At(x + dx, y + dy) : default;
                        if (start >= 0 && (!edge || here.kind != cur.kind || here.other != cur.other))
                        {
                            int lineCell = alongX ? g.y + k : g.x + k;
                            float line = side == PlotSide.West || side == PlotSide.South ? lineCell : lineCell + 1;
                            int u0 = (alongX ? g.x : g.y) + start, u1 = (alongX ? g.x : g.y) + c;
                            Run(room, side, line, u0, u1, cur.kind, cur.other, h, built, doors, windows, hallWallX, inside, closed, full, stub, centres, colliders);
                            start = -1;
                        }
                        if (edge && start < 0) { start = c; cur = here; }
                    }
                }
            }
        }

        /// <summary>ROOM-004: walls that close no room (free-standing, or inside one room): a plain thin wall.</summary>
        void LooseWalls(RoomLayout rooms, Room[,] owner, List<RoomDoor> doors, List<RoomDoor> windows, RoomMeshes inside, Transform colliders)
        {
            var p = rooms.Plot;
            Room Cell(int x, int y) => x >= 0 && y >= 0 && x < p.width && y < p.depth ? owner[x, y] : null;
            var mat = _hallPass && hallWallMaterial != null ? hallWallMaterial : Wall;
            foreach (var w in rooms.Walls)
            {
                var a = w.Vertical ? Cell(w.X - 1, w.Y) : Cell(w.X, w.Y - 1);
                var b = w.Vertical ? Cell(w.X, w.Y) : Cell(w.X, w.Y);
                if (a != b) continue; // a room's wall: built with the room
                float h = w.IsBuilt ? partitionHeight : BuildingWallH;
                var p0 = w.Vertical ? P(w.X, w.Y) : P(w.X, w.Y);
                var p1 = w.Vertical ? P(w.X, w.Y + 1) : P(w.X + 1, w.Y);
                var min = w.Vertical ? new Vector3(p0.x - PartitionT / 2f, 0f, p0.y) : new Vector3(p0.x, 0f, p0.y - PartitionT / 2f);
                var max = w.Vertical ? new Vector3(p1.x + PartitionT / 2f, h, p1.y) : new Vector3(p1.x, h, p1.y + PartitionT / 2f);
                inside.Box(a != null ? WallOf(a) : mat, min, max, true);
                Collider(colliders, min, max);
            }
        }

        void Run(Room room, PlotSide side, float line, int u0, int u1, Beyond kind, Room other, float h, bool built, List<RoomDoor> doors, List<RoomDoor> windows, float hallWallX,
                 RoomMeshes inside, RoomMeshes closed, Dictionary<PlotSide, RoomMeshes> full, Dictionary<PlotSide, RoomMeshes> stub,
                 Dictionary<PlotSide, (Vector3 sum, int n)> centres, Transform colliders)
        {
            bool alongX = side == PlotSide.South || side == PlotSide.North;
            var inward = Inward(side);
            // World (hall-local) helpers: a point on the wall line at along-wall u (plot cells), out = metres outward.
            Vector3 W(float u, float y, float outward)
            {
                var p2 = alongX ? P(u, line) : P(line, u);
                return new Vector3(p2.x, y, p2.y) - inward * outward;
            }

            var wall = WallOf(room);
            if (kind == Beyond.Room)
            {
                // Each room builds its half of the partition in its own colour; the lower id adds the collider and door frames.
                if (other == null) return;
                bool first = room.Id < other.Id;
                float top = Mathf.Min(partitionHeight, h);
                var gaps = new List<Gap>();
                foreach (var d in doors)
                    if (((d.roomId == room.Id && d.otherId == other.Id) || (d.roomId == other.Id && d.otherId == room.Id)) && d.line == (int)line && d.at > u0 && d.at < u1)
                        gaps.Add(new Gap { c = d.at, w = d.length - OpeningInset, top = InnerDoorTop });
                // ROOM-004: windows between two rooms.
                foreach (var d in windows)
                    if (((d.roomId == room.Id && d.otherId == other.Id) || (d.roomId == other.Id && d.otherId == room.Id)) && d.line == (int)line && d.at > u0 && d.at < u1)
                        gaps.Add(new Gap { c = d.at, w = d.length - 2f * OpeningInset, bottom = WindowSill, top = WindowTop, window = true });
                foreach (var sp in Spans(u0, u1, gaps))
                {
                    float y1 = sp.cap < 0f ? top : Mathf.Min(sp.cap, top);
                    if (y1 <= sp.y0) continue;
                    var min = Vector3.Min(W(sp.s0, sp.y0, 0f), W(sp.s1, y1, -PartitionT / 2f));
                    var max = Vector3.Max(W(sp.s0, sp.y0, 0f), W(sp.s1, y1, -PartitionT / 2f));
                    inside.Box(wall, min, max, sp.y0 > 0.01f);
                    if (first && sp.y0 < 0.01f)
                        Collider(colliders, Vector3.Min(W(sp.s0, 0f, PartitionT / 2f), W(sp.s1, y1, -PartitionT / 2f)),
                                 Vector3.Max(W(sp.s0, 0f, PartitionT / 2f), W(sp.s1, y1, -PartitionT / 2f)));
                }
                if (first)
                    foreach (var gp in gaps)
                    {
                        FrameAround(inside, W, gp, Mathf.Min(gp.top, top), -PartitionT / 2f - 0.01f, PartitionT / 2f + 0.01f);
                        if (!gp.window || kit.glass == null) continue;
                        float d0 = gp.c - gp.w / 2f, d1 = gp.c + gp.w / 2f, jt = Mathf.Min(gp.top, top);
                        inside.Quad(kit.glass, W(d0, gp.bottom, 0f), W(d1, gp.bottom, 0f), W(d1, jt, 0f), W(d0, jt, 0f), inward);
                        inside.Quad(kit.glass, W(d0, gp.bottom, 0f), W(d1, gp.bottom, 0f), W(d1, jt, 0f), W(d0, jt, 0f), -inward);
                    }
                return;
            }

            if (kind == Beyond.Hall)
            {
                // The hall's façade is right behind: an inner skin facing the room, open at the hall door.
                var gaps = new List<Gap>();
                foreach (var d in doors)
                    if (d.otherId == -2 && d.roomId == room.Id && d.line == (int)line && d.at > u0 && d.at < u1)
                        gaps.Add(new Gap { c = d.at, w = d.length - 2f * OpeningInset, top = HallDoorTop });
                if (_hallPass && side == PlotSide.West && line <= 0f)
                    foreach (var (at, length) in _plotHallDoors)
                        if (at > u0 && at < u1) gaps.Add(new Gap { c = at, w = length - 2f * OpeningInset, top = HallDoorTop });
                foreach (var sp in Spans(u0, u1, gaps))
                {
                    float y1 = sp.cap < 0f ? h : Mathf.Min(sp.cap, h);
                    // Plot: on the hall wall's line, just behind it. Hall floor: the line is the hall wall's inner face, so in front of it.
                    float off = _hallPass ? -0.02f : 0.005f;
                    if (y1 > sp.y0) inside.Quad(wall, W(sp.s0, sp.y0, off), W(sp.s1, sp.y0, off), W(sp.s1, y1, off), W(sp.s0, y1, off), inward);
                }
                return;
            }

            if (_hallPass)
            {
                HallFloorWall(room, side, (int)line, u0, u1, h, built, doors, windows, wall, inward, W, inside, colliders);
                return;
            }

            // Outside: a thick outer wall (inner face, outer face, top), switched by the façade cutaway; street doors and windows cut it.
            var gapsOut = new List<Gap>();
            if (built)
            {
                foreach (var d in doors)
                    if (d.otherId == -1 && d.roomId == room.Id && d.side == side && d.line == (int)line && d.at > u0 && d.at < u1)
                        gapsOut.Add(new Gap { c = d.at, w = d.length - 2f * OpeningInset, top = StreetDoorTop });
                foreach (var d in windows)
                    if (d.roomId == room.Id && d.side == side && d.line == (int)line && d.at > u0 && d.at < u1)
                        gapsOut.Add(new Gap { c = d.at, w = d.length - 2f * OpeningInset, bottom = WindowSill, top = WindowTop, window = true });
            }
            var outer = -inward;
            void Wall3(RoomMeshes m, float top, Material inner, Material face, bool glass)
            {
                foreach (var sp in Spans(u0, u1, gapsOut))
                {
                    float y1 = sp.cap < 0f ? top : Mathf.Min(sp.cap, top);
                    if (y1 <= sp.y0) continue;
                    float s0 = sp.s0, s1 = sp.s1, y0 = sp.y0;
                    m.Quad(inner, W(s0, y0, 0f), W(s1, y0, 0f), W(s1, y1, 0f), W(s0, y1, 0f), inward);
                    m.Quad(face, W(s0, y0, OuterT), W(s1, y0, OuterT), W(s1, y1, OuterT), W(s0, y1, OuterT), outer);
                    m.Quad(face, W(s0, y1, 0f), W(s1, y1, 0f), W(s1, y1, OuterT), W(s0, y1, OuterT), Vector3.up); // top or sill
                    if (y0 > 0.01f) m.Quad(face, W(s0, y0, 0f), W(s1, y0, 0f), W(s1, y0, OuterT), W(s0, y0, OuterT), Vector3.down); // lintel soffit
                }
                // Ends of the run: close the wall's thickness (corners and door jambs read as solid).
                m.Quad(face, W(u0, 0f, 0f), W(u0, 0f, OuterT), W(u0, top, OuterT), W(u0, top, 0f), alongX ? Vector3.left : Vector3.back);
                m.Quad(face, W(u1, 0f, OuterT), W(u1, 0f, 0f), W(u1, top, 0f), W(u1, top, OuterT), alongX ? Vector3.right : Vector3.forward);
                foreach (var gp in gapsOut)
                {
                    float d0 = gp.c - gp.w / 2f, d1 = gp.c + gp.w / 2f;
                    float jb = gp.bottom, jt = Mathf.Min(top, gp.top);
                    if (jt <= jb + 0.01f) continue;
                    m.Quad(face, W(d0, jb, OuterT), W(d0, jb, 0f), W(d0, jt, 0f), W(d0, jt, OuterT), alongX ? Vector3.right : Vector3.forward);
                    m.Quad(face, W(d1, jb, 0f), W(d1, jb, OuterT), W(d1, jt, OuterT), W(d1, jt, 0f), alongX ? Vector3.left : Vector3.back);
                    if (!glass) continue;
                    FrameAround(m, W, gp, jt, -0.01f, OuterT + 0.01f);
                    if (gp.window && kit.glass != null)
                    {
                        float mid = OuterT * 0.5f;
                        m.Quad(kit.glass, W(d0, jb, mid), W(d1, jb, mid), W(d1, jt, mid), W(d0, jt, mid), inward);
                        m.Quad(kit.glass, W(d0, jb, mid), W(d1, jb, mid), W(d1, jt, mid), W(d0, jt, mid), outer);
                    }
                }
            }
            Wall3(closed, h, wall, Facade, true);
            Wall3(full[side], h, wall, Facade, true);
            Wall3(stub[side], Mathf.Min(StubH, h), wall, Facade, false);
            centres.TryGetValue(side, out var acc);
            centres[side] = (acc.sum + W((u0 + u1) / 2f, h / 2f, OuterT), acc.n + 1);

            // Corner post where this outer run ends at an outer corner of the room (fills the gap between two thick walls).
            foreach (var end in alongX ? new[] { u0, u1 } : new int[0]) // posts come with the S / N runs (once per corner)
            {
                bool low = end == u0;
                var corner = W(end, 0f, 0f);
                var dir = (low ? -1f : 1f) * (alongX ? Vector3.right : Vector3.forward);
                var min = Vector3.Min(corner, corner + dir * OuterT - inward * OuterT);
                var max = Vector3.Max(corner, corner + dir * OuterT - inward * OuterT);
                max.y = h;
                if (!CornerFree(room, side, (int)line, end, low)) continue;
                closed.Box(Facade, min, max);
                full[side].Box(Facade, min, max);
                var smax = max; smax.y = Mathf.Min(StubH, h);
                stub[side].Box(Facade, min, smax);
            }

            // Colliders: everything but the street doors (windows stay solid for people).
            var doorGaps = gapsOut.FindAll(x => !x.window);
            foreach (var sp in Spans(u0, u1, doorGaps))
            {
                if (sp.y0 > 0.01f) continue;
                Collider(colliders, Vector3.Min(W(sp.s0, 0f, 0f), W(sp.s1, h, OuterT)), Vector3.Max(W(sp.s0, 0f, 0f), W(sp.s1, h, OuterT)));
            }
        }

        /// <summary>
        /// ROOM-003: a room's wall onto the hall floor: thin (inside the room's edge), its own colour inside and the hall's
        /// wall colour outside, with its hall doors and windows (frames, glass) and a collider.
        /// </summary>
        void HallFloorWall(Room room, PlotSide side, int line, int u0, int u1, float h, bool built, List<RoomDoor> doors, List<RoomDoor> windows,
                           Material wall, Vector3 inward, Func<float, float, float, Vector3> W, RoomMeshes m, Transform colliders)
        {
            var gaps = new List<Gap>();
            if (built)
            {
                foreach (var d in doors)
                    if (d.otherId == -2 && d.roomId == room.Id && d.side == side && d.line == line && d.at > u0 && d.at < u1)
                        gaps.Add(new Gap { c = d.at, w = d.length - 2f * OpeningInset, top = InnerDoorTop });
                foreach (var d in windows)
                    if (d.roomId == room.Id && d.side == side && d.line == line && d.at > u0 && d.at < u1)
                        gaps.Add(new Gap { c = d.at, w = d.length - 2f * OpeningInset, bottom = WindowSill, top = WindowTop, window = true });
            }
            var outer = hallWallMaterial != null ? hallWallMaterial : Wall;
            float t = -PartitionT; // the wall stands inside the room's edge
            bool alongX = side == PlotSide.South || side == PlotSide.North;
            foreach (var sp in Spans(u0, u1, gaps))
            {
                float y1 = sp.cap < 0f ? h : Mathf.Min(sp.cap, h);
                if (y1 <= sp.y0) continue;
                m.Quad(wall, W(sp.s0, sp.y0, t), W(sp.s1, sp.y0, t), W(sp.s1, y1, t), W(sp.s0, y1, t), inward);
                m.Quad(outer, W(sp.s0, sp.y0, 0f), W(sp.s1, sp.y0, 0f), W(sp.s1, y1, 0f), W(sp.s0, y1, 0f), -inward);
                m.Quad(outer, W(sp.s0, y1, t), W(sp.s1, y1, t), W(sp.s1, y1, 0f), W(sp.s0, y1, 0f), Vector3.up);
                if (sp.y0 > 0.01f) m.Quad(outer, W(sp.s0, sp.y0, 0f), W(sp.s1, sp.y0, 0f), W(sp.s1, sp.y0, t), W(sp.s0, sp.y0, t), Vector3.down);
            }
            // Ends (corners) and jambs.
            m.Quad(outer, W(u0, 0f, 0f), W(u0, 0f, t), W(u0, h, t), W(u0, h, 0f), alongX ? Vector3.left : Vector3.back);
            m.Quad(outer, W(u1, 0f, t), W(u1, 0f, 0f), W(u1, h, 0f), W(u1, h, t), alongX ? Vector3.right : Vector3.forward);
            foreach (var gp in gaps)
            {
                float jt = Mathf.Min(h, gp.top);
                FrameAround(m, W, gp, jt, 0.01f, t - 0.01f);
                if (gp.window && kit.glass != null)
                {
                    float d0 = gp.c - gp.w / 2f, d1 = gp.c + gp.w / 2f, mid = t * 0.5f;
                    m.Quad(kit.glass, W(d0, gp.bottom, mid), W(d1, gp.bottom, mid), W(d1, jt, mid), W(d0, jt, mid), inward);
                    m.Quad(kit.glass, W(d0, gp.bottom, mid), W(d1, gp.bottom, mid), W(d1, jt, mid), W(d0, jt, mid), -inward);
                }
            }
            foreach (var sp in Spans(u0, u1, gaps.FindAll(x => !x.window)))
            {
                if (sp.y0 > 0.01f) continue;
                Collider(colliders, Vector3.Min(W(sp.s0, 0f, 0f), W(sp.s1, h, t)), Vector3.Max(W(sp.s0, 0f, 0f), W(sp.s1, h, t)));
            }
        }

        /// <summary>
        /// Does this S / N outer run end at a convex corner of the room with nothing beside it (no room on the corner cell
        /// or along the wall past the end)? Then a post closes the corner between the two thick walls.
        /// </summary>
        bool CornerFree(Room room, PlotSide side, int line, int end, bool low)
        {
            var rooms = Rooms;
            int rowY = side == PlotSide.South ? line : line - 1;        // the room's row
            int outY = side == PlotSide.South ? line - 1 : line;        // the row outside the wall
            int cx = low ? end - 1 : end;                               // the column past the end
            if (room.Contains(cx, rowY)) return false;                  // the room goes on: a concave joint
            foreach (var r in rooms.Rooms)
                if (r.Contains(cx, outY) || r.Contains(cx, rowY)) return false;
            return cx < rooms.Plot.width || !rooms.Plot.HallAt(outY);
        }

        /// <summary>An opening in a wall run: centre and width (plot cells = metres along the wall), sill (0 for doors) and head.</summary>
        struct Gap { public float c, w, bottom, top; public bool window; }

        struct Span { public float s0, s1, y0, cap; }

        /// <summary>Wall pieces along [u0, u1]: full height between gaps; below each window's sill; above each gap's head
        /// (<see cref="Span.cap"/> &lt; 0 = up to the wall top).</summary>
        static IEnumerable<Span> Spans(float u0, float u1, List<Gap> gaps)
        {
            float u = u0;
            if (gaps != null)
            {
                gaps.Sort((x, y) => x.c.CompareTo(y.c));
                foreach (var gp in gaps)
                {
                    float g0 = Mathf.Max(u0, gp.c - gp.w / 2f), g1 = Mathf.Min(u1, gp.c + gp.w / 2f);
                    if (g1 <= g0) continue;
                    if (g0 > u) yield return new Span { s0 = u, s1 = g0, y0 = 0f, cap = -1f };
                    if (gp.bottom > 0.01f) yield return new Span { s0 = g0, s1 = g1, y0 = 0f, cap = gp.bottom };
                    yield return new Span { s0 = g0, s1 = g1, y0 = gp.top, cap = -1f };
                    u = Mathf.Max(u, g1);
                }
            }
            if (u < u1) yield return new Span { s0 = u, s1 = u1, y0 = 0f, cap = -1f };
        }

        /// <summary>A thin frame (jambs, head, and a sill for windows) around a gap, spanning the wall from <paramref name="out0"/>
        /// to <paramref name="out1"/> (metres outward of the wall line).</summary>
        void FrameAround(RoomMeshes m, Func<float, float, float, Vector3> W, Gap gp, float top, float out0, float out1)
        {
            var mat = Frame;
            if (mat == null) return;
            float d0 = gp.c - gp.w / 2f, d1 = gp.c + gp.w / 2f;
            void Part(float s0, float s1, float y0, float y1)
            {
                var a = W(s0, y0, out0); var b = W(s1, y1, out1);
                m.Box(mat, Vector3.Min(a, b), Vector3.Max(a, b), true);
            }
            Part(d0, d0 + FrameW, gp.bottom, top);
            Part(d1 - FrameW, d1, gp.bottom, top);
            Part(d0, d1, top - FrameW, top);
            if (gp.bottom > 0.01f) Part(d0, d1, gp.bottom, gp.bottom + FrameW);
        }

        static void Collider(Transform parent, Vector3 min, Vector3 max)
        {
            var go = new GameObject("Col_Wall");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = (min + max) / 2f;
            var size = max - min;
            go.AddComponent<BoxCollider>().size = new Vector3(Mathf.Max(size.x, 0.1f), Mathf.Max(size.y, 0.1f), Mathf.Max(size.z, 0.1f));
        }

        // ---------------------------------------------------------------- Furniture and markers

        /// <summary>
        /// The room's placed furniture (prefab pivot = footprint centre, front = +Z, like hall equipment), merged per
        /// material; colliders for solid items; people's markers from the furniture of a room that works; the canopy over
        /// each street door.
        /// </summary>
        void Furnish(RoomLayout rooms, Room room, Rect rect, List<RoomDoor> doors, RoomMeshes inside, Transform colliders, Transform changing, Transform foyer, Transform root)
        {
            var origin = _origin + new Vector2(room.Rect.x, room.Rect.y); // the room's own grid (not stretched to the hall's walls)
            bool works = rooms.Status(room).Works;
            const float cell = HallLayout.CellSize;
            foreach (var item in room.Furniture.Items)
            {
                var def = item.Definition;
                var fp = def.FootprintFor(item.Rotation);
                var c = new Vector3(origin.x + (item.X + fp.x / 2f) * cell, 0f, origin.y + (item.Y + fp.y / 2f) * cell);
                var rot = Quaternion.Euler(0f, item.Rotation * 90f, 0f);
                if (def.prefab != null)
                {
                    var inst = Instantiate(def.prefab, transform);
                    inst.transform.localPosition = c;
                    inst.transform.localRotation = rot;
                    if (inside.AddInstance(inst, transform)) { inst.SetActive(false); Destroy(inst); }
                    else { inst.name = $"{def.id}_{item.Id}"; inst.transform.SetParent(root, true); } // meshes not readable: keep it
                }
                // People walk onto mats and into shower stalls (ROOM-006): no collider for those.
                if (!def.onWall && def.roomRole != RoomRole.DoorMat && def.roomRole != RoomRole.Shower && def.id != "room.gymmat")
                {
                    var go = new GameObject($"Col_{def.id}_{item.Id}");
                    go.transform.SetParent(colliders, false);
                    go.transform.localPosition = c + Vector3.up * 0.6f;
                    go.AddComponent<BoxCollider>().size = new Vector3(Mathf.Max(0.1f, fp.x * cell - 0.06f), 1.2f, Mathf.Max(0.1f, fp.y * cell - 0.06f));
                }
                if (!works) continue;

                var front = rot * Vector3.forward;
                var along = rot * Vector3.right;
                float depth = def.footprint.y * cell;
                switch (def.roomRole)
                {
                    case RoomRole.Locker when room.Purpose == RoomType.Changing:
                        foreach (var off in new[] { -0.3f, 0.3f }) Mark(changing, "Locker", c + front * (depth / 2f + 0.45f) + along * off, -front);
                        break;
                    case RoomRole.Bench when room.Purpose == RoomType.Changing:
                        foreach (var off in new[] { -0.4f, 0.4f }) Mark(changing, "Seat", c + along * off, front);
                        Mark(changing, "Seat", c, -front);
                        break;
                    case RoomRole.WaitingChairs when room.Purpose == RoomType.Reception:
                        foreach (var off in new[] { -0.57f, 0f, 0.57f }) Mark(foyer, "Wait_Seat", c + along * off, front);
                        break;
                    default:
                        VisitSpots(room, def, c, front, along, fp, item.Rotation);
                        break;
                }
            }

            foreach (var d in doors)
            {
                if (d.otherId != -1 || d.roomId != room.Id) continue;
                var outward = -Inward(d.side);
                var at = DoorPoint(d);
                if (works && rooms.Entrance == room && root.Find("EntrancePoint") == null)
                {
                    var t = new GameObject("EntrancePoint").transform;
                    t.SetParent(root, false);
                    t.localPosition = at - outward * 0.6f;
                    t.localRotation = Quaternion.LookRotation(-outward, Vector3.up);
                }
                // A canopy over a street door, outside.
                var canopy = d.kind == OpeningKind.StreetDoor ? kit.Find("Canopy_Entrance") : null;
                if (canopy == null) continue;
                var crot = Quaternion.LookRotation(outward, Vector3.up);
                var inst = Instantiate(canopy.prefab, transform);
                inst.transform.localPosition = at + outward * (OuterT + canopy.size.z / 2f) - crot * new Vector3(canopy.center.x, 0f, canopy.center.z);
                inst.transform.localRotation = crot;
                if (inside.AddInstance(inst, transform)) { inst.SetActive(false); Destroy(inst); }
                else inst.transform.SetParent(root, true);
            }

            if (works && room.Purpose == RoomType.Reception && rooms.Entrance == room) StandingSpots(rooms, room, origin, foyer, 5);
        }

        /// <summary>
        /// ROOM-006: where people stop in a working café, gym, physio room, office or shower room. Marker = the spot (forward
        /// = the way they face), its child "Approach" = where they walk to first (outside the item's collider).
        /// </summary>
        void VisitSpots(Room room, EquipmentDefinition def, Vector3 c, Vector3 front, Vector3 along, Vector2Int fp, int rotation)
        {
            if (_visits == null) return;
            const float cell = HallLayout.CellSize, gap = 0.35f;
            bool turned = rotation % 2 == 1;
            float halfW = (turned ? fp.y : fp.x) * cell / 2f, halfD = (turned ? fp.x : fp.y) * cell / 2f; // along / front extents
            switch (def.roomRole)
            {
                case RoomRole.CafeTable when room.Purpose == RoomType.Cafe:
                    foreach (var d in new[] { along, -along, front, -front })
                    {
                        float half = Mathf.Abs(Vector3.Dot(d, along)) > 0.5f ? halfW : halfD;
                        Visit("Cafe_Seat", c + d * 0.6f, -d, c + d * (half + gap));
                    }
                    break;
                case RoomRole.GymMachine when room.Purpose == RoomType.Gym:
                    if (def.id == "room.bike") // ART-007 saddle 0.25 m behind the centre, 0.85 m high
                        Visit("Gym_Seat", c - front * 0.25f + Vector3.up * BikeSeatLift, front,
                            c + along * (halfW + gap) - front * 0.25f, c - along * (halfW + gap) - front * 0.25f, c - front * (halfD + gap));
                    else if (def.id == "room.gymmat") Visit("Gym", c, front, c);
                    else // weight bench: either side, else either end (a bench beside a bench or a wall still gets used)
                        Visit("Gym_Seat", c + front * 0.2f, front,
                            c + along * (halfW + gap) + front * 0.2f, c - along * (halfW + gap) + front * 0.2f,
                            c + front * (halfD + gap), c - front * (halfD + gap));
                    break;
                case RoomRole.TreatmentBed when room.Purpose == RoomType.Physio:
                    Visit("Physio_Seat", c + front * 0.15f, front, c + front * (halfD + gap),
                        c + along * (halfW + gap) + front * 0.15f, c - along * (halfW + gap) + front * 0.15f);
                    break;
                case RoomRole.OfficeDesk when room.Purpose == RoomType.Office:
                    Visit("Office_Seat", c + front * 0.25f, -front, c + front * (halfD + gap));
                    break;
                case RoomRole.Shower when room.Purpose == RoomType.Showers || room.Purpose == RoomType.Changing:
                    Visit("Shower", c, -front, c);
                    break;
            }
        }

        /// <summary>ART-007 bike saddle (0.85 m) minus the ~0.45 m seat the sitting pose is made for.</summary>
        const float BikeSeatLift = 0.40f;

        /// <summary>Marks a visit spot with its walk-up points ("Approach", "Approach_1"…) in order of preference; people
        /// use the first one they can reach.</summary>
        void Visit(string name, Vector3 spot, Vector3 facing, params Vector3[] approaches)
        {
            Mark(_visits, name, spot, facing);
            var marker = _visits.GetChild(_visits.childCount - 1);
            for (int i = 0; i < approaches.Length; i++)
            {
                var a = new GameObject(i == 0 ? "Approach" : $"Approach_{i}").transform;
                a.SetParent(marker, false);
                a.position = _visits.TransformPoint(approaches[i]);
            }
        }

        static void Mark(Transform parent, string name, Vector3 at, Vector3 facing)
        {
            var t = new GameObject($"{name}_{parent.childCount}").transform;
            t.SetParent(parent, false);
            t.localPosition = at;
            t.localRotation = Quaternion.LookRotation(facing, Vector3.up);
        }

        /// <summary>Places to queue in the reception: free 1 m squares along the walls (clear of furniture, the space in front
        /// of it and the doors), facing into the room.</summary>
        void StandingSpots(RoomLayout rooms, Room room, Vector2 origin, Transform foyer, int count)
        {
            var f = room.Furniture;
            var zones = rooms.ClearZones(room);
            int placed = 0;
            foreach (var wall in new[] { PlotSide.North, PlotSide.West, PlotSide.South, PlotSide.East })
            {
                bool alongX = wall == PlotSide.South || wall == PlotSide.North;
                int run = (alongX ? f.Width : f.Depth) - 2;
                for (int u = 1; u <= run - 1 && placed < count; u++)
                {
                    // 2 × 2 cells against the wall, plus one more row in front of it kept free.
                    var spot = wall == PlotSide.South ? new GridRect(u, 0, 2, 2) : wall == PlotSide.North ? new GridRect(u, f.Depth - 2, 2, 2)
                             : wall == PlotSide.West ? new GridRect(0, u, 2, 2) : new GridRect(f.Width - 2, u, 2, 2);
                    var room3 = wall == PlotSide.South ? new GridRect(u, 0, 2, 3) : wall == PlotSide.North ? new GridRect(u, f.Depth - 3, 2, 3)
                              : wall == PlotSide.West ? new GridRect(0, u, 3, 2) : new GridRect(f.Width - 3, u, 3, 2);
                    if (f.Check(room3) != PlacementError.None) continue;
                    bool blocked = false;
                    foreach (var z in zones) if (z.Overlaps(room3)) blocked = true;
                    if (blocked) continue;
                    var c = new Vector3(origin.x + (spot.x + 1f) * HallLayout.CellSize, 0f, origin.y + (spot.y + 1f) * HallLayout.CellSize);
                    Mark(foyer, "Wait_Stand", c, Inward(wall));
                    placed++;
                    u += 2; // 1.5 m apart
                }
                if (placed >= count) return;
            }
        }

        /// <summary>Doors between a room and the nearest room with a hall door (0 = such a room), through placed doors.</summary>
        static Dictionary<int, int> DoorDepths(RoomLayout rooms, List<RoomDoor> doors)
        {
            var depth = new Dictionary<int, int>();
            var queue = new Queue<int>();
            foreach (var start in rooms.HallDoorRooms())
                if (!depth.ContainsKey(start.Id)) { depth[start.Id] = 0; queue.Enqueue(start.Id); }
            while (queue.Count > 0)
            {
                int id = queue.Dequeue();
                foreach (var d in doors)
                {
                    if (d.otherId < 0) continue;
                    int next = d.roomId == id ? d.otherId : d.otherId == id ? d.roomId : -1;
                    if (next < 0 || depth.ContainsKey(next)) continue;
                    depth[next] = depth[id] + 1;
                    queue.Enqueue(next);
                }
            }
            return depth;
        }

        /// <summary>
        /// The name plate: a small dark sign with the room's name over the door people come in by (on their side), else
        /// over its hall door or street door (inside).
        /// </summary>
        void NamePlate(RoomLayout rooms, Room room, Rect rect, List<RoomDoor> doors, RoomMeshes inside, Transform root)
        {
            if (kit.plateFont == null) return;
            if (string.IsNullOrEmpty(room.Name) && (!room.HasPurpose || room.Purpose == RoomType.Corridor)) return;
            // The door people come in by: to the neighbour nearest the hall door (fewest doors away), else the hall / street door.
            var depth = DoorDepths(rooms, doors);
            RoomDoor? pick = null;
            int best = int.MaxValue;
            foreach (var d in doors)
            {
                if (d.otherId < 0 || (d.roomId != room.Id && d.otherId != room.Id)) continue;
                int other = d.roomId == room.Id ? d.otherId : d.roomId;
                int k = depth.TryGetValue(other, out int v) ? v : int.MaxValue - 1;
                if (k < best) { best = k; pick = d; }
            }
            int own = depth.TryGetValue(room.Id, out int ov) ? ov : int.MaxValue;
            if (own == 0 || pick == null)
                foreach (var d in doors) if (d.otherId == -2 && d.roomId == room.Id) { pick = d; break; }
            if (pick == null) foreach (var d in doors) if (d.otherId == -1 && d.roomId == room.Id) { pick = d; break; }
            if (pick == null) return;
            var door = pick.Value;
            var side = door.roomId == room.Id ? door.side : Opposite(door.side);
            bool hallSide = door.otherId == -2 && rooms.Plot.inHall; // ROOM-003: a hall room's door onto the hall: on the hall side
            bool outsideFace = door.otherId >= 0 || hallSide;          // inner door: on the neighbour's side
            var inward = Inward(side);
            var faceDir = outsideFace ? -inward : inward;
            float offset = hallSide ? 0.012f : outsideFace ? PartitionT / 2f + 0.012f : 0.012f; // a hall room's wall stands inside its edge
            bool alongX = side == PlotSide.South || side == PlotSide.North;
            // Centred over the door, just above its head (furniture never covers it).
            const float w = 0.8f, hgt = 0.2f;
            float head = door.otherId == -2 && !rooms.Plot.inHall ? HallDoorTop : door.otherId == -1 ? StreetDoorTop : InnerDoorTop;
            var at = DoorPoint(door) + faceDir * offset + Vector3.up * (head + 0.06f + hgt / 2f);
            var axis = alongX ? Vector3.right : Vector3.forward;
            if (kit.plate != null)
            {
                var a = at - axis * (w / 2f) - Vector3.up * (hgt / 2f) - faceDir * 0.01f;
                var b = at + axis * (w / 2f) + Vector3.up * (hgt / 2f);
                inside.Box(kit.plate, Vector3.Min(a, b), Vector3.Max(a, b), true);
            }
            var go = new GameObject("NamePlate_" + room.Id);
            go.transform.SetParent(root, false);
            go.transform.localPosition = at + faceDir * 0.003f;
            go.transform.localRotation = Quaternion.LookRotation(-faceDir, Vector3.up); // TMP reads from −forward
            var text = go.AddComponent<TextMeshPro>();
            text.font = kit.plateFont;
            text.text = rooms.Title(room);
            text.rectTransform.sizeDelta = new Vector2(w - 0.06f, hgt - 0.04f);
            text.alignment = TextAlignmentOptions.Center;
            text.enableAutoSizing = true;
            text.fontSizeMin = 0.05f;
            text.fontSizeMax = 1.2f;
            text.color = new Color(0.95f, 0.95f, 0.92f);
            text.fontStyle = FontStyles.Bold;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Plot-cell coordinate along a side → hall-local metres (x for S/N, z for W/E).</summary>
        float Along(PlotSide side, float at) => side == PlotSide.South || side == PlotSide.North ? P(at, 0).x : P(0, at).y;

        static PlotSide Opposite(PlotSide s) => s == PlotSide.West ? PlotSide.East : s == PlotSide.East ? PlotSide.West : s == PlotSide.South ? PlotSide.North : PlotSide.South;

        /// <summary>Hall-local floor point at the middle of a door / window on its wall line.</summary>
        Vector3 DoorPoint(RoomDoor d)
        {
            bool alongX = d.side == PlotSide.South || d.side == PlotSide.North;
            var p = alongX ? P(d.at, d.line) : P(d.line, d.at);
            return new Vector3(p.x, 0f, p.y);
        }

        // ---------------------------------------------------------------- Queries (UI)

        /// <summary>Plot cell under a hall-local point (may be outside the plot).</summary>
        public Vector2Int CellAt(Vector3 local)
        {
            var d = new Vector2(local.x, local.z) - ZoneOrigin;
            return new Vector2Int(Mathf.FloorToInt(d.x), Mathf.FloorToInt(d.y));
        }

        /// <summary>Plot coordinates (metres, fractional) of a hall-local point.</summary>
        public Vector2 PlotAt(Vector3 local) => new Vector2(local.x, local.z) - ZoneOrigin;

        /// <summary>Hall-local point of plot coordinates (floor level).</summary>
        public Vector3 PlotToLocal(float x, float y) { var p = ZoneOrigin + new Vector2(x, y); return new Vector3(p.x, 0f, p.y); }

        /// <summary>Position in a room's 0.5 m furniture grid (fractional cells) of a hall-local point.</summary>
        public Vector2 RoomGridAt(Room room, Vector3 local) =>
            (new Vector2(local.x, local.z) - OriginOf(room) - new Vector2(room.Rect.x, room.Rect.y)) / HallLayout.CellSize;

        /// <summary>Hall-local centre (floor level) of a footprint at (x, y) in a room's furniture grid.</summary>
        public Vector3 RoomItemCentre(Room room, int x, int y, Vector2Int footprint)
        {
            var p = OriginOf(room) + new Vector2(room.Rect.x + (x + footprint.x / 2f) * HallLayout.CellSize, room.Rect.y + (y + footprint.y / 2f) * HallLayout.CellSize);
            return new Vector3(p.x, 0f, p.y);
        }

        /// <summary>Hall-local centre of a plot rect (floor level).</summary>
        public Vector3 CentreOf(GridRect r)
        {
            var c = ZoneOrigin + new Vector2(r.x + r.w / 2f, r.y + r.h / 2f);
            return new Vector3(c.x, 0f, c.y);
        }

        /// <summary>Hall-local centre of a room (in its own layout).</summary>
        public Vector3 CentreOf(Room room)
        {
            var c = OriginOf(room) + new Vector2(room.Rect.x + room.Rect.w / 2f, room.Rect.y + room.Rect.h / 2f);
            return new Vector3(c.x, 0f, c.y);
        }
    }
}
