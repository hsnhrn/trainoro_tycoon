using System.Linq;
using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;

namespace Trainoro.Tests
{
    /// <summary>ECO-001 / MAINT-001: equipment wear, maintenance staff, condition penalty, contract renewals and saves.</summary>
    public class MaintenanceTests
    {
        TestData _data;

        [SetUp]
        public void SetUp() => _data = new TestData();

        [TearDown]
        public void TearDown() => _data.Dispose();

        /// <summary>1 club table ($400), capacity 10 at L1. A full hall has no free places, so no joins or visitors.</summary>
        ClubSimulation NewClub(out FacilityState hall, int members = 10, int money = 10000, ClubSettings club = null)
        {
            var sim = new ClubSimulation(money, _data.Find, club ?? new ClubSettings(), 5u);
            hall = _data.Facility(1, members, 1);
            sim.AddFacility(hall);
            sim.EnsureStarted();
            return sim;
        }

        static PlacedItem Table(FacilityState hall) => hall.Layout.Items.First(i => i.Definition.isTable);

        // ---------------------------------------------------------------- Wear

        [Test]
        public void FullHall_TableWearsOnePointPerDay_WithNoStaff()
        {
            var sim = NewClub(out var hall);
            Assert.AreEqual(0, hall.MaintenanceStaff, "no maintenance staff by default");
            sim.AdvanceDay();
            Assert.AreEqual(10, hall.Members);
            Assert.AreEqual(99f, Table(hall).Condition, 1e-3);
            Assert.AreEqual(0, hall.LastDayMaintenance);
            Assert.AreEqual(0, sim.Ledger.Finance.LastDay.Get(FinanceCategory.Maintenance));
        }

        [Test]
        public void IdleTable_WearsAQuarter_OtherEquipmentATenth()
        {
            _data.Hall.levels[0].visitorDemand = 0f;
            var sim = NewClub(out var hall, members: 0);
            _data.Hall.happiness.joinThreshold = 101f; // nobody joins either
            Assert.IsTrue(hall.TryBuy(_data.Barrier, 30, 20, 0, sim.Ledger, out var barrier, out string reason), reason);
            sim.AdvanceDay();
            Assert.AreEqual(0, hall.Members);
            Assert.AreEqual(99.75f, Table(hall).Condition, 1e-3);
            Assert.AreEqual(99.9f, barrier.Condition, 1e-3);
        }

        [Test]
        public void Staff_EachRepairTwelvePointsADay_ForAWage()
        {
            var sim = NewClub(out var hall);
            Assert.AreEqual(0, hall.EstimatedMaintenance, "no staff, no maintenance cost");
            hall.SetMaintenanceStaff(1);
            Assert.AreEqual(45, hall.EstimatedMaintenance);
            Assert.AreEqual(12f, hall.StaffRepairPerDay, 1e-4);
            int before = sim.Ledger.Money;
            sim.AdvanceDay();
            Assert.AreEqual(100f, Table(hall).Condition, 1e-3, "one worker keeps up with one table");
            Assert.AreEqual(45, hall.LastDayMaintenance);
            Assert.AreEqual(-45, sim.Ledger.Finance.LastDay.Get(FinanceCategory.Maintenance));
            Assert.AreEqual(before + 10 * 10 - 25 - 45, sim.Ledger.Money);
        }

        [Test]
        public void Staff_HireBetweenNoneAndFive()
        {
            NewClub(out var hall);
            hall.SetMaintenanceStaff(99);
            Assert.AreEqual(5, hall.MaintenanceStaff);
            Assert.AreEqual(5 * 45, hall.EstimatedMaintenance);
            hall.SetMaintenanceStaff(-1);
            Assert.AreEqual(0, hall.MaintenanceStaff);
        }

