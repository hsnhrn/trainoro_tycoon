using System.Collections.Generic;
using NUnit.Framework;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>YOUTH-001 (DR-103): children learn, grow up, play the youth cup and move into the squad.</summary>
    public class YouthTests
    {
        TestData _data;
        [SetUp] public void SetUp() => _data = new TestData();
        [TearDown] public void TearDown() => _data.Dispose();

        ClubSimulation Club(uint seed = 5u, int money = 500000)
        {
            var sim = new ClubSimulation(money, _data.Find, new ClubSettings(), seed);
            sim.AddFacility(_data.Facility(3, 20, 3));
            sim.EnsureStarted();
            sim.Youth.Enabled = true;
            return sim;
        }

        [Test]
        public void TheGroup_CostsMoney_AndStartsWithTwoChildren()
        {
            var poor = Club(money: 100);
            Assert.IsFalse(poor.Youth.TryOpen());
            var sim = Club(); int money = sim.Ledger.Money;
            Assert.IsTrue(sim.Youth.TryOpen());
            Assert.IsFalse(sim.Youth.TryOpen());
            Assert.AreEqual(money - Youth.OpenPrice, sim.Ledger.Money);
            Assert.AreEqual(2, sim.Youth.Children.Count);
            Assert.AreEqual(2 * Youth.CostPerChild, sim.Youth.DayCost);
        }

        [Test]
        public void Children_GrowUp_Learn_AndMoveUp()
        {
            var sim = Club(); var y = sim.Youth;
            y.TryOpen();
            var c = y.Children[0]; int age = c.age; float skill = c.skill;
            Assert.IsNull(y.TryMoveUp(c.id), "too young");
            int cups = 0; y.News += (t, _) => { if (t.Contains("outh cup")) cups++; };
            while (c.age < Youth.SquadAge) { sim.AdvanceDay(); Assert.Less(sim.Day, 400); }
            Assert.Greater(c.age, age); Assert.Greater(c.skill, skill + 5f); Assert.LessOrEqual(c.skill, c.potential);
            Assert.Greater(cups, 0);
            while (sim.Club.Players.Count >= sim.Club.Settings.maxPlayers) sim.TryReleasePlayer(sim.Club.Players[0].Id);
            var p = y.TryMoveUp(c.id);
            Assert.IsNotNull(p);
            Assert.AreEqual(c.name, p.Name); Assert.AreEqual(c.id, p.Id); Assert.AreEqual(c.potential, p.Potential);
            Assert.IsTrue(p.HomeGrown);
            Assert.LessOrEqual(p.Wage, sim.Club.MarketWage(p));
            Assert.IsFalse(new List<YouthChild>(y.Children).Contains(c));
            Assert.AreEqual(1, y.Graduates);
        }

        [Test]
        public void MentorAndLessons_Help_ButTheMentorTrainsSlower()
        {
            var sim = Club(); var y = sim.Youth; y.TryOpen();
            var save = sim.CreateSaveData(); save.club.players.Clear();
            save.club.players.Add(new PlayerSaveData { id = 900, name = "Mentor", age = 20, skill = 40, potential = 80, wage = 1, contractEndDay = 9999 });
            sim.Restore(save);
            var c = y.Children[0]; var p = sim.Club.Players[0];
            float child = y.DailyGain(c), own = sim.Club.DailyGain(p, 1f);
            y.SetMentor(900);
            Assert.AreEqual(child * Youth.MentorGain, y.DailyGain(c), 1e-4f);
            Assert.AreEqual(own * Youth.MentorSlowdown, sim.Club.DailyGain(p, 1f), 1e-4f);
            float skill = c.skill;
            Assert.IsTrue(y.TryLesson(c.id)); Assert.IsFalse(y.TryLesson(c.id), "only every few days");
            Assert.AreEqual(skill + Youth.LessonSkill, c.skill, 1e-3f);
            sim.Club.AttributesEnabled = true; // TRAIN-001: the weakest attribute gets the most of it, the rest as ever
            var old = y.Children[1]; var was = Athlete.Of(old); var weak = was.Weakest;
            Assert.IsTrue(y.TryLesson(old.id));
            var now = Athlete.Of(old);
            Assert.AreEqual(was.Skill + Youth.LessonSkill, old.skill, 1e-3f);
            Assert.Greater(now[weak] - was[weak], 3f); Assert.Less(now[was.Strongest] - was[was.Strongest], 2f);
            sim.TryReleasePlayer(900); sim.AdvanceDay();
            Assert.AreEqual(0, y.MentorId);
        }

        [Test]
        public void NobodyStaysForEver_AndTheGroupIsNeverTooLarge()
        {
            var sim = Club(9u); var y = sim.Youth; y.TryOpen();
            int first = y.Children[0].id;
            for (int i = 0; i < 700; i++)
            {
                sim.AdvanceDay();
                Assert.LessOrEqual(y.Children.Count, Youth.Places);
                foreach (var c in y.Children) Assert.Less(c.age, Youth.LeaveAge);
            }
            Assert.IsFalse(new List<YouthChild>(y.Children).Exists(c => c.id == first));
            Assert.Greater(y.Children.Count, 2);
        }

        [Test]
        public void Youth_IsSaved_AndDamagedSavesWork()
        {
            var sim = Club(); var y = sim.Youth; y.TryOpen();
            for (int i = 0; i < 40; i++) sim.AdvanceDay();
            var save = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(sim.CreateSaveData()));
            var again = Club(77u); again.Restore(save);
            Assert.IsTrue(again.Youth.IsOpen);
            Assert.AreEqual(y.Children.Count, again.Youth.Children.Count);
            Assert.AreEqual(y.Children[0].skill, again.Youth.Children[0].skill, 1e-3f);
            Assert.AreEqual(y.NextCupDay, again.Youth.NextCupDay);
            save.youth = null;
            Assert.DoesNotThrow(() => again.Restore(save));
            Assert.IsFalse(again.Youth.IsOpen);
            save.youth = new YouthSaveData { open = true, nextCup = -5, mentor = 12345, children = new List<YouthChild> { null, new YouthChild { id = 5, skill = float.NaN, potential = 500, age = 99 }, new YouthChild { id = 5 } } };
            Assert.DoesNotThrow(() => again.Restore(save));
            Assert.AreEqual(1, again.Youth.Children.Count);
            for (int i = 0; i < 100; i++) again.AdvanceDay();
        }
    }
}
