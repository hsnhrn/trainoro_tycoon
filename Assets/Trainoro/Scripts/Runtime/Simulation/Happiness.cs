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

        [Header("Price-sensitive members (HAP-004, KI-020)")]
        [Tooltip("Fee up to this share above fair costs no members by itself (a premium club may charge a little more).")]
        public float priceChurnTolerance = 0.2f;
        [Tooltip("Share of members leaving per day per 100 % above the tolerance, even when happy (1.5× fair = 10.5 %/day).")]
        public float priceChurnRate = 0.35f;
        [Tooltip("Joins × (fair / fee)^this above fair: newcomers compare prices too.")]
        public float joinPriceExponent = 2f;
        [Tooltip("Drop-ins come where people play: at most this many visitors a day plus visitorsPerMember × members.")]
        public float visitorBase = 4f;
        public float visitorsPerMember = 1f;
        [Tooltip("Share of the level's visitor demand that turns up (user 2026-12-02: members are the main income, so a drop-in place earns clearly less than a member place).")]
        public float visitorFill = 0.5f;

        [Header("Equipment condition (ECO-001)")]
        [Tooltip("No penalty while the average table condition is at or above this.")]
        public float conditionFreeAbove = 80f;
        [Tooltip("Happiness target points lost per condition point below the threshold (50 % condition = −15).")]
        public float conditionPenaltyPerPoint = 0.5f;
        [Tooltip("MAINT-006: happiness target points lost per broken table (below 50 %, out of play).")]
        public float brokenTablePenalty = 5f;
        [Tooltip("MAINT-006: points lost per other broken item (machines, furniture: they don't work).")]
        public float brokenItemPenalty = 2f;
        [Tooltip("MAINT-006: at most this many points from broken equipment.")]
        public float brokenPenaltyMax = 20f;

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

        [Header("The manager in walk mode (CAM-003 / CAM-004): a boost on both targets that fades")]
        [Tooltip("Boost points for talking to a member or visitor (once per person per visit).")]
        public float managerChatHappiness = 0.5f;
        [Tooltip("HR-001: happiness target points per task finished at a computer, and the most of them in one day.")]
        public float managerDeskHappiness = 0.5f, managerDeskMaxPerDay = 1f;
        [Tooltip("Boost points for coaching one game at a table.")]
        public float managerCoachHappiness = 1f;
        [Tooltip("The boost never goes above this.")]
        public float managerBoostMax = 4f;
        [Tooltip("Boost points lost per game day (a day is a few real seconds: 0.1 lets a full boost last ~40 days).")]
        public float managerBoostDecayPerDay = 0.1f;
        [Header("Games interrupted (ANIM-004): someone stood in a rally's way and the ball hit them")]
        [Tooltip("Target points lost (members and visitors) for each interrupted game.")]
        public float interruptionPenalty = 2f;
        [Tooltip("The penalty never goes above this.")]
        public float interruptionPenaltyMax = 15f;
        [Tooltip("Penalty points forgiven per game day.")]
        public float interruptionDecayPerDay = 0.2f;
        [Tooltip("Real seconds the manager must stay at a playing table for one coaching session.")]
        public float managerCoachSeconds = 10f;

        [Header("SYS-001 Membership types")]
        public MembershipSettings membership = new MembershipSettings();

        [Header("HAP-007 Club rating")]
        public ClubRatingSettings rating = new ClubRatingSettings();
    }

    /// <summary>Factor scores behind the happiness targets, for the UI and tests.</summary>
    public struct HappinessBreakdown
    {
        public float space, separators, comfort, memberValue, visitorValue;
        /// <summary>SYS-002: share of the day's visits the cleaners keep up with, and the points it gives.</summary>
        public float cleanCover, cleanBonus;
        public float memberTarget, visitorTarget;
        /// <summary>Points club coaches add to the member target (M4).</summary>
        public float coaching;
        /// <summary>Capacity-weighted table condition 0–100 and the points it costs both targets (ECO-001).</summary>
        public float condition, conditionPenalty;
        /// <summary>MAINT-006: broken tables / other items and the points they cost both targets.</summary>
        public int brokenTables, brokenItems;
        public float brokenPenalty;
        /// <summary>Court time 0–100 (100 = no one waits), its penalty on the member target, and the numbers behind it (HAP-006).</summary>
        public float courtTime, courtTimePenalty, overflowShare;
        public int overflow, waitingPlaces;
        /// <summary>Capacity-weighted share of table zone perimeters that is enclosed (0–1).</summary>
        public float separatorCoverage;
        public int optimalTables, mediumTables, smallTables;
        /// <summary>KI-226: tables with no playing space left (a door front, wall or room across it): nobody plays there.</summary>
        public int noSpaceTables;
        public int fairMemberFee, fairVisitPrice;
        /// <summary>ROOM-001: the hall has a plot with rooms; lockers vs lockers needed at peak, the 0–100 score and its penalty.</summary>
        public bool hasRooms, hasChangingRoom;
        public int lockers, lockersNeeded;
        /// <summary>ROOM-003: of <see cref="lockers"/>, the locker banks standing on the hall floor.</summary>
        public int hallLockers;
        public float changing, changingPenalty;
        /// <summary>ROOM-006: café open (its bonus), showers vs showers wanted and their bonus.</summary>
        public bool hasCafe;
        public float cafeBonus;
        public int showers, showersNeeded;
        public float showerBonus;
        /// <summary>ROOM-007: lounge sofas, water coolers and a café TV (counted sofas/coolers and their points).</summary>
        public int loungeSofas, waterCoolers;
        public bool cafeTv;
        public float loungeBonus, waterBonus, tvBonus, trophyBonus, displayBonus, championsBonus;
        /// <summary>DECOR-001: posters, flags, lamps and the fan gallery (members and visitors).</summary>
        public float lookBonus;
        /// <summary>All club items together, as the hall panel shows them.</summary>
        public float ItemsBonus => loungeBonus + waterBonus + tvBonus + trophyBonus + championsBonus + lookBonus;
        /// <summary>CAM-003 / CAM-004: the manager's boost from talking and coaching (points on both targets).</summary>
        public float managerBonus;
        /// <summary>ANIM-004: points both targets lose because games were interrupted by people in the way.</summary>
        public float interruptedPenalty;
    }

    public enum HappinessCause { None, Price, Space, Separators, Comfort, Condition, VisitPrice, CourtTime, Changing, Broken, Interrupted }

    /// <summary>The factor costing members the most happiness, with how much and what to do about it (HAP-003).</summary>
    public struct HappinessProblem
    {
        public HappinessCause cause;
        /// <summary>Points of the member target lost to this cause.</summary>
        public float impact;
        public string advice;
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
        public static HappinessBreakdown Evaluate(HallLayout layout, Func<EquipmentDefinition, int> capacityOf, HappinessSettings s) =>
            Evaluate(new[] { layout }, capacityOf, s);

        /// <summary>BUILD-010: the hall floor and the training rooms together (each table scored on its own grid).</summary>
        public static HappinessBreakdown Evaluate(IEnumerable<HallLayout> layouts, Func<EquipmentDefinition, int> capacityOf, HappinessSettings s)
        {
            var b = new HappinessBreakdown();
            float spaceSum = 0f, coverSum = 0f, comfort = 0f;
            int capSum = 0, tables = 0;
            foreach (var layout in layouts)
            {
            if (layout == null) continue;
            var separators = SeparatorRects(layout);
            foreach (var i in layout.Items)
            {
                var d = i.Definition;
                comfort += i.Comfort; // incl. court add-ons (BUILD-004)
                if (!d.isTable) continue;
                tables++;
                switch (i.Space)
                {
                    case SpaceTier.Optimal: b.optimalTables++; break;
                    case SpaceTier.Medium: b.mediumTables++; break;
                    case SpaceTier.Small: b.smallTables++; break;
                    case SpaceTier.None: if (d.HasPlayZone) b.noSpaceTables++; break;
                }
                int c = Math.Max(1, capacityOf(d));
                capSum += c;
                spaceSum += c * TierScore(i.Space, s);
                coverSum += c * Coverage(layout, i, s, separators);
            }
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

        /// <summary>MAINT-006: broken equipment (below 50 %) annoys members and visitors: points per broken table and item, capped.</summary>
        public static void ApplyBroken(ref HappinessBreakdown b, int tables, int items, HappinessSettings s)
        {
            b.brokenTables = tables;
            b.brokenItems = items;
            b.brokenPenalty = Mathf.Min(s.brokenPenaltyMax, tables * s.brokenTablePenalty + items * s.brokenItemPenalty);
            b.memberTarget = Mathf.Clamp(b.memberTarget - b.brokenPenalty, 0f, 100f);
            b.visitorTarget = Mathf.Clamp(b.visitorTarget - b.brokenPenalty, 0f, 100f);
        }

        /// <summary>Adds the club-coach bonus to the member target only (visitors don't join sessions).</summary>
        public static void ApplyCoaching(ref HappinessBreakdown b, float bonus)
        {
            b.coaching = bonus;
            b.memberTarget = Mathf.Clamp(b.memberTarget + b.coaching, 0f, 100f);
        }

        static readonly HappinessCause[] MemberCauses =
            { HappinessCause.Price, HappinessCause.Space, HappinessCause.Separators, HappinessCause.Comfort, HappinessCause.Condition, HappinessCause.CourtTime, HappinessCause.Changing, HappinessCause.Broken, HappinessCause.Interrupted };

        /// <summary>
        /// ROOM-001: members want a locker at the busiest time (members × peak share). Score = lockers / needed (0 without
        /// a changing room); the member target loses (1 − score) × the changing penalty. Halls without a plot are unaffected.
        /// </summary>
        /// ROOM-003: locker banks on the hall floor (<paramref name="hallLockers"/>) count as well. Without a working changing
        /// room they still help, but people change in the open: the penalty stays at least
        /// <see cref="RoomSettings.hallLockerPenaltyFloor"/> × the full one.
        public static void ApplyRooms(ref HappinessBreakdown b, int members, bool hasChangingRoom, int lockers, RoomSettings r, int hallLockers = 0)
        {
            b.hasRooms = true;
            b.hasChangingRoom = hasChangingRoom;
            hallLockers = Math.Max(0, hallLockers);
            b.hallLockers = hallLockers;
            b.lockers = (hasChangingRoom ? lockers : 0) + hallLockers;
            b.lockersNeeded = (int)Math.Ceiling(Math.Max(0, members) * Mathf.Max(0f, r.changingPeakShare) - 1e-4);
            float share = b.lockersNeeded <= 0 ? (hasChangingRoom || hallLockers > 0 ? 1f : 0f) : Mathf.Clamp01(b.lockers / (float)b.lockersNeeded);
            float missing = 1f - share;
            if (!hasChangingRoom) missing = Mathf.Max(Mathf.Clamp01(r.hallLockerPenaltyFloor), missing);
            b.changing = (1f - missing) * 100f;
            b.changingPenalty = missing * Mathf.Max(0f, r.changingPenalty);
            b.memberTarget = Mathf.Clamp(b.memberTarget - b.changingPenalty, 0f, 100f);
        }

        /// <summary>
        /// ROOM-006: a working café adds its points; showers add up to <see cref="RoomSettings.showerHappiness"/> by the
        /// share of members at the busiest time who find one (a bonus: clubs without showers lose nothing).
        /// </summary>
        public static void ApplyRoomBonuses(ref HappinessBreakdown b, int members, bool hasCafe, int showers, RoomSettings r)
        {
            b.hasCafe = hasCafe;
            b.cafeBonus = hasCafe ? Mathf.Max(0f, r.cafeHappiness) : 0f;
            b.showers = Math.Max(0, showers);
            b.showersNeeded = (int)Math.Ceiling(Math.Max(0, members) * Mathf.Max(0f, r.showerPeakShare) - 1e-4);
            float share = b.showersNeeded <= 0 ? (b.showers > 0 ? 1f : 0f) : Mathf.Clamp01(b.showers / (float)b.showersNeeded);
            b.showerBonus = share * Mathf.Max(0f, r.showerHappiness);
            b.memberTarget = Mathf.Clamp(b.memberTarget + b.cafeBonus + b.showerBonus, 0f, 100f);
        }

        /// <summary>SYS-002: cleaners keep the hall clean: points × the share of the day's visits they keep up with.</summary>
        public static void ApplyCleaning(ref HappinessBreakdown b, float cleanCapacity, float cleanHappiness, int visits)
        {
            b.cleanCover = cleanHappiness <= 0f ? 0f : visits <= 0 ? 1f : Mathf.Clamp01(cleanCapacity / visits);
            b.cleanBonus = b.cleanCover * Mathf.Max(0f, cleanHappiness);
            b.memberTarget = Mathf.Clamp(b.memberTarget + b.cleanBonus, 0f, 100f);
        }

        /// <summary>DECOR-001: a livelier hall pleases members and visitors.</summary>
        public static void ApplyLook(ref HappinessBreakdown b, float points)
        {
            b.lookBonus = Mathf.Max(0f, points);
            b.memberTarget = Mathf.Clamp(b.memberTarget + b.lookBonus, 0f, 100f);
            b.visitorTarget = Mathf.Clamp(b.visitorTarget + b.lookBonus, 0f, 100f);
        }

        /// <summary>ROOM-007: lounge sofas and water coolers add points each, up to their caps; a TV in a working café adds its points.</summary>
        public static void ApplyItemBonuses(ref HappinessBreakdown b, int sofas, int coolers, bool cafeTv, RoomSettings r, bool trophies = false)
        {
            // ROOM-001 step 6: a trophy cabinet in a working tournament hall (members and visitors).
            b.trophyBonus = trophies ? Mathf.Max(0f, r.trophyHappiness) : 0f;
            b.visitorTarget = Mathf.Clamp(b.visitorTarget + b.trophyBonus, 0f, 100f);
            b.loungeSofas = Math.Min(Math.Max(0, sofas), Math.Max(0, r.loungeMaxCounted));
            b.waterCoolers = Math.Min(Math.Max(0, coolers), Math.Max(0, r.waterMaxCounted));
            b.cafeTv = cafeTv;
            b.loungeBonus = b.loungeSofas * Mathf.Max(0f, r.loungeHappiness);
            b.waterBonus = b.waterCoolers * Mathf.Max(0f, r.waterHappiness);
            b.tvBonus = cafeTv ? Mathf.Max(0f, r.tvHappiness) : 0f;
            b.memberTarget = Mathf.Clamp(b.memberTarget + b.loungeBonus + b.waterBonus + b.tvBonus + b.trophyBonus, 0f, 100f);
        }

        /// <summary>SHOP-001: a ball speed display pleases visitors, a champions wall members.</summary>
        public static void ApplyShopItems(ref HappinessBreakdown b, float display, float champions)
        {
            b.displayBonus = Mathf.Max(0f, display);
            b.championsBonus = Mathf.Max(0f, champions);
            b.visitorTarget = Mathf.Clamp(b.visitorTarget + b.displayBonus, 0f, 100f);
            b.memberTarget = Mathf.Clamp(b.memberTarget + b.championsBonus, 0f, 100f);
        }

        /// <summary>
        /// CAM-003 / CAM-004: the manager walked round, talked and coached: the boost (capped at
        /// <see cref="HappinessSettings.managerBoostMax"/>) lifts both targets.
        /// </summary>
        public static void ApplyManagerBoost(ref HappinessBreakdown b, float boost, HappinessSettings s)
        {
            b.managerBonus = Mathf.Clamp(boost, 0f, Mathf.Max(0f, s.managerBoostMax));
            b.memberTarget = Mathf.Clamp(b.memberTarget + b.managerBonus, 0f, 100f);
            b.visitorTarget = Mathf.Clamp(b.visitorTarget + b.managerBonus, 0f, 100f);
        }

        /// <summary>ANIM-004: interrupted games (capped at <see cref="HappinessSettings.interruptionPenaltyMax"/>) lower both targets.</summary>
        public static void ApplyInterruptions(ref HappinessBreakdown b, float points, HappinessSettings s)
        {
            b.interruptedPenalty = Mathf.Clamp(points, 0f, Mathf.Max(0f, s.interruptionPenaltyMax));
            b.memberTarget = Mathf.Clamp(b.memberTarget - b.interruptedPenalty, 0f, 100f);
            b.visitorTarget = Mathf.Clamp(b.visitorTarget - b.interruptedPenalty, 0f, 100f);
        }

        /// <summary>The interruption penalty after one day: <see cref="HappinessSettings.interruptionDecayPerDay"/> less.</summary>
        public static float DecayInterruptions(float points, HappinessSettings s) => Mathf.Max(0f, points - Mathf.Max(0f, s.interruptionDecayPerDay));

        /// <summary>The boost after one day: <see cref="HappinessSettings.managerBoostDecayPerDay"/> less, never below 0.</summary>
        public static float DecayManagerBoost(float boost, HappinessSettings s) => Mathf.Max(0f, boost - Mathf.Max(0f, s.managerBoostDecayPerDay));

        // ---------------------------------------------------------------- Crowding (HAP-006)

        /// <summary>
        /// 100 with nobody above optimal; otherwise 100 − overflow share × (covered 40 … uncovered 100 per 100 %),
        /// blended by the share of waiting members who have a waiting place. Floor 0.
        /// </summary>
        public static float CourtTimeScore(int members, int optimal, int waitingPlaces, CrowdingSettings c)
        {
            int overflow = Math.Max(0, members - optimal);
            if (overflow == 0) return 100f;
            float share = optimal > 0 ? overflow / (float)optimal : 2f;
            float covered = Mathf.Clamp01(waitingPlaces / (float)overflow);
            float perShare = covered * c.coveredPenalty + (1f - covered) * c.uncoveredPenalty;
            return Mathf.Max(0f, 100f - share * perShare);
        }

        /// <summary>Overcrowded members get less court time, so they consider a lower fee fair.</summary>
        public static float CrowdFeeFactor(int members, int optimal, CrowdingSettings c)
        {
            if (members <= optimal || optimal <= 0 || c.courtTimeValueExponent <= 0f) return 1f;
            return Mathf.Pow(optimal / (float)members, c.courtTimeValueExponent);
        }

        /// <summary>Lowers the member target by the court-time shortfall (visitors only use free places, so they don't wait).</summary>
        public static void ApplyCrowding(ref HappinessBreakdown b, int members, int optimal, int waitingPlaces, CrowdingSettings c)
        {
            b.overflow = Math.Max(0, members - optimal);
            b.overflowShare = optimal > 0 ? b.overflow / (float)optimal : (b.overflow > 0 ? 2f : 0f);
            b.waitingPlaces = waitingPlaces;
            b.courtTime = CourtTimeScore(members, optimal, waitingPlaces, c);
            b.courtTimePenalty = (100f - b.courtTime) * c.courtTimeWeight;
            b.memberTarget = Mathf.Clamp(b.memberTarget - b.courtTimePenalty, 0f, 100f);
        }

        /// <summary>
        /// Points of the target lost to one factor: prices only above the fair-price score, space / separators /
        /// comfort from 100, worn tables by their penalty. <see cref="HappinessCause.VisitPrice"/> is the visitor target.
        /// </summary>
        public static float FactorImpact(in HappinessBreakdown b, HappinessCause cause, HappinessSettings s)
        {
            float wsum = s.spaceWeight + s.valueWeight + s.separatorWeight + s.comfortWeight;
            if (wsum <= 0f) wsum = 1f;
            switch (cause)
            {
                case HappinessCause.Price: return s.valueWeight / wsum * Mathf.Max(0f, s.fairPriceScore - b.memberValue);
                case HappinessCause.VisitPrice: return s.valueWeight / wsum * Mathf.Max(0f, s.fairPriceScore - b.visitorValue);
                case HappinessCause.Space: return s.spaceWeight / wsum * (100f - b.space);
                case HappinessCause.Separators: return s.separatorWeight / wsum * (100f - b.separators);
                case HappinessCause.Comfort: return s.comfortWeight / wsum * (100f - b.comfort);
                case HappinessCause.Condition: return b.conditionPenalty;
                case HappinessCause.Broken: return b.brokenPenalty;
                case HappinessCause.Interrupted: return b.interruptedPenalty;
                case HappinessCause.CourtTime: return b.courtTimePenalty;
                case HappinessCause.Changing: return b.changingPenalty;
                default: return 0f;
            }
        }

        public static string FactorName(HappinessCause cause)
        {
            switch (cause)
            {
                case HappinessCause.Price: return "The member fee";
                case HappinessCause.VisitPrice: return "The visit price";
                case HappinessCause.Space: return "Cramped tables";
                case HappinessCause.Separators: return "Open courts";
                case HappinessCause.Comfort: return "Missing benches and baskets";
                case HappinessCause.Condition: return "Worn tables";
                case HappinessCause.Broken: return "Broken equipment";
                case HappinessCause.Interrupted: return "Games interrupted";
                case HappinessCause.CourtTime: return "Waiting for court time";
                case HappinessCause.Changing: return "Changing room";
                default: return "";
            }
        }

        /// <summary>MAINT-006: what the hall panel suggests about broken equipment.</summary>
        public static string BrokenAdvice(int tables, int items)
        {
            string what = tables > 0 && items > 0 ? $"{tables} table{(tables == 1 ? "" : "s")} and {items} other item{(items == 1 ? "" : "s")} are"
                        : tables > 0 ? $"{tables} table{(tables == 1 ? " is" : "s are")}"
                        : $"{items} item{(items == 1 ? " is" : "s are")}";
            return $"{what} broken (below 50%) and out of use: hire maintenance staff, or fix them yourself in walk mode";
        }

        /// <summary>
        /// Biggest avoidable loss in the member target: price above fair (counted from the fair-price score, so a
        /// fair fee is no problem), space, separators and comfort (from 100), and worn tables (the penalty itself).
        /// Returns <see cref="HappinessCause.None"/> when nothing costs at least <paramref name="minImpact"/> points.
        /// </summary>
        public static HappinessProblem Diagnose(HappinessBreakdown b, int memberFee, HappinessSettings s, float minImpact = 2f)
        {
            var best = new HappinessProblem { cause = HappinessCause.None };
            foreach (var c in MemberCauses)
            {
                float impact = FactorImpact(b, c, s);
                if (impact > best.impact && impact >= minImpact) { best.cause = c; best.impact = impact; }
            }

            switch (best.cause)
            {
                case HappinessCause.Price:
                    float pct = b.fairMemberFee > 0 ? (memberFee - b.fairMemberFee) * 100f / b.fairMemberFee : 0f;
                    best.advice = $"Member fee is {pct:0}% above fair (${b.fairMemberFee}): lower it in the Training Hall panel";
                    break;
                case HappinessCause.Space:
                    int cramped = b.mediumTables + b.smallTables;
                    best.advice = $"{cramped} table{(cramped == 1 ? " is" : "s are")} cramped: give them more room (EDIT HALL)";
                    break;
                case HappinessCause.Separators:
                    best.advice = $"Courts are only {b.separatorCoverage * 100f:0}% enclosed: add separators around the tables (SHOP)";
                    break;
                case HappinessCause.Comfort:
                    best.advice = "Too few benches and ball baskets for the tables (SHOP)";
                    break;
                case HappinessCause.Condition:
                    best.advice = $"Tables are worn ({b.condition:0}%): hire maintenance staff in CLUB → Staff, or fix them yourself in walk mode";
                    break;
                case HappinessCause.Broken:
                    best.advice = BrokenAdvice(b.brokenTables, b.brokenItems);
                    break;
                case HappinessCause.Interrupted:
                    best.advice = "People walk into games and get hit by the ball: keep walkways and benches away from the table ends (EDIT HALL)";
                    break;
                case HappinessCause.CourtTime:
                    int uncovered = Math.Max(0, b.overflow - b.waitingPlaces);
                    best.advice = uncovered > 0
                        ? $"{uncovered} waiting member{(uncovered == 1 ? " has" : "s have")} nowhere to wait: add benches or a lounge, or lower the admission limit"
                        : $"Overcrowded: {b.overflow} more members than tables allow. Add tables or lower the admission limit";
                    break;
                case HappinessCause.Changing:
                    best.advice = b.hasChangingRoom
                        ? $"Not enough lockers: {b.lockers} for {b.lockersNeeded} members at busy times. Add locker banks (SHOP → Room furniture)"
                        : b.hallLockers > 0
                            ? "Lockers in the hall, but nowhere to change: build a changing room (EDIT HALL → ROOMS)"
                            : "No changing room that works: a room named Changing room, with lockers and a door (EDIT HALL → ROOMS)";
                    break;
                default:
                    best.advice = null;
                    break;
            }
            return best;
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

        /// <summary>Expected joins (unrounded) — used with a carry when overpricing makes them rare (HAP-004).</summary>
        public static float JoinsExpected(int free, float joinRate, float happiness, HappinessSettings s)
        {
            if (free <= 0) return 0f;
            float factor = Mathf.Clamp((happiness - s.joinThreshold) / Mathf.Max(1f, s.joinRange), 0f, s.maxJoinFactor);
            return Mathf.Min(free, free * joinRate * factor);
        }

        /// <summary>HAP-004: visitors are capped at visitorBase + visitorsPerMember × members (no drop-in crowd in an emptied hall).</summary>
        public static int VisitorCap(int members, HappinessSettings s) =>
            (int)Math.Floor(Mathf.Max(0f, s.visitorBase) + Mathf.Max(0f, s.visitorsPerMember) * Math.Max(0, members) + 1e-4);

        /// <summary>
        /// HAP-004: share of members a fee above fair (beyond the tolerance) loses per day, even in a happy club.
        /// 0 at or below fair × (1 + tolerance).
        /// </summary>
        public static float PriceChurnShare(int fee, int fair, HappinessSettings s)
        {
            if (fair <= 0 || fee <= fair) return 0f;
            float over = fee / (float)fair - 1f - Mathf.Max(0f, s.priceChurnTolerance);
            return over <= 0f ? 0f : Mathf.Clamp01(over * Mathf.Max(0f, s.priceChurnRate));
        }

        /// <summary>HAP-004: joins at a fee above fair are multiplied by (fair / fee)^exponent (1 at or below fair).</summary>
        public static float PriceJoinFactor(int fee, int fair, HappinessSettings s)
        {
            if (fair <= 0 || fee <= fair) return 1f;
            return Mathf.Pow(fair / (float)fee, Mathf.Max(0f, s.joinPriceExponent));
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
