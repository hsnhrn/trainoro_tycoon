using System.Linq;
using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;

namespace Trainoro.Tests
{
    /// <summary>SYS-003: durability, ageing, replacing, and the balls and nets a hall uses up.</summary>
    public class DurabilityTests
    {
        TestData _data;

        [SetUp]
        public void SetUp() => _data = new TestData();

        [TearDown]
        public void TearDown() => _data.Dispose();

        MaintenanceSettings M => _data.Hall.maintenance ?? (_data.Hall.maintenance = new MaintenanceSettings());

        ClubSimulation NewClub(out FacilityState hall, int members = 10, int money = 10000)
        {
            var sim = new ClubSimulation(money, _data.Find, new ClubSettings(), 5u);
            hall = _data.Facility(1, members, 1);
            sim.AddFacility(hall);
            sim.EnsureStarted();
            return sim;
        }

        static PlacedItem Table(FacilityState hall) => hall.Layout.Items.First(i => i.Definition.isTable);

        [Test]
        public void SturdyTable_WearsSlower_AndLastsLonger()
        {
            var sim = NewClub(out var hall);
            var t = Table(hall);
            float life = hall.LifeDaysOf(t);
            t.Definition.durability = 2f;
            sim.AdvanceDay();
            Assert.AreEqual(99.5f, t.Condition, 1e-3, "full hall: 1 point a day ÷ durability 2");
            Assert.AreEqual(life * 2f, hall.LifeDaysOf(t), 1e-3);
        }

        [Test]
        public void OldItem_CannotBeRepairedTo100_AndWearsOut()
        {
            NewClub(out var hall);
            var t = Table(hall);
            float life = hall.LifeDaysOf(t);
            t.Age = life * M.ageingStartsAt;
            Assert.AreEqual(100f, hall.MaxConditionOf(t), 1e-3, "no ageing in the first half of its life");
            t.Age = life * (1f + M.ageingStartsAt) / 2f;
            Assert.AreEqual((100f + M.endOfLifeMax) / 2f, hall.MaxConditionOf(t), 1e-2, "halfway between: halfway down");
            Assert.IsTrue(hall.Ageing(t));
            Assert.IsFalse(hall.WornOut(t));
            t.Age = life * 2f;
            Assert.AreEqual(M.endOfLifeMax, hall.MaxConditionOf(t), 1e-3, "no lower than the end-of-life cap");
            Assert.IsTrue(hall.WornOut(t));
        }

        [Test]
        public void Repairs_StopAtTheMaximum_ForItsAge()
        {
            var sim = NewClub(out var hall, money: 100000);
            var t = Table(hall);
            t.Age = hall.LifeDaysOf(t) * 0.75f; // max about 85 %
            t.Condition = 60f;
            M.overhaulDaysPerPoint = 0f; // MAINT-007: no overhauls here (they would raise the cap)
            hall.SetMaintenanceStaff(5);
            sim.AdvanceDay();
            Assert.AreEqual(hall.MaxConditionOf(t), t.Condition, 1e-3);
            Assert.Less(t.Condition, 90f);
            Assert.IsFalse(hall.ManagerCanRepair(t), "nothing left the manager could add");
        }

        [Test]
        public void WornOutTable_GivesNoPlaces_UntilReplaced()
        {
            var sim = NewClub(out var hall, money: 100000);
            var t = Table(hall);
            int cap = hall.Capacity;
            t.Age = hall.LifeDaysOf(t) * 2f;
            t.Condition = hall.MaxConditionOf(t);
            Assert.AreEqual(0, hall.Capacity);
            Assert.AreEqual(1, hall.WornOutItems);
            int cost = hall.ReplaceCost(t);
            Assert.AreEqual(t.Definition.PriceFor(t.ColorIndex) - t.Definition.SellValueFor(t.ColorIndex), cost, "never dearer than sell + buy");
            int money = sim.Ledger.Money;
            Assert.IsTrue(hall.TryReplace(t, sim.Ledger, out string reason), reason);
            Assert.AreEqual(money - cost, sim.Ledger.Money);
            Assert.AreEqual(100f, t.Condition);
            Assert.AreEqual(0f, t.Age);
            Assert.AreEqual(cap, hall.Capacity);
        }

        [Test]
        public void Replace_NeedsTheMoney()
        {
            var sim = NewClub(out var hall, money: 10);
            Assert.IsFalse(hall.TryReplace(Table(hall), sim.Ledger, out string reason));
            StringAssert.Contains("costs", reason);
        }

