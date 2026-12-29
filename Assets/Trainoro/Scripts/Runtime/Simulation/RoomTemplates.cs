using System;
using System.Collections.Generic;

namespace Trainoro.Simulation
{
    /// <summary>ROOM-008: one piece of furniture in a ready-made room. x / y / rotation in the room's 0.5 m grid as a hint (−1 = anywhere).</summary>
    [Serializable]
    public class TemplateItem
    {
        public string id;
        public int count = 1;
        public int x = -1, y = -1, rotation;
    }

    /// <summary>ROOM-008: a ready-made room: size (metres, before turning), purpose, floor and furniture.</summary>
    [Serializable]
    public class RoomTemplate
    {
        public string id;
        public string displayName;
        public RoomType purpose = RoomType.Room;
        public int width = 4, depth = 4;
        public int floor;
        public List<TemplateItem> items = new List<TemplateItem>();

        public int WidthFor(int rotation) => (rotation & 1) == 0 ? width : depth;
        public int DepthFor(int rotation) => (rotation & 1) == 0 ? depth : width;

        static TemplateItem I(string id, int count = 1) => new TemplateItem { id = id, count = count };
        static TemplateItem At(string id, int x, int y, int rot) => new TemplateItem { id = id, x = x, y = y, rotation = rot };

        /// <summary>The ready-made rooms the game offers (floors: 0 concrete, 1 tiles, 2 sports vinyl, 3 wood, 4 carpet).</summary>
        public static List<RoomTemplate> Defaults() => new List<RoomTemplate>
        {
            new RoomTemplate { id = "tournament", displayName = "Tournament hall", purpose = RoomType.TournamentHall, width = 8, depth = 12, floor = 2, items = new List<TemplateItem>
            {
                // 16 × 24 cells (0.5 m). Walkways at least 1 m wide everywhere (people and the manager walk through): stands
                // against the west wall with an aisle in front, the table in the middle, barriers across the two ends only
                // (sides open), scorer's table and team bench against the east wall, podium and trophies by the south wall.
                At("room.comptable", 9, 9, 1),
                At("room.stand", 0, 6, 1), At("room.stand", 0, 12, 1),
                At("room.barrier", 7, 4, 0), At("room.barrier", 11, 4, 0), At("room.barrier", 7, 19, 0), At("room.barrier", 11, 19, 0),
                At("room.scorer", 15, 9, 3), At("room.teambench", 15, 13, 3),
                At("room.trophies", 12, 0, 0), At("room.podium", 7, 0, 0),
            } },
            new RoomTemplate { id = "gym", displayName = "Gym", purpose = RoomType.Gym, width = 6, depth = 5, floor = 2, items = new List<TemplateItem>
                { I("room.treadmill"), I("room.bike"), I("room.rower"), I("room.weightbench"), I("room.dumbbells"), I("room.gymmat"), I("room.water") } },
            new RoomTemplate { id = "cafe", displayName = "Café", purpose = RoomType.Cafe, width = 8, depth = 5, floor = 1, items = new List<TemplateItem>
                // KEEP-001: 16 × 10 cells, 5 m deep so it fits every side plot (the home hall's south plot is 5 m). Every
                // keep-free rule met: two tables in a row with 1 m free on every side (the strip between them shared),
                // the counter's back bar against the east wall with its way in open at the south end, the TV on the north
                // wall, the water cooler in the north-west corner, facing into the room.
                { At("room.cafetable", 2, 2, 0), At("room.cafetable", 7, 2, 0), At("room.cafecounter", 12, 6, 3),
                  At("room.tv", 6, 9, 2), At("room.water", 0, 9, 2) } },
            new RoomTemplate { id = "changing", displayName = "Changing room", purpose = RoomType.Changing, width = 6, depth = 4, floor = 1, items = new List<TemplateItem>
                // KEEP-002: 12 × 8 cells: the four lockers in one row against the south wall (the one wall a ready-made
                // room never gets its door on), opening into the room with 1 m free in front; two benches back to back in
                // the middle, sat on from their outer long sides; the coat rail on the north wall; the other walls keep a
                // free stretch for the door.
                { At("room.locker", 0, 0, 0), At("room.locker", 3, 0, 0), At("room.locker", 6, 0, 0), At("room.locker", 9, 0, 0),
                  At("room.bench", 4, 4, 0), At("room.bench", 4, 5, 2), At("room.coatrail", 0, 7, 2) } },
            new RoomTemplate { id = "showers", displayName = "Shower room", purpose = RoomType.Showers, width = 4, depth = 3, floor = 1, items = new List<TemplateItem>
                // KEEP-002: 8 × 6 cells: three stalls side by side against the south wall (never the door's wall), their
                // entrances facing into the room with 1 m free in front.
                { At("room.shower", 1, 0, 0), At("room.shower", 3, 0, 0), At("room.shower", 5, 0, 0) } },
            new RoomTemplate { id = "physio", displayName = "Physio room", purpose = RoomType.Physio, width = 4, depth = 4, floor = 3, items = new List<TemplateItem>
                { I("room.physiobed", 2) } },
            new RoomTemplate { id = "office", displayName = "Office", purpose = RoomType.Office, width = 4, depth = 3, floor = 4, items = new List<TemplateItem>
                { I("room.officedesk"), I("room.computer"), I("room.filing") } },
            new RoomTemplate { id = "staffroom", displayName = "Staff room", purpose = RoomType.StaffRoom, width = 5, depth = 4, floor = 4, items = new List<TemplateItem>
                // STAFF-004 / KEEP-002: 10 × 8 cells: the kitchen's back to the north wall, the sofa's back to the south wall
                // below it, the table east of both with 1 m free on every side (its chairs clear of the kitchen and sofa).
                { At("room.kitchenette", 0, 5, 2), At("room.stafftable", 5, 2, 0), At("room.sofa", 1, 0, 0) } }, // STAFF-003 / STAFF-004
            new RoomTemplate { id = "storage", displayName = "Storage", purpose = RoomType.Storage, width = 3, depth = 3, floor = 0, items = new List<TemplateItem>
                { I("room.shelf", 2) } },
            // REGION-001: Crown Bay only. The hall's side has the door, so the furniture keeps to the other walls.
            new RoomTemplate { id = "crown.spa", displayName = "VIP lounge & spa", purpose = RoomType.Spa, width = 9, depth = 7, floor = 5, items = new List<TemplateItem>
                { At("room.crown.bar", 1, 0, 0), At("room.crown.hottub", 13, 0, 0), At("room.crown.sauna", 0, 10, 2), At("room.crown.ballchair", 6, 11, 2),
                  At("room.crown.ballchair", 9, 11, 2), At("room.crown.coffeetable", 7, 7, 0), I("room.plant", 2) } },
            new RoomTemplate { id = "crown.studio", displayName = "TV studio", purpose = RoomType.TvStudio, width = 7, depth = 6, floor = 6, items = new List<TemplateItem>
                { At("room.crown.studiodesk", 4, 0, 0), At("room.crown.camera", 3, 8, 2), At("room.crown.camera", 8, 8, 2) } },
            new RoomTemplate { id = "crown.robots", displayName = "Robot lab", purpose = RoomType.RobotLab, width = 6, depth = 4, floor = 7, items = new List<TemplateItem>
                { At("room.crown.robotdock", 1, 0, 0), At("room.crown.robotdock", 4, 0, 0), At("room.crown.robotdock", 7, 0, 0), At("room.crown.robotdock", 10, 0, 0) } },
            new RoomTemplate { id = "crown.academy", displayName = "Star academy", purpose = RoomType.Academy, width = 6, depth = 4, floor = 6, items = new List<TemplateItem>
                { At("room.crown.academydesk", 1, 0, 0), At("room.crown.academydesk", 6, 0, 0), I("room.trophies") } },
            new RoomTemplate { id = "empty.4x4", displayName = "Empty room 4 × 4 m", width = 4, depth = 4 },
            new RoomTemplate { id = "empty.6x5", displayName = "Empty room 6 × 5 m", width = 6, depth = 5 },
            new RoomTemplate { id = "empty.8x12", displayName = "Empty room 8 × 12 m", width = 8, depth = 12 },
        };
    }

