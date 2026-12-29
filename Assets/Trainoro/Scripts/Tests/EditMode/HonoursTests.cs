using System.Linq;
using NUnit.Framework;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>GOAL-002 (DR-097): the three running goals, achievements and trophies.</summary>
    public class HonoursTests
    {
        TestData _data;
        [SetUp] public void SetUp() => _data = new TestData();
        [TearDown] public void TearDown() => _data.Dispose();

        ClubSimulation Club(int skill = 60, uint seed = 11u, bool firstGoalsDone = true, int level = 3)
        {
            var sim = new ClubSimulation(50000, _data.Find, new ClubSettings(), seed);
            sim.AddFacility(_data.Facility(level, 20, 3));
            sim.EnsureStarted();
            var save = sim.CreateSaveData();
            save.club.goalIndex = firstGoalsDone ? Goals.All.Count : 0;
            save.club.players.Clear();
            for (int i = 0; i < 3; i++)
                save.club.players.Add(new PlayerSaveData { id = 900 + i, name = $"Player {i}", age = 20, skill = skill, potential = skill + 10, wage = 0, contractEndDay = 9999 });
            sim.Restore(save);
            sim.LeagueEnabled = true;
            sim.GoalsEnabled = true;
            return sim;
        }

        [Test]
        public void Ids_AreUnique_AndEveryListEntryWorksOnANewClub()
        {
            Assert.AreEqual(Honours.Kinds.Length, Honours.Kinds.Select(k => k.Id).Distinct().Count());
            Assert.AreEqual(Honours.Achievements.Length, Honours.Achievements.Select(a => a.Id).Distinct().Count());
            Assert.GreaterOrEqual(Honours.Achievements.Length, 30);
            var sim = new ClubSimulation(1000, _data.Find, new ClubSettings(), 1u); // not even a hall
            foreach (var a in Honours.Achievements) Assert.DoesNotThrow(() => a.Value(sim), a.Id);
            foreach (var k in Honours.Kinds)
            {
                Assert.DoesNotThrow(() => k.Value(sim), k.Id);
                foreach (AmbitionSize z in System.Enum.GetValues(typeof(AmbitionSize))) Assert.DoesNotThrow(() => k.Step(sim, z), k.Id);
                Assert.IsNotEmpty(k.Title(1, 5)); Assert.IsNotEmpty(k.Hint);
            }
        }

        [Test]
        public void ThreeDifferentGoals_StartAtTheThirdHallLevel_OrAfterTheFirstGoals()
        {
            var early = Club(firstGoalsDone: false, level: 2);
            early.AdvanceDay();
            Assert.IsNotNull(early.CurrentGoal);
            Assert.IsTrue(early.Honours.Ambitions.All(a => a == null));
            var third = Club(firstGoalsDone: false); // PACE-002
            third.AdvanceDay();
            Assert.IsNotNull(third.CurrentGoal);
            Assert.IsTrue(third.Honours.Ambitions.All(a => a != null));
            var sim = Club(level: 2);
            sim.AdvanceDay();
            Assert.IsTrue(sim.Honours.Ambitions.All(a => a != null));
            Assert.AreEqual(3, sim.Honours.Ambitions.Select(a => a.Id).Distinct().Count());
            foreach (var a in sim.Honours.Ambitions) { Assert.Greater(a.Target, a.Start); Assert.Greater(a.Reward, 0); }
        }

        [Test]
        public void AReachedGoal_PaysOnce_AndANewOneComes()
        {
            var sim = Club(80);
            int paid = 0, done = 0;
            sim.Ledger.MoneyChanged += (_, delta, reason) => { if (reason != null && reason.StartsWith("Goal:")) paid += delta; };
            int due = 0;
            sim.Honours.AmbitionDone += a => { done++; due += a.Reward; Assert.GreaterOrEqual(a.Value, a.Target); };
            for (int i = 0; i < 200; i++) sim.AdvanceDay();
            Assert.Greater(done, 1);
            Assert.AreEqual(done, sim.Honours.AmbitionsDone);
            Assert.AreEqual(due, paid);
            Assert.IsTrue(sim.Honours.Ambitions.All(a => a != null));
        }

        [Test]
        public void Swap_OnceADay_GivesAnotherGoal()
        {
            var sim = Club();
            sim.AdvanceDay();
            string old = sim.Honours.Ambitions[0].Id;
            Assert.IsTrue(sim.Honours.Swap(AmbitionSize.Small));
            Assert.AreNotEqual(old, sim.Honours.Ambitions[0].Id);
            Assert.IsFalse(sim.Honours.Swap(AmbitionSize.Medium));
            sim.AdvanceDay();
            Assert.IsTrue(sim.Honours.CanSwap);
        }

        [Test]
        public void AWonSeason_BringsATrophy_AndIsSaved()
        {
            var sim = Club(80);
            for (int i = 0; i < 14 * 7 + 12; i++) sim.AdvanceDay();
            Assert.AreEqual(1, sim.Honours.Titles);
            Assert.AreEqual(1, sim.Honours.Trophies.Count(t => t.Kind == TrophyKind.League1));
            Assert.IsTrue(sim.Honours.Has("title1"));
            Assert.IsTrue(sim.Honours.Has("win1"));
            var json = JsonUtility.ToJson(sim.CreateSaveData());
            var again = Club();
            int messages = 0;
            again.Honours.Achieved += _ => messages++;
            again.Restore(JsonUtility.FromJson<SaveData>(json));
            Assert.AreEqual(sim.Honours.Trophies.Count, again.Honours.Trophies.Count);
            Assert.AreEqual(sim.Honours.AchievementsDone, again.Honours.AchievementsDone);
            for (int i = 0; i < 3; i++) Assert.AreEqual(sim.Honours.Ambitions[i].Title, again.Honours.Ambitions[i].Title);
            Assert.AreEqual(0, messages);
        }

        [Test]
        public void AnOlderSave_NotesWhatItHas_WithoutMessages()
        {
            var sim = Club(80);
            for (int i = 0; i < 60; i++) sim.AdvanceDay();
            var save = sim.CreateSaveData();
            save.honours = null;
            var again = Club();
            int messages = 0;
            again.Honours.Achieved += _ => messages++;
            again.Restore(save);
            again.CheckGoals();
            Assert.IsTrue(again.Honours.Has("win1"));
            Assert.AreEqual(0, messages);
        }

        [Test]
        public void ADamagedSave_IsCleaned()
        {
            var sim = Club();
            var save = sim.CreateSaveData();
            save.honours.ambitions.Add(new AmbitionSaveData { id = "nonsense", size = 1, target = 5 });
            save.honours.ambitions.Add(new AmbitionSaveData { id = "wins", size = 9, target = 5 });
            save.honours.ambitions.Add(null);
            save.honours.achievements.Add(new AchievementSaveData { id = "nonsense" });
            save.honours.trophies.Add(new TrophySaveData { kind = 99 });
            Assert.DoesNotThrow(() => sim.Restore(save));
            Assert.AreEqual(0, sim.Honours.Trophies.Count);
            Assert.IsFalse(sim.Honours.Has("nonsense"));
        }

        [Test]
        public void TheShelf_ShowsTheBestTrophies()
        {
            var all = Enumerable.Range(0, 20).Select(i => new Trophy { Kind = TrophyKind.League3, Day = i }).ToList();
            all.Add(new Trophy { Kind = TrophyKind.GrandMasters, Day = 1 });
            var best = TrophyShelf.Best(all, TrophyShelf.Places);
            Assert.AreEqual(TrophyShelf.Places, best.Count);
            Assert.AreEqual(TrophyKind.GrandMasters, best[0].Kind);
            Assert.AreEqual(19, best[1].Day);
        }
    }
}