        [Test]
        public void Staff_RepairCalledItemsFirst_ThenTheMostWorn()
        {
            var sim = NewClub(out var hall);
            Assert.IsTrue(hall.TryBuy(_data.Barrier, 30, 20, 0, sim.Ledger, out var barrier, out string reason), reason);
            for (int i = 0; i < 30; i++) sim.AdvanceDay();
            Assert.AreEqual(70f, Table(hall).Condition, 1e-3);
            Assert.AreEqual(97f, barrier.Condition, 1e-3);
            CollectionAssert.AreEqual(new[] { Table(hall), barrier }, hall.RepairOrder(), "most worn first");

            Assert.IsFalse(hall.CallStaff(barrier), "no staff to call");
            hall.SetMaintenanceStaff(1);
            Assert.IsTrue(hall.CallStaff(barrier));
            Assert.IsTrue(hall.IsCalled(barrier));
            CollectionAssert.AreEqual(new[] { barrier, Table(hall) }, hall.RepairOrder(), "called first");

            sim.AdvanceDay(); // wear: table 69, barrier 96.9 · 12 points: barrier +3.1, table +8.9
            Assert.AreEqual(100f, barrier.Condition, 1e-3);
            Assert.AreEqual(77.9f, Table(hall).Condition, 1e-3);
            Assert.IsFalse(hall.IsCalled(barrier), "done: off the list");
            Assert.IsFalse(hall.CallStaff(barrier), "nothing to repair");
        }

        [Test]
        public void WornTables_LowerHappiness_StaffBringThemBack()
        {
            var sim = NewClub(out var hall);
            float fresh = hall.EvaluateHappiness().memberTarget;
            for (int i = 0; i < 40; i++) sim.AdvanceDay();
            Assert.AreEqual(60f, Table(hall).Condition, 1e-3);
            var b = hall.EvaluateHappiness();
            Assert.AreEqual(10f, b.conditionPenalty, 1e-3); // (80 − 60) × 0.5
            Assert.AreEqual(fresh - 10f, b.memberTarget, 1e-3);

            hall.SetMaintenanceStaff(2);
            sim.AdvanceDay(); // wear 1 → 59, 2 × 12 repaired → 83
            Assert.AreEqual(83f, Table(hall).Condition, 1e-3);
            Assert.AreEqual(2 * 45, hall.LastDayMaintenance);
        }

        [Test]
        public void Breakdowns_HitSomething_WaitForRepair_AndAreTheSameForTheSameDay()
        {
            var sim = NewClub(out var hall);
            _data.Hall.maintenance.faultChancePerDay = 1f; // every day
            PlacedItem broke = null;
            hall.Breakdown += i => broke = i;
            sim.AdvanceDay();
            Assert.AreSame(Table(hall), broke, "the only item");
            Assert.AreSame(broke, hall.LastBreakdown);
            Assert.That(broke.Condition, Is.InRange(15f, 45f));
            Assert.IsTrue(hall.ManagerCanRepair(broke), "something for the manager to fix");

            // The roll depends only on the hall and the day.
            var sim2 = NewClub(out var hall2);
            sim2.AdvanceDay();
            Assert.AreEqual(broke.Condition, Table(hall2).Condition, 1e-4);

            _data.Hall.maintenance.faultChancePerDay = 0.05f;
            int days = 0, hits = 0;
            var sim3 = NewClub(out var hall3);
            hall3.Breakdown += _ => hits++;
            for (; days < 400; days++) sim3.AdvanceDay();
            Assert.That(hits, Is.InRange(8, 35), "about one breakdown every 20 days");
        }

        [Test]
        public void BrokenTable_BelowHalf_GivesNoPlaces_CostsHappiness_UntilRepaired()
        {
            var sim = NewClub(out var hall);
            Assert.AreEqual(10, hall.Capacity);
            float fresh = hall.EvaluateHappiness().memberTarget;

            var table = hall.ForceBreakdown(0.5f, 49f);
            Assert.AreSame(Table(hall), table);
            Assert.IsTrue(table.Broken, "MAINT-006: below 50 % is broken");
            Assert.AreEqual(0, hall.Capacity, "nobody plays on a broken table");
            Assert.AreEqual(1, hall.BrokenTables);
            var b = hall.EvaluateHappiness();
            Assert.AreEqual(5f, b.brokenPenalty, 1e-4);
            Assert.Less(b.memberTarget, fresh - 5f + 1e-3, "the broken table costs 5 points on top of the wear");
            Assert.AreEqual(5f, Happiness.FactorImpact(b, HappinessCause.Broken, _data.Hall.happiness), 1e-4);
            Assert.AreEqual("Broken equipment", Happiness.FactorName(HappinessCause.Broken));
            Assert.Greater(b.courtTimePenalty, 0f, "and the members it can't seat wait for court time");

            hall.SetMaintenanceStaff(1);
            sim.AdvanceDay(); // 49 − wear + 12 > 50
            Assert.IsFalse(table.Broken);
            Assert.AreEqual(10, hall.Capacity, "repaired: back in play");
            Assert.AreEqual(0f, hall.EvaluateHappiness().brokenPenalty);
        }

