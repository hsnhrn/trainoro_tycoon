using System;
using System.Collections.Generic;
using UnityEngine;

namespace Trainoro.Simulation
{
    /// <summary>REGION-001: what a computer club has in its hall. Built only when the player visits or buys it.</summary>
    public sealed class ClubBlueprint
    {
        public int Level = 1, Tables = 1, WallColour, TableColour;
        public string TableId = CourtKitLayout.TableId;
        /// <summary>Separators around every court.</summary>
        public bool Courts;
        /// <summary>Ready-made rooms besides the reception and changing room every hall has.</summary>
        public readonly List<string> Rooms = new List<string>();
        /// <summary>Furniture against the hall's walls.</summary>
        public readonly List<string> Floor = new List<string>();
        /// <summary>Add-ons for how many tables.</summary>
        public int Robots, Baskets;
        public readonly List<(StaffJob job, int count, int stars)> Staff = new List<(StaffJob, int, int)>();
        public readonly List<(CoachRole role, int stars)> Coaches = new List<(CoachRole, int)>();
        /// <summary>Share of the hall's capacity that is taken, share of competitive members, happiness.</summary>
        public float Full = 0.7f, Competitive = 0.1f, Happiness = 65f;
    }

    /// <summary>REGION-001: the furnishing of each computer club, from its tier and its place in it (plain C#, tested with the real catalogue).</summary>
    public static class ClubBlueprints
    {
        /// <summary>0 (weakest) … 1 (strongest) of the clubs of its tier.</summary>
        public static float Rank(MapClubDefinition d, IReadOnlyList<MapClubDefinition> all)
        {
            int n = 0, at = 0;
            foreach (var x in all) { if (x.home || x.tier != d.tier) continue; if (x == d) at = n; n++; }
            return n > 1 ? at / (float)(n - 1) : 1f;
        }

