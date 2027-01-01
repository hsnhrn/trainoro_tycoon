using System;
using System.Collections.Generic;

namespace Trainoro.Simulation
{
    /// <summary>WARN-001: where a problem is put right.</summary>
    public enum ProblemFix { None, Rooms, EditHall, Staff, HallPanel }

    /// <summary>WARN-001: one thing in a hall that doesn't work: where it is, what is wrong and how to put it right (English, translated on screen).</summary>
    public sealed class ClubProblem
    {
        /// <summary>The same trouble at the same place keeps its key.</summary>
        public string Key;
        /// <summary>Something can't be used at all (red); false: it works less well than it could (orange).</summary>
        public bool Stops;
        public string Title, What, Fix;
        public ProblemFix Action;
        public FacilityState Hall;
        /// <summary>The place: a door, else an item, else a room; none of them: the whole hall.</summary>
        public RoomLayout Layout;
        public RoomOpening Door;
        public PlacedItem Item;
        public Room Room;
    }

    /// <summary>
    /// WARN-001: everything in a hall that doesn't work, in one list for the warning signs. Only collects what the hall's own
    /// rules say already (room status, table space, wear, staff), so a sign and the game never disagree. What only the walkable floor knows
    /// (<see cref="CutOff"/>, <see cref="RoomCutOff"/>) is added by the view.
    /// </summary>
    public static class ClubProblems
    {
        const string MoveIt = "Tap EDIT HALL, then move or sell it. The floor that must stay free is red.";

        public static List<ClubProblem> Find(ClubSimulation sim, FacilityState hall)
        {
            var list = new List<ClubProblem>();
            if (hall == null) return list;
            foreach (var layout in hall.RoomLayouts)
                foreach (var room in layout.Rooms)
                    if (room.IsBuilt) OfRoom(sim, hall, layout, room, list);
            OfHall(hall, list);
            foreach (var i in hall.Layout.Items) OfItem(hall, null, null, i, list);
            foreach (var layout in hall.RoomLayouts)
                foreach (var room in layout.Rooms)
                    if (room.IsBuilt) foreach (var i in room.Furniture.Items) OfItem(hall, layout, room, i, list);
            var sorted = new List<ClubProblem>();
            var seen = new HashSet<string>(); // a door between two rooms is met twice: the shut side counts
            foreach (var p in list) if (p.Stops && seen.Add(p.Key)) sorted.Add(p);
            foreach (var p in list) if (!p.Stops && seen.Add(p.Key)) sorted.Add(p);
            return sorted;
        }

        // ---------------------------------------------------------------- Rooms

        static void OfRoom(ClubSimulation sim, FacilityState hall, RoomLayout layout, Room room, List<ClubProblem> list)
        {
            var s = layout.Status(room);
            string name = layout.Title(room);
            bool told = false;
            foreach (var o in layout.Openings)
            {
                if (!o.IsDoor || !layout.IsBlocked(o)) continue;
                layout.RoomsOf(o, out var a, out var b);
                if (a != room && b != room) continue;
                told = true;
                bool hallSide = layout.LeadsToHall(o) && layout.HallSideFree != null && !layout.HallSideFree(o);
                int metres = hallSide && !layout.Plot.inHall ? RoomLayout.HallDoorClearDepth : 1;
                list.Add(new ClubProblem
                {
                    Key = $"door:{hall.Id}:{o.Id}", Stops = !s.Reached && room.InUse, Hall = hall, Layout = layout, Room = room, Door = o,
                    Title = s.Reached ? $"Blocked door: {name}" : $"Closed: {name}",
                    What = (s.Reached ? "Nobody can use this door. There is another way in." : "Nobody can get in: the door is blocked.")
                         + $"\nIn the way: {string.Join(" · ", hall.InTheWay(layout, o))}",
                    Fix = $"Keep {metres} m of floor free in front of the door.\n" + (hallSide ? MoveIt : "Tap ROOMS, then move or sell it. The floor that must stay free is red."),
                    Action = hallSide ? ProblemFix.EditHall : ProblemFix.Rooms,
                });
            }
            if (!s.Reached && !told)
            {
                bool behind = s.HasDoor && s.Blocker == null;
                list.Add(OfRoomItself(hall, layout, room, "way", room.InUse, $"Closed: {name}",
                    behind ? "Nobody can get in: no open way leads from the hall to its door." : s.Problems[0],
                    behind ? "Open the closed room in front of it, or give this room its own door to the hall." : "Tap ROOMS and change the door or what stands around it."));
            }
            if (!s.Reached) return; // one thing at a time: the way in comes first

            if (s.Problems.Count > 0)
                list.Add(OfRoomItself(hall, layout, room, "needs", room.InUse, room.InUse ? $"Not in use: {name}" : name, string.Join("\n", s.Problems),
                    room.InUse ? "Tap ROOMS and add what is missing. Furniture is in the SHOP." : "Tap ROOMS and choose what the room is for."));
            foreach (var note in s.Notes)
            {
                var item = s.NoteItems.TryGetValue(note, out int id) ? room.Furniture.Find(id) : null;
                bool useless = note.Contains(" does nothing here: ");
                var p = OfRoomItself(hall, layout, room, $"note:{id}:{(useless ? 0 : 1)}", note == RoomLayout.StandUnreachableNote || note == RoomLayout.TableUnreachableNote,
                    item != null ? item.Definition.displayName : name, note,
                    useless ? "Tap ROOMS. Sell it here and put one where it works." : "Tap ROOMS, then move it or what stands around it. The floor that must stay free is red.");
                p.Item = item;
                list.Add(p);
            }
            if (sim != null && s.Works && !sim.GameOver && hall.Level > 1) // a first hall can't pay for staff yet
            {
                string why = room.Purpose == RoomType.Reception ? "Nobody works at the reception." : room.Purpose == RoomType.Cafe ? "Nobody serves in the café."
                           : room.Purpose == RoomType.Physio && sim.Club.Players.Count > 0 ? "Nobody treats your players." : null;
                var job = room.Purpose == RoomType.Reception ? StaffJob.Reception : room.Purpose == RoomType.Cafe ? StaffJob.Cafe : StaffJob.Physio;
                if (why != null && sim.Club.Staff.Count(hall.Id, job) == 0)
                {
                    var p = OfRoomItself(hall, layout, room, "staff", false, $"No staff: {name}", why, "Hire someone: CLUB → Staff.");
                    p.Action = ProblemFix.Staff;
                    list.Add(p);
                }
            }
        }

