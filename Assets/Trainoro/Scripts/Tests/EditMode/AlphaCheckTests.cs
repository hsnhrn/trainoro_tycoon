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

        static SaveData Parse(ClubSimulation sim)
        {
            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out string e), e);
            return data;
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

        // ---------------------------------------------------------------- Save → load → save

        [Test]
        public void LongRun_SaveLoadSave_GivesTheSameFile()
        {
            var sim = Real(60000000);
            string r;
            foreach (var id in new[] { "willow", "campus", "arena" }) Assert.IsTrue(sim.TryBuyClub(id, out _, out r), r);
            Assert.IsTrue(sim.TryPayStage("crown", out _, out r), r);
            Assert.IsTrue(sim.TryPayStage("crown", out _, out r), r);
            for (int d = 0; d < 150; d++)
            {
                sim.AdvanceDay();
                if (d % 10 == 0)
                    foreach (var o in sim.Club.Sponsors.Offers.ToList()) sim.Club.TrySignSponsor(o.Id, sim.Day, sim.Ledger, out _);
                if (d % 15 == 0)
                {
                    foreach (var p in sim.Club.PlayerCandidates.ToList()) sim.Club.TrySign(p.Id, sim.Day, sim.Ledger, out _);
                    foreach (var s in sim.Club.Staff.Candidates.ToList()) sim.Club.TryHireStaff(s.Id, sim.Facilities[d / 15 % sim.Facilities.Count], sim.Day, sim.Ledger, out _);
                    foreach (var p in sim.Club.Players.ToList()) sim.Transfers.TryList(p.Id, 5000, sim.Day, out _);
                }
                if (d == 60) sim.Facilities[1].TryUpgrade(sim.Ledger);
                if (d == 100) Assert.IsTrue(sim.TryLeaveHall(sim.HallOf(sim.MapClubById("willow")).Id, out r), r);
            }
            // Everyone was for sale and sponsor contracts run out: sign again, so that the file holds both.
            for (int d = 0; d < 60 && (sim.Club.Players.Count == 0 || sim.Club.Sponsors.Active.Count == 0); d++)
            {
                foreach (var p in sim.Club.PlayerCandidates.ToList()) sim.Club.TrySign(p.Id, sim.Day, sim.Ledger, out _);
                foreach (var o in sim.Club.Sponsors.Offers.ToList()) sim.Club.TrySignSponsor(o.Id, sim.Day, sim.Ledger, out _);
                if (sim.Club.Players.Count == 0 || sim.Club.Sponsors.Active.Count == 0) sim.AdvanceDay();
            }
            Assert.IsNotEmpty(sim.Club.Players, "players"); Assert.IsNotEmpty(sim.Club.Sponsors.Active, "sponsors"); Assert.Greater(sim.League.RoundsPlayed + sim.League.Season, 1);

            string Json(ClubSimulation s) { var x = s.CreateSaveData(); x.savedAtUtc = ""; return SaveService.ToJson(x); }
            string first = Json(sim);
            Assert.IsTrue(SaveService.TryFromJson(first, out var data, out string e), e);
            var copy = Real(0);
            Assert.IsEmpty(copy.Restore(data));
            AssertSameText(first, Json(copy));
        }

        static void AssertSameText(string a, string b)
        {
            if (a == b) return;
            int i = 0;
            while (i < a.Length && i < b.Length && a[i] == b[i]) i++;
            string At(string s) => s.Substring(System.Math.Max(0, i - 120), System.Math.Min(200, s.Length - System.Math.Max(0, i - 120)));
            Assert.Fail($"first difference:\n{At(a)}\n---\n{At(b)}");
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

        // ---------------------------------------------------------------- KI-162: members after a load

        [Test]
        public void Ki162_Loading_SendsNoMembersAway([Values("broken", "balls", "limit", "room")] string why)
        {
            var sim = Small(out var hall, rooms: true);
            Assert.AreEqual(20, hall.Members);
            if (why == "broken") foreach (var t in hall.Layout.Items.Where(i => i.Definition.isTable)) t.Condition = 10f;
            if (why == "limit") hall.SetAdmissionLimit(5);
            if (why == "room")
            {
                var room = Box(hall, sim, 8, 5, 8, 5, true);
                Assert.IsTrue(hall.TryPlaceOpening(OpeningKind.HallDoor, 9, 5, false, sim.Ledger, out _, out string door, true), door);
                Put(hall, sim, room, _data.Mini);
                foreach (var t in hall.Layout.Items.Where(i => i.Definition.isTable).ToList()) hall.Layout.Remove(t.Id, out _);
                Assert.Greater(hall.Capacity, 0, string.Join(",", hall.HallRooms.Status(room).Problems));
                hall.SetMixForTest(0, hall.Capacity, 0);
            }
            int members = hall.Members;
            Assert.Greater(members, 0);
            var data = Parse(sim);
            if (why == "balls") data.facilities[0].balls = 0;
            var copy = Small(out var again, rooms: true);
            copy.Restore(data);
            Assert.AreEqual(members, again.Members);
        }

        // ---------------------------------------------------------------- KI-163: damaged saves

        [Test]
        public void Ki163_DamagedFiles_FallBackToTheBackup_AndAreKept(
            [Values("", "{}", "[]", "{\"day\":3}", "cut", "{\"version\":99}")] string content)
        {
            var saves = new SaveService(_dir);
            var sim = Small(out _);
            saves.Save("a", sim.CreateSaveData());
            sim.AdvanceDay();
            saves.Save("a", sim.CreateSaveData());
            string good = File.ReadAllText(saves.GetPath("a"));
            if (content == "cut") content = good.Substring(0, good.Length / 2);
            File.WriteAllText(saves.GetPath("a"), content);

            Assert.IsTrue(saves.TryLoad("a", out var data, out string error));
            Assert.AreEqual(sim.Day - 1, data.day, "the backup");
            Assert.IsNotNull(error);
            Assert.AreEqual(content.Length > 0, File.Exists(saves.UnreadablePath("a")), "a copy that later saves don't touch");

            // Nothing readable at all: no save, but the file is still kept.
            File.WriteAllText(saves.GetPath("a") + ".bak", "nonsense");
            Assert.IsFalse(saves.TryLoad("a", out _, out error));
            Assert.IsNotNull(error);
            saves.Save("a", sim.CreateSaveData()); saves.Save("a", sim.CreateSaveData());
            if (content.Length > 0) Assert.AreEqual(content, File.ReadAllText(saves.UnreadablePath("a")));
        }

        [Test]
        public void Ki163_EveryOldVersion_Loads_AndPlaysOn([NUnit.Framework.Range(1, 10)] int version)
        {
            var sim = Small(out _);
            for (int i = 0; i < 5; i++) sim.AdvanceDay();
            var data = sim.CreateSaveData();
            data.version = version;
            data.hasClub = version >= 5;
            string json = SaveService.ToJson(data);
            Assert.IsTrue(SaveService.TryFromJson(json, out var loaded, out string e), e);
            Assert.AreEqual(SaveData.CurrentVersion, loaded.version);
            var copy = Small(out var hall);
            copy.LeagueEnabled = true;
            copy.Restore(loaded);
            Assert.AreEqual(sim.Day, copy.Day);
            Assert.AreEqual(sim.Ledger.Money, copy.Ledger.Money);
            Assert.AreEqual(3, hall.Tables);
            for (int i = 0; i < 10; i++) copy.AdvanceDay();
            Assert.Greater(hall.Members, 0);
        }

        [Test]
        public void Ki163_NullEntriesAndImpossibleNumbers_AreRepaired()
        {
            var sim = Real(1000000);
            for (int i = 0; i < 20; i++) sim.AdvanceDay();
            var d = sim.CreateSaveData();
            d.club.reputation = float.NaN;
            d.facilities[0].memberHappiness = float.PositiveInfinity;
            d.facilities[0].interruptions = float.NaN;
            d.facilities[0].upgradeDaysLeft = int.MaxValue;
            d.facilities[0].items = null;
            d.club.nextRefreshDay = int.MaxValue;
            d.club.staff = null;
            d.league.venuePoints = float.NaN;
            d.league.rivals[0].players[0].skill = float.NaN;
            d.league.rivals.Add(null);
            d.league.results = null;
            d.transfers.offers = null;
            d.transfers.freeAgents.Add(null);
            d.mapClubs.Add(null);
            d.facilities.Add(null);
            SaveRepair.Fix(d);
            Assert.IsNotNull(d.facilities[0].items);
            Assert.AreEqual(1, d.facilities.Count);
            Assert.AreEqual(-1f, d.facilities[0].memberHappiness, "the 'not saved' marker");

            var copy = Real(0);
            copy.Restore(d);
            var hall = copy.MainFacility;
            Assert.That(hall.UpgradeDaysLeft, Is.InRange(1, hall.Next.constructionDays));
            Assert.LessOrEqual(copy.Club.NextRefreshDay, copy.Day + 7);
            for (int i = 0; i < 30; i++) copy.AdvanceDay();
            foreach (float x in new[] { copy.Club.Reputation, hall.MemberHappiness, hall.VisitorHappiness, hall.Interruptions }) Assert.That(x, Is.InRange(0f, 100f));
            Assert.Greater(hall.Level, 1, "the upgrade got finished");
        }

        [Test]
        public void Ki163_DamagedLeagueTables_StartTheSeasonsTablesAgain([Values("empty", "twice", "unknown", "rounds")] string damage)
        {
            var sim = Real(1000000);
            for (int i = 0; i < 40; i++) sim.AdvanceDay();
            Assert.Greater(sim.League.RoundsPlayed, 0);
            var d = Parse(sim);
            if (damage == "empty") d.league.table.Clear();
            if (damage == "twice") d.league.table[1].clubId = d.league.table[0].clubId;
            if (damage == "unknown") d.league.table[1].clubId = 987654;
            if (damage == "rounds") d.league.roundsPlayed = -5;
            var copy = Real(0);
            copy.Restore(d);
            Assert.AreEqual(sim.League.Season, copy.League.Season);
            for (int i = 0; i < 150; i++) copy.AdvanceDay();
            Assert.Greater(copy.League.Season, sim.League.Season, "the season is played to its end");
            for (int v = 0; v < 4; v++) Assert.AreEqual(8, copy.League.Sorted(v).Select(s => s.ClubId).Distinct().Count());
        }

        [Test]
        public void Ki163_TwoMapClubsWithTheSameHall_OnlyOneIsOurs()
        {
            var sim = Real(2000000);
            Assert.IsTrue(sim.TryBuyClub("campus", out var hall, out string r), r);
            var d = Parse(sim);
            d.mapClubs.Add(new MapClubSaveData { id = "willow", hallId = hall.Id });
            var copy = Real(0);
            copy.Restore(d);
            Assert.AreEqual(1, new[] { "campus", "willow" }.Count(id => copy.MapClubById(id).Ours));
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