    /// <summary>ROOM-008: what placing a ready-made room at a spot would do.</summary>
    public sealed class TemplatePlan
    {
        public bool Ok;
        public string Reason;
        public WallPlan Walls;
        public int X, Y, Rotation;
        /// <summary>Estimated total: walls + floor + a door + the furniture the shop has.</summary>
        public int Cost;
        /// <summary>A door will fit here (a hall door with free floor in front, or a door to a room people reach).</summary>
        public bool WayIn;
    }

    /// <summary>ROOM-008: plans and builds ready-made rooms on a plot or the hall floor (plain C#, tested).</summary>
    public static class RoomTemplates
    {
        /// <summary>The template's price on its own (furniture + floor + a door + its walls if built freestanding).</summary>
        public static int ListPrice(RoomTemplate t, RoomSettings r)
        {
            int perimeter = 2 * (t.width + t.depth);
            return perimeter * Math.Max(0, r.wallPricePerM) + t.width * t.depth * (Math.Max(0, r.floorPricePerM2) + r.Floor(t.floor).pricePerM2)
                   + Math.Max(r.doorPrice, r.hallDoorPrice) + FurniturePrice(t, r);
        }

        /// <summary>SHOP-001: a ready-made room opens when its type, its floor and everything in it are unlocked.</summary>
        public static int StepOf(RoomTemplate t, RoomSettings r)
        {
            int step = Math.Max(r.Floor(t.floor).unlockStep, t.purpose == RoomType.Room ? 1 : r.Find(t.purpose)?.unlockStep ?? 1);
            foreach (var it in t.items) { var d = r.FindItem(it.id); if (d != null) step = Math.Max(step, d.unlockStep); }
            return step;
        }

