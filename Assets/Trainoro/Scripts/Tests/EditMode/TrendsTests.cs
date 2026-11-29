using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;

namespace Trainoro.Tests
{
    /// <summary>HAP-003: 30-day history, the "why are members leaving" diagnosis and the risk check.</summary>
    public class TrendsTests
    {
        TestData _data;
        static readonly HappinessSettings S = new HappinessSettings();

        [SetUp]
        public void SetUp() => _data = new TestData();

        [TearDown]
        public void TearDown() => _data.Dispose();

        ClubSimulation NewClub(out FacilityState hall, int members = 5)
        {
            var sim = new ClubSimulation(10000, _data.Find, new ClubSettings(), 3u);
            hall = _data.Facility(1, members, 1);
            sim.AddFacility(hall);
            sim.EnsureStarted();
            return sim;
        }

        static HappinessBreakdown Good() => new HappinessBreakdown
        {
            space = 100f, separators = 100f, comfort = 100f, memberValue = 70f, fairMemberFee = 10, memberTarget = 89.5f,
        };

        // ---------------------------------------------------------------- History

        [Test]
        public void History_RecordsEachDay_KeepsThirty()
        {
            var sim = NewClub(out var hall);
            sim.AdvanceDay();
            var d = sim.History.Last;
            Assert.AreEqual(2, d.Day);
            Assert.AreEqual(hall.Members, d.Members);
            Assert.AreEqual(hall.Capacity, d.Capacity);
            Assert.AreEqual(hall.MemberHappiness, d.MemberHappiness, 1e-4);
            Assert.AreEqual(sim.Club.Reputation, d.Reputation, 1e-4);
            for (int i = 0; i < 40; i++) sim.AdvanceDay();
            Assert.AreEqual(ClubHistory.MaxDays, sim.History.Days.Count);
            Assert.AreEqual(42, sim.History.Last.Day);
        }

        [Test]
        public void History_SurvivesSaveAndLoad()
        {
            var sim = NewClub(out _);
            for (int i = 0; i < 5; i++) sim.AdvanceDay();
            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out string error), error);
            var copy = new ClubSimulation(0, _data.Find, new ClubSettings(), 1u);
            copy.AddFacility(_data.Facility(1, 0, 1));
            CollectionAssert.IsEmpty(copy.Restore(data));
            Assert.AreEqual(5, copy.History.Days.Count);
            Assert.AreEqual(sim.History.Last.Members, copy.History.Last.Members);
            Assert.AreEqual(sim.History.Last.MemberHappiness, copy.History.Last.MemberHappiness, 1e-4);
        }

        // ---------------------------------------------------------------- Diagnosis

        [Test]
        public void Diagnose_NothingWrong_ReturnsNone()
        {
            var p = Happiness.Diagnose(Good(), 10, S);
            Assert.AreEqual(HappinessCause.None, p.cause);
            Assert.IsNull(p.advice);
        }

        [Test]
        public void Diagnose_Overpriced_PointsAtTheFee()
        {
            var b = Good();
            b.memberValue = Happiness.ValueScore(20, 10, S); // 2× fair → −80
            var p = Happiness.Diagnose(b, 20, S);
            Assert.AreEqual(HappinessCause.Price, p.cause);
            Assert.AreEqual(0.35f * 150f, p.impact, 1e-3); // 70 − (−80) = 150 points × 0.35
            StringAssert.Contains("100% above fair ($10)", p.advice);
        }

        [Test]
        public void Diagnose_FairPrice_IsNeverTheProblem()
        {
            var b = Good();
            b.comfort = 40f; // bare hall: comfort costs 0.2 × 60 = 12
            var p = Happiness.Diagnose(b, 10, S);
            Assert.AreEqual(HappinessCause.Comfort, p.cause);
            Assert.AreEqual(12f, p.impact, 1e-3);
        }

        [Test]
        public void Diagnose_PicksTheBiggestCause()
        {
            var b = Good();
            b.space = 40f; b.smallTables = 2;       // 0.25 × 60 = 15
            b.separators = 50f;                       // 0.20 × 50 = 10
            b.conditionPenalty = 20f; b.condition = 40f; // 20
            var p = Happiness.Diagnose(b, 10, S);
            Assert.AreEqual(HappinessCause.Condition, p.cause);
            StringAssert.Contains("maintenance", p.advice);
            b.conditionPenalty = 0f;
            p = Happiness.Diagnose(b, 10, S);
            Assert.AreEqual(HappinessCause.Space, p.cause);
            StringAssert.Contains("2 tables are cramped", p.advice);
        }

        // ---------------------------------------------------------------- Risk

        [Test]
        public void MembersAtRisk_WhenOverchargingDrivesThemAway()
        {
            var sim = NewClub(out var hall, members: 10);
            Assert.IsFalse(hall.MembersAtRisk);
            hall.SetMemberFee(30); // 3× fair
            int days = 0;
            while (hall.LastDayLeft == 0 && days++ < 30) sim.AdvanceDay();
            Assert.Greater(hall.LastDayLeft, 0, "members eventually leave");
            Assert.IsTrue(hall.MembersAtRisk);
            Assert.AreEqual(HappinessCause.Price, hall.DiagnoseMembers().cause);
            Assert.Greater(sim.History.LeftInLast(7), 0);
        }
    }
}
