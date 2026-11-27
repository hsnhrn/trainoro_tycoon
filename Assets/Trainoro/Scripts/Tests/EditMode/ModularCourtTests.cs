using System.Collections.Generic;
using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>M2.5: play zones, separator lines, court-kit conversion, table variants (quality, size, colour).</summary>
    public class ModularCourtTests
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

        // ---------------------------------------------------------------- Play zones

        [Test]
        public void Separator_InsideSmallZone_IsRejected_OnItsEdge_IsAllowed()
        {
            var layout = _data.Layout(1); // table (4,2) 6×4: small zone (2,1) 10×6
            Assert.AreEqual(PlacementError.InPlayZone, layout.Check(_data.Barrier, 0, 6, 0));
            Assert.AreEqual(PlacementError.None, layout.Check(_data.Barrier, 0, 7, 0));    // just above the small zone
            Assert.AreEqual(PlacementError.None, layout.Check(_data.Barrier, 12, 1, 1));   // just right of it
        }

        [Test]
        public void SmallZones_MayNotOverlap_ButMayTouch()
        {
            var layout = _data.Layout(1);
            Assert.AreEqual(PlacementError.InPlayZone, layout.Check(_data.Table, 13, 2, 0)); // small zone x 11..21 vs 2..12
            Assert.AreEqual(PlacementError.None, layout.Check(_data.Table, 14, 2, 0));       // x 12..22 touches
        }

        [Test]
        public void MiniTable_HasSmallerZones()
        {
            Assert.AreEqual(new GridRect(0, 0, 10, 6), _data.Mini.ZoneAt(3, 2, 0, SpaceTier.Optimal));
            Assert.AreEqual(new GridRect(1, 1, 8, 4), _data.Mini.MinZoneAt(3, 2, 0));
            var layout = _data.Layout(1);
            Assert.AreEqual(PlacementError.None, layout.Check(_data.Mini, 14, 2, 0)); // small zone 12..20 touches the club's
        }

        // ---------------------------------------------------------------- Separator line

        [Test]
        public void BarrierLine_SnapsToAxis_BothDirections()
        {
            var x = BarrierLine.Segments(new Vector2Int(10, 5), new Vector2Int(22, 6), new Vector2Int(3, 1), out int rx);
            Assert.AreEqual(0, rx);
            CollectionAssert.AreEqual(new[] { 9, 12, 15, 18, 21 }, x.ConvertAll(c => c.x));
            Assert.IsTrue(x.TrueForAll(c => c.y == 5));

            var back = BarrierLine.Segments(new Vector2Int(22, 5), new Vector2Int(10, 5), new Vector2Int(3, 1), out _);
            CollectionAssert.AreEqual(new[] { 21, 18, 15, 12, 9 }, back.ConvertAll(c => c.x));

            var z = BarrierLine.Segments(new Vector2Int(10, 5), new Vector2Int(11, 14), new Vector2Int(3, 1), out int rz);
            Assert.AreEqual(1, rz);
            CollectionAssert.AreEqual(new[] { 4, 7, 10, 13 }, z.ConvertAll(c => c.y));
            Assert.IsTrue(z.TrueForAll(c => c.x == 10));

            Assert.AreEqual(1, BarrierLine.Segments(new Vector2Int(3, 3), new Vector2Int(3, 3), new Vector2Int(3, 1), out _).Count);
        }

        [Test]
        public void BuyLine_BuysWhatFitsAndIsAffordable()
        {
            var sim = Club(60, out var hall);
            var cells = BarrierLine.Segments(new Vector2Int(16, 12), new Vector2Int(28, 12), _data.Barrier.footprint, out int rot);
            Assert.IsTrue(hall.TryBuyLine(_data.Barrier, cells, rot, sim.Ledger, out int bought, out int skipped, out string reason));
            Assert.AreEqual(2, bought);
            Assert.AreEqual(0, skipped);
            StringAssert.Contains("Not enough money", reason);
            Assert.AreEqual(10, sim.Ledger.Money);

            sim.Ledger.Add(1000, "test");
            var through = BarrierLine.Segments(new Vector2Int(1, 4), new Vector2Int(22, 4), _data.Barrier.footprint, out rot); // crosses the zone
            hall.TryBuyLine(_data.Barrier, through, rot, sim.Ledger, out bought, out skipped, out _);
            Assert.Greater(skipped, 0);
            Assert.AreEqual(through.Count, bought + skipped);
        }

        [Test]
        public void BuyLine_RejectsTables()
        {
            var sim = Club(5000, out var hall, level: 3);
            Assert.IsFalse(hall.TryBuyLine(_data.Table, new List<Vector2Int> { new Vector2Int(20, 20) }, 0, sim.Ledger, out _, out _, out _));
        }

        // ---------------------------------------------------------------- Court kit conversion

        [Test]
        public void CourtKit_ExpandsToValidLayout_InBothOrientations()
        {
            foreach (var (x, y, rot) in new[] { (2, 15, 0), (2, 2, 1) })
            {
                var pieces = CourtKitLayout.Expand(x, y, rot);
                Assert.AreEqual(17, pieces.Count);
                Assert.AreEqual(16, pieces.FindAll(p => p.equipmentId == CourtKitLayout.SeparatorId).Count);
                var layout = new HallLayout(TestData.GridWidth, TestData.GridDepth);
                foreach (var p in pieces)
                    Assert.IsTrue(layout.TryPlace(_data.Find(p.equipmentId), p.x, p.y, p.rotation, out _, out var e), $"{p}: {e}");
                // Everything stays inside the old 18×10 (or 10×18) kit footprint.
                var kit = rot == 0 ? new GridRect(x, y, 18, 10) : new GridRect(x, y, 10, 18);
                foreach (var item in layout.Items)
                    Assert.IsTrue(item.Rect.x >= kit.x && item.Rect.XMax <= kit.XMax && item.Rect.y >= kit.y && item.Rect.YMax <= kit.YMax, item.Rect.ToString());
            }
        }

        [Test]
        public void V2Save_CourtKits_BecomeTablesAndSeparators()
        {
            const string v2 = "{\"version\":2,\"day\":21,\"money\":345,\"facilities\":[{\"id\":\"training_hall\",\"level\":2,\"members\":10," +
                              "\"hasLayout\":true,\"nextItemId\":4,\"items\":[" +
                              "{\"id\":1,\"equipmentId\":\"court_ittf\",\"x\":2,\"y\":15,\"rotation\":0}," +
                              "{\"id\":2,\"equipmentId\":\"court_ittf\",\"x\":22,\"y\":15,\"rotation\":0}," +
                              "{\"id\":3,\"equipmentId\":\"bench\",\"x\":24,\"y\":4,\"rotation\":0}]}]}";
            Assert.IsTrue(SaveService.TryFromJson(v2, out var data, out string error), error);
            Assert.AreEqual(SaveData.CurrentVersion, data.version); // v2 → v3 → v4
            var f = data.facilities[0];
            Assert.AreEqual(35, f.items.Count); // 2 × 17 + bench
            var ids = new HashSet<int>();
            foreach (var i in f.items) Assert.IsTrue(ids.Add(i.id), $"duplicate id {i.id}");
            Assert.Greater(f.nextItemId, 34);

            var sim = Club(0, out var hall, level: 1, tables: 0);
            CollectionAssert.IsEmpty(sim.Restore(data));
            Assert.AreEqual(2, hall.Tables);
            Assert.AreEqual(32, hall.Layout.Items.Count - 3);
            var table1 = hall.Layout.Find(1);
            Assert.AreEqual(CourtKitLayout.TableId, table1.Definition.id);
            Assert.AreEqual(new Vector2Int(8, 18), new Vector2Int(table1.X, table1.Y)); // centre of the old court
        }

        // ---------------------------------------------------------------- Variants

        [Test]
        public void Capacity_Quality_AndFee_FollowTheTables()
        {
            var sim = Club(5000, out var hall, level: 3); // L3: 12 members/table, $12 fair fee; club table placed
            Assert.IsTrue(hall.TryBuy(_data.ProTable, 18, 2, 0, sim.Ledger, out _, out string r), r);
            Assert.IsTrue(hall.TryBuy(_data.Mini, 32, 2, 0, sim.Ledger, out _, out r), r);

            Assert.AreEqual(30, hall.Capacity); // 12 + 12 + 6
            Assert.AreEqual((12 * 1f + 12 * 1.25f + 6 * 0.9f) / 30f, hall.AverageTableQuality, 1e-4);
            Assert.AreEqual(13, hall.FairMemberFee); // 12 × 1.08 = 12.96
            Assert.AreEqual(19, hall.FairVisitPrice); // 18 × 1.08 = 19.44
            Assert.AreEqual(1.25f * 1.08f, hall.TrainingQuality, 1e-3);
        }

        [Test]
        public void Colour_PersistsThroughSave_CheaperRepaintIsFree()
        {
            var sim = Club(5000, out var hall, level: 2);
            var c = TestData.TableCell(1);
            Assert.IsTrue(hall.TryBuy(_data.Table, c.x, c.y, 0, sim.Ledger, out var table, out string r, colorIndex: 2), r);
            Assert.AreEqual(2, table.ColorIndex);

            int money = sim.Ledger.Money;
            Assert.IsTrue(hall.TryRecolor(table.Id, 1, sim.Ledger, out int cost, out _)); // black → green: cheaper
            Assert.AreEqual(0, cost);
            Assert.AreEqual(money, sim.Ledger.Money);
            Assert.IsFalse(hall.TryRecolor(table.Id, 1, sim.Ledger, out _, out _)); // same colour: no change

            var json = SaveService.ToJson(sim.CreateSaveData());
            SaveService.TryFromJson(json, out var data, out _);
            var loaded = Club(0, out var loadedHall, level: 1, tables: 0);
            loaded.Restore(data);
            Assert.AreEqual(1, loadedHall.Layout.Find(table.Id).ColorIndex);
        }

        [Test]
        public void Recolour_NonColourableItem_IsRefused()
        {
            var sim = Club(5000, out var hall, level: 2);
            hall.TryBuy(_data.Bench, 0, 9, 0, sim.Ledger, out var bench, out _);
            Assert.IsFalse(hall.TryRecolor(bench.Id, 1, sim.Ledger, out _, out _));
        }

        [Test]
        public void ColourPrices_BlueBase_GreenPlus10_BlackPlus20()
        {
            Assert.AreEqual(400, _data.Table.PriceFor(0));
            Assert.AreEqual(440, _data.Table.PriceFor(1));
            Assert.AreEqual(480, _data.Table.PriceFor(2));
            Assert.AreEqual(198, _data.Mini.PriceFor(1));
            Assert.AreEqual(25, _data.Barrier.PriceFor(0)); // not colourable: base price

            var sim = Club(5000, out var hall, level: 2);
            var c = TestData.TableCell(1);
            Assert.IsTrue(hall.TryBuy(_data.Table, c.x, c.y, 0, sim.Ledger, out var green, out string r, colorIndex: 1), r);
            Assert.AreEqual(5000 - 440, sim.Ledger.Money);
            Assert.IsTrue(hall.TrySell(green.Id, sim.Ledger, out int refund));
            Assert.AreEqual(220, refund); // half of what that colour cost
        }

        [Test]
        public void Repaint_ToDearerColour_CostsTheDifference_AndNeedsTheMoney()
        {
            var sim = Club(500, out var hall, level: 1); // starter club table is blue ($400)
            var table = hall.Layout.Items[0];
            Assert.IsTrue(hall.TryRecolor(table.Id, 2, sim.Ledger, out int cost, out string reason), reason); // blue → black
            Assert.AreEqual(80, cost);
            Assert.AreEqual(420, sim.Ledger.Money);

            Assert.IsTrue(hall.TryRecolor(table.Id, 0, sim.Ledger, out cost, out _)); // back to blue: free
            Assert.AreEqual(0, cost);
            sim.Ledger.TrySpend(400, "test");                                       // $20 left
            Assert.IsFalse(hall.TryRecolor(table.Id, 1, sim.Ledger, out cost, out reason)); // green needs $40
            StringAssert.Contains("Need $20 more", reason);
            Assert.AreEqual(0, table.ColorIndex);
            Assert.AreEqual(20, sim.Ledger.Money);
        }
    }
}
