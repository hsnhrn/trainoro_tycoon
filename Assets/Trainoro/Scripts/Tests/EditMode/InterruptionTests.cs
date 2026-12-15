using NUnit.Framework;
using Trainoro.Simulation;

namespace Trainoro.Tests
{
    /// <summary>ANIM-004: a ball that hits someone in its way interrupts the game; members and visitors mind, for a while.</summary>
    public class InterruptionTests
    {
        TestData _data;

        [SetUp]
        public void SetUp() => _data = new TestData();

        [TearDown]
        public void TearDown() => _data.Dispose();

        [Test]
        public void Penalty_LowersBothTargets_AndIsCapped()
        {
            var s = new HappinessSettings { interruptionPenaltyMax = 15f };
            var b = new HappinessBreakdown { memberTarget = 60f, visitorTarget = 50f };
            Happiness.ApplyInterruptions(ref b, 4f, s);
            Assert.AreEqual(56f, b.memberTarget, 1e-5f);
            Assert.AreEqual(46f, b.visitorTarget, 1e-5f);
            Assert.AreEqual(4f, Happiness.FactorImpact(b, HappinessCause.Interrupted, s), 1e-5f, "a real cost behind the red face");

            var capped = new HappinessBreakdown { memberTarget = 60f };
            Happiness.ApplyInterruptions(ref capped, 40f, s);
            Assert.AreEqual(45f, capped.memberTarget, 1e-5f);
        }

        [Test]
        public void Hall_CountsInterruptions_WhichFade_AndAreSaved()
        {
            var sim = new ClubSimulation(10000, _data.Find, new ClubSettings(), 5u);
            var hall = _data.Facility(1, 10, 1);
            sim.AddFacility(hall);
            sim.EnsureStarted();
            var rules = hall.Definition.happiness ?? (hall.Definition.happiness = new HappinessSettings());

            float before = hall.EvaluateHappiness().memberTarget;
            hall.RegisterInterruption();
            hall.RegisterInterruption();
            Assert.AreEqual(2f * rules.interruptionPenalty, hall.Interruptions, 1e-5f);
            Assert.AreEqual(System.Math.Max(0f, before - 2f * rules.interruptionPenalty), hall.EvaluateHappiness().memberTarget, 1e-4f);
            Assert.AreEqual(hall.Interruptions, hall.ToSaveData().interruptions, 1e-5f);

            for (int i = 0; i < 20; i++) hall.RegisterInterruption();
            Assert.AreEqual(rules.interruptionPenaltyMax, hall.Interruptions, 1e-5f, "capped");

            sim.AdvanceDay();
            Assert.AreEqual(rules.interruptionPenaltyMax - rules.interruptionDecayPerDay, hall.Interruptions, 1e-4f, "fades day by day");
        }

        [Test]
        public void ManyInterruptions_AreTheBiggestProblem_AndMembersSaySo()
        {
            var s = new HappinessSettings();
            var b = new HappinessBreakdown { memberTarget = 80f, space = 100f, separators = 100f, comfort = 100f, memberValue = 100f, visitorValue = 100f };
            Happiness.ApplyInterruptions(ref b, 12f, s);
            var problem = Happiness.Diagnose(b, 10, s);
            Assert.AreEqual(HappinessCause.Interrupted, problem.cause);
            StringAssert.Contains("walk", problem.advice);

            var c = new MoodContext { role = MoodRole.Member, spot = MoodSpot.Table, condition = 100f, coverage = 1f, tableQuality = 1f,
                                      memberPriceRatio = 1f, visitPriceRatio = 1f, interrupted = true, renewInDays = -1 };
            var reason = PersonMoodModel.Evaluate(c, b, s, new MoodSettings());
            Assert.AreEqual(Mood.Unhappy, reason.mood);
            Assert.AreEqual(HappinessCause.Interrupted, reason.factor);
        }
    }
}
