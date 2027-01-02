using System;
using System.Collections.Generic;
using UnityEngine;

namespace Trainoro.Simulation
{
    /// <summary>
    /// HAP-007 (DR-069): the club rating (how complete the club is for a full house) limits how many members join.
    /// </summary>
    public sealed partial class FacilityState
    {
        ClubRatingSettings RatingRules => Rules.rating ?? (Rules.rating = new ClubRatingSettings());

        /// <summary>The scores behind the rating, measured for a hall filled to its admission limit.</summary>
        public RatingInputs RatingInputsFor(in HappinessBreakdown b)
        {
            var hs = Rules;
            int full = Math.Max(1, AdmissionLimit);
            var i = new RatingInputs
            {
                space = b.space / 100f,
                separators = b.separators / 100f,
                comfort = (b.comfort - hs.comfortBase) / Mathf.Max(1f, 100f - hs.comfortBase),
                coaches = Effects.coachCover,
                cleaners = Effects.cleanCapacity / Math.Max(1f, full + LastDayVisitors),
                lounge = (Math.Min(1, b.loungeSofas) + Math.Min(1, b.waterCoolers)) / 2f,
                hasRooms = Rooms != null,
            };
            // Condition: full marks from the happiness free zone (80 %) up, nothing at 50 %; broken tables halve it.
            float cond = Mathf.Clamp01((AverageTableCondition - 50f) / Mathf.Max(1f, hs.conditionFreeAbove - 50f));
            i.condition = BrokenTables > 0 ? cond * 0.5f : cond;
            if (i.hasRooms)
            {
                var r = RoomRules;
                int lockersNeeded = (int)Math.Ceiling(full * Mathf.Max(0f, r.changingPeakShare) - 1e-4);
                int showersNeeded = (int)Math.Ceiling(full * Mathf.Max(0f, r.showerPeakShare) - 1e-4);
                i.changing = lockersNeeded <= 0 ? 1f : b.lockers / (float)lockersNeeded;
                i.showers = showersNeeded <= 0 ? 1f : Showers / (float)showersNeeded;
                i.cafe = HasWorkingRoom(RoomType.Cafe) ? 1f : 0f;
                i.reception = HasWorkingRoom(RoomType.Reception) ? (Effects.staffJoinBonus > 0f ? 1f : 0.5f) : 0f;
            }
            return i;
        }

        /// <summary>Club rating 0–1 (1 = everything a full house needs).</summary>
        public float Rating => ClubRating.Evaluate(RatingInputsFor(EvaluateHappiness()), RatingRules);

        float RatingFrom(in HappinessBreakdown b) => ClubRating.Evaluate(RatingInputsFor(b), RatingRules);

        /// <summary>Most members the club attracts at its rating (≤ the admission limit).</summary>
        public int RatedMemberLimit => ClubRating.MemberLimit(AdmissionLimit, Rating, RatingRules);

        /// <summary>What to add for a higher rating, most points first.</summary>
        public List<RatingHint> RatingHints() => HintsFor(EvaluateHappiness());

        /// <summary>
        /// Why members aren't coming (null when the hall is full or still filling): the rating cap, a full locality,
        /// unhappy members or a high fee. Used by the hall panel and the alert bar.
        /// </summary>
        public string JoinHint()
        {
            var tables = TableTrouble; // MAINT-010: before any other advice
            if (tables.Urgent) return $"{tables.title} {tables.advice}";
            var b = EvaluateHappiness();
            int rated = ClubRating.MemberLimit(AdmissionLimit, RatingFrom(b), RatingRules);
            if (Members >= AdmissionLimit)
                return AdmissionLimit >= Capacity && PotentialMembers > Members && RoomForTable ? "The hall is full. Place another table: room for more members (SHOP)" : null;
            if (PotentialMembers < int.MaxValue && Members >= PotentialMembers)
                return "The area is full: everyone interested has joined. Open a hall elsewhere (REGION).";
            if (Members >= rated)
            {
                string next = NextStep(b);
                return next != null
                    ? $"Room for {AdmissionLimit}, but the club rating only draws {rated}. Next: {next}"
                    : $"Room for {AdmissionLimit}, but the club rating only draws {rated}.";
            }
            if (MemberHappiness < Rules.joinThreshold)
            {
                var p = ProblemOf(b);
                return p.cause != HappinessCause.None && !string.IsNullOrEmpty(p.advice)
                    ? $"Nobody joins an unhappy club: {p.advice}"
                    : "Nobody joins an unhappy club: raise member happiness above 50.";
            }
            if (Happiness.PriceJoinFactor(MemberFee, FairMemberFee, Rules) < 0.5f)
                return $"The fee scares newcomers off: fair is ${FairMemberFee}.";
            return null;
        }

        /// <summary>Members who left yesterday because the club rating draws fewer (not counted unhappy ones).</summary>
        public int LastDayRatingLeft { get; private set; }

        /// <summary>The rating's top hint with the limit, for the alert bar.</summary>
        public string RatingAdvice()
        {
            var b = EvaluateHappiness();
            int rated = ClubRating.MemberLimit(AdmissionLimit, RatingFrom(b), RatingRules);
            string next = NextStep(b);
            return next != null ? $"The club only draws {rated}. Next: {next}" : $"The club only draws {rated}.";
        }

        // ------------------------------------------------ PACE-001: advice that pays off for a club of this size