        [Test]
        public void BrokenPenalty_TablesCostMoreThanOtherItems_AndIsCapped()
        {
            var s = new HappinessSettings();
            var b = new HappinessBreakdown { memberTarget = 70f, visitorTarget = 70f };
            Happiness.ApplyBroken(ref b, 1, 2, s);
            Assert.AreEqual(9f, b.brokenPenalty, 1e-4); // 5 + 2 × 2
            Assert.AreEqual(61f, b.memberTarget, 1e-4);
            Assert.AreEqual(61f, b.visitorTarget, 1e-4);
            b = new HappinessBreakdown { memberTarget = 70f, visitorTarget = 70f };
            Happiness.ApplyBroken(ref b, 6, 5, s);
            Assert.AreEqual(20f, b.brokenPenalty, 1e-4, "capped");
            StringAssert.Contains("1 table and 2 other items are broken", Happiness.BrokenAdvice(1, 2));
            StringAssert.Contains("out of use", MaintenanceCrew.BreakdownMessage("Wall TV", "", 30f, 1, false));
        }

        [Test]
        public void ConditionPenalty_OnlyBelowThreshold()
        {
            var s = new HappinessSettings();
            var b = new HappinessBreakdown { memberTarget = 70f, visitorTarget = 70f };
            Happiness.ApplyCondition(ref b, 85f, s);
            Assert.AreEqual(0f, b.conditionPenalty);
            Assert.AreEqual(70f, b.memberTarget);
            b = new HappinessBreakdown { memberTarget = 70f, visitorTarget = 70f };
            Happiness.ApplyCondition(ref b, 30f, s);
            Assert.AreEqual(25f, b.conditionPenalty, 1e-4);
            Assert.AreEqual(45f, b.memberTarget, 1e-4);
            Assert.AreEqual(45f, b.visitorTarget, 1e-4);
        }

        // ---------------------------------------------------------------- Contracts

        [Test]
        public void MarketWages_CoachesRiseWithReputation_PlayersSteeplyWithSkill()
        {
            var sim = NewClub(out _);
            Assert.AreEqual(28, sim.Club.MarketWage(CoachRole.Club, 1)); // rep 0
            Assert.AreEqual(7, sim.Club.MarketWage(20f));               // 2 + 2.4 + 2.4 = 6.8
            Assert.AreEqual(50, sim.Club.MarketWage(80f));               // 2 + 9.6 + 38.4
        }

        [Test]
        public void Contracts_RenewAtMarketRate_EveryContractPeriod()
        {
            var settings = new ClubSettings { contractDays = 5 };
            var sim = NewClub(out _, club: settings, money: 100000);
            var p = sim.Club.PlayerCandidates[0];
            Assert.IsTrue(sim.TrySignPlayer(p.Id, out _));
            Assert.AreEqual(6, p.ContractEndDay); // signed day 1
            int oldWage = p.Wage;
            string renewed = null;
            sim.Club.ContractRenewed += (name, before, after) => renewed = $"{name}:{before}->{after}";

            settings.playerWagePerSkillSquared = 0.1f; // the market got dearer
            for (int i = 0; i < 4; i++) sim.AdvanceDay(); // day 5
            Assert.AreEqual(oldWage, p.Wage, "contract still running");
            sim.AdvanceDay(); // day 6
            Assert.AreEqual(sim.Club.MarketWage(p.Skill - p.LastGain), p.Wage);
            Assert.Greater(p.Wage, oldWage);
            Assert.AreEqual(11, p.ContractEndDay);
            Assert.AreEqual($"{p.Name}:{oldWage}->{p.Wage}", renewed);
        }

        // ---------------------------------------------------------------- Hired from the market (MAINT-007)

