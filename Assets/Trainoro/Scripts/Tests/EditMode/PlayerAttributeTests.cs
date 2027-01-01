using System;
using System.Linq;
using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>TRAIN-001: the 13 attributes around a player's skill.</summary>
    public class PlayerAttributeTests
    {
        TestData _data;
        [SetUp] public void SetUp() => _data = new TestData();
        [TearDown] public void TearDown() => _data.Dispose();

        static readonly PlayerAttribute[] All = (PlayerAttribute[])Enum.GetValues(typeof(PlayerAttribute));
        static float Mean(Athlete p) => All.Sum(a => p[a] * Attributes.Weight(a));

        ClubSimulation NewSim(uint seed = 5u)
        {
            var sim = new ClubSimulation(1000000, _data.Find, new ClubSettings(), seed) { ClubFurnisher = null };
            sim.AddFacility(new FacilityState("training_hall_1", _data.Hall, new HallLayout(TestData.GridWidth, TestData.GridDepth), 1, 3));
            sim.EnsureStarted();
            sim.LeagueEnabled = true;
            sim.AdvanceDay();
            return sim;
        }

        static ClubPlayer Give(ClubSimulation sim, float skill, int potential = 60, int age = 20) =>
            sim.Club.AddPlayer("Test " + sim.Club.Players.Count, age, skill, potential, 5, 300, sim.Day, 0);

        static void Train(ClubPlayer p, PlayerAttribute a, float by) { var who = Athlete.Of(p); who.Improve(a, by); p.Skill = who.Skill; p.Trained = who.Trained; }

        [Test]
        public void Weights_AddUpToOne() { Assert.AreEqual(13, All.Length); Assert.AreEqual(1f, All.Sum(Attributes.Weight), 1e-4f); }

        [Test]
        public void TheAverage_IsAlwaysTheSkill([Values(2f, 12f, 35f, 60f, 88f, 98f)] float skill)
        {
            for (int id = 1; id < 400; id++)
            {
                var p = new Athlete { ProfileId = id, Age = 9 + id % 30, Skill = skill, Potential = 98 };
                Assert.AreEqual(skill, Mean(p), 0.01f, $"player {id}");
                foreach (var a in All) Assert.That(p[a], Is.InRange(0.01f, 100f));
            }
        }

        [Test]
        public void Players_HaveDifferentStrengths_AndTheYoungAreQuick()
        {
            var best = Enumerable.Range(1, 600).Select(id => new Athlete { ProfileId = id, Age = 22, Skill = 50f, Potential = 80 }.Strongest).Distinct().Count();
            Assert.AreEqual(13, best, "everything can be somebody's best");
            float Of(int age, PlayerAttribute a) => Enumerable.Range(1, 600).Average(id => new Athlete { ProfileId = id, Age = age, Skill = 50f, Potential = 80 }[a]);
            Assert.Greater(Of(15, PlayerAttribute.Speed), Of(31, PlayerAttribute.Speed) + 3f);
            Assert.Greater(Of(31, PlayerAttribute.Tactics), Of(15, PlayerAttribute.Tactics) + 3f);
        }

        [Test]
        public void Training_RaisesOneAttribute_AndTheSkillByItsWeight()
        {
            for (int id = 1; id < 60; id++)
            {
                var p = new Athlete { ProfileId = id, Age = 19, Skill = 42f, Potential = 80 }; var was = p;
                foreach (var a in new[] { PlayerAttribute.Backhand, PlayerAttribute.Serve, PlayerAttribute.Backhand })
                {
                    var before = p;
                    Assert.AreEqual(2f, p.Improve(a, 2f), 1e-4f);
                    Assert.AreEqual(before[a] + 2f, p[a], 0.01f);
                    Assert.AreEqual(before.Skill + 2f * Attributes.Weight(a), p.Skill, 1e-3f);
                    foreach (var o in All) if (o != a) Assert.AreEqual(before[o], p[o], 0.01f, $"{o} stays");
                    Assert.AreEqual(p.Skill, Mean(p), 0.01f);
                }
                Assert.IsNull(was.Trained);
            }
        }

        [Test]
        public void Training_EndsAtTheCeiling_ThePotential_And100()
        {
            for (int id = 1; id < 200; id++)
            {
                var p = new Athlete { ProfileId = id, Age = 20, Skill = 90f, Potential = 98 };
                for (int i = 0; i < 400; i++) p.Improve(All[i % 13], 3f);
                foreach (var a in All) Assert.LessOrEqual(p[a], p.Ceiling(a) + 0.02f);
                Assert.LessOrEqual(p.Skill, 98f);
                Assert.Greater(p.Skill, 97.5f);
                Assert.AreEqual(0f, p.Improve(PlayerAttribute.Serve, float.NaN));
            }
            var full = new Athlete { ProfileId = 3, Age = 20, Skill = 50f, Potential = 50 };
            Assert.AreEqual(0f, full.Improve(PlayerAttribute.Speed, 1f));
            Assert.AreEqual(50f, full.Skill);
        }

        [Test]
        public void Profile_StaysThroughSaving_Sale_AndPurchase()
        {
            var sim = NewSim();
            var p = Give(sim, 32, 60);
            Train(p, PlayerAttribute.Backhand, 5f);
            float bh = Athlete.Of(p)[PlayerAttribute.Backhand], serve = Athlete.Of(p)[PlayerAttribute.Serve];

            var copy = NewSim(77u);
            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out _));
            copy.Restore(data);
            var q = copy.Club.Players.First(x => x.Id == p.Id);
            Assert.AreEqual(bh, Athlete.Of(q)[PlayerAttribute.Backhand], 0.01f);

            var r = RivalPlayer.From(p, 123456);
            Assert.AreEqual(bh, Athlete.Of(r)[PlayerAttribute.Backhand], 0.01f);
            Assert.AreEqual(serve, Athlete.Of(League.Load(League.Save(r)))[PlayerAttribute.Serve], 0.01f);
            Assert.AreEqual(p.Skill, r.Skill);

            // A player of the market is the same person after the purchase.
            var star = copy.Transfers.FreeAgents.FirstOrDefault(x => copy.Transfers.CanBuy(null, x, copy.Day, out _));
            Assume.That(star, Is.Not.Null);
            var seen = Athlete.Of(star);
            Assert.IsTrue(copy.Transfers.TryBuy(star.Id, false, copy.Day, out string why), why);
            var mine = Athlete.Of(copy.Club.Players.Last());
            foreach (var a in All) Assert.AreEqual(seen[a], mine[a], 0.01f);
        }

        [Test]
        public void OldSaves_KeepEverybodysSkill_AndDamagedOnesAreIgnored()
        {
            var sim = NewSim();
            Give(sim, 41f);
            string json = SaveService.ToJson(sim.CreateSaveData());
            Assert.IsTrue(SaveService.TryFromJson(json, out var old, out _));
            foreach (var x in old.club.players) { x.profileId = 0; x.trained = null; }
            old.club.players[0].trained = new[] { 1f, 2f };
            var copy = NewSim(3u);
            copy.Restore(old);
            Assert.AreEqual(41f, copy.Club.Players[0].Skill);
            Assert.AreEqual(41f, Mean(Athlete.Of(copy.Club.Players[0])), 0.01f);
            Assert.IsNull(Attributes.Checked(Enumerable.Repeat(float.NaN, 13).ToArray()));
        }
    }
}
