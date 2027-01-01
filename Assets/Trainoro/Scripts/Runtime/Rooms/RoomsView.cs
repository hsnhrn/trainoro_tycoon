using System;
using System.Collections.Generic;
using TMPro;
using Trainoro.Simulation;
using Unity.AI.Navigation;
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
        [Tooltip("ART-008: optional plinth strip at the foot of every façade face (its texture's band in the bottom metres).")]
        public Material facadePlinthMaterial;
        public float facadePlinthHeight = 0.5f;
        [Tooltip("Height of the partitions between rooms (lower than the outer walls, so the camera sees in).")]
        public float partitionHeight = 2.6f;

        [Header("ROOM-003: the hall's wall towards the plot (built here, with the hall doors)")]
        [Tooltip("On once the baked wall was taken out of the scene (Trainoro → Rooms → Open Hall Wall Towards The Plot).")]
        public bool buildHallWall;
        public Material hallWallMaterial, hallWainscotMaterial, hallSkirtingMaterial;
        public float hallHeight = 6f, hallParapetTop = 6.6f, hallWainscotTop = 1.2f, hallSkirtingTop = 0.1f;
        [Tooltip("Holes in the hall's inner face for fittings that stay baked (x = centre z, y = width, z = bottom, w = top): the vent grilles.")]
        public List<Vector4> hallWallVents = new List<Vector4> { new Vector4(-4f, 0.9f, 4.72f, 5.28f), new Vector4(4f, 0.9f, 4.72f, 5.28f) };

        [Header("DR-048: the hall's walls towards the side plots (east / south / north)")]
        [Tooltip("Sides whose baked hall wall was taken out (the runtime one is built here, with hall doors and windows).")]
        public List<PlotSide> builtHallWalls = new List<PlotSide>();
        [Tooltip("Windows and vent holes of those walls (hall-local centre along the wall, width, sill, head). A window gives way (plain wall) where a room stands against it.")]
        public List<HallWallOpening> hallWallOpenings = new List<HallWallOpening>();
        public Material hallGlassMaterial, hallWindowFrameMaterial;
        [Tooltip("Optional: the windows' look from inside the hall (else the glass). Sites: a light pane.")]
        public Material hallWindowInsideMaterial;

        [Header("CITY-001: the futuristic look (empty: the old one)")]
        [Tooltip("The shared colour material (CityLook). Round frames, the ring round hall doors and white wall tops use it.")]
        public Material cityMaterial;
        [Tooltip("The outside of the hall's own walls (else the façade of the rooms).")]
        public Material hallFrontMaterial;
        bool City => cityMaterial != null;

        /// <summary>DR-048: a window or vent hole in a runtime hall wall.</summary>
        [Serializable]
        public struct HallWallOpening
        {
            public PlotSide side;
            [Tooltip("Hall-local centre along the wall (z for west / east walls, x for south / north).")]
            public float centre;
            public float width, sill, head;
            [Tooltip("A vent hole (its grille stays baked) rather than a window.")]
            public bool vent;
        }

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

        Vector2 OriginOf(RoomLayout l) => l == null ? View.plotOrigin : l.Plot.inHall ? HallOrigin : View.PlotOriginOf(l.Plot.side);
        Vector2 OriginOf(Room r) => r != null && View.State != null ? OriginOf(View.State.LayoutOf(r.Id)) : View.plotOrigin;
        Vector2 ZoneOrigin => Zone != null ? OriginOf(Zone) : View.plotOrigin;

        const float OuterT = 0.25f, PartitionT = 0.12f, StubH = 1.2f;
        const float SillLedgeDepth = 0.145f, SillLedgeH = 0.04f; // KI-075: as the first hall's baked ledge
        const float StreetDoorTop = 2.5f, InnerDoorTop = 2.1f, WindowSill = 0.9f, WindowTop = 2.1f, OpeningInset = 0.1f, FrameW = 0.05f;
        const float HallDoorW = 1.8f, HallDoorTop = 2.56f;
        const float HallRing = 0.2f; // CITY-001: how far the orange ring reaches round a hall door

        readonly List<RoomLayout> _subscribed = new List<RoomLayout>();
        RoomLayout _layout; // the plot being built
        Vector2 _origin;
        bool _hallPass;
        bool _dirty;
        readonly List<Mesh> _meshes = new List<Mesh>();
        FacadeCutaway _facade;

        void Awake()
        {
            View = GetComponent<TrainingHallView>();
            if (GetComponent<KeepFreeOverlay>() == null) gameObject.AddComponent<KeepFreeOverlay>(); // KEEP-001
        }

        /// <summary>KEEP-001: local point (on the floor) of corner (<paramref name="cx"/>, <paramref name="cy"/>) of the room's 0.5 m furniture grid.</summary>
        public Vector3 RoomCellPoint(Room room, float cx, float cy)
        {
            var o = OriginOf(room);
            return new Vector3(o.x + room.Rect.x + cx * HallLayout.CellSize, 0f, o.y + room.Rect.y + cy * HallLayout.CellSize);
        }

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
        }

        void OnDestroy() => FreeMeshes();

        void OnRebound(FacilityState state)
        {
            Subscribe(state);
            Zone = state != null ? state.Rooms : null;
            Rebuild();
        }

        /// <summary>Listens to every room layout of the hall (plots and hall floor).</summary>
        void Subscribe(FacilityState state)
        {
            foreach (var l in _subscribed) l.Changed -= MarkDirty;
            _subscribed.Clear();
            if (state == null) return;
            foreach (var l in state.RoomLayouts) { _subscribed.Add(l); l.Changed += MarkDirty; }
        }

        void MarkDirty() => _dirty = true;

        /// <summary>CON-001: the other rooms' rects in the current pass's metres (a site keeps out of them).</summary>
        List<Rect> OtherRects(RoomLayout rooms, Room room)
        {
            var list = new List<Rect>();
            foreach (var o in rooms.Rooms)
                if (o != room) list.Add(new Rect(_origin.x + o.Rect.x, _origin.y + o.Rect.y, o.Rect.XMax - o.Rect.x, o.Rect.YMax - o.Rect.y));
            return list;
        }

        void LateUpdate()
        {
            HallSite();
            if (!_dirty && !WorkingRoomsChanged()) return;
            Rebuild();
        }

        // KI-065: which rooms worked when they were built here: only those have spots and an entrance for people.
        readonly List<int> _worked = new List<int>(), _worksNow = new List<int>();
        int _builtStamp;

        /// <summary>
        /// KI-065: equipment put in front of a door (or taken away) can close or open rooms without any room change. Only
        /// looked at after a hall change, and only a room that stops or starts working rebuilds: that sends everybody home.
        /// </summary>
        bool WorkingRoomsChanged()
        {
            var state = View != null ? View.State : null;
            if (state == null || _subscribed.Count == 0 || state.HallStamp == _builtStamp) return false; // (none subscribed: cleared, KI-127)
            _builtStamp = state.HallStamp;
            state.WorkingRooms(_worksNow);
            if (_worksNow.Count != _worked.Count) return true;
            for (int i = 0; i < _worked.Count; i++) if (_worksNow[i] != _worked[i]) return true;
            return false;
        }

        /// <summary>Hall-local x / z of cell (x, y) of the layout being built (the plot, or the hall floor's room grid).
        /// On the hall floor, the grid's edge lines (0 and width / depth) move out to the hall's real walls, which stand
        /// <see cref="HallMargin"/> beyond the grid: rooms and walls there meet the hall's wall instead of stopping short.</summary>
        Vector2 P(float x, float y) => _origin + new Vector2(Edge(x, _edgeW), Edge(y, _edgeD));
        float Edge(float u, int n) => !_hallPass ? u : u <= 0f ? u - HallMargin : u >= n ? u + HallMargin : u;
        int _edgeW, _edgeD;
        Transform _visits;
        readonly List<(PlotSide wall, float at, int length)> _plotHallDoors = new List<(PlotSide, float, int)>(); // hall-floor metres along that wall of the plots' hall doors
        // KI-121: every plot's street doors (hall-local metres): another plot's outer wall on the same line opens for them.
        readonly List<(RoomLayout layout, bool alongX, Vector2 centre, int length)> _streetDoors = new List<(RoomLayout, bool, Vector2, int)>();
        readonly List<(PlotSide wall, Vector3 centre, float width)> _hallDoorCentres = new List<(PlotSide, Vector3, float)>(); // KI-074: world centres, for the floor line's gaps
        HallBoundaryLines _boundaryLines;
        TrainingHallView _boundaryLinesOf;
        const float HallMargin = 0.5f; // TrainingHallBuilder: gridOrigin = hall inner corner + 0.5 m

        Material Facade => facadeOverride != null ? facadeOverride : kit != null ? kit.facade : null;
        /// <summary>A mesh set whose façade faces get the plinth strip (ART-008), if this hall has one.</summary>
        RoomMeshes Meshes() => Look(new RoomMeshes().TwoMetreTiles(hallWallMaterial, hallWainscotMaterial).WithPlinth(Facade, facadePlinthMaterial, facadePlinthHeight));
        RoomMeshes Look(RoomMeshes m) => City ? m.City(cityMaterial, Facade, HallFront, hallWainscotMaterial, hallWainscotTop)
                                       : RoomCity != null ? m.City(RoomCity, null, null, null, 1f) : m;
        /// <summary>CITY-001 step 2: the colour picture of the rooms' own details (every place; the hall's outside follows <see cref="cityMaterial"/>).</summary>
        Material RoomCity => kit != null ? kit.city : null;
        /// <summary>The hall's own outside (CITY-001: glass), else the rooms' façade.</summary>
        Material HallFront => hallFrontMaterial != null ? hallFrontMaterial : Facade;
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
            if (_hallSite != null) { Destroy(_hallSite.gameObject); _hallSite = null; } // back next frame, clear of new rooms
            var old = transform.Find(RootName);
            if (old != null) { old.name = RootName + "_Old"; old.gameObject.SetActive(false); Destroy(old.gameObject); }
            FreeMeshes();
            _origin = View.plotOrigin;
            _hallPass = false;
            var state = View.State;
            var rooms = Rooms;
            if (state != null) { _builtStamp = state.HallStamp; state.WorkingRooms(_worked); } // KI-065
            if (_facade == null) _facade = FindFacade();
            if (rooms == null || kit == null)
            {
                _facade?.SetRuntimeParts("Club", null, null, null, null);
                Rebuilt?.Invoke(this);
                return;
            }
            // A change to the plots since the last bind (a new side plot): listen to it too.
            int layouts = 0; foreach (var _ in state.RoomLayouts) layouts++;
            if (layouts != _subscribed.Count) Subscribe(state);

            var root = new GameObject(RootName).transform;
            root.SetParent(transform, false);
            var b = new Build
            {
                visual = Child("Visual", root),
                colliders = Child("Colliders", root),
                changing = Child("ChangingRoom", root),
                foyer = Child("Foyer", root),
                facadeRoot = Child("Facade", root),
                root = root,
                inside = Meshes(), closed = Meshes(), roofs = Look(new RoomMeshes()),
                space = _facade != null ? _facade.transform : transform,
            };
            _visits = Child("RoomSpots", root); // ROOM-006: café seats, gym, physio, office, showers

            // DR-048: every plot beside the hall (west / street plot first), each from its own origin.
            _plotHallDoors.Clear();
            _hallDoorCentres.Clear();
            _streetDoors.Clear();
            foreach (var layout in state.PlotLayouts)
            {
                var o = OriginOf(layout);
                foreach (var d in layout.Doors())
                {
                    if (d.otherId != -1) continue;
                    bool ax = d.side == PlotSide.South || d.side == PlotSide.North;
                    _streetDoors.Add((layout, ax, o + (ax ? new Vector2(d.at, d.line) : new Vector2(d.line, d.at)), d.length));
                }
            }
            foreach (var layout in state.PlotLayouts) BuildPlot(layout, b);
            _layout = null;
            CutBoundaryLines();

            // ROOM-003: rooms on the hall floor: thin walls all round (lower, so the camera sees in), no roof or façade.
            var hallRooms = HallRooms;
            if (hallRooms != null && hallRooms.Rooms.Count > 0)
            {
                _origin = HallOrigin;
                _hallPass = true;
                _layout = hallRooms;
                var hp = hallRooms.Plot;
                _edgeW = hp.width; _edgeD = hp.depth;
                var hDoors = hallRooms.Doors();
                var hWindows = hallRooms.Windows();
                var hOwner = Owners(hallRooms);
                var full = Sides(); var stub = Sides();
                var hallWallItems = Sides(); // KI-093: wall items on the hall's own outer walls, per side
                var sideCentre = new Dictionary<PlotSide, (Vector3 sum, int n)>();
                foreach (var room in hallRooms.Rooms)
                {
                    bool built = room.IsBuilt;
                    float h = built ? partitionHeight : ConstructionSite.WallHeight(room.DaysLeft); // CON-001
                    var g = room.Rect;
                    // Furniture and plates use the room's own grid (not stretched to the hall's walls).
                    var a = _origin + new Vector2(g.x, g.y);
                    var c = _origin + new Vector2(g.XMax, g.YMax);
                    var rect = Rect.MinMaxRect(a.x, a.y, c.x, c.y);
                    FloorStrips(room, built, b.inside, 0.004f, b.colliders);
                    BuildSides(room, h, built, hp, hOwner, hDoors, hWindows, b.inside, b.closed, full, stub, sideCentre, b.colliders);
                    // KI-097: furniture shows while the walls go up too (a ready-made room looked empty); wall items wait for the walls.
                    Furnish(hallRooms, room, rect, hDoors, b.inside, null, b.colliders, b.changing, b.foyer, root, hallWallItems, built);
                    if (built) NamePlate(hallRooms, room, rect, hDoors, b.inside, b.inside, null, root);
                    else ConstructionSite.Add(root, () => room.DaysLeft, rect, OuterT, 2, 1, OtherRects(hallRooms, room), MarkDirty);
                }
                LooseWalls(hallRooms, hOwner, hDoors, hWindows, b.inside, b.colliders, root);
                HallWallItems(hp, hallWallItems, b.visual);
                _origin = View.plotOrigin;
                _hallPass = false;
                _layout = null;
            }

            Keep(b.inside.Save(b.visual, "Rooms"));
            var closedR = Keep(b.closed.Save(b.facadeRoot, "Closed"));
            var roofR = Keep(b.roofs.Save(b.facadeRoot, "Roof"));
            foreach (var r in closedR) r.shadowCastingMode = ShadowCastingMode.On;

            var closedAll = new List<Renderer>(closedR);
            closedAll.AddRange(b.closedTexts);
            if (_facade != null)
                _facade.SetRuntimeParts("Club", b.panels, closedAll, new List<Renderer>(roofR), b.hasArea ? b.area : (Rect?)null);
            else foreach (var r in roofR) r.enabled = false; // no cutaway here: keep the rooms visible

            Rebuilt?.Invoke(this);
        }

        /// <summary>KI-074: the hall's floor boundary line breaks in front of the plots' hall doors (sites only).</summary>
        void CutBoundaryLines()
        {
            if (_boundaryLinesOf != View)
            {
                _boundaryLinesOf = View;
                _boundaryLines = View != null ? View.GetComponentInChildren<HallBoundaryLines>(true) : null;
            }
            if (_boundaryLines != null) _boundaryLines.Cut(_hallDoorCentres);
        }

        /// <summary>What one rebuild collects (shared by all plots).</summary>
        sealed class Build
        {
            public Transform visual, colliders, changing, foyer, facadeRoot, root, space;
            public RoomMeshes inside, closed, roofs;
            /// <summary>KI-080: street-door name plates' text, shown with the closed outer walls.</summary>
            public readonly List<Renderer> closedTexts = new List<Renderer>();
            public readonly List<FacadeCutaway.Panel> panels = new List<FacadeCutaway.Panel>();
            public Rect area;
            public bool hasArea;
        }

        Dictionary<PlotSide, RoomMeshes> Sides()
        {
            var d = new Dictionary<PlotSide, RoomMeshes>();
            foreach (PlotSide s in Enum.GetValues(typeof(PlotSide))) d[s] = Meshes();
            return d;
        }

        /// <summary>One plot's rooms, outer walls, roofs, the hall's wall towards it and its share of the façade cutaway.</summary>
        void BuildPlot(RoomLayout rooms, Build b)
        {
            _layout = rooms;
            _origin = OriginOf(rooms);
            _hallPass = false;
            var full = Sides(); var stub = Sides();
            var sideCentre = new Dictionary<PlotSide, (Vector3 sum, int n)>();

            var plot = rooms.Plot;
            var doors = rooms.Doors();
            var windows = rooms.Windows();
            var owner = Owners(rooms); // who owns each plot cell

            int index = 0;
            foreach (var room in rooms.Rooms)
            {
                var def = rooms.Settings.Find(room.Type);
                bool built = room.IsBuilt;
                float h = built ? (def != null ? def.height : 3.2f) : ConstructionSite.WallHeight(room.DaysLeft); // CON-001
                var g = room.Rect;
                var a = P(g.x, g.y);
                var c = P(g.XMax, g.YMax);
                var rect = Rect.MinMaxRect(a.x, a.y, c.x, c.y);

                // Floor (top at 0, over the ground / paving), strip by strip of the room's shape.
                FloorStrips(room, built, b.inside, 0.002f, b.colliders);

                BuildSides(room, h, built, plot, owner, doors, windows, b.inside, b.closed, full, stub, sideCentre, b.colliders);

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
                            b.roofs.Quad(Roof, new Vector3(c0.x - w0, y, c0.y - s0), new Vector3(c1.x + e0, y, c0.y - s0),
                                         new Vector3(c1.x + e0, y, c1.y + n0), new Vector3(c0.x - w0, y, c1.y + n0), Vector3.up);
                            if (City) RoofEdge(b.roofs, room, plot, owner, cx, cy, y);
                        }
                    NamePlate(rooms, room, rect, doors, b.inside, b.closed, b.closedTexts, b.root);
                }
                Furnish(rooms, room, rect, doors, b.inside, full, b.colliders, b.changing, b.foyer, b.root, null, built); // KI-097
                if (!built) ConstructionSite.Add(b.root, () => room.DaysLeft, rect, OuterT, 2, 1, OtherRects(rooms, room), MarkDirty);
                index++;
            }

            LooseWalls(rooms, owner, doors, windows, b.inside, b.colliders, b.root);

            var hallStub = Meshes();
            var hallDetail = Look(new RoomMeshes().TwoMetreTiles(hallWallMaterial, hallWainscotMaterial)); // reveals and frames: hidden while the camera is outside this wall
            bool ownWall = BuildsHallWall(plot.side);
            if (ownWall) BuildHallWall(rooms, plot, doors, owner, b.inside, b.closed, hallStub, hallDetail, b.colliders);

            // Door reveals: floor and sides through the hall wall (façade plane → hall inner wall).
            float t = HallWallThickness(plot);
            var n = Inward(plot.side);
            var axis = plot.AlongX ? Vector3.right : Vector3.forward;
            foreach (var d in doors)
            {
                if (d.otherId != -2) continue;
                float s = PlotAlong(plot, d.at), hw = (d.length - 2f * OpeningInset) / 2f;
                // The hall floor's rooms keep these doors open (hall-floor metres along the same wall).
                _plotHallDoors.Add((plot.side, s - (plot.AlongX ? HallOrigin.x : HallOrigin.y), d.length));
                _hallDoorCentres.Add((plot.side, transform.TransformPoint(HallW(plot.side, s, 0f, 0f)), d.length - 2f * OpeningInset));
                if (t <= 0.01f) continue;
                var f0 = HallW(plot.side, s - hw, -0.1f, t); var f1 = HallW(plot.side, s + hw, 0.002f, 0f);
                b.inside.Box(FloorOf(rooms.Find(d.roomId)), Vector3.Min(f0, f1), Vector3.Max(f0, f1));
                var dm = ownWall ? hallDetail : b.inside;
                dm.Quad(Wall, HallW(plot.side, s - hw, 0f, t), HallW(plot.side, s - hw, 0f, 0f), HallW(plot.side, s - hw, HallDoorTop, 0f), HallW(plot.side, s - hw, HallDoorTop, t), axis);
                dm.Quad(Wall, HallW(plot.side, s + hw, 0f, 0f), HallW(plot.side, s + hw, 0f, t), HallW(plot.side, s + hw, HallDoorTop, t), HallW(plot.side, s + hw, HallDoorTop, 0f), -axis);
                dm.Quad(Wall, HallW(plot.side, s - hw, HallDoorTop, t), HallW(plot.side, s + hw, HallDoorTop, t), HallW(plot.side, s + hw, HallDoorTop, 0f), HallW(plot.side, s - hw, HallDoorTop, 0f), Vector3.down);
            }
            if (ownWall)
            {
                var holder = new GameObject("HallWallDetail_" + plot.side).transform;
                holder.SetParent(b.visual, false);
                var rs = Keep(hallDetail.Save(holder, "Detail"));
                if (rs.Count > 0)
                    holder.gameObject.AddComponent<HallWallDetail>().Init(rs.ToArray(),
                        transform.TransformPoint(HallW(plot.side, PlotAlong(plot, (plot.hallY0 + plot.hallY1) / 2f), 0f, 0f)),
                        transform.TransformDirection(n));
            }

            // Façade cutaway: this plot's outer walls, one panel per side and material.
            string tag = plot.side == PlotSide.West ? "" : "_" + plot.side;
            foreach (PlotSide s in Enum.GetValues(typeof(PlotSide)))
            {
                if (full[s].IsEmpty) continue;
                var fr = Keep(full[s].Save(b.facadeRoot, $"Full_{s}{tag}"));
                var sr = Keep(stub[s].Save(b.facadeRoot, $"Stub_{s}{tag}", false));
                var c = sideCentre.TryGetValue(s, out var acc) && acc.n > 0 ? acc.sum / acc.n : Vector3.zero;
                var normal = -Inward(s);
                // A side may need several renderers (one per material): one panel each, sharing normal and centre.
                int k = Mathf.Max(fr.Count, sr.Count);
                for (int i = 0; i < k; i++)
                    b.panels.Add(new FacadeCutaway.Panel
                    {
                        cap = i < fr.Count ? fr[i] : null,
                        stub = i < sr.Count ? sr[i] : null,
                        normal = b.space.InverseTransformDirection(transform.TransformDirection(normal)),
                        centre = b.space.InverseTransformPoint(transform.TransformPoint(c)),
                    });
            }
            if (!hallStub.IsEmpty)
            {
                var mid = HallW(plot.side, PlotAlong(plot, (plot.hallY0 + plot.hallY1) / 2f), StubH / 2f, t);
                foreach (var r in Keep(hallStub.Save(b.facadeRoot, "Stub_HallWall" + tag, false)))
                    b.panels.Add(new FacadeCutaway.Panel
                    {
                        stub = r,
                        normal = b.space.InverseTransformDirection(transform.TransformDirection(-n)),
                        centre = b.space.InverseTransformPoint(transform.TransformPoint(mid)),
                    });
            }

            // The cutaway's open area takes in every plot.
            var pa = P(0, 0); var pb = P(plot.width, plot.depth);
            var q0 = b.space.InverseTransformPoint(transform.TransformPoint(new Vector3(pa.x - 0.5f, 0f, pa.y - 0.5f)));
            var q1 = b.space.InverseTransformPoint(transform.TransformPoint(new Vector3(pb.x + 0.5f, 0f, pb.y + 0.5f)));
            var area = Rect.MinMaxRect(Mathf.Min(q0.x, q1.x), Mathf.Min(q0.z, q1.z), Mathf.Max(q0.x, q1.x), Mathf.Max(q0.z, q1.z));
            if (!b.hasArea) { b.area = area; b.hasArea = true; }
            else b.area = Rect.MinMaxRect(Mathf.Min(b.area.xMin, area.xMin), Mathf.Min(b.area.yMin, area.yMin),
                                          Mathf.Max(b.area.xMax, area.xMax), Mathf.Max(b.area.yMax, area.yMax));
        }

        /// <summary>CITY-001: a white edge round a room's planted roof (square metre <paramref name="cx"/>, <paramref name="cy"/>), with an
        /// orange line at its foot. Not towards another room or the hall.</summary>
        void RoofEdge(RoomMeshes m, Room room, RoomPlot plot, Room[,] owner, int cx, int cy, float y)
        {
            const float up = 0.2f, down = 0.12f, lip = 0.1f, line = 0.05f;
            bool Free(int x, int z) => !room.Contains(x, z) && !plot.IsHallCell(x, z) && (x < 0 || z < 0 || x >= plot.width || z >= plot.depth || owner[x, z] == null);
            var a = P(cx, cy); var c = P(cx + 1, cy + 1);
            bool w = Free(cx - 1, cy), e = Free(cx + 1, cy), s = Free(cx, cy - 1), n = Free(cx, cy + 1);
            void Bar(float x0, float x1, float z0, float z1)
            {
                m.Colour = CityColour.White;
                m.Box(cityMaterial, new Vector3(x0, y - down, z0), new Vector3(x1, y + up, z1), true);
                m.Colour = CityColour.Orange;
                m.Box(cityMaterial, new Vector3(x0 + 0.03f, y - down - line, z0 + 0.03f), new Vector3(x1 - 0.03f, y - down, z1 - 0.03f), true);
            }
            const float o = OuterT + lip;
            float zs = a.y - (s ? o : 0f), zn = c.y + (n ? o : 0f);
            if (w) Bar(a.x - o, a.x, zs, zn);
            if (e) Bar(c.x, c.x + o, zs, zn);
            if (s) Bar(a.x, c.x, a.y - o, a.y);
            if (n) Bar(a.x, c.x, c.y, c.y + o);
        }

        // ---------------------------------------------------------------- The hall's wall (ROOM-003, DR-048)

        bool BuildsHallWall(PlotSide side) => side == PlotSide.West ? buildHallWall : builtHallWalls.Contains(side);

        /// <summary>Hall-local position of the hall's inner wall face on this side (x for west / east, z for south / north).</summary>
        float HallInner(PlotSide side)
        {
            const float cell = HallLayout.CellSize;
            switch (side)
            {
                case PlotSide.East: return View.gridOrigin.x + View.gridSize.x * cell + HallMargin;
                case PlotSide.South: return View.gridOrigin.z - HallMargin;
                case PlotSide.North: return View.gridOrigin.z + View.gridSize.y * cell + HallMargin;
                default: return View.gridOrigin.x - HallMargin;
            }
        }

        /// <summary>A point on the hall's wall on <paramref name="side"/>: <paramref name="s"/> hall-local metres along it,
        /// <paramref name="o"/> metres from its inner face towards the plot.</summary>
        Vector3 HallW(PlotSide side, float s, float y, float o)
        {
            float inner = HallInner(side);
            bool alongX = side == PlotSide.South || side == PlotSide.North;
            return (alongX ? new Vector3(s, y, inner) : new Vector3(inner, y, s)) - Inward(side) * o;
        }

        /// <summary>Hall-local metres along the hall edge of plot position <paramref name="a"/> (current plot origin).</summary>
        float PlotAlong(RoomPlot plot, float a) => plot.AlongX ? P(a, 0).x : P(0, a).y;

        /// <summary>Façade plane (the plot's hall edge) → hall inner face, in metres.</summary>
        float HallWallThickness(RoomPlot plot)
        {
            float edge = plot.AlongX ? P(0, plot.HallLine).y : P(plot.HallLine, 0).x;
            return Mathf.Abs(HallInner(plot.side) - edge);
        }

        readonly HashSet<PlotSide> _bakedStubOff = new HashSet<PlotSide>();

        /// <summary>
        /// The hall's wall along a plot (its baked one was taken out): the inner face (wall, wainscot, skirting) with a gap
        /// at every hall door, holes for the vent grilles and (DR-048) its windows, except where a room stands against a
        /// window (it gives way to plain wall); the façade face (shown while the wing is closed); a low stub where no room
        /// stands in front (shown while it is open and the camera is outside); colliders; door frames.
        /// </summary>
        void BuildHallWall(RoomLayout rooms, RoomPlot plot, List<RoomDoor> doors, Room[,] owner,
                           RoomMeshes inside, RoomMeshes closed, RoomMeshes stub, RoomMeshes detail, Transform colliders)
        {
            float t = HallWallThickness(plot); // façade plane → inner face
            if (t <= 0.01f) return;
            var side = plot.side;
            var n = Inward(side);               // into the hall
            var axis = plot.AlongX ? Vector3.right : Vector3.forward;
            float z0 = PlotAlong(plot, plot.hallY0), z1 = PlotAlong(plot, plot.hallY1);
            float originAlong = PlotAlong(plot, 0f);
            Vector3 W(float s, float y, float o) => HallW(side, s, y, o);

            // Is a room against the hall wall anywhere over [s0, s1] (hall-local metres)?
            bool RoomAgainst(float s0, float s1)
            {
                for (int a = Mathf.FloorToInt(s0 - originAlong); a < Mathf.CeilToInt(s1 - originAlong); a++)
                {
                    if (!plot.HallAt(a)) continue;
                    plot.CellAtHall(a, out int x, out int y);
                    if (x >= 0 && y >= 0 && x < plot.width && y < plot.depth && owner[x, y] != null) return true;
                }
                return false;
            }

            var doorGaps = new List<Gap>();
            foreach (var d in doors)
                if (d.otherId == -2) doorGaps.Add(new Gap { c = PlotAlong(plot, d.at), w = d.length - 2f * OpeningInset, top = HallDoorTop });
            var vents = new List<Gap>();
            var glazed = new List<Gap>();
            if (side == PlotSide.West)
                foreach (var v in hallWallVents) vents.Add(new Gap { c = v.x, w = v.y, bottom = v.z, top = v.w, window = true });
            foreach (var o in hallWallOpenings)
            {
                if (o.side != side) continue;
                var gp = new Gap { c = o.centre, w = o.width, bottom = o.sill, top = o.head, window = true };
                if (o.vent) vents.Add(gp);
                else if (!RoomAgainst(o.centre - o.width / 2f, o.centre + o.width / 2f)) glazed.Add(gp); // windows give way
            }
            var innerGaps = new List<Gap>(doorGaps); innerGaps.AddRange(vents); innerGaps.AddRange(glazed);

            // Inner face, in its three bands.
            var bands = new[] { (hallSkirtingMaterial, 0f, hallSkirtingTop), (hallWainscotMaterial, hallSkirtingTop, hallWainscotTop), (hallWallMaterial, hallWainscotTop, hallHeight) };
            foreach (var sp in Spans(z0, z1, innerGaps))
            {
                float top = sp.cap < 0f ? hallHeight : Mathf.Min(sp.cap, hallHeight);
                foreach (var (mat, l0, l1) in bands)
                {
                    var m = mat != null ? mat : hallWallMaterial;
                    float y0 = Mathf.Max(sp.y0, l0), y1 = Mathf.Min(top, l1);
                    if (y1 > y0 + 0.001f) detail.Quad(m, W(sp.s0, y0, 0f), W(sp.s1, y0, 0f), W(sp.s1, y1, 0f), W(sp.s0, y1, 0f), n);
                }
            }
            // Holes (vents, windows): line their sides so the wall reads as thick; a vent's back is the façade.
            void Reveal(Gap v, Material mat)
            {
                float a = v.c - v.w / 2f, c = v.c + v.w / 2f;
                detail.Quad(mat, W(a, v.bottom, t), W(a, v.bottom, 0f), W(a, v.top, 0f), W(a, v.top, t), axis);
                detail.Quad(mat, W(c, v.bottom, 0f), W(c, v.bottom, t), W(c, v.top, t), W(c, v.top, 0f), -axis);
                detail.Quad(mat, W(a, v.bottom, 0f), W(c, v.bottom, 0f), W(c, v.bottom, t), W(a, v.bottom, t), Vector3.up);
                detail.Quad(mat, W(a, v.top, t), W(c, v.top, t), W(c, v.top, 0f), W(a, v.top, 0f), Vector3.down);
            }
            foreach (var v in vents)
            {
                Reveal(v, hallWallMaterial);
                float a = v.c - v.w / 2f, c = v.c + v.w / 2f;
                detail.Quad(HallFront, W(a, v.bottom, t), W(c, v.bottom, t), W(c, v.top, t), W(a, v.top, t), n); // back of the hole
            }
            var glass = hallGlassMaterial != null ? hallGlassMaterial : kit.glass;
            var frame = hallWindowFrameMaterial != null ? hallWindowFrameMaterial : Frame;
            foreach (var g in glazed)
            {
                Reveal(g, hallWallMaterial);
                float a = g.c - g.w / 2f, c = g.c + g.w / 2f, mid = t * 0.5f;
                // KI-075: a window standing on the wainscot gets its sill ledge (the first hall's baked one ran the whole wall,
                // across the doors of the rooms built against it; HallWallOpener strips it).
                if (City)
                {
                    // CITY-001: a white frame with a round opening and an orange edge, one slim bar in the middle.
                    foreach (var m in new[] { closed, detail })
                    {
                        m.RoundFrame(cityMaterial, W, a, c, g.bottom, g.top, 0.07f, 0f, 0.42f, mid - 0.06f, mid + 0.06f, CityColour.White, CityColour.Orange);
                        m.Colour = CityColour.Charcoal;
                        var b0 = W(g.c - 0.02f, g.bottom + 0.07f, mid - 0.02f); var b1 = W(g.c + 0.02f, g.top - 0.07f, mid + 0.02f);
                        m.Box(cityMaterial, Vector3.Min(b0, b1), Vector3.Max(b0, b1));
                        m.Colour = CityColour.White;
                    }
                }
                else if (frame != null && Mathf.Abs(g.bottom - hallWainscotTop) < 0.01f)
                {
                    var la = W(a, g.bottom - SillLedgeH, -SillLedgeDepth); var lb = W(c, g.bottom, 0f);
                    detail.Box(frame, Vector3.Min(la, lb), Vector3.Max(la, lb), true);
                }
                // Glass: seen from the hall (always) and from outside (with the façade, while the wing is closed).
                detail.Quad(hallWindowInsideMaterial != null ? hallWindowInsideMaterial : glass, W(a, g.bottom, mid), W(c, g.bottom, mid), W(c, g.top, mid), W(a, g.top, mid), n);
                // CITY-001: the outside pane reaches into the wall, or slanting sun slips past its edge and draws thin lines on the floor.
                float e = City ? 0.15f : 0f;
                closed.Quad(glass, W(a - e, g.bottom - e, mid), W(c + e, g.bottom - e, mid), W(c + e, g.top + e, mid), W(a - e, g.top + e, mid), -n);
                if (frame != null && !City)
                {
                    // Solid bars with the façade (closed wing) and with the hall-side detail (shown from the hall side only).
                    void Bar(float s0, float y0, float s1, float y1)
                    {
                        var fa = W(s0, y0, mid - 0.04f); var fb = W(s1, y1, mid + 0.04f);
                        closed.Box(frame, Vector3.Min(fa, fb), Vector3.Max(fa, fb), true);
                        detail.Box(frame, Vector3.Min(fa, fb), Vector3.Max(fa, fb), true);
                    }
                    Bar(a, g.bottom, c, g.bottom + FrameW);
                    Bar(a, g.top - FrameW, c, g.top);
                    for (float m = a; m < c - 0.01f; m += Mathf.Max(0.5f, (c - a) / Mathf.Max(1, Mathf.RoundToInt((c - a) / 1.2f))))
                        Bar(m, g.bottom, m + FrameW, g.top);
                    Bar(c - FrameW, g.bottom, c, g.top);
                }
            }
            // Door frames (through the wall) on the hall side.
            foreach (var gp in doorGaps)
                if (!City) FrameAround(detail, W, gp, gp.top, -0.01f, t + 0.01f);
                else
                {
                    // CITY-001: the orange ring with a line of light. The door itself (hole, collider) stays as it is.
                    float d0 = gp.c - gp.w / 2f, d1 = gp.c + gp.w / 2f;
                    detail.RoundFrame(cityMaterial, W, d0, d1, 0f, gp.top, 0.02f, HallRing, 0.45f, -0.07f, t + 0.01f, CityColour.Orange, CityColour.Orange, true, 7);
                    detail.RoundFrame(cityMaterial, W, d0, d1, 0f, gp.top, 0.05f, -0.02f, 0.43f, -0.03f, 0.02f, CityColour.Glow, CityColour.Glow, true, 7);
                }

            // Façade face (to the parapet top, past the corners like the other façades) and the low stub where no room is in front.
            float f0 = z0 - t, f1 = z1 + t;
            var outerGaps = new List<Gap>(doorGaps); outerGaps.AddRange(glazed);
            foreach (var sp in Spans(f0, f1, outerGaps))
            {
                float top = sp.cap < 0f ? hallParapetTop : Mathf.Min(sp.cap, hallParapetTop);
                if (top > sp.y0) closed.Quad(HallFront, W(sp.s0, sp.y0, t), W(sp.s1, sp.y0, t), W(sp.s1, top, t), W(sp.s0, top, t), -n);
            }
            float runStart = f0;
            bool open = true;
            for (int a = plot.hallY0; a <= plot.hallY1; a++)
            {
                bool free = true;
                if (a < plot.hallY1) { plot.CellAtHall(a, out int x, out int y); free = owner[x, y] == null; }
                float s = a >= plot.hallY1 ? f1 : PlotAlong(plot, a);
                if (free == open) continue;
                if (open && s > runStart) StubRun(runStart, s);
                runStart = a == plot.hallY0 ? f0 : s;
                open = free;
            }
            if (open && f1 > runStart) StubRun(runStart, f1);
            void StubRun(float a, float c)
            {
                stub.Quad(HallFront, W(a, 0f, t), W(c, 0f, t), W(c, StubH, t), W(a, StubH, t), -n);
                stub.Quad(City ? cityMaterial : Facade, W(a, StubH, 0f), W(c, StubH, 0f), W(c, StubH, t), W(a, StubH, t), Vector3.up);
            }

            // Colliders: the wall between the hall doors.
            foreach (var sp in Spans(z0, z1, doorGaps))
            {
                if (sp.y0 > 0.01f) continue;
                Collider(colliders, Vector3.Min(W(sp.s0, 0f, 0f), W(sp.s1, hallHeight, t)), Vector3.Max(W(sp.s0, 0f, 0f), W(sp.s1, hallHeight, t)));
            }

            // The baked low stub of this wall (the west one had the old door in it): the runtime one replaces it.
            if (_facade != null && _bakedStubOff.Add(side))
                foreach (var wing in _facade.wings)
                    foreach (var p in wing.panels)
                        if (p.stub != null && p.stub.name == $"Hall_{side}_Stub") { p.stub.enabled = false; p.stub = null; }
        }

        List<MeshRenderer> Keep(List<MeshRenderer> renderers)
        {
            foreach (var r in renderers) _meshes.Add(r.GetComponent<MeshFilter>().sharedMesh);
            return renderers;
        }

        /// <summary>KI-127: another hall is shown: its rooms go. The next bind builds them anew.</summary>
        public void Clear()
        {
            Subscribe(null);
            Zone = null;
            _dirty = false;
            if (_hallSite != null) { Destroy(_hallSite.gameObject); _hallSite = null; }
            var old = transform.Find(RootName);
            if (old != null) { old.name = RootName + "_Old"; old.gameObject.SetActive(false); Destroy(old.gameObject); }
            FreeMeshes();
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
        /// Each strip also gets a collider: the NavMesh is baked from colliders, and without them it lay on the ground
        /// 0.1 m below the floor, so people in rooms (the tournament hall's players) stood with their feet in it.
        void FloorStrips(Room room, bool built, RoomMeshes inside, float top, Transform colliders)
        {
            var mat = built ? FloorOf(room) : (kit.buildingSite != null ? kit.buildingSite : FloorOf(room));
            foreach (var st in room.Strips())
            {
                var a = P(st.x, st.y); var b = P(st.XMax, st.YMax);
                inside.Box(mat, new Vector3(a.x, -0.1f, a.y), new Vector3(b.x, top, b.y));
                if (colliders != null) Collider(colliders, new Vector3(a.x, top - 0.1f, a.y), new Vector3(b.x, top, b.y)).name = "Col_Floor";
            }
        }

        /// <summary>
        /// ROOM-004: every wall round a room of any shape: its outline edges grouped by side and line into runs of the
        /// same neighbour (another room = a partition, the hall's wall = an inner skin, outside = an outer wall).
        /// </summary>
        void BuildSides(Room room, float h, bool built, RoomPlot plot, Room[,] owner, List<RoomDoor> doors, List<RoomDoor> windows,
                        RoomMeshes inside, RoomMeshes closed, Dictionary<PlotSide, RoomMeshes> full, Dictionary<PlotSide, RoomMeshes> stub,
                        Dictionary<PlotSide, (Vector3 sum, int n)> centres, Transform colliders)
        {
            var g = room.Rect;
            (Beyond kind, Room other) At(int x, int y)
            {
                if (!_hallPass && plot.IsHallCell(x, y)) return (Beyond.Hall, null);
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
                            Run(room, side, line, u0, u1, cur.kind, cur.other, h, built, doors, windows, inside, closed, full, stub, centres, colliders);
                            start = -1;
                        }
                        if (edge && start < 0) { start = c; cur = here; }
                    }
                }
            }
        }

        /// <summary>ROOM-004: walls that close no room (free-standing, or inside one room): a plain thin wall.</summary>
        void LooseWalls(RoomLayout rooms, Room[,] owner, List<RoomDoor> doors, List<RoomDoor> windows, RoomMeshes inside, Transform colliders, Transform root)
        {
            var building = new List<WallSegment>();
            var p = rooms.Plot;
            Room Cell(int x, int y) => x >= 0 && y >= 0 && x < p.width && y < p.depth ? owner[x, y] : null;
            var mat = _hallPass && hallWallMaterial != null ? hallWallMaterial : Wall;
            foreach (var w in rooms.Walls)
            {
                var a = w.Vertical ? Cell(w.X - 1, w.Y) : Cell(w.X, w.Y - 1);
                var b = w.Vertical ? Cell(w.X, w.Y) : Cell(w.X, w.Y);
                if (a != b) continue; // a room's wall: built with the room
                float h = w.IsBuilt ? partitionHeight : ConstructionSite.WallHeight(w.DaysLeft); // CON-001
                if (!w.IsBuilt) building.Add(w);
                var p0 = w.Vertical ? P(w.X, w.Y) : P(w.X, w.Y);
                var p1 = w.Vertical ? P(w.X, w.Y + 1) : P(w.X + 1, w.Y);
                var min = w.Vertical ? new Vector3(p0.x - PartitionT / 2f, 0f, p0.y) : new Vector3(p0.x, 0f, p0.y - PartitionT / 2f);
                var max = w.Vertical ? new Vector3(p1.x + PartitionT / 2f, h, p1.y) : new Vector3(p1.x, h, p1.y + PartitionT / 2f);
                inside.Box(a != null ? WallOf(a) : mat, min, max, true);
                Collider(colliders, min, max);
            }
            WallSites(building, root);
        }

        /// <summary>CON-001: one building site per straight run of free-standing wall under construction.</summary>
        void WallSites(List<WallSegment> building, Transform root)
        {
            building.Sort((a, b) => a.Vertical != b.Vertical ? a.Vertical.CompareTo(b.Vertical)
                                  : a.Vertical ? (a.X != b.X ? a.X.CompareTo(b.X) : a.Y.CompareTo(b.Y))
                                  : (a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X)));
            for (int i = 0; i < building.Count;)
            {
                var first = building[i];
                int n = 1;
                while (i + n < building.Count)
                {
                    var next = building[i + n];
                    if (next.Vertical != first.Vertical || next.DaysLeft != first.DaysLeft) break;
                    if (first.Vertical ? next.X != first.X || next.Y != first.Y + n : next.Y != first.Y || next.X != first.X + n) break;
                    n++;
                }
                var p0 = P(first.X, first.Y);
                var p1 = first.Vertical ? P(first.X, first.Y + n) : P(first.X + n, first.Y);
                ConstructionSite.Add(root, () => first.DaysLeft, Rect.MinMaxRect(p0.x, p0.y, p1.x, p1.y), PartitionT / 2f, 1, 1,
                                     new List<Rect>(), MarkDirty);
                i += n;
            }
        }

        ConstructionSite _hallSite;

        /// <summary>CON-001: scaffolding against the hall's outside while it is being upgraded.</summary>
        void HallSite()
        {
            var state = View != null ? View.State : null;
            if (state == null || !state.IsUpgrading || _hallSite != null) return;
            var others = new List<Rect>();
            foreach (var l in state.RoomLayouts)
            {
                if (l.Plot.inHall) continue;
                var o = OriginOf(l);
                foreach (var r in l.Rooms) others.Add(new Rect(o.x + r.Rect.x, o.y + r.Rect.y, r.Rect.XMax - r.Rect.x, r.Rect.YMax - r.Rect.y));
            }
            var size = new Vector2(View.gridSize.x, View.gridSize.y) * HallLayout.CellSize;
            var rect = new Rect(HallOrigin - Vector2.one * HallMargin, size + Vector2.one * (2f * HallMargin));
            _hallSite = ConstructionSite.Add(transform, () => state.UpgradeDaysLeft, rect, HallWallFace, 2, 2, others, null);
        }

        const float HallWallFace = 0.45f; // the hall's outer walls are about 0.4 m thick

        void Run(Room room, PlotSide side, float line, int u0, int u1, Beyond kind, Room other, float h, bool built, List<RoomDoor> doors, List<RoomDoor> windows,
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
                    if (RoomCity == null) inside.Box(wall, min, max, sp.y0 > 0.01f);
                    else HalfPartition(inside, wall, room, W, sp, y1, inward, alongX);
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
                // The plots' hall doors open through the hall's walls: a hall room lining that wall leaves them open.
                bool onEdge = side == PlotSide.West || side == PlotSide.South ? line <= 0f : line >= (side == PlotSide.East ? _edgeW : _edgeD);
                if (_hallPass && onEdge)
                    foreach (var (hallWall, at, length) in _plotHallDoors)
                        if (hallWall == side && at > u0 && at < u1) gaps.Add(new Gap { c = at, w = length - 2f * OpeningInset, top = HallDoorTop });
                foreach (var sp in Spans(u0, u1, gaps))
                {
                    float y1 = sp.cap < 0f ? h : Mathf.Min(sp.cap, h);
                    // Plot: on the hall wall's line, just behind it. Hall floor: the line is the hall wall's inner face, so in front of it.
                    float off = _hallPass ? -0.02f : 0.005f;
                    if (y1 > sp.y0) InnerFace(inside, wall, room, W, sp.s0, sp.s1, sp.y0, y1, off, inward);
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
            // KI-121: a street door of the plot next door, in a wall back to back with this one, goes through this wall too.
            foreach (var (lay, ax, c, len) in _streetDoors)
            {
                if (lay == _layout || ax != alongX) continue;
                var at0 = W(0f, 0f, 0f);
                float lineAt = alongX ? at0.z : at0.x, doorLine = alongX ? c.y : c.x;
                if (Mathf.Abs(lineAt - doorLine) > OuterT * 2f + 0.05f) continue;
                float u = (alongX ? c.x : c.y) - (alongX ? _origin.x : _origin.y);
                if (u > u0 && u < u1) gapsOut.Add(new Gap { c = u, w = len - 2f * OpeningInset, top = StreetDoorTop });
            }
            var outer = -inward;
            // Two rooms at an inner corner: their thick walls share a corner square, so one run's top and every run's ends lie a hair back.
            float topBack = alongX ? Hair : 0f;
            void Wall3(RoomMeshes m, float top, Material inner, Material face, bool glass)
            {
                foreach (var sp in Spans(u0, u1, gapsOut))
                {
                    float y1 = sp.cap < 0f ? top : Mathf.Min(sp.cap, top);
                    if (y1 <= sp.y0) continue;
                    float s0 = sp.s0, s1 = sp.s1, y0 = sp.y0;
                    InnerFace(m, inner, room, W, s0, s1, y0, y1, 0f, inward);
                    m.Quad(face, W(s0, y0, OuterT), W(s1, y0, OuterT), W(s1, y1, OuterT), W(s0, y1, OuterT), outer);
                    float yt = sp.cap < 0f ? y1 - topBack : y1;
                    m.Quad(face, W(s0, yt, 0f), W(s1, yt, 0f), W(s1, yt, OuterT), W(s0, yt, OuterT), Vector3.up); // top or sill
                    if (y0 > 0.01f) m.Quad(face, W(s0, y0, 0f), W(s1, y0, 0f), W(s1, y0, OuterT), W(s0, y0, OuterT), Vector3.down); // lintel soffit
                }
                // Ends of the run: close the wall's thickness (corners and door jambs read as solid).
                float e0 = u0 + Hair, e1 = u1 - Hair;
                m.Quad(face, W(e0, 0f, 0f), W(e0, 0f, OuterT), W(e0, top, OuterT), W(e0, top, 0f), alongX ? Vector3.left : Vector3.back);
                m.Quad(face, W(e1, 0f, OuterT), W(e1, 0f, 0f), W(e1, top, 0f), W(e1, top, OuterT), alongX ? Vector3.right : Vector3.forward);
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
                InnerFace(m, wall, room, W, sp.s0, sp.s1, sp.y0, y1, t, inward);
                m.Quad(outer, W(sp.s0, sp.y0, 0f), W(sp.s1, sp.y0, 0f), W(sp.s1, y1, 0f), W(sp.s0, y1, 0f), -inward);
                m.Colour = CityColour.White;
                m.Quad(RoomCity != null ? RoomCity : outer, W(sp.s0, y1, t), W(sp.s1, y1, t), W(sp.s1, y1, 0f), W(sp.s0, y1, 0f), Vector3.up);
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
            var rooms = _layout ?? Rooms;
            int rowY = side == PlotSide.South ? line : line - 1;        // the room's row
            int outY = side == PlotSide.South ? line - 1 : line;        // the row outside the wall
            int cx = low ? end - 1 : end;                               // the column past the end
            if (room.Contains(cx, rowY)) return false;                  // the room goes on: a concave joint
            foreach (var r in rooms.Rooms)
                if (r.Contains(cx, outY) || r.Contains(cx, rowY)) return false;
            return !rooms.Plot.IsHallCell(cx, outY);
        }

        /// <summary>An opening in a wall run: centre and width (plot cells = metres along the wall), sill (0 for doors) and head.</summary>
        internal struct Gap { public float c, w, bottom, top; public bool window; }

        internal struct Span { public float s0, s1, y0, cap; }

        /// <summary>
        /// Wall pieces (<see cref="Span.cap"/> &lt; 0 = up to the wall top). The solid parts of a wall from <paramref name="u0"/> to <paramref name="u1"/> around its openings. Openings may
        /// overlap (a door under a high vent): each stretch between opening edges is open wherever any opening covering it
        /// is, and solid in between (it used to make the wall solid under the vent, right through the door).
        /// </summary>
        internal static IEnumerable<Span> Spans(float u0, float u1, List<Gap> gaps)
        {
            if (gaps == null || gaps.Count == 0) { if (u1 > u0) yield return new Span { s0 = u0, s1 = u1, y0 = 0f, cap = -1f }; yield break; }
            var edges = new List<float> { u0, u1 };
            foreach (var gp in gaps)
            {
                float g0 = Mathf.Max(u0, gp.c - gp.w / 2f), g1 = Mathf.Min(u1, gp.c + gp.w / 2f);
                if (g1 > g0) { edges.Add(g0); edges.Add(g1); }
            }
            edges.Sort();
            var open = new List<(float b, float t)>();
            float runS0 = u0;
            bool runOpen = false; // a stretch with no opening, waiting to be merged with the next plain one
            for (int i = 0; i + 1 < edges.Count; i++)
            {
                float a = edges[i], c = edges[i + 1];
                if (c - a < 0.0005f) continue;
                float mid = (a + c) / 2f;
                open.Clear();
                foreach (var gp in gaps)
                    if (mid > gp.c - gp.w / 2f && mid < gp.c + gp.w / 2f) open.Add((gp.bottom > 0.01f ? gp.bottom : 0f, gp.top));
                if (open.Count == 0)
                {
                    if (!runOpen) { runS0 = a; runOpen = true; }
                    continue;
                }
                if (runOpen) { yield return new Span { s0 = runS0, s1 = a, y0 = 0f, cap = -1f }; runOpen = false; }
                open.Sort((x, y) => x.b.CompareTo(y.b));
                float y0 = 0f;
                foreach (var (b, t) in open)
                {
                    if (b > y0 + 0.001f) yield return new Span { s0 = a, s1 = c, y0 = y0, cap = b };
                    y0 = Mathf.Max(y0, t);
                }
                yield return new Span { s0 = a, s1 = c, y0 = y0, cap = -1f };
            }
            if (runOpen) yield return new Span { s0 = runS0, s1 = u1, y0 = 0f, cap = -1f };
        }

        const float SkirtingTop = 0.1f, SkirtingLine = 0.03f;
        /// <summary>How far a wall's top or end lies behind the wall it meets: two faces in one plane flicker.</summary>
        const float Hair = 0.004f;

        /// <summary>CITY-001: the accent colour of a room's skirting line: orange where guests meet, blue where people train and work,
        /// turquoise for water and health, gold at Crown Bay.</summary>
        internal static CityColour AccentOf(RoomType purpose)
        {
            switch (purpose)
            {
                case RoomType.Gym: case RoomType.TournamentHall: case RoomType.Changing: case RoomType.Office: return CityColour.Blue;
                case RoomType.Showers: case RoomType.Physio: return CityColour.Teal;
                case RoomType.Spa: case RoomType.TvStudio: case RoomType.Academy: case RoomType.RobotLab: return CityColour.Gold;
                default: return CityColour.Orange;
            }
        }

        /// <summary>A wall's face towards the room; one that stands on the floor gets a dark skirting with a line in the room's accent.</summary>
        void InnerFace(RoomMeshes m, Material wall, Room room, Func<float, float, float, Vector3> W, float s0, float s1, float y0, float y1, float off, Vector3 inward)
        {
            float line = SkirtingTop + SkirtingLine;
            if (RoomCity != null && y0 < 0.01f && y1 > line)
            {
                m.Colour = CityColour.Charcoal;
                m.Quad(RoomCity, W(s0, y0, off), W(s1, y0, off), W(s1, SkirtingTop, off), W(s0, SkirtingTop, off), inward);
                m.Colour = AccentOf(room.Purpose);
                m.Quad(RoomCity, W(s0, SkirtingTop, off), W(s1, SkirtingTop, off), W(s1, line, off), W(s0, line, off), inward);
                y0 = line;
            }
            m.Quad(wall, W(s0, y0, off), W(s1, y0, off), W(s1, y1, off), W(s0, y1, off), inward);
        }

        /// <summary>A room's half of the wall to its neighbour: its face, a white cap, the ends and, over an opening, the underside.</summary>
        void HalfPartition(RoomMeshes m, Material wall, Room room, Func<float, float, float, Vector3> W, Span sp, float y1, Vector3 inward, bool alongX)
        {
            float half = -PartitionT / 2f, s0 = sp.s0, s1 = sp.s1, y0 = sp.y0;
            InnerFace(m, wall, room, W, s0, s1, y0, y1, half, inward);
            m.Colour = CityColour.White;
            float cap = y1 - Hair, e0 = s0 + Hair, e1 = s1 - Hair;
            m.Quad(RoomCity, W(s0, cap, 0f), W(s1, cap, 0f), W(s1, cap, half), W(s0, cap, half), Vector3.up);
            m.Quad(RoomCity, W(e0, y0, 0f), W(e0, y0, half), W(e0, cap, half), W(e0, cap, 0f), alongX ? Vector3.left : Vector3.back);
            m.Quad(RoomCity, W(e1, y0, half), W(e1, y0, 0f), W(e1, cap, 0f), W(e1, cap, half), alongX ? Vector3.right : Vector3.forward);
            if (y0 > 0.01f) m.Quad(RoomCity, W(s0, y0, 0f), W(s1, y0, 0f), W(s1, y0, half), W(s0, y0, half), Vector3.down);
        }

        /// <summary>A thin frame (jambs, head, and a sill for windows) around a gap, spanning the wall from <paramref name="out0"/>
        /// to <paramref name="out1"/> (metres outward of the wall line).</summary>
        void FrameAround(RoomMeshes m, Func<float, float, float, Vector3> W, Gap gp, float top, float out0, float out1)
        {
            if (RoomCity != null)
            {
                // CITY-001: rounded corners at the top (a window: all four); the hole and the way through stay as they are.
                bool door = gp.bottom <= 0.01f;
                m.RoundFrame(RoomCity, W, gp.c - gp.w / 2f, gp.c + gp.w / 2f, gp.bottom, top, FrameW, 0f, door ? Mathf.Min(0.28f, gp.w * 0.25f) : 0.2f,
                             out0, out1, CityColour.White, CityColour.Orange, door);
                return;
            }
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

        const int NotWalkableArea = 1; // Unity's built-in "Not Walkable" NavMesh area
        /// <summary>KI-098: a barrier's solid part for walking: its panel (m thick) and the open stretch at each end (m).</summary>
        const float BarrierThickness = RoomWalk.BarrierThickness, BarrierEndGap = RoomWalk.BarrierEndGap; // same shape as the walk check

        static GameObject Collider(Transform parent, Vector3 min, Vector3 max)
        {
            var go = new GameObject("Col_Wall");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = (min + max) / 2f;
            var size = max - min;
            go.AddComponent<BoxCollider>().size = new Vector3(Mathf.Max(size.x, 0.1f), Mathf.Max(size.y, 0.1f), Mathf.Max(size.z, 0.1f));
            return go;
        }

        // ---------------------------------------------------------------- Furniture and markers

        /// <summary>
        /// The room's placed furniture (prefab pivot = footprint centre, front = +Z, like hall equipment), merged per
        /// material; colliders for solid items; people's markers from the furniture of a room that works; the canopy over
        /// each street door.
        /// </summary>
        /// <summary>
        /// KI-090: how far the wall behind a wall item reaches into the room past the grid line (the item hangs on that face):
        /// a wall between two rooms is centred on the line (half a partition), a hall room's wall towards the hall floor
        /// stands wholly inside the room (a partition); outer walls start at the line (0); the hall's own walls, seen from a
        /// room on the hall floor, lie HallMargin beyond the grid's edge (negative: the item moves back to them, KI-093).
        /// </summary>
        float WallDepthInRoom(RoomLayout rooms, Room room, EquipmentDefinition def, PlacedItem item)
        {
            var plot = rooms.Plot;
            float depth = float.MinValue;
            foreach (var (x, y) in rooms.CellsBehind(room, def, item.X, item.Y, item.Rotation, out _))
            {
                bool onPlot = x >= 0 && y >= 0 && x < plot.width && y < plot.depth;
                // KI-093: in a room on the hall floor, the hall's own wall face lies HallMargin beyond the grid's edge.
                float d = !onPlot ? (_hallPass ? -HallMargin : 0f)
                        : rooms.RoomAt(x, y) != null ? PartitionT / 2f
                        : _hallPass ? PartitionT : 0f;
                depth = Mathf.Max(depth, d);
            }
            return depth == float.MinValue || depth == 0f ? 0f : depth + 0.005f;
        }

        /// <summary>
        /// KI-093: wall items hung on the hall's own outer walls (from rooms on the hall floor) show only while the camera
        /// is on the hall side of that wall, like the wall's inner face (<see cref="HallWallDetail"/>): when the façade
        /// cutaway drops that wall they no longer float in the air.
        /// </summary>
        void HallWallItems(RoomPlot hp, Dictionary<PlotSide, RoomMeshes> items, Transform parent)
        {
            foreach (var kv in items)
            {
                if (kv.Value.IsEmpty) continue;
                var side = kv.Key;
                var holder = new GameObject("HallWallItems_" + side).transform;
                holder.SetParent(parent, false);
                var rs = Keep(kv.Value.Save(holder, "Items"));
                if (rs.Count == 0) continue;
                // A point on the wall's grid line (the hall's inner face lies a little further out, HallMargin).
                float x = side == PlotSide.West ? _origin.x : side == PlotSide.East ? _origin.x + hp.width : _origin.x + hp.width / 2f;
                float z = side == PlotSide.South ? _origin.y : side == PlotSide.North ? _origin.y + hp.depth : _origin.y + hp.depth / 2f;
                holder.gameObject.AddComponent<HallWallDetail>().Init(rs.ToArray(),
                    transform.TransformPoint(new Vector3(x, 0f, z)), transform.TransformDirection(Inward(side)));
            }
        }

        void Furnish(RoomLayout rooms, Room room, Rect rect, List<RoomDoor> doors, RoomMeshes inside, Dictionary<PlotSide, RoomMeshes> full,
                     Transform colliders, Transform changing, Transform foyer, Transform root, Dictionary<PlotSide, RoomMeshes> hallWall = null,
                     bool built = true)
        {
            var origin = _origin + new Vector2(room.Rect.x, room.Rect.y); // the room's own grid (not stretched to the hall's walls)
            bool works = rooms.Status(room).Works;
            const float cell = HallLayout.CellSize;
            foreach (var item in room.Furniture.Items)
            {
                var def = item.Definition;
                _itemMachine = null;
                if (!built && def.onWall) continue; // the walls are only a 1 m stub while they go up
                var fp = def.FootprintFor(item.Rotation);
                var c = new Vector3(origin.x + (item.X + fp.x / 2f) * cell, 0f, origin.y + (item.Y + fp.y / 2f) * cell);
                var rot = Quaternion.Euler(0f, item.Rotation * 90f, 0f);
                if (def.prefab != null)
                {
                    var inst = Instantiate(def.prefab, transform);
                    // KI-090: a wall item hangs on the wall's face, not on the grid line inside the wall.
                    inst.transform.localPosition = def.onWall ? c + rot * Vector3.forward * WallDepthInRoom(rooms, room, def, item) : c;
                    inst.transform.localRotation = rot;
                    DressHallItem(inst, item); // BUILD-010: a table's colour and add-ons (hall equipment in a room)
                    // KI-082: a screen or board on an outer wall goes with that wall's full height (hidden with it when the
                    // cutaway drops the wall to a stub), not floating over the stub.
                    var meshes = inside;
                    if (def.onWall && full != null)
                    {
                        var behind = rooms.CellsBehind(room, def, item.X, item.Y, item.Rotation, out var wallSide);
                        foreach (var back in behind)
                            if (rooms.IsOutside(back.x, back.y) && full.TryGetValue(wallSide, out var outer)) { meshes = outer; break; }
                    }
                    // KI-093: a room on the hall floor: a wall item whose wall is the hall's own outer wall (behind it lies
                    // off the hall floor) goes with that wall.
                    if (def.onWall && hallWall != null)
                    {
                        var p = rooms.Plot;
                        var behind = rooms.CellsBehind(room, def, item.X, item.Y, item.Rotation, out var wallSide);
                        foreach (var back in behind)
                            if ((back.x < 0 || back.y < 0 || back.x >= p.width || back.y >= p.depth) && hallWall.TryGetValue(wallSide, out var hw))
                            { meshes = hw; break; }
                    }
                    _itemMachine = RoomMachine.Split(inst, root); // ART-014: moving parts stay separate objects
                    if (meshes.AddInstance(inst, transform)) { inst.SetActive(false); Destroy(inst); }
                    else { inst.name = $"{def.id}_{item.Id}"; inst.transform.SetParent(root, true); } // meshes not readable: keep it
                }
                // People walk onto mats and into shower stalls (ROOM-006): no collider for those.
                if (RoomWalk.Solid(def))
                {
                    var go = new GameObject($"Col_{def.id}_{item.Id}");
                    go.transform.SetParent(colliders, false);
                    go.transform.localPosition = c + Vector3.up * 0.6f;
                    var box = new Vector3(Mathf.Max(0.1f, fp.x * cell - 0.06f), 1.2f, Mathf.Max(0.1f, fp.y * cell - 0.06f));
                    // KI-098: a barrier is a thin panel, not its whole 0.5 m cell, and its ends are open feet: a 0.5 m gap
                    // between two barriers (or a barrier and a wall) is a way through for people, as it is in a real hall.
                    if (RoomWalk.IsBarrier(def))
                    {
                        bool alongX = fp.x >= fp.y;
                        float len = Mathf.Max(0.1f, (alongX ? fp.x : fp.y) * cell - BarrierEndGap * 2f);
                        box = alongX ? new Vector3(len, 1.2f, BarrierThickness) : new Vector3(BarrierThickness, 1.2f, len);
                    }
                    go.AddComponent<BoxCollider>().size = box;
                    // STAFF-004: an item with its own staff aisle (café counter) is two solid parts with the aisle open between.
                    if (def.staffAisle.y > 0f)
                    {
                        var f = rot * Vector3.forward;
                        float deep = def.footprint.y * cell, wide = Mathf.Max(0.1f, def.footprint.x * cell - 0.06f);
                        go.transform.localPosition = c + f * (def.staffAisle.x / 2f - deep / 2f) + Vector3.up * 0.6f;
                        bool turned = item.Rotation % 2 != 0;
                        Vector3 Size(float d) => turned ? new Vector3(Mathf.Max(0.05f, d - 0.03f), 1.2f, wide) : new Vector3(wide, 1.2f, Mathf.Max(0.05f, d - 0.03f));
                        if (deep - def.staffAisle.y > 0.05f) // a front part (counter); the kitchen's floor in front is open
                        {
                            var part2 = Instantiate(go, colliders, false);
                            part2.name = go.name + "_Front";
                            part2.transform.localPosition = c + f * ((def.staffAisle.y + deep) / 2f - deep / 2f) + Vector3.up * 0.6f;
                            part2.GetComponent<BoxCollider>().size = Size(deep - def.staffAisle.y);
                        }
                        if (def.staffAisle.x > 0.01f) go.GetComponent<BoxCollider>().size = Size(def.staffAisle.x);
                        else { go.SetActive(false); Destroy(go); } // STAFF-008: a reception desk has nothing at the back
                    }
                    // KI-096: its top is not floor (the NavMesh made walkable islands on big items: the manager was put on the
                    // competition table and couldn't get off).
                    var mod = go.AddComponent<NavMeshModifier>();
                    mod.overrideArea = true;
                    mod.area = NotWalkableArea;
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
                        // KI-214: the changing clip's hips are ~0.16 m ahead of its place: on the bench, not on its edge.
                        foreach (var off in new[] { -0.4f, 0.4f }) Mark(changing, "Seat", c - front * (BenchBack + ChangeAhead) + along * off, front);
                        Mark(changing, "Seat", c - front * (BenchBack - ChangeAhead), -front);
                        break;
                    case RoomRole.WaitingChairs when room.Purpose == RoomType.Reception:
                        foreach (var off in new[] { -0.57f, 0f, 0.57f }) Mark(foyer, "Wait_Seat", c + along * off, front);
                        break;
                    default:
                        VisitSpots(room, item, def, c, front, along, fp, item.Rotation);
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
        /// BUILD-010: hall equipment in a room looks as on the hall floor: its chosen colour and its court add-ons (merged
        /// into the room's meshes with it; colliders and pick markers of the prefabs go).
        /// </summary>
        static void DressHallItem(GameObject inst, PlacedItem item)
        {
            var def = item.Definition;
            if (def.IsColorable)
            {
                var mat = def.colorOptions[Mathf.Clamp(item.ColorIndex, 0, def.colorOptions.Count - 1)];
                foreach (var cr in inst.GetComponentsInChildren<ColorableRenderer>(true)) cr.Apply(mat);
            }
            foreach (var a in item.Addons)
            {
                if (a == null || a.prefab == null) continue;
                var v = Instantiate(a.prefab, inst.transform, false);
                v.name = "Addon_" + a.id;
                foreach (var col in v.GetComponentsInChildren<Collider>(true)) Destroy(col);
                var marker = v.GetComponent<PlacedItemView>();
                if (marker != null) Destroy(marker);
                var (pos, yaw) = TrainingHallView.AddonPose(def, a.addonSlot);
                v.transform.localPosition = pos;
                v.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            }
            var pick = inst.GetComponent<PlacedItemView>();
            if (pick != null) Destroy(pick); // hall items carry the hall's pick marker: rooms pick by grid
        }

        /// <summary>
        /// ROOM-006: where people stop in a working café, gym, physio room, office or shower room. Marker = the spot (forward
        /// = the way they face), its child "Approach" = where they walk to first (outside the item's collider).
        /// </summary>
        void VisitSpots(Room room, PlacedItem item, EquipmentDefinition def, Vector3 c, Vector3 front, Vector3 along, Vector2Int fp, int rotation)
        {
            if (_visits == null) return;
            _visitItem = def;
            const float cell = HallLayout.CellSize, gap = 0.35f;
            bool turned = rotation % 2 == 1;
            float halfW = (turned ? fp.y : fp.x) * cell / 2f, halfD = (turned ? fp.x : fp.y) * cell / 2f; // along / front extents
            // KI-100: in a tournament hall every seat (team bench, waiting chairs, sofa, spectator bench) seats the players
            // waiting for their game, one place per seat it has.
            if (room.Purpose == RoomType.TournamentHall && def.waitingPlaces > 0 && def.roomRole != RoomRole.SpectatorStand)
            {
                int n = def.waitingPlaces;
                float step = Mathf.Min(0.6f, halfW * 2f / n);
                for (int k = 0; k < n; k++)
                {
                    float off = (k - (n - 1) / 2f) * step;
                    Visit("Team_Seat", c + front * def.seatForward + along * off, front, c + front * (halfD + gap) + along * off);
                }
                return;
            }
            switch (def.roomRole)
            {
                case RoomRole.CafeTable when room.Purpose == RoomType.Cafe:
                    foreach (var d in new[] { along, -along, front, -front })
                    {
                        float half = Mathf.Abs(Vector3.Dot(d, along)) > 0.5f ? halfW : halfD;
                        var m = Visit("Cafe_Seat", c + d * 0.6f, -d, c + d * (half + gap));
                        // ANIM-003: chair 1 of the clip is on the model's back side; the others are it turned round the centre.
                        var model = def.prefab != null && def.prefab.transform.childCount > 0 ? def.prefab.transform.GetChild(0).localPosition : Vector3.zero;
                        var r = Quaternion.Euler(0f, rotation * 90f, 0f);
                        var centre = c + r * (model + RoomActivities.CafeTableCentre);
                        var a = m.gameObject.AddComponent<ActivitySpot>();
                        a.rootPos = centre + d * (RoomActivities.CafeTableCentre.z - RoomActivities.CafeChair.z);
                        a.rootRot = Quaternion.LookRotation(-d, Vector3.up);
                        a.state = CharacterKit.CafeDrink; a.prop = HeldProp.Cup;
                        a.cycle = Sfx.CafeCup; a.cycleAt = RoomActivities.CupTo; a.arrive = Sfx.CafeCoffee;
                    }
                    break;
                case RoomRole.GymMachine when room.Purpose == RoomType.Gym:
                    if (def.id == "room.bike") // ART-007 saddle 0.25 m behind the centre, 0.85 m high
                        ActFor(Visit("Gym_Seat", c - front * 0.25f + Vector3.up * BikeSeatLift, front,
                            c + along * (halfW + gap) - front * 0.25f, c - along * (halfW + gap) - front * 0.25f, c - front * (halfD + gap)), def, c, rotation);
                    else if (def.id == "room.gymmat") Visit("Gym", c, front, c);
                    else if (def.id == "room.treadmill") // ROOM-007: on the belt facing the console, stepped on from behind or a side (back to a wall)
                        ActFor(Visit("Gym_On", c - front * 0.1f + Vector3.up * TreadmillBelt, front, c - front * (halfD + gap),
                            c + along * (halfW + gap) - front * 0.1f, c - along * (halfW + gap) - front * 0.1f), def, c, rotation);
                    else if (def.id == "room.rower") // seat towards the back end, facing the flywheel (+X), climbed on from the side
                        ActFor(Visit("Gym_Seat", c - along * 0.45f, along, c - along * 0.45f + front * (halfD + gap), c - along * 0.45f - front * (halfD + gap)), def, c, rotation);
                    else if (def.id == "room.dumbbells") // standing in front of the rack
                        ActFor(Visit("Gym", c + front * (halfD + 0.4f), -front, c + front * (halfD + 0.4f)), def, c, rotation);
                    else // weight bench: either side, else either end (a bench beside a bench or a wall still gets used)
                        ActFor(Visit("Gym_Seat", c + front * 0.2f, front,
                            c + along * (halfW + gap) + front * 0.2f, c - along * (halfW + gap) + front * 0.2f,
                            c + front * (halfD + gap), c - front * (halfD + gap)), def, c, rotation);
                    break;
                case RoomRole.ReactionWall when room.Purpose == RoomType.Gym: // SHOP-001: ready in front of the lights
                {
                    var at = c + front * (halfD + 0.45f);
                    var ready = Visit("Gym", at, -front, at).gameObject.AddComponent<ActivitySpot>();
                    ready.rootPos = at; ready.rootRot = Quaternion.LookRotation(-front, Vector3.up); ready.state = CharacterKit.Ready;
                    break;
                }
                case RoomRole.ReceptionDesk when room.Purpose == RoomType.Reception:
                {
                    // STAFF-008: in the desk's own aisle; with its way in blocked, from the visitors' side like a closed-in counter.
                    int deskSide = RoomLayout.StaffSide(room, item);
                    var clerk = StaffDeskAt;
                    if (deskSide == 2 && def.staffAisle.y > 0f)
                        clerk = new Vector3(0f, 0f, -(halfD + 0.3f) - ModelOffset(def).z);
                    StaffSpot("StaffWork_Reception", def, c, rotation, clerk, CharacterKit.StaffDesk, deskSide);
                    break;
                }
                case RoomRole.CafeCounter when room.Purpose == RoomType.Cafe:
                    // STAFF-004: a counter with its own aisle: the barista stands in it, 0.174 m behind the counter part.
                    var barista = def.staffAisle.y > 0f ? new Vector3(0f, 0f, def.staffAisle.y + StaffCounterAt.z) : StaffCounterAt;
                    int counterSide = RoomLayout.StaffSide(room, item);
                    if (counterSide == 2 && def.staffAisle.y > 0f) // aisle closed in: serve from the guests' side, just in front of it
                    {
                        var model = def.prefab != null && def.prefab.transform.childCount > 0 ? def.prefab.transform.GetChild(0).localPosition : Vector3.zero;
                        barista = new Vector3(-model.x, 0f, -(halfD + 0.3f) - model.z); // turned round with side 2: halfD + 0.3 m in front
                    }
                    var serve = StaffSpot("StaffWork_Cafe", def, c, rotation, barista, CharacterKit.StaffCafe, counterSide);
                    if (serve != null) serve.prop = HeldProp.ServeCup;
                    break;
                case RoomRole.TreatmentBed when room.Purpose == RoomType.Physio:
                    StaffSpot("StaffWork_Physio", def, c, rotation, StaffBedAt, CharacterKit.StaffPhysio, RoomLayout.StaffSide(room, item));
                    ActFor(Visit("Physio_Seat", c + front * 0.15f, front, c + front * (halfD + gap),
                        c + along * (halfW + gap) + front * 0.15f, c - along * (halfW + gap) + front * 0.15f), def, c, rotation);
                    break;
                case RoomRole.Computer when room.Purpose == RoomType.Office: // ROOM-007: like a desk
                case RoomRole.WorkDesk when room.Purpose == RoomType.Office: // STAFF-003 office tables: also desks
                case RoomRole.OfficeDesk when room.Purpose == RoomType.Office:
                    ActFor(Visit("Office_Seat", c + front * 0.25f, -front, c + front * (halfD + gap)), def, c, rotation); // typing at a computer
                    break;
                // STAFF-003: in a staff work room a computer / office table is the staff's (between customers) …
                case RoomRole.Computer when RoomSettings.StaffOnlySeat(room.Purpose):
                case RoomRole.WorkDesk when RoomSettings.StaffOnlySeat(room.Purpose):
                {
                    var at = ModelPoint(def, c, rotation, def.id == "room.computer" ? new Vector3(0f, 0f, 0.95f) : RoomActivities.DeskChair);
                    float side = Vector3.Dot(at - c, front); // the chair, from the centre: walked up to from in front, else a side
                    ActFor(Visit($"StaffIdle_Desk_{room.Purpose}", at, -front, c + front * (halfD + gap),
                        c + along * (halfW + gap) + front * side, c - along * (halfW + gap) + front * side), def, c, rotation);
                    break;
                }
                // … and so is a staff chair; anywhere else anyone may sit on it.
                case RoomRole.StaffChair:
                {
                    var seat = ModelPoint(def, c, rotation, RoomActivities.StaffChairSeat);
                    // Sat down on from in front, else from a side (KI-124: one boxed in on all three is not used; the room says so).
                    var near = new[] { c + front * (halfD + gap), c + along * (halfW + gap), c - along * (halfW + gap) };
                    if (RoomSettings.StaffOnlySeat(room.Purpose))
                        ActFor(Visit($"StaffIdle_Seat_{room.Purpose}", seat, front, near), def, c, rotation);
                    else Visit("Lounge_Seat", seat, front, near);
                    break;
                }
                // STAFF-004: a staff table seats 4 over a coffee (laid out like the café table); anyone outside staff rooms.
                case RoomRole.StaffTable:
                    foreach (var d in new[] { along, -along, front, -front })
                    {
                        float half = Mathf.Abs(Vector3.Dot(d, along)) > 0.5f ? halfW : halfD;
                        var model = def.prefab != null && def.prefab.transform.childCount > 0 ? def.prefab.transform.GetChild(0).localPosition : Vector3.zero;
                        var r = Quaternion.Euler(0f, rotation * 90f, 0f);
                        var centre = c + r * (model + RoomActivities.CafeTableCentre);
                        centre.y = c.y;
                        var seatAt = centre + d * (RoomActivities.CafeTableCentre.z - RoomActivities.CafeChair.z);
                        if (!RoomSettings.StaffOnlySeat(room.Purpose)) { Visit("Lounge_Seat", seatAt, -d, c + d * (half + gap)); continue; }
                        var m = Visit($"StaffIdle_Seat_{room.Purpose}", seatAt, -d, c + d * (half + gap));
                        var a = m.gameObject.AddComponent<ActivitySpot>();
                        a.rootPos = seatAt;
                        a.rootRot = Quaternion.LookRotation(-d, Vector3.up);
                        a.state = CharacterKit.CafeDrink; a.prop = HeldProp.Cup;
                    }
                    break;
                case RoomRole.Kitchenette when room.Purpose == RoomType.StaffRoom:
                    var cook = ModelPoint(def, c, rotation, RoomActivities.KitchenAt); // STAFF-004: on its own floor in front
                    ActFor(Visit($"StaffIdle_Kitchen_{room.Purpose}", cook, -front, cook + front * 0.25f,
                        c + front * (halfD + gap) + along * RoomActivities.KitchenAt.x), def, c, rotation);
                    break;
                case RoomRole.LoungeSeat when room.Purpose == RoomType.StaffRoom: // STAFF-004: sofa seats are rest places
                    foreach (var off in new[] { -0.6f, 0f, 0.6f })
                    {
                        var seat = c + front * def.seatForward + along * off;
                        var m = Visit($"StaffIdle_Seat_{room.Purpose}", seat, front, c + front * (halfD + gap) + along * off);
                        var a = m.gameObject.AddComponent<ActivitySpot>();
                        a.rootPos = seat; a.rootRot = Quaternion.LookRotation(front, Vector3.up);
                        a.state = CharacterKit.StaffSitRead; a.prop = HeldProp.Newspaper;
                    }
                    break;
                case RoomRole.Shower when room.Purpose == RoomType.Showers || room.Purpose == RoomType.Changing:
                    Visit("Shower", c, -front, c).gameObject.AddComponent<ActivitySpot>().loop = Sfx.Shower; // AUD-005
                    break;
                // ROOM-007: vending machines, water coolers and pro-shop racks: stand in front; sofas: three seats.
                case RoomRole.VendingMachine:
                case RoomRole.WaterCooler:
                case RoomRole.ProShop:
                case RoomRole.RentalRack: case RoomRole.FanShop: case RoomRole.SmoothieBar: // SHOP-001
                    if (!RoomSettings.ItemWorksIn(def.roomRole, room.Purpose)) break;
                    var snack = Visit("Snack", c + front * (halfD + 0.45f), -front, c + front * (halfD + 0.45f));
                    if (def.roomRole == RoomRole.VendingMachine) snack.gameObject.AddComponent<ActivitySpot>().arrive = Sfx.VendingDrop; // AUD-005
                    break;
                // MATCH-001: match days in a tournament hall (ClubLifeDirector.MatchDay reads these, not the room visits).
                case RoomRole.SpectatorStand when room.Purpose == RoomType.TournamentHall:
                {
                    var r = Quaternion.Euler(0f, rotation * 90f, 0f);
                    var model = def.prefab != null && def.prefab.transform.childCount > 0 ? def.prefab.transform.GetChild(0).localPosition : Vector3.zero;
                    model.y = 0f;
                    foreach (var (seatX, seatZ, seatY) in StandSeats)
                    {
                        var seat = c + r * (model + new Vector3(seatX, 0f, seatZ));
                        // Marker height = how much higher than a chair (0.45 m) the seat is; walked up to from the floor in front.
                        Visit("Stand_Seat", seat + Vector3.up * Mathf.Max(0f, seatY - 0.45f), front, c + along * Vector3.Dot(seat - c, along) + front * (halfD + gap));
                    }
                    break;
                }
                case RoomRole.CompetitionTable when room.Purpose == RoomType.TournamentHall:
                    Mark(_visits, "Match_A", c - along * (halfW + ClubLifeModel.PlayerGap - 0.15f), along);
                    Mark(_visits, "Match_B", c + along * (halfW + ClubLifeModel.PlayerGap - 0.15f), -along);
                    break;
                // REGION-001: Crown Bay. Raised seats: the marker's height lifts the person (a chair's seat is 0.45 m).
                case RoomRole.VipSeat when room.Purpose == RoomType.Spa:
                    if (def.id == "room.crown.bar") // four ball stools, facing the bar
                        foreach (var off in new[] { -0.96f, -0.32f, 0.32f, 0.96f })
                            Visit("Lounge_Seat", c + front * (1.42f - halfD) + along * off + Vector3.up * 0.36f, -front, c + front * (halfD + gap) + along * off);
                    else Visit("Lounge_Seat", c + front * def.seatForward + Vector3.up * 0.05f, front, c + front * (halfD + gap));
                    break;
                case RoomRole.AcademyDesk when room.Purpose == RoomType.Academy:
                    foreach (var off in new[] { -0.65f, 0.65f })
                        Visit("Office_Seat", c + front * (0.92f - halfD) + along * off + Vector3.up * 0.1f, -front, c + front * (halfD + gap) + along * off);
                    break;
                case RoomRole.RobotDock when room.Purpose == RoomType.RobotLab: // robots leave from and return to it
                    Visit("RobotDock", c + front * (halfD + 0.35f), front, c + front * (halfD + 0.35f));
                    break;
                case RoomRole.LoungeSeat when RoomSettings.ItemWorksIn(RoomRole.LoungeSeat, room.Purpose):
                    foreach (var off in new[] { -0.6f, 0f, 0.6f })
                        Visit("Lounge_Seat", c + front * def.seatForward + along * off, front, c + front * (halfD + gap) + along * off);
                    break;
            }
        }

        /// <summary>
        /// MATCH-001: the 15 seats of the ART-012 SpectatorStand (review/seats.json, Blender (x, y, z) → model (x, −y) and
        /// seat height z): 3 rows front to back, 5 seats each, all facing the model's +Z.
        /// </summary>
        static readonly (float x, float z, float y)[] StandSeats = BuildStandSeats();

        static (float, float, float)[] BuildStandSeats()
        {
            var list = new (float, float, float)[15];
            float[] rowZ = { 0.7f, 0f, -0.7f }, rowY = { 0.45f, 0.85f, 1.25f };
            for (int r = 0; r < 3; r++)
                for (int k = 0; k < 5; k++) list[r * 5 + k] = (-1.12f + 0.56f * k, rowZ[r], rowY[r]);
            return list;
        }

        /// <summary>KI-214: the changing bench's middle is this far behind its footprint's; the clip sits this far ahead of its mark.</summary>
        const float BenchBack = 0.05f, ChangeAhead = 0.16f;

        /// <summary>ART-007 bike saddle (0.85 m) minus the ~0.45 m seat the sitting pose is made for.</summary>
        const float BikeSeatLift = 0.40f;

        /// <summary>ROOM-007 treadmill: height of the belt people stand on.</summary>
        const float TreadmillBelt = 0.26f;

        EquipmentDefinition _visitItem; // CAM-006: the item whose places are being marked

        /// <summary>Marks a visit spot with its walk-up points ("Approach", "Approach_1"…) in order of preference; people
        /// use the first one they can reach.</summary>
        Transform Visit(string name, Vector3 spot, Vector3 facing, params Vector3[] approaches)
        {
            Mark(_visits, name, spot, facing);
            var marker = _visits.GetChild(_visits.childCount - 1);
            var service = ClubServices.For(name.Split('_')[0], _visitItem.roomRole, _visitItem.id);
            bool computer = (name == "Office_Seat" || name == "StaffWork_Reception" || name.StartsWith("StaffIdle_Desk"))
                && _visitItem.id != "room.worktable.paper" && _visitItem.roomRole != RoomRole.AcademyDesk; // HR-001: with a screen and a chair to type at
            if (service != ClubService.None || computer)
            {
                var use = marker.gameObject.AddComponent<ServiceSpot>();
                use.service = service; use.computer = computer;
            }
            for (int i = 0; i < approaches.Length; i++)
            {
                var a = new GameObject(i == 0 ? "Approach" : $"Approach_{i}").transform;
                a.SetParent(marker, false);
                a.position = _visits.TransformPoint(approaches[i]);
            }
            return marker;
        }

        /// <summary>
        /// CHAR-008 / SYS-002: where hall staff stand to work, in the furniture model's space, facing its +Z (from Codex's
        /// checks.json furniture placements: root 0.19 / 0.185 / 0.165 m from the work surface's near edge).
        /// </summary>
        static readonly Vector3 StaffDeskAt = new Vector3(0f, 0f, -0.582f), StaffCounterAt = new Vector3(0f, 0f, -0.174f),
            StaffBedAt = new Vector3(-0.19f, 0f, -0.153f);

        /// <summary>CHAR-008 / SYS-002: a hall-staff work place ("StaffWork_&lt;Job&gt;"): the root's exact place and the work loop.</summary>
        /// <param name="side">KI-122 (<see cref="RoomLayout.StaffSide"/>): 0 = the model's own place behind the item, 2 = the same
        /// place turned round to its front (its back is against a wall or furniture), −1 = no room to stand: no work place.</param>
        ActivitySpot StaffSpot(string name, EquipmentDefinition def, Vector3 c, int rotation, Vector3 modelPos, int state, int side)
        {
            if (side < 0) return null;
            var rot = Quaternion.Euler(0f, rotation * 90f + (side == 2 ? 180f : 0f), 0f);
            var model = def.prefab != null && def.prefab.transform.childCount > 0 ? def.prefab.transform.GetChild(0).localPosition : Vector3.zero;
            var root = c + rot * (model + modelPos);
            root.y = c.y;
            var machine = _itemMachine;
            _itemMachine = null; // the customers' marker keeps the machine
            var a = Act(Visit(name, root, rot * Vector3.forward, root), def, c, rotation, modelPos, 0f);
            _itemMachine = machine;
            a.rootPos = root; // the place and the facing, turned with the side
            a.rootRot = rot;
            a.state = state;
            return a;
        }

        static Vector3 ModelOffset(EquipmentDefinition def) =>
            def.prefab != null && def.prefab.transform.childCount > 0 ? def.prefab.transform.GetChild(0).localPosition : Vector3.zero;

        /// <summary>A point in the item's model space (prefab centre <paramref name="c"/>, turned by <paramref name="rotation"/>), on the floor.</summary>
        static Vector3 ModelPoint(EquipmentDefinition def, Vector3 c, int rotation, Vector3 modelPos)
        {
            var model = def.prefab != null && def.prefab.transform.childCount > 0 ? def.prefab.transform.GetChild(0).localPosition : Vector3.zero;
            var p = c + Quaternion.Euler(0f, rotation * 90f, 0f) * (model + modelPos);
            p.y = c.y;
            return p;
        }

        /// <summary>The machine split off the room item being furnished (ART-014), for its visit marker.</summary>
        RoomMachine _itemMachine;

        /// <summary>
        /// ANIM-003: the activity at a visit marker: the person's root at <paramref name="modelPos"/> / <paramref name="yaw"/>
        /// in the item's model space (prefab centre <paramref name="c"/>, turned by <paramref name="rotation"/>).
        /// </summary>
        ActivitySpot Act(Transform marker, EquipmentDefinition def, Vector3 c, int rotation, Vector3 modelPos, float yaw)
        {
            var rot = Quaternion.Euler(0f, rotation * 90f, 0f);
            var model = def.prefab != null && def.prefab.transform.childCount > 0 ? def.prefab.transform.GetChild(0).localPosition : Vector3.zero;
            var a = marker.gameObject.AddComponent<ActivitySpot>();
            a.rootPos = c + rot * (model + modelPos);
            a.rootRot = rot * Quaternion.Euler(0f, yaw, 0f);
            a.machine = _itemMachine;
            return a;
        }

        /// <summary>ANIM-003: the item's own activity (gym machines, computer, treatment bed), if it has one.</summary>
        void ActFor(Transform marker, EquipmentDefinition def, Vector3 c, int rotation)
        {
            if (!RoomActivities.For(def.id, out var u)) return;
            var a = Act(marker, def, c, rotation, u.pos, u.yaw);
            a.state = u.state; a.prop = u.prop; a.loop = u.loop; a.cycle = u.cycle; a.cycleAt = u.cycleAt;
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
        /// The name plate: a small dark sign with the room's name over the door people come in by, else over its hall
        /// door or street door — always on the outside of the room (KI-080): on the neighbour's side of an inner door,
        /// on the hall's own wall face over a hall door, on the street face of the outer wall over a street door. A
        /// street plate goes with the closed outer walls (<paramref name="closed"/>, text in <paramref name="closedTexts"/>):
        /// it hides with them when the façade cutaway drops that wall to a stub.
        /// </summary>
        void NamePlate(RoomLayout rooms, Room room, Rect rect, List<RoomDoor> doors, RoomMeshes inside, RoomMeshes closed,
                       List<Renderer> closedTexts, Transform root)
        {
            if (kit.plateFont == null) return;
            if (string.IsNullOrEmpty(room.Name) && (!room.InUse || room.Purpose == RoomType.Corridor)) return; // KI-226: "Training room"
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
            // The club's entrance (reception) is entered from the street: its plate goes over its street door, outside.
            if (rooms.Entrance == room)
                foreach (var d in doors) if (d.otherId == -1 && d.roomId == room.Id) { pick = d; break; }
            if (pick == null) return;
            // KI-226: a room with several doors onto the hall has its name over each of them.
            if (pick.Value.otherId == -2)
            {
                foreach (var d in doors) if (d.otherId == -2 && d.roomId == room.Id) Plate(rooms, room, d, inside, closed, closedTexts, root);
            }
            else Plate(rooms, room, pick.Value, inside, closed, closedTexts, root);
        }

        /// <summary>The name plate over one door (see <see cref="NamePlate"/>).</summary>
        void Plate(RoomLayout rooms, Room room, RoomDoor door, RoomMeshes inside, RoomMeshes closed, List<Renderer> closedTexts, Transform root)
        {
            var side = door.roomId == room.Id ? door.side : Opposite(door.side);
            bool inHall = rooms.Plot.inHall;
            bool hallDoor = door.otherId == -2, street = door.otherId == -1;
            var inward = Inward(side);
            var faceDir = -inward; // out of the room
            float offset;
            if (hallDoor && inHall) offset = 0.012f;                       // ROOM-003: a hall room's wall stands inside its edge
            else if (hallDoor) offset = HallWallThickness(rooms.Plot) + 0.012f; // façade plane → the hall's inner face
            else if (street) offset = OuterT + 0.012f;                   // the outer wall's street face
            else offset = PartitionT / 2f + 0.012f;                      // inner door: the neighbour's side
            var plateMesh = street && !inHall ? closed : inside;
            // A street door's canopy is always shown (the wall behind it drops to a stub whenever the camera looks
            // into the rooms): the sign stands on the canopy's front edge, facing the street, like a shop sign.
            var canopy = street && door.kind == OpeningKind.StreetDoor ? kit.Find("Canopy_Entrance") : null;
            float? baseY = null;
            if (canopy != null)
            {
                offset = OuterT + canopy.size.z - 0.06f;
                baseY = canopy.size.y + 0.01f;
                plateMesh = inside;
            }
            bool alongX = side == PlotSide.South || side == PlotSide.North;
            // Centred over the door, just above its head (furniture never covers it).
            // KI-207: over a big hall door it hangs above the orange ring (which stands out from the wall), and larger.
            bool ring = hallDoor && !inHall && City;
            float w = ring ? 1.3f : 0.8f, hgt = ring ? 0.3f : 0.2f;
            float head = ring ? HallDoorTop + HallRing : hallDoor && !inHall ? HallDoorTop : street ? StreetDoorTop : InnerDoorTop;
            var at = DoorPoint(door) + faceDir * offset + Vector3.up * ((baseY ?? head + 0.06f) + hgt / 2f);
            var axis = alongX ? Vector3.right : Vector3.forward;
            if (kit.plate != null)
            {
                var a = at - axis * (w / 2f) - Vector3.up * (hgt / 2f) - faceDir * (canopy != null ? 0.04f : 0.01f);
                var b = at + axis * (w / 2f) + Vector3.up * (hgt / 2f);
                plateMesh.Colour = CityColour.Navy;
                plateMesh.Box(RoomCity != null ? RoomCity : kit.plate, Vector3.Min(a, b), Vector3.Max(a, b), true);
                if (RoomCity != null) // a line in the room's accent under the name
                {
                    b.y = a.y; a.y -= 0.025f;
                    plateMesh.Colour = AccentOf(room.Purpose);
                    plateMesh.Box(RoomCity, Vector3.Min(a, b), Vector3.Max(a, b), true);
                }
            }
            var go = new GameObject("NamePlate_" + room.Id);
            go.transform.SetParent(root, false);
            go.transform.localPosition = at + faceDir * 0.003f;
            go.transform.localRotation = Quaternion.LookRotation(-faceDir, Vector3.up); // TMP reads from −forward
            var text = go.AddComponent<TextMeshPro>();
            text.textPreprocessor = Loc.Shared; // LANG-001
            text.font = kit.plateFont;
            text.text = rooms.Title(room);
            text.rectTransform.sizeDelta = new Vector2(w - 0.06f, hgt - 0.04f);
            text.alignment = TextAlignmentOptions.Center;
            text.enableAutoSizing = true;
            text.fontSizeMin = 0.05f;
            text.fontSizeMax = ring ? 1.9f : 1.2f;
            text.color = new Color(0.95f, 0.95f, 0.92f);
            text.fontStyle = FontStyles.Bold;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.shadowCastingMode = ShadowCastingMode.Off;
                if (plateMesh == closed && closedTexts != null) closedTexts.Add(mr);
            }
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

        readonly List<WallPicker.Zone> _aimZones = new List<WallPicker.Zone>();

        /// <summary>KI-215: the wall a world ray meets first, on any plot or the hall floor: its layout and the hall-local
        /// point on its line. A near miss (a finger beside a low wall) counts too.</summary>
        public bool AimWall(Ray ray, out RoomLayout layout, out Vector3 at)
        {
            var f = View.State;
            _aimZones.Clear();
            foreach (var l in f.PlotLayouts)
            {
                var o = View.PlotOriginOf(l.Plot.side);
                float edge = (l.Plot.AlongX ? o.y : o.x) + l.Plot.HallLine;
                _aimZones.Add(new WallPicker.Zone { layout = l, origin = o, hallWall = Mathf.Abs(HallInner(l.Plot.side) - edge) });
            }
            if (f.HallRooms != null) _aimZones.Add(new WallPicker.Zone { layout = f.HallRooms, origin = HallOrigin });
            var local = new Ray(transform.InverseTransformPoint(ray.origin), transform.InverseTransformDirection(ray.direction));
            var heights = new WallPicker.Heights { partition = partitionHeight, stub = StubH, hall = hallHeight };
            return WallPicker.First(local, _aimZones, heights, 0f, out layout, out at)
                || WallPicker.First(local, _aimZones, heights, 0.3f, out layout, out at);
        }

        /// <summary>Position in a room's 0.5 m furniture grid (fractional cells) of a hall-local point.</summary>
        public Vector2 RoomGridAt(Room room, Vector3 local) =>
            (new Vector2(local.x, local.z) - OriginOf(room) - new Vector2(room.Rect.x, room.Rect.y)) / HallLayout.CellSize;

        /// <summary>KI-218: the room at this world position (null: none).</summary>
        public Room RoomAtWorld(Vector3 world)
        {
            var state = View != null ? View.State : null;
            if (state == null) return null;
            var p = transform.InverseTransformPoint(world);
            foreach (var l in state.RoomLayouts)
            {
                var o = OriginOf(l);
                var r = l.RoomAt(Mathf.FloorToInt(p.x - o.x), Mathf.FloorToInt(p.z - o.y));
                if (r != null) return r;
            }
            return null;
        }

        /// <summary>WARN-001: world point on the floor in the middle of a door.</summary>
        public Vector3 DoorWorld(RoomLayout layout, RoomOpening o)
        {
            var p = OriginOf(layout) + (o.Vertical ? new Vector2(o.X, o.Y + o.Length / 2f) : new Vector2(o.X + o.Length / 2f, o.Y));
            return transform.TransformPoint(new Vector3(p.x, 0f, p.y));
        }

        /// <summary>BUILD-010: hall-local point (floor level) of metres from a room's furniture grid corner.</summary>
        public Vector3 RoomPoint(Room room, Vector2 metres)
        {
            var p = OriginOf(room) + new Vector2(room.Rect.x, room.Rect.y) + metres;
            return new Vector3(p.x, 0f, p.y);
        }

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
