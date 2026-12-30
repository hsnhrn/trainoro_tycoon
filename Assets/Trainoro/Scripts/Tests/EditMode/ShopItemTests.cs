using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Trainoro.Simulation;
using UnityEditor;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>SHOP-001 part C: each of the 12 new items does what its card says, up to its limit (the game's real items and rules).</summary>
    public class ShopItemTests
    {
        static FacilityDefinition RealHall => AssetDatabase.LoadAssetAtPath<FacilityDefinition>("Assets/Trainoro/Data/TrainingHallDefinition.asset");
        static EquipmentCatalog Shop => AssetDatabase.LoadAssetAtPath<EquipmentCatalog>("Assets/Trainoro/Data/EquipmentCatalog.asset");
        static EquipmentDefinition Find(string id) => Shop.Find(id);

        static ClubSimulation Club(int level = 5)
        {
            var sites = AssetDatabase.LoadAssetAtPath<HallSiteCatalog>("Assets/Trainoro/Data/HallSites.asset");
            var sim = new ClubSimulation(100000000, Find, new ClubSettings(), 7u);
            sim.HallFactory = (id, size, town) => sites.Find(sim.Locality(town).SiteId, size).CreateEmptyState(id, RealHall);
            var home = sites.Find("suburb", HallSize.Medium).CreateEmptyState("training_hall_1", RealHall);
            home.LocalityId = "home";
            home.SetClubLevel(level);
            home.IgnoreShopLock = true;
            sim.AddFacility(home);
            sim.EnsureStarted();
            return sim;
        }

        static PlacedItem Floor(ClubSimulation sim, string id)
        {
            var f = sim.MainFacility; var def = Find(id);
            for (int y = 0; y < f.Layout.Depth; y++)
                for (int x = 0; x < f.Layout.Width; x++)
                    if (f.TryBuy(def, x, y, 0, sim.Ledger, out var item, out _)) return item;
            Assert.Fail("no place for " + id);
            return null;
        }

        static Room Ready(ClubSimulation sim, string template, RoomType type)
        {
            var f = sim.MainFacility; var t = f.RoomRules.FindTemplate(template);
            foreach (var zone in f.RoomLayouts)
                for (int y = 0; y < zone.Plot.depth; y++)
                    for (int x = 0; x < zone.Plot.width; x++)
                        for (int rot = 0; rot < 4; rot++)
                            if (RoomTemplates.Plan(f, zone, t, x, y, rot, sim.Ledger) is var plan && plan.Ok && plan.WayIn
                                && RoomTemplates.TryBuild(f, zone, t, x, y, rot, sim.Ledger, Find, out _, out bool door, out _) && door)
                            {
                                for (int d = 0; d < 60 && !f.HasWorkingRoom(type); d++) sim.AdvanceDay();
                                Assert.IsTrue(f.HasWorkingRoom(type), template + ": " + string.Join("; ", f.RoomLayouts.SelectMany(z => z.Rooms.Where(r => r.Purpose == type).SelectMany(r => z.Status(r).Problems))));
                                return f.RoomLayouts.SelectMany(z => z.Rooms).First(r => r.Purpose == type);
                            }
            Assert.Fail("no place for a " + template);
            return null;
        }

        static void InRoom(ClubSimulation sim, Room room, string id)
        {
            var f = sim.MainFacility; string why = null;
            // A ready-made room is nearly full: make room like a player would.
            for (int pass = 0; pass < 12; pass++)
            {
                for (int y = -1; y < 40; y++)
                    for (int x = -1; x < 40; x++)
                        for (int rot = 0; rot < 4; rot++)
                            if (f.TryPlaceRoomItem(room.Id, Find(id), x, y, rot, sim.Ledger, out _, out why)) return;
                var extra = room.Furniture.Items.Where(i => i.Definition.roomRole != RoomRole.TreatmentBed && i.Definition.id != "room.bike").Select(i => i.Id).ToList();
                if (extra.Count == 0 || !f.TrySellRoomItem(room.Id, extra[0], sim.Ledger, out _)) break;
            }
            Assert.Fail($"no place for {id}: {why}");
        }

        [Test]
        public void SecondHandTable_IsTheCheapestFullTable_AndWearsFaster()
        {
            var old = Find("table_old"); var club = Find("table_club");
            Assert.Less(old.price, club.price);
            Assert.AreEqual(club.capacityFactor, old.capacityFactor);
            Assert.Less(old.quality, Find("table_mini").quality);
            var sim = Club(1); var f = sim.MainFacility; f.IgnoreShopLock = false;
            var a = Floor(sim, "table_old"); var b = Floor(sim, "table_club");
            for (int d = 0; d < 10; d++) sim.AdvanceDay();
            Assert.Less(a.Condition, b.Condition);
        }

        [Test]
        public void RentalRack_EarnsFromVisitorsOnly_UpToItsRackets()
        {
            var sim = Club(); var f = sim.MainFacility;
            Assert.AreEqual(0, f.ShopIncome(100, 100));
            Floor(sim, "room.rental");
            Assert.AreEqual(0, f.ShopIncome(100, 0), "members bring their own");
            Assert.AreEqual(5 * 4, f.ShopIncome(0, 10));
            Assert.AreEqual(12 * 4, f.ShopIncome(100, 500));
        }

        [Test]
        public void CourtCamera_LiftsTrainingOnItsCourt_NextToRobotAndBasket()
        {
            var sim = Club(); var f = sim.MainFacility;
            var table = Floor(sim, "table_club");
            float before = f.TrainingQuality;
            Assert.IsTrue(f.TryBuyAddon(table.Id, Find("court_camera"), sim.Ledger, out string why), why);
            Assert.AreEqual(before * 1.10f, f.TrainingQuality, 1e-3f);
            Assert.IsFalse(f.TryBuyAddon(table.Id, Find("court_camera"), sim.Ledger, out _), "one per table");
            Assert.IsTrue(f.TryBuyAddon(table.Id, Find("ball_robot"), sim.Ledger, out why), why);
            Assert.IsTrue(f.TryBuyAddon(table.Id, Find("court_basket"), sim.Ledger, out why), why);
            Assert.AreEqual(before * 1.35f, f.TrainingQuality, 1e-3f);
        }

        [Test]
        public void MassageChair_GivesOneWaitingPlaceAndComfort()
        {
            var sim = Club(); var f = sim.MainFacility;
            Floor(sim, "table_club"); // comfort is measured over a hall with a table
            int places = f.WaitingPlaces; float comfort = f.EvaluateHappiness().comfort;
            Floor(sim, "room.massagechair");
            Assert.AreEqual(places + 1, f.WaitingPlaces);
            Assert.Greater(f.EvaluateHappiness().comfort, comfort);
        }

        [Test]
        public void KI183_PeopleSitLookingOutOfTheSeat_NotIntoItsBack()
        {
            var rect = new GridRect(4, 4, 4, 2);
            foreach (var (id, front) in new[] { ("room.massagechair", 1f), ("room.sofa", 1f), ("room.crown.ballchair", 1f), ("lounge", -1f) })
                for (int rot = 0; rot < 4; rot++)
                {
                    ClubLifeModel.SeatsOf(Find(id), rect, rot, out var facing);
                    var view = Quaternion.Euler(0f, rot * 90f, 0f) * Vector3.forward * front; // as the hall shows the model
                    Assert.AreEqual(view.x, facing.x, 1e-3f, id + rot); Assert.AreEqual(view.z, facing.y, 1e-3f, id + rot);
                }
            Assert.AreEqual(1, ClubLifeModel.SeatsOf(Find("room.massagechair"), rect, 0, out _).Count);
        }

        [Test]
        public void SpeedDisplay_PleasesVisitors_Once()
        {
            var sim = Club(); var f = sim.MainFacility;
            float before = f.EvaluateHappiness().visitorTarget;
            Floor(sim, "room.speeddisplay"); Floor(sim, "room.speeddisplay");
            Assert.AreEqual(3f, f.SpeedDisplayPoints);
            Assert.AreEqual(before + 3f, f.EvaluateHappiness().visitorTarget, 0.5f);
        }

        [Test]
        public void ChampionsWall_GrowsWithTheTrophies_UpToFour()
        {
            var sim = Club(); var f = sim.MainFacility;
            Assert.AreEqual(0f, f.ChampionsPoints);
            Floor(sim, "room.championswall"); Floor(sim, "room.championswall");
            Assert.AreEqual(1f, f.ChampionsPoints, 1e-4f, "no trophy yet");
            f.ClubTrophies = 10;
            Assert.AreEqual(2.5f, f.ChampionsPoints, 1e-4f);
            f.ClubTrophies = 120;
            Assert.AreEqual(4f, f.ChampionsPoints, 1e-4f);
            Assert.AreEqual(4f, f.EvaluateHappiness().championsBonus, 1e-4f);
        }

        [Test]
        public void FanShop_SellsEveryDay_AndMoreAtHomeMatches()
        {
            var sim = Club(); var f = sim.MainFacility;
            Assert.AreEqual(0, sim.Club.FanShopMatchSales(100), "no shop");
            int upkeep = f.ItemUpkeep;
            Floor(sim, "room.fanshop");
            Assert.AreEqual(12 * 12, f.ShopIncome(80, 20));
            Assert.AreEqual(20 * 12, f.ShopIncome(5000, 0), "one shop serves 20");
            Assert.AreEqual(upkeep + 10, f.ItemUpkeep);
            sim.AdvanceDay();
            Assert.AreEqual(25 * 12, sim.Club.FanShopMatchSales(100));
            Assert.AreEqual(0, sim.Club.FanShopMatchSales(0));
        }

        [Test]
        public void SmoothieBar_AddsToTheCafesTakings()
        {
            var sim = Club(); var f = sim.MainFacility;
            Assert.AreEqual(0, f.CafeIncome(100, 0));
            Floor(sim, "room.smoothiebar");
            Assert.AreEqual(20 * 6, f.CafeIncome(100, 0));
            Assert.AreEqual(35 * 6, f.CafeIncome(5000, 0));
            for (int i = 0; i < 3; i++) Floor(sim, "table_club");
            for (int d = 0; d < 25; d++) sim.AdvanceDay();
            sim.AdvanceDay();
            Assert.Greater(sim.Ledger.Finance.LastDay.Get(FinanceCategory.Cafe), 0);
        }

        [Test]
        public void IceBath_CountsLikeABed_WithinTheLimit_AndTrainsTheSquad()
        {
            var sim = Club(); var f = sim.MainFacility;
            var room = Ready(sim, "physio", RoomType.Physio);
            float bonus = f.PhysioBonus, gain = sim.Club.PhysioGainBonus;
            InRoom(sim, room, "room.icebath");
            Assert.AreEqual(Math.Min(f.RoomRules.physioMaxBonus, bonus + 1f), f.PhysioBonus, 1e-4f);
            sim.AdvanceDay();
            Assert.AreEqual(gain + 0.05f, sim.Club.PhysioGainBonus, 1e-4f);
        }

        [Test]
        public void ReactionWall_GoesOverTheMachinesLimit_Once()
        {
            var sim = Club(); var f = sim.MainFacility;
            var room = Ready(sim, "gym", RoomType.Gym);
            InRoom(sim, room, "room.reactionwall");
            float machines = Math.Min(f.RoomRules.gymMaxBonus, f.RoomCapacity(RoomType.Gym) * f.RoomRules.gymBonusPerMachine);
            Assert.AreEqual(machines + 0.05f, f.GymBonus, 1e-4f);
            Assert.AreEqual(0f, Club().MainFacility.ReactionWallBonus);
        }

        [Test]
        public void PressWallAndLedBoards_RaiseSponsorPay_WithTheirLimits()
        {
            var sim = Club(); var f = sim.MainFacility;
            f.BoughtLevel = f.Level; // ECO-007: no paid stages, only the boards
            sim.AdvanceDay();
            Assert.AreEqual(1f, sim.Club.Sponsors.PayFactor, 1e-4f);
            for (int i = 0; i < 4; i++) Floor(sim, "led_board");
            sim.AdvanceDay();
            Assert.AreEqual(1.08f, sim.Club.Sponsors.PayFactor, 1e-4f);
            for (int i = 0; i < 12; i++) Floor(sim, "led_board");
            sim.AdvanceDay();
            Assert.AreEqual(1.20f, sim.Club.Sponsors.PayFactor, 1e-4f, "at most 20 %");
            Floor(sim, "room.presswall"); Floor(sim, "room.presswall");
            sim.AdvanceDay();
            Assert.AreEqual(1.40f, sim.Club.Sponsors.PayFactor, 1e-4f, "one press wall counts");
            Assert.IsTrue(RoomSettings.CountsAs(Find("led_board"), RoomRole.CourtBarrier), "also a barrier round a tournament court");
        }

        [Test]
        public void EachNewItem_HasAModelAPictureAndAPrice()
        {
            foreach (var (id, step, price) in new[] { ("table_old", 1, 250), ("room.rental", 2, 350), ("court_camera", 3, 1500), ("room.massagechair", 4, 1800), ("room.speeddisplay", 4, 2500),
                ("room.championswall", 5, 4000), ("room.fanshop", 6, 9000), ("room.smoothiebar", 6, 12000), ("room.icebath", 7, 18000), ("room.reactionwall", 7, 22000), ("led_board", 8, 2000), ("room.presswall", 8, 35000) })
            {
                var d = Find(id);
                Assert.IsNotNull(d, id); Assert.IsNotNull(d.prefab, id); Assert.IsNotNull(d.icon, id);
                Assert.AreEqual(step, d.unlockStep, id); Assert.AreEqual(price, d.price, id);
                foreach (var r in d.prefab.GetComponentsInChildren<MeshRenderer>(true)) foreach (var m in r.sharedMaterials) Assert.IsNotNull(m, $"{id} {r.name}");
            }
        }
    }
}
