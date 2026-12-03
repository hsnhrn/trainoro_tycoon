using System.Linq;
using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;

namespace Trainoro.Tests
{
    /// <summary>BUILD-004: court add-ons (ball robot, court basket) on tables: buying rules, training, comfort, money, save.</summary>
    public class CourtAddonTests
    {
        TestData _data;

        [SetUp] public void SetUp() => _data = new TestData();
        [TearDown] public void TearDown() => _data.Dispose();

        static PlacedItem Table(FacilityState hall, int n = 0) => hall.Layout.Items.Where(i => i.Definition.isTable).ElementAt(n);

        [Test]
        public void Robot_RaisesTrainingOnItsCourt_WeightedByCapacity()
        {
            var hall = _data.Facility(startLevel: 2, tables: 2);
            var ledger = new Ledger(10000);
            float before = hall.TrainingQuality;
            Assert.IsTrue(hall.TryBuyAddon(Table(hall).Id, _data.Robot, ledger, out string r), r);
            Assert.AreEqual(before * 1.1f, hall.TrainingQuality, 1e-4, "one of two equal courts at +20 % → +10 % for the hall");
            Assert.IsTrue(hall.TryBuyAddon(Table(hall, 1).Id, _data.Robot, ledger, out r), r);
            Assert.IsTrue(hall.TryBuyAddon(Table(hall, 1).Id, _data.CourtBasket, ledger, out r), r);
            Assert.AreEqual(before * (1.2f + 1.25f) / 2f, hall.TrainingQuality, 1e-4);
            Assert.AreEqual(1f, hall.AverageTableQuality, 1e-5, "fees still follow the tables only");
        }

        [Test]
        public void Buying_ChargesThePrice_OneOfEachSlot_TablesOnly_LevelAndMoney()
        {
            var hall = _data.Facility(startLevel: 1, tables: 1);
            var ledger = new Ledger(1000);
            int table = Table(hall).Id;
            Assert.IsFalse(hall.CanBuyAddon(table, _data.Robot, ledger, out string r));
            StringAssert.Contains("level 2", r);
            Assert.IsTrue(hall.TryBuyAddon(table, _data.CourtBasket, ledger, out r), r);
            Assert.AreEqual(1000 - 120, ledger.Money);
            Assert.IsFalse(hall.TryBuyAddon(table, _data.CourtBasket, ledger, out r), "one basket per table");
            Assert.AreEqual(880, ledger.Money);

            Assert.IsTrue(hall.Layout.TryPlace(_data.Bench, 0, 20, 0, out var bench, out _));
            Assert.IsFalse(hall.CanBuyAddon(bench.Id, _data.CourtBasket, ledger, out r), "benches take no add-ons");

            var rich = _data.Facility(startLevel: 2, tables: 1);
            var poor = new Ledger(500);
            Assert.IsFalse(rich.CanBuyAddon(Table(rich).Id, _data.Robot, poor, out r));
            StringAssert.Contains("Need $300", r);
        }

        [Test]
        public void Shop_OffersAnAddon_OnlyWhileSomeTableCanTakeIt()
        {
            var hall = _data.Facility(startLevel: 2, tables: 2);
            var ledger = new Ledger(5000);
            Assert.IsTrue(hall.CanFitAddonSomewhere(_data.Robot, ledger, out string r), r);
            hall.TryBuyAddon(Table(hall).Id, _data.Robot, ledger, out _);
            Assert.IsTrue(hall.CanFitAddonSomewhere(_data.Robot, ledger, out r), "the second table is still free");
            hall.TryBuyAddon(Table(hall, 1).Id, _data.Robot, ledger, out _);
            Assert.IsFalse(hall.CanFitAddonSomewhere(_data.Robot, ledger, out r));
            StringAssert.Contains("Every table already has", r);
            Assert.IsTrue(hall.CanFitAddonSomewhere(_data.CourtBasket, ledger, out r), "other slot still free");
            Assert.IsFalse(hall.CanFitAddonSomewhere(_data.Robot, new Ledger(100), out r));

            var low = _data.Facility(startLevel: 1, tables: 1);
            Assert.IsFalse(low.CanFitAddonSomewhere(_data.Robot, ledger, out r));
            StringAssert.Contains("level 2", r);
        }

