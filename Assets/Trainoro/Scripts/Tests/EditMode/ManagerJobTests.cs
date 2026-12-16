using System.Linq;
using NUnit.Framework;
using Trainoro.Simulation;

namespace Trainoro.Tests
{
    /// <summary>CAM-004: the manager repairs worn equipment for free and coaching is in ManagerChatTests.</summary>
    public class ManagerJobTests
    {
        TestData _data;

        [SetUp]
        public void SetUp() => _data = new TestData();

        [TearDown]
        public void TearDown() => _data.Dispose();

        /// <summary>A full hall with no maintenance staff: its table loses one condition point a day.</summary>
        ClubSimulation WornClub(out FacilityState hall, out PlacedItem table, int days)
        {
            var sim = new ClubSimulation(100000, _data.Find, new ClubSettings(), 5u);
            hall = _data.Facility(1, 10, 1);
            sim.AddFacility(hall);
            sim.EnsureStarted();
            for (int i = 0; i < days; i++) sim.AdvanceDay();
            table = hall.Layout.Items.First(i => i.Definition.isTable);
            return sim;
        }

        [Test]
        public void Repair_RestoresConditionForFree_WithinTheDailyAllowance()
        {
            var sim = WornClub(out var hall, out var table, 200); // at least 0.25 a day even if members leave
            float worn = table.Condition;
            Assert.Less(worn, 70f, "setup: the table is worn");
            int money = sim.Ledger.Money;

            Assert.IsTrue(hall.ManagerCanRepair(table));
            Assert.AreEqual(25f, hall.ManagerRepair(table), 1e-4f);
            Assert.AreEqual(worn + 25f, table.Condition, 1e-4f);
            Assert.AreEqual(money, sim.Ledger.Money, "the manager's repair is free");

            Assert.AreEqual(25f, hall.ManagerRepair(table), 1e-4f);
            Assert.AreEqual(50f, hall.ManagerRepairToday, 1e-4f);
            Assert.IsFalse(hall.ManagerCanRepair(table), "50 points a day at most");
            Assert.AreEqual(0f, hall.ManagerRepair(table));

            sim.AdvanceDay();
            Assert.AreEqual(0f, hall.ManagerRepairToday, "a new day, a new allowance");
            Assert.IsTrue(hall.ManagerCanRepair(table) == table.Condition < 95f);
        }

        [Test]
        public void Repair_NeedsWornEquipment()
        {
            WornClub(out var hall, out var table, 2);
            Assert.Greater(table.Condition, 95f);
            Assert.IsFalse(hall.ManagerCanRepair(table));
            Assert.AreEqual(0f, hall.ManagerRepair(table));
            Assert.IsFalse(hall.ManagerCanRepair(null));
        }

        [Test]
        public void WorkerNames_FitTheBody()
        {
            for (int i = 0; i < 40; i++)
            {
                Assert.AreNotEqual(NameGenerator.FirstName(i, true), NameGenerator.FirstName(i, false));
                StringAssert.DoesNotMatch("^(Mia|Sofia|Emma|Maya)$", NameGenerator.FirstName(i, false), "CHAR-007: a man is not called Mia");
                StringAssert.DoesNotMatch("^(Leon|Omar|Noah|Erik)$", NameGenerator.FirstName(i, true));
            }
        }

        [Test]
        public void Repairs_KneelAtLowItems_StandAtWallAndTallOnes()
        {
            var low = UnityEngine.ScriptableObject.CreateInstance<EquipmentDefinition>();
            var tall = UnityEngine.ScriptableObject.CreateInstance<EquipmentDefinition>();
            var wall = UnityEngine.ScriptableObject.CreateInstance<EquipmentDefinition>();
            try
            {
                low.heightRange = new UnityEngine.Vector2(0f, 0.76f);   // a table
                tall.heightRange = new UnityEngine.Vector2(0f, 1.8f);   // a vending machine
                wall.heightRange = new UnityEngine.Vector2(1.4f, 2f); wall.onWall = true; // a TV
                Assert.IsTrue(MaintenanceCrew.KneelFor(low));
                Assert.IsFalse(MaintenanceCrew.KneelFor(tall));
                Assert.IsFalse(MaintenanceCrew.KneelFor(wall));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(low);
                UnityEngine.Object.DestroyImmediate(tall);
                UnityEngine.Object.DestroyImmediate(wall);
            }
        }

        [Test]
        public void Messages_SayWhatHappened()
        {
            StringAssert.Contains("62% → 87%", WalkModeController.FixMessage("Club table", 62f, 87f, 25f, 50f));
            StringAssert.DoesNotContain("$", WalkModeController.FixMessage("Club table", 62f, 87f, 25f, 50f));
            StringAssert.Contains("all the repairing", WalkModeController.FixMessage("Club table", 62f, 87f, 50f, 50f));
            StringAssert.Contains("Club table", WalkModeController.CallMessage("Club table"));
            StringAssert.Contains("hire maintenance staff", MaintenanceCrew.BreakdownMessage("Wall TV", "", 30f, 0, true));
            StringAssert.Contains("(G)", MaintenanceCrew.BreakdownMessage("Wall TV", " in the Reception", 30f, 1, true));
            StringAssert.Contains("the Wall TV in the Reception is down to 30%", MaintenanceCrew.BreakdownMessage("Wall TV", " in the Reception", 30f, 1, false));
            // MAINT-002: what the maintenance staff say
            StringAssert.Contains("Fixing the Club table", MaintenanceCrew.StaffLine("Sam", 2, "Club table", 60f, 0, 1, false, 0));
            StringAssert.Contains("On my way to the Vending machine (40%)", MaintenanceCrew.StaffLine("Sam", 1, "Vending machine", 40f, 2, 1, false, 0));
            StringAssert.Contains("2 more jobs", MaintenanceCrew.StaffLine("Sam", 1, "Vending machine", 40f, 2, 1, false, 0));
            StringAssert.Contains("Waiting for the game on the Club table to finish (80%)", MaintenanceCrew.StaffLine("Sam", 3, "Club table", 80f, 0, 1, false, 0)); // KI-101
            StringAssert.Contains("All quiet", MaintenanceCrew.StaffLine("Sam", 0, null, 100f, 0, 1, false, 0));
            StringAssert.Contains("another pair of hands", MaintenanceCrew.StaffLine("Sam", 0, null, 100f, 0, 1, true, 0));
            StringAssert.Contains("1 machine is broken", MaintenanceCrew.StaffLine("Sam", 0, null, 100f, 0, 1, false, 1));
        }
    }
}