        public static bool CanSell(FacilityState f, RoomTemplate t, out string reason) =>
            f.Sells(StepOf(t, f.RoomRules), t.purpose != RoomType.Room && (f.RoomRules.Find(t.purpose)?.crownOnly ?? false), out reason);

        public static int FurniturePrice(RoomTemplate t, RoomSettings r)
        {
            int sum = 0;
            foreach (var it in t.items) { var d = r.FindItem(it.id); if (d != null) sum += d.PriceFor(0) * Math.Max(1, it.count); }
            return sum;
        }

        /// <summary>Can <paramref name="t"/> go with its south-west corner at plot metre (x, y), turned by <paramref name="rotation"/> (0 / 1)?</summary>
        public static TemplatePlan Plan(FacilityState f, RoomLayout zone, RoomTemplate t, int x, int y, int rotation, Ledger ledger)
        {
            var p = new TemplatePlan { X = x, Y = y, Rotation = rotation & 1 };
            if (zone == null || t == null) { p.Reason = "No building plot here"; return p; }
            int w = t.WidthFor(p.Rotation), d = t.DepthFor(p.Rotation);
            var plot = zone.Plot;
            if (x < 0 || y < 0 || x + w > plot.width || y + d > plot.depth) { p.Reason = $"Doesn't fit here: it needs {w} × {d} m"; return p; }
            for (int i = x; i < x + w; i++)
                for (int j = y; j < y + d; j++)
                    if (zone.RoomAt(i, j) != null || plot.IsHallCell(i, j)) { p.Reason = "Needs free floor: another room or the hall is in the way"; return p; }
            var shut = zone.StreetDoorShutBy(new GridRect(x, y, w, d)); // KI-198
            if (shut != null) { p.Reason = $"It would shut the street door of the {zone.Title(shut)}: leave the ground in front of it free"; return p; }
            var def = f.RoomRules.Find(t.purpose);
            if (!CanSell(f, t, out p.Reason)) return p; // SHOP-001, REGION-001
            if (t.purpose != RoomType.Room && def != null)
            {
                if (def.maxCount > 0 && f.RoomCount(t.purpose) >= def.maxCount)
                { p.Reason = def.maxCount == 1 ? $"The club has a {def.displayName.ToLowerInvariant()} already" : $"At most {def.maxCount} of these"; return p; }
                if (t.purpose == RoomType.Reception) { p.Reason = "Build a reception by hand: it needs a street door"; return p; }
            }
            var segs = new List<(int x, int y, bool vertical)>();
            segs.AddRange(RoomLayout.Run(x, y, x + w, y)); segs.AddRange(RoomLayout.Run(x, y + d, x + w, y + d));
            segs.AddRange(RoomLayout.Run(x, y, x, y + d)); segs.AddRange(RoomLayout.Run(x + w, y, x + w, y + d));
            p.Walls = zone.PlanWalls(segs, false);
            if (!p.Walls.Ok) { p.Reason = RoomLayout.Describe(p.Walls.Error); return p; }
            var r = f.RoomRules;
            p.Cost = p.Walls.Net + w * d * r.Floor(t.floor).pricePerM2 + Math.Max(r.doorPrice, r.hallDoorPrice) + FurniturePrice(t, r);
            if (ledger == null || !ledger.CanAfford(p.Cost)) { p.Reason = $"Need ${p.Cost - (ledger?.Money ?? 0):N0} more"; return p; }
            p.Ok = true;
            p.WayIn = LikelyWayIn(zone, x, y, w, d);
            return p;
        }

