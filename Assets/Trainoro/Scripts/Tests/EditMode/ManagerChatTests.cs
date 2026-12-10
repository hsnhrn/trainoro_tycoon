using NUnit.Framework;
using Trainoro.Simulation;

namespace Trainoro.Tests
{
    /// <summary>CAM-003 / CAM-004: talking and coaching in walk mode build a manager boost that fades day by day.</summary>
    public class ManagerChatTests
    {
        TestData _data;

        [SetUp]
        public void SetUp() => _data = new TestData();

        [TearDown]
        public void TearDown() => _data.Dispose();

        [Test]
        public void Boost_LiftsBothTargets_AndIsCapped()
        {
            var s = new HappinessSettings { managerBoostMax = 4f };
            var b = new HappinessBreakdown { memberTarget = 60f, visitorTarget = 50f };
            Happiness.ApplyManagerBoost(ref b, 1.5f, s);
            Assert.AreEqual(1.5f, b.managerBonus, 1e-5f);
            Assert.AreEqual(61.5f, b.memberTarget, 1e-5f);
            Assert.AreEqual(51.5f, b.visitorTarget, 1e-5f);

            var capped = new HappinessBreakdown { memberTarget = 60f };
            Happiness.ApplyManagerBoost(ref capped, 9f, s);
            Assert.AreEqual(64f, capped.memberTarget, 1e-5f);

            var top = new HappinessBreakdown { memberTarget = 99f };
            Happiness.ApplyManagerBoost(ref top, 4f, s);
            Assert.AreEqual(100f, top.memberTarget, 1e-5f, "never above 100");
        }

        [Test]
        public void Boost_FadesALittleEachDay()
        {
            var s = new HappinessSettings { managerBoostDecayPerDay = 0.1f };
            Assert.AreEqual(1.9f, Happiness.DecayManagerBoost(2f, s), 1e-5f);
            Assert.AreEqual(0f, Happiness.DecayManagerBoost(0.05f, s), 1e-5f);
        }

        [Test]
        public void Hall_ChatsAndCoaching_AddToTheBoost_WhichFades()
        {
            var sim = new ClubSimulation(10000, _data.Find, new ClubSettings(), 5u);
            var hall = _data.Facility(1, 10, 1);
            sim.AddFacility(hall);
            sim.EnsureStarted();

            float before = hall.EvaluateHappiness().memberTarget;
            Assert.AreEqual(0.5f, hall.RegisterManagerChat(), 1e-5f);
            Assert.AreEqual(1.5f, hall.RegisterManagerCoaching(), 1e-5f);
            var b = hall.EvaluateHappiness();
            Assert.AreEqual(1.5f, b.managerBonus, 1e-5f);
            Assert.AreEqual(System.Math.Min(100f, before + 1.5f), b.memberTarget, 1e-4f);

            for (int i = 0; i < 10; i++) hall.RegisterManagerCoaching();
            Assert.AreEqual(hall.ManagerBoostMax, hall.ManagerBoost, 1e-5f, "capped");

            sim.AdvanceDay();
            Assert.AreEqual(hall.ManagerBoostMax - 0.1f, hall.ManagerBoost, 1e-4f, "fades a little each day");
        }

        [Test]
        public void Messages_SayWhatHappened()
        {
            StringAssert.Contains("+0.5 happiness", WalkModeController.ChatMessage("Ana", MoodRole.Member, false, 2.5f, 4f, 0.5f));
            StringAssert.Contains("+2.5 of 4", WalkModeController.ChatMessage("Ana", MoodRole.Member, false, 2.5f, 4f, 0.5f));
            StringAssert.Contains("again", WalkModeController.ChatMessage("Ana", MoodRole.Visitor, true, -1f, 4f, 0.5f));
            StringAssert.Contains("at its most", WalkModeController.ChatMessage("Ana", MoodRole.Member, false, 4f, 4f, 0.5f));
            StringAssert.Contains("had a word", WalkModeController.ChatMessage("Coach Lee", MoodRole.ClubCoach, false, -1f, 4f, 0.5f));
            StringAssert.Contains("coached a game", WalkModeController.CoachMessage(1f, 4f, 1f));
        }
    }
}
