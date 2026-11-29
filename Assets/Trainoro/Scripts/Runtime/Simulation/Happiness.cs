using System;
using System.Collections.Generic;
using UnityEngine;

namespace Trainoro.Simulation
{
    /// <summary>Tunable happiness rules (lives on <see cref="FacilityDefinition"/>). All scores are 0–100.</summary>
    [Serializable]
    public class HappinessSettings
    {
        [Header("Weights (sum ≈ 1)")]
        public float spaceWeight = 0.25f;
        public float valueWeight = 0.35f;
        public float separatorWeight = 0.20f;
        public float comfortWeight = 0.20f;

        [Header("Space score per table tier")]
        public float optimalScore = 100f;
        public float mediumScore = 70f;
        public float smallScore = 40f;

        [Header("Separators")]
        [Tooltip("A separator (or hall wall) this many cells outside a zone edge still encloses it (2 = 1 m).")]
        public int separatorReach = 2;
        [Tooltip("Share of the zone perimeter that counts as fully enclosed (room for an entry gap).")]
        public float fullCoverage = 0.8f;

        [Header("Comfort")]
        public float comfortBase = 40f;
        [Tooltip("Comfort points per table for the full comfort score.")]
        public float comfortPerTable = 1f;

        [Header("Value for money")]
        [Tooltip("Score at exactly the fair price.")]
        public float fairPriceScore = 70f;
        [Tooltip("Score change per 100% price difference (20% cheaper = +30 at 150).")]
        public float priceSensitivity = 150f;
        [Tooltip("Lowest value score. Negative so that a great hall cannot hide a greedy price (2× fair = −80).")]
        public float minValueScore = -100f;

        [Header("Equipment condition (ECO-001)")]
        [Tooltip("No penalty while the average table condition is at or above this.")]
        public float conditionFreeAbove = 80f;
        [Tooltip("Happiness target points lost per condition point below the threshold (50 % condition = −15).")]
        public float conditionPenaltyPerPoint = 0.5f;

        [Header("Dynamics")]
        public float startHappiness = 70f;
        [Range(0.01f, 1f), Tooltip("Share of the gap to the target closed per day.")]
        public float dailyDrift = 0.25f;
        [Tooltip("Nobody joins below this happiness (keep ≥ leaveThreshold so an unhappy club shrinks).")]
        public float joinThreshold = 50f;
        [Tooltip("Happiness above the threshold for the normal join rate (50 + 30 = 80).")]
        public float joinRange = 30f;
        public float maxJoinFactor = 1.5f;
        [Tooltip("Members start leaving below this happiness.")]
        public float leaveThreshold = 50f;
        [Tooltip("Happiness below the threshold at which the maximum leave rate is reached.")]
        public float leaveRange = 30f;
        [Tooltip("Share of members leaving per day at full unhappiness (rounded up: below the threshold someone always leaves).")]
        public float maxLeaveRate = 0.15f;
        [Tooltip("Visitor happiness needed before visitors sign up as members.")]
        public float conversionHappiness = 70f;
        [Tooltip("Share of today's visitors who become members when happy enough.")]
        public float conversionRate = 0.10f;
    }

    /// <summary>Factor scores behind the happiness targets, for the UI and tests.</summary>
    public struct HappinessBreakdown
    {
        public float space, separators, comfort, memberValue, visitorValue;
        public float memberTarget, visitorTarget;
        /// <summary>Points club coaches add to the member target (M4).</summary>
        public float coaching;
        /// <summary>Capacity-weighted table condition 0–100 and the points it costs both targets (ECO-001).</summary>
        public float condition, conditionPenalty;
        /// <summary>Capacity-weighted share of table zone perimeters that is enclosed (0–1).</summary>
        public float separatorCoverage;
        public int optimalTables, mediumTables, smallTables;
        public int fairMemberFee, fairVisitPrice;
    }

    /// <summary>Deterministic happiness maths. Pure functions so the rules are easy to test and tune.</summary>
    public static class Happiness
    {
        public static float TierScore(SpaceTier tier, HappinessSettings s)
        {
            switch (tier)
            {
                case SpaceTier.Optimal: return s.optimalScore;
                case SpaceTier.Medium: return s.mediumScore;
                case SpaceTier.Small: return s.smallScore;
                default: return 0f;
            }
        }