        /// <summary>
        /// Builds the room: walls, a way in (hall door, else a door to a reached room), name plate, floor, furniture.
        /// All or nothing: if a step fails the layout and the money are put back. <paramref name="wayIn"/>: a door was found.
        /// </summary>
        public static bool TryBuild(FacilityState f, RoomLayout zone, RoomTemplate t, int x, int y, int rotation, Ledger ledger,
                                    Func<string, EquipmentDefinition> lookup, out Room room, out bool wayIn, out string reason)
        {
            room = null; wayIn = false;
            var plan = Plan(f, zone, t, x, y, rotation, ledger);
            if (!plan.Ok) { reason = plan.Reason; return false; }
            var before = f.CaptureLayout();
            int money = ledger.Money;
            var working = WorkingRooms(f);
            f.BeginBatch(); // one undo step, whatever reads the history meanwhile
            try
            {
                if (Build(f, zone, t, plan, ledger, out room, out wayIn, out reason))
                {
                    if (plan.WayIn && !wayIn) reason = "No door fits here: pick another place"; // KI-197: never a paid room nobody can enter
                    else if (Stopped(working) is string stopped) reason = stopped; // KI-198
                    else return true;
                }
                f.RestoreLayout(before, lookup);
                int back = money - ledger.Money;
                if (back > 0) ledger.Add(back, $"Ready-made {t.displayName.ToLowerInvariant()} not built ({f.DisplayName})", FinanceCategory.Construction, f.Id);
                room = null; wayIn = false;
                return false;
            }
            finally { f.EndBatch(); }
        }

        static List<(RoomLayout zone, int room)> WorkingRooms(FacilityState f)
        {
            var list = new List<(RoomLayout, int)>();
            foreach (var z in f.RoomLayouts) foreach (var r in z.Rooms) if (z.Status(r).Works) list.Add((z, r.Id));
            return list;
        }

        /// <summary>The first of these rooms that no longer works, in words (null: all still do).</summary>
        static string Stopped(List<(RoomLayout zone, int room)> working)
        {
            foreach (var (z, id) in working)
                if (z.Find(id) is Room r && !z.Status(r).Works) return $"It would get in the way of the {z.Title(r)}: pick another place";
            return null;
        }

