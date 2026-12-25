using NUnit.Framework;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>HAP-005: one test per scenario row in Feature_PersonMoods.md, plus priority and honesty rules.</summary>
    public class PersonMoodTests
    {
        static readonly HappinessSettings HS = new HappinessSettings();
        static readonly MoodSettings MS = new MoodSettings();

        /// <summary>A content hall: everything at 100, fair prices.</summary>
        static HappinessBreakdown Good() => new HappinessBreakdown
        {
            space = 100f, separators = 100f, comfort = 100f, memberValue = 70f, visitorValue = 70f, fairMemberFee = 10, fairVisitPrice = 15,
        };

        static MoodContext Player(MoodSpot spot, MoodRole role = MoodRole.Member) => new MoodContext
        {
            role = role, spot = spot, tier = SpaceTier.Optimal, coverage = 1f, condition = 100f, tableQuality = 1f,
            hallHasComfort = true, memberPriceRatio = 1f, visitPriceRatio = 1f, renewInDays = -1,
        };

        static MoodReason Eval(MoodContext c, HappinessBreakdown? b = null) => PersonMoodModel.Evaluate(c, b ?? Good(), HS, MS);

        // ---------------------------------------------------------------- SYS-001 membership types

        [Test]
        public void CompetitiveMember_AtTable_NoCoach_SaysSo_AndPointsToClub()
        {
            var b = Good();
            var c = Player(MoodSpot.Table);
            c.membership = (int)MembershipType.Competitive;
            c.wish = Membership.Wish(b, MembershipType.Competitive, HS);
            var r = Eval(c, b);
            Assert.AreEqual(Mood.Unhappy, r.mood);
            StringAssert.Contains("No club coach", r.text);
            Assert.AreEqual(MoodFix.Club, r.fix);
        }

        // ---------------------------------------------------------------- Waiting

        [Test]
        public void W1_OnBench_ShortWait_Yellow()
        {
            var c = Player(MoodSpot.Bench); c.waitSeconds = 10f;
            var r = Eval(c);
            Assert.AreEqual(Mood.Neutral, r.mood);
            StringAssert.Contains("Waiting for a free table", r.text);
            Assert.AreEqual(MoodFix.Shop, r.fix);
        }

        [Test]
        public void W2_OnBench_LongWait_YellowWhenJustBusy_RedWhenOverbooked()
        {
            var c = Player(MoodSpot.Bench); c.waitSeconds = 60f;
            var r = Eval(c);
            Assert.AreEqual(Mood.Neutral, r.mood, "a busy moment in a club at or below optimal costs nothing");
            StringAssert.Contains("waiting ages", r.text);

            c.overflowShare = 0.2f; // overbooked (HAP-006): waiting now costs court time
            var b = Good(); Happiness.ApplyCrowding(ref b, 12, 10, 0, new CrowdingSettings());
            r = Eval(c, b);
            Assert.AreEqual(Mood.Unhappy, r.mood);
            Assert.AreEqual(HappinessCause.CourtTime, r.factor);
        }

        [Test]
        public void Overcrowded_WaitingPeopleBlameIt()
        {
            var c = Player(MoodSpot.Bench); c.waitSeconds = 5f; c.overflowShare = 0.6f;
            var b = Good(); Happiness.ApplyCrowding(ref b, 16, 10, 4, new CrowdingSettings());
            var r = Eval(c, b);
            Assert.AreEqual(Mood.Unhappy, r.mood);
            StringAssert.Contains("Club is overcrowded", r.text);
            Assert.AreEqual(MoodFix.HallPanel, r.fix);
            c.spot = MoodSpot.Table; // playing people are fine with it for now
            Assert.AreNotEqual("Club is overcrowded: I can never get a table", Eval(c, b).text);
        }

        [Test]
        public void W3_Standing_NoSeat_Red_Comfort()
        {
            var b = Good(); b.comfort = 40f;
            var r = Eval(Player(MoodSpot.Standing), b);
            Assert.AreEqual(Mood.Unhappy, r.mood);
            StringAssert.Contains("Nowhere to sit", r.text);
            Assert.AreEqual(HappinessCause.Comfort, r.factor);
        }

        [Test]
        public void W4_TurnedAway_Red()
        {
            var r = Eval(Player(MoodSpot.TurnedAway, MoodRole.Visitor));
            Assert.AreEqual(Mood.Unhappy, r.mood);
            StringAssert.Contains("Full today", r.text);
            Assert.IsFalse(r.silent);
        }

        // ---------------------------------------------------------------- Playing

        [Test]
        public void P1_GreatCourt_Green()
        {
            var r = Eval(Player(MoodSpot.Table));
            Assert.AreEqual(Mood.Happy, r.mood);
            StringAssert.Contains("Great court", r.text);
        }

        [TestCase(SpaceTier.Medium, Mood.Neutral, "A bit tight")]
        [TestCase(SpaceTier.Small, Mood.Unhappy, "Too cramped")]
        public void P2_P3_Space(SpaceTier tier, Mood mood, string text)
        {
            var c = Player(MoodSpot.Table); c.tier = tier;
            var b = Good(); b.space = tier == SpaceTier.Small ? 40f : 70f;
            var r = Eval(c, b);
            Assert.AreEqual(mood, r.mood);
            StringAssert.Contains(text, r.text);
            Assert.AreEqual(MoodFix.EditHall, r.fix);
        }

        [Test]
        public void P4_OpenCourt_Yellow()
        {
            var c = Player(MoodSpot.Table); c.coverage = 0.3f;
            var r = Eval(c);
            Assert.AreEqual(Mood.Neutral, r.mood);
            StringAssert.Contains("rolling into other courts", r.text);
        }

        [TestCase(70f, Mood.Neutral, "getting worn")]
        [TestCase(40f, Mood.Unhappy, "worn out")]
        public void P5_Condition(float condition, Mood mood, string text)
        {
            var c = Player(MoodSpot.Table); c.condition = condition;
            var r = Eval(c);
            Assert.AreEqual(mood, r.mood);
            StringAssert.Contains(text, r.text);
            Assert.AreEqual(MoodFix.HallPanel, r.fix);
        }

        [Test]
        public void P6_CoachAtTable_BeatsOtherGreens()
        {
            var c = Player(MoodSpot.Table); c.coachAtTable = true;
            StringAssert.Contains("coach is helping", Eval(c).text);
        }

        [Test]
        public void P7_NoComfortAtAll_Yellow()
        {
            var c = Player(MoodSpot.Table); c.hallHasComfort = false;
            var b = Good(); b.comfort = 40f;
            var r = Eval(c, b);
            Assert.AreEqual(Mood.Neutral, r.mood);
            StringAssert.Contains("ball basket", r.text);
        }

        // ---------------------------------------------------------------- Price

        [TestCase(1.2f, Mood.Neutral, "getting expensive")]
        [TestCase(1.6f, Mood.Unhappy, "Way too expensive")]
        [TestCase(0.85f, Mood.Happy, "Great value")]
        public void C1_C2_MemberFee(float ratio, Mood mood, string text)
        {
            var c = Player(MoodSpot.Table); c.memberPriceRatio = ratio; // otherwise a great court
            var b = Good(); b.memberValue = Happiness.ValueScore(Mathf.RoundToInt(10 * ratio), 10, HS);
            var r = Eval(c, b);
            Assert.AreEqual(mood, r.mood);
            StringAssert.Contains(text, r.text);
        }

        [Test]
        public void C3_Visitor_Overpriced_Red_VisitPrice()
        {
            var c = Player(MoodSpot.Table, MoodRole.Visitor); c.visitPriceRatio = 1.3f;
            var b = Good(); b.visitorValue = Happiness.ValueScore(20, 15, HS);
            var r = Eval(c, b);
            Assert.AreEqual(Mood.Unhappy, r.mood);
            Assert.AreEqual(HappinessCause.VisitPrice, r.factor);
        }

        // ---------------------------------------------------------------- Joining and leaving

        [Test]
        public void L1_Quitting_Red_WithCause()
        {
            var c = Player(MoodSpot.Leaving); c.quitting = true; c.quitAdvice = "the fee is too high";
            var r = Eval(c);
            Assert.AreEqual(Mood.Unhappy, r.mood);
            StringAssert.Contains("I'm quitting: the fee is too high", r.text);
            Assert.IsFalse(r.silent);
        }

        [Test]
        public void NormalLeaving_And_Walking_AreSilent()
        {
            Assert.IsTrue(Eval(Player(MoodSpot.Leaving)).silent);
            Assert.IsTrue(Eval(Player(MoodSpot.Walking)).silent);
        }

        [Test]
        public void L2_Joining_Green()
        {
            var c = Player(MoodSpot.Table, MoodRole.Visitor); c.joining = true; c.tier = SpaceTier.Medium;
            var r = Eval(c);
            Assert.AreEqual(Mood.Neutral, r.mood, "worst face still wins over the happy news");
            c.tier = SpaceTier.Optimal;
            StringAssert.Contains("joining the club", Eval(c).text);
        }

        // ---------------------------------------------------------------- Squad and staff

        [Test]
        public void S1_S2_S3_Squad()
        {
            var c = new MoodContext { role = MoodRole.Squad, spot = MoodSpot.Table, coached = true, coachName = "Sam Kaya", gainPerDay = 0.4f, renewInDays = 50 };
            var r = Eval(c);
            Assert.AreEqual(Mood.Happy, r.mood);
            StringAssert.Contains("Training with Sam Kaya", r.text);
            c.coached = false;
            r = Eval(c);
            Assert.AreEqual(Mood.Neutral, r.mood);
            Assert.AreEqual(MoodFix.Club, r.fix);
            c.atPotential = true;
            StringAssert.Contains("stopped improving", Eval(c).text);
        }

        [Test]
        public void S4_ContractTalks_OnlyWhenDearerAndSoon()
        {
            var c = new MoodContext { role = MoodRole.Squad, spot = MoodSpot.Table, coached = true, coachName = "X", renewInDays = 5, wage = 10, marketWage = 14 };
            StringAssert.Contains("I'll ask for $14", Eval(c).text);
            c.renewInDays = 30;
            StringAssert.Contains("Training with", Eval(c).text);
            c.renewInDays = 5; c.marketWage = 10;
            StringAssert.Contains("Training with", Eval(c).text);
        }

        [Test]
        public void K1_K2_ClubCoachCoverage()
        {
            var c = new MoodContext { role = MoodRole.ClubCoach, spot = MoodSpot.Beside, members = 60, coachCapacity = 25, renewInDays = -1 };
            var r = Eval(c);
            Assert.AreEqual(Mood.Unhappy, r.mood);
            StringAssert.Contains("Too many members", r.text);
            c.members = 20;
            Assert.AreEqual(Mood.Happy, Eval(c).mood);
        }

        // ---------------------------------------------------------------- Priority & honesty

        [Test]
        public void WorstFaceWins_ThenBiggerEffect()
        {
            var c = Player(MoodSpot.Table); c.tier = SpaceTier.Small; c.condition = 40f; // both red
            var b = Good(); b.space = 40f; b.conditionPenalty = 20f; // space 0.25×60 = 15 < condition 20
            StringAssert.Contains("worn out", Eval(c, b).text);
            b.conditionPenalty = 5f;
            StringAssert.Contains("Too cramped", Eval(c, b).text);
        }

        [Test]
        public void EveryRedHappinessReason_HasARealCost()
        {
            // Red reasons tied to a happiness factor must show a cost > 0 when the hall really has that problem.
            var b = Good(); b.space = 40f; b.conditionPenalty = 20f; b.comfort = 40f;
            b.memberValue = Happiness.ValueScore(16, 10, HS); b.visitorValue = Happiness.ValueScore(20, 15, HS);
            foreach (var cause in new[] { HappinessCause.Space, HappinessCause.Condition, HappinessCause.Comfort, HappinessCause.Price, HappinessCause.VisitPrice })
                Assert.Greater(Happiness.FactorImpact(b, cause, HS), 0f, cause.ToString());
        }

        [Test]
        public void BubbleCap_LeavesTheLastSlotForRed()
        {
            Assert.IsTrue(ClubLifeModel.MayShowBubble(Mood.Happy, 4, 6));
            Assert.IsFalse(ClubLifeModel.MayShowBubble(Mood.Happy, 5, 6));
            Assert.IsTrue(ClubLifeModel.MayShowBubble(Mood.Unhappy, 5, 6));
            Assert.IsFalse(ClubLifeModel.MayShowBubble(Mood.Unhappy, 6, 6));
        }

        [Test]
        public void StandingSpots_InsideTheEntrance_CentreLaneFree()
        {
            var entrance = new GridRect(0, 11, 4, 4); // 2 × 2 m at y 5.5–7.5 m
            var spots = ClubLifeModel.StandingSpots(entrance);
            Assert.AreEqual(4, spots.Count);
            foreach (var s in spots)
            {
                Assert.That(s.x, Is.InRange(0f, 2f));
                Assert.That(s.y, Is.InRange(5.5f, 7.5f));
                Assert.Greater(Mathf.Abs(s.y - 6.5f), 0.5f, "middle lane (door path) stays free");
            }
        }

        [Test]
        public void Arrived_OnlyWhenStandingAtTheTarget() // KI-141
        {
            var table = new UnityEngine.Vector3(8.95f, 0.03f, 3f);
            Assert.IsTrue(Person.IsAt(new UnityEngine.Vector3(8.9f, 0.5f, 3.1f), table, 0.3f), "height doesn't count");
            Assert.IsFalse(Person.IsAt(new UnityEngine.Vector3(-32.85f, 0.03f, 4.35f), table, 1f), "still at the dock");
        }

        [Test]
        public void RouteBudget_FollowsTheFrameLength() // KI-141
        {
            Assert.AreEqual(500, ClubLifeDirector.RouteSteps(1f / 60f));
            Assert.AreEqual(1000, ClubLifeDirector.RouteSteps(1f / 30f));
            Assert.AreEqual(2000, ClubLifeDirector.RouteSteps(1f), "a hitch doesn't make the next frame long too");
            Assert.AreEqual(250, ClubLifeDirector.RouteSteps(0f));
        }
    }
}