        static ClubProblem OfRoomItself(FacilityState hall, RoomLayout layout, Room room, string key, bool stops, string title, string what, string fix) =>
            new ClubProblem { Key = $"room:{hall.Id}:{room.Id}:{key}", Stops = stops, Title = title, What = what, Fix = fix, Action = ProblemFix.Rooms, Hall = hall, Layout = layout, Room = room };

        // ---------------------------------------------------------------- The whole hall

        static void OfHall(FacilityState hall, List<ClubProblem> list)
        {
            foreach (var text in hall.RoomProblems())
            {
                if (text == RoomLayout.NoEntranceProblem && HasRoom(hall, RoomType.Reception)) continue; // that room has its own sign
                list.Add(new ClubProblem { Key = $"hall:{hall.Id}:{text}", Title = hall.DisplayName, What = text, Fix = "Tap EDIT HALL, then ROOMS.", Action = ProblemFix.Rooms, Hall = hall });
            }
            if (hall.OutOfBalls)
                list.Add(new ClubProblem { Key = $"balls:{hall.Id}", Stops = true, Title = "There are no balls left.", What = "Nobody can play.", Fix = "Buy a box in the hall panel.", Action = ProblemFix.HallPanel, Hall = hall });
        }

        static bool HasRoom(FacilityState hall, RoomType purpose)
        {
            foreach (var l in hall.RoomLayouts) foreach (var r in l.Rooms) if (r.Purpose == purpose) return true;
            return false;
        }

        // ---------------------------------------------------------------- Equipment

        static void OfItem(FacilityState hall, RoomLayout layout, Room room, PlacedItem i, List<ClubProblem> list)
        {
            var d = i.Definition;
            bool table = d.isTable && (room == null || room.Purpose != RoomType.TournamentHall); // members train at it
            if (table && d.HasPlayZone && i.Space == SpaceTier.None)
                list.Add(OfItemItself(hall, layout, room, i, "space", true, "Nobody can play at this table",
                    hall.DoorNeedsSpaceOf(i) ? "It has no space: a door needs the floor beside it." : "It has no space: a wall or a room is too close.",
                    hall.DoorNeedsSpaceOf(i) ? "Move the table further away from the door." : "Move the table to where there is more room."));
            if (i.Broken || table && i.Net <= 0f)
            {
                var p = OfItemItself(hall, layout, room, i, "worn", true, $"Out of use: {d.displayName}",
                    i.Broken ? "It is too worn to be used." : "The net is worn through.", i.Broken && !table ? hall.RepairAdvice(i) : hall.TableAdvice(i));
                if (!i.Broken) p.Action = ProblemFix.HallPanel;
                else p.Action = hall.WorkersShort > 0 ? ProblemFix.Staff : ProblemFix.None;
                list.Add(p);
            }
            if (room == null && !d.isTable && d.waitingPlaces <= 0 && d.category != EquipmentCategory.Separator && RoomSettings.ItemWorks(d.roomRole, out var where, out bool floor) && !floor)
                list.Add(OfItemItself(hall, null, null, i, "place", false, d.displayName,
                    $"{RoomLayout.RoleName(d.roomRole)} does nothing here: it works {(hall.Rooms ?? hall.HallRooms)?.WhereItWorks(where, false)}", "Sell it here and put one where it works."));
        }