        [Test]
        public void MaintenanceStaff_AreHiredFromTheMarket_TheirStarsRepair_TheClubPaysThem()
        {
            var sim = NewClub(out var hall, money: 100000);
            var c = sim.Club.Staff.Candidates.First(x => x.Job == StaffJob.Maintenance);
            Assert.IsTrue(sim.TryHireStaff(c.Id, hall, out string why), why);
            Assert.AreEqual(1, hall.MaintenanceStaff);
            Assert.IsTrue(hall.MaintenanceCrewHired);
            Assert.AreEqual(sim.Club.StaffSettings.repairPerWorker + sim.Club.StaffSettings.repairPerStar * c.Stars, hall.StaffRepairPerDay, 1e-4);
            Assert.AreEqual(0, hall.EstimatedMaintenance, "paid with the staff wages, not again by the hall");
            Assert.AreEqual(c.Wage, sim.Club.Staff.DailyWages);

            // Let go: nobody repairs any more.
            Assert.IsTrue(sim.TryDismissStaff(c.Id, out why), why);
            Assert.AreEqual(0, hall.MaintenanceStaff);
            Assert.AreEqual(0f, hall.StaffRepairPerDay);
        }

        [Test]
        public void SpareRepairTime_OverhaulsOldItems_SoEnoughStaffKeepThemWorking()
        {
            var sim = NewClub(out var hall, money: 100000);
            var t = Table(hall);
            float life = hall.LifeDaysOf(t);
            t.Age = life + 50f;                       // past its life: only 40 % repairable, so broken
            t.Condition = hall.MaxConditionOf(t);
            Assert.IsTrue(hall.WornOut(t));
            hall.SetMaintenanceStaff(5);             // five workers: 60 points a day
            for (int i = 0; i < 60 && hall.Ageing(t); i++) sim.AdvanceDay();
            Assert.IsFalse(hall.Ageing(t), $"overhauled back to where ageing starts (age {t.Age:0} of {life:0})");
            for (int i = 0; i < 5; i++) sim.AdvanceDay();
            Assert.AreEqual(100f, t.Condition, 0.5f, "and repaired to 100 %");
            Assert.IsFalse(t.Broken);
        }

        /// <summary>MAINT-009: an old item as good as its age allows (the FIX button used to disappear here).</summary>
        PlacedItem OldTable(FacilityState hall, float lifeShare = 0.9f)
        {
            var t = Table(hall);
            t.Age = hall.LifeDaysOf(t) * lifeShare;
            t.Condition = hall.MaxConditionOf(t);
            return t;
        }

        [Test]
        public void Manager_FixesAnOldItem_AtItsLimit_AndAWornOutOne() // MAINT-009
        {
            NewClub(out var hall);
            foreach (float share in new[] { 0.9f, 3f })
            {
                var t = OldTable(hall, share);
                float before = t.Condition, age = t.Age, today = hall.ManagerRepairToday;
                Assert.IsTrue(hall.ManagerCanRepair(t));
                Assert.AreEqual(25f, hall.ManagerRepair(t), 0.01f);
                Assert.Greater(t.Condition, before + 10f, "the player sees the work");
                Assert.Less(t.Age, age);
                Assert.LessOrEqual(t.Condition, hall.MaxConditionOf(t) + 0.01f);
                Assert.AreEqual(today + 25f, hall.ManagerRepairToday, 0.01f);
            }
            Assert.IsFalse(hall.ManagerCanRepair(OldTable(hall)), "50 points a day at most");
        }

        [Test]
        public void CalledStaff_FixAnOldItem_OutOfTheirDailyPoints() // MAINT-009
        {
            var sim = NewClub(out var hall);
            var t = OldTable(hall);
            Assert.IsFalse(hall.CallStaff(t), "no staff");
            hall.SetMaintenanceStaff(1); // 12 points a day
            float before = t.Condition;
            Assert.IsTrue(hall.CallStaff(t));
            Assert.AreEqual(12f, hall.StaffRepairNow(t), 0.01f);
            Assert.Greater(t.Condition, before + 5f);
            Assert.IsFalse(hall.IsCalled(t));
            Assert.AreEqual(0f, hall.StaffRepairNow(t), "the day's points are used up");
            float after = t.Condition;
            sim.AdvanceDay();
            Assert.LessOrEqual(t.Condition, after, "not counted twice at the day change");
            Assert.AreEqual(12f, hall.StaffRepairNow(t), 0.01f, "a new day, new points");
        }

