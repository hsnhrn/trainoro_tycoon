using System.Linq;
using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;

namespace Trainoro.Tests
{
    /// <summary>SYS-002: hall staff: market, hiring rules, wages, effects, save.</summary>
    public class HallStaffTests
    {
        TestData _data;

        [SetUp]
        public void SetUp() => _data = new TestData();

        [TearDown]
        public void TearDown() => _data.Dispose();

        ClubSimulation NewClub(out FacilityState hall, int money = 5000)
        {
            var sim = new ClubSimulation(money, _data.Find, new ClubSettings(), 7u);
            hall = _data.Facility(1, 10, 2);
            sim.AddFacility(hall);
            sim.EnsureStarted();
            return sim;
        }

        static StaffMember Candidate(ClubSimulation sim, StaffJob job) => sim.Club.Staff.Candidates.First(c => c.Job == job);

        [Test]
        public void NewClub_HasStaffCandidatesForEveryJob_AndNoStaff()
        {
            var sim = NewClub(out var hall);
            foreach (StaffJob job in System.Enum.GetValues(typeof(StaffJob)))
                Assert.AreEqual(2, sim.Club.Staff.Candidates.Count(c => c.Job == job), job.ToString());
            Assert.AreEqual(0, sim.Club.Staff.All.Count);
            Assert.AreEqual(0f, hall.Effects.cleanHappiness, "nobody hired: neutral");
            Assert.AreEqual(1f, hall.ReceptionStaffVisitorFactor);
        }

        [Test]
        public void Receptionist_NeedsAWorkingReception()
        {
            var sim = NewClub(out var hall);
            var c = Candidate(sim, StaffJob.Reception);
            Assert.IsFalse(sim.Club.TryHireStaff(c.Id, hall, sim.Day, sim.Ledger, out string reason));
            StringAssert.Contains("reception", reason);
            Assert.AreEqual(0, sim.Club.Staff.All.Count);
        }

        [Test]
        public void Cleaner_ChargesFeeAndWage_AndMakesMembersHappier()
        {
            var sim = NewClub(out var hall, money: 2000);
            float before = hall.EvaluateHappiness().memberTarget;
            var c = Candidate(sim, StaffJob.Cleaner);
            int fee = sim.Club.StaffSigningFee(c), wage = c.Wage;
            int money = sim.Ledger.Money;
            Assert.IsTrue(sim.Club.TryHireStaff(c.Id, hall, sim.Day, sim.Ledger, out string reason), reason);
            Assert.AreEqual(money - fee, sim.Ledger.Money);
            Assert.AreEqual(hall.Id, c.HallId);
            Assert.Greater(hall.Effects.cleanCapacity, 0f);
            var b = hall.EvaluateHappiness();
            Assert.Greater(b.cleanBonus, 0f);
            Assert.AreEqual(before + b.cleanBonus, b.memberTarget, 0.01f);
            Assert.IsTrue(sim.Club.DailyWages >= wage);
        }

        [Test]
        public void CleanCover_DropsWithABusyHall()
        {
            var s = new StaffSettings();
            Assert.AreEqual(0f, s.CleanCover(0, 50));
            Assert.AreEqual(1f, s.CleanCover(2, 10));
            Assert.AreEqual(0.5f, s.CleanCover(1, (int)(s.visitsCleanedPerStar * 2)), 1e-4f);
            Assert.AreEqual(s.cleanHallHappiness, s.CleanHappiness(5, 20), 1e-4f);
        }

        [Test]
        public void StaffEffects_AreCapped()
        {
            var s = new StaffSettings();
            Assert.AreEqual(s.receptionVisitorsMax, s.ReceptionVisitorBonus(100), 1e-4f);
            Assert.AreEqual(s.cafeGuestsMax, s.CafeGuestBonus(100), 1e-4f);
            Assert.AreEqual(s.physioGainMax, s.PhysioGainBonus(100), 1e-4f);
            Assert.AreEqual(0f, s.ReceptionJoinBonus(0));
        }

