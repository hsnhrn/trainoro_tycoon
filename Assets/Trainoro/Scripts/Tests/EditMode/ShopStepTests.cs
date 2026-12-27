using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;
using UnityEditor;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>SHOP-001 (DR-110): the nine steps that unlock the shop, with the game's real items, rooms and clubs.</summary>
    public class ShopStepTests
    {
        static FacilityDefinition RealHall => AssetDatabase.LoadAssetAtPath<FacilityDefinition>("Assets/Trainoro/Data/TrainingHallDefinition.asset");
        static HallSiteCatalog Sites => AssetDatabase.LoadAssetAtPath<HallSiteCatalog>("Assets/Trainoro/Data/HallSites.asset");
        static EquipmentCatalog Shop => AssetDatabase.LoadAssetAtPath<EquipmentCatalog>("Assets/Trainoro/Data/EquipmentCatalog.asset");
        static EquipmentDefinition Find(string id)
        {
            var d = Shop.Find(id);
            return d != null ? d : RealHall.rooms.furniture.FirstOrDefault(x => x != null && x.id == id);
        }
        static List<EquipmentDefinition> Items => Shop.items.Concat(RealHall.rooms.furniture).Where(d => d != null).Distinct().ToList();

        static ClubSimulation Club(int money = 100000000, int level = 1)
        {
            var sim = new ClubSimulation(money, Find, new ClubSettings(), 7u);
            sim.HallFactory = (id, size, town) => Sites.Find(sim.Locality(town).SiteId, size).CreateEmptyState(id, RealHall);
            var home = Sites.Find("suburb", HallSize.Medium).CreateEmptyState("training_hall_1", RealHall);
            home.LocalityId = "home";
            home.SetClubLevel(level);
            sim.AddFacility(home);
            sim.EnsureStarted();
            sim.AdvanceDay();
            return sim;
        }

        static MapClub Tier(ClubSimulation sim, ClubTier t) => sim.MapClubs.First(c => !c.Ours && !c.Definition.home && c.Definition.tier == t);
        static ClubSimulation Again(ClubSimulation sim, Action<SaveData> change = null)
        {
            var save = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(sim.CreateSaveData()));
            change?.Invoke(save);
            var b = Club(0);
            b.Restore(save);
            return b;
        }

        // ------------------------------------------------ the list

        [Test]
        public void EverythingHasAStep_AndCrownBaysThingsAreTheLast()
        {
            foreach (var d in Items) { Assert.That(d.unlockStep, Is.InRange(1, 9), d.id); Assert.AreEqual(d.crownOnly, d.unlockStep == 9, d.id); }
            foreach (var t in Enum.GetValues(typeof(RoomType)).Cast<RoomType>().Select(RealHall.rooms.Find)) Assert.AreEqual(t.crownOnly, t.unlockStep == 9, t.displayName);
            foreach (var f in RealHall.rooms.floors) Assert.AreEqual(f.crownOnly, f.unlockStep == 9, f.name);
            foreach (int step in new[] { 1, 2, 3, 4, 5, 9 }) Assert.Greater(Items.Count(d => d.unlockStep == step), 2, "step " + step);
        }

        [Test]
        public void ARoomNeverOpensBeforeWhatItNeeds()
        {
            var r = RealHall.rooms;
            foreach (var t in r.types.Where(t => t.requiredRole != RoomRole.None))
                Assert.IsTrue(Items.Any(d => d.unlockStep <= t.unlockStep && RoomSettings.CountsAs(d, t.requiredRole)), t.displayName);
            foreach (var t in r.Templates)
                Assert.AreEqual(t.purpose == RoomType.Room ? 1 : r.Find(t.purpose).unlockStep, RoomTemplates.StepOf(t, r), $"{t.id}: the ready-made room opens with its type");
        }

        // ------------------------------------------------ buying

        [Test]
        public void NothingLocked_CanBeBoughtOnAnyWay()
        {
            var sim = Club(); var f = sim.MainFacility; var l = sim.Ledger; int money = l.Money;
            Assert.AreEqual(1, sim.ShopStep);
            foreach (var d in Items.Where(d => d.unlockStep > 1 && !d.crownOnly))
            {
                Assert.IsFalse(f.CanBuyRoomItem(d, l, out string why), d.id);
                if (!d.IsAddon) Assert.AreEqual(ShopSteps.Need(d.unlockStep), why, d.id);
                if (!d.onWall) Assert.IsFalse(f.TryBuy(d, 2, 2, 0, l, out _, out _), d.id);
                if (!d.isTable) Assert.IsFalse(f.TryBuyLine(d, new[] { new Vector2Int(2, 2) }, 0, l, out _, out _, out _), d.id);
                if (d.IsAddon) Assert.IsFalse(f.CanFitAddonSomewhere(d, l, out _), d.id);
            }
            var zone = f.PlotLayouts.First();
            foreach (var t in f.RoomRules.Templates.Where(t => RoomTemplates.StepOf(t, f.RoomRules) > 1))
                for (int x = 0; x < zone.Plot.width; x += 2) Assert.IsFalse(RoomTemplates.TryBuild(f, zone, t, x, 0, 0, l, Find, out _, out _, out _), t.id);
            foreach (var room in f.RoomLayouts.SelectMany(z => z.Rooms).ToList())
            {
                foreach (var t in f.RoomRules.types.Where(t => t.unlockStep > 1)) Assert.IsFalse(f.TrySetRoomPlate(room.Id, t.type, null, out _), t.displayName);
                for (int i = 0; i < f.RoomRules.floors.Count; i++) if (f.RoomRules.floors[i].unlockStep > 1) Assert.IsFalse(f.TrySetRoomFinish(room.Id, i, 0, l, out _));
                foreach (var d in Items.Where(d => d.unlockStep > 1)) Assert.IsFalse(f.CanPlaceRoomItem(room.Id, d, 0, 0, 0, l, out _), d.id);
            }
            Assert.IsFalse(f.TryPaintFloor(2, l));
            foreach (var e in new[] { HallExtra.Flags, HallExtra.Lights, HallExtra.Gallery }) Assert.IsFalse(f.TryBuyExtra(e, l), e.ToString());
            Assert.AreEqual(money, l.Money);
            Assert.IsTrue(f.TryBuyExtra(HallExtra.Posters, l));
        }

        [Test]
        public void ANewClub_CanSetUpTablesAndAChangingRoom()
        {
            var sim = Club(); var f = sim.MainFacility;
            foreach (var id in new[] { "table_club", "table_mini", "barrier" }) Assert.IsTrue(f.CanBuy(Find(id), sim.Ledger, out string why), id + why);
            Assert.IsTrue(f.Unlocked(RoomType.Changing) && f.Unlocked(RoomType.Reception));
            Assert.IsTrue(RoomTemplates.CanSell(f, f.RoomRules.FindTemplate("changing"), out _));
        }

        // ------------------------------------------------ climbing

        [Test]
        public void EachLevel_OpensItsStep_InEveryHall()
        {
            var sim = Club(); var f = sim.MainFacility;
            var seen = new List<(int, int)>();
            sim.ShopStepReached += (a, b) => seen.Add((a, b));
            for (int level = 2; level <= 5; level++)
            {
                Assert.IsTrue(f.TryUpgrade(sim.Ledger));
                Assert.AreEqual(level - 1, sim.ShopStep, "not while it is being built");
                for (int d = 0; d < 60 && f.Level < level; d++) sim.AdvanceDay();
                Assert.AreEqual(level, sim.ShopStep);
                foreach (var d in Items) Assert.AreEqual(d.unlockStep <= level, f.Unlocked(d), $"{d.id} at step {level}");
            }
            CollectionAssert.AreEqual(new[] { (1, 2), (2, 3), (3, 4), (4, 5) }, seen);
        }

        [Test]
        public void Clubs_OpenTheHigherSteps_AndSellingNeverTakesThemBack()
        {
            var sim = Club(500000000);
            foreach (var (tier, step) in new[] { (ClubTier.Local, 6), (ClubTier.National, 7), (ClubTier.International, 8), (ClubTier.Crown, 9) })
            {
                var c = Tier(sim, tier);
                Assert.AreEqual(step, ShopSteps.After(sim, c), "what the map promises");
                Assert.IsTrue(sim.TryBuyClub(c.Id, out var hall, out string why), why);
                Assert.AreEqual(step, sim.ShopStep);
                Assert.AreEqual(step, sim.MainFacility.ShopStep, "also in the first hall");
                Assert.AreEqual(step, hall.ShopStep);
                Assert.IsTrue(sim.TryLeaveHall(hall.Id, out why), why);
                sim.AdvanceDay();
                Assert.AreEqual(step, sim.ShopStep, "sold again");
            }
            // Crown Bay's own things stay at Crown Bay.
            Assert.IsFalse(sim.MainFacility.CanBuyRoomItem(Find("room.crown.bar"), sim.Ledger, out string r));
            Assert.AreEqual(FacilityState.CrownOnly, r);
            Assert.AreEqual(9, Again(sim).ShopStep, "and after loading");
        }

        [Test]
        public void ComputerClubs_AreFurnishedAsBefore()
        {
            var sim = Club(0);
            foreach (var c in sim.MapClubs.Where(c => !c.Ours))
            {
                var hall = sim.BuildClubHall(c, "t"); var b = sim.Blueprint(c);
                Assert.IsFalse(hall.IgnoreShopLock);
                Assert.AreEqual(b.Tables, hall.Tables, c.Name);
                Assert.IsTrue(hall.Layout.Items.Where(i => i.Definition.isTable).All(i => i.Definition.id == b.TableId), c.Name);
            }
        }

        // ------------------------------------------------ saving

        [Test]
        public void OldSaves_GetTheStepOfTheirHalls_AndKeepEverything()
        {
            var sim = Club(10000000, 2); var f = sim.MainFacility;
            f.IgnoreShopLock = true; // bought before the steps existed
            Assert.IsTrue(f.TryBuy(Find("room.trophies"), 20, 20, 0, sim.Ledger, out var item, out string why), why);
            f.IgnoreShopLock = false;
            var told = 0;
            var save = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(sim.CreateSaveData())); save.shop = null;
            var b = Club(0); b.ShopStepReached += (_, __) => told++;
            b.Restore(save);
            Assert.AreEqual(2, b.ShopStep);
            Assert.AreEqual(0, told, "no window for what the club already had");
            Assert.IsFalse(b.IsNewInShop("bench", 2));
            var kept = b.MainFacility.Layout.Items.Single(i => i.Definition.id == "room.trophies");
            Assert.IsTrue(b.MainFacility.TryMove(kept.Id, 20, 16, 0, out why), why);
            Assert.IsFalse(b.MainFacility.CanBuy(Find("room.trophies"), b.Ledger, out _));
            Assert.IsTrue(b.MainFacility.TrySell(kept.Id, b.Ledger, out _));
        }

        [Test]
        public void NewBadges_LastUntilSeen_AlsoAfterLoading()
        {
            var sim = Club();
            sim.MainFacility.TryUpgrade(sim.Ledger);
            for (int d = 0; d < 60 && sim.MainFacility.Level < 2; d++) sim.AdvanceDay();
            Assert.IsTrue(sim.IsNewInShop("bench", 2) && sim.IsNewInShop("lounge", 2));
            Assert.IsFalse(sim.IsNewInShop("table_club", 1) || sim.IsNewInShop("ball_robot", 3));
            sim.MarkSeenInShop("bench");
            var b = Again(sim);
            Assert.IsTrue(b.IsNewInShop("lounge", 2));
            Assert.IsFalse(b.IsNewInShop("bench", 2));
            foreach (int bad in new[] { -4, 99 }) Assert.That(Again(sim, s => { s.shop.step = bad; s.shop.newAbove = bad; }).ShopStep, Is.InRange(2, 9));
        }

        // ------------------------------------------------ advice

        [Test]
        public void Advice_NeverNamesSomethingLocked()
        {
            for (int level = 1; level <= 5; level++)
            {
                var f = Club(1000, level).MainFacility;
                var texts = f.RatingHints().Select(h => h.text).ToList();
                TestContext.WriteLine(level + ": " + string.Join(" | ", texts));
                foreach (var t in texts.Where(t => !t.StartsWith("Upgrade the hall")))
                {
                    if (level < 3) StringAssert.DoesNotContain("ball baskets", t);
                    if (level < 2) foreach (var w in new[] { "benches", "sofa", "showers", "café" }) StringAssert.DoesNotContain(w, t);
                }
                if (level < 4) foreach (StaffJob job in Enum.GetValues(typeof(StaffJob)))
                    foreach (var w in StaffWishes.For(f, job)) { StringAssert.DoesNotContain("office table", w); StringAssert.DoesNotContain("staff ", w); }
            }
        }
    }
}