        /// <summary>
        /// The most useful next step: another table where that brings more members than any furniture, then the rating's hints.
        /// Staff only once the members they bring pay their wage; a club with nothing else to do is told to grow.
        /// </summary>
        string NextStep(in HappinessBreakdown b)
        {
            var hints = HintsFor(b);
            bool useful = hints.Count > 0 && !TooEarly(hints[0].part, hints[0].points) && !(hints[0].part == RatingPart.Coaches && BetterCoachesLater);
            if (MembersFromTable(b) > (useful ? MembersFrom(hints[0].points) : 0f) && RoomForTable)
                return "Place another table: room for more members (SHOP)";
            if (!useful && !IsMaxLevel && !IsUpgrading) return "Upgrade the hall: it has what a hall of this size needs";
            return hints.Count > 0 ? $"{hints[0].text} (+{hints[0].points:0}%)" : null;
        }

        /// <summary>The rating's best hint for the hall panel; null while it is only staff the club can't use yet.</summary>
        public string HigherRating()
        {
            var hints = RatingHints();
            return hints.Count == 0 || TooEarly(hints[0].part, hints[0].points) ? null : $"{hints[0].text} (+{hints[0].points:0}%)";
        }

        /// <summary>Members this many rating points would draw, and at most as many as the area still has.</summary>
        float MembersFrom(float points) =>
            Math.Min(AdmissionLimit * (1f - Mathf.Clamp01(RatingRules.baseShare)) * points / 100f, Math.Max(0, PotentialMembers - Members));

        float MembersFromTable(in HappinessBreakdown b)
        {
            foreach (var i in TrainingTables())
                return Math.Min(CapacityOf(i) * ClubRating.MemberLimit(1000, RatingFrom(b), RatingRules) / 1000f, Math.Max(0, PotentialMembers - Members));
            return 0f;
        }

        /// <summary>ECO-010: members another table would bring now; 0 while the hall isn't full for its rating, something else helps more, or there is no good place.</summary>
        public int MembersWithAnotherTable
        {
            get
            {
                if (Members < RatedMemberLimit || TableTrouble.Urgent) return 0;
                var b = EvaluateHappiness();
                float more = MembersFromTable(b);
                var hints = HintsFor(b);
                if (more < 1f || hints.Count > 0 && !TooEarly(hints[0].part, hints[0].points) && MembersFrom(hints[0].points) >= more || !RoomForTable) return 0;
                return Mathf.FloorToInt(more);
            }
        }

        /// <summary>Someone on a wage whose members would not pay for them: good advice for a bigger club, a trap for a small one.</summary>
        bool TooEarly(RatingPart part, float points)
        {
            int wage = LowestWage(part);
            return wage > 0 && MembersFrom(points) * MemberFee < wage;
        }

        /// <summary>A day's wage of the cheapest who could do this part; 0: nobody needs to be hired for it.</summary>
        int LowestWage(RatingPart part)
        {
            switch (part)
            {
                case RatingPart.Coaches: return ClubRules?.clubCoach.WageFor(1) ?? 0;
                case RatingPart.Cleaners: return ClubRules?.staff?.cleaner.WageFor(1) ?? 0;
                case RatingPart.Reception: return ClubRules?.staff?.reception.WageFor(1) ?? 0;
                default: return 0;
            }
        }

        /// <summary>A club coach would bring in at least their wage (the tutorial's tip waits for it).</summary>
        public bool CoachPays
        {
            get
            {
                foreach (var h in RatingHints()) if (h.part == RatingPart.Coaches) return !BetterCoachesLater && !TooEarly(h.part, h.points);
                return false;
            }
        }

        int _tableRoomKey = int.MinValue;
        bool _tableRoom;

        /// <summary>Another table fits with good space round it, without taking any from the others. Looked up once per change in the hall.</summary>
        public bool RoomForTable
        {
            get
            {
                EquipmentDefinition table = null;
                int key = Layout.Items.Count;
                foreach (var i in Layout.Items)
                {
                    key = key * 31 + i.Id * 7919 + i.X * 131 + i.Y * 17 + i.Rotation;
                    if (table == null && i.Definition.isTable && i.Definition.HasPlayZone) table = i.Definition;
                }
                if (table == null) return false;
                if (key == _tableRoomKey) return _tableRoom;
                _tableRoomKey = key;
                for (int turn = 0; turn < 2; turn++)
                    for (int y = 0; y < Layout.Depth; y++)
                        for (int x = 0; x < Layout.Width; x++)
                            if (Layout.SpaceTierAt(table, x, y, turn) >= SpaceTier.Medium && Layout.PreviewDowngrades(table, x, y, turn) == 0) return _tableRoom = true;
                return _tableRoom = false;
            }
        }

        /// <summary>Courts whose sides are closed by separators or walls.</summary>
        public int EnclosedCourts
        {
            get
            {
                int n = 0;
                foreach (var i in Layout.Items)
                    if (i.Definition.isTable && i.Definition.HasPlayZone && Happiness.Coverage(Layout, i, Rules) >= Rules.fullCoverage - 1e-3f) n++;
                return n;
            }
        }

        /// <summary>Members above the rated limit drift away (a few a day). Returns how many left.</summary>
        int RatingLeaves(int rated)
        {
            int n = ClubRating.ExcessLeaves(Members, rated, RatingRules);
            if (n > 0) RemoveEvenly(n);
            LastDayRatingLeft = n;
            return n;
        }
    }
}