        public static ClubBlueprint For(MapClubDefinition d, float rank)
        {
            var b = new ClubBlueprint { TableColour = d.colour % 3, WallColour = d.colour };
            void Rooms(params string[] ids) => b.Rooms.AddRange(ids);
            void Floor(params string[] ids) => b.Floor.AddRange(ids);
            bool small = d.size == HallSize.Small;
            switch (d.tier)
            {
                case ClubTier.Local:
                    b.Level = rank < 0.5f ? 1 : 2;
                    b.Tables = small ? (rank < 0.3f ? 1 : 2) : 3;
                    b.Full = 0.55f + 0.2f * rank; b.Happiness = 58f + 8f * rank;
                    Floor("bench");
                    if (rank >= 0.5f) { Rooms("cafe"); Floor("room.plant"); b.Staff.Add((StaffJob.Reception, 1, 1)); }
                    if (rank >= 0.7f) b.Coaches.Add((CoachRole.Club, 1));
                    b.Staff.Add((StaffJob.Maintenance, 1, 1));
                    break;
                case ClubTier.Regional:
                    b.Level = rank < 0.45f ? 2 : 3;
                    b.Tables = 4; b.TableId = "table_training"; b.Courts = rank >= 0.3f;
                    b.Full = 0.7f + 0.12f * rank; b.Competitive = 0.15f; b.Happiness = 66f + 6f * rank;
                    Rooms("cafe", "gym"); if (rank >= 0.5f) Rooms("showers", "storage");
                    Floor("bench", "bench", "room.plant", "room.plant", "room.vending.drinks", "room.water");
                    b.Baskets = 2;
                    b.Staff.Add((StaffJob.Reception, 1, 2)); b.Staff.Add((StaffJob.Cafe, 1, 2)); b.Staff.Add((StaffJob.Cleaner, 1, 2)); b.Staff.Add((StaffJob.Maintenance, 1, 2));
                    b.Coaches.Add((CoachRole.Club, 2));
                    break;
                case ClubTier.National:
                    b.Level = 4; b.Tables = small ? 2 : d.size == HallSize.Large ? 8 : 4;
                    b.TableId = rank < 0.4f ? "table_training" : "table_competition"; b.Courts = true;
                    b.Full = 0.8f + 0.08f * rank; b.Competitive = 0.25f; b.Happiness = 72f + 6f * rank;
                    Rooms("cafe", "gym", "showers", "physio", "office", "storage", "staffroom");
                    Floor("lounge", "bench", "bench", "room.scoreboard", "room.vending.drinks", "room.vending.snacks", "room.water", "room.proshop", "room.plant", "room.plant");
                    b.Baskets = 5; b.Robots = 2;
                    b.Staff.Add((StaffJob.Reception, 1, 3)); b.Staff.Add((StaffJob.Cafe, 2, 3)); b.Staff.Add((StaffJob.Cleaner, 2, 3)); b.Staff.Add((StaffJob.Physio, 1, 3)); b.Staff.Add((StaffJob.Maintenance, 2, 3));
                    b.Coaches.Add((CoachRole.Club, 3)); b.Coaches.Add((CoachRole.Performance, 3));
                    break;
                default:
                    bool crown = d.tier == ClubTier.Crown;
                    b.Level = 5; b.Tables = crown ? 12 : 9; b.TableId = "table_competition"; b.Courts = true;
                    b.Full = crown ? 0.85f : 0.85f + 0.06f * rank; b.Competitive = crown ? 0.4f : 0.3f; b.Happiness = crown ? 92f : 78f + 6f * rank;
                    if (crown) Rooms("crown.spa", "crown.studio", "crown.robots", "crown.academy"); // its own rooms get the best places
                    Rooms("tournament", "staffroom", "cafe", "gym", "showers", "physio", "office", "storage");
                    if (crown) Floor("room.crown.ledwall", "room.crown.sculpture", "room.crown.ballchair", "room.crown.ballchair"); // the best places
                    Floor("lounge", "lounge", "bench", "bench", "room.scoreboard", "room.umpire", "room.trophies", "room.vending.drinks", "room.vending.snacks",
                          "room.water", "room.proshop", "room.plant", "room.plant", "room.plant");
                    b.Baskets = b.Tables; b.Robots = crown ? 6 : 4;
                    int s = crown ? 5 : 4;
                    b.Staff.Add((StaffJob.Reception, 2, s)); b.Staff.Add((StaffJob.Cafe, 2, s)); b.Staff.Add((StaffJob.Cleaner, 2, s)); b.Staff.Add((StaffJob.Physio, 1, s)); b.Staff.Add((StaffJob.Maintenance, 3, s));
                    b.Coaches.Add((CoachRole.Club, s)); b.Coaches.Add((CoachRole.Club, s)); b.Coaches.Add((CoachRole.Performance, s));
                    if (crown) for (int i = 0; i < 3; i++) b.Coaches.Add((CoachRole.Club, s)); // 12 tables of members
                    break;
            }
            return b;
        }

        /// <summary>A quick estimate for the map (the hall isn't built): tables × members per table × how full it is.</summary>
        public static int EstimatedMembers(ClubBlueprint b, FacilityDefinition def)
        {
            if (def == null || def.levels == null || def.levels.Count == 0) return 0;
            return Mathf.RoundToInt(b.Tables * def.levels[Mathf.Clamp(b.Level, 1, def.levels.Count) - 1].membersPerTable * b.Full);
        }

