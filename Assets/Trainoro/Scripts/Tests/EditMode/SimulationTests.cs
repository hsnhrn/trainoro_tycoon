using System.Collections.Generic;
using NUnit.Framework;
using Trainoro.Simulation;

namespace Trainoro.Tests
{
    /// <summary>Member growth, daily accounting, upgrades and the clock. Uses the default 5-level definition.
    /// The test hall (1 table touching two walls, no separators / furniture, fair prices) sits at 70 happiness (space 100, value 70, separators 62.5, comfort 40).</summary>
    public class SimulationTests
    {
        TestData _data;
        FacilityDefinition _def;

        [SetUp]
        public void SetUp()
        {
            _data = new TestData(); // hall with 1 placed table: capacity 10, $10 fee, $20 upkeep; join rate 0.25
            _def = _data.Hall;
        }

        [TearDown]
        public void TearDown() => _data.Dispose();

        ClubSimulation NewClub(out FacilityState hall, int money, int startLevel = 1, int startMembers = 3)
        {
            var sim = new ClubSimulation(money);
            hall = _data.Facility(startLevel, startMembers);
            sim.AddFacility(hall);
            return sim;
        }

        // ---------------------------------------------------------------- Ledger

        [Test]
        public void Ledger_TrySpend_DeductsWhenAffordable_RejectsOverspendAndNegative()
        {
            var ledger = new Ledger(100);
            Assert.IsTrue(ledger.TrySpend(60, "a"));
            Assert.AreEqual(40, ledger.Money);
            Assert.IsFalse(ledger.TrySpend(41, "b"));
            Assert.IsFalse(ledger.TrySpend(-5, "c"));
            Assert.AreEqual(40, ledger.Money);
        }

        [Test]
        public void Ledger_Add_AllowsNegativeBalance_AndRaisesEvent()
        {
            var ledger = new Ledger(10);
            int lastDelta = 0;
            ledger.MoneyChanged += (bal, delta, reason) => lastDelta = delta;
            ledger.Add(-30, "upkeep");
            Assert.AreEqual(-20, ledger.Money);
            Assert.AreEqual(-30, lastDelta);
        }

        // ---------------------------------------------------------------- Members

        [Test]
        public void StartMembers_AreClampedToCapacity()
        {
            var f = _data.Facility(1, 999);
            Assert.AreEqual(10, f.Members);
        }

        [Test]
        public void MemberGrowth_FollowsJoinRateScaledByHappiness_RoundedUp()
        {
            var sim = NewClub(out var hall, 1000, 1, 3);
            sim.AdvanceDay(); // happiness 70 → factor (70 − 50) / 30 = 0.67: free 7 × 0.25 × 0.67 = 1.17 → 2
            Assert.AreEqual(5, hall.Members);
            sim.AdvanceDay(); // free 5 × 0.25 × 0.67 = 0.83 → 1
            Assert.AreEqual(6, hall.Members);
        }

        [Test]
        public void MemberGrowth_NeverExceedsCapacity()
        {
            var sim = NewClub(out var hall, 1000, 1, 0);
            hall.SetMaintenanceStaff(1); // MAINT-006: a table worn below 50 % gives no places
            for (int i = 0; i < 60; i++)
            {
                sim.AdvanceDay();
                Assert.LessOrEqual(hall.Members, hall.Capacity);
            }
            Assert.AreEqual(hall.Capacity, hall.Members);
        }

        // ---------------------------------------------------------------- Accounting

        [Test]
        public void DailyAccounting_AddsFeesAndDeductsUpkeep()
        {
            _def.levels[0].visitorDemand = 0f; // members only
            var sim = NewClub(out var hall, 1000, 1, 3);
            sim.AdvanceDay(); // 3 regulars × $10 + 2 newcomers (SYS-001: a casual $7, a regular $10) − $25 upkeep = +$22
            Assert.AreEqual(2, sim.Day);
            Assert.AreEqual(47, hall.LastDayIncome);
            Assert.AreEqual(25, hall.LastDayUpkeep);
            Assert.AreEqual(1022, sim.Ledger.Money);
        }