        [Test]
        public void Balls_AreUsedUp_AndAutoRestockBuysABox()
        {
            var sim = NewClub(out var hall, money: 100000);
            Assert.AreEqual(M.startBalls, hall.Balls);
            Assert.IsTrue(hall.AutoRestock);
            Assert.AreEqual(M.ballsPerTablePerDay, hall.BallsPerDay, 1e-3, "one full table");
            int days = 0, money = sim.Ledger.Money;
            while (hall.Balls >= M.restockBelowBalls + M.ballsPerTablePerDay && days < 200) { sim.AdvanceDay(); days++; }
            Assert.Less(days, 200);
            int before = hall.Balls;
            sim.AdvanceDay();
            Assert.Greater(hall.Balls, before, "a box was bought");
            Assert.Greater(sim.Ledger.Finance.LastDay.Get(FinanceCategory.Maintenance) * -1, 0);
        }

        [Test]
        public void NoBalls_NoPlay_WithAutoRestockOff()
        {
            var sim = NewClub(out var hall, money: 100000);
            hall.SetAutoRestock(false);
            int guard = 0;
            while (hall.Balls > 0 && guard++ < 500) sim.AdvanceDay();
            Assert.IsTrue(hall.OutOfBalls);
            Assert.AreEqual(0, hall.Capacity, "nobody plays without balls");
            Assert.IsTrue(hall.TryBuySupplies(false, sim.Ledger, out string reason), reason);
            Assert.AreEqual(M.ballBox, hall.Balls);
            Assert.Greater(hall.Capacity, 0);
        }

        [Test]
        public void InDebt_BallsAndNetsAreStillBought_AndStaffCanGo() // KI-146
        {
            var sim = NewClub(out var hall, money: 100000);
            StaffMember s = null;
            foreach (var c in sim.Club.Staff.Candidates) if (c.Job == StaffJob.Maintenance) s = c; // needs no room
            Assert.IsTrue(sim.TryHireStaff(s.Id, hall, out string why), why);
            sim.Ledger.Add(-200000, "test");
            for (int i = 0; i < 120; i++) sim.AdvanceDay();
            Assert.Less(sim.Ledger.Money, 0);
            Assert.IsFalse(hall.OutOfBalls);
            Assert.AreEqual(0, hall.TablesWithoutNet);
            int money = sim.Ledger.Money;
            Assert.IsTrue(sim.TryDismissStaff(s.Id, out why), why);
            Assert.AreEqual(money - sim.Club.StaffSeverance(s), sim.Ledger.Money);
        }

        [Test]
        public void WornNet_GetsASpare_AndWithoutOneTheTableStops()
        {
            var sim = NewClub(out var hall, money: 100000);
            hall.SetAutoRestock(false);
            var t = Table(hall);
            int spares = hall.Nets;
            t.Net = 1f;
            sim.AdvanceDay();
            Assert.AreEqual(100f, t.Net, 1e-3, "a spare net was fitted");
            Assert.AreEqual(spares - 1, hall.Nets);
            while (hall.Nets > 0) { t.Net = 1f; sim.AdvanceDay(); }
            t.Net = 1f;
            sim.AdvanceDay();
            Assert.AreEqual(0f, t.Net);
            Assert.AreEqual(1, hall.TablesWithoutNet);
            Assert.AreEqual(0, hall.Capacity);
            Assert.IsTrue(hall.TryBuySupplies(true, sim.Ledger, out string reason), reason);
            Assert.AreEqual(100f, t.Net, 1e-3, "a bought net goes straight on");
            Assert.AreEqual(0, hall.TablesWithoutNet);
        }

        [Test]
        public void Save_KeepsAgeNetAndSupplies_OldSavesGetTheStartingStock()
        {
            var sim = NewClub(out var hall, money: 100000);
            var t = Table(hall);
            for (int i = 0; i < 5; i++) sim.AdvanceDay();
            t.Net = 42f;
            hall.SetAutoRestock(false);
            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out string error), error);

            var copy = new ClubSimulation(0, _data.Find, new ClubSettings(), 1u);
            var copyHall = _data.Facility(1, 0, 0);
            copy.AddFacility(copyHall);
            CollectionAssert.IsEmpty(copy.Restore(data));
            Assert.AreEqual(t.Age, Table(copyHall).Age, 1e-3);
            Assert.AreEqual(42f, Table(copyHall).Net, 1e-3);
            Assert.AreEqual(hall.Balls, copyHall.Balls);
            Assert.AreEqual(hall.Nets, copyHall.Nets);
            Assert.IsFalse(copyHall.AutoRestock);

            // An older save has none of these fields.
            data.facilities[0].balls = -1; data.facilities[0].nets = -1; data.facilities[0].manualRestock = false;
            foreach (var it in data.facilities[0].items) { it.age = 0f; it.net = -1f; }
            var old = new ClubSimulation(0, _data.Find, new ClubSettings(), 1u);
            var oldHall = _data.Facility(1, 0, 0);
            old.AddFacility(oldHall);
            CollectionAssert.IsEmpty(old.Restore(data));
            Assert.AreEqual(M.startBalls, oldHall.Balls);
            Assert.AreEqual(M.startNets, oldHall.Nets);
            Assert.IsTrue(oldHall.AutoRestock);
            Assert.AreEqual(100f, Table(oldHall).Net);
        }
    }
}
