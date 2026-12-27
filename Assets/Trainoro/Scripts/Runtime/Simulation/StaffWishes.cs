using System.Collections.Generic;

namespace Trainoro.Simulation
{
    /// <summary>
    /// STAFF-003: what a hall's staff of one job would like in their room, most important first (shown when the manager
    /// talks to them, on their card and in CLUB → Staff). Hints only: the effects are in <see cref="StaffSettings"/>.
    /// </summary>
    public static class StaffWishes
    {
        public static List<string> For(FacilityState hall, StaffJob job)
        {
            var wishes = new List<string>();
            if (hall == null) return wishes;
            var purpose = StaffSettings.RoomFor(job);
            if (purpose.HasValue)
            {
                Room room = null; RoomLayout layout = null;
                foreach (var l in hall.RoomLayouts)
                {
                    foreach (var r in l.Rooms)
                        if (r.HasPurpose && r.Purpose == purpose.Value && l.Status(r).Works) { room = r; layout = l; break; }
                    if (room != null) break;
                }
                if (room == null)
                {
                    int step = hall.RoomRules.Find(purpose.Value)?.unlockStep ?? 1;
                    wishes.Add(hall.Unlocked(step) ? $"I've nowhere to work. I need a working {StaffSettings.RoomName(purpose.Value)} here."
                        : $"I've nowhere to work. This hall needs level {step} for a {StaffSettings.RoomName(purpose.Value)}.");
                }
                else
                {
                    bool place = false, chair = false, desk = false;
                    string thing = null;
                    foreach (var i in room.Furniture.Items)
                    {
                        var role = i.Definition.roomRole;
                        if (RoomLayout.NeedsStaffSpace(role))
                        {
                            thing = thing ?? RoomLayout.RoleName(role).ToLowerInvariant();
                            if (RoomLayout.StaffSide(room, i) >= 0) place = true;
                        }
                        if (role == RoomRole.StaffChair) chair = true;
                        if (role == RoomRole.WorkDesk || role == RoomRole.Computer) desk = true;
                    }
                    if (!place) wishes.Add($"There's no space behind or in front of the {thing ?? "counter"} for me to stand.");
                    string who = job == StaffJob.Physio ? "patients" : job == StaffJob.Cafe ? "guests" : "visitors";
                    if (!chair && hall.Unlocked("room.staffchair")) wishes.Add($"A staff chair here would let me sit down between {who}.");
                    if (!desk && (hall.Unlocked("room.worktable.paper") || hall.Unlocked("room.officedesk"))) // SHOP-001: only what the shop sells
                        wishes.Add(job == StaffJob.Physio ? "An office table here would let me keep the treatment notes."
                                 : job == StaffJob.Reception ? "An office table here would let me do the bookings."
                                 : "An office table here would let me do the paperwork.");
                }
            }
            if (!hall.HasWorkingRoom(RoomType.StaffRoom) && !hall.Unlocked(RoomType.StaffRoom)) return wishes;
            if (!hall.HasWorkingRoom(RoomType.StaffRoom))
                wishes.Add("A staff room would give us somewhere to rest (staff work 10 % better).");
            else if (!StaffSettings.StaffKitchen(hall)) // STAFF-004
                wishes.Add("A staff kitchen in the staff room would let us make a coffee on our break (staff work 15 % better).");
            return wishes;
        }

        /// <summary>The first wish, or null.</summary>
        public static string First(FacilityState hall, StaffJob job)
        {
            var w = For(hall, job);
            return w.Count > 0 ? w[0] : null;
        }
    }
}