        static ClubProblem OfItemItself(FacilityState hall, RoomLayout layout, Room room, PlacedItem i, string key, bool stops, string title, string what, string fix) =>
            new ClubProblem
            {
                Key = $"item:{hall.Id}:{room?.Id ?? 0}:{i.Id}:{key}", Stops = stops, Title = title, What = what, Fix = fix,
                Action = room != null ? ProblemFix.Rooms : ProblemFix.EditHall, Hall = hall, Layout = layout, Room = room, Item = i,
            };

        // ---------------------------------------------------------------- Known from the walkable floor only

        /// <summary>There is a place, but nobody can walk to it.</summary>
        public static ClubProblem CutOff(FacilityState hall, Room room, PlacedItem i) =>
            OfItemItself(hall, room != null ? hall.LayoutOf(room.Id) : null, room, i, "way", true, $"Nobody gets here: {i.Definition.displayName}",
                "Nobody can walk to it: something closes the way.", "Leave a gap of 1 m in the separators or furniture around it.");

        /// <summary>The room's own doors are free, but the way to them is closed further off.</summary>
        public static ClubProblem RoomCutOff(FacilityState hall, Room room)
        {
            var layout = hall.LayoutOf(room.Id);
            var p = OfRoomItself(hall, layout, room, "walk", true, $"Nobody gets here: {layout.Title(room)}", "Nobody can walk to its door: something closes the way.",
                "Leave a gap of 1 m in the separators or furniture on the way to the door.");
            p.Action = ProblemFix.EditHall;
            return p;
        }
    }

    public sealed partial class FacilityState
    {
        /// <summary>WARN-001: everything that blocks this door, on both sides ("2 × Separator", "playing space of the club table"); never empty.</summary>
        public List<string> InTheWay(RoomLayout layout, RoomOpening door)
        {
            var names = new List<string>(); var counts = new List<int>();
            void Add(string name) { int k = names.IndexOf(name); if (k < 0) { names.Add(name); counts.Add(1); } else counts[k]++; }
            layout.RoomsOf(door, out var a, out var b);
            foreach (var room in new[] { a, b })
            {
                if (room == null) continue;
                var zone = layout.ClearZone(room, door);
                foreach (var i in room.Furniture.Items)
                    if (!i.Definition.onWall && i.Definition.roomRole != RoomRole.DoorMat && i.Rect.Overlaps(zone)) Add(i.Definition.displayName);
            }
            if (layout.LeadsToHall(door))
            {
                var front = HallFrontOf(layout, door);
                if (!front.IsEmpty)
                    foreach (var i in Layout.Items)
                        if (i.Rect.Overlaps(front)) Add(i.Definition.displayName);
                        else if (i.MinZone.Overlaps(front)) Add($"playing space of the {i.Definition.displayName.ToLowerInvariant()}");
            }
            var list = new List<string>();
            for (int k = 0; k < names.Count; k++) list.Add(counts[k] > 1 ? $"{counts[k]} × {names[k]}" : names[k]);
            if (list.Count == 0) list.Add(layout.BlockerOf(door) ?? "something in front of it in the hall");
            return list;
        }

        /// <summary>WARN-001: a door onto the hall floor takes the playing space of this table.</summary>
        public bool DoorNeedsSpaceOf(PlacedItem table)
        {
            if (RoomOfItem(table) != null) return false;
            foreach (var l in RoomLayouts)
                foreach (var o in l.Openings)
                    if (o.IsDoor && l.LeadsToHall(o)) { var z = HallFrontOf(l, o); if (!z.IsEmpty && z.Overlaps(table.MinZone)) return true; }
            return false;
        }

        /// <summary>WARN-001: what to do about a table that is out of use.</summary>
        public string TableAdvice(PlacedItem table) => AdviceFor(table, StaffKeepUp);

        /// <summary>WARN-001: what to do about other equipment that is out of use.</summary>
        public string RepairAdvice(PlacedItem item) =>
            WornOut(item) ? "It is too old to repair: sell it and buy a new one." : StaffKeepUp ? "Your maintenance staff are on it. You can help in walk mode: FIX is free."
            : "Press FIX in walk mode (free) or hire maintenance staff.";
    }
}
