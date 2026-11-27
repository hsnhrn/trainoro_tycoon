using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>Grid placement, purchase rules (level, table limit, money), move, sell and layout persistence.</summary>
    public class PlacementTests
    {
        TestData _data;

        [SetUp] public void SetUp() => _data = new TestData();
        [TearDown] public void TearDown() => _data.Dispose();

        ClubSimulation Club(int money, out FacilityState hall, int level = 1, int tables = 1)
        {
            var sim = new ClubSimulation(money, _data.Find);
            hall = _data.Facility(level, 0, tables);
            sim.AddFacility(hall);
            return sim;
        }

        // ---------------------------------------------------------------- Grid

        [Test]
        public void Layout_RejectsTableWhoseSmallZoneLeavesTheHall()
        {
            var layout = new HallLayout(TestData.GridWidth, TestData.GridDepth);
            Assert.AreEqual(PlacementError.OutOfBounds, layout.Check(_data.Table, 1, 2, 0));  // small zone x = -1
            Assert.AreEqual(PlacementError.OutOfBounds, layout.Check(_data.Table, 35, 18, 0)); // ends at 43 > 42
            Assert.AreEqual(PlacementError.None, layout.Check(_data.Table, 34, 19, 0));        // touches the far corner
        }

        [Test]
        public void Layout_RejectsPhysicalOverlap()
        {
            var layout = _data.Layout(1); // club table at (4,2) 6×4
            Assert.AreEqual(PlacementError.Overlaps, layout.Check(_data.Bench, 5, 3, 0));
        }

        [Test]
        public void Layout_RejectsBlockedArea()
        {
            var layout = new HallLayout(TestData.GridWidth, TestData.GridDepth);
            layout.Block(new GridRect(0, 11, 4, 4));
            Assert.AreEqual(PlacementError.Blocked, layout.Check(_data.Bench, 0, 12, 0));
            Assert.AreEqual(PlacementError.None, layout.Check(_data.Bench, 4, 12, 0));
        }

        [Test]
        public void Rotation_SwapsFootprintAndZone()
        {
            Assert.AreEqual(new Vector2Int(6, 4), _data.Table.FootprintFor(0));
            Assert.AreEqual(new Vector2Int(4, 6), _data.Table.FootprintFor(1));
            Assert.AreEqual(new GridRect(0, 0, 8, 14), _data.Table.ZoneAt(2, 4, 1, SpaceTier.Optimal));
            Assert.AreEqual(new GridRect(1, 2, 6, 10), _data.Table.MinZoneAt(2, 4, 1));
            var layout = new HallLayout(TestData.GridWidth, TestData.GridDepth);
            Assert.AreEqual(PlacementError.None, layout.Check(_data.Table, 1, 4, 1));
            Assert.AreEqual(PlacementError.OutOfBounds, layout.Check(_data.Table, 0, 4, 1));
        }

        // ---------------------------------------------------------------- Buying

        [Test]
        public void Buy_DeductsPrice_AddsTable_AndCapacity()
        {
            var sim = Club(5000, out var hall, level: 2);
            Assert.AreEqual(10, hall.Capacity);
            var c = TestData.TableCell(1);
            Assert.IsTrue(hall.TryBuy(_data.Table, c.x, c.y, 0, sim.Ledger, out var item, out string reason), reason);
            Assert.AreEqual(4600, sim.Ledger.Money);
            Assert.AreEqual(2, hall.Tables);
            Assert.AreEqual(20, hall.Capacity);
            Assert.AreEqual(c.x, item.X);
        }

        [Test]
        public void Buy_HasNoTableLimit_OnlySpaceLimitsTables()
        {
            var sim = Club(50000, out var hall, level: 1);
            for (int i = 1; i < 6; i++)
            {
                var c = TestData.TableCell(i);
                Assert.IsTrue(hall.TryBuy(_data.Table, c.x, c.y, 0, sim.Ledger, out _, out string r), r);
            }
            Assert.AreEqual(6, hall.Tables); // far beyond the old level-1 limit of 1
            Assert.IsTrue(hall.CanBuy(_data.Table, sim.Ledger, out _));
        }

        [Test]
        public void Buy_WhereItDoesNotFit_ChargesNothing()
        {
            var sim = Club(5000, out var hall, level: 2);
            Assert.IsFalse(hall.TryBuy(_data.Table, 8, 3, 0, sim.Ledger, out var item, out string reason)); // on the table
            Assert.IsNull(item);
            Assert.IsFalse(hall.TryBuy(_data.Table, 38, 3, 0, sim.Ledger, out _, out reason));            // off the hall
            Assert.IsFalse(hall.TryBuyLine(_data.Barrier, new[] { new Vector2Int(5, 3) }, 0, sim.Ledger, out int n, out _, out _));
            Assert.AreEqual(0, n);
            Assert.AreEqual(5000, sim.Ledger.Money);
            Assert.AreEqual(1, hall.Layout.Items.Count);
        }

        [Test]
        public void Buy_RejectsEquipmentAboveHallLevel()
        {
            var sim = Club(5000, out var hall, level: 1); // bench needs level 2
            Assert.IsFalse(hall.TryBuy(_data.Bench, 0, 20, 0, sim.Ledger, out _, out string reason));
            StringAssert.Contains("level 2", reason);
            Assert.AreEqual(5000, sim.Ledger.Money);
        }

        [Test]
        public void Buy_RejectsUnaffordable_AndInvalidSpots_WithoutCharging()
        {
            var sim = Club(100, out var hall, level: 2);
            Assert.IsFalse(hall.TryBuy(_data.Bench, 0, 20, 0, sim.Ledger, out _, out string reason));
            StringAssert.Contains("Need $20 more", reason);

            sim.Ledger.Add(1000, "test");
            Assert.IsFalse(hall.TryBuy(_data.Bench, 5, 3, 0, sim.Ledger, out _, out reason)); // on the table
            Assert.AreEqual("Overlaps another item", reason);
            Assert.IsFalse(hall.TryBuy(_data.Bench, 0, 1, 0, sim.Ledger, out _, out reason)); // in its small play zone
            StringAssert.StartsWith("Too cramped", reason);
            Assert.AreEqual(1100, sim.Ledger.Money);
            Assert.AreEqual(1, hall.Layout.Items.Count);
        }

        // ---------------------------------------------------------------- Move / sell

        [Test]
        public void Move_RelocatesItem_IgnoresOwnZone_RejectsZoneOverlap()
        {
            var sim = Club(5000, out var hall, level: 2, tables: 2); // tables at (4,2) and (18,2)
            var first = hall.Layout.Items[0];
            Assert.IsTrue(hall.TryMove(first.Id, 4, 3, 0, out string reason), reason); // overlaps only its own zone
            Assert.AreEqual(3, first.Y);
            Assert.IsFalse(hall.TryMove(first.Id, 17, 3, 0, out reason));             // zone would overlap the other zone
            Assert.AreEqual(4, first.X);
            Assert.IsTrue(hall.TryMove(first.Id, 3, 13, 1, out reason), reason);       // rotated into the free area
            Assert.AreEqual(1, first.Rotation);
            Assert.AreEqual(5000, sim.Ledger.Money); // moving is free
        }

        [Test]
        public void Sell_RefundsHalf_RemovesItem_AndMembersLeaveAboveCapacity()
        {
            var sim = Club(0, out var hall, level: 2, tables: 2);
            for (int i = 0; i < 30; i++) sim.AdvanceDay();
            Assert.AreEqual(20, hall.Members);
            int money = sim.Ledger.Money;

            Assert.IsTrue(hall.TrySell(hall.Layout.Items[1].Id, sim.Ledger, out int refund));
            Assert.AreEqual(200, refund);
            Assert.AreEqual(money + 200, sim.Ledger.Money);
            Assert.AreEqual(1, hall.Tables);
            Assert.AreEqual(10, hall.Members);
        }

        // ---------------------------------------------------------------- Persistence

        [Test]
        public void Save_RoundTrip_RestoresLayout_AndIdsContinue()
        {
            var sim = Club(5000, out var hall, level: 2);
            Assert.IsTrue(hall.TryBuy(_data.Bench, 0, 8, 0, sim.Ledger, out var bench, out string r), r); // touching the zone edge
            Assert.IsTrue(hall.TryMove(bench.Id, 30, 20, 1, out r), r);
            string json = SaveService.ToJson(sim.CreateSaveData());

            var loaded = Club(0, out var loadedHall, level: 1, tables: 0);
            Assert.IsTrue(SaveService.TryFromJson(json, out var data, out string error), error);
            CollectionAssert.IsEmpty(loaded.Restore(data));

            Assert.AreEqual(2, loadedHall.Layout.Items.Count);
            var b = loadedHall.Layout.Find(bench.Id);
            Assert.IsNotNull(b);
            Assert.AreSame(_data.Bench, b.Definition);
            Assert.AreEqual(new Vector3Int(30, 20, 1), new Vector3Int(b.X, b.Y, b.Rotation));

            loaded.Ledger.Add(1000, "test");
            Assert.IsTrue(loadedHall.TryBuy(_data.Bench, 0, 9, 0, loaded.Ledger, out var next, out string reason), reason);
            Assert.Greater(next.Id, bench.Id);
        }

        [Test]
        public void Load_V1Save_KeepsStarterLayout_AndMigrates()
        {
            const string v1 = "{\"version\":1,\"day\":17,\"money\":670,\"facilities\":[{\"id\":\"training_hall\",\"level\":2,\"members\":9,\"upgradeDaysLeft\":0}]}";
            Assert.IsTrue(SaveService.TryFromJson(v1, out var data, out string error), error);
            Assert.AreEqual(SaveData.CurrentVersion, data.version);

            var sim = Club(0, out var hall, level: 1, tables: 1);
            CollectionAssert.IsEmpty(sim.Restore(data));
            Assert.AreEqual(2, hall.Level);
            Assert.AreEqual(1, hall.Tables);
            Assert.AreEqual(9, hall.Members);
        }

        [Test]
        public void Restore_UnknownEquipment_IsSkippedWithWarning()
        {
            var sim = Club(0, out var hall);
            var data = sim.CreateSaveData();
            data.facilities[0].items.Add(new PlacedItemSaveData { id = 50, equipmentId = "trampoline", x = 0, y = 20 });

            var warnings = sim.Restore(data);

            Assert.AreEqual(1, warnings.Count);
            StringAssert.Contains("trampoline", warnings[0]);
            Assert.AreEqual(1, hall.Layout.Items.Count);
        }
    }
}