        /// <summary>Furnishes an empty hall. Items this game's catalogue doesn't have, or that don't fit, are left out.</summary>
        public static void Furnish(FacilityState f, ClubBlueprint b, Func<string, EquipmentDefinition> lookup)
        {
            var purse = new Ledger(1000000000);
            EquipmentDefinition Item(string id) => lookup?.Invoke(id) ?? f.RoomRules.FindItem(id);
            f.SetClubLevel(b.Level);
            f.IgnoreShopLock = true; // SHOP-001: the computer's clubs are not bound to the player's shop
            var table = Item(b.TableId) ?? Item(CourtKitLayout.TableId);
            var separator = b.Courts ? Item(CourtKitLayout.SeparatorId) : null;
            // KI-205: rooms moved from the entrance to the hall's other sides bring doors there: a narrower forecourt before a table is lost.
            var empty = f.CaptureLayout();
            for (int margin = Forecourt; margin >= 0; margin--)
            {
                if (margin < Forecourt) f.RestoreLayout(empty, lookup);
                int rooms = 0;
                foreach (var id in b.Rooms) if (BuildRoom(f, f.RoomRules.FindTemplate(id), margin, purse, lookup)) rooms++;
                if (table == null) break;
                Tables(f, b, table, separator);
                if (rooms == b.Rooms.Count && f.Tables >= b.Tables) break;
            }
            foreach (var lay in f.RoomLayouts)
                foreach (var r in lay.Rooms)
                    f.TrySetRoomFinish(r.Id, r.Floor, b.WallColour % Math.Max(1, f.RoomRules.wallColours), purse, out _);
            Addons(f, Item("ball_robot"), b.Robots);
            Addons(f, Item("court_basket"), b.Baskets);
            foreach (var id in b.Floor) { var d = Item(id); if (d != null && !d.onWall) AgainstWall(f, d); }
            f.IgnoreShopLock = false;
            f.OpenAsClub(b.Full, b.Competitive, b.Happiness);
        }

        /// <summary>First free place on the plots where the ready-made room fits and people can walk in.</summary>
        static bool BuildRoom(FacilityState f, RoomTemplate t, int margin, Ledger purse, Func<string, EquipmentDefinition> lookup)
        {
            if (t == null) return false;
            var working = new List<(RoomLayout zone, int room)>(); // in every plot: a room next door can close a street door too
            foreach (var z in f.PlotLayouts) foreach (var r in z.Rooms) if (z.Status(r).Works) working.Add((z, r.Id));
            foreach (var zone in f.PlotLayouts)
            {
                var paths = StreetPaths(zone, margin);
                for (int rot = 0; rot < 2; rot++)
                {
                    int w = t.WidthFor(rot), d = t.DepthFor(rot);
                    for (int y = 0; y + d <= zone.Plot.depth; y++)
                        for (int x = 0; x + w <= zone.Plot.width; x++)
                        {
                            if (paths.Exists(p => p.Overlaps(new GridRect(x, y, w, d)))) continue; // never in front of the way in from the street
                            if (!RoomTemplates.LikelyWayIn(zone, x, y, w, d)) continue;
                            if (!RoomTemplates.Plan(f, zone, t, x, y, rot, purse).Ok) continue;
                            var before = f.CaptureLayout();
                            if (!RoomTemplates.TryBuild(f, zone, t, x, y, rot, purse, lookup, out var room, out bool wayIn, out _)) continue;
                            Finish(zone);
                            if (wayIn && zone.Status(room).Works && working.TrueForAll(x => x.zone.Find(x.room) is Room old && x.zone.Status(old).Works)) return true;
                            f.RestoreLayout(before, lookup); // as if it was never tried
                        }
                }
            }
            return false;
        }

        /// <summary>KI-205: ground kept free on each side of the way in from the street (m), so the entrance is seen from outside.</summary>
        internal const int Forecourt = 2;

        /// <summary>The ground from every outside door to the edge of the plot (and <paramref name="margin"/> m beside it): it stays free.</summary>
        internal static List<GridRect> StreetPaths(RoomLayout zone, int margin = 0)
        {
            var list = new List<GridRect>();
            foreach (var o in zone.Openings)
            {
                if (!zone.LeadsOutside(o)) continue;
                // An opening at X lies between the cells X - 1 and X: outside is the side without a room.
                bool before = zone.RoomAt(o.X, o.Y) != null;
                int from = o.Vertical ? o.Y : o.X, to = from + o.Length, across = o.Vertical ? zone.Plot.depth : zone.Plot.width;
                from = Math.Max(0, from - margin); to = Math.Min(across, to + margin);
                if (o.Vertical) list.Add(before ? new GridRect(0, from, o.X, to - from) : new GridRect(o.X, from, zone.Plot.width - o.X, to - from));
                else list.Add(before ? new GridRect(from, 0, to - from, o.Y) : new GridRect(from, o.Y, to - from, zone.Plot.depth - o.Y));
            }
            return list;
        }