        /// <summary>
        /// A first place that works, on a plot or the hall floor: with a way in and off the path from the street, else with a way in,
        /// else where it fits at all. Money doesn't matter here.
        /// </summary>
        public static bool FirstSpot(FacilityState f, RoomTemplate t, Ledger ledger, out RoomLayout zone, out int x, out int y, out int rotation)
        {
            zone = null; x = y = rotation = 0;
            int best = 0;
            var zones = new List<RoomLayout>(f.PlotLayouts);
            if (f.HallRooms != null) zones.Add(f.HallRooms);
            foreach (var z in zones)
            {
                var paths = z.Plot.inHall ? new List<GridRect>() : ClubBlueprints.StreetPaths(z);
                for (int r = 0; r < 2; r++)
                {
                    int w = t.WidthFor(r), d = t.DepthFor(r);
                    for (int j = 0; j + d <= z.Plot.depth; j++)
                        for (int i = 0; i + w <= z.Plot.width; i++)
                        {
                            var p = Plan(f, z, t, i, j, r, ledger);
                            if (!p.Ok && (p.Walls == null || !p.Walls.Ok)) continue;
                            var ground = new GridRect(i, j, w, d);
                            int score = !LikelyWayIn(z, i, j, w, d) ? 1 : paths.Exists(q => q.Overlaps(ground)) ? 2 : 3;
                            if (score <= best) continue;
                            best = score; zone = z; x = i; y = j; rotation = r;
                            if (best == 3) return true;
                        }
                }
            }
            return best > 0;
        }

        static bool Build(FacilityState f, RoomLayout zone, RoomTemplate t, TemplatePlan plan, Ledger ledger, out Room room, out bool wayIn, out string reason)
        {
            room = null; wayIn = false;
            int w = t.WidthFor(plan.Rotation), d = t.DepthFor(plan.Rotation);
            if (!f.TryApplyWalls(plan.Walls, zone, ledger, out reason)) return false;
            room = zone.RoomAt(plan.X, plan.Y);
            if (room == null || room.Rect.x != plan.X || room.Rect.y != plan.Y || room.Rect.w != w || room.Rect.h != d)
            { reason = "The walls joined other rooms: pick a free spot"; return false; }
            if (t.purpose != RoomType.Room && !f.TrySetRoomPlate(room.Id, t.purpose, null, out reason)) return false;
            if (t.floor > 0 && !f.TrySetRoomFinish(room.Id, t.floor, room.Wall, ledger, out reason)) return false;
            // KI-105: where the planned items go (as in the shop picture), so the door doesn't take their floor.
            var planned = new List<GridRect>();
            foreach (var it in t.items)
            {
                var pd = f.RoomRules.FindItem(it.id);
                if (pd != null && Hint(it, pd, t, plan.Rotation, out int px, out int py, out int pr)) planned.Add(pd.RectAt(px, py, pr));
            }
            wayIn = PlaceDoor(f, zone, room, ledger, planned, out var clear);
            foreach (var it in t.items)
            {
                var def = f.RoomRules.FindItem(it.id);
                if (def == null) continue; // not in this game's catalogue
                for (int n = 0; n < Math.Max(1, it.count); n++)
                {
                    if (!Spot(zone, room, def, it, t, plan.Rotation, n == 0, clear, out int ix, out int iy, out int ir)) continue; // no room left: skip it
                    if (!f.TryPlaceRoomItem(room.Id, def, ix, iy, ir, ledger, out _, out reason)) return false;
                }
            }
            reason = null;
            return true;
        }

