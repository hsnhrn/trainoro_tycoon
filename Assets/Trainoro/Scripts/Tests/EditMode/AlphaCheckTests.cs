using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;
using UnityEditor;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>Alpha check: damaged saves, a full save → load → save round trip, and ways to make money out of nothing.</summary>
    public class AlphaCheckTests
    {
        static readonly RoomPlot Plot = new RoomPlot
        {
            width = 16, depth = 21, hallY0 = 6, hallY1 = 20, doorY0 = 12, doorY1 = 14, streetSide = PlotSide.West, starterDepth = 6, hallCellShift = -12,
        };

        TestData _data;
        string _dir;

        [SetUp]
        public void SetUp()
        {
            _data = new TestData();
            _dir = Path.Combine(Path.GetTempPath(), "TrainoroAlpha_" + System.Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            _data.Dispose();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        // ---------------------------------------------------------------- Set-up

        static FacilityDefinition RealHall => AssetDatabase.LoadAssetAtPath<FacilityDefinition>("Assets/Trainoro/Data/TrainingHallDefinition.asset");
        static HallSiteCatalog Sites => AssetDatabase.LoadAssetAtPath<HallSiteCatalog>("Assets/Trainoro/Data/HallSites.asset");
        static EquipmentCatalog Shop => AssetDatabase.LoadAssetAtPath<EquipmentCatalog>("Assets/Trainoro/Data/EquipmentCatalog.asset");

        static EquipmentDefinition Find(string id)
        {
            var d = Shop.Find(id);
            return d != null ? d : RealHall.rooms.furniture.FirstOrDefault(x => x != null && x.id == id);
        }

        /// <summary>The game with the real shop, halls and region (like RegionTests).</summary>
        static ClubSimulation Real(int money)
        {
            var sim = new ClubSimulation(money, Find, new ClubSettings(), 7u);
            sim.HallFactory = (id, size, town) =>
            {
                var s = Sites.Find(sim.Locality(town).SiteId, size);
                return s != null ? s.CreateEmptyState(id, RealHall) : new FacilityState(id, RealHall, new HallLayout(42, 26), 1, 0);
            };
            sim.AddFacility(new FacilityState("training_hall_1", RealHall, new HallLayout(42, 26), 1, 3));
            sim.EnsureStarted();
            sim.LeagueEnabled = true;
            return sim;
        }

        ClubSimulation Small(out FacilityState hall, int members = 20, int tables = 3, bool rooms = false, int money = 100000)
        {
            hall = _data.Facility(3, members, tables);
            if (rooms)
            {
                hall.AttachRooms(RoomLayout.WithStarterRooms(Plot, _data.Hall.rooms));
                hall.AttachHallRooms(new RoomLayout(RoomPlot.HallFloor(TestData.GridWidth / 2, TestData.GridDepth / 2), _data.Hall.rooms));
            }
            var sim = new ClubSimulation(money, _data.Find, new ClubSettings(), 5u);
            sim.AddFacility(hall);
            sim.EnsureStarted();
            return sim;
        }

        static Room Box(FacilityState f, ClubSimulation sim, int x, int y, int w, int h, bool inHall)
        {
            foreach (var (x0, y0, x1, y1) in new[] { (x, y, x + w, y), (x + w, y, x + w, y + h), (x, y + h, x + w, y + h), (x, y, x, y + h) })
            {
                var plan = f.PlanWalls(x0, y0, x1, y1, false, inHall);
                if (plan.Error != WallError.Exists) Assert.IsTrue(f.TryApplyWalls(plan, inHall, sim.Ledger, out string why), why);
            }
            var zone = inHall ? f.HallRooms : f.Rooms;
            for (int i = 0; i < 60 && !zone.RoomAt(x, y).IsBuilt; i++) sim.AdvanceDay();
            return zone.RoomAt(x, y);
        }

        static PlacedItem Put(FacilityState f, ClubSimulation sim, Room room, EquipmentDefinition def)
        {
            var zone = f.LayoutOf(room.Id);
            for (int rot = 0; rot < 2; rot++)
                for (int y = 0; y < room.Rect.h * 2; y++)
                    for (int x = 0; x < room.Rect.w * 2; x++)
                        if (zone.CheckItem(room, def, x, y, rot, keepDoorsClear: true) == PlacementError.None
                            && f.TryPlaceRoomItem(room.Id, def, x, y, rot, sim.Ledger, out var item, out _)) return item;
            Assert.Fail("no room for " + def.id);
            return null;
        }

        // ---------------------------------------------------------------- KI-161: walls and furniture

        [Test]
        public void Ki161_WallThroughARoom_KeepsTheWearAndAddonsOfItsFurniture()
        {
            var sim = Small(out var f, rooms: true);
            var plotRoom = Box(f, sim, 4, 14, 6, 6, false);
            var locker = Put(f, sim, plotRoom, _data.Locker);
            var hallRoom = Box(f, sim, 8, 5, 8, 5, true);
            var table = Put(f, sim, hallRoom, _data.Mini);
            Assert.IsTrue(f.TryBuyAddon(table.Id, _data.CourtBasket, sim.Ledger, out string why, hallRoom.Id), why);
            foreach (var i in new[] { locker, table }) { i.Condition = 55f; i.Age = 400f; i.Net = 30f; }

            // The far metre is walled off: both rooms are made anew around their furniture.
            Assert.IsTrue(f.TryApplyWalls(f.PlanWalls(9, 14, 9, 20, false), false, sim.Ledger, out why), why);
            Assert.IsTrue(f.TryApplyWalls(f.PlanWalls(15, 5, 15, 10, false, true), true, sim.Ledger, out why), why);
            var items = f.RoomLayouts.SelectMany(l => l.Rooms).SelectMany(r => r.Furniture.Items).ToList();
            foreach (var def in new[] { _data.Locker, _data.Mini })
            {
                var now = items.Single(i => i.Definition == def && i.Age > 300f);
                Assert.AreEqual(55f, now.Condition, 0.01f, "a wall is no free repair");
                Assert.AreEqual(400f, now.Age, 0.01f);
                Assert.AreEqual(30f, now.Net, 0.01f);
            }
            Assert.AreSame(_data.CourtBasket, items.Single(i => i.Definition == _data.Mini).AddonIn(AddonSlot.Basket), "the paid add-on stays");
        }

        [Test]
        public void Ki161_TakingARoomDown_PaysForTheAddonsToo()
        {
            var sim = Small(out var f, rooms: true);
            var room = Box(f, sim, 8, 5, 8, 5, true);
            var table = Put(f, sim, room, _data.Mini);
            Assert.IsTrue(f.TryBuyAddon(table.Id, _data.CourtBasket, sim.Ledger, out string why, room.Id), why);
            Assert.AreEqual(_data.Mini.SellValue + _data.CourtBasket.SellValue, f.PlanDemolishRoom(room.Id).ItemRefund);
        }

        // ---------------------------------------------------------------- KI-164 / KI-165: money

        [Test]
        public void Ki164_SellingDuringAnUpgrade_AndBuyingBack_NeverGainsMoney([Values("home", "campus")] string id)
        {
            var sim = Real(20000000);
            Assert.IsTrue(sim.TryBuyClub("willow", out _, out string r), r); // one that stays
            FacilityState hall = sim.MainFacility;
            string club = RegionClubs.HomeId;
            if (id != "home") { club = id; Assert.IsTrue(sim.TryBuyClub(id, out hall, out r), r); }
            else while (hall.Level < hall.Definition.MaxLevel - 1) { Assert.IsTrue(hall.TryUpgrade(sim.Ledger)); while (hall.IsUpgrading) sim.AdvanceDay(); }
            Assert.IsTrue(hall.TryUpgrade(sim.Ledger));
            for (int i = 0; i < 3; i++)
            {
                Assert.IsTrue(sim.TryLeaveHall(hall.Id, out r), r);
                int before = sim.Ledger.Money;
                Assert.IsTrue(sim.TryBuyClub(club, out hall, out r), r);
                Assert.IsTrue(hall.IsUpgrading, "the work goes on");
                Assert.Less(sim.SaleValue(hall), before - sim.Ledger.Money, $"round {i}");
            }
        }

        [Test]
        public void Ki165_HugeBalance_StaysAtTheTop_InsteadOfTurningNegative()
        {
            var ledger = new Ledger(int.MaxValue - 10);
            ledger.Add(5000, "income");
            Assert.AreEqual(int.MaxValue, ledger.Money);
            Assert.IsTrue(ledger.TrySpend(1000, "x"));
            Assert.AreEqual(int.MaxValue - 1000, ledger.Money);
            var poor = new Ledger(int.MinValue + 10);
            poor.Add(-5000, "costs");
            Assert.AreEqual(int.MinValue, poor.Money);
        }

        [Test]
        public void SeparatorLine_CostsThePriceOfItsColour()
        {
            var sim = Small(out var hall, tables: 1);
            _data.Barrier.colorOptions = _data.Colours.ToList();
            _data.Barrier.colorPriceFactors = new List<float> { 1f, 2f };
            int money = sim.Ledger.Money;
            Assert.IsTrue(hall.TryBuyLine(_data.Barrier, new[] { new Vector2Int(0, 25), new Vector2Int(3, 25) }, 0, sim.Ledger, out int bought, out _, out string why, 1), why);
            Assert.AreEqual(money - bought * _data.Barrier.PriceFor(1), sim.Ledger.Money);
        }
    }
}
