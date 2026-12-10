using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>HAP-006: admission limit, overflow, court time, crowded fair fee, reputation and the overcrowding trade-off.</summary>
    public class CrowdingTests
    {
        TestData _data;
        static readonly CrowdingSettings C = new CrowdingSettings();

        [SetUp]
        public void SetUp() => _data = new TestData();

        [TearDown]
        public void TearDown() => _data.Dispose();

        // ---------------------------------------------------------------- Limit

        [Test]
        public void Limit_FollowsOptimal_ByDefault_AndWhenTablesAreAdded()
        {
            var hall = _data.Facility(1, 5, 1);
            Assert.IsTrue(hall.AdmissionFollowsOptimal);
            Assert.AreEqual(10, hall.AdmissionLimit);
            var c = TestData.TableCell(1);
            Assert.IsTrue(hall.Layout.TryPlace(_data.Table, c.x, c.y, 0, out _, out _));
            Assert.AreEqual(20, hall.AdmissionLimit);
        }

        [Test]
        public void Limit_ClampsToTwoAndAHalfTimes_SettingOptimalFollowsAgain_NeverRemovesMembers()
        {
            var hall = _data.Facility(1, 10, 1);
            hall.SetAdmissionLimit(99);
            Assert.AreEqual(25, hall.AdmissionLimit);
            Assert.IsFalse(hall.AdmissionFollowsOptimal);
            hall.SetAdmissionLimit(10);
            Assert.IsTrue(hall.AdmissionFollowsOptimal);
            hall.SetAdmissionLimit(4);
            Assert.AreEqual(10, hall.Members, "lowering the limit never throws members out");
        }

        [Test]
        public void Joins_FillUpToTheLimit_AboveOptimal()
        {
            var sim = new ClubSimulation(10000, _data.Find, new ClubSettings(), 1u);
            var hall = _data.Facility(1, 10, 1);
            sim.AddFacility(hall);
            hall.SetMemberFee(5); // cheap: happy enough to keep joining
            hall.SetAdmissionLimit(14);
            for (int i = 0; i < 20; i++) sim.AdvanceDay();
            Assert.AreEqual(14, hall.Members);
            Assert.AreEqual(4, hall.Overflow);
        }

        // ---------------------------------------------------------------- Court time

        [TestCase(10, 10, 0, 100f)]
        [TestCase(11, 10, 4, 96f)]   // 0.1 overflow, covered: −4
        [TestCase(20, 10, 10, 60f)]  // 1.0 overflow, covered: −40
        [TestCase(20, 10, 0, 0f)]    // 1.0 overflow, nobody seated: −100
        [TestCase(20, 10, 5, 30f)]   // half covered: −70
        public void CourtTimeScore(int members, int optimal, int places, float expected)
        {
            Assert.AreEqual(expected, Happiness.CourtTimeScore(members, optimal, places, C), 1e-3);
        }

        [Test]
        public void CourtTimePenalty_MatchesTheSpecExamples()
        {
            var b = new HappinessBreakdown { memberTarget = 80f };
            Happiness.ApplyCrowding(ref b, 11, 10, 4, C);
            Assert.AreEqual(0.8f, b.courtTimePenalty, 1e-3);
            b = new HappinessBreakdown { memberTarget = 80f };
            Happiness.ApplyCrowding(ref b, 20, 10, 10, C);
            Assert.AreEqual(8f, b.courtTimePenalty, 1e-3);
            b = new HappinessBreakdown { memberTarget = 80f };
            Happiness.ApplyCrowding(ref b, 20, 10, 0, C);
            Assert.AreEqual(20f, b.courtTimePenalty, 1e-3);
            Assert.AreEqual(60f, b.memberTarget, 1e-3);
        }

        [Test]
        public void CrowdedMembers_ConsiderALowerFeeFair()
        {
            Assert.AreEqual(1f, Happiness.CrowdFeeFactor(10, 10, C));
            Assert.AreEqual(Mathf.Pow(0.5f, 0.75f), Happiness.CrowdFeeFactor(20, 10, C), 1e-4);
            var hall = _data.Facility(1, 10, 1);
            hall.SetAdmissionLimit(20);
            int fairAtOptimal = hall.FairMemberFee;
            typeof(FacilityState).GetProperty("Members").SetValue(hall, 20);
            Assert.AreEqual(10, fairAtOptimal);
            Assert.AreEqual(6, hall.FairMemberFee); // 10 × 0.595
        }

        [Test]
        public void Diagnose_NamesCourtTime_WithTheFix()
        {
            var b = new HappinessBreakdown { space = 100f, separators = 100f, comfort = 100f, memberValue = 70f, fairMemberFee = 10 };
            Happiness.ApplyCrowding(ref b, 20, 10, 4, C);
            var p = Happiness.Diagnose(b, 10, new HappinessSettings());
            Assert.AreEqual(HappinessCause.CourtTime, p.cause);
            StringAssert.Contains("6 waiting members have nowhere to wait", p.advice);
        }

        // ---------------------------------------------------------------- Reputation

        [Test]
        public void Overcrowding_LowersTheReputationTarget_PastThirtyPercent()
        {
            var club = new Club(new ClubSettings(), 1u);
            var hall = _data.Facility(1, 10, 1);
            hall.SetAdmissionLimit(25);
            typeof(FacilityState).GetProperty("Members").SetValue(hall, 13);
            Assert.AreEqual(0f, club.EvaluateReputation(hall).crowding, 1e-4);   // 30 % is free
            typeof(FacilityState).GetProperty("Members").SetValue(hall, 20);
            Assert.AreEqual(-35f, club.EvaluateReputation(hall).crowding, 1e-3); // 100 % → −0.5 × 70
        }

        // ---------------------------------------------------------------- Save

        [Test]
        public void Limit_SurvivesSave_V6LoadsFollowingOptimal()
        {
            var sim = new ClubSimulation(1000, _data.Find, new ClubSettings(), 1u);
            var hall = _data.Facility(1, 10, 1);
            sim.AddFacility(hall);
            hall.SetAdmissionLimit(17);
            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out string error), error);
            var copy = new ClubSimulation(0, _data.Find, new ClubSettings(), 1u);
            var copyHall = _data.Facility(1, 0, 1);
            copy.AddFacility(copyHall);
            copy.Restore(data);
            Assert.AreEqual(17, copyHall.AdmissionLimit);

            const string v6 = "{\"version\":6,\"day\":5,\"money\":100,\"facilities\":[{\"id\":\"training_hall\",\"level\":1,\"members\":8," +
                              "\"hasLayout\":true,\"nextItemId\":2,\"items\":[{\"id\":1,\"equipmentId\":\"table_club\",\"x\":4,\"y\":2,\"rotation\":0}]}]}";
            Assert.IsTrue(SaveService.TryFromJson(v6, out data, out error), error);
            Assert.AreEqual(SaveData.CurrentVersion, data.version);
            var old = new ClubSimulation(0, _data.Find, new ClubSettings(), 1u);
            var oldHall = _data.Facility(1, 0, 0);
            old.AddFacility(oldHall);
            old.Restore(data);
            Assert.IsTrue(oldHall.AdmissionFollowsOptimal);
            Assert.AreEqual(8, oldHall.Members);
        }

        // ---------------------------------------------------------------- The trade-off

        /// <summary>
        /// Same L3 hall (3 club tables, 2 benches = 8 waiting places), 120 days at the fair fee, three admission policies.
        /// Mild overbooking may pay a little; heavy overcrowding must not beat staying near optimal once reputation and
        /// happiness catch up (AC4). Numbers are logged for EconomyDesign.md.
        /// </summary>
        [Test]
        public void Overcrowding_DoesNotPay_MildOverbookingMay()
        {
            var lean = Run(1.0f, out var leanRep, out var leanMembers);
            var mild = Run(1.2f, out var mildRep, out var mildMembers);
            var heavy = Run(2.0f, out var heavyRep, out var heavyMembers);
            TestContext.WriteLine($"lean  ×1.0: income/30d ${lean,6}  rep {leanRep:0.0}  members {leanMembers}");
            TestContext.WriteLine($"mild  ×1.2: income/30d ${mild,6}  rep {mildRep:0.0}  members {mildMembers}");
            TestContext.WriteLine($"heavy ×2.0: income/30d ${heavy,6}  rep {heavyRep:0.0}  members {heavyMembers}");
            Assert.Less(heavyRep, leanRep - 10f, "heavy overcrowding costs reputation");
            Assert.LessOrEqual(heavy, lean * 1.05f, "heavy overcrowding must not be the money strategy");
            Assert.GreaterOrEqual(mild, lean * 0.97f, "a little overbooking with benches is a fair choice");
        }

        int Run(float limitFactor, out float reputation, out int members)
        {
            var sim = new ClubSimulation(100000, _data.Find, new ClubSettings(), 9u);
            var hall = _data.Facility(3, 0, 3);
            sim.AddFacility(hall);
            sim.EnsureStarted();
            hall.Layout.TryPlace(_data.Bench, 2, 25, 0, out _, out _);
            hall.Layout.TryPlace(_data.Bench, 10, 25, 0, out _, out _);
            hall.SetAdmissionLimit(Mathf.RoundToInt(hall.OptimalMembers * limitFactor));
            hall.SetMaintenanceStaff(1); // MAINT-001: a sensible club keeps its tables in repair
            int income30 = 0;
            for (int day = 1; day <= 120; day++)
            {
                hall.SetMemberFee(hall.FairMemberFee);
                hall.SetVisitPrice(hall.FairVisitPrice);
                sim.AdvanceDay();
                if (day > 90) income30 += hall.LastDayIncome;
            }
            reputation = sim.Club.Reputation;
            members = hall.Members;
            return income30;
        }
    }
}
