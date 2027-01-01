using System;
using System.Collections.Generic;

namespace Trainoro.Simulation
{
    /// <summary>Which outer side of the plot a door faces (plot x grows towards the hall = east).</summary>
    public enum PlotSide { West = 0, South = 1, North = 2, East = 3 }

    /// <summary>
    /// ROOM-001: the building plot beside a hall, on a 1 m grid. Cell (0, 0) is its south-west corner. DR-048: the plot can
    /// stand on any free side of the hall (<see cref="side"/>); the hall's wall runs along the plot's edge facing the hall:
    /// a west plot's east edge (x = width), an east plot's west edge (x = 0), a south plot's north edge (y = depth), a north
    /// plot's south edge (y = 0), over [hallY0, hallY1) along that edge (y for west / east plots, x for south / north).
    /// [doorY0, doorY1) is where the old fixed hall door was (ROOM-003: the starter rooms' hall door goes there).
    /// </summary>
    [Serializable]
    public struct RoomPlot
    {
        public int width, depth;
        [UnityEngine.Tooltip("DR-048: which side of the hall the plot stands on (West = the street side, as before).")]
        public PlotSide side;
        /// <summary>The hall's span along the plot's hall edge (plot y for west / east plots, plot x for south / north).</summary>
        public int hallY0, hallY1;
        public int doorY0, doorY1;
        [UnityEngine.Tooltip("Side the street door prefers (towards the street or car park).")]
        public PlotSide streetSide;
        [UnityEngine.Tooltip("Depth (x) of the starter reception + changing room strip.")]
        public int starterDepth;

        /// <summary>ROOM-003: hall grid row (0.5 m cells) = 2 × plot y + this (set by the view at runtime; maps a hall door
        /// to the hall floor in front of it).</summary>
        [NonSerialized] public int hallCellShift;
        /// <summary>ROOM-003: this "plot" is the hall floor (1 m grid from the hall grid's origin): outside a room is the
        /// hall, its outer doors are hall doors, there is no street and no hall wall line.</summary>
        [NonSerialized] public bool inHall;

        /// <summary>The hall floor as a plot for rooms: <paramref name="width"/> × <paramref name="depth"/> metres.</summary>
        public static RoomPlot HallFloor(int width, int depth) => new RoomPlot
        {
            width = width, depth = depth, hallY0 = 0, hallY1 = 0, doorY0 = 0, doorY1 = 1, streetSide = PlotSide.West, inHall = true,
        };

        public bool IsValid => width > 0 && depth > 0 && doorY1 > doorY0 && doorY0 >= 0 && doorY1 <= (AlongX ? width : depth);
        public bool Contains(GridRect r) => r.IsInside(width, depth);
        /// <summary>Is the hall's wall at this position along the hall edge (see <see cref="hallY0"/>)?</summary>
        public bool HallAt(int along) => along >= hallY0 && along < hallY1;

        /// <summary>DR-048: the hall edge runs along x (south / north plots) rather than y (west / east plots).</summary>
        public bool AlongX => side == PlotSide.South || side == PlotSide.North;

        /// <summary>The plot's own side that touches the hall (a west plot's east side…).</summary>
        public PlotSide HallEdge => side == PlotSide.West ? PlotSide.East : side == PlotSide.East ? PlotSide.West
                                  : side == PlotSide.South ? PlotSide.North : PlotSide.South;

        /// <summary>Is this cell (just beyond the plot) the hall?</summary>
        public bool IsHallCell(int x, int y)
        {
            if (inHall) return false;
            switch (side)
            {
                case PlotSide.East: return x < 0 && HallAt(y);
                case PlotSide.South: return y >= depth && HallAt(x);
                case PlotSide.North: return y < 0 && HallAt(x);
                default: return x >= width && HallAt(y);
            }
        }

        /// <summary>Is this wall segment the hall's own wall (the plot's fixed edge towards the hall)?</summary>
        public bool IsHallSegment(int x, int y, bool vertical)
        {
            if (inHall) return false;
            switch (side)
            {
                case PlotSide.East: return vertical && x == 0 && HallAt(y);
                case PlotSide.South: return !vertical && y == depth && HallAt(x);
                case PlotSide.North: return !vertical && y == 0 && HallAt(x);
                default: return vertical && x == width && HallAt(y);
            }
        }

        /// <summary>The wall line of the hall edge (x for west / east plots, y for south / north) and whether it is vertical.</summary>
        public int HallLine => side == PlotSide.East || side == PlotSide.North ? 0 : side == PlotSide.South ? depth : width;

        /// <summary>The plot cell against the hall wall at position <paramref name="along"/> of the hall edge.</summary>
        public void CellAtHall(int along, out int x, out int y)
        {
            switch (side)
            {
                case PlotSide.East: x = 0; y = along; break;
                case PlotSide.South: x = along; y = depth - 1; break;
                case PlotSide.North: x = along; y = 0; break;
                default: x = width - 1; y = along; break;
            }
        }
    }

    /// <summary>
    /// ROOM-002/004: a room: whatever the player's walls enclose (any shape on the 1 m grid). It keeps its name plate
    /// (purpose + own name), floor and wall colour and its furniture on a 0.5 m grid over its bounding box (cell (0, 0) =
    /// the box's south-west corner; cells outside the shape are blocked).
    /// </summary>
    public sealed class Room
    {
        public int Id { get; }
        /// <summary>ROOM-004: every room is made of walls (kept for older callers).</summary>
        public RoomType Type => RoomType.Room;
        /// <summary>What the name plate says the room is for (<see cref="RoomType.Room"/> = no name plate yet).</summary>
        public RoomType Purpose { get; internal set; }
        /// <summary>The player's own name on the plate (null = the purpose's name).</summary>
        public string Name { get; internal set; }
        public int Floor { get; internal set; }
        public int Wall { get; internal set; }
        /// <summary>Bounding box of the room's cells (plot / hall-floor metres).</summary>
        public GridRect Rect { get; }
        /// <summary>Construction days left on its walls (0 = in use).</summary>
        public int DaysLeft { get; internal set; }
        /// <summary>Kept for older saves (ROOM-001…003 shell price).</summary>
        public int Paid { get; internal set; }
        public HallLayout Furniture { get; internal set; }
        public bool IsBuilt => DaysLeft <= 0;
        /// <summary>Square metres (cells).</summary>
        public int Area { get; }
        public bool HasPurpose => Purpose != RoomType.Room;
        /// <summary>KI-226: the club uses it: it has a purpose, or tables make it a training room (BUILD-010). Such a room has a plate and is named when it is shut.</summary>
        public bool InUse => HasPurpose || HasTable;

        readonly bool[] _mask;

        /// <summary>A rectangular room (starter rooms, older saves).</summary>
        internal Room(int id, RoomType type, GridRect rect, int daysLeft, int paid) : this(id, rect, null)
        {
            DaysLeft = Math.Max(0, daysLeft); Paid = Math.Max(0, paid);
            Purpose = type == RoomType.Corridor ? RoomType.Corridor : RoomType.Room;
        }

        /// <summary>A room of the cells of <paramref name="mask"/> (row-major over <paramref name="bbox"/>; null = all).</summary>
        internal Room(int id, GridRect bbox, bool[] mask)
        {
            Id = id; Rect = bbox;
            _mask = mask ?? Full(bbox);
            int n = 0; foreach (bool m in _mask) if (m) n++;
            Area = n;
            Purpose = RoomType.Room;
            Furniture = NewFurnitureGrid();
        }

        static bool[] Full(GridRect r) { var m = new bool[Math.Max(0, r.w * r.h)]; for (int i = 0; i < m.Length; i++) m[i] = true; return m; }

        /// <summary>Is plot cell (x, y) part of this room?</summary>
        public bool Contains(int x, int y) =>
            x >= Rect.x && y >= Rect.y && x < Rect.XMax && y < Rect.YMax && _mask[(x - Rect.x) + (y - Rect.y) * Rect.w];

        /// <summary>Is it a plain rectangle?</summary>
        public bool IsRectangle => Area == Rect.w * Rect.h;

        /// <summary>Same cells as another room?</summary>
        public bool SameShape(Room other)
        {
            if (other == null || !Rect.Equals(other.Rect)) return false;
            for (int y = Rect.y; y < Rect.YMax; y++)
                for (int x = Rect.x; x < Rect.XMax; x++)
                    if (Contains(x, y) != other.Contains(x, y)) return false;
            return true;
        }

        /// <summary>The room's cells as row strips (plot metres), south to north.</summary>
        public List<GridRect> Strips()
        {
            var list = new List<GridRect>();
            for (int y = Rect.y; y < Rect.YMax; y++)
            {
                int x = Rect.x;
                while (x < Rect.XMax)
                {
                    if (!Contains(x, y)) { x++; continue; }
                    int x0 = x;
                    while (x < Rect.XMax && Contains(x, y)) x++;
                    list.Add(new GridRect(x0, y, x - x0, 1));
                }
            }
            return list;
        }

        /// <summary>An empty furniture grid for this shape (cells outside it blocked).</summary>
        internal HallLayout NewFurnitureGrid()
        {
            var f = new HallLayout(Math.Max(1, Rect.w * 2), Math.Max(1, Rect.h * 2));
            for (int y = Rect.y; y < Rect.YMax; y++)
            {
                int x = Rect.x;
                while (x < Rect.XMax)
                {
                    if (Contains(x, y)) { x++; continue; }
                    int x0 = x;
                    while (x < Rect.XMax && !Contains(x, y)) x++;
                    f.Block(new GridRect((x0 - Rect.x) * 2, (y - Rect.y) * 2, (x - x0) * 2, 2));
                }
            }
            return f;
        }

        /// <summary>Furniture places of one role (lockers, waiting seats…).</summary>
        public int Units(RoomRole role)
        {
            int n = 0;
            foreach (var i in Furniture.Items) if (RoomSettings.CountsAs(i.Definition, role)) n += Math.Max(1, i.Definition.roomUnits); // STAFF-003: office tables
            return n;
        }

        public bool Has(RoomRole role)
        {
            foreach (var i in Furniture.Items) if (RoomSettings.CountsAs(i.Definition, role)) return true;
            return false;
        }

        /// <summary>BUILD-010: a table stands in it (a room without a name plate is then a training room).</summary>
        public bool HasTable
        {
            get { foreach (var i in Furniture.Items) if (i.Definition.isTable) return true; return false; }
        }

        /// <summary>What the furniture would sell for.</summary>
        public int FurnitureValue
        {
            get
            {
                int v = 0;
                foreach (var i in Furniture.Items) v += i.Definition.SellValueFor(i.ColorIndex) + i.AddonSellValue;
                return v;
            }
        }
    }

    /// <summary>ROOM-004: a 1 m piece of wall the player built. <see cref="Vertical"/>: on the line x = <see cref="X"/>
    /// between y and y + 1; otherwise on the line y = <see cref="Y"/> between x and x + 1.</summary>
    public sealed class WallSegment
    {
        public int X { get; }
        public int Y { get; }
        public bool Vertical { get; }
        /// <summary>Construction days left (0 = built).</summary>
        public int DaysLeft { get; internal set; }
        public int Paid { get; }
        public bool IsBuilt => DaysLeft <= 0;

        internal WallSegment(int x, int y, bool vertical, int daysLeft, int paid)
        {
            X = x; Y = y; Vertical = vertical; DaysLeft = Math.Max(0, daysLeft); Paid = Math.Max(0, paid);
        }
    }

    public enum WallError { None, Empty, OutOfPlot, Exists, NoWall, HallFloorTaken }

    /// <summary>ROOM-004: what building or removing a run of walls does (see <see cref="RoomLayout.PlanWalls"/>).</summary>
    public sealed class WallPlan
    {
        public WallError Error;
        public bool Remove;
        /// <summary>The segments that change (new ones, or existing ones that go).</summary>
        public readonly List<(int x, int y, bool vertical)> Segments = new List<(int, int, bool)>();
        public int WallCost, FloorCost;
        public int WallRefund, FloorRefund, OpeningRefund, ItemRefund;
        /// <summary>Rooms that appear / disappear.</summary>
        public int RoomsAdded, RoomsGone;
        /// <summary>Square metres that become / stop being room.</summary>
        public int CellsGained, CellsLost;
        public readonly List<PlacedItem> LostItems = new List<PlacedItem>();
        public readonly List<RoomOpening> LostOpenings = new List<RoomOpening>();
        /// <summary>Build days of the new walls.</summary>
        public int Days;
        public bool Ok => Error == WallError.None;
        public int Cost => WallCost + FloorCost;
        public int Refund => WallRefund + FloorRefund + OpeningRefund + ItemRefund;
        /// <summary>Money it takes (negative: money back).</summary>
        public int Net => Cost - Refund;
        internal List<Room> next;
        internal int nextId;
        internal int version;
    }

    public enum RoomError { None, UnknownType, OutOfPlot, TooSmall, Overlaps, TooMany, DoorUncovered, NotConnected, NoReception, ReceptionClosedIn, NothingLeft, HallFloorTaken }

    public enum OpeningError { None, NotAWall, HallWall, NeedsTwoRooms, NeedsOutside, Taken, InTheWay, NotHallWall, NeedsRoomAtHall, HallSideBlocked, NoStreet }

    /// <summary>
    /// ROOM-002/003: a door, street door, window or hall door on wall segments of the plot grid. <see cref="Vertical"/>: on the line
    /// x = <see cref="X"/>, cells y … y + length − 1 (between cell columns x − 1 and x); otherwise on the line
    /// y = <see cref="Y"/>, cells x … x + length − 1.
    /// </summary>
    public sealed class RoomOpening
    {
        public int Id { get; }
        public OpeningKind Kind { get; }
        public int X { get; internal set; }
        public int Y { get; internal set; }
        public bool Vertical { get; }
        public int Length { get; }
        public int Paid { get; }

        internal RoomOpening(int id, OpeningKind kind, int x, int y, bool vertical, int length, int paid)
        {
            Id = id; Kind = kind; X = x; Y = y; Vertical = vertical; Length = length; Paid = paid;
        }

        public bool IsDoor => Kind != OpeningKind.Window;
    }

    /// <summary>A door in a wall: on <see cref="side"/> of room <see cref="roomId"/>, centred on <see cref="at"/> (plot cells
    /// along that side). <see cref="otherId"/> is the room behind it (−1 = outside, −2 = the hall: a hall door).</summary>
    public struct RoomDoor
    {
        public int roomId, otherId;
        public PlotSide side;
        public float at;
        /// <summary>ROOM-004: the wall line it is on (x for West / East sides, y for South / North), plot metres.</summary>
        public int line;
        /// <summary>Opening width in metres (wall segments).</summary>
        public int length;
        public OpeningKind kind;
        /// <summary>The opening.</summary>
        public int openingId;
    }

    /// <summary>ROOM-002: does a room work, and if not, why.</summary>
    public sealed class RoomStatus
    {
        public bool Reached, StreetDoor, Works;
        /// <summary>KI-218: it has a door at all; what stands in it when that shuts the room (null: nothing does).</summary>
        public bool HasDoor;
        public string Blocker;
        public readonly List<string> Problems = new List<string>();
        /// <summary>KI-081: things worth fixing that don't stop the room working (e.g. café seats against a wall).</summary>
        public readonly List<string> Notes = new List<string>();
        /// <summary>WARN-001: the piece of furniture each note is about.</summary>
        public readonly Dictionary<string, int> NoteItems = new Dictionary<string, int>();
        internal void Note(string text, PlacedItem item) => Note(text, item?.Id ?? 0);
        internal void Note(string text, int itemId) { Notes.Add(text); if (itemId > 0) NoteItems[text] = itemId; }
    }

    /// <summary>
    /// ROOM-001/002/003: rooms on a hall's plot. Hard rules (checked for the whole set after every change): rooms stay
    /// inside the plot, don't overlap and keep their shell's minimum size. Everything else is the player's design: hall
    /// doors, doors, street doors and windows they place, furniture, floors, wall colours and name plates. A room works
    /// when it is built, people can reach it through doors from a hall door, it has a name plate and the furniture its
    /// purpose needs. Plain C# (tests, save); money lives in <see cref="FacilityState"/>.
    /// </summary>
    public sealed class RoomLayout
    {
        /// <summary>Shared wall needed by the old automatic doors (save migration only).</summary>
        public const int MinDoorRun = 2;
        /// <summary>Depth kept free of furniture in front of a door, in metres.</summary>
        public const int DoorClearDepth = 1;

        /// <summary>Ids of rooms and openings in the hall-floor layout start above this (unique across both layouts).</summary>
        public const int HallIdBase = 10000;

        /// <summary>DR-048: ids of the other plots (east 20000+, south 30000+, north 40000+; the west plot keeps 0+).</summary>
        public static int IdBaseFor(RoomPlot plot) => plot.inHall ? HallIdBase
            : plot.side == PlotSide.East ? 2 * HallIdBase : plot.side == PlotSide.South ? 3 * HallIdBase
            : plot.side == PlotSide.North ? 4 * HallIdBase : 0;