        /// <summary>A hall door on a side that touches the hall, else a door to a room people already reach; middle of a side first.</summary>
        static bool PlaceDoor(FacilityState f, RoomLayout zone, Room room, Ledger ledger, List<GridRect> planned, out GridRect clear)
        {
            var g = room.Rect;
            clear = default;
            foreach (var kind in new[] { OpeningKind.HallDoor, OpeningKind.Door })
            {
                int len = RoomLayout.LengthOf(kind);
                var spots = new List<(int x, int y, bool v, int score, int ox, int oy)>();
                for (int i = 0; i + len <= g.w; i++)
                {
                    int score = Math.Abs(2 * i + len - g.w);
                    spots.Add((g.x + i, g.y, false, score, g.x + i, g.y - 1));
                    spots.Add((g.x + i, g.YMax, false, score, g.x + i, g.YMax));
                }
                for (int j = 0; j + len <= g.h; j++)
                {
                    int score = Math.Abs(2 * j + len - g.h);
                    spots.Add((g.x, g.y + j, true, score, g.x - 1, g.y + j));
                    spots.Add((g.XMax, g.y + j, true, score, g.XMax, g.y + j));
                }
                // KI-105: a door whose clear floor would cover a planned item comes last (else the room gets unsorted).
                int Clash((int x, int y, bool v, int score, int ox, int oy) s)
                {
                    var c = ClearRect(g, s.x, s.y, s.v, len);
                    foreach (var r in planned) if (Overlap(r, c)) return 1;
                    return 0;
                }
                spots.Sort((a, b) => { int k = Clash(a).CompareTo(Clash(b)); return k != 0 ? k : a.score.CompareTo(b.score); });
                foreach (var s in spots)
                {
                    if (kind == OpeningKind.HallDoor && !FacesHall(zone, s.ox, s.oy, s.v, len)) continue;
                    if (kind == OpeningKind.Door)
                    {
                        var other = zone.RoomAt(s.ox, s.oy);
                        if (other == null || other == room || !zone.Status(other).Reached) continue;
                    }
                    if (!f.CanPlaceOpening(zone, kind, s.x, s.y, s.v, ledger, out _, out _)) continue;
                    if (!f.TryPlaceOpening(zone, kind, s.x, s.y, s.v, ledger, out var door, out _)) continue;
                    if (zone.IsBlocked(door))
                    {
                        // e.g. hall equipment in front of a hall door: take it back (full refund) and try the next spot.
                        zone.RemoveOpening(door.Id);
                        if (door.Paid > 0) ledger.Add(door.Paid, $"Door moved ({f.DisplayName})", FinanceCategory.Construction, f.Id);
                        continue;
                    }
                    clear = ClearRect(g, s.x, s.y, s.v, len);
                    return true;
                }
            }
            return false;
        }

        /// <summary>The floor inside a door (room cells: 0.5 m) that furniture keeps off.</summary>
        static GridRect ClearRect(GridRect g, int sx, int sy, bool vertical, int len)
        {
            int depth = 2 * RoomLayout.DoorClearDepth, W = 2 * g.w, D = 2 * g.h, l = 2 * len;
            return vertical ? new GridRect(sx == g.x ? 0 : W - depth, 2 * (sy - g.y), depth, l)
                            : new GridRect(2 * (sx - g.x), sy == g.y ? 0 : D - depth, l, depth);
        }

        /// <summary>An item's planned spot and turn in the built room (the template's hint, turned with the room).</summary>
        internal static bool Hint(TemplateItem it, EquipmentDefinition def, RoomTemplate t, int rotation, out int x, out int y, out int rot)
        {
            x = it.x; y = it.y; rot = it.rotation;
            if (it.x < 0 || it.y < 0) return false;
            if (rotation == 1)
            {
                // Turn the room 90°: (u, v) → (v, W0 − u), where W0 is the unturned width in cells; the item turns with it.
                var fp = def.FootprintFor(it.rotation);
                x = it.y; y = t.width * 2 - it.x - fp.x; rot = (it.rotation + 1) % 4;
            }
            return true;
        }

        static bool Overlap(GridRect a, GridRect b) => !b.IsEmpty && a.x < b.XMax && b.x < a.XMax && a.y < b.YMax && b.y < a.YMax;

