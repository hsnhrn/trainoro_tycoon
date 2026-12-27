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
            if (Members >= AdmissionLimit) return null;
            if (PotentialMembers < int.MaxValue && Members >= PotentialMembers)
                return "The area is full: everyone interested has joined. Open a hall elsewhere (REGION).";
            if (Members >= rated)
            {
                var hints = HintsFor(b);
                return hints.Count > 0
                    ? $"Room for {AdmissionLimit}, but the club rating only draws {rated}. Next: {hints[0].text} (+{hints[0].points:0}%)"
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
            var hints = HintsFor(b);
            return hints.Count > 0 ? $"The club only draws {rated}. Next: {hints[0].text} (+{hints[0].points:0}%)" : $"The club only draws {rated}.";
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
