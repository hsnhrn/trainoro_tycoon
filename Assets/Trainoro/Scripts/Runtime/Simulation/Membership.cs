using System;
using UnityEngine;

namespace Trainoro.Simulation
{
    /// <summary>SYS-001: the three kinds of membership. Each pays its own share of the fee and cares about different things.</summary>
    public enum MembershipType { Casual = 0, Regular = 1, Competitive = 2 }

    /// <summary>SYS-001 tuning: fee ratios, what each type cares about, how new members split and when they upgrade (DR-068).</summary>
    [Serializable]
    public class MembershipSettings
    {
        [Header("Fee: share of the base member fee")]
        public float casualFee = 0.7f;
        public float regularFee = 1f;
        public float competitiveFee = 1.5f;

        [Header("New members (shares of the joins, before happiness)")]
        public float casualJoinShare = 0.45f;
        public float regularJoinShare = 0.40f;
        public float competitiveJoinShare = 0.15f;

        [Header("Casual: price and comfort matter more, coaching and worn tables less")]
        [Tooltip("Extra weight on the price score's distance from fair (0.5 = 50 % more sensitive).")]
        public float casualPrice = 0.5f;
        [Tooltip("Extra share of café, showers, lounge and cleaning points.")]
        public float casualComfort = 0.5f;
        [Tooltip("Share of the condition, broken and court-time penalties a casual player shrugs off.")]
        public float casualRelaxed = 0.4f;
        [Tooltip("Share of the coaching points a casual player doesn't value.")]
        public float casualCoaching = 0.5f;

        [Header("Competitive: coaching, good tables and court time matter more, price and comfort less")]
        public float competitivePrice = -0.5f;
        public float competitiveComfort = -0.5f;
        [Tooltip("Extra share of the condition, broken and court-time penalties.")]
        public float competitiveStrict = 0.5f;
        [Tooltip("Extra share of the coaching points.")]
        public float competitiveCoaching = 1f;
        [Tooltip("Points lost when the hall has no club coach at all.")]
        public float competitiveNoCoach = 8f;

        [Header("Price churn by type (HAP-004 share × this)")]
        public float casualPriceChurn = 1.5f;
        public float competitivePriceChurn = 0.5f;

        [Header("Upgrades (members a day)")]
        [Tooltip("Type happiness at or above which members move up a type.")]
        public float upgradeHappiness = 70f;
        [Tooltip("Share of happy casual members who become regulars each day.")]
        public float casualUpgradeRate = 0.02f;
        [Tooltip("Share of happy regulars who turn competitive each day (only with a club coach).")]
        public float regularUpgradeRate = 0.01f;
    }

    /// <summary>A type's own wish or complaint for the person card and walk-mode talk (SYS-001).</summary>
    public struct MembershipWish
    {
        public string text;
        public HappinessCause cause;
        /// <summary>0 happy, 1 neutral, 2 unhappy (same order as the people moods).</summary>
        public int mood;
        public bool needsCoach, needsCafe;
        public bool IsSet => !string.IsNullOrEmpty(text);
    }

    /// <summary>SYS-001: pure maths of the membership types (fees, targets, splits). Easy to test.</summary>
    public static class Membership
    {
        public const int Types = 3;

        public static string Name(MembershipType t) =>
            t == MembershipType.Casual ? "Casual" : t == MembershipType.Competitive ? "Competitive" : "Regular";

        public static float FeeRatio(MembershipType t, MembershipSettings m) =>
            t == MembershipType.Casual ? m.casualFee : t == MembershipType.Competitive ? m.competitiveFee : m.regularFee;

        /// <summary>Daily fee of one member of this type at the base fee.</summary>
        public static int Fee(int baseFee, MembershipType t, MembershipSettings m) =>
            Math.Max(0, (int)Math.Round(baseFee * Math.Max(0f, FeeRatio(t, m)), MidpointRounding.AwayFromZero));

        public static float JoinShare(MembershipType t, MembershipSettings m) =>
            t == MembershipType.Casual ? m.casualJoinShare : t == MembershipType.Competitive ? m.competitiveJoinShare : m.regularJoinShare;

        public static float PriceChurnWeight(MembershipType t, MembershipSettings m) =>
            t == MembershipType.Casual ? m.casualPriceChurn : t == MembershipType.Competitive ? m.competitivePriceChurn : 1f;

        /// <summary>Points the price adds to (or takes from) the member target against a fair price.</summary>
        public static float PricePoints(in HappinessBreakdown b, HappinessSettings s)
        {
            float wsum = s.spaceWeight + s.valueWeight + s.separatorWeight + s.comfortWeight;
            if (wsum <= 0f) wsum = 1f;
            return (b.memberValue - s.fairPriceScore) * s.valueWeight / wsum;
        }