        /// <summary>
        /// Before building: will the room at (x, y), w × d, get a way in? A hall-door spot facing the hall with free hall floor in
        /// front (on a plot), or one onto open hall floor (a room on the hall floor), or a door spot onto a room people reach.
        /// The same tests <see cref="PlaceDoor"/> makes, except the wall checks (the walls don't exist yet).
        /// </summary>
        public static bool LikelyWayIn(RoomLayout zone, int x, int y, int w, int d)
        {
            foreach (var kind in new[] { OpeningKind.HallDoor, OpeningKind.Door })
            {
                int len = RoomLayout.LengthOf(kind);
                var spots = new List<(int x, int y, bool v, int ox, int oy)>();
                for (int i = 0; i + len <= w; i++) { spots.Add((x + i, y, false, x + i, y - 1)); spots.Add((x + i, y + d, false, x + i, y + d)); }
                for (int j = 0; j + len <= d; j++) { spots.Add((x, y + j, true, x - 1, y + j)); spots.Add((x + w, y + j, true, x + w, y + j)); }
                foreach (var s in spots)
                {
                    if (kind == OpeningKind.HallDoor)
                    {
                        if (!FacesHall(zone, s.ox, s.oy, s.v, len)) continue;
                        if (zone.HallSideFree == null || zone.HallSideFree(new RoomOpening(-1, kind, s.x, s.y, s.v, len, 0))) return true;
                    }
                    else
                    {
                        Room other = null;
                        bool same = true;
                        for (int k = 0; k < len && same; k++)
                        {
                            var r = zone.RoomAt(s.v ? s.ox : s.ox + k, s.v ? s.oy + k : s.oy);
                            if (r == null || (other != null && r != other)) same = false;
                            other = r;
                        }
                        if (same && other != null && zone.Status(other).Reached && zone.DoorFitsOn(other, new RoomOpening(-1, kind, s.x, s.y, s.v, len, 0))) return true; // KI-197
                    }
                }
            }
            return false;
        }

        /// <summary>A room at (x, y), w × d, would have a side on the hall (a plot) or the open hall floor: a hall door can go there.</summary>
        public static bool TouchesHall(RoomLayout zone, int x, int y, int w, int d)
        {
            for (int k = 0; k < w; k++) if (FacesHall(zone, x + k, y - 1, false, 1) || FacesHall(zone, x + k, y + d, false, 1)) return true;
            for (int k = 0; k < d; k++) if (FacesHall(zone, x - 1, y + k, true, 1) || FacesHall(zone, x + w, y + k, true, 1)) return true;
            return false;
        }

        /// <summary>The cells just outside a door spot are the hall (a plot) or open hall floor (a room on the hall floor).</summary>
        static bool FacesHall(RoomLayout zone, int ox, int oy, bool vertical, int len)
        {
            var plot = zone.Plot;
            for (int k = 0; k < len; k++)
            {
                int cx = vertical ? ox : ox + k, cy = vertical ? oy + k : oy;
                bool ok = plot.inHall ? cx >= 0 && cy >= 0 && cx < plot.width && cy < plot.depth && zone.RoomAt(cx, cy) == null
                                      : plot.IsHallCell(cx, cy);
                if (!ok) return false;
            }
            return true;
        }