        [Test]
        public void Cleaners_LimitedPerHall_AndDismissPaysSeverance()
        {
            var sim = NewClub(out var hall, money: 100000);
            int max = sim.Club.StaffJobRules(StaffJob.Cleaner).maxPerHall;
            for (int i = 0; i < max + 1; i++)
            {
                if (!sim.Club.Staff.Candidates.Any(c => c.Job == StaffJob.Cleaner)) sim.Club.RefreshCandidates(sim.Day);
                var c = Candidate(sim, StaffJob.Cleaner);
                bool ok = sim.Club.TryHireStaff(c.Id, hall, sim.Day, sim.Ledger, out string reason);
                Assert.AreEqual(i < max, ok, reason);
            }
            var s = sim.Club.Staff.All[0];
            int money = sim.Ledger.Money;
            Assert.IsTrue(sim.Club.TryDismissStaff(s.Id, sim.Ledger, out string why), why);
            Assert.AreEqual(money - sim.Club.StaffSeverance(s), sim.Ledger.Money);
            Assert.AreEqual(max - 1, sim.Club.Staff.Count(hall.Id, StaffJob.Cleaner));
        }

        [Test]
        public void Save_RoundTrip_KeepsStaffAndMarket()
        {
            var sim = NewClub(out var hall);
            var c = Candidate(sim, StaffJob.Cleaner);
            Assert.IsTrue(sim.Club.TryHireStaff(c.Id, hall, sim.Day, sim.Ledger, out string reason), reason);
            string json = SaveService.ToJson(sim.CreateSaveData());
            Assert.IsTrue(SaveService.TryFromJson(json, out var data, out string error), error);
            var loaded = new ClubSimulation(0, _data.Find, new ClubSettings(), 7u);
            loaded.AddFacility(_data.Facility(1, 10, 2));
            loaded.Restore(data);
            Assert.AreEqual(1, loaded.Club.Staff.All.Count);
            var s = loaded.Club.Staff.All[0];
            Assert.AreEqual(c.Name, s.Name);
            Assert.AreEqual(StaffJob.Cleaner, s.Job);
            Assert.AreEqual(c.Stars, s.Stars);
            Assert.AreEqual(hall.Id, s.HallId);
            Assert.AreEqual(sim.Club.Staff.Candidates.Count, loaded.Club.Staff.Candidates.Count);

            // A save from before SYS-002 (no staff lists): no staff, and a staff market at once.
            var old = SaveService.ToJson(sim.CreateSaveData()).Replace("\"staff\"", "\"x1\"").Replace("\"staffCandidates\"", "\"x2\"");
            Assert.IsTrue(SaveService.TryFromJson(old, out var oldData, out error), error);
            var fresh = new ClubSimulation(0, _data.Find, new ClubSettings(), 7u);
            fresh.AddFacility(_data.Facility(1, 10, 2));
            fresh.Restore(oldData);
            Assert.AreEqual(0, fresh.Club.Staff.All.Count);
            Assert.Greater(fresh.Club.Staff.Candidates.Count, 0);
        }

        [Test]
        public void TalkLines_SayWhatTheJobDoes()
        {
            string reception = ClubLifeDirector.HallStaffLine("Clara", "Receptionist", StaffJob.Reception, true, "reception", 0.08f, 12);
            StringAssert.StartsWith("Clara (receptionist): ", reception);
            StringAssert.Contains("12 visitors", reception);
            StringAssert.Contains("8%", reception);
            StringAssert.DoesNotContain("0 visitors", ClubLifeDirector.HallStaffLine("Clara", "Receptionist", StaffJob.Reception, true, "reception", 0.08f, 0));
            StringAssert.Contains("Another cleaner", ClubLifeDirector.HallStaffLine("Noah", "Cleaner", StaffJob.Cleaner, true, null, 0.25f, 95));
            StringAssert.Contains("all 95 visits", ClubLifeDirector.HallStaffLine("Noah", "Cleaner", StaffJob.Cleaner, true, null, 1f, 95));
            StringAssert.Contains("working physio room", ClubLifeDirector.HallStaffLine("Ravi", "Physio", StaffJob.Physio, false, "physio room", 0f, 0));
        }
    }
}
