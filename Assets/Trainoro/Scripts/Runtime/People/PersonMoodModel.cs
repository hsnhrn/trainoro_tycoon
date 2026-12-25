using System;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    public enum MoodRole { Member, Visitor, Squad, ClubCoach, PerformanceCoach, Robot }

    /// <summary>Where a person is right now (decides which reasons can apply).</summary>
    public enum MoodSpot { Walking, Bench, Standing, Table, Beside, Leaving, TurnedAway }

    /// <summary>Which screen fixes the problem (card button).</summary>
    public enum MoodFix { None, HallPanel, Shop, EditHall, Club }

    /// <summary>Tunable thresholds and pacing for personal moods (HAP-005). Lives on <c>ClubLifeDirector</c>.</summary>
    [Serializable]
    public class MoodSettings
    {
        [Tooltip("Seconds on a bench before the wait is called long (red only when the club is overbooked, HAP-006).")]
        public float longWaitSeconds = 40f;
        [Tooltip("Overflow share from which waiting people blame overcrowding (red).")]
        public float overcrowdedShare = 0.3f;
        public float conditionYellow = 80f, conditionRed = 60f;
        [Tooltip("Price above fair (share) for a yellow / red face; below fair by this share = great value.")]
        public float priceYellow = 0.15f, priceRed = 0.40f, greatValue = 0.10f;
        [Tooltip("Own court enclosed less than this share = yellow.")]
        public float enclosureYellow = 0.5f;
        [Tooltip("Seconds between bubbles per face (min, max).")]
        public Vector2 redInterval = new Vector2(6f, 10f), yellowInterval = new Vector2(10f, 18f), greenInterval = new Vector2(15f, 25f);
        public int maxBubbles = 6;
        [Tooltip("Seconds between re-evaluations of one person's reason.")]
        public float tick = 1.5f;
        [Tooltip("Tap radius in density-independent pixels (48 dp ≈ a fingertip).")]
        public float tapRadiusDp = 48f;
        [Tooltip("People who may stand and wait near the door when no table and no bench seat is free.")]
        public int maxStanding = 4;
    }

    /// <summary>Everything about one person's situation that their mood can depend on. Filled by the director.</summary>
    public struct MoodContext
    {
        public MoodRole role;
        public MoodSpot spot;
        public float waitSeconds;
        // own table
        public SpaceTier tier;
        public float coverage, condition, tableQuality;
        public bool coachAtTable;
        // hall / club
        public bool hallHasComfort;
        /// <summary>Price ÷ fair (1 = fair).</summary>
        public float memberPriceRatio, visitPriceRatio;
        public bool quitting, joining;
        public string quitAdvice;
        // squad
        public bool coached, atPotential;
        public string coachName;
        public float gainPerDay;
        // staff / squad contracts
        public int renewInDays, wage, marketWage;
        // club coach
        public int members, coachCapacity;
        /// <summary>Members above optimal ÷ optimal (HAP-006): waiting is a real cost once the club is overbooked.</summary>
        public float overflowShare;
        /// <summary>MAINT-006: tables / other items in the hall that are broken (below 50 %) and out of use.</summary>
        public int brokenTables, brokenItems;
        /// <summary>ANIM-004: someone just walked into this person's game and the ball hit them.</summary>
        public bool interrupted;
        /// <summary>SYS-001: the member's type (-1: not a member) and what members of that type wish for.</summary>
        public int membership;
        public MembershipWish wish;
    }

    /// <summary>The single reason a person shows, plus what fixes it.</summary>
    public struct MoodReason
    {
        public Mood mood;
        public string text;
        public MoodFix fix;
        /// <summary>Happiness factor behind it (None for training, contracts, capacity…).</summary>
        public HappinessCause factor;
        /// <summary>"Why it matters" when the factor isn't a happiness factor (the card computes happiness effects live).</summary>
        public string effect;
        /// <summary>About the person's own spot (beats club-wide reasons at equal weight).</summary>
        public bool personal;
        /// <summary>No bubble (walking, normal leaving).</summary>
        public bool silent;
    }

    /// <summary>
    /// Pure rules for personal moods (HAP-005, Feature_PersonMoods.md): collect every reason that applies to one
    /// person, keep the worst face; among equals the bigger real effect wins, then personal over club-wide.
    /// Every red reason maps to a real cost (happiness factor, lost visits, coaching coverage).
    /// </summary>
    public static class PersonMoodModel
    {
        public static MoodReason Evaluate(in MoodContext c, in HappinessBreakdown b, HappinessSettings hs, MoodSettings s)
        {
            var breakdown = b; // 'in' parameters can't be captured by the local function
            var best = new MoodReason { mood = Mood.Happy, text = null };
            float bestWeight = -1f;
            bool have = false;

            void Consider(Mood mood, string text, MoodFix fix, HappinessCause factor, bool personal, string effect = null, float weight = 0f)
            {
                if (factor != HappinessCause.None) weight = Mathf.Max(weight, Happiness.FactorImpact(breakdown, factor, hs));
                bool better = !have
                    || (int)mood > (int)best.mood
                    || ((int)mood == (int)best.mood && (weight > bestWeight + 0.01f
                        || (Mathf.Abs(weight - bestWeight) <= 0.01f && personal && !best.personal)));
                if (!better) return;
                have = true;
                bestWeight = weight;
                best = new MoodReason { mood = mood, text = text, fix = fix, factor = factor, effect = effect, personal = personal };
            }

            switch (c.role)
            {
                case MoodRole.Member:
                case MoodRole.Visitor:
                    if (c.spot == MoodSpot.Walking) return Silent("On the way to a table");
                    PlayerReasons(c, s, Consider);
                    if (c.spot == MoodSpot.Leaving && !c.quitting && !c.joining) best.silent = true; // finished playing: no bubble
                    break;
                case MoodRole.Squad:
                    if (c.spot == MoodSpot.Walking) return Silent("On the way to training");
                    if (c.spot == MoodSpot.Leaving) return Silent("Training's over for today");
                    if (c.coached)
                        Consider(Mood.Happy, $"Training with {c.coachName}: +{c.gainPerDay:0.00} skill a day", MoodFix.None, HappinessCause.None, true,
                                 "A coach doubles training speed or better");
                    else
                        Consider(Mood.Neutral, "Training alone, we need a coach", MoodFix.Club, HappinessCause.None, true,
                                 $"Training alone: only +{c.gainPerDay:0.00} skill a day", 2f);
                    if (c.atPotential)
                        Consider(Mood.Neutral, "I've stopped improving", MoodFix.Club, HappinessCause.None, true,
                                 "At potential: no more reputation from training", 3f);
                    Contract(c, Consider);
                    break;
                case MoodRole.PerformanceCoach:
                    if (c.spot == MoodSpot.Walking || c.spot == MoodSpot.Leaving) return Silent("On my way");
                    Consider(Mood.Happy, "Working with the squad", MoodFix.None, HappinessCause.None, true);
                    Contract(c, Consider);
                    break;
                case MoodRole.Robot: // REGION-001
                    return Silent(c.spot == MoodSpot.Table ? "Rally in progress. Unforced errors today: 0" : c.spot == MoodSpot.Leaving ? "Returning to dock to charge" : "Walking to a table");
                case MoodRole.ClubCoach:
                    if (c.spot == MoodSpot.Leaving) return Silent("Off home");
                    if (c.members > c.coachCapacity && c.coachCapacity > 0)
                        Consider(Mood.Unhappy, "Too many members for me alone", MoodFix.Club, HappinessCause.None, false,
                                 $"Club coaches cover {c.coachCapacity} of {c.members} members: the rest get no coaching bonus", 4f);
                    else
                        Consider(Mood.Happy, "Good group today", MoodFix.None, HappinessCause.None, false,
                                 "Every member gets the coaching bonus");
                    Contract(c, Consider);
                    break;
            }
            return have ? best : Silent("…");
        }

        delegate void ConsiderFn(Mood mood, string text, MoodFix fix, HappinessCause factor, bool personal, string effect = null, float weight = 0f);

        static void PlayerReasons(in MoodContext c, MoodSettings s, ConsiderFn consider)
        {
            bool visitor = c.role == MoodRole.Visitor;
            switch (c.spot)
            {
                case MoodSpot.Leaving:
                    if (c.quitting)
                        consider(Mood.Unhappy, $"I'm quitting: {c.quitAdvice ?? "this club isn't for me"}", MoodFix.HallPanel, HappinessCause.None, true,
                                 "A member who quits stops paying the fee", 10f);
                    else
                        consider(Mood.Happy, "Good game, see you next time", MoodFix.None, HappinessCause.None, true);
                    return;
                case MoodSpot.TurnedAway:
                    consider(Mood.Unhappy, "Full today, I'll go somewhere else", MoodFix.Shop, HappinessCause.None, true,
                             "Visitors only use free places: a full hall loses visit income", 8f);
                    return;
                case MoodSpot.Standing:
                    consider(Mood.Unhappy, "Nowhere to sit while I wait", MoodFix.Shop, HappinessCause.Comfort, true);
                    break;
                case MoodSpot.Bench:
                    if (c.waitSeconds >= s.longWaitSeconds && c.overflowShare > 0f)
                        consider(Mood.Unhappy, "I've been waiting ages for a table", MoodFix.HallPanel, HappinessCause.CourtTime, true);
                    else if (c.waitSeconds >= s.longWaitSeconds)
                        consider(Mood.Neutral, "I've been waiting ages for a table", MoodFix.Shop, HappinessCause.None, true,
                                 "Busy moment: more tables let more people play at once", 1.5f);
                    else
                        consider(Mood.Neutral, "Waiting for a free table", MoodFix.Shop, HappinessCause.None, true,
                                 "All tables are busy right now", 1f);
                    break;
                case MoodSpot.Table:
                    TableReasons(c, s, consider);
                    break;
            }
            if (c.overflowShare >= s.overcrowdedShare && (c.spot == MoodSpot.Bench || c.spot == MoodSpot.Standing))
                consider(Mood.Unhappy, "Club is overcrowded: I can never get a table", MoodFix.HallPanel, HappinessCause.CourtTime, false);
            // MAINT-006: broken equipment, out of use.
            if (c.brokenTables > 0 && (c.spot == MoodSpot.Bench || c.spot == MoodSpot.Standing))
                consider(Mood.Unhappy, c.brokenTables == 1 ? "A table is broken, so we wait" : "Tables are broken, so we wait", MoodFix.HallPanel, HappinessCause.Broken, false);
            else if (c.brokenItems > 0)
                consider(Mood.Neutral, "Things are broken around here", MoodFix.HallPanel, HappinessCause.Broken, false);
            // SYS-001: what this type of member cares about most (casual: price, café; competitive: coach, tables, court time).
            if (!visitor && c.wish.IsSet && c.spot != MoodSpot.Leaving)
            {
                var wm = c.wish.mood >= 2 ? Mood.Unhappy : c.wish.mood == 1 ? Mood.Neutral : Mood.Happy;
                var wfix = c.wish.needsCoach ? MoodFix.Club : c.wish.needsCafe ? MoodFix.EditHall : c.wish.cause != HappinessCause.None ? MoodFix.HallPanel : MoodFix.None;
                string kind = c.membership == (int)MembershipType.Casual ? "Casual" : "Competitive";
                consider(wm, c.wish.text, wfix, c.wish.cause, true,
                         c.wish.needsCoach ? $"{kind} members want a club coach: without one their happiness drops" :
                         c.wish.needsCafe ? $"{kind} members like a café after their game" : null,
                         wm == Mood.Happy ? 1.5f : 2.5f);
            }
            if (c.joining)
                consider(Mood.Happy, "I'm joining the club!", MoodFix.None, HappinessCause.None, true, "Happy visitors sign up as members", 5f); // a moment: beats every other green

            // Price (club-wide).
            if (visitor)
            {
                if (c.visitPriceRatio - 1f > s.priceYellow)
                    consider(Mood.Unhappy, "Too pricey for a drop-in", MoodFix.HallPanel, HappinessCause.VisitPrice, false);
            }
            else
            {
                float over = c.memberPriceRatio - 1f;
                if (over > s.priceRed)
                    consider(Mood.Unhappy, "Way too expensive for what we get", MoodFix.HallPanel, HappinessCause.Price, false);
                else if (over > s.priceYellow)
                    consider(Mood.Neutral, "The fee is getting expensive", MoodFix.HallPanel, HappinessCause.Price, false);
                else if (-over >= s.greatValue)
                    consider(Mood.Happy, "Great value for money!", MoodFix.None, HappinessCause.None, false, "A fee below fair keeps members happy", 2.5f);
            }
        }

        static void TableReasons(in MoodContext c, MoodSettings s, ConsiderFn consider)
        {
            if (c.interrupted)
                consider(Mood.Unhappy, "Someone walked right into our game!", MoodFix.EditHall, HappinessCause.Interrupted, true, null, 30f); // fresh: beats every other red

            if (c.tier == SpaceTier.Small)
                consider(Mood.Unhappy, "Too cramped to play properly", MoodFix.EditHall, HappinessCause.Space, true);
            else if (c.tier == SpaceTier.Medium)
                consider(Mood.Neutral, "A bit tight here", MoodFix.EditHall, HappinessCause.Space, true);

            if (c.coverage < s.enclosureYellow)
                consider(Mood.Neutral, "Our balls keep rolling into other courts", MoodFix.Shop, HappinessCause.Separators, true);

            if (c.condition < s.conditionRed)
                consider(Mood.Unhappy, "This table is worn out", MoodFix.HallPanel, HappinessCause.Condition, true);
            else if (c.condition < s.conditionYellow)
                consider(Mood.Neutral, "This table is getting worn", MoodFix.HallPanel, HappinessCause.Condition, true);

            if (!c.hallHasComfort)
                consider(Mood.Neutral, "No ball basket, we keep chasing balls", MoodFix.Shop, HappinessCause.Comfort, false);

            if (c.coachAtTable)
                consider(Mood.Happy, "The coach is helping us!", MoodFix.None, HappinessCause.None, true, "Club coaches raise member happiness", 3f);
            if (c.tableQuality > 1.05f)
                consider(Mood.Happy, "Love playing on this table", MoodFix.None, HappinessCause.None, true, "Better tables raise the fair fee", 1f);
            if (c.tier == SpaceTier.Optimal && c.coverage >= 0.8f && c.condition >= s.conditionYellow)
                consider(Mood.Happy, "Great court!", MoodFix.None, HappinessCause.None, true, "Room, separators and a good table", 2f);
        }

        static void Contract(in MoodContext c, ConsiderFn consider)
        {
            if (c.renewInDays >= 0 && c.renewInDays <= 10 && c.marketWage > c.wage)
                consider(Mood.Neutral, $"Contract talks soon: I'll ask for ${c.marketWage}/day", MoodFix.Club, HappinessCause.None, true,
                         $"Wage ${c.wage} → ${c.marketWage} in {c.renewInDays} days", 1f);
        }

        static MoodReason Silent(string text) => new MoodReason { mood = Mood.Neutral, text = text, silent = true, personal = true };
    }
}