        [Test]
        public void CalledStaff_ReplaceAnItem_PaidWhenDone() // MAINT-009
        {
            var sim = NewClub(out var hall, money: 100000);
            var t = OldTable(hall, 2f);
            Assert.IsFalse(hall.CallStaffToReplace(t), "no staff");
            hall.SetMaintenanceStaff(1);
            int money = sim.Ledger.Money, cost = hall.ReplaceCost(t);
            Assert.IsTrue(hall.CallStaff(t));
            Assert.IsTrue(hall.CallStaffToReplace(t), "replace it instead");
            Assert.IsTrue(hall.IsReplaceCalled(t));
            Assert.AreEqual(money, sim.Ledger.Money, "nothing paid yet");
            Assert.IsTrue(hall.TryStaffReplace(t, sim.Ledger, out string reason), reason);
            Assert.AreEqual(money - cost, sim.Ledger.Money);
            Assert.AreEqual(100f, t.Condition);
            Assert.AreEqual(0f, t.Age);
            Assert.IsFalse(hall.IsCalled(t));
            Assert.IsFalse(hall.TryStaffReplace(t, sim.Ledger, out _), "only once");
            Assert.AreEqual(money - cost, sim.Ledger.Money);
        }

        [Test]
        public void CalledReplacement_IsDoneAfterThreeDays_WhenNobodyWatches() // MAINT-009: another hall is shown
        {
            var sim = NewClub(out var hall, money: 100000);
            var t = OldTable(hall, 2f);
            hall.SetMaintenanceStaff(1);
            hall.CallStaffToReplace(t);
            sim.AdvanceDay(); sim.AdvanceDay();
            Assert.IsTrue(hall.IsReplaceCalled(t));
            sim.AdvanceDay();
            Assert.IsFalse(hall.IsReplaceCalled(t));
            Assert.Greater(t.Condition, 95f);
        }

        [Test]
        public void CalledReplacement_EndsWithTheLastWorker() // KI-152
        {
            var sim = NewClub(out var hall, money: 100000);
            var c = sim.Club.Staff.Candidates.First(x => x.Job == StaffJob.Maintenance);
            Assert.IsTrue(sim.TryHireStaff(c.Id, hall, out string why), why);
            var t = OldTable(hall, 2f);
            Assert.IsTrue(hall.CallStaffToReplace(t));
            hall.SetMaintenanceCrew(0, 0f); // what the club does when the last one is let go
            Assert.IsFalse(hall.IsReplaceCalled(t));
        }

        [Test]
        public void CalledReplacement_WaitsForTheMoney() // KI-152
        {
            var sim = NewClub(out var hall, money: 100000);
            var t = OldTable(hall, 2f);
            hall.SetMaintenanceStaff(1);
            Assert.IsTrue(hall.CallStaffToReplace(t));
            sim.Ledger.Add(-sim.Ledger.Money - 5000, "test");
            for (int i = 0; i < 4; i++) sim.AdvanceDay();
            Assert.IsTrue(hall.IsReplaceCalled(t), "not dropped without a word");
            sim.Ledger.Add(100000, "test");
            sim.AdvanceDay();
            Assert.IsFalse(hall.IsReplaceCalled(t));
            Assert.Greater(t.Condition, 95f);
        }

        [Test]
        public void SpareRepairTime_None_OldItemsStillWearOut()
        {
            var sim = NewClub(out var hall);
            var t = Table(hall);
            t.Age = hall.LifeDaysOf(t) + 50f;
            float age = t.Age;
            sim.AdvanceDay();
            Assert.Greater(t.Age, age, "no staff: no overhaul");
            Assert.IsTrue(hall.WornOut(t));
        }