        public RoomPlot Plot { get; }
        /// <summary>0 for the plot, <see cref="HallIdBase"/> for the hall floor.</summary>
        public int IdBase { get; }
        public RoomSettings Settings { get; }
        public IReadOnlyList<Room> Rooms => _rooms;
        public IReadOnlyList<RoomOpening> Openings => _openings;
        public int NextId { get; private set; }
        public int NextOpeningId { get; private set; }
        /// <summary>Upkeep the hall's own upkeep already pays for (the starter rooms').</summary>
        public int IncludedUpkeep { get; internal set; }

        /// <summary>ROOM-003: is the hall floor in front of this (planned) hall door free of hall equipment? (Set by
        /// <see cref="FacilityState"/>; null = always.)</summary>
        public Func<RoomOpening, bool> HallSideFree;
        /// <summary>KI-120: what blocks a door's hall side, in words (set by the hall, like <see cref="HallSideFree"/>).</summary>
        public Func<RoomOpening, string> HallSideBlocker;
        /// <summary>KI-121: does this outer door open into a room of the plot next door (set by the hall)?</summary>
        public Func<RoomOpening, bool> OpensNextDoor;
        /// <summary>KI-121: what blocks such a door inside the room next door, in words (null: free).</summary>
        public Func<RoomOpening, string> NextDoorBlocker;
        /// <summary>KI-121: is this room reached through the hall's plots together (doors between plots count)?</summary>
        public Func<Room, bool> ReachedAcrossPlots;
        /// <summary>KI-133: the 1 m inside this room of doors that the plot next door opens into it (kept free like its own doors).</summary>
        public Func<Room, List<GridRect>> NextDoorZonesInto;
        /// <summary>KI-133: what blocks a door from the plot next door inside this room, in words (null: none blocked).</summary>
        public Func<Room, string> NextDoorBlockerInto;

        /// <summary>ROOM-004: changes when the hall floor changes (equipment, hall rooms): doors onto it may become blocked or free.</summary>
        public Func<int> HallStamp;

        /// <summary>ROOM-003/004, hall floor only: is this bit of hall floor (0.5 m cells) free for room <c>id</c> (0 = a wall
        /// line) — no equipment, table space or other rooms' door fronts?</summary>
        public Func<GridRect, int, bool> FloorFree;

        /// <summary>Raised after any room, opening or item changes, or a room is finished.</summary>
        public event Action Changed;

        /// <summary>Goes up on every change (lets the UI cache plans).</summary>
        public int Version { get; private set; }

        List<Room> _rooms = new List<Room>();
        readonly List<RoomOpening> _openings = new List<RoomOpening>();
        Dictionary<int, WallSegment> _walls = new Dictionary<int, WallSegment>();

        /// <summary>ROOM-004: the walls the player built.</summary>
        public IEnumerable<WallSegment> Walls => _walls.Values;
        public int WallCount => _walls.Count;
        Dictionary<int, RoomStatus> _status;
        int _statusVersion = -1, _statusStamp;

        public RoomLayout(RoomPlot plot, RoomSettings settings)
        {
            if (!plot.IsValid) throw new ArgumentException("Room plot needs a size and a hall door.", nameof(plot));
            Plot = plot;
            Settings = settings ?? new RoomSettings();
            IdBase = IdBaseFor(plot);
            NextId = NextOpeningId = IdBase + 1;
        }

        void Bump()
        {
            Version++;
            Changed?.Invoke();
        }

        /// <summary>A plot with the starter rooms (reception south of the hall door, changing room north of it), built,
        /// with doors, floors and furniture.</summary>
        public static RoomLayout WithStarterRooms(RoomPlot plot, RoomSettings settings)
        {
            var l = new RoomLayout(plot, settings);
            l.AddStarterRooms();
            return l;
        }

        internal void AddStarterRooms()
        {
            _rooms.Clear();
            _openings.Clear();
            _walls.Clear();
            var p = Plot;
            int depth = Math.Min(p.width, p.starterDepth > 0 ? p.starterDepth : 6);
            int x = p.width - depth;
            int y0 = Math.Max(0, Math.Min(p.hallY0, p.doorY0)), y1 = Math.Min(p.depth, Math.Max(p.hallY1, p.doorY1));
            AddRaw(RoomType.Reception, new GridRect(x, y0, depth, p.doorY1 - y0));
            var changingRect = new GridRect(x, p.doorY1, depth, y1 - p.doorY1);
            if (!changingRect.IsEmpty && changingRect.h >= (Settings.Find(RoomType.Room)?.minSide ?? 3)) AddRaw(RoomType.Changing, changingRect);
            WallsAroundRooms();
            AddAutoDoors();
            foreach (var r in _rooms) { r.Floor = StarterFloor; AutoFurnish(r); }
            IncludedUpkeep = RawUpkeep();
        }

        int StarterFloor => Math.Min(1, Math.Max(0, (Settings.floors?.Count ?? 1) - 1));

        /// <summary>A built room shell with a purpose (starter rooms, migrated saves).</summary>
        Room AddRaw(RoomType purpose, GridRect rect)
        {
            var shell = purpose == RoomType.Corridor ? RoomType.Corridor : RoomType.Room;
            var def = Settings.Find(shell);
            var r = new Room(NextId++, shell, rect, 0, def != null ? def.Price(rect.w * rect.h) : 0) { Purpose = purpose };
            _rooms.Add(r);
            return r;
        }

        public Room Find(int id)
        {
            foreach (var r in _rooms) if (r.Id == id) return r;
            return null;
        }

        public RoomOpening FindOpening(int id)
        {
            foreach (var o in _openings) if (o.Id == id) return o;
            return null;
        }

        /// <summary>Rooms with this name plate (any state).</summary>
        public int Count(RoomType purpose)
        {
            int n = 0;
            foreach (var r in _rooms) if (r.Purpose == purpose) n++;
            return n;
        }

        /// <summary>Name on the plate: the player's own name, else the purpose's, else "Unnamed room".</summary>
        public string Title(Room r)
        {
            if (r == null) return "";
            if (!string.IsNullOrEmpty(r.Name)) return r.Name;
            if (!r.HasPurpose) return r.HasTable ? "Training room" : "Unnamed room"; // BUILD-010
            return Settings.Find(r.Purpose)?.displayName ?? r.Purpose.ToString();
        }

        /// <summary>Σ places of the purpose's capacity furniture (lockers, waiting seats…) in its working rooms.</summary>
        public int Capacity(RoomType purpose)
        {
            var def = Settings.Find(purpose);
            if (def == null || def.capacityRole == RoomRole.None) return 0;
            int n = 0;
            foreach (var r in _rooms) if (r.Purpose == purpose && Status(r).Works) n += r.Units(def.capacityRole);
            return n;
        }

        /// <summary>ROOM-006: places of <paramref name="role"/> furniture in the working rooms of a purpose (e.g. showers in changing rooms).</summary>
        public int UnitsIn(RoomType purpose, RoomRole role)
        {
            int n = 0;
            foreach (var r in _rooms) if (r.Purpose == purpose && Status(r).Works) n += r.Units(role);
            return n;
        }

        /// <summary>ROOM-007: club items of <paramref name="role"/> in working rooms where they have their effect.</summary>
        public int ItemsWorking(RoomRole role)
        {
            int n = 0;
            foreach (var r in _rooms)
            {
                if (!r.HasPurpose || !RoomSettings.ItemWorksIn(role, r.Purpose) || !Status(r).Works) continue;
                foreach (var i in r.Furniture.Items) if (RoomSettings.CountsAs(i.Definition, role) && !i.Broken) n++; // MAINT-002; STAFF-003 screen table
            }
            return n;
        }

        /// <summary>At least one room with this purpose works.</summary>
        public bool HasWorking(RoomType purpose)
        {
            foreach (var r in _rooms) if (r.Purpose == purpose && Status(r).Works) return true;
            return false;
        }

        /// <summary>Kept for older callers: a working room of this purpose.</summary>
        public bool HasBuilt(RoomType purpose) => HasWorking(purpose);

        int RawUpkeep()
        {
            float sum = 0f;
            foreach (var r in _rooms)
            {
                if (!r.IsBuilt) continue;
                var def = Settings.Find(r.Type);
                if (def != null) sum += def.upkeepPerM2 * r.Area;
            }
            return (int)Math.Round(sum, MidpointRounding.AwayFromZero);
        }

        /// <summary>Daily upkeep of the rooms beyond what the hall's upkeep includes.</summary>
        public int Upkeep => Math.Max(0, RawUpkeep() - IncludedUpkeep);

        // ---------------------------------------------------------------- Cells

        /// <summary>The room on plot cell (x, y), or null.</summary>
        public Room RoomAt(int x, int y)
        {
            foreach (var r in _rooms)
                if (r.Contains(x, y)) return r;
            return null;
        }

        bool IsHall(int x, int y) => Plot.IsHallCell(x, y);

        /// <summary>Rooms with a door onto the hall that isn't blocked (people come in from the hall there).</summary>
        public List<Room> HallDoorRooms()
        {
            var list = new List<Room>();
            foreach (var o in _openings)
            {
                if (!o.IsDoor || !LeadsToHall(o) || IsBlocked(o)) continue;
                RoomsOf(o, out var r, out _);
                if (r != null && !list.Contains(r)) list.Add(r);
            }
            return list;
        }

        public int HallDoorCount
        {
            get
            {
                int n = 0;
                foreach (var o in _openings) if (o.IsDoor && LeadsToHall(o)) n++;
                return n;
            }
        }


        // ---------------------------------------------------------------- Walls (ROOM-004)

        static int Key(int x, int y, bool vertical) => ((x + 4) * 16384 + (y + 4)) * 2 + (vertical ? 1 : 0);

        /// <summary>The player's wall on this segment, or null.</summary>
        public WallSegment WallAt(int x, int y, bool vertical) => _walls.TryGetValue(Key(x, y, vertical), out var w) ? w : null;

        /// <summary>
        /// A wall the player can't change that still closes rooms: on the plot the hall's wall (x = width along the hall),
        /// on the hall floor the hall's own outer walls.
        /// </summary>
        public bool IsFixedWall(int x, int y, bool vertical)
        {
            if (Plot.inHall)
                return vertical ? (x == 0 || x == Plot.width) && y >= 0 && y < Plot.depth
                                : (y == 0 || y == Plot.depth) && x >= 0 && x < Plot.width;
            return Plot.IsHallSegment(x, y, vertical);
        }

        /// <summary>Any wall (the player's or fixed) on this segment?</summary>
        public bool IsWall(int x, int y, bool vertical) => IsFixedWall(x, y, vertical) || _walls.ContainsKey(Key(x, y, vertical));

        /// <summary>Is this segment on a line of the plot / hall floor grid?</summary>
        public bool SegmentInside(int x, int y, bool vertical) =>
            vertical ? x >= 0 && x <= Plot.width && y >= 0 && y < Plot.depth
                     : y >= 0 && y <= Plot.depth && x >= 0 && x < Plot.width;

        /// <summary>The segments of a straight run from grid point (x0, y0) to (x1, y1) (snapped to its longer axis).</summary>
        public static List<(int x, int y, bool vertical)> Run(int x0, int y0, int x1, int y1)
        {
            var list = new List<(int, int, bool)>();
            bool vertical = Math.Abs(y1 - y0) > Math.Abs(x1 - x0);
            if (vertical) for (int y = Math.Min(y0, y1); y < Math.Max(y0, y1); y++) list.Add((x0, y, true));
            else for (int x = Math.Min(x0, x1); x < Math.Max(x0, x1); x++) list.Add((x, y0, false));
            return list;
        }

        /// <summary>The 0.5 m hall cells a wall segment stands on (hall floor).</summary>
        public static GridRect LineCells(int x, int y, bool vertical) =>
            vertical ? new GridRect(x * 2 - 1, y * 2, 2, 2) : new GridRect(x * 2, y * 2 - 1, 2, 2);

        /// <summary>Walls bounding a room (its own segments, fixed ones excluded).</summary>
        public List<(int x, int y, bool vertical)> BoundaryOf(Room room)
        {
            var list = new List<(int, int, bool)>();
            if (room == null) return list;
            for (int y = room.Rect.y; y < room.Rect.YMax; y++)
                for (int x = room.Rect.x; x < room.Rect.XMax; x++)
                {
                    if (!room.Contains(x, y)) continue;
                    if (!room.Contains(x - 1, y)) list.Add((x, y, true));
                    if (!room.Contains(x + 1, y)) list.Add((x + 1, y, true));
                    if (!room.Contains(x, y - 1)) list.Add((x, y, false));
                    if (!room.Contains(x, y + 1)) list.Add((x, y + 1, false));
                }
            return list;
        }

        /// <summary>Regions of cells the walls (blocked segments) close off: each a list of cells, plus whether it is closed.</summary>
        List<(List<int> cells, bool closed)> Regions(Func<int, int, bool, bool> blocks)
        {
            int w = Plot.width, d = Plot.depth;
            var seen = new bool[w * d];
            var result = new List<(List<int>, bool)>();
            var queue = new Queue<int>();
            for (int start = 0; start < w * d; start++)
            {
                if (seen[start]) continue;
                var cells = new List<int>();
                bool closed = true;
                seen[start] = true;
                queue.Enqueue(start);
                while (queue.Count > 0)
                {
                    int c = queue.Dequeue();
                    cells.Add(c);
                    int x = c % w, y = c / w;
                    // east, west, north, south: the line crossed and the neighbour
                    for (int k = 0; k < 4; k++)
                    {
                        int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0);
                        bool v = k < 2;
                        int lx = k == 0 ? x + 1 : x, ly = k == 2 ? y + 1 : y;
                        if (blocks(lx, ly, v)) continue;
                        if (nx < 0 || ny < 0 || nx >= w || ny >= d) { closed = false; continue; }
                        int n = nx + ny * w;
                        if (seen[n]) continue;
                        seen[n] = true;
                        queue.Enqueue(n);
                    }
                }
                result.Add((cells, closed));
            }
            return result;
        }

