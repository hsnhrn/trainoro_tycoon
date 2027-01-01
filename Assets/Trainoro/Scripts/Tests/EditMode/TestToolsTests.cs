using System.IO;
using System.Linq;
using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;
using UnityEditor;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>TEST-001: the test club's tools, and that the own club's save is only read.</summary>
    public class TestToolsTests
    {
        static FacilityDefinition RealHall => AssetDatabase.LoadAssetAtPath<FacilityDefinition>("Assets/Trainoro/Data/TrainingHallDefinition.asset");
        static HallSiteCatalog Sites => AssetDatabase.LoadAssetAtPath<HallSiteCatalog>("Assets/Trainoro/Data/HallSites.asset");
        static EquipmentCatalog Shop => AssetDatabase.LoadAssetAtPath<EquipmentCatalog>("Assets/Trainoro/Data/EquipmentCatalog.asset");
        static EquipmentDefinition Find(string id)
        {
            var d = Shop.Find(id);
            return d != null ? d : RealHall.rooms.furniture.FirstOrDefault(x => x != null && x.id == id);
        }

        static ClubSimulation Club(int players = 3)
        {
            var sim = new ClubSimulation(1000, Find, new ClubSettings(), 7u);
            sim.HallFactory = (id, size, town) => Sites.Find(sim.Locality(town).SiteId, size).CreateEmptyState(id, RealHall);
            var home = Sites.Find("suburb", HallSize.Medium).CreateEmptyState("training_hall_1", RealHall);
            home.LocalityId = "home";
            sim.AddFacility(home);
            sim.LeagueEnabled = true;
            sim.EnsureStarted();
            TestTools.Money(sim, 1000000);
            for (int i = 0; i < players; i++) Assert.IsTrue(sim.Club.TrySign(sim.Club.PlayerCandidates[0].Id, sim.Day, sim.Ledger, out string why), why);
            return sim;
        }

        [Test]
        public void Copy_OnlyReadsTheOwnClub_AndReplacesTheTestClub()
        {
            string dir = Path.Combine(Path.GetTempPath(), "trainoro_test_club_" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var saves = new SaveService(dir);
                saves.Save("main", new SaveData { day = 40, money = 700 });
                saves.Save("main", new SaveData { day = 41, money = 800 }); // with a backup
                string own = File.ReadAllText(saves.GetPath("main"));
                saves.Copy("main", "test");
                Assert.AreEqual(own, File.ReadAllText(saves.GetPath("test")));
                saves.Save("test", new SaveData { day = 99, money = 5 });
                saves.Save("test", new SaveData { day = 100, money = 5 });
                Assert.AreEqual(own, File.ReadAllText(saves.GetPath("main")));
                saves.Copy("main", "test");
                Assert.IsTrue(saves.TryLoad("test", out var data, out _));
                Assert.AreEqual(41, data.day);
                saves.Copy("nothing", "test");
                Assert.IsFalse(saves.Exists("test"));
                Assert.AreEqual(own, File.ReadAllText(saves.GetPath("main")));
            }
            finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
        }

        [Test]
        public void UnlockAll_OpensEveryRoomAndItem_AlsoAfterLoading()
        {
            var sim = Club();
            Assert.IsFalse(RealHall.rooms.furniture.All(d => sim.MainFacility.Unlocked(d)));
            sim.ShopStepReached += (a, b) => Assert.Fail("no news window");
            TestTools.UnlockAll(sim);
            void Check(ClubSimulation s)
            {
                Assert.AreEqual(ShopSteps.Count, s.ShopStep);
                Assert.IsTrue(s.MainFacility.IsMaxLevel);
                foreach (var d in Shop.items.Concat(RealHall.rooms.furniture).Where(d => d != null)) Assert.IsTrue(s.MainFacility.Unlocked(d), d.id);
            }
            Check(sim);
            Assert.AreEqual(100f, sim.Club.Reputation);
            var again = Club(0);
            again.Restore(JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(sim.CreateSaveData())));
            Check(again);
        }

        [Test]
        public void CrownBay_IsBoughtWithoutHavingTheMoney()
        {
            var sim = Club();
            int money = sim.Ledger.Money;
            Assert.IsTrue(TestTools.GetCrownBay(sim, out var hall, out string why), why);
            Assert.IsTrue(hall.IsCrown);
            Assert.AreEqual(money, sim.Ledger.Money, "a gift");
            Assert.IsFalse(TestTools.GetCrownBay(sim, out _, out _), "only once");
            int team = TestTools.TeamMatch(sim); // MATCH-009
            Assert.AreEqual(hall.Id, sim.League.Rival(team).HallId);
            Assert.IsTrue(sim.League.CanPlayLive(sim.Day, sim.Club, team));
        }

        [Test]
        public void MatchIn_EveryLeague_InAnyOrder()
        {
            var sim = Club();
            foreach (int d in new[] { 3, 0, 2, 2, 1, 3 })
            {
                Assert.IsTrue(TestTools.MatchIn(sim, d), "division " + d);
                Assert.AreEqual(8, sim.League.Sorted().Count);
                var m = sim.League.BeginLive(sim.Club);
                Assert.IsNotNull(m);
                while (!m.Over) { m.SkipKeyPoint(); m.PlayPoint(); }
                sim.League.KeepLive(m);
                TestTools.Days(sim, 1);
            }
            Assert.IsFalse(TestTools.MatchIn(Club(0), 1), "no player, no match");
        }

        [Test]
        public void TeamAndTournament()
        {
            var sim = Club();
            float best = sim.Club.Players.Max(p => p.Skill);
            TestTools.BetterTeam(sim);
            Assert.AreEqual(Mathf.Min(95f, best + TestTools.TeamStep), sim.Club.Players.Max(p => p.Skill), 0.01f);
            for (int i = 0; i < 10; i++) TestTools.BetterTeam(sim);
            Assert.LessOrEqual(sim.Club.Players.Max(p => p.Skill), 95f);
            for (int i = 0; i < 3; i++)
            {
                int before = sim.Day;
                TestTools.ToTournament(sim);
                Assert.Greater(sim.Day, before);
                Assert.AreEqual(sim.Day + 1, sim.League.NextTournamentDay(sim.Day + 1));
            }
        }
    }
}