        /// <summary>
        /// 70 at the fair price, higher when cheaper, lower when dearer; clamped to [minValueScore, 100]. It goes
        /// negative far above fair (2× = −80), so overcharging always costs members, even in a perfect hall.
        /// </summary>
        public static float ValueScore(int price, int fair, HappinessSettings s)
        {
            if (fair <= 0) return price <= 0 ? 100f : 0f;
            float r = price / (float)fair;
            return Mathf.Clamp(s.fairPriceScore + (1f - r) * s.priceSensitivity, s.minValueScore, 100f);
        }

        /// <summary>
        /// Share (0–1) of a table's current zone perimeter that has a separator or the hall wall within
        /// <see cref="HappinessSettings.separatorReach"/> cells outside it.
        /// </summary>
        public static float Coverage(HallLayout layout, PlacedItem table, HappinessSettings s, List<GridRect> separators = null)
        {
            var z = table.Zone;
            if (z.IsEmpty) return 0f;
            separators = separators ?? SeparatorRects(layout);
            int reach = Math.Max(1, s.separatorReach);
            int covered = 0, total = 0;
            for (int cx = z.x; cx < z.XMax; cx++)
            {
                total += 2;
                if (SideCovered(layout, separators, cx, z.y, 0, -1, reach)) covered++;
                if (SideCovered(layout, separators, cx, z.YMax - 1, 0, 1, reach)) covered++;
            }
            for (int cy = z.y; cy < z.YMax; cy++)
            {
                total += 2;
                if (SideCovered(layout, separators, z.x, cy, -1, 0, reach)) covered++;
                if (SideCovered(layout, separators, z.XMax - 1, cy, 1, 0, reach)) covered++;
            }
            return total > 0 ? covered / (float)total : 0f;
        }

        static bool SideCovered(HallLayout layout, List<GridRect> separators, int x, int y, int dx, int dy, int reach)
        {
            for (int d = 1; d <= reach; d++)
            {
                int cx = x + dx * d, cy = y + dy * d;
                if (cx < 0 || cy < 0 || cx >= layout.Width || cy >= layout.Depth) return true; // hall wall
                foreach (var r in separators)
                    if (cx >= r.x && cx < r.XMax && cy >= r.y && cy < r.YMax) return true;
            }
            return false;
        }

        static List<GridRect> SeparatorRects(HallLayout layout)
        {
            var list = new List<GridRect>();
            foreach (var i in layout.Items)
                if (i.Definition.category == EquipmentCategory.Separator) list.Add(i.Rect);
            return list;
        }

        /// <summary>Scores everything except value, which needs the prices (see <see cref="FacilityState"/>).</summary>
        public static HappinessBreakdown Evaluate(HallLayout layout, Func<EquipmentDefinition, int> capacityOf, HappinessSettings s)
        {
            var b = new HappinessBreakdown();
            var separators = SeparatorRects(layout);
            float spaceSum = 0f, coverSum = 0f, comfort = 0f;
            int capSum = 0, tables = 0;
            foreach (var i in layout.Items)
            {
                var d = i.Definition;
                comfort += d.comfort;
                if (!d.isTable) continue;
                tables++;
                switch (i.Space)
                {
                    case SpaceTier.Optimal: b.optimalTables++; break;
                    case SpaceTier.Medium: b.mediumTables++; break;
                    case SpaceTier.Small: b.smallTables++; break;
                }
                int c = Math.Max(1, capacityOf(d));
                capSum += c;
                spaceSum += c * TierScore(i.Space, s);
                coverSum += c * Coverage(layout, i, s, separators);
            }
            b.space = capSum > 0 ? spaceSum / capSum : 0f;
            b.separatorCoverage = capSum > 0 ? coverSum / capSum : 0f;
            b.separators = Mathf.Clamp01(b.separatorCoverage / Mathf.Max(0.01f, s.fullCoverage)) * 100f;
            float perTable = tables > 0 ? comfort / (tables * Mathf.Max(0.01f, s.comfortPerTable)) : 0f;
            b.comfort = s.comfortBase + (100f - s.comfortBase) * Mathf.Clamp01(perTable);
            return b;
        }

