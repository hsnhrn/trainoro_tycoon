using System;

namespace Trainoro.Simulation
{
    /// <summary>SHOP-001 (DR-110): what the shop may sell to this hall. The club's step is shared by all its halls.</summary>
    public sealed partial class FacilityState
    {
        /// <summary>The club's step, passed on by the simulation (1 for a hall without a club: its own level counts).</summary>
        internal int ClubStep { get; set; } = 1;
        /// <summary>PACE-001: the club's wages, to advise only staff who pay off (null for a hall without a club).</summary>
        internal ClubSettings ClubRules { get; set; }
        /// <summary>Furnishing a computer club or drawing shop pictures: nothing is locked.</summary>
        public bool IgnoreShopLock { get; set; }

        public int ShopStep => Math.Max(ClubStep, ShopSteps.Of(this));
        public bool Unlocked(int step) => IgnoreShopLock || ShopStep >= step;
        public bool Unlocked(EquipmentDefinition def) => def != null && Unlocked(def.unlockStep);
        /// <summary>By id; an item this game's catalogue does not have counts as locked.</summary>
        public bool Unlocked(string itemId) => Unlocked(RoomRules.FindItem(itemId));
        public bool Unlocked(RoomType purpose) { var d = RoomRules.Find(purpose); return d != null && Unlocked(d.unlockStep); }

        /// <summary>The one check behind every way to buy: the club's step, and Crown Bay's own things only there.</summary>
        internal bool Sells(int step, bool crownOnly, out string reason)
        {
            reason = crownOnly && !IsCrown ? CrownOnly : Unlocked(step) ? null : ShopSteps.Need(step);
            return reason == null;
        }

        /// <summary>A rating hint that never sends the player to something locked.</summary>
        string HintText(RatingPart p, in HappinessBreakdown b)
        {
            switch (p)
            {
                case RatingPart.Coaches: return CoachHint();
                case RatingPart.Comfort: return Locked("bench", "benches") ?? (Locked("ball_basket", null) != null ? "Add benches (SHOP)" : null);
                case RatingPart.Lounge:
                    return Locked("room.sofa", "the sofa and water cooler") ?? (b.loungeSofas > 0 ? "Add a water cooler (SHOP)" : b.waterCoolers > 0 ? "Add a sofa (SHOP)" : null);
                case RatingPart.Showers: return Locked("room.shower", "showers");
                case RatingPart.Cafe:
                    var cafe = RoomRules.Find(RoomType.Cafe);
                    return cafe != null && !Unlocked(cafe.unlockStep) ? UnlockHint(cafe.unlockStep, "the café") : null;
                default: return null;
            }
        }

        /// <summary>HAP-008: more coaches, or better ones? Null = no club coach yet (the plain text fits).</summary>
        string CoachHint()
        {
            var e = Effects;
            if (e.coachPlaces <= 0) return null;
            if (e.coachPlaces < AdmissionLimit) return $"Your club coaches look after {e.coachPlaces} of {AdmissionLimit} members: hire one more (CLUB → Staff)";
            if (!BetterCoachesLater) return $"You have enough club coaches, but with few stars: replace one with a {e.coachOfferStars}-star club coach (CLUB → Staff)";
            return e.coachMarketStars <= e.coachLowStars
                ? "You have enough club coaches. Better ones come with more reputation"
                : "You have enough club coaches, but with few stars. No better club coach is on offer now: new ones come every week";
        }

        /// <summary>Enough club coaches, and none with more stars is on offer: nothing to do about it today.</summary>
        bool BetterCoachesLater => Effects.coachPlaces > 0 && Effects.coachPlaces >= AdmissionLimit && Effects.coachOfferStars <= Effects.coachLowStars;

        string Locked(string itemId, string what)
        {
            var d = RoomRules.FindItem(itemId);
            return d == null || Unlocked(d.unlockStep) ? null : UnlockHint(d.unlockStep, what);
        }

        static string UnlockHint(int step, string what) => $"Upgrade the hall to level {step} to unlock {what}";

        System.Collections.Generic.List<RatingHint> HintsFor(in HappinessBreakdown b)
        {
            var list = ClubRating.Hints(RatingInputsFor(b), RatingRules);
            for (int i = 0; i < list.Count; i++)
            {
                string text = HintText(list[i].part, b);
                if (text == null) continue;
                var h = list[i]; h.text = text; list[i] = h;
            }
            int coaches = BetterCoachesLater ? list.FindIndex(h => h.part == RatingPart.Coaches) : -1;
            if (coaches >= 0) // "Next" must be something the player can do now
            {
                var later = list[coaches];
                list.RemoveAt(coaches);
                list.Add(later);
            }
            // PACE-001: whoever costs more than their members pay comes after everything bought once.
            var early = list.FindAll(h => TooEarly(h.part, h.points));
            if (early.Count > 0 && early.Count < list.Count) { list.RemoveAll(h => TooEarly(h.part, h.points)); list.AddRange(early); }
            return list;
        }

        HappinessProblem ProblemOf(in HappinessBreakdown b)
        {
            var p = Happiness.Diagnose(b, MemberFee, Rules);
            if (p.cause == HappinessCause.Comfort)
                p.advice = Locked("bench", "benches") ?? (Locked("ball_basket", null) != null ? "Too few benches for the tables (SHOP)" : p.advice);
            else if (p.cause == HappinessCause.CourtTime && b.overflow > b.waitingPlaces && Locked("bench", null) != null)
            {
                int n = b.overflow - b.waitingPlaces;
                p.advice = $"{n} waiting member{(n == 1 ? " has" : "s have")} nowhere to wait: add waiting chairs, or lower the admission limit";
            }
            return p;
        }
    }
}