        [Test]
        public void SellingAddon_Refunds_SellingTable_IncludesItsAddons()
        {
            var hall = _data.Facility(startLevel: 2, tables: 1);
            var ledger = new Ledger(5000);
            int table = Table(hall).Id;
            hall.TryBuyAddon(table, _data.Robot, ledger, out _);
            hall.TryBuyAddon(table, _data.CourtBasket, ledger, out _);
            Assert.IsTrue(hall.TrySellAddon(table, AddonSlot.Basket, ledger, out int refund));
            Assert.AreEqual(60, refund);
            Assert.IsNull(Table(hall).AddonIn(AddonSlot.Basket));
            int before = ledger.Money;
            Assert.IsTrue(hall.TrySell(table, ledger, out refund));
            Assert.AreEqual(_data.Table.SellValueFor(0) + 400, refund, "table + robot refund");
            Assert.AreEqual(before + refund, ledger.Money);
        }

        [Test]
        public void MovingATable_KeepsItsAddons()
        {
            var hall = _data.Facility(startLevel: 2, tables: 1);
            var ledger = new Ledger(5000);
            var t = Table(hall);
            hall.TryBuyAddon(t.Id, _data.Robot, ledger, out _);
            Assert.IsTrue(hall.TryMove(t.Id, t.X + 14, t.Y, 1, out string r), r);
            Assert.AreSame(_data.Robot, Table(hall).AddonIn(AddonSlot.Robot));
        }

        [Test]
        public void Addons_AddComfort_AndRepairCosts()
        {
            var hall = _data.Facility(startLevel: 2, tables: 1);
            var ledger = new Ledger(5000);
            float comfortBefore = Happiness.Evaluate(hall.Layout, hall.TableCapacity, new HappinessSettings()).comfort;
            int upkeepBefore = hall.EstimatedMaintenance;
            hall.TryBuyAddon(Table(hall).Id, _data.Robot, ledger, out _);
            hall.TryBuyAddon(Table(hall).Id, _data.CourtBasket, ledger, out _);
            Assert.Greater(Happiness.Evaluate(hall.Layout, hall.TableCapacity, new HappinessSettings()).comfort, comfortBefore);
            Assert.Greater(hall.EstimatedMaintenance, upkeepBefore, "add-ons wear and are repaired with the table");
        }

        [Test]
        public void SquadTrainsFaster_OnACourtWithARobot()
        {
            var plain = _data.Facility(startLevel: 2, tables: 1);
            var robot = _data.Facility(startLevel: 2, tables: 1);
            robot.TryBuyAddon(Table(robot).Id, _data.Robot, new Ledger(5000), out _);
            var club = new ClubSimulation(10000, _data.Find, new ClubSettings(), 3u);
            club.AddFacility(plain);
            club.EnsureStarted();
            if (club.Club.Players.Count == 0)
            {
                if (club.Club.PlayerCandidates.Count == 0) club.Club.RefreshCandidates(club.Day);
                Assert.IsTrue(club.TrySignPlayer(club.Club.PlayerCandidates[0].Id, out string why), why);
            }
            var p = club.Club.Players.First();
            Assert.AreEqual(club.Club.DailyGain(p, plain.TrainingQuality) * 1.2f, club.Club.DailyGain(p, robot.TrainingQuality), 1e-5);
        }

        [Test]
        public void Save_RoundTrip_KeepsAddons_OldSavesHaveNone()
        {
            var sim = new ClubSimulation(10000, _data.Find, new ClubSettings(), 5u);
            var hall = _data.Facility(startLevel: 2, tables: 2);
            sim.AddFacility(hall);
            sim.EnsureStarted();
            hall.TryBuyAddon(Table(hall).Id, _data.Robot, sim.Ledger, out _);
            hall.TryBuyAddon(Table(hall).Id, _data.CourtBasket, sim.Ledger, out _);
            var json = SaveService.ToJson(sim.CreateSaveData());
            Assert.IsTrue(SaveService.TryFromJson(json, out var data, out string error), error);

            var copy = new ClubSimulation(0, _data.Find, new ClubSettings(), 5u);
            var copyHall = _data.Facility(startLevel: 1, tables: 0);
            copy.AddFacility(copyHall);
            copy.Restore(data);
            Assert.AreEqual(2, Table(copyHall).Addons.Count);
            Assert.AreEqual(0, Table(copyHall, 1).Addons.Count);
            Assert.AreEqual(hall.TrainingQuality, copyHall.TrainingQuality, 1e-5);

            // A save from before BUILD-004 has no "addons" field.
            string old = json.Replace("\"addons\"", "\"addonsX\"");
            Assert.IsTrue(SaveService.TryFromJson(old, out var oldData, out error), error);
            var oldCopy = new ClubSimulation(0, _data.Find, new ClubSettings(), 5u);
            var oldHall = _data.Facility(startLevel: 1, tables: 0);
            oldCopy.AddFacility(oldHall);
            oldCopy.Restore(oldData);
            Assert.IsTrue(oldHall.Layout.Items.All(i => i.Addons.Count == 0));
        }
    }
}