        static void Finish(RoomLayout zone)
        {
            for (int i = 0; i < 200; i++)
            {
                bool busy = false;
                foreach (var w in zone.Walls) if (!w.IsBuilt) { busy = true; break; }
                foreach (var r in zone.Rooms) if (!r.IsBuilt) busy = true;
                if (!busy) return;
                zone.AdvanceDay();
            }
        }

        /// <summary>Courts in rows (separators around each), or plain tables with their full playing space.</summary>
        static void Tables(FacilityState f, ClubBlueprint b, EquipmentDefinition table, EquipmentDefinition separator)
        {
            var lay = f.Layout;
            int left = b.Tables;
            if (separator != null)
            {
                var best = Courts(f, b.Tables, out int turn);
                foreach (var s in best)
                {
                    if (left <= 0) break;
                    foreach (var p in CourtKitLayout.Expand(s.x, s.y, turn))
                    {
                        bool isTable = p.equipmentId == CourtKitLayout.TableId;
                        lay.TryPlace(isTable ? table : separator, p.x, p.y, p.rotation, out _, out _, isTable ? b.TableColour : 0);
                    }
                    left--;
                }
            }
            foreach (bool mustReach in new[] { true, false }) // a table nobody can walk to only when nothing else fits
                foreach (var tier in new[] { SpaceTier.Optimal, SpaceTier.Medium })
                    for (int rot = 0; rot < 2; rot++)
                        for (int y = 0; y < lay.Depth && left > 0; y++)
                            for (int x = 0; x < lay.Width && left > 0; x++)
                            {
                                if (lay.Check(table, x, y, rot) != PlacementError.None || lay.SpaceTierAt(table, x, y, rot) < tier || lay.PreviewDowngrades(table, x, y, rot) > 0) continue;
                                if (mustReach && !new Walk(f).Reaches(table.FootprintFor(rot), x, y)) continue;
                                if (lay.TryPlace(table, x, y, rot, out _, out _, b.TableColour)) left--;
                            }
        }

        /// <summary>
        /// Where the courts go: as many as wanted, every one with a way in, with the widest aisles that leave. A court's
        /// openings are in its short ends, so the aisle that counts is the one between those.
        /// </summary>
        static List<Vector2Int> Courts(FacilityState f, int wanted, out int turn)
        {
            var lay = f.Layout;
            var walk = new Walk(f);
            var best = new List<Vector2Int>(); turn = 0;
            int bestScore = -1;
            for (int rot = 0; rot < 2; rot++)
            {
                int w = rot == 0 ? CourtKitLayout.KitWidth : CourtKitLayout.KitDepth, d = rot == 0 ? CourtKitLayout.KitDepth : CourtKitLayout.KitWidth;
                int maxX = lay.Width - w, maxY = lay.Depth - d;
                if (maxX < 0 || maxY < 0) continue;
                var free = new bool[maxX + 1, maxY + 1];
                for (int y = 0; y <= maxY; y++) for (int x = 0; x <= maxX; x++) free[x, y] = lay.Check(new GridRect(x, y, w, d)) == PlacementError.None;
                foreach (int aisle in new[] { 5, 4, 3, 2, 1, 0 })
                    foreach (int side in new[] { 2, 0 }) // half a metre is no aisle: it is worth more at the walls
                        for (int o1 = 0; o1 <= 5; o1++)
                            for (int o2 = 0; o2 <= 3; o2++)
                            {
                                int gx = rot == 0 ? aisle : side, gy = rot == 0 ? side : aisle, ox = rot == 0 ? o1 : o2, oy = rot == 0 ? o2 : o1;
                                var spots = new List<Vector2Int>();
                                for (int y = oy; y <= maxY && spots.Count < wanted; y++)
                                    for (int x = ox; x <= maxX && spots.Count < wanted; x++)
                                    {
                                        if (!free[x, y]) continue;
                                        bool clash = false;
                                        foreach (var o in spots) if (x < o.x + w + gx && o.x < x + w + gx && y < o.y + d + gy && o.y < y + d + gy) { clash = true; break; }
                                        if (!clash) spots.Add(new Vector2Int(x, y));
                                    }
                                // Best possible for this many courts: all of them reached. Skip the walk when that can't win.
                                int bonus = Math.Min(aisle, 4) * 4 + side * 2 + Math.Min(o1, 3) + Math.Min(o2, 2);
                                if (spots.Count * 1000 + bonus <= bestScore) continue;
                                int score = walk.CourtsReached(spots, rot) * 1000 + bonus;
                                if (score > bestScore) { bestScore = score; best = spots; turn = rot; }
                            }
            }
            return best;
        }