        /// <summary>Fills value scores and targets once prices are known.</summary>
        public static void ApplyPrices(ref HappinessBreakdown b, int memberFee, int fairMemberFee, int visitPrice, int fairVisitPrice, HappinessSettings s)
        {
            b.fairMemberFee = fairMemberFee;
            b.fairVisitPrice = fairVisitPrice;
            b.memberValue = ValueScore(memberFee, fairMemberFee, s);
            b.visitorValue = ValueScore(visitPrice, fairVisitPrice, s);
            float env = s.spaceWeight * b.space + s.separatorWeight * b.separators + s.comfortWeight * b.comfort;
            float wsum = s.spaceWeight + s.valueWeight + s.separatorWeight + s.comfortWeight;
            if (wsum <= 0f) wsum = 1f;
            b.memberTarget = Mathf.Clamp((env + s.valueWeight * b.memberValue) / wsum, 0f, 100f);
            b.visitorTarget = Mathf.Clamp((env + s.valueWeight * b.visitorValue) / wsum, 0f, 100f);
        }

        /// <summary>Worn tables lower both targets below <see cref="HappinessSettings.conditionFreeAbove"/>.</summary>
        public static void ApplyCondition(ref HappinessBreakdown b, float condition, HappinessSettings s)
        {
            b.condition = condition;
            b.conditionPenalty = Mathf.Max(0f, s.conditionFreeAbove - condition) * s.conditionPenaltyPerPoint;
            b.memberTarget = Mathf.Clamp(b.memberTarget - b.conditionPenalty, 0f, 100f);
            b.visitorTarget = Mathf.Clamp(b.visitorTarget - b.conditionPenalty, 0f, 100f);
        }

        /// <summary>Adds the club-coach bonus to the member target only (visitors don't join sessions).</summary>
        public static void ApplyCoaching(ref HappinessBreakdown b, float bonus)
        {
            b.coaching = Mathf.Max(0f, bonus);
            b.memberTarget = Mathf.Clamp(b.memberTarget + b.coaching, 0f, 100f);
        }

        public static float Drift(float current, float target, HappinessSettings s) =>
            Mathf.Clamp(current + (target - current) * s.dailyDrift, 0f, 100f);

        /// <summary>New members today from free capacity: none below the join threshold, normal rate at threshold + range.</summary>
        public static int Joins(int free, float joinRate, float happiness, HappinessSettings s)
        {
            if (free <= 0) return 0;
            float factor = Mathf.Clamp((happiness - s.joinThreshold) / Mathf.Max(1f, s.joinRange), 0f, s.maxJoinFactor);
            if (factor <= 0f) return 0;
            return Math.Min(free, Math.Max(1, (int)Math.Ceiling(free * joinRate * factor)));
        }

        /// <summary>Members leaving today: none at or above the leave threshold, at least one below it.</summary>
        public static int Leaves(int members, float happiness, HappinessSettings s)
        {
            if (members <= 0 || happiness >= s.leaveThreshold) return 0;
            float share = s.maxLeaveRate * Mathf.Clamp01((s.leaveThreshold - happiness) / Mathf.Max(1f, s.leaveRange));
            return Math.Min(members, Math.Max(1, (int)Math.Ceiling(members * share - 1e-4)));
        }

        /// <summary>Drop-in visitors today, using free table capacity.</summary>
        public static int Visitors(int free, float demand, float visitorHappiness, int visitPrice, int fairVisitPrice)
        {
            if (free <= 0 || demand <= 0f) return 0;
            float mood = Mathf.Clamp(visitorHappiness / 80f, 0f, 1.25f);
            float price = visitPrice <= 0 ? 1.5f : Mathf.Clamp(fairVisitPrice / (float)visitPrice, 0.25f, 1.5f);
            return Math.Min(free, (int)Math.Floor(free * demand * mood * price + 1e-4));
        }

        /// <summary>Visitors who sign up as members today.</summary>
        public static int Conversions(int visitors, float visitorHappiness, int free, HappinessSettings s)
        {
            if (visitors <= 0 || free <= 0 || visitorHappiness < s.conversionHappiness) return 0;
            return Math.Min(free, (int)Math.Floor(visitors * s.conversionRate + 1e-4));
        }
    }
}