        /// <summary>
        /// People (radius 0.25 m) need 1 m aisles: with <paramref name="extra"/> placed too, every floor item can still be
        /// walked up to from inside the door over free 1 × 1 m spots (2 × 2 cells). No door: not checked.
        /// </summary>
        internal static bool Walkable(Room room, GridRect clear, GridRect extra)
        {
            if (clear.IsEmpty) return true;
            int W = room.Furniture.Width, D = room.Furniture.Depth;
            var blocked = new bool[W, D];
            void Block(GridRect r) { for (int x = Math.Max(0, r.x); x < Math.Min(W, r.XMax); x++) for (int y = Math.Max(0, r.y); y < Math.Min(D, r.YMax); y++) blocked[x, y] = true; }
            foreach (var i in room.Furniture.Items) if (!i.Definition.onWall) Block(i.Rect);
            Block(extra);
            bool Stand(int x, int y) => x >= 0 && y >= 0 && x + 1 < W && y + 1 < D && !blocked[x, y] && !blocked[x + 1, y] && !blocked[x, y + 1] && !blocked[x + 1, y + 1];
            var reached = new bool[W, D];
            var queue = new Queue<(int, int)>();
            for (int x = clear.x - 1; x < clear.XMax; x++)
                for (int y = clear.y - 1; y < clear.YMax; y++)
                    if (Stand(x, y) && !reached[x, y]) { reached[x, y] = true; queue.Enqueue((x, y)); }
            while (queue.Count > 0)
            {
                var (x, y) = queue.Dequeue();
                void Try(int nx, int ny) { if (Stand(nx, ny) && !reached[nx, ny]) { reached[nx, ny] = true; queue.Enqueue((nx, ny)); } }
                Try(x + 1, y); Try(x - 1, y); Try(x, y + 1); Try(x, y - 1);
            }
            bool Near(GridRect r)
            {
                for (int x = Math.Max(0, r.x - 2); x <= Math.Min(W - 1, r.XMax); x++)
                    for (int y = Math.Max(0, r.y - 2); y <= Math.Min(D - 1, r.YMax); y++)
                        if (reached[x, y]) return true;
                return false;
            }
            foreach (var i in room.Furniture.Items) if (!i.Definition.onWall && !Near(i.Rect)) return false;
            return Near(extra);
        }

        /// <summary>Where one item goes: its hint (turned with the room) if free, else the free spot nearest to it, or against a wall.</summary>
        static bool Spot(RoomLayout zone, Room room, EquipmentDefinition def, TemplateItem it, RoomTemplate t, int rotation, bool useHint,
                         GridRect clear, out int x, out int y, out int rot)
        {
            x = y = rot = 0;
            int W = room.Furniture.Width, D = room.Furniture.Depth;
            bool hint = Hint(it, def, t, rotation, out int hx, out int hy, out int hr) && useHint;
            // KEEP-001: a ready-made room follows every keep-free rule (all green): a spot that blocks a door's floor, a seat
            // side, a staff place or the counter's way in is only taken when no clean spot is left.
            int red = zone.BlockedZoneCount(room);
            bool Clean(int xx, int yy, int r) => zone.BlockedZoneCount(room, def, xx, yy, r) <= red;
            // KI-132: never in front of any door of the room (the one just placed, or one its wall already had, e.g. a
            // neighbour's door on the shared wall): a door's floor is a hard rule, even if an item is left out.
            var doors = zone.ClearZones(room);
            bool OffDoors(GridRect rect)
            {
                if (Overlap(rect, clear)) return false;
                foreach (var z in doors) if (Overlap(rect, z)) return false;
                return true;
            }
            bool Free(int xx, int yy, int r) => (def.onWall ? !Overlap(def.RectAt(xx, yy, r), clear) : OffDoors(def.RectAt(xx, yy, r))) && zone.WhyNot(room, def, xx, yy, r) == null
                                                 && (def.onWall || Walkable(room, clear, def.RectAt(xx, yy, r)));
            if (hint && Free(hx, hy, hr) && Clean(hx, hy, hr)) { x = hx; y = hy; rot = hr; return true; }
            foreach (bool strict in new[] { true, false })
            {
                int best = int.MaxValue;
                for (int r = 0; r < 4; r++)
                {
                    var fp = def.FootprintFor(r);
                    for (int yy = 0; yy + fp.y <= D; yy++)
                        for (int xx = 0; xx + fp.x <= W; xx++)
                        {
                            // KI-105: near its planned spot and facing the planned way (turning it costs as much as 3 m).
                            int score = hint ? Math.Abs(xx - hx) + Math.Abs(yy - hy) + (r != hr ? 6 : 0)
                                             : Math.Min(Math.Min(xx, W - xx - fp.x), Math.Min(yy, D - yy - fp.y)) * 100 + yy + xx; // against a wall first
                            if (score >= best || !Free(xx, yy, r) || strict && !Clean(xx, yy, r)) continue;
                            best = score; x = xx; y = yy; rot = r;
                        }
                }
                if (best != int.MaxValue) return true;
            }
            return false;
        }
    }
}