        static float ComfortPoints(in HappinessBreakdown b) =>
            b.cafeBonus + b.showerBonus + b.loungeBonus + b.waterBonus + b.tvBonus + b.cleanBonus;

        static float Penalties(in HappinessBreakdown b) => b.conditionPenalty + b.brokenPenalty + b.courtTimePenalty;

        /// <summary>Happiness target of one type: the hall's member target re-weighted by what this type cares about.</summary>
        public static float Target(in HappinessBreakdown b, MembershipType t, HappinessSettings s, MembershipSettings m)
        {
            float target = b.memberTarget;
            switch (t)
            {
                case MembershipType.Casual:
                    target += m.casualPrice * PricePoints(b, s) + m.casualComfort * ComfortPoints(b)
                              + m.casualRelaxed * Penalties(b) - m.casualCoaching * b.coaching;
                    break;
                case MembershipType.Competitive:
                    target += m.competitivePrice * PricePoints(b, s) + m.competitiveComfort * ComfortPoints(b)
                              - m.competitiveStrict * Penalties(b) + m.competitiveCoaching * b.coaching;
                    if (b.coaching <= 0f) target -= m.competitiveNoCoach;
                    break;
            }
            return Mathf.Clamp(target, 0f, 100f);
        }

        /// <summary>The thing members of this type would most like changed (empty for regulars: they share the hall's reasons).</summary>
        public static MembershipWish Wish(in HappinessBreakdown b, MembershipType t, HappinessSettings s)
        {
            var w = new MembershipWish();
            if (t == MembershipType.Casual)
            {
                float price = PricePoints(b, s);
                if (price <= -3f) { w.text = "Too pricey for a casual player like me"; w.cause = HappinessCause.Price; w.mood = 2; }
                else if (b.hasRooms && !b.hasCafe) { w.text = "A café would be nice after a game"; w.mood = 1; w.needsCafe = true; }
                else if (price < 0f) { w.text = "I only play now and then: the fee adds up"; w.cause = HappinessCause.Price; w.mood = 1; }
            }
            else if (t == MembershipType.Competitive)
            {
                if (b.coaching <= 0f) { w.text = "No club coach: I can't improve here"; w.mood = 2; w.needsCoach = true; }
                else if (b.brokenPenalty + b.conditionPenalty >= 3f)
                { w.text = "These tables are too worn for serious training"; w.cause = b.brokenPenalty >= b.conditionPenalty ? HappinessCause.Broken : HappinessCause.Condition; w.mood = 2; }
                else if (b.courtTimePenalty >= 3f) { w.text = "I need more table time to train properly"; w.cause = HappinessCause.CourtTime; w.mood = 2; }
                else { w.text = "Good coaching here, I'm getting better"; w.mood = 0; }
            }
            return w;
        }

        /// <summary>
        /// Splits <paramref name="total"/> over the types by weight (largest remainder, ties to the lower type),
        /// never giving a type more than its cap when caps are given.
        /// </summary>
        public static void Split(int total, float[] weights, int[] caps, int[] result)
        {
            for (int t = 0; t < Types; t++) result[t] = 0;
            if (total <= 0) return;
            int left = total;
            // A few passes: types that hit their cap give their share to the rest.
            for (int pass = 0; pass < Types && left > 0; pass++)
            {
                float sum = 0f;
                for (int t = 0; t < Types; t++) if (Open(t, caps, result)) sum += Math.Max(0f, weights[t]);
                if (sum <= 0f)
                {
                    // No weight left: fill types in order up to their caps.
                    for (int t = 0; t < Types && left > 0; t++)
                    {
                        int room = caps != null ? caps[t] - result[t] : left;
                        int add = Math.Min(room, left);
                        result[t] += add; left -= add;
                    }
                    return;
                }
                int given = 0;
                var rem = new float[Types];
                for (int t = 0; t < Types; t++)
                {
                    if (!Open(t, caps, result)) { rem[t] = -1f; continue; }
                    float exact = left * Math.Max(0f, weights[t]) / sum;
                    int whole = (int)Math.Floor(exact);
                    if (caps != null) whole = Math.Min(whole, caps[t] - result[t]);
                    result[t] += whole; given += whole;
                    rem[t] = exact - whole;
                }
                left -= given;
                while (left > 0)
                {
                    int best = -1;
                    for (int t = 0; t < Types; t++)
                        if (rem[t] >= 0f && Open(t, caps, result) && weights[t] > 0f && (best < 0 || rem[t] > rem[best] + 1e-6f)) best = t;
                    if (best < 0) break;
                    result[best]++; left--; rem[best] = -1f;
                }
            }
        }

        static bool Open(int t, int[] caps, int[] result) => caps == null || result[t] < caps[t];
    }
}
