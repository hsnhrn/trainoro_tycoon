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
            float fill = Mathf.Clamp01((members + visitorsLastDay * 0.5f) / capacity);
            if (fill <= 0f) return 0;
            float mood = Mathf.Lerp(0.5f, 1.1f, Mathf.Clamp01(memberHappiness / 100f));
            int pairs = Mathf.RoundToInt(tables * 1.25f * fill * mood);
            return Mathf.Clamp(pairs, 1, maxPairs);
        }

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

        /// <summary>Seat positions along a bench (sitting point) and the side people face.</summary>
        public static List<Vector2> BenchSeats(GridRect bench, out Vector2 facing)
        {
            float cs = HallLayout.CellSize;
            var centre = new Vector2((bench.x + bench.w * 0.5f) * cs, (bench.y + bench.h * 0.5f) * cs);
            bool alongX = bench.w >= bench.h;
            float length = (alongX ? bench.w : bench.h) * cs;
            int count = Mathf.Max(1, Mathf.FloorToInt((length - 0.3f) / SeatSpacing));
            var axis = alongX ? Vector2.right : Vector2.up;
            facing = alongX ? Vector2.down : Vector2.left;
            var seats = new List<Vector2>(count);
            float start = -(count - 1) * SeatSpacing * 0.5f;
            for (int i = 0; i < count; i++) seats.Add(centre + axis * (start + i * SeatSpacing));
            return seats;
        }
    }
}
