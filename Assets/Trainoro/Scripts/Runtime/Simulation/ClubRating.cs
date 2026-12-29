using System;
using System.Collections.Generic;
using UnityEngine;

namespace Trainoro.Simulation
{
    /// <summary>
    /// HAP-007 (DR-069): how complete the club is, 0–1. A club with everything it needs for a full house rates 100 %
    /// and attracts members up to its admission limit; missing tables space, furniture, staff or rooms keep it smaller.
    /// </summary>
    [Serializable]
    public class ClubRatingSettings
    {
        [Tooltip("Off: members fill up to the admission limit as before (older tests).")]
        public bool enabled = true;
        [Tooltip("Share of the admission limit even a bare club attracts; the rest scales with the rating.")]
        [Range(0f, 1f)] public float baseShare = 0.2f;
        [Tooltip("Share of the members above the rated limit who leave each day (at least 1).")]
        public float excessLeaveRate = 0.1f;

        [Header("Weights (points of the 100 %)")]
        public float space = 15f;
        public float separators = 10f;
        public float comfort = 10f;
        public float condition = 10f;
        public float coaches = 15f;
        public float cleaners = 10f;
        public float lounge = 5f;
        [Header("Only for halls with rooms")]
        public float changing = 10f;
        public float showers = 5f;
        public float cafe = 5f;
        public float reception = 5f;
    }

    public enum RatingPart { Space, Separators, Comfort, Condition, Coaches, Cleaners, Lounge, Changing, Showers, Cafe, Reception }

    /// <summary>What the rating is made of (scores 0–1), for a hall filled to its admission limit.</summary>
    public struct RatingInputs
    {
        public float space, separators, comfort, condition, coaches, cleaners, lounge;
        public bool hasRooms;
        public float changing, showers, cafe, reception;
    }

    /// <summary>One missing piece: the points it would add and what to do.</summary>
    public struct RatingHint
    {
        public RatingPart part;
        public float points;
        public string text;
    }

    public static class ClubRating
    {
        static float Weight(RatingPart p, ClubRatingSettings s)
        {
            switch (p)
            {
                case RatingPart.Space: return s.space;
                case RatingPart.Separators: return s.separators;
                case RatingPart.Comfort: return s.comfort;
                case RatingPart.Condition: return s.condition;
                case RatingPart.Coaches: return s.coaches;
                case RatingPart.Cleaners: return s.cleaners;
                case RatingPart.Lounge: return s.lounge;
                case RatingPart.Changing: return s.changing;
                case RatingPart.Showers: return s.showers;
                case RatingPart.Cafe: return s.cafe;
                default: return s.reception;
            }
        }

        public static float Score(in RatingInputs i, RatingPart p)
        {
            switch (p)
            {
                case RatingPart.Space: return Mathf.Clamp01(i.space);
                case RatingPart.Separators: return Mathf.Clamp01(i.separators);
                case RatingPart.Comfort: return Mathf.Clamp01(i.comfort);
                case RatingPart.Condition: return Mathf.Clamp01(i.condition);
                case RatingPart.Coaches: return Mathf.Clamp01(i.coaches);
                case RatingPart.Cleaners: return Mathf.Clamp01(i.cleaners);
                case RatingPart.Lounge: return Mathf.Clamp01(i.lounge);
                case RatingPart.Changing: return Mathf.Clamp01(i.changing);
                case RatingPart.Showers: return Mathf.Clamp01(i.showers);
                case RatingPart.Cafe: return Mathf.Clamp01(i.cafe);
                default: return Mathf.Clamp01(i.reception);
            }
        }

        static bool Counts(in RatingInputs i, RatingPart p) => i.hasRooms || p < RatingPart.Changing;

        const int Parts = (int)RatingPart.Reception + 1;