        /// <summary>
        /// The rooms the given walls make: closed regions of at least <see cref="RoomSettings.minRoomArea"/> m² (on the
        /// hall floor the largest region is the hall itself). Each inherits the current room it overlaps most (largest
        /// overlap first): id, name plate, finish and the furniture that still fits; the rest are new, unnamed rooms.
        /// Furniture goes to the room its centre is in, or is lost. A closed area that was no room before becomes one only
        /// when <paramref name="touched"/> says one of its walls changes now (the player closed it): spaces left between
        /// rooms of an older save stay open courtyards.
        /// </summary>
        List<Room> Reshape(Func<int, int, bool, bool> blocks, Func<int, int, bool, int> daysOf, ref int nextId, List<PlacedItem> lost,
                           Func<int, int, bool, bool> touched = null)
        {
            int w = Plot.width;
            var regions = Regions(blocks);
            int minArea = Math.Max(1, Settings.minRoomArea);
            if (Plot.inHall && regions.Count > 0)
            {
                int big = 0;
                for (int i = 1; i < regions.Count; i++) if (regions[i].cells.Count > regions[big].cells.Count) big = i;
                regions.RemoveAt(big);
            }
            regions.RemoveAll(r => !r.closed || r.cells.Count < minArea);

            // Overlaps with today's rooms.
            var pairs = new List<(int overlap, int region, Room old)>();
            for (int i = 0; i < regions.Count; i++)
            {
                var counts = new Dictionary<Room, int>();
                foreach (int c in regions[i].cells)
                {
                    var o = RoomAt(c % w, c / w);
                    if (o != null) counts[o] = counts.TryGetValue(o, out int n) ? n + 1 : 1;
                }
                foreach (var kv in counts) pairs.Add((kv.Value, i, kv.Key));
            }
            pairs.Sort((p, q) => p.overlap != q.overlap ? q.overlap.CompareTo(p.overlap) : p.old.Id.CompareTo(q.old.Id));
            var heir = new Room[regions.Count];
            var taken = new HashSet<Room>();
            foreach (var p in pairs)
            {
                if (heir[p.region] != null || taken.Contains(p.old)) continue;
                heir[p.region] = p.old;
                taken.Add(p.old);
            }

            var rooms = new List<Room>(regions.Count);
            for (int i = 0; i < regions.Count; i++)
            {
                var cells = regions[i].cells;
                int x0 = int.MaxValue, y0 = int.MaxValue, x1 = int.MinValue, y1 = int.MinValue;
                foreach (int c in cells) { int x = c % w, y = c / w; x0 = Math.Min(x0, x); y0 = Math.Min(y0, y); x1 = Math.Max(x1, x); y1 = Math.Max(y1, y); }
                var box = new GridRect(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
                var mask = new bool[box.w * box.h];
                foreach (int c in cells) mask[(c % w - x0) + (c / w - y0) * box.w] = true;
                var old = heir[i];
                if (old == null)
                {
                    var probe = new Room(0, box, mask);
                    bool closedNow = false;
                    if (touched != null) foreach (var (sx, sy, sv) in BoundaryOf(probe)) if (touched(sx, sy, sv)) { closedNow = true; break; }
                    if (!closedNow) continue;
                }
                var room = new Room(old != null ? old.Id : nextId++, box, mask);
                if (old != null) { room.Purpose = old.Purpose; room.Name = old.Name; room.Floor = old.Floor; room.Wall = old.Wall; room.Paid = old.Paid; }
                // Construction: the slowest wall around it.
                int days = 0;
                foreach (var (sx, sy, sv) in BoundaryOf(room)) days = Math.Max(days, daysOf(sx, sy, sv));
                room.DaysLeft = days;
                rooms.Add(room);
            }

            // Furniture: heirs keep their own items (ids kept), everything else moves to the room its centre is in.
            Room Target(Room from, PlacedItem it)
            {
                var r = it.Rect;
                int cx = (from.Rect.x * 4 + r.x * 2 + r.w) / 4, cy = (from.Rect.y * 4 + r.y * 2 + r.h) / 4; // centre cell (metres; items in 0.5 m cells)
                foreach (var n in rooms) if (n.Contains(cx, cy)) return n;
                return null;
            }
            var moved = new List<(Room from, PlacedItem item, Room to)>();
            foreach (var old in _rooms)
                foreach (var it in old.Furniture.Items)
                {
                    var to = Target(old, it);
                    if (to == null) { lost?.Add(it); continue; }
                    if (to.Id == old.Id)
                    {
                        int dx = (old.Rect.x - to.Rect.x) * 2, dy = (old.Rect.y - to.Rect.y) * 2;
                        if (!to.Furniture.TryRestore(it.Id, it.Definition, it.X + dx, it.Y + dy, it.Rotation, it.ColorIndex, out _)) lost?.Add(it);
                        else to.Furniture.Find(it.Id).CopyStateFrom(it); // KI-161
                    }
                    else moved.Add((old, it, to));
                }
            foreach (var (from, it, to) in moved)
            {
                int dx = (from.Rect.x - to.Rect.x) * 2, dy = (from.Rect.y - to.Rect.y) * 2;
                if (!to.Furniture.TryPlace(it.Definition, it.X + dx, it.Y + dy, it.Rotation, out var placed, out _, it.ColorIndex)) lost?.Add(it);
                else placed.CopyStateFrom(it); // KI-161
            }
            foreach (var old in _rooms)
                foreach (var n in rooms) if (n.Id == old.Id) n.Furniture.EnsureNextId(old.Furniture.NextId);
            return rooms;
        }

        int DaysOfCurrent(int x, int y, bool vertical) => WallAt(x, y, vertical)?.DaysLeft ?? 0;

        /// <summary>Recomputes the rooms from today's walls (after a load or migration).</summary>
        void ReshapeNow(List<PlacedItem> lost = null)
        {
            int next = NextId;
            _rooms = Reshape(IsWall, DaysOfCurrent, ref next, lost);
            NextId = next;
        }

        /// <summary>Walls round every room (rectangles: starter rooms, older saves), then the rooms from them.</summary>
        void WallsAroundRooms()
        {
            int price = Math.Max(0, Settings.wallPricePerM);
            foreach (var r in _rooms)
                foreach (var (x, y, v) in BoundaryOf(r))
                    if (!IsWall(x, y, v)) _walls[Key(x, y, v)] = new WallSegment(x, y, v, r.DaysLeft, price);
            ReshapeNow();
        }

        /// <summary>
        /// What building (or removing, <paramref name="remove"/>) these wall segments does: the rooms after it, what
        /// they cost or give back, the furniture and doors that would go. Segments that are already walls (building) or
        /// not the player's walls (removing) are skipped.
        /// </summary>
        public WallPlan PlanWalls(List<(int x, int y, bool vertical)> segments, bool remove)
        {
            var plan = new WallPlan { Remove = remove, version = Version };
            if (segments == null || segments.Count == 0) { plan.Error = WallError.Empty; return plan; }
            foreach (var seg in segments)
            {
                if (!SegmentInside(seg.x, seg.y, seg.vertical)) { plan.Error = WallError.OutOfPlot; return plan; }
                bool mine = _walls.ContainsKey(Key(seg.x, seg.y, seg.vertical));
                if (remove ? mine : !IsWall(seg.x, seg.y, seg.vertical))
                    if (!plan.Segments.Contains(seg)) plan.Segments.Add(seg);
            }
            if (plan.Segments.Count == 0) { plan.Error = remove ? WallError.NoWall : WallError.Exists; return plan; }

            int price = Math.Max(0, Settings.wallPricePerM);
            int days = Settings.wallMetresPerDay > 0f ? Math.Max(1, (int)Math.Ceiling(plan.Segments.Count / Settings.wallMetresPerDay - 1e-4)) : 0;
            plan.Days = remove ? 0 : days;
            var changed = new HashSet<int>();
            foreach (var (x, y, v) in plan.Segments) changed.Add(Key(x, y, v));
            if (!remove)
            {
                plan.WallCost = price * plan.Segments.Count;
                if (FloorFree != null)
                    foreach (var (x, y, v) in plan.Segments)
                        if (!FloorFree(LineCells(x, y, v), 0)) { plan.Error = WallError.HallFloorTaken; return plan; }
            }
            else
                foreach (var (x, y, v) in plan.Segments) plan.WallRefund += (int)Math.Floor(WallAt(x, y, v).Paid * Settings.refund);

            bool Blocks(int x, int y, bool v)
            {
                if (IsFixedWall(x, y, v)) return true;
                int k = Key(x, y, v);
                return remove ? _walls.ContainsKey(k) && !changed.Contains(k) : _walls.ContainsKey(k) || changed.Contains(k);
            }
            int DaysOf(int x, int y, bool v) => !remove && changed.Contains(Key(x, y, v)) ? days : DaysOfCurrent(x, y, v);

            int next = NextId;
            var rooms = Reshape(Blocks, DaysOf, ref next, plan.LostItems, remove ? null : (Func<int, int, bool, bool>)((x, y, v) => changed.Contains(Key(x, y, v))));
            plan.next = rooms;
            plan.nextId = next;

            // Hall floor: the new rooms' floor must be free.
            if (FloorFree != null)
                foreach (var r in rooms)
                    foreach (var strip in r.Strips())
                        if (!FloorFree(new GridRect(strip.x * 2, strip.y * 2, strip.w * 2, strip.h * 2), r.Id))
                        { plan.Error = WallError.HallFloorTaken; return plan; }

            // Floor area and rooms gained / lost.
            for (int y = 0; y < Plot.depth; y++)
                for (int x = 0; x < Plot.width; x++)
                {
                    bool before = RoomAt(x, y) != null, after = false;
                    foreach (var r in rooms) if (r.Contains(x, y)) { after = true; break; }
                    if (after && !before) plan.CellsGained++;
                    else if (before && !after) plan.CellsLost++;
                }
            plan.FloorCost = plan.CellsGained * Math.Max(0, Settings.floorPricePerM2);
            plan.FloorRefund = (int)Math.Floor(plan.CellsLost * Math.Max(0, Settings.floorPricePerM2) * Settings.refund);
            foreach (var r in rooms) if (Find(r.Id) == null) plan.RoomsAdded++;
            foreach (var r in _rooms) if (!rooms.Exists(n => n.Id == r.Id)) plan.RoomsGone++;
            foreach (var it in plan.LostItems) plan.ItemRefund += it.Definition.SellValueFor(it.ColorIndex) + it.AddonSellValue; // KI-161

            // Doors and windows: those on removed walls, or no longer between the right spaces.
            var keepRooms = _rooms;
            var keepWalls = _walls;
            try
            {
                _rooms = rooms;
                _walls = new Dictionary<int, WallSegment>(keepWalls);
                foreach (var (x, y, v) in plan.Segments)
                {
                    if (remove) _walls.Remove(Key(x, y, v));
                    else _walls[Key(x, y, v)] = new WallSegment(x, y, v, days, price);
                }
                foreach (var o in _openings)
                {
                    var e = CheckOpening(o.Kind, o.X, o.Y, o.Vertical, out _, out _, o.Id);
                    if (e == OpeningError.None || e == OpeningError.InTheWay || e == OpeningError.HallSideBlocked) continue;
                    plan.LostOpenings.Add(o);
                    plan.OpeningRefund += (int)Math.Floor(o.Paid * Settings.refund);
                }
            }
            finally { _rooms = keepRooms; _walls = keepWalls; }
            return plan;
        }

        /// <summary>A straight run from grid point (x0, y0) to (x1, y1).</summary>
        public WallPlan PlanWalls(int x0, int y0, int x1, int y1, bool remove) => PlanWalls(Run(x0, y0, x1, y1), remove);

        /// <summary>Taking a room down: its own walls that no other room uses.</summary>
        public WallPlan PlanDemolish(Room room)
        {
            var segs = new List<(int, int, bool)>();
            if (room != null)
                foreach (var (x, y, v) in BoundaryOf(room))
                {
                    if (!_walls.ContainsKey(Key(x, y, v))) continue;
                    int ox = v ? (room.Contains(x, y) ? x - 1 : x) : x, oy = v ? y : (room.Contains(x, y) ? y - 1 : y);
                    if (RoomAt(ox, oy) == null) segs.Add((x, y, v));
                }
            if (segs.Count == 0) return new WallPlan { Error = WallError.NoWall, Remove = true };
            return PlanWalls(segs, true);
        }

        /// <summary>Applies a plan made on today's layout (money is handled by <see cref="FacilityState"/>).</summary>
        internal bool ApplyWalls(WallPlan plan)
        {
            if (plan == null || !plan.Ok || plan.version != Version || plan.next == null) return false;
            int price = Math.Max(0, Settings.wallPricePerM);
            foreach (var (x, y, v) in plan.Segments)
            {
                if (plan.Remove) _walls.Remove(Key(x, y, v));
                else _walls[Key(x, y, v)] = new WallSegment(x, y, v, plan.Days, price);
            }
            // Rooms whose shape didn't change stay the same objects (views and tools hold on to them).
            var next = new List<Room>(plan.next.Count);
            foreach (var n in plan.next)
            {
                var old = Find(n.Id);
                if (old != null && old.SameShape(n) && old.Furniture.Items.Count == n.Furniture.Items.Count) { old.DaysLeft = n.DaysLeft; next.Add(old); }
                else next.Add(n);
            }
            _rooms = next;
            NextId = plan.nextId;
            foreach (var o in plan.LostOpenings) _openings.Remove(o);
            Bump();
            return true;
        }

        public static string Describe(RoomError e)
        {
            switch (e)
            {
                case RoomError.UnknownType: return "Unknown room type";
                case RoomError.OutOfPlot: return "Outside the building plot";
                case RoomError.TooSmall: return "Too small";
                case RoomError.Overlaps: return "Overlaps another room";
                case RoomError.TooMany: return "The club has one of these already";
                case RoomError.DoorUncovered: return "A room must stay in front of the hall door";
                case RoomError.NotConnected: return "No way in";
                case RoomError.NoReception: return "The club needs a reception (the entrance)";
                case RoomError.ReceptionClosedIn: return "The reception needs a street door";
                case RoomError.NothingLeft: return "The last room can't be demolished";
                case RoomError.HallFloorTaken: return "Hall equipment, a table's space or a hall door is in the way";
                default: return null;
            }
        }

        public static string Describe(WallError e)
        {
            switch (e)
            {
                case WallError.Empty: return "Drag along the grid to draw a wall";
                case WallError.OutOfPlot: return "Outside the building area";
                case WallError.Exists: return "There is a wall there already";
                case WallError.NoWall: return "No wall of yours there";
                case WallError.HallFloorTaken: return "Hall equipment is in the way (move or sell it first)";
                default: return null;
            }
        }

        // ---------------------------------------------------------------- Openings (doors, street doors, windows)

        public static int LengthOf(OpeningKind kind) => kind == OpeningKind.Door ? 1 : 2;

        public static string OpeningName(OpeningKind k) =>
            k == OpeningKind.StreetDoor ? "street door" : k == OpeningKind.Window ? "window" : k == OpeningKind.HallDoor ? "hall door" : "door";

        /// <summary>Depth of hall floor (metres) kept free in front of a hall door.</summary>
        public const int HallDoorClearDepth = 2;

        /// <summary>Depth of hall floor kept free in front of the door of a room built in the hall.</summary>
        public const int HallFloorDoorClearDepth = 1;

        /// <summary>Cells on both sides of segment <paramref name="i"/> of an opening line: a = west / south, b = east / north.</summary>
        static void Sides(int x, int y, bool vertical, int i, out int ax, out int ay, out int bx, out int by)
        {
            if (vertical) { ax = x - 1; ay = y + i; bx = x; by = y + i; }
            else { ax = x + i; ay = y - 1; bx = x + i; by = y; }
        }

        /// <summary>Can an opening go on this wall line? <paramref name="roomA"/> / <paramref name="roomB"/>: the rooms it joins
        /// (an outside opening has its room in <paramref name="roomA"/>).</summary>
        public OpeningError CheckOpening(OpeningKind kind, int x, int y, bool vertical, out Room roomA, out Room roomB, int ignoreId = 0)
        {
            // ROOM-004: any door goes on any wall with a room behind it; what it joins follows from where it is (room ↔ room,
            // room ↔ hall, room ↔ outside). Nothing in the way refuses it: a blocked door just doesn't count (IsBlocked).
            roomA = roomB = null;
            int len = LengthOf(kind);
            if (OnHallWall(x, y, vertical, len))
            {
                // The plot's fixed wall to the hall: doors from one room into the hall (no windows: it's the hall's own wall).
                if (kind == OpeningKind.Window) return OpeningError.HallWall;
                for (int i = 0; i < len; i++)
                {
                    Plot.CellAtHall((vertical ? y : x) + i, out int cx, out int cy);
                    var a = RoomAt(cx, cy);
                    if (a == null) return OpeningError.NeedsRoomAtHall;
                    if (i == 0) roomA = a;
                    else if (a != roomA) return OpeningError.NotAWall;
                }
            }
            else
            {
                for (int i = 0; i < len; i++)
                    if (!_walls.ContainsKey(vertical ? Key(x, y + i, true) : Key(x + i, y, false))) return OpeningError.NotAWall;
                for (int i = 0; i < len; i++)
                {
                    Sides(x, y, vertical, i, out int ax, out int ay, out int bx, out int by);
                    var a = RoomAt(ax, ay);
                    var b = RoomAt(bx, by);
                    if (a == b) return OpeningError.NotAWall; // inside a room, or no room on either side
                    if (i == 0) { roomA = a; roomB = b; }
                    else if (a != roomA || b != roomB) return OpeningError.NotAWall;
                }
                if (roomA == null) { roomA = roomB; roomB = null; }
            }
            foreach (var o in _openings)
            {
                if (o.Id == ignoreId || o.Vertical != vertical) continue;
                if (vertical ? o.X != x || y >= o.Y + o.Length || o.Y >= y + len
                             : o.Y != y || x >= o.X + o.Length || o.X >= x + len) continue;
                return OpeningError.Taken;
            }
            return OpeningError.None;
        }

        /// <summary>Is this run on the plot's fixed wall to the hall?</summary>
        bool OnHallWall(int x, int y, bool vertical, int len)
        {
            if (Plot.inHall) return false;
            for (int i = 0; i < len; i++)
                if (!(vertical ? Plot.IsHallSegment(x, y + i, true) : Plot.IsHallSegment(x + i, y, false))) return false;
            return true;
        }

        /// <summary>Does this opening lead onto the hall (plot: in the hall's wall; hall floor: onto the open floor)?</summary>
        public bool LeadsToHall(RoomOpening o)
        {
            if (o == null) return false;
            if (!Plot.inHall) return OnHallWall(o.X, o.Y, o.Vertical, o.Length);
            RoomsOf(o, out var a, out var b);
            return a != null && b == null;
        }

        /// <summary>Does this opening lead outside (a room on one side, open plot on the other)?</summary>
        public bool LeadsOutside(RoomOpening o)
        {
            if (o == null || Plot.inHall || LeadsToHall(o)) return false;
            RoomsOf(o, out var a, out var b);
            return a != null && b == null && !(OpensNextDoor?.Invoke(o) ?? false); // KI-121: into the next plot's room
        }

        /// <summary>
        /// ROOM-004: is something in the way of this door: furniture in its 1 m inside a room, or (towards the hall) hall
        /// equipment, a hall room or a wall in front of it? A blocked door doesn't count as a way in.
        /// </summary>
        public bool IsBlocked(RoomOpening o)
        {
            if (o == null || !o.IsDoor) return false;
            RoomsOf(o, out var a, out var b);
            foreach (var room in new[] { a, b })
            {
                if (room == null) continue;
                var zone = ClearZone(room, o);
                foreach (var item in room.Furniture.Items)
                    if (!item.Definition.onWall && item.Definition.roomRole != RoomRole.DoorMat && item.Rect.Overlaps(zone)) return true;
            }
            if (NextDoorBlocker != null && NextDoorBlocker(o) != null) return true; // KI-121
            return LeadsToHall(o) && HallSideFree != null && !HallSideFree(o);
        }

        /// <summary>KI-197: could a door go here as far as this room is concerned: no other opening in the way, no furniture in front of it?</summary>
        public bool DoorFitsOn(Room room, RoomOpening o)
        {
            foreach (var other in _openings)
                if (other.Vertical == o.Vertical && (o.Vertical ? other.X == o.X && o.Y < other.Y + other.Length && other.Y < o.Y + o.Length
                                                                : other.Y == o.Y && o.X < other.X + other.Length && other.X < o.X + o.Length)) return false;
            var zone = ClearZone(room, o);
            foreach (var item in room.Furniture.Items)
                if (!item.Definition.onWall && item.Definition.roomRole != RoomRole.DoorMat && item.Rect.Overlaps(zone)) return false;
            return true;
        }

        /// <summary>KI-198: the working reception whose last way to the street a room here would shut (null: none).</summary>
        public Room StreetDoorShutBy(GridRect ground)
        {
            if (Plot.inHall) return null;
            foreach (var r in _rooms)
            {
                if (r.Purpose != RoomType.Reception || !Status(r).Works) continue;
                bool shuts = false, open = false;
                foreach (var o in _openings)
                {
                    if (!o.IsDoor || !LeadsOutside(o)) continue;
                    RoomsOf(o, out var a, out _);
                    if (a != r) continue;
                    bool first = RoomAt(o.X, o.Y) == null; // the outside is on the opening's own cell, else one cell before it
                    var front = new GridRect(o.Vertical && !first ? o.X - 1 : o.X, !o.Vertical && !first ? o.Y - 1 : o.Y, o.Vertical ? 1 : o.Length, o.Vertical ? o.Length : 1);
                    if (front.Overlaps(ground)) shuts = true; else open = true;
                }
                if (shuts && !open) return r;
            }
            return null;
        }

        /// <summary>KI-215: what would block a door fitted here, in words; null if it would be free.</summary>
        public string BlockerAt(OpeningKind kind, int x, int y, bool vertical) =>
            BlockerOf(new RoomOpening(-1, kind, x, y, vertical, LengthOf(kind), 0));

        /// <summary>KI-226: metres of floor to keep free at a blocked door: 2 m on the hall side of a plot's hall door, else 1 m.</summary>
        int KeepFreeOf(RoomOpening o)
        {
            if (Plot.inHall || !LeadsToHall(o) || HallSideFree == null || HallSideFree(o)) return 1;
            RoomsOf(o, out var a, out var b);
            foreach (var room in new[] { a, b })
            {
                if (room == null) continue;
                var zone = ClearZone(room, o);
                foreach (var item in room.Furniture.Items)
                    if (!item.Definition.onWall && item.Definition.roomRole != RoomRole.DoorMat && item.Rect.Overlaps(zone)) return 1; // named first
            }
            return HallDoorClearDepth;
        }

        /// <summary>KI-120: what blocks this door, in words ("the treatment bed inside the door", "the weight bench in the Gym"); null if free.</summary>
        public string BlockerOf(RoomOpening o)
        {
            if (o == null || !o.IsDoor) return null;
            RoomsOf(o, out var a, out var b);
            foreach (var room in new[] { a, b })
            {
                if (room == null) continue;
                var zone = ClearZone(room, o);
                foreach (var item in room.Furniture.Items)
                    if (!item.Definition.onWall && item.Definition.roomRole != RoomRole.DoorMat && item.Rect.Overlaps(zone))
                        return $"the {item.Definition.displayName.ToLowerInvariant()} inside the door ({Title(room)})";
            }
            var next = NextDoorBlocker?.Invoke(o); // KI-121
            if (next != null) return next;
            if (LeadsToHall(o) && HallSideFree != null && !HallSideFree(o))
                return HallSideBlocker?.Invoke(o) ?? "something in front of it in the hall";
            return null;
        }

        public static string Describe(OpeningError e)
        {
            switch (e)
            {
                case OpeningError.NotAWall: return "Put it on a wall";
                case OpeningError.HallWall: return "That's the hall's wall";
                case OpeningError.NeedsTwoRooms: return "A door joins two rooms (use a street door on an outside wall)";
                case OpeningError.NeedsOutside: return "Street doors and windows go on an outside wall";
                case OpeningError.Taken: return "There is a door or window there already";
                case OpeningError.InTheWay: return "Furniture in the way: keep 1 m free inside the door";
                case OpeningError.NotHallWall: return "Hall doors go in the hall's wall";
                case OpeningError.NeedsRoomAtHall: return "Build a room against the hall's wall here first";
                case OpeningError.HallSideBlocked: return "Hall equipment or a room in the way: keep the hall floor in front of it free";
                case OpeningError.NoStreet: return "No street here: street doors go on the plot";
                default: return null;
            }
        }

        /// <summary>The rooms an opening is on (both for a door; the one room in <paramref name="a"/> for an outside opening).</summary>
        public void RoomsOf(RoomOpening o, out Room a, out Room b)
        {
            Sides(o.X, o.Y, o.Vertical, 0, out int ax, out int ay, out int bx, out int by);
            a = RoomAt(ax, ay);
            b = RoomAt(bx, by);
            if (a == null) { a = b; b = null; }
        }

        /// <summary>Furniture cells (room grid, 0.5 m) to keep free inside an opening of <paramref name="room"/>.</summary>
        public GridRect ClearZone(Room room, RoomOpening o)
        {
            var g = room.Rect;
            int d = DoorClearDepth * 2;
            if (o.Vertical)
            {
                bool roomEast = room.Contains(o.X, o.Y); // the line is a west wall of the room
                int lx = (o.X - g.x) * 2;
                return new GridRect(roomEast ? lx : lx - d, (o.Y - g.y) * 2, d, o.Length * 2);
            }
            bool roomNorth = room.Contains(o.X, o.Y); // the line is a south wall of the room
            int ly = (o.Y - g.y) * 2;
            return new GridRect((o.X - g.x) * 2, roomNorth ? ly : ly - d, o.Length * 2, d);
        }

        /// <summary>Every furniture-free zone of a room (its doors and hall doors).</summary>
        public List<GridRect> ClearZones(Room room)
        {
            var zones = new List<GridRect>();
            foreach (var o in _openings)
            {
                if (!o.IsDoor) continue;
                RoomsOf(o, out var a, out var b);
                if (a == room || b == room) zones.Add(ClearZone(room, o));
            }
            var next = NextDoorZonesInto?.Invoke(room); // KI-133
            if (next != null) zones.AddRange(next);
            return zones;
        }

        /// <summary>
        /// Can this room item go at (x, y) in the room's 0.5 m grid? Furniture may go in front of a door (DR-043: the door
        /// is then blocked, the player's choice; see <see cref="CoversDoor"/>). <paramref name="keepDoorsClear"/> refuses it
        /// there, for the game's own furnishing of starter / migrated rooms.
        /// </summary>
        public PlacementError CheckItem(Room room, EquipmentDefinition def, int x, int y, int rotation, int ignoreId = 0, bool keepDoorsClear = false)
        {
            if (room == null || def == null || def.IsAddon) return PlacementError.UnknownItem; // BUILD-010: any item but a court add-on
            var error = room.Furniture.Check(def, x, y, rotation, ignoreId);
            if (error != PlacementError.None) return error;
            if (def.onWall && !AgainstWall(room, def, x, y, rotation)) return PlacementError.NotOnWall; // KI-082
            if (keepDoorsClear && CoversDoor(room, def, x, y, rotation)) return PlacementError.Blocked;
            if (ClosesStaffAisle(room, def, x, y, rotation, ignoreId)) return PlacementError.NoStaffWay; // STAFF-004
            return PlacementError.None;
        }

        /// <summary>
        /// KI-082: a wall item's back edge (the side opposite its front, by rotation: 0 faces +y, 1 +x, 2 −y, 3 −x) lies
        /// on the room's outline along its whole width, with no door or window in that stretch of wall.
        /// </summary>
        public bool AgainstWall(Room room, EquipmentDefinition def, int x, int y, int rotation)
        {
            var r = def.RectAt(x, y, rotation);
            var g = room.Rect;
            int rot = ((rotation % 4) + 4) % 4;
            bool vertical = rot == 1 || rot == 3;           // the back edge runs along y (a west / east wall)
            int edge = rot == 0 ? r.y : rot == 1 ? r.x : rot == 2 ? r.YMax : r.XMax; // furniture cells
            if (edge % 2 != 0) return false;                 // walls run on whole metres
            int line = (vertical ? g.x : g.y) + edge / 2;    // the wall line, plot metres
            int from = vertical ? r.y : r.x, to = vertical ? r.YMax : r.XMax;
            for (int c = from; c < to; c++)
            {
                int along = (vertical ? g.y : g.x) + c / 2;  // plot metre cell along the wall
                int inX = vertical ? (rot == 1 ? line : line - 1) : along, inY = vertical ? along : (rot == 0 ? line : line - 1);
                int outX = vertical ? (rot == 1 ? line - 1 : line) : along, outY = vertical ? along : (rot == 0 ? line - 1 : line);
                if (!room.Contains(inX, inY) || room.Contains(outX, outY)) return false;
                foreach (var o in _openings)
                    if (o.Vertical == vertical && (vertical ? o.X : o.Y) == line && along >= (vertical ? o.Y : o.X) && along < (vertical ? o.Y : o.X) + o.Length)
                        return false;
            }
            return true;
        }

        /// <summary>
        /// KI-082: the plot cells (1 m) right behind an item's back edge, and the side of the room that wall is on.
        /// For a wall item: the cells on the far side of its wall (outside, the hall, or a neighbouring room).
        /// </summary>
        public List<(int x, int y)> CellsBehind(Room room, EquipmentDefinition def, int x, int y, int rotation, out PlotSide side)
        {
            var r = def.RectAt(x, y, rotation);
            var g = room.Rect;
            int rot = ((rotation % 4) + 4) % 4;
            side = rot == 0 ? PlotSide.South : rot == 1 ? PlotSide.West : rot == 2 ? PlotSide.North : PlotSide.East;
            var list = new List<(int x, int y)>();
            bool vertical = rot == 1 || rot == 3;
            int from = vertical ? r.y : r.x, to = vertical ? r.YMax : r.XMax;
            for (int c = from; c < to; c++)
            {
                int along = (vertical ? g.y : g.x) + c / 2;
                // the furniture row / column just behind the back edge, in plot metres (floor division: it may be −1)
                (int, int) cell = rot == 0 ? (along, g.y + FloorHalf(r.y - 1))
                                : rot == 2 ? (along, g.y + FloorHalf(r.YMax))
                                : rot == 1 ? (g.x + FloorHalf(r.x - 1), along)
                                : (g.x + FloorHalf(r.XMax), along);
                if (!list.Contains(cell)) list.Add(cell);
            }
            return list;
        }

        static int FloorHalf(int cells) => (int)Math.Floor(cells / 2.0);

        /// <summary>KI-122: furniture a member of staff works at (they stand on one side of it).</summary>
        public static bool NeedsStaffSpace(RoomRole role) =>
            role == RoomRole.ReceptionDesk || role == RoomRole.CafeCounter || role == RoomRole.TreatmentBed;

        /// <summary>
        /// KI-122: where the staff stand at this item: 0 = behind it (its back edge, the model's own work place), 2 = in front
        /// (turned round to face it), −1 = neither side has a free 0.5 m strip of the room's floor (a wall, the room's
        /// edge or other standing furniture there). Staff used to stand in the wall or on the next bed.
        /// </summary>
        public static int StaffSide(Room room, PlacedItem item)
        {
            if (room == null || item == null) return -1;
            int rot = ((item.Rotation % 4) + 4) % 4;
            if (HasAisle(item.Definition)) // STAFF-004: its own aisle; closed in, the barista serves from the front (the room still says so)
                return AisleOpen(room, item.Rect, item.Rotation, item.Id) ? 0 : StaffStripFree(room, item, (rot + 2) % 4) ? 2 : -1;
            if (StaffStripFree(room, item, rot)) return 0;
            if (StaffStripFree(room, item, (rot + 2) % 4)) return 2;
            return -1;
        }

        /// <summary>A staff aisle closed in by a front part (the café counter). The staff kitchen's floor in front of it is open.</summary>
        /// <summary>KI-124: a staff chair (anywhere), or a computer / office table the staff sit at in their own room.</summary>
        static bool SatAtFromFrontOrSide(RoomRole role, Room r) =>
            role == RoomRole.StaffChair && r.HasPurpose
            || (role == RoomRole.Computer || role == RoomRole.WorkDesk) && r.HasPurpose && RoomSettings.StaffOnlySeat(r.Purpose);

        /// <summary>KI-124: the 0.5 m strip in front of the item or at one of its sides is free floor of the room.</summary>
        public static bool Reachable(Room room, PlacedItem item)
        {
            int rot = ((item.Rotation % 4) + 4) % 4;
            return StaffStripFree(room, item, (rot + 2) % 4) || StaffStripFree(room, item, (rot + 1) % 4) || StaffStripFree(room, item, (rot + 3) % 4);
        }

        static bool HasAisle(EquipmentDefinition def) =>
            def != null && def.staffAisle.y > 0f && def.footprint.y * HallLayout.CellSize - def.staffAisle.y > 0.05f;

        /// <summary>
        /// STAFF-004: a counter with its own staff aisle (the café counter) is a closed pocket unless one of its ends opens onto
        /// free floor; the NavMesh drops a pocket that small, and the barista could never walk in. The ways in: a 1 m wide strip
        /// beside either end, the counter's full depth, inside the room and free of standing furniture.
        /// </summary>
        public static bool AisleOpen(Room room, GridRect r, int rotation, int ignoreId, GridRect? extra = null)
        {
            int rot = ((rotation % 4) + 4) % 4;
            bool vertical = rot == 1 || rot == 3; // back to a west / east wall: the counter runs along y
            var a = vertical ? new GridRect(r.x, r.y - 2, r.w, 2) : new GridRect(r.x - 2, r.y, 2, r.h);
            var b = vertical ? new GridRect(r.x, r.YMax, r.w, 2) : new GridRect(r.XMax, r.y, 2, r.h);
            return EndFree(room, a, ignoreId, extra) || EndFree(room, b, ignoreId, extra);
        }

        static bool EndFree(Room room, GridRect strip, int ignoreId, GridRect? extra)
        {
            if (extra.HasValue && extra.Value.Overlaps(strip)) return false;
            var g = room.Rect;
            for (int y = strip.y; y < strip.YMax; y++)
                for (int x = strip.x; x < strip.XMax; x++)
                    if (!room.Contains(g.x + FloorHalf(x), g.y + FloorHalf(y))) return false;
            foreach (var it in room.Furniture.Items)
            {
                if (it.Id == ignoreId || it.Definition.onWall || it.Definition.roomRole == RoomRole.DoorMat) continue;
                if (it.Rect.Overlaps(strip)) return false;
            }
            return true;
        }

        /// <summary>STAFF-004: this item at this spot would leave a café counter's staff aisle with no way in (its own, or one
        /// that has a way in now).</summary>
        bool ClosesStaffAisle(Room room, EquipmentDefinition def, int x, int y, int rotation, int ignoreId)
        {
            if (def.onWall || def.roomRole == RoomRole.DoorMat) return false;
            var rect = def.RectAt(x, y, rotation);
            if (HasAisle(def) && !AisleOpen(room, rect, rotation, ignoreId)) return true;
            foreach (var it in room.Furniture.Items)
                if (it.Id != ignoreId && HasAisle(it.Definition) && AisleOpen(room, it.Rect, it.Rotation, ignoreId)
                    && !AisleOpen(room, it.Rect, it.Rotation, ignoreId, rect)) return true;
            return false;
        }

        /// <summary>The 0.5 m strip along the item's back edge when it faces <paramref name="rot"/> (0: back to the south).</summary>
        static bool StaffStripFree(Room room, PlacedItem self, int rot)
        {
            var r = self.Rect;
            var strip = rot == 0 ? new GridRect(r.x, r.y - 1, r.w, 1) : rot == 2 ? new GridRect(r.x, r.YMax, r.w, 1)
                      : rot == 1 ? new GridRect(r.x - 1, r.y, 1, r.h) : new GridRect(r.XMax, r.y, 1, r.h);
            var g = room.Rect;
            for (int y = strip.y; y < strip.YMax; y++)
                for (int x = strip.x; x < strip.XMax; x++)
                    if (!room.Contains(g.x + FloorHalf(x), g.y + FloorHalf(y))) return false;
            foreach (var it in room.Furniture.Items)
            {
                if (it == self || it.Definition.onWall || it.Definition.roomRole == RoomRole.DoorMat) continue;
                if (it.Rect.Overlaps(strip)) return false;
            }
            return true;
        }

        /// <summary>Is this plot cell open air (no room, not the hall)?</summary>
        public bool IsOutside(int x, int y) => RoomAt(x, y) == null && !IsHall(x, y);

        /// <summary>
        /// KI-082: the free wall spot (any rotation) whose centre is nearest to (<paramref name="gx"/>, <paramref name="gy"/>)
        /// in the room's 0.5 m grid: wall items slide along the walls while the player drags them. False if none is free.
        /// </summary>
        public bool NearestWallSpot(Room room, EquipmentDefinition def, float gx, float gy, int ignoreId, out int x, out int y, out int rotation,
                                    bool freeOnly = true)
        {
            x = y = rotation = 0;
            if (room == null || def == null) return false;
            float best = float.MaxValue;
            var f = room.Furniture;
            for (int rot = 0; rot < 4; rot++)
            {
                var fp = def.FootprintFor(rot);
                for (int yy = 0; yy + fp.y <= f.Depth; yy++)
                    for (int xx = 0; xx + fp.x <= f.Width; xx++)
                    {
                        float dx = xx + fp.x / 2f - gx, dy = yy + fp.y / 2f - gy, d = dx * dx + dy * dy;
                        if (d >= best) continue;
                        // KI-087: freeOnly = false: any stretch of wall, taken or not (a full room still shows it on a wall).
                        if (freeOnly ? CheckItem(room, def, xx, yy, rot, ignoreId) != PlacementError.None : !AgainstWall(room, def, xx, yy, rot)) continue;
                        best = d; x = xx; y = yy; rotation = rot;
                    }
            }
            return best < float.MaxValue;
        }

        /// <summary>Would this item stand in the 1 m inside one of the room's doors (and so block it)?</summary>
        public bool CoversDoor(Room room, EquipmentDefinition def, int x, int y, int rotation)
        {
            if (room == null || def == null || def.onWall || def.roomRole == RoomRole.DoorMat) return false;
            var rect = def.RectAt(x, y, rotation);
            foreach (var z in ClearZones(room)) if (rect.Overlaps(z)) return true;
            return false;
        }

        /// <summary>
        /// KI-087: why a room item can't go at this spot, naming what is in the way, and for a wall item whether the room has
        /// any free wall left at all. Null if it can.
        /// </summary>
        public string WhyNot(Room room, EquipmentDefinition def, int x, int y, int rotation, int ignoreId = 0)
        {
            var e = CheckItem(room, def, x, y, rotation, ignoreId);
            if (e == PlacementError.None) return null;
            string why = DescribeItem(e);
            if (e == PlacementError.Overlaps || e == PlacementError.TooTallForWall)
            {
                var b = room.Furniture.Blocker(def, x, y, rotation, ignoreId);
                if (b != null)
                {
                    string other = Lower(b.Definition.displayName);
                    why = e == PlacementError.Overlaps ? $"In the way: the {other}"
                        : def.onWall ? $"The {other} below is too tall for it" : $"Too tall to go under the {other}";
                }
            }
            if (def.onWall && e != PlacementError.UnknownItem && !NearestWallSpot(room, def, 0f, 0f, ignoreId, out _, out _, out _))
                why += $" · No free wall left in this room: move or sell something on its walls";
            return why;
        }

        /// <summary>"Notice board" → "notice board"; "TV" stays "TV".</summary>
        static string Lower(string name) =>
            string.IsNullOrEmpty(name) || name.Length > 1 && char.IsUpper(name[1]) ? name : char.ToLowerInvariant(name[0]) + name.Substring(1);

        public static string DescribeItem(PlacementError e)
        {
            switch (e)
            {
                case PlacementError.None: return null;
                case PlacementError.OutOfBounds: return "Doesn't fit inside the room";
                case PlacementError.Blocked: return "Keep 1 m free inside the doors";
                case PlacementError.Overlaps: return "Overlaps other furniture";
                case PlacementError.NotOnWall: return "Hangs on a wall: put its back against a wall without a door or window";
                case PlacementError.TooTallForWall: return "Too tall: only low furniture fits under a wall item";
                case PlacementError.NoStaffWay: return HallLayout.StaffWayText;
                default: return "Can't go there";
            }
        }

        // ---------------------------------------------------------------- Status (doors → rooms that work)

        /// <summary>Whether a room works and what it is missing (cached until the next change).</summary>
        public RoomStatus Status(Room room)
        {
            int stamp = HallStamp?.Invoke() ?? 0;
            if (_statusVersion != Version || _statusStamp != stamp || _status == null) { _statusStamp = stamp; ComputeStatus(); }
            return room != null && _status.TryGetValue(room.Id, out var s) ? s : new RoomStatus();
        }

        /// <summary>The working reception people enter by (null: none yet).</summary>
        public Room Entrance
        {
            get
            {
                foreach (var r in _rooms) if (r.Purpose == RoomType.Reception && Status(r).Works) return r;
                return null;
            }
        }

        public const string NoHallDoorProblem = "No hall door: put one in the hall's wall from a room";
        public const string NoEntranceProblem = "No entrance: name a room Reception, give it a reception desk and a street door, and join it to the hall with doors";

        /// <summary>What the whole plot is missing (no entrance…).</summary>
        public List<string> ClubProblems()
        {
            var list = new List<string>();
            if (Plot.inHall) return list;
            if (HallDoorCount == 0) list.Add(NoHallDoorProblem);
            if (Entrance == null) list.Add(NoEntranceProblem);
            return list;
        }

        void ComputeStatus()
        {
            _status = new Dictionary<int, RoomStatus>();
            _statusVersion = Version;
            var reached = new HashSet<int>();
            var queue = new Queue<Room>();
            foreach (var start in HallDoorRooms()) if (reached.Add(start.Id)) queue.Enqueue(start);
            while (queue.Count > 0)
            {
                var a = queue.Dequeue();
                foreach (var o in _openings)
                {
                    if (!o.IsDoor || IsBlocked(o)) continue;
                    RoomsOf(o, out var x, out var y);
                    if (x == null || y == null) continue;
                    var other = x == a ? y : y == a ? x : null;
                    if (other != null && reached.Add(other.Id)) queue.Enqueue(other);
                }
            }
            foreach (var r in _rooms)
            {
                var s = new RoomStatus { Reached = reached.Contains(r.Id) || (ReachedAcrossPlots?.Invoke(r) ?? false) }; // KI-121
                bool blocked = false;
                string blocker = null; // KI-120: name what is in the way
                int keepFree = 1; // KI-226: a hall door of a plot needs 2 m on the hall floor
                foreach (var o in _openings)
                {
                    if (!o.IsDoor) continue;
                    RoomsOf(o, out var a, out var b);
                    if (a != r && b != r) continue;
                    s.HasDoor = true;
                    if (IsBlocked(o)) { blocked = true; if (blocker == null) { blocker = BlockerOf(o); keepFree = KeepFreeOf(o); } continue; }
                    if (a == r && LeadsOutside(o)) s.StreetDoor = true;
                }
                if (!s.Reached && blocker == null && NextDoorBlockerInto?.Invoke(r) is string into) { blocked = true; blocker = into; } // KI-133
                if (!s.Reached) s.Blocker = blocker;
                var def = Settings.Find(r.Purpose);
                if (!r.IsBuilt) s.Problems.Add($"Under construction: {r.DaysLeft} day{(r.DaysLeft == 1 ? "" : "s")} left");
                if (!s.Reached) s.Problems.Add(blocked ? (blocker != null ? $"No way in: its door is blocked by {blocker} (keep {keepFree} m free in front of it)"
                                                                   : "No way in: a door is blocked (furniture inside it, or something in front of it in the hall)")
                                             : Plot.inHall ? "No way in: give it a door onto the hall floor, or a door to a room that has one"
                                                           : "No way in: give it a door in the hall's wall, or a door to a room that leads to the hall");
                if (!r.HasPurpose && !r.HasTable) s.Problems.Add("No name plate yet: say what it is for"); // BUILD-010: tables make it a training room
                else if (def != null && def.requiredRole != RoomRole.None && !r.Has(def.requiredRole))
                    s.Problems.Add($"Needs {RoleName(def.requiredRole, true)}{(def.requiredRole == RoomRole.StaffChair ? " or a staff table" : "")}"); // STAFF-004
                if (r.Purpose == RoomType.Reception && !s.StreetDoor) s.Problems.Add("Needs a door to the street on an outside wall");
                if (r.Purpose == RoomType.TournamentHall) TournamentProblems(r, s.Problems); // ROOM-001 step 6
                if (r.Purpose == RoomType.TournamentHall && s.Reached) TournamentWalkNotes(r, s); // KI-098
                s.Works = s.Problems.Count == 0;
                if (r.Purpose == RoomType.Cafe)
                {
                    int lost = BlockedCafeSeats(r);
                    if (lost > 0)
                        s.Note($"{lost} café seat{(lost == 1 ? " is" : "s are")} unusable: leave 1 m of free floor beside each side of a table (walls and furniture block it)", KeepFreeZones(r).Find(z => z.Blocked && z.What == "café seat")?.Owner ?? 0);
                }
                ItemNotes(r, s); // ROOM-007
                UseNotes(r, s); // KEEP-002
                _status[r.Id] = s;
            }
        }

        /// <summary>
        /// BUILD-010: rooms whose tables members train at (as on the hall floor): built, reached through doors, and not a
        /// tournament hall (its table is the match table).
        /// </summary>
        public IEnumerable<Room> TrainingRooms()
        {
            foreach (var r in _rooms)
                if (r.IsBuilt && r.Purpose != RoomType.TournamentHall && r.HasTable && Status(r).Reached) yield return r;
        }

        /// <summary>ROOM-001 step 6: a tournament hall also needs its court barriers and a spectator stand.</summary>
        void TournamentProblems(Room r, List<string> problems)
        {
            int barriers = 0;
            foreach (var i in r.Furniture.Items) if (i.Definition.roomRole == RoomRole.CourtBarrier) barriers++;
            int need = Math.Max(0, Settings.tournamentMinBarriers);
            if (barriers < need) problems.Add($"Needs {need - barriers} more court barrier{(need - barriers == 1 ? "" : "s")} round the court ({barriers} of {need})");
            if (!r.Has(RoomRole.SpectatorStand)) problems.Add("Needs a spectator stand");
        }

        /// <summary>
        /// KI-098: on a match day nobody shows up where they can't walk to from the door: spectators need the front of a
        /// stand, players the match table. Barriers leave a way through at a gap of ½ m or more.
        /// </summary>
        void TournamentWalkNotes(Room r, RoomStatus s)
        {
            var zones = ClearZones(r);
            if (zones.Count == 0) return;
            RoomWalk walk = null;
            bool anyStand = false, standOk = false, anyTable = false, tableOk = false;
            PlacedItem stand = null, table = null;
            foreach (var i in r.Furniture.Items)
            {
                var role = i.Definition.roomRole;
                if (role != RoomRole.SpectatorStand && role != RoomRole.CompetitionTable) continue;
                if (walk == null) walk = new RoomWalk(r, zones);
                if (role == RoomRole.SpectatorStand) { anyStand = true; stand = i; standOk |= walk.ReachesFront(i, WalkUpReach); }
                else { anyTable = true; table = i; tableOk |= walk.ReachesAround(i, WalkUpReach); }
            }
            if (anyStand && !standOk) s.Note(StandUnreachableNote, stand);
            if (anyTable && !tableOk) s.Note(TableUnreachableNote, table);
        }

        /// <summary>KI-098: how far in front of a stand (or round the match table) people stand to use it, metres.</summary>
        const float WalkUpReach = 0.8f;
        public const string StandUnreachableNote = "Spectators can't walk to the stand: leave a gap of at least ½ m in the barriers and a walkway to the front of the stand (match days aren't shown)";
        public const string TableUnreachableNote = "Players can't walk to the match table: leave a gap of at least ½ m in the court barriers (match days aren't shown)";

        /// <summary>ROOM-007: a note for each kind of club item standing in a room where it does nothing.</summary>
        void ItemNotes(Room r, RoomStatus s)
        {
            List<RoomRole> seen = null;
            foreach (var i in r.Furniture.Items)
            {
                var role = i.Definition.roomRole;
                if (i.Definition.isTable || i.Definition.waitingPlaces > 0) continue; // BUILD-010: tables train, seats seat, anywhere
                if (!RoomSettings.ItemWorks(role, out var purposes, out bool hallFloor)) continue;
                if (!r.InUse || r.HasPurpose && RoomSettings.ItemWorksIn(role, r.Purpose)) continue;
                if (!r.HasPurpose && i.Definition.category == EquipmentCategory.Separator) continue; // they enclose its courts // unnamed: the plate problem says it
                // STAFF-003: the staff room's sofa / TV are for the staff; staff use a computer in their own rooms.
                if (r.Purpose == RoomType.StaffRoom || (role == RoomRole.Computer && RoomSettings.StaffOnlySeat(r.Purpose))) continue;
                if (seen == null) seen = new List<RoomRole>();
                if (seen.Contains(role)) continue;
                seen.Add(role);
                s.Note($"{RoleName(role)} does nothing here: it works {WhereItWorks(purposes, hallFloor)}", i);
            }
            // KI-122: staff need somewhere to stand at their desk / counter / bed.
            List<RoomRole> cramped = null;
            foreach (var i in r.Furniture.Items)
            {
                var role = i.Definition.roomRole;
                if (!NeedsStaffSpace(role) || !r.HasPurpose || !RoomSettings.ItemWorksIn(role, r.Purpose)) continue;
                bool roomToWork = HasAisle(i.Definition) ? AisleOpen(r, i.Rect, i.Rotation, i.Id) : StaffSide(r, i) >= 0;
                if (roomToWork || (cramped != null && cramped.Contains(role))) continue;
                if (cramped == null) cramped = new List<RoomRole>();
                cramped.Add(role);
                s.Note(HasAisle(i.Definition) ? HallLayout.StaffWayText
                    : $"A {RoleName(role).ToLowerInvariant()} has no room for the staff: keep 0.5 m of floor free behind or in front of it", i);
            }
            // KI-124 (STAFF-005): a seat walked up to from its front or a side, boxed in on all three: nobody can use it.
            List<RoomRole> boxed = null;
            foreach (var i in r.Furniture.Items)
            {
                var role = i.Definition.roomRole;
                if (!SatAtFromFrontOrSide(role, r) || Reachable(r, i) || (boxed != null && boxed.Contains(role))) continue;
                if (boxed == null) boxed = new List<RoomRole>();
                boxed.Add(role);
                s.Note($"A {RoleName(role).ToLowerInvariant()} can't be reached: keep 0.5 m of floor free in front of it or beside it", i);
            }
        }

        /// <summary>"in a café or a reception, or on the hall floor"…</summary>
        public string WhereItWorks(RoomType[] purposes, bool hallFloor)
        {
            if (purposes == null) return "in any room with a purpose (gym, café…)" + (hallFloor ? ", or on the hall floor" : "");
            var names = new List<string>();
            foreach (var p in purposes)
            {
                string n = (Settings.Find(p)?.displayName ?? p.ToString()).ToLowerInvariant();
                names.Add(("aeiou".IndexOf(n[0]) >= 0 ? "an " : "a ") + n);
            }
            string rooms = names.Count == 0 ? "" : "in " + string.Join(" or ", names);
            if (!hallFloor) return rooms;
            return rooms.Length == 0 ? "on the hall floor only" : rooms + ", or on the hall floor";
        }

        /// <summary>Free floor a café seat needs beside its table, in furniture cells (0.5 m).</summary>
        public const int SeatDepth = 2;

        /// <summary>
        /// KI-081: café seats nobody can sit on. A café table seats one person on each side (the view puts a chair
        /// there); a side loses its seat unless the strip next to the table, <see cref="SeatDepth"/> cells (1 m) deep, is
        /// inside the room and free of other furniture. 1 m, not the chair's half metre: the person walks up to a
        /// point 0.35 m past the table's edge and needs their own 0.25 m radius clear of the wall (checked in Play Mode:
        /// a seat 0.5 m from a wall was never used, every seat with 1 m was).
        /// </summary>
        public static int BlockedCafeSeats(Room room)
        {
            const int d = SeatDepth;
            int lost = 0;
            var grid = room.Furniture;
            foreach (var item in grid.Items)
            {
                if (item.Definition.roomRole != RoomRole.CafeTable) continue;
                var t = item.Rect;
                foreach (var side in new[]
                {
                    new GridRect(t.x - d, t.y, d, t.h), new GridRect(t.XMax, t.y, d, t.h),
                    new GridRect(t.x, t.y - d, t.w, d), new GridRect(t.x, t.YMax, t.w, d),
                })
                    if (Zone(room, side, item.Id, null).Blocked) lost++; // KI-129: wall items (a TV, a board) hang above the floor: no block
            }
            return lost;
        }

        /// <summary>KEEP-001: a patch of floor a room's rules want kept free, in the room's 0.5 m grid.</summary>
        public sealed class KeepFreeZone
        {
            public GridRect Cells;
            /// <summary>Blocked: furniture, a wall or the room's edge is in it (the rule fails).</summary>
            public bool Blocked;
            /// <summary>What needs it ("door", "café counter way in", "staff place", "café seat", "staff seat").</summary>
            public string What;
            /// <summary>WARN-001: the furniture the floor is for (0: a door).</summary>
            public int Owner;
            /// <summary>Ids of the room's furniture standing in it.</summary>
            public readonly List<int> Blockers = new List<int>();
        }

        /// <summary>
        /// KEEP-001: every keep-free patch of the room, from the same rules as its notes: the 1 m inside each door, the ways
        /// into a café counter's staff aisle (both ends red when neither is free), where staff stand at a desk / bed (KI-122),
        /// each side of a café table (KI-081) and the front / sides of a staff seat (KI-124). Free patches come back too, so
        /// the view can show what is fine; a patch whose rule is met another way (the other end of an open aisle) is left out.
        /// </summary>
        public List<KeepFreeZone> KeepFreeZones(Room room) => KeepFreeZones(room, null, 0, 0, 0);

        /// <summary>KEEP-001: the patches as if <paramref name="def"/> also stood at (x, y) turned <paramref name="rotation"/> (ready-made rooms try spots).</summary>
        public List<KeepFreeZone> KeepFreeZones(Room room, EquipmentDefinition def, int x, int y, int rotation)
        {
            var list = new List<KeepFreeZone>();
            if (room == null) return list;
            var items = new List<(int id, EquipmentDefinition def, GridRect rect, int rot)>();
            foreach (var it in room.Furniture.Items) items.Add((it.Id, it.Definition, it.Rect, it.Rotation));
            if (def != null) items.Add((-1, def, def.RectAt(x, y, rotation), rotation));
            foreach (var z in ClearZones(room)) list.Add(Zone(room, items, z, 0, "door"));
            if (!room.HasPurpose) return list;
            foreach (var (id, d, r, rotation0) in items)
            {
                var role = d.roomRole;
                int rot = ((rotation0 % 4) + 4) % 4;
                if ((role == RoomRole.CafeCounter && room.Purpose == RoomType.Cafe || role == RoomRole.ReceptionDesk && room.Purpose == RoomType.Reception) && HasAisle(d))
                {
                    bool vertical = rot == 1 || rot == 3;
                    string wayIn = role == RoomRole.CafeCounter ? "café counter way in" : "reception desk way in";
                    var a = Zone(room, items, vertical ? new GridRect(r.x, r.y - 2, r.w, 2) : new GridRect(r.x - 2, r.y, 2, r.h), id, wayIn);
                    var b = Zone(room, items, vertical ? new GridRect(r.x, r.YMax, r.w, 2) : new GridRect(r.XMax, r.y, 2, r.h), id, wayIn);
                    if (!a.Blocked) list.Add(a);
                    if (!b.Blocked) list.Add(b);
                    if (a.Blocked && b.Blocked) { list.Add(a); list.Add(b); }
                }
                else if (NeedsStaffSpace(role) && RoomSettings.ItemWorksIn(role, room.Purpose))
                {
                    var back = Zone(room, items, SideStrip(r, rot, 1), id, "staff place");
                    var front = Zone(room, items, SideStrip(r, (rot + 2) % 4, 1), id, "staff place");
                    if (!back.Blocked) list.Add(back);
                    else if (!front.Blocked) list.Add(front);
                    else { list.Add(back); list.Add(front); }
                }
                else if (role == RoomRole.CafeTable && room.Purpose == RoomType.Cafe)
                {
                    for (int side = 0; side < 4; side++) list.Add(Zone(room, items, SideStrip(r, side, SeatDepth), id, "café seat"));
                }
                else if (role == RoomRole.StaffTable)
                {
                    for (int side = 0; side < 4; side++) list.Add(Zone(room, items, SideStrip(r, side, SeatDepth), id, "table seat"));
                }
                else if (!d.onWall && UseFront(role, room))
                {
                    list.Add(Zone(room, items, SideStrip(r, (rot + 2) % 4, UseDepth), id, UseName(role)));
                }
                else if (!d.onWall && UseAnySide(role, room))
                {
                    var sides = new List<KeepFreeZone>();
                    for (int k = 0; k < 4; k++)
                    {
                        if (role == RoomRole.Bench && k % 2 == 1) continue; // a bench is sat on from its long sides
                        sides.Add(Zone(room, items, SideStrip(r, (rot + 2 + k) % 4, UseDepth), id, UseName(role)));
                    }
                    bool any = false;
                    foreach (var z in sides) if (!z.Blocked) { list.Add(z); any = true; }
                    if (!any) list.AddRange(sides);
                }
                else if (SatAtFromFrontOrSide(role, room))
                {
                    var sides = new[] { Zone(room, items, SideStrip(r, (rot + 2) % 4, 1), id, "staff seat"),
                                        Zone(room, items, SideStrip(r, (rot + 1) % 4, 1), id, "staff seat"),
                                        Zone(room, items, SideStrip(r, (rot + 3) % 4, 1), id, "staff seat") };
                    bool any = false;
                    foreach (var z in sides) if (!z.Blocked) { list.Add(z); any = true; }
                    if (!any) list.AddRange(sides);
                }
            }
            return list;
        }

        /// <summary>KEEP-002: a note per kind of item that can't be used (its front, or every side, blocked).</summary>
        void UseNotes(Room r, RoomStatus s)
        {
            List<string> seen = null;
            foreach (var z in KeepFreeZones(r))
            {
                if (!z.Blocked || !z.What.EndsWith(" front") && z.What != "table seat") continue;
                if (seen == null) seen = new List<string>();
                if (seen.Contains(z.What)) continue;
                seen.Add(z.What);
                s.Note(z.What == "table seat" ? "A staff table seat can't be used: keep 1 m of floor free beside each side"
                    : $"{OneOf(z.What.Substring(0, z.What.Length - 6))} can't be used: keep 1 m of floor free {(z.What.StartsWith("gym") || z.What.StartsWith("bench") ? "beside it" : "in front of it")}", z.Owner);
            }
        }

        /// <summary>"A water cooler", "Some lockers".</summary>
        static string OneOf(string name) => (name.EndsWith("s") ? "Some " : "aeiou".IndexOf(name[0]) >= 0 ? "An " : "A ") + name;

        /// <summary>KEEP-001: how many keep-free patches are blocked (with <paramref name="def"/> placed too, if given).</summary>
        public int BlockedZoneCount(Room room, EquipmentDefinition def = null, int x = 0, int y = 0, int rotation = 0)
        {
            int n = 0;
            foreach (var z in KeepFreeZones(room, def, x, y, rotation)) if (z.Blocked) n++;
            return n;
        }

        /// <summary>KEEP-002: the floor people stand on to use an item: 1 m (2 cells).</summary>
        public const int UseDepth = 2;

        /// <summary>KEEP-002: items used from their front (a locker door, a shower's entrance, a desk's chair side, a machine's buttons).</summary>
        static bool UseFront(RoomRole role, Room room)
        {
            if (!room.HasPurpose) return false;
            switch (role)
            {
                case RoomRole.Locker: case RoomRole.Shower: case RoomRole.CoatRail: case RoomRole.StorageShelf:
                case RoomRole.VendingMachine: case RoomRole.WaterCooler: case RoomRole.ProShop: case RoomRole.TrophyCabinet:
                case RoomRole.LoungeSeat: case RoomRole.WaitingChairs: case RoomRole.SpectatorStand: case RoomRole.TeamBench:
                case RoomRole.VipSeat: case RoomRole.SpaPool: case RoomRole.AcademyDesk:
                case RoomRole.RentalRack: case RoomRole.FanShop: case RoomRole.SmoothieBar: case RoomRole.IceBath: case RoomRole.ReactionWall: // SHOP-001
                    return RoomSettings.ItemWorksIn(role, room.Purpose) || room.Purpose == RoomType.TournamentHall;
                case RoomRole.OfficeDesk: case RoomRole.Computer: case RoomRole.WorkDesk:
                    return room.Purpose == RoomType.Office;
                default: return false;
            }
        }

        /// <summary>KEEP-002: items walked up to from any free side (gym machines, a bench's long sides, a treatment bed's patient).</summary>
        static bool UseAnySide(RoomRole role, Room room) =>
            room.HasPurpose && (role == RoomRole.GymMachine || role == RoomRole.Bench) && RoomSettings.ItemWorksIn(role, room.Purpose);

        static string UseName(RoomRole role) => RoleName(role).ToLowerInvariant() + " front";

        /// <summary>The strip <paramref name="depth"/> cells deep along one edge of <paramref name="r"/>: 0 south, 1 west, 2 north, 3 east.</summary>
        static GridRect SideStrip(GridRect r, int side, int depth) =>
            side == 0 ? new GridRect(r.x, r.y - depth, r.w, depth) : side == 2 ? new GridRect(r.x, r.YMax, r.w, depth)
            : side == 1 ? new GridRect(r.x - depth, r.y, depth, r.h) : new GridRect(r.XMax, r.y, depth, r.h);

        /// <summary>KEEP-001: one patch: blocked by a cell outside the room or by standing furniture (other than <paramref name="selfId"/>).</summary>
        static KeepFreeZone Zone(Room room, GridRect strip, int selfId, string what)
        {
            var items = new List<(int, EquipmentDefinition, GridRect, int)>();
            foreach (var it in room.Furniture.Items) items.Add((it.Id, it.Definition, it.Rect, it.Rotation));
            return Zone(room, items, strip, selfId, what);
        }

        /// <summary>KEEP-001: one patch: blocked by a cell outside the room or by standing furniture (other than <paramref name="selfId"/>).</summary>
        static KeepFreeZone Zone(Room room, List<(int id, EquipmentDefinition def, GridRect rect, int rot)> items, GridRect strip, int selfId, string what)
        {
            var z = new KeepFreeZone { Cells = strip, What = what, Owner = selfId };
            var g = room.Rect;
            for (int y = strip.y; y < strip.YMax && !z.Blocked; y++)
                for (int x = strip.x; x < strip.XMax; x++)
                    if (!room.Contains(g.x + FloorHalf(x), g.y + FloorHalf(y))) { z.Blocked = true; break; }
            foreach (var (id, def, rect, _) in items)
            {
                if (id == selfId || def.onWall || def.roomRole == RoomRole.DoorMat) continue;
                if (rect.Overlaps(strip)) { z.Blocked = true; if (id > 0) z.Blockers.Add(id); }
            }
            return z;
        }

        public static string RoleName(RoomRole role, bool withArticle = false)
        {
            switch (role)
            {
                case RoomRole.Locker: return withArticle ? "lockers" : "Lockers";
                case RoomRole.Bench: return withArticle ? "a bench" : "Bench";
                case RoomRole.CoatRail: return withArticle ? "a coat rail" : "Coat rail";
                case RoomRole.ReceptionDesk: return withArticle ? "a reception desk" : "Reception desk";
                case RoomRole.WaitingChairs: return withArticle ? "waiting chairs" : "Waiting chairs";
                case RoomRole.TrophyCabinet: return withArticle ? "a trophy cabinet" : "Trophy cabinet";
                case RoomRole.NoticeBoard: return withArticle ? "a notice board" : "Notice board";
                case RoomRole.Plant: return withArticle ? "a plant" : "Plant";
                case RoomRole.DoorMat: return withArticle ? "a door mat" : "Door mat";
                case RoomRole.CafeCounter: return withArticle ? "a café counter" : "Café counter";
                case RoomRole.CafeTable: return withArticle ? "café tables" : "Café table";
                case RoomRole.GymMachine: return withArticle ? "a gym machine" : "Gym machine";
                case RoomRole.TreatmentBed: return withArticle ? "a treatment bed" : "Treatment bed";
                case RoomRole.OfficeDesk: return withArticle ? "an office desk" : "Office desk";
                case RoomRole.StorageShelf: return withArticle ? "a storage shelf" : "Storage shelf";
                case RoomRole.Shower: return withArticle ? "shower stalls" : "Shower stall";
                case RoomRole.VendingMachine: return withArticle ? "a vending machine" : "Vending machine";
                case RoomRole.LoungeSeat: return withArticle ? "a lounge sofa" : "Lounge sofa";
                case RoomRole.TvScreen: return withArticle ? "a TV" : "TV";
                case RoomRole.Computer: return withArticle ? "a computer" : "Computer";
                case RoomRole.InfoScreen: return withArticle ? "an info screen" : "Info screen";
                case RoomRole.ProShop: return withArticle ? "a pro-shop rack" : "Pro-shop rack";
                case RoomRole.WaterCooler: return withArticle ? "a water cooler" : "Water cooler";
                case RoomRole.Scoreboard: return withArticle ? "a scoreboard" : "Scoreboard";
                case RoomRole.UmpireChair: return withArticle ? "an umpire chair" : "Umpire chair";
                case RoomRole.SpectatorStand: return withArticle ? "a spectator stand" : "Spectator stand";
                case RoomRole.CourtBarrier: return withArticle ? "court barriers" : "Court barrier";
                case RoomRole.ScorerTable: return withArticle ? "a scorer's table" : "Scorer's table";
                case RoomRole.TeamBench: return withArticle ? "a team bench" : "Team bench";
                case RoomRole.WinnersPodium: return withArticle ? "a winners' podium" : "Winners' podium";
                case RoomRole.CompetitionTable: return withArticle ? "a competition table" : "Competition table";
                case RoomRole.StaffChair: return withArticle ? "a staff chair" : "Staff chair";
                case RoomRole.WorkDesk: return withArticle ? "an office table" : "Office table";
                case RoomRole.Kitchenette: return withArticle ? "a staff kitchen" : "Staff kitchen";
                case RoomRole.StaffTable: return withArticle ? "a staff table" : "Staff table";
                case RoomRole.VipSeat: return withArticle ? "VIP seats" : "VIP seat";
                case RoomRole.CrownDecor: return withArticle ? "a decoration" : "Decoration";
                case RoomRole.SpaPool: return withArticle ? "a hot tub or sauna" : "Hot tub or sauna";
                case RoomRole.StudioDesk: return withArticle ? "a studio desk" : "Studio desk";
                case RoomRole.StudioCamera: return withArticle ? "a TV camera" : "TV camera";
                case RoomRole.LedWall: return withArticle ? "an LED wall" : "LED wall";
                case RoomRole.RobotDock: return withArticle ? "a robot dock" : "Robot dock";
                case RoomRole.AcademyDesk: return withArticle ? "an academy desk" : "Academy desk";
                case RoomRole.RentalRack: return withArticle ? "a racket rental rack" : "Racket rental rack";
                case RoomRole.MassageChair: return withArticle ? "a massage chair" : "Massage chair";
                case RoomRole.SpeedDisplay: return withArticle ? "a ball speed display" : "Ball speed display";
                case RoomRole.ChampionsWall: return withArticle ? "a champions wall" : "Champions wall";
                case RoomRole.FanShop: return withArticle ? "a fan shop" : "Fan shop";
                case RoomRole.SmoothieBar: return withArticle ? "a smoothie bar" : "Smoothie bar";
                case RoomRole.IceBath: return withArticle ? "an ice bath" : "Ice bath";
                case RoomRole.ReactionWall: return withArticle ? "a reaction light wall" : "Reaction light wall";
                case RoomRole.PressWall: return withArticle ? "a press wall" : "Press wall";
                default: return role.ToString();
            }
        }

        // ---------------------------------------------------------------- Geometry

        /// <summary>
        /// Length of wall two rooms share (0 if they don't touch). <paramref name="side"/> is the side of
        /// <paramref name="a"/> it lies on; [from, to) the cells along that side.
        /// </summary>
        public static int SharedRun(GridRect a, GridRect b, out PlotSide side, out int from, out int to)
        {
            side = PlotSide.West; from = to = 0;
            if (a.XMax == b.x || b.XMax == a.x)
            {
                side = a.XMax == b.x ? PlotSide.East : PlotSide.West;
                from = Math.Max(a.y, b.y); to = Math.Min(a.YMax, b.YMax);
            }
            else if (a.YMax == b.y || b.YMax == a.y)
            {
                side = a.YMax == b.y ? PlotSide.North : PlotSide.South;
                from = Math.Max(a.x, b.x); to = Math.Min(a.XMax, b.XMax);
            }
            return Math.Max(0, to - from);
        }

        /// <summary>Is the cell outside the plot or free (no room in <paramref name="rects"/>), and not the hall?</summary>
        static bool Outside(RoomPlot p, List<GridRect> rects, int x, int y)
        {
            if (p.IsHallCell(x, y)) return false;
            if (x < 0 || x >= p.width || y < 0 || y >= p.depth) return true;
            foreach (var r in rects) if (x >= r.x && x < r.XMax && y >= r.y && y < r.YMax) return false;
            return true;
        }

        static readonly PlotSide[] SideOrder = { PlotSide.West, PlotSide.South, PlotSide.North, PlotSide.East };

        /// <summary>The longest run of outside wall on the preferred side (else the others): [from, from + length) along it.</summary>
        static bool FindOutsideRun(RoomPlot p, List<GridRect> rects, GridRect r, PlotSide prefer, out PlotSide side, out int from, out int length)
        {
            side = prefer; from = length = 0;
            for (int k = -1; k < SideOrder.Length; k++)
            {
                var s = k < 0 ? prefer : SideOrder[k];
                if (k >= 0 && s == prefer) continue;
                bool vertical = s == PlotSide.West || s == PlotSide.East;
                int a = vertical ? r.y : r.x, b = vertical ? r.YMax : r.XMax;
                int bestFrom = 0, bestLen = 0, runFrom = a, len = 0;
                for (int c = a; c < b; c++)
                {
                    int x = s == PlotSide.West ? r.x - 1 : s == PlotSide.East ? r.XMax : c;
                    int y = s == PlotSide.South ? r.y - 1 : s == PlotSide.North ? r.YMax : c;
                    if (Outside(p, rects, x, y)) { if (len == 0) runFrom = c; len++; if (len > bestLen) { bestLen = len; bestFrom = runFrom; } }
                    else len = 0;
                }
                if (bestLen >= MinDoorRun) { side = s; from = bestFrom; length = bestLen; return true; }
            }
            return false;
        }

        List<GridRect> Rects()
        {
            var list = new List<GridRect>(_rooms.Count);
            foreach (var r in _rooms) list.Add(r.Rect);
            return list;
        }

        /// <summary>Line of a room side: vertical line x for West / East, horizontal line y for South / North.</summary>
        static void LineOf(GridRect g, PlotSide side, out int x, out int y, out bool vertical)
        {
            vertical = side == PlotSide.West || side == PlotSide.East;
            x = side == PlotSide.West ? g.x : side == PlotSide.East ? g.XMax : 0;
            y = side == PlotSide.South ? g.y : side == PlotSide.North ? g.YMax : 0;
        }

        /// <summary>Side of a room an opening line lies on (which of its walls).</summary>
        public static PlotSide SideOf(Room room, RoomOpening o) =>
            o.Vertical ? (room.Contains(o.X, o.Y) ? PlotSide.West : PlotSide.East) : (room.Contains(o.X, o.Y) ? PlotSide.South : PlotSide.North);

        /// <summary>
        /// Every door for the 3D view: the hall door, then the placed doors and street doors (positions in plot cells
        /// along the side of <see cref="RoomDoor.roomId"/>).
        /// </summary>
        public List<RoomDoor> Doors() => OpeningsForView(true);

        /// <summary>Every window for the 3D view.</summary>
        public List<RoomDoor> Windows() => OpeningsForView(false);

        List<RoomDoor> OpeningsForView(bool doors)
        {
            var list = new List<RoomDoor>();
            foreach (var o in _openings)
            {
                if (o.IsDoor != doors) continue;
                RoomsOf(o, out var a, out var b);
                if (a == null) continue;
                list.Add(new RoomDoor
                {
                    roomId = a.Id, otherId = b != null ? b.Id : LeadsToHall(o) ? -2 : -1, side = SideOf(a, o),
                    at = (o.Vertical ? o.Y : o.X) + o.Length / 2f, line = o.Vertical ? o.X : o.Y, length = o.Length, kind = o.Kind, openingId = o.Id,
                });
            }
            return list;
        }

        // ---------------------------------------------------------------- Starter rooms / migration

        /// <summary>The doors the game used to place by itself (ROOM-001): the hall door, one per neighbouring pair, one
        /// street door on the reception.</summary>
        void AddAutoDoors()
        {
            AddOldHallDoor();
            for (int i = 0; i < _rooms.Count; i++)
                for (int j = i + 1; j < _rooms.Count; j++)
                {
                    if (SharedRun(_rooms[i].Rect, _rooms[j].Rect, out var side, out int from, out int to) < MinDoorRun) continue;
                    LineOf(_rooms[i].Rect, side, out int x, out int y, out bool vertical);
                    int at = (from + to - 1) / 2;
                    if (vertical) y = at; else x = at;
                    if (CheckOpening(OpeningKind.Door, x, y, vertical, out _, out _) == OpeningError.None)
                        _openings.Add(new RoomOpening(NextOpeningId++, OpeningKind.Door, x, y, vertical, 1, Settings.OpeningPrice(OpeningKind.Door)));
                }
            foreach (var r in _rooms)
            {
                if (r.Purpose != RoomType.Reception) continue;
                if (!FindOutsideRun(Plot, Rects(), r.Rect, Plot.streetSide, out var side, out int from, out int length)) continue;
                LineOf(r.Rect, side, out int x, out int y, out bool vertical);
                int at = from + (length - 2) / 2;
                if (vertical) y = at; else x = at;
                if (CheckOpening(OpeningKind.StreetDoor, x, y, vertical, out _, out _) == OpeningError.None)
                    _openings.Add(new RoomOpening(NextOpeningId++, OpeningKind.StreetDoor, x, y, vertical, 2, Settings.OpeningPrice(OpeningKind.StreetDoor)));
                break;
            }
        }

        /// <summary>ROOM-003: the hall door that used to be fixed becomes a placed one (if a room is in front of it).</summary>
        void AddOldHallDoor()
        {
            if (Plot.inHall || Plot.side != PlotSide.West) return; // older saves only had the west plot
            int y = Plot.doorY0;
            if (CheckOpening(OpeningKind.HallDoor, Plot.width, y, true, out _, out _) == OpeningError.Taken) return;
            Room room = null;
            for (int i = 0; i < LengthOf(OpeningKind.HallDoor); i++)
            {
                var r = RoomAt(Plot.width - 1, y + i);
                if (r == null || room != null && r != room) return;
                room = r;
            }
            if (room == null || !Plot.HallAt(y) || !Plot.HallAt(y + 1)) return;
            _openings.Add(new RoomOpening(NextOpeningId++, OpeningKind.HallDoor, Plot.width, y, true, LengthOf(OpeningKind.HallDoor), Settings.OpeningPrice(OpeningKind.HallDoor)));
        }

        /// <summary>
        /// Furnishes a room for its purpose the way the old annex was (starter rooms, migrated saves): door mat, reception
        /// desk, waiting chairs, trophy cabinet, notice board and plant; changing benches, lockers and a coat rail.
        /// </summary>
        internal void AutoFurnish(Room room)
        {
            int area = room.Area;
            switch (room.Purpose)
            {
                case RoomType.Reception:
                    AutoDoorMat(room);
                    AutoPlace(room, RoomRole.ReceptionDesk, 1, 2);
                    AutoPlace(room, RoomRole.WaitingChairs, Math.Max(1, Math.Min(3, area / 16)), 2);
                    if (area >= 20) AutoPlace(room, RoomRole.TrophyCabinet, 1, 2);
                    AutoPlace(room, RoomRole.NoticeBoard, 1, 0);
                    AutoPlace(room, RoomRole.Plant, area >= 30 ? 2 : 1, 0);
                    break;
                case RoomType.Changing:
                    AutoPlaceMiddle(room, RoomRole.Bench);
                    AutoPlace(room, RoomRole.Locker, Math.Max(1, area / 6), 2);
                    AutoPlace(room, RoomRole.CoatRail, 1, 2);
                    break;
                case RoomType.Corridor:
                    if (area >= 12) AutoPlace(room, RoomRole.Plant, 1, 0);
                    break;
            }
        }

        /// <summary>Rotation that makes an item against <paramref name="wall"/> face into the room (prefabs face +Z).</summary>
        public static int FacingAwayFrom(PlotSide wall) =>
            wall == PlotSide.South ? 0 : wall == PlotSide.West ? 1 : wall == PlotSide.North ? 2 : 3;

        void AutoDoorMat(Room room)
        {
            var def = Settings.FirstItem(RoomRole.DoorMat);
            if (def == null) return;
            foreach (var o in _openings)
            {
                if (o.Kind != OpeningKind.StreetDoor) continue;
                RoomsOf(o, out var a, out _);
                if (a != room) continue;
                var side = SideOf(room, o);
                int rot = FacingAwayFrom(side);
                var size = def.FootprintFor(rot);
                var f = room.Furniture;
                int centre = (o.Vertical ? o.Y - room.Rect.y : o.X - room.Rect.x) * 2 + o.Length; // half-cells
                int along = centre - (o.Vertical ? size.y : size.x) / 2;
                int x = side == PlotSide.West ? 0 : side == PlotSide.East ? f.Width - size.x : along;
                int y = side == PlotSide.South ? 0 : side == PlotSide.North ? f.Depth - size.y : along;
                f.TryPlace(def, x, y, rot, out _, out _);
                return;
            }
        }

        /// <summary>Puts up to <paramref name="count"/> items of a role against the walls, <paramref name="clear"/> cells free in front.</summary>
        void AutoPlace(Room room, RoomRole role, int count, int clear)
        {
            var def = Settings.FirstItem(role);
            if (def == null) return;
            var f = room.Furniture;
            int placed = 0;
            foreach (var wall in new[] { PlotSide.North, PlotSide.West, PlotSide.South, PlotSide.East })
            {
                int rot = FacingAwayFrom(wall);
                var size = def.FootprintFor(rot);
                bool alongX = wall == PlotSide.South || wall == PlotSide.North;
                int run = alongX ? f.Width - size.x : f.Depth - size.y;
                for (int u = 0; u <= run && placed < count; u++)
                {
                    int x = alongX ? u : wall == PlotSide.West ? 0 : f.Width - size.x;
                    int y = alongX ? (wall == PlotSide.South ? 0 : f.Depth - size.y) : u;
                    if (CheckItem(room, def, x, y, rot, keepDoorsClear: true) != PlacementError.None) continue;
                    if (clear > 0)
                    {
                        var front = wall == PlotSide.South ? new GridRect(x, y + size.y, size.x, clear)
                                  : wall == PlotSide.North ? new GridRect(x, y - clear, size.x, clear)
                                  : wall == PlotSide.West ? new GridRect(x + size.x, y, clear, size.y)
                                  : new GridRect(x - clear, y, clear, size.y);
                        if (f.Check(front) != PlacementError.None) continue;
                    }
                    if (BlocksKeepFree(room, def, x, y, rot)) continue;
                    if (!f.TryPlace(def, x, y, rot, out _, out _)) continue;
                    placed++;
                    u += (alongX ? size.x : size.y) - 1;
                }
                if (placed >= count) return;
            }
        }

        /// <summary>Benches down the middle of a changing room, along its long side.</summary>
        void AutoPlaceMiddle(Room room, RoomRole role)
        {
            var def = Settings.FirstItem(role);
            if (def == null) return;
            var f = room.Furniture;
            bool longX = f.Width >= f.Depth;
            if ((longX ? f.Depth : f.Width) < 7) return; // 3.5 m: room for lockers on both sides
            int rot = longX ? 0 : 1;
            var size = def.FootprintFor(rot);
            int len = longX ? size.x : size.y, longLen = longX ? f.Width : f.Depth;
            for (int u = 2; u + len <= longLen - 2; u += len + 2)
            {
                int x = longX ? u : (f.Width - size.x) / 2;
                int y = longX ? (f.Depth - size.y) / 2 : u;
                if (CheckItem(room, def, x, y, rot, keepDoorsClear: true) == PlacementError.None && !BlocksKeepFree(room, def, x, y, rot))
                    f.TryPlace(def, x, y, rot, out _, out _);
            }
        }

        /// <summary>KI-170: a spot that would take a keep-free patch away, its own or another item's (red floor in a brand-new club).</summary>
        bool BlocksKeepFree(Room room, EquipmentDefinition def, int x, int y, int rot) =>
            BlockedZoneCount(room, def, x, y, rot) > BlockedZoneCount(room);

        // ---------------------------------------------------------------- Changes (money is handled by FacilityState)

        internal RoomOpening AddOpening(OpeningKind kind, int x, int y, bool vertical, int paid)
        {
            var o = new RoomOpening(NextOpeningId++, kind, x, y, vertical, LengthOf(kind), paid);
            _openings.Add(o);
            Bump();
            return o;
        }

        internal bool RemoveOpening(int id)
        {
            int n = _openings.RemoveAll(o => o.Id == id);
            if (n > 0) Bump();
            return n > 0;
        }

        internal void SetPurpose(Room room, RoomType purpose, string name)
        {
            room.Purpose = purpose;
            room.Name = name;
            Bump();
        }

        internal void SetFinish(Room room, int floor, int wall)
        {
            room.Floor = floor;
            room.Wall = wall;
            Bump();
        }

        internal PlacedItem PlaceItem(Room room, EquipmentDefinition def, int x, int y, int rotation, int colour)
        {
            room.Furniture.TryPlace(def, x, y, rotation, out var item, out _, colour);
            Bump();
            return item;
        }

        /// <summary>BUILD-010: a court add-on on a table in this room.</summary>
        internal bool SetAddon(Room room, int itemId, EquipmentDefinition addon)
        {
            bool ok = room.Furniture.TrySetAddon(itemId, addon);
            if (ok) Bump();
            return ok;
        }

        internal bool MoveItem(Room room, int itemId, int x, int y, int rotation)
        {
            bool ok = room.Furniture.TryMove(itemId, x, y, rotation, out _);
            if (ok) Bump();
            return ok;
        }

        internal bool RemoveItem(Room room, int itemId, out PlacedItem item)
        {
            bool ok = room.Furniture.Remove(itemId, out item);
            if (ok) Bump();
            return ok;
        }

        /// <summary>One day of construction; returns the rooms finished today.</summary>
        internal List<Room> AdvanceDay()
        {
            bool any = false;
            foreach (var w in _walls.Values) if (w.DaysLeft > 0) { w.DaysLeft--; any = true; }
            if (!any) return null;
            var done = RoomDaysFromWalls();
            Bump();
            return done;
        }

        /// <summary>Rooms under construction take as long as their slowest wall; returns those that are finished now.</summary>
        List<Room> RoomDaysFromWalls()
        {
            List<Room> done = null;
            foreach (var r in _rooms)
            {
                if (r.DaysLeft <= 0) continue;
                int days = 0;
                foreach (var (x, y, v) in BoundaryOf(r)) days = Math.Max(days, DaysOfCurrent(x, y, v));
                r.DaysLeft = days;
                if (days <= 0) (done ?? (done = new List<Room>())).Add(r);
            }
            return done;
        }

        /// <summary>KI-168: the building days left of every wall, for <see cref="KeepWallDays"/>.</summary>
        internal Dictionary<int, int> WallDays()
        {
            var days = new Dictionary<int, int>();
            foreach (var kv in _walls) days[kv.Key] = kv.Value.DaysLeft;
            return days;
        }

        /// <summary>KI-168: after an undo: walls that stood before it too are never less finished than they were.</summary>
        internal void KeepWallDays(Dictionary<int, int> before)
        {
            bool any = false;
            foreach (var kv in _walls)
                if (before.TryGetValue(kv.Key, out int days) && days < kv.Value.DaysLeft) { kv.Value.DaysLeft = days; any = true; }
            if (!any) return;
            RoomDaysFromWalls();
            Bump();
        }

        // ---------------------------------------------------------------- Save

        internal void Restore(RoomsSaveData data, List<string> warnings, string hallId)
        {
            _rooms.Clear();
            _openings.Clear();
            _walls.Clear();
            NextId = NextOpeningId = IdBase + 1;
            if (data.freeWalls) { RestoreWalls(data, warnings, hallId); GrowDesks(data); Bump(); return; }

            bool ok = data.rooms != null;
            bool designed = data.designed;
            if (ok)
                foreach (var s in data.rooms)
                {
                    if (s == null || !Enum.TryParse(s.type, out RoomType saved)) { ok = false; break; }
                    // ROOM-001 saves stored the purpose as the type: it becomes a room with that name plate.
                    var shell = saved == RoomType.Corridor ? RoomType.Corridor : RoomType.Room;
                    var purpose = designed && Enum.TryParse(s.purpose, out RoomType p) ? p : saved;
                    if (Settings.Find(purpose) == null) { ok = false; break; }
                    var r = new GridRect(s.x, s.y, s.w, s.h);
                    if (r.IsEmpty || !Plot.Contains(r)) { ok = false; break; }
                    foreach (var o in _rooms) if (o.Rect.Overlaps(r)) { ok = false; break; }
                    if (!ok) break;
                    var room = new Room(s.id, shell, r, s.daysLeft, s.paid)
                    {
                        Purpose = purpose,
                        Name = ClubNames.Clean(s.name),
                        Floor = Math.Max(0, s.floor),
                        Wall = Math.Max(0, s.wall),
                    };
                    if (designed && s.items != null) RestoreItems(room, s, warnings, hallId);
                    _rooms.Add(room);
                    NextId = Math.Max(NextId, s.id + 1);
                }
            if (Plot.inHall && !ok)
            {
                warnings?.Add($"{hallId}: saved rooms on the hall floor don't fit; they were dropped.");
                _rooms.Clear();
                NextId = IdBase + 1;
            }
            else if (!ok || _rooms.Count == 0 && !designed)
            {
                warnings?.Add($"{hallId}: saved rooms don't fit this hall's plot; starter rooms are used.");
                NextId = 1;
                AddStarterRooms();
            }
            else
            {
                NextId = Math.Max(NextId, data.nextRoomId);
                IncludedUpkeep = Math.Max(0, data.includedUpkeep);
                WallsAroundRooms(); // ROOM-003 → ROOM-004: each rectangle becomes its four walls
                if (designed)
                {
                    RestoreOpenings(data, warnings, hallId);
                    if (!data.hallDoors) AddOldHallDoor(); // ROOM-002 → ROOM-003: the fixed hall door becomes a placed one
                }
                else
                {
                    // ROOM-001 → ROOM-002: the automatic doors become placed doors, the rooms get the furniture they showed.
                    AddAutoDoors();
                    foreach (var r in _rooms) { r.Floor = StarterFloor; AutoFurnish(r); }
                }
            }
            GrowDesks(data); // STAFF-008
            Bump();
        }

        /// <summary>
        /// STAFF-004: an item whose footprint grew since the save (the café counter with its staff aisle) no longer fits where
        /// it stood: put it back nearest its old place (same rotation, then any), so a saved café keeps its counter.
        /// </summary>
        bool Nudge(Room room, PlacedItemSaveData it, EquipmentDefinition def)
        {
            for (int d = 0; d <= 6; d++) // rings of cells round the old place, nearest first
                for (int turn = 0; turn < 4; turn++)
                {
                    if (d == 0 && turn == 0) continue; // tried already
                    int rot = (it.rotation + turn) % 4;
                    for (int dy = -d; dy <= d; dy++)
                        for (int dx = -d; dx <= d; dx++)
                            if (Math.Max(Math.Abs(dx), Math.Abs(dy)) == d
                                && room.Furniture.TryRestore(it.id, def, it.x + dx, it.y + dy, rot, it.colorIndex, out _)) return true;
                }
            return false;
        }

        /// <summary>STAFF-008: an item saved before it got its staff aisle comes back in its old size first.</summary>
        internal static EquipmentDefinition SavedSize(EquipmentDefinition def, PlacedItemSaveData s) =>
            def != null && def.smaller != null && !s.aisle ? def.smaller : def;

        /// <summary>
        /// STAFF-008/009: after a load, reception desks from before the set (the desk alone, or the desk with only floor behind
        /// it) become the set: with its cabinets against the nearest free wall, else where the desk was, else nearest to it; if
        /// need be plants and waiting chairs move aside. Where nothing fits the old desk stays as it was. Once: a set the
        /// player puts elsewhere stays there.
        /// </summary>
        void GrowDesks(RoomsSaveData data)
        {
            foreach (var room in _rooms)
                foreach (var old in new List<PlacedItem>(room.Furniture.Items))
                {
                    var full = Settings.furniture?.Find(d => d != null && d.smaller != null && d.smaller == old.Definition);
                    if (full == null && old.Definition.smaller != null && old.Definition.staffAisle.x > 0f)
                    {
                        var saved = data.rooms?.Find(r => r != null && r.id == room.Id)?.items?.Find(i => i != null && i.id == old.Id);
                        if (saved != null && !saved.backed) full = old.Definition;
                    }
                    if (full != null) Grow(room, old, full);
                }
        }

        void Grow(Room room, PlacedItem old, EquipmentDefinition full)
        {
            var f = room.Furniture;
            bool atDoor = CoversDoor(room, old.Definition, old.X, old.Y, old.Rotation);
            f.Remove(old.Id, out _);
            if (PlaceFirst(room, old, full, WallSpots(room, old, full), !atDoor)) return;
            var aside = new List<PlacedItem>();
            foreach (var i in new List<PlacedItem>(f.Items))
                if (i.Definition.roomRole == RoomRole.Plant || i.Definition.roomRole == RoomRole.WaitingChairs) { aside.Add(i); f.Remove(i.Id, out _); }
            if (aside.Count > 0 && WithOthersBack(WallSpots(room, old, full))) return;
            Reset();
            f.Remove(old.Id, out _);
            if (PlaceFirst(room, old, full, GrownSpots(old, full), !atDoor)) return;
            foreach (var i in aside) f.Remove(i.Id, out _);
            if (aside.Count > 0 && WithOthersBack(GrownSpots(old, full))) return;
            Reset(); // as it was

            bool WithOthersBack(List<(int x, int y, int rot)> spots)
            {
                bool ok = PlaceFirst(room, old, full, spots, !atDoor);
                for (int k = 0; ok && k < aside.Count; k++) ok = PlaceFirst(room, aside[k], aside[k].Definition, Rings(aside[k], 12), true);
                return ok;
            }
            void Reset()
            {
                f.Remove(old.Id, out _);
                foreach (var i in aside) f.Remove(i.Id, out _);
                foreach (var i in aside) PutBack(f, i, i.Definition, i.X, i.Y, i.Rotation);
                PutBack(f, old, old.Definition, old.X, old.Y, old.Rotation);
            }
        }

        /// <summary>STAFF-009: every place with the item's back to a plain stretch of wall, the nearest to the old one first;
        /// facing the same way and with a free metre in front (visitors stand there) counts more than a few steps.</summary>
        List<(int x, int y, int rot)> WallSpots(Room room, PlacedItem old, EquipmentDefinition def)
        {
            var f = room.Furniture;
            var o = old.Rect;
            var found = new List<(int cost, int x, int y, int rot)>();
            for (int turn = 0; turn < 4; turn++)
            {
                int rot = (old.Rotation + turn) % 4;
                var size = def.FootprintFor(rot);
                for (int y = 0; y <= f.Depth - size.y; y++)
                    for (int x = 0; x <= f.Width - size.x; x++)
                    {
                        if (!AgainstWall(room, def, x, y, rot)) continue;
                        var front = rot == 0 ? new GridRect(x, y + size.y, size.x, 2) : rot == 2 ? new GridRect(x, y - 2, size.x, 2)
                                  : rot == 1 ? new GridRect(x + size.x, y, 2, size.y) : new GridRect(x - 2, y, 2, size.y);
                        int cost = Math.Abs(2 * x + size.x - 2 * o.x - o.w) + Math.Abs(2 * y + size.y - 2 * o.y - o.h) // half cells between the centres
                                 + (turn == 0 ? 0 : 8) + (f.Check(front) == PlacementError.None ? 0 : 40);
                        found.Add((cost, x, y, rot));
                    }
            }
            found.Sort(); // by cost, then place: always the same answer
            return found.ConvertAll(s => (s.x, s.y, s.rot));
        }

        /// <summary>Where the grown item may go, best first: its front edge where it was (the aisle takes floor behind it), then
        /// its back edge where it was, then round about.</summary>
        static List<(int x, int y, int rot)> GrownSpots(PlacedItem old, EquipmentDefinition full)
        {
            var spots = new List<(int, int, int)>();
            int more = full.footprint.y - old.Definition.footprint.y, rot = old.Rotation;
            for (int back = more; back >= 0; back--) // how much of it goes behind
            {
                int front = more - back;
                spots.Add(rot == 0 ? (old.X, old.Y - back, rot) : rot == 1 ? (old.X - back, old.Y, rot)
                        : rot == 2 ? (old.X, old.Y - front, rot) : (old.X - front, old.Y, rot));
            }
            spots.AddRange(Rings(old, 6));
            return spots;
        }

        static List<(int x, int y, int rot)> Rings(PlacedItem i, int far)
        {
            var spots = new List<(int, int, int)>();
            for (int d = 0; d <= far; d++)
                for (int turn = 0; turn < 4; turn++)
                    for (int dy = -d; dy <= d; dy++)
                        for (int dx = -d; dx <= d; dx++)
                            if (Math.Max(Math.Abs(dx), Math.Abs(dy)) == d) spots.Add((i.X + dx, i.Y + dy, (i.Rotation + turn) % 4));
            return spots;
        }

        bool PlaceFirst(Room room, PlacedItem was, EquipmentDefinition def, List<(int x, int y, int rot)> spots, bool doorsClear)
        {
            foreach (var (x, y, rot) in spots)
                if (CheckItem(room, def, x, y, rot, keepDoorsClear: doorsClear) == PlacementError.None && PutBack(room.Furniture, was, def, x, y, rot)) return true;
            return false;
        }

        static bool PutBack(HallLayout f, PlacedItem was, EquipmentDefinition def, int x, int y, int rot)
        {
            if (!f.TryRestore(was.Id, def, x, y, rot, was.ColorIndex, out _)) return false;
            var now = f.Find(was.Id);
            now.Condition = was.Condition; now.Age = was.Age; now.Net = was.Net;
            return true;
        }

        void RestoreItems(Room room, RoomSaveData s, List<string> warnings, string hallId)
        {
            foreach (var it in s.items)
            {
                var def = SavedSize(Settings.FindItem(it.equipmentId), it);
                if (def != null && !room.Furniture.TryRestore(it.id, def, it.x, it.y, it.rotation, it.colorIndex, out _)
                    && Nudge(room, it, def))
                    warnings?.Add($"{hallId}: room item '{it.equipmentId}' grew (STAFF-004) and was moved a little to fit.");
                if (def == null || room.Furniture.Find(it.id) == null)
                    warnings?.Add($"{hallId}: room item '{it.equipmentId}' couldn't be placed back and was dropped.");
                else if (room.Furniture.Find(it.id) is PlacedItem placed)
                {
                    placed.Condition = it.condition >= 0f ? Math.Min(100f, it.condition) : 100f; // MAINT-002 (older saves: new)
                    placed.Age = Math.Max(0f, it.age); placed.Net = it.net >= 0f ? Math.Min(100f, it.net) : 100f; // SYS-003
                    if (it.addons != null) // BUILD-010: court add-ons on a table in a room
                        foreach (var addonId in it.addons)
                        {
                            var a = Settings.FindItem(addonId);
                            if (a == null || !room.Furniture.TrySetAddon(it.id, a)) warnings?.Add($"{hallId}: add-on '{addonId}' on room item #{it.id} skipped.");
                        }
                }
            }
            room.Furniture.EnsureNextId(s.nextItemId);
        }

        void RestoreOpenings(RoomsSaveData data, List<string> warnings, string hallId)
        {
            if (data.openings != null)
                foreach (var s in data.openings)
                {
                    if (s == null || !Enum.TryParse(s.kind, out OpeningKind kind)) continue;
                    var e = CheckOpening(kind, s.x, s.y, s.vertical, out _, out _);
                    if (e != OpeningError.None && e != OpeningError.InTheWay && e != OpeningError.HallSideBlocked)
                    { warnings?.Add($"{hallId}: a {kind} isn't on a wall any more and was dropped."); continue; }
                    _openings.Add(new RoomOpening(s.id, kind, s.x, s.y, s.vertical, LengthOf(kind), s.paid));
                    NextOpeningId = Math.Max(NextOpeningId, s.id + 1);
                }
            NextOpeningId = Math.Max(NextOpeningId, data.nextOpeningId);
        }

        /// <summary>ROOM-004 saves: the walls, then the rooms they make (each saved room found again by one of its cells).</summary>
        void RestoreWalls(RoomsSaveData data, List<string> warnings, string hallId)
        {
            if (data.walls != null)
                foreach (var w in data.walls)
                {
                    if (w == null || !SegmentInside(w.x, w.y, w.vertical) || IsFixedWall(w.x, w.y, w.vertical)) continue;
                    _walls[Key(w.x, w.y, w.vertical)] = new WallSegment(w.x, w.y, w.vertical, w.daysLeft, w.paid);
                }
            // Placeholder rooms on their seed cells carry the ids and plates into the rooms the walls make.
            var saved = new Dictionary<int, RoomSaveData>();
            if (data.rooms != null)
                foreach (var s in data.rooms)
                {
                    if (s == null || s.seedX < 0 || s.seedY < 0 || s.seedX >= Plot.width || s.seedY >= Plot.depth || saved.ContainsKey(s.id)) continue;
                    if (_rooms.Exists(r => r.Contains(s.seedX, s.seedY))) continue;
                    var seed = new Room(s.id, new GridRect(s.seedX, s.seedY, 1, 1), null)
                    {
                        Purpose = Enum.TryParse(s.purpose, out RoomType p) && Settings.Find(p) != null ? p : RoomType.Room,
                        Name = ClubNames.Clean(s.name),
                        Floor = Math.Max(0, s.floor),
                        Wall = Math.Max(0, s.wall),
                        Paid = s.paid,
                    };
                    _rooms.Add(seed);
                    saved[s.id] = s;
                    NextId = Math.Max(NextId, s.id + 1);
                }
            NextId = Math.Max(NextId, data.nextRoomId);
            ReshapeNow();
            foreach (var r in _rooms)
                if (saved.TryGetValue(r.Id, out var s) && s.items != null) RestoreItems(r, s, warnings, hallId);
            foreach (var id in saved.Keys)
                if (Find(id) == null) warnings?.Add($"{hallId}: room #{id} isn't closed by walls any more; its plate and furniture were dropped.");
            IncludedUpkeep = Math.Max(0, data.includedUpkeep);
            RestoreOpenings(data, warnings, hallId);
        }

        internal RoomsSaveData ToSaveData()
        {
            var d = new RoomsSaveData { nextRoomId = NextId, includedUpkeep = IncludedUpkeep, designed = true, hallDoors = true, freeWalls = true, nextOpeningId = NextOpeningId };
            foreach (var w in _walls.Values)
                d.walls.Add(new WallSaveData { x = w.X, y = w.Y, vertical = w.Vertical, daysLeft = w.DaysLeft, paid = w.Paid });
            foreach (var r in _rooms)
            {
                var s = new RoomSaveData
                {
                    id = r.Id, type = r.Type.ToString(), purpose = r.Purpose.ToString(), name = r.Name, floor = r.Floor, wall = r.Wall,
                    x = r.Rect.x, y = r.Rect.y, w = r.Rect.w, h = r.Rect.h, daysLeft = r.DaysLeft, paid = r.Paid, nextItemId = r.Furniture.NextId,
                };
                var seed = r.Strips()[0];
                s.seedX = seed.x; s.seedY = seed.y;
                foreach (var i in r.Furniture.Items)
                {
                    var item = new PlacedItemSaveData { id = i.Id, equipmentId = i.Definition.id, x = i.X, y = i.Y, rotation = i.Rotation, colorIndex = i.ColorIndex, condition = i.Condition, age = i.Age, net = i.Net, aisle = i.Definition.staffAisle.y > 0f, backed = i.Definition.staffAisle.x > 0f };
                    if (i.Addons.Count > 0) { item.addons = new List<string>(); foreach (var a in i.Addons) item.addons.Add(a.id); } // BUILD-010
                    s.items.Add(item);
                }
                d.rooms.Add(s);
            }
            foreach (var o in _openings)
                d.openings.Add(new OpeningSaveData { id = o.Id, kind = o.Kind.ToString(), x = o.X, y = o.Y, vertical = o.Vertical, paid = o.Paid });
            return d;
        }
    }