        /// <summary>
        /// Can people (1 m wide, on the 0.5 m grid) walk from the club's entrance to a place in the hall? What stands in the
        /// hall when it is made is in the way; more can be tried on top.
        /// </summary>
        internal sealed class Walk
        {
            readonly FacilityState _f;
            readonly HallLayout _lay;
            readonly int _w, _d;
            readonly bool[,] _solid, _trial, _seen;
            readonly Queue<Vector2Int> _queue = new Queue<Vector2Int>();
            readonly List<GridRect> _from = new List<GridRect>(), _doors = new List<GridRect>();

            public Walk(FacilityState f)
            {
                _f = f; _lay = f.Layout; _w = _lay.Width; _d = _lay.Depth;
                _solid = new bool[_w, _d]; _trial = new bool[_w, _d]; _seen = new bool[_w, _d];
                foreach (var i in _lay.Items) if (!i.Definition.onWall) Fill(_solid, i.Rect);
                foreach (var plot in f.PlotLayouts)
                    foreach (var o in plot.Openings)
                        if (plot.LeadsToHall(o)) (plot == f.Rooms ? _from : _doors).Add(f.HallFrontOf(plot, o));
                if (_from.Count == 0) { _from.AddRange(_doors); _doors.Clear(); }
            }

            void Fill(bool[,] cells, GridRect r)
            {
                for (int y = Math.Max(0, r.y); y < Math.Min(_d, r.YMax); y++) for (int x = Math.Max(0, r.x); x < Math.Min(_w, r.XMax); x++) cells[x, y] = true;
            }

            bool Stand(int x, int y) => x >= 0 && y >= 0 && x + 1 < _w && y + 1 < _d && !_trial[x, y] && !_trial[x + 1, y] && !_trial[x, y + 1] && !_trial[x + 1, y + 1];
            void Step(int x, int y) { if (Stand(x, y) && !_seen[x, y]) { _seen[x, y] = true; _queue.Enqueue(new Vector2Int(x, y)); } }

            void Flood()
            {
                Array.Clear(_seen, 0, _seen.Length);
                foreach (var r in _from) for (int y = r.y; y < r.YMax - 1; y++) for (int x = r.x; x < r.XMax - 1; x++) Step(x, y);
                while (_queue.Count > 0) { var c = _queue.Dequeue(); Step(c.x + 1, c.y); Step(c.x - 1, c.y); Step(c.x, c.y + 1); Step(c.x, c.y - 1); }
            }

            bool Any(GridRect r)
            {
                for (int y = r.y; y < r.YMax - 1; y++) for (int x = r.x; x < r.XMax - 1; x++) if (x >= 0 && y >= 0 && x < _w && y < _d && _seen[x, y]) return true;
                return false;
            }

            /// <summary>Both players' places, behind the ends of a table.</summary>
            bool Ends(GridRect t) => t.w >= t.h
                ? Any(new GridRect(t.x - 2, t.y, 2, t.h)) && Any(new GridRect(t.XMax, t.y, 2, t.h))
                : Any(new GridRect(t.x, t.y - 2, t.w, 2)) && Any(new GridRect(t.x, t.YMax, t.w, 2));