        /// <summary>The rating 0–1: weighted scores of the parts that apply to this hall.</summary>
        public static float Evaluate(in RatingInputs i, ClubRatingSettings s)
        {
            float sum = 0f, total = 0f;
            for (int k = 0; k < Parts; k++)
            {
                var p = (RatingPart)k;
                if (!Counts(i, p)) continue;
                float w = Mathf.Max(0f, Weight(p, s));
                total += w;
                sum += w * Score(i, p);
            }
            return total > 0f ? sum / total : 1f;
        }

        /// <summary>Most members the club attracts: admission × (base + (1 − base) × rating), at least 1 with any room.</summary>
        public static int MemberLimit(int admission, float rating, ClubRatingSettings s)
        {
            if (admission <= 0) return 0;
            if (!s.enabled) return admission;
            float share = Mathf.Clamp01(s.baseShare) + (1f - Mathf.Clamp01(s.baseShare)) * Mathf.Clamp01(rating);
            return Math.Max(1, Math.Min(admission, (int)Math.Round(admission * share, MidpointRounding.AwayFromZero)));
        }

        /// <summary>Members above the rated limit who leave today.</summary>
        public static int ExcessLeaves(int members, int limit, ClubRatingSettings s)
        {
            int excess = members - limit;
            if (excess <= 0 || !s.enabled) return 0;
            return Math.Min(excess, Math.Max(1, (int)Math.Ceiling(excess * Mathf.Max(0f, s.excessLeaveRate) - 1e-4)));
        }

        /// <summary>The missing pieces, most rating points first (only those worth at least half a point).</summary>
        public static List<RatingHint> Hints(in RatingInputs i, ClubRatingSettings s)
        {
            var list = new List<RatingHint>();
            float total = 0f;
            for (int k = 0; k < Parts; k++) if (Counts(i, (RatingPart)k)) total += Mathf.Max(0f, Weight((RatingPart)k, s));
            if (total <= 0f) return list;
            for (int k = 0; k < Parts; k++)
            {
                var p = (RatingPart)k;
                if (!Counts(i, p)) continue;
                float pts = Mathf.Max(0f, Weight(p, s)) * (1f - Score(i, p)) / total * 100f;
                if (pts < 0.5f) continue;
                list.Add(new RatingHint { part = p, points = pts, text = HintText(p) });
            }
            list.Sort((a, b) => b.points.CompareTo(a.points));
            return list;
        }

        public static string HintText(RatingPart p)
        {
            switch (p)
            {
                case RatingPart.Space: return "Give tables more space (EDIT HALL)";
                case RatingPart.Separators: return "Put court separators round the tables (SHOP)";
                case RatingPart.Comfort: return "Add benches and ball baskets (SHOP)";
                case RatingPart.Condition: return "Repair worn or broken equipment: FIX in walk mode, or maintenance staff";
                case RatingPart.Coaches: return "Hire club coaches for a full house (CLUB → Staff)";
                case RatingPart.Cleaners: return "Hire cleaners (CLUB → Staff)";
                case RatingPart.Lounge: return "Add a sofa and a water cooler (SHOP)";
                case RatingPart.Changing: return "More lockers / a changing room (ROOMS)";
                case RatingPart.Showers: return "Add showers to a shower room or changing room (ROOMS)";
                case RatingPart.Cafe: return "Open a café (ROOMS)";
                default: return "Staff the reception (CLUB → Staff)";
            }
        }

        public static string PartName(RatingPart p)
        {
            switch (p)
            {
                case RatingPart.Space: return "Table space";
                case RatingPart.Separators: return "Separators";
                case RatingPart.Comfort: return "Benches & baskets";
                case RatingPart.Condition: return "Equipment condition";
                case RatingPart.Coaches: return "Club coaches";
                case RatingPart.Cleaners: return "Cleaners";
                case RatingPart.Lounge: return "Lounge";
                case RatingPart.Changing: return "Changing room";
                case RatingPart.Showers: return "Showers";
                case RatingPart.Cafe: return "Café";
                default: return "Reception staff";
            }
        }
    }
}