    [Serializable]
    public class RoomsSaveData
    {
        public int nextRoomId = 1;
        public int includedUpkeep;
        /// <summary>ROOM-002 (false: a ROOM-001 save with automatic doors and furniture, migrated on load).</summary>
        public bool designed;
        /// <summary>ROOM-003 (false: the hall door was fixed; it becomes a placed hall door on load).</summary>
        public bool hallDoors;
        public int nextOpeningId = 1;
        /// <summary>ROOM-004 (false: rooms were rectangles; each gets its four walls on load).</summary>
        public bool freeWalls;
        public List<RoomSaveData> rooms = new List<RoomSaveData>();
        public List<OpeningSaveData> openings = new List<OpeningSaveData>();
        public List<WallSaveData> walls = new List<WallSaveData>();
    }

    [Serializable]
    public class WallSaveData
    {
        public int x, y;
        public bool vertical;
        public int daysLeft;
        public int paid;
    }

    [Serializable]
    public class RoomSaveData
    {
        public int id;
        /// <summary>The shell (ROOM-001 saves: the room type, now the purpose).</summary>
        public string type;
        public string purpose;
        public string name;
        public int floor, wall;
        /// <summary>Bounding box (ROOM-004: furniture coordinates start at its corner).</summary>
        public int x, y, w, h;
        /// <summary>ROOM-004: one of the room's cells (finds the room again after the walls are rebuilt).</summary>
        public int seedX = -1, seedY = -1;
        public int daysLeft;
        public int paid;
        public int nextItemId = 1;
        public List<PlacedItemSaveData> items = new List<PlacedItemSaveData>();
    }

    [Serializable]
    public class OpeningSaveData
    {
        public int id;
        public string kind;
        public int x, y;
        public bool vertical;
        public int paid;
    }
}
