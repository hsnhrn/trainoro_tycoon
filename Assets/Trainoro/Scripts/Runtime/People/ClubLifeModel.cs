using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    public enum Mood { Happy, Neutral, Unhappy }

    /// <summary>
    /// Pure rules behind the people in the hall (M3b, "live picture" of the club): how many pairs to show, where
    /// players stand at a table, where people sit on a bench and which mood bubble they show. Positions are hall-local
    /// metres measured from the grid origin (x along grid x, y along grid y).
    /// </summary>
    public static class ClubLifeModel
    {
        public const int MaxPeople = 24;
        /// <summary>Extra figures reserved for coaches and squad players (STAFF-002), on top of members and visitors.</summary>
        public const int MaxStaffShown = 8; // 2 squad sessions × (2 players + coach) + 2 club coaches
        /// <summary>Metres beyond the table footprint's long side where a coach stands (stays inside the small play zone).</summary>
        public const float CoachGap = 0.2f;
        public const float PlayerGap = 0.55f;   // metres between table end and player
        public const float SeatSpacing = 0.7f;  // metres between seats on a bench

        /// <summary>
        /// Pairs that should be in the hall right now: fuller and happier clubs are busier. Can exceed the number of
        /// tables — the extra pairs wait on benches.
        /// </summary>
        public static int DesiredPairs(int tables, int members, int capacity, int visitorsLastDay, float memberHappiness,
                                       int maxPairs = MaxPeople / 2)
        {
            if (tables <= 0 || capacity <= 0) return 0;
            // Up to 2× when the club admits more members than the tables serve (HAP-006): the extra people wait.
            float fill = Mathf.Clamp((members + visitorsLastDay * 0.5f) / capacity, 0f, 2f);
            if (fill <= 0f) return 0;
            float mood = Mathf.Lerp(0.5f, 1.1f, Mathf.Clamp01(memberHappiness / 100f));
            int pairs = Mathf.RoundToInt(tables * 1.25f * fill * mood);
            return Mathf.Clamp(pairs, 1, maxPairs);
        }

        /// <summary>
        /// Squad training sessions to show (STAFF-002): one per two squad players, at most 2. A lone squad player
        /// trains with the performance coach as partner; alone without a coach there is no session.
        /// </summary>
        public static int SquadSessions(int players, bool hasPerformanceCoach)
        {
            if (players <= 0) return 0;
            if (players == 1) return hasPerformanceCoach ? 1 : 0;
            return Mathf.Min(2, players / 2);
        }

        /// <summary>Club coaches walking between member tables (at most 2 so the hall stays readable).</summary>
        public static int VisibleClubCoaches(int clubCoaches) => Mathf.Clamp(clubCoaches, 0, 2);

        /// <summary>Spot beside the middle of the table's long side, <see cref="CoachGap"/> metres out (hall-local metres).</summary>
        public static Vector2 CoachSpot(GridRect table)
        {
            float cs = HallLayout.CellSize;
            var centre = new Vector2((table.x + table.w * 0.5f) * cs, (table.y + table.h * 0.5f) * cs);
            bool alongX = table.w >= table.h;
            float half = (alongX ? table.h : table.w) * cs * 0.5f + CoachGap;
            return centre - (alongX ? Vector2.up : Vector2.right) * half;
        }

        /// <summary>
        /// Up to four places to stand and wait inside the entrance area (HAP-005): its corners, 0.3 m in, leaving the
        /// middle lane free for people walking in and out. Hall-local metres.
        /// </summary>
        public static List<Vector2> StandingSpots(GridRect entrance)
        {
            float cs = HallLayout.CellSize;
            float x0 = entrance.x * cs + 0.4f, x1 = entrance.XMax * cs - 0.4f;
            float y0 = entrance.y * cs + 0.3f, y1 = entrance.YMax * cs - 0.3f;
            return new List<Vector2> { new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y0), new Vector2(x0, y1) };
        }

        /// <summary>Seconds until the next bubble for a face (red most often).</summary>
        public static Vector2 BubbleInterval(Mood mood, MoodSettings s) =>
            mood == Mood.Unhappy ? s.redInterval : mood == Mood.Neutral ? s.yellowInterval : s.greenInterval;

        /// <summary>A bubble may show if under the cap; a red face may also replace the cap's last slot.</summary>
        public static bool MayShowBubble(Mood mood, int visible, int max) => visible < max - 1 || (visible < max && mood == Mood.Unhappy);

        /// <summary>Share of arriving people who are drop-in visitors.</summary>
        public static float VisitorShare(int members, int visitorsLastDay) =>
            members + visitorsLastDay > 0 ? visitorsLastDay / (float)(members + visitorsLastDay) : 0f;

        /// <summary>Mood bubble: unhappy when the club is unhappy or their table is cramped, happy when content and roomy.</summary>
        public static Mood MoodFor(float happiness, SpaceTier tableTier)
        {
            if (happiness < 50f || tableTier == SpaceTier.Small) return Mood.Unhappy;
            if (happiness >= 70f && (tableTier == SpaceTier.Optimal || tableTier == SpaceTier.None)) return Mood.Happy;
            return Mood.Neutral;
        }

        /// <summary>The two player spots beyond the table ends, along the table's long axis.</summary>
        public static void PlaySpots(GridRect table, out Vector2 a, out Vector2 b)
        {
            float cs = HallLayout.CellSize;
            var centre = new Vector2((table.x + table.w * 0.5f) * cs, (table.y + table.h * 0.5f) * cs);
            bool alongX = table.w >= table.h;
            float half = (alongX ? table.w : table.h) * cs * 0.5f + PlayerGap;
            var axis = alongX ? Vector2.right : Vector2.up;
            a = centre - axis * half;
            b = centre + axis * half;
        }

        /// <summary>KI-157: free walking strip kept behind a player: to the player standing back to back, or to a wall.</summary>
        public const float WalkStrip = 0.4f;

        /// <summary>
        /// KI-157: how far behind a player's spot the floor may be blocked for walkers. Normally <paramref name="full"/>; when
        /// another table's player stands behind, facing away, the two share the gap and leave a strip to walk in, or neither
        /// spot could be reached. <paramref name="outward"/> points away from the table (unit length); <paramref name="grow"/>
        /// is what the carve adds on every side, <paramref name="blockHalf"/> half the blocked width with that included.
        /// </summary>
        public static float BlockedBehind(Vector2 spot, Vector2 outward, Vector2 otherSpot, Vector2 otherOutward,
                                          float full, float grow, float blockHalf)
        {
            if (Vector2.Dot(outward, otherOutward) > -0.9f) return full; // not back to back
            var d = otherSpot - spot;
            float gap = Vector2.Dot(d, outward);
            float across = Mathf.Abs(d.x * outward.y - d.y * outward.x);
            if (gap <= 0f || across >= blockHalf * 2f) return full;
            return Mathf.Clamp((gap - WalkStrip) * 0.5f - grow, LeastBehind, full);
        }

        /// <summary>KI-157: the least reach (m, behind the spot): then only the floor in front of the player is blocked.</summary>
        public const float LeastBehind = -0.4f;

        /// <summary>
        /// KI-157: the same with something solid (wall, separator, furniture) <paramref name="distance"/> behind the spot: people
        /// keep <paramref name="grow"/> (their radius) from it, and a strip between it and the blocked floor stays walkable.
        /// </summary>
        public static float BlockedBeforeWall(float distance, float full, float grow) =>
            Mathf.Clamp(distance - grow - WalkStrip - grow, LeastBehind, full);

        /// <summary>Seat positions along a bench (sitting point) and the side people face (unrotated, whole length).</summary>
        public static List<Vector2> BenchSeats(GridRect bench, out Vector2 facing) => BenchSeats(bench, 0, 0f, 0f, 0f, out facing);

        /// <summary>
        /// Seat positions (sitting point, hall metres) on a seat item and the side people face. At rotation 0 the item's
        /// length runs along +X and its front faces −Y (grid down); each quarter turn rotates like the view (yaw +90°).
        /// <paramref name="forward"/> moves the seats towards the front (deep seats: the sitting pose's feet are ~0.2 m in
        /// front of the seat point and must clear the furniture); <paramref name="alongOffset"/> / <paramref name="seatLength"/>
        /// limit the seats to part of the length (sofa next to a TV). 0 = whole length.
        /// </summary>
        public static List<Vector2> BenchSeats(GridRect bench, int rotation, float forward, float alongOffset, float seatLength, out Vector2 facing)
        {
            float cs = HallLayout.CellSize;
            var centre = new Vector2((bench.x + bench.w * 0.5f) * cs, (bench.y + bench.h * 0.5f) * cs);
            int r = ((rotation % 4) + 4) % 4;
            var axis = Turn(Vector2.right, r);
            facing = Turn(Vector2.down, r);
            float length = seatLength > 0f ? seatLength : Mathf.Max(bench.w, bench.h) * cs;
            int count = Mathf.Max(1, Mathf.FloorToInt((length - 0.3f) / SeatSpacing));
            var seats = new List<Vector2>(count);
            float start = alongOffset - (count - 1) * SeatSpacing * 0.5f;
            for (int i = 0; i < count; i++) seats.Add(centre + facing * forward + axis * (start + i * SeatSpacing));
            return seats;
        }

        /// <summary>
        /// The seats of an item on a training floor. KI-183: room furniture (sofa, team bench, ball chair, massage chair) is modelled
        /// facing up the grid (+Z), the hall's own benches down it, so people sat on a sofa looking into its back.
        /// </summary>
        public static List<Vector2> SeatsOf(EquipmentDefinition d, GridRect rect, int rotation, out Vector2 facing) =>
            d.IsRoomItem ? BenchSeats(rect, rotation + 2, d.seatForward, -d.seatAlongOffset, d.seatLength, out facing)
                         : BenchSeats(rect, rotation, d.seatForward, d.seatAlongOffset, d.seatLength, out facing);

        /// <summary>Quarter turns as the view's yaw (+90° about Y): (x, y) → (y, −x) per turn on the hall grid.</summary>
        static Vector2 Turn(Vector2 v, int quarterTurns)
        {
            for (int i = 0; i < quarterTurns; i++) v = new Vector2(v.y, -v.x);
            return v;
        }
    }
}