            /// <summary>Courts among <paramref name="spots"/> with a way to both ends (0 when they cut off a door).</summary>
            public int CourtsReached(List<Vector2Int> spots, int rot)
            {
                Array.Copy(_solid, _trial, _solid.Length);
                var tables = new List<GridRect>();
                foreach (var s in spots)
                    foreach (var p in CourtKitLayout.Expand(s.x, s.y, rot))
                    {
                        bool table = p.equipmentId == CourtKitLayout.TableId, turned = (p.rotation & 1) == 1;
                        int a = table ? 6 : 3, c = table ? 4 : 1;
                        var r = turned ? new GridRect(p.x, p.y, c, a) : new GridRect(p.x, p.y, a, c);
                        Fill(_trial, r);
                        if (table) tables.Add(r);
                    }
                Flood();
                foreach (var d in _doors) if (!Any(d)) return 0;
                int n = 0;
                foreach (var t in tables) if (Ends(t)) n++;
                return n;
            }

            /// <summary>With one more item of <paramref name="size"/> at (x, y): every table and door still has a way to it.</summary>
            public bool Reaches(Vector2Int size, int x, int y)
            {
                Array.Copy(_solid, _trial, _solid.Length);
                Fill(_trial, new GridRect(x, y, size.x, size.y));
                return Everything();
            }

            /// <summary>Tables nobody can walk to as the hall is now.</summary>
            public int TablesCutOff()
            {
                Array.Copy(_solid, _trial, _solid.Length);
                Flood();
                int n = 0;
                foreach (var i in _lay.Items) if (i.Definition.isTable && !Ends(i.Rect)) n++;
                return n;
            }

            bool Everything()
            {
                Flood();
                foreach (var d in _doors) if (!Any(d)) return false;
                foreach (var i in _lay.Items) if (i.Definition.isTable && !Ends(i.Rect)) return false;
                return true;
            }
        }

        static void Addons(FacilityState f, EquipmentDefinition addon, int count)
        {
            if (addon == null) return;
            foreach (var i in new List<PlacedItem>(f.Layout.Items))
            {
                if (count <= 0) return;
                if (i.Definition.isTable && f.Layout.TrySetAddon(i.Id, addon)) count--;
            }
        }

        /// <summary>The free place nearest to a wall, its back to that wall, that takes no table's playing space and leaves a way to every table and door.</summary>
        static void AgainstWall(FacilityState f, EquipmentDefinition d)
        {
            var lay = f.Layout;
            bool shown = d.roomRole == RoomRole.LedWall; // on the east wall: in view of the camera, beside the widest aisle
            var places = new List<(int score, int x, int y, int r)>();
            for (int r = 0; r < 4; r++)
            {
                var fp = d.FootprintFor(r);
                for (int y = 0; y + fp.y <= lay.Depth; y++)
                    for (int x = 0; x + fp.x <= lay.Width; x++)
                    {
                        // Rotation 0 has its back to the south wall and faces north (as in the ready-made rooms), 1 to the west … 
                        int gap = r == 0 ? y : r == 1 ? x : r == 2 ? lay.Depth - y - fp.y : lay.Width - x - fp.x;
                        if (gap <= 2 && lay.Check(d, x, y, r) == PlacementError.None) places.Add((gap * 100 + Math.Min(x, y) + (shown && r != 3 ? 1000 : 0), x, y, r));
                    }
            }
            places.Sort();
            if (shown && places.Count > 0) // the middle of that wall
                places.Sort((a, c) => (a.score >= 1000 ? 1000 + a.score : Math.Abs(2 * a.y + d.FootprintFor(a.r).y - lay.Depth)).CompareTo(c.score >= 1000 ? 1000 + c.score : Math.Abs(2 * c.y + d.FootprintFor(c.r).y - lay.Depth)));
            var walk = new Walk(f);
            foreach (var p in places)
            {
                if (lay.PreviewDowngrades(d, p.x, p.y, p.r) > 0 || !walk.Reaches(d.FootprintFor(p.r), p.x, p.y)) continue; // never in the way
                lay.TryPlace(d, p.x, p.y, p.r, out _, out _);
                return;
            }
        }
    }
}