        [Test]
        public void DailyAccounting_UpkeepCanDriveBalanceNegative()
        {
            var sim = NewClub(out var hall, 0, 1, 0);
            _def.levels[0].visitorDemand = 0f;
            hall.SetMemberFee(0);
            sim.AdvanceDay();
            Assert.AreEqual(-25, sim.Ledger.Money);
        }

        // ---------------------------------------------------------------- Upgrades

        [Test]
        public void Upgrade_DeductsCost_AndStartsConstruction()
        {
            var sim = NewClub(out var hall, 2500, 1, 3);
            Assert.IsTrue(hall.TryUpgrade(sim.Ledger));
            Assert.AreEqual(500, sim.Ledger.Money); // L2 costs 2000
            Assert.AreEqual(1, hall.Level);
            Assert.AreEqual(2, hall.UpgradeDaysLeft);
            Assert.IsTrue(hall.IsUpgrading);
        }

        [Test]
        public void Upgrade_CompletesAfterConstructionDays_AndRaisesLevelCompleted()
        {
            var sim = NewClub(out var hall, 2000, 1, 3);
            var completed = new List<int>();
            hall.LevelCompleted += completed.Add;
            hall.TryUpgrade(sim.Ledger);

            sim.AdvanceDay();
            Assert.AreEqual(1, hall.Level);
            sim.AdvanceDay();
            Assert.AreEqual(2, hall.Level);
            Assert.IsFalse(hall.IsUpgrading);
            Assert.AreEqual(10, hall.Capacity); // still 1 table placed; capacity grows only when a table is bought
            CollectionAssert.AreEqual(new[] { 2 }, completed);
        }

        [Test]
        public void Upgrade_RejectedWhenUnaffordable_MoneyUnchanged()
        {
            var sim = NewClub(out var hall, 1000, 1, 3);
            Assert.IsFalse(hall.CanUpgrade(sim.Ledger, out string reason));
            StringAssert.Contains("1,000", reason);
            Assert.IsFalse(hall.TryUpgrade(sim.Ledger));
            Assert.AreEqual(1000, sim.Ledger.Money);
        }

        [Test]
        public void Upgrade_RejectedWhileUnderConstruction()
        {
            var sim = NewClub(out var hall, 100000, 1, 3);
            Assert.IsTrue(hall.TryUpgrade(sim.Ledger));
            int money = sim.Ledger.Money;
            Assert.IsFalse(hall.TryUpgrade(sim.Ledger));
            Assert.AreEqual(money, sim.Ledger.Money);
        }

        [Test]
        public void Upgrade_RejectedAtMaxLevel()
        {
            var sim = NewClub(out var hall, 100000, 5, 3);
            Assert.IsTrue(hall.IsMaxLevel);
            Assert.IsNull(hall.Next);
            Assert.IsFalse(hall.CanUpgrade(sim.Ledger, out string reason));
            Assert.AreEqual("Maximum level reached", reason);
        }

        [Test]
        public void Upgrade_WithZeroConstructionDays_CompletesImmediately()
        {
            _def.levels[1].constructionDays = 0;
            var sim = NewClub(out var hall, 2000, 1, 3);
            Assert.IsTrue(hall.TryUpgrade(sim.Ledger));
            Assert.AreEqual(2, hall.Level);
            Assert.IsFalse(hall.IsUpgrading);
        }

        [Test]
        public void AddFacility_RejectsDuplicateIds()
        {
            var sim = NewClub(out _, 0, 1, 0);
            Assert.Throws<System.InvalidOperationException>(
                () => sim.AddFacility(_data.Facility()));
        }

        // ---------------------------------------------------------------- Clock

        [Test]
        public void Clock_Tick_ReturnsWholeDays_ScaledBySpeed_AndStopsWhenPaused()
        {
            var clock = new SimulationClock(5f);
            Assert.AreEqual(0, clock.Tick(4f));
            Assert.AreEqual(1, clock.Tick(1f));
            clock.SetSpeed(4f);
            Assert.AreEqual(4, clock.Tick(5f));
            clock.SetSpeed(0f);
            Assert.IsTrue(clock.IsPaused);
            Assert.AreEqual(0, clock.Tick(100f));
        }
    }
}