        [Test]
        public void OldSave_MaintenanceWorkerCount_BecomesNamedStaff()
        {
            var sim = NewClub(out var hall, money: 100000);
            hall.SetMaintenanceStaff(3);             // the old count on the hall
            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out string error), error);
            var copy = new ClubSimulation(0, _data.Find, new ClubSettings(), 1u);
            var copyHall = _data.Facility(1, 0, 0);
            copy.AddFacility(copyHall);
            CollectionAssert.IsEmpty(copy.Restore(data));
            var crew = copy.Club.Staff.All.Where(s => s.Job == StaffJob.Maintenance && s.HallId == copyHall.Id).ToList();
            Assert.AreEqual(3, crew.Count);
            Assert.IsTrue(crew.All(s => s.Stars == 3 && !string.IsNullOrEmpty(s.Name)));
            Assert.AreEqual(3, copyHall.MaintenanceStaff);
            Assert.AreEqual(60f, copyHall.StaffRepairPerDay, 1e-3, "8 each and 4 a star");

            // Saved again and loaded: still 3, not 6.
            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(copy.CreateSaveData()), out var data2, out error), error);
            var copy2 = new ClubSimulation(0, _data.Find, new ClubSettings(), 1u);
            var hall2 = _data.Facility(1, 0, 0);
            copy2.AddFacility(hall2);
            CollectionAssert.IsEmpty(copy2.Restore(data2));
            Assert.AreEqual(3, copy2.Club.Staff.Count(hall2.Id, StaffJob.Maintenance));
            Assert.AreEqual(3, hall2.MaintenanceStaff);
        }

        // ---------------------------------------------------------------- Save

        [Test]
        public void Save_KeepsConditionMaintenanceAndContracts()
        {
            var sim = NewClub(out var hall, money: 100000);
            hall.SetMaintenanceStaff(2);
            sim.TrySignPlayer(sim.Club.PlayerCandidates[0].Id, out _);
            for (int i = 0; i < 10; i++) sim.AdvanceDay();
            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out string error), error);

            var copy = new ClubSimulation(0, _data.Find, new ClubSettings(), 1u);
            var copyHall = _data.Facility(1, 0, 0);
            copy.AddFacility(copyHall);
            CollectionAssert.IsEmpty(copy.Restore(data));
            Assert.AreEqual(2, copyHall.MaintenanceStaff);
            Assert.AreEqual(Table(hall).Condition, Table(copyHall).Condition, 1e-3);
            Assert.AreEqual(sim.Club.Players[0].ContractEndDay, copy.Club.Players[0].ContractEndDay);
        }

        [Test]
        public void V5Save_LoadsWithNoStaff_FullCondition_AndContractsFromNow()
        {
            const string v5 = "{\"version\":5,\"day\":50,\"money\":900,\"hasClub\":true," +
                              "\"club\":{\"reputation\":10,\"rngState\":7,\"nextId\":3,\"nextRefreshDay\":55,\"goalIndex\":0," +
                              "\"players\":[{\"id\":2,\"name\":\"A B\",\"age\":18,\"skill\":30,\"potential\":60,\"wage\":6,\"signedDay\":10}]}," +
                              "\"facilities\":[{\"id\":\"training_hall\",\"level\":1,\"members\":5,\"hasLayout\":true,\"nextItemId\":2," +
                              "\"memberFee\":10,\"visitPrice\":15,\"memberHappiness\":70,\"visitorHappiness\":70,\"items\":[" +
                              "{\"id\":1,\"equipmentId\":\"table_club\",\"x\":4,\"y\":2,\"rotation\":0,\"colorIndex\":0}]}]}";
            Assert.IsTrue(SaveService.TryFromJson(v5, out var data, out string error), error);
            Assert.AreEqual(SaveData.CurrentVersion, data.version);
            var sim = new ClubSimulation(0, _data.Find, new ClubSettings(), 1u);
            var hall = _data.Facility(1, 0, 0);
            sim.AddFacility(hall);
            CollectionAssert.IsEmpty(sim.Restore(data));
            Assert.AreEqual(0, hall.MaintenanceStaff, "the old paid maintenance becomes no staff");
            Assert.AreEqual(100f, Table(hall).Condition);
            Assert.AreEqual(6, sim.Club.Players[0].Wage, "wage kept until the first renegotiation");
            Assert.AreEqual(50 + 90, sim.Club.Players[0].ContractEndDay);
        }
    }
}
