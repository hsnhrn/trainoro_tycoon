using System.Linq;
using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;

namespace Trainoro.Tests
{
    /// <summary>ECO-010: the game says what the money can do, once and one reminder, and is silent when money is short.</summary>
    public class MoneyAdviceTests
    {
        TestData _data;
        [SetUp] public void SetUp() => _data = new TestData();
        [TearDown] public void TearDown() => _data.Dispose();

        /// <summary>A club that earns money, with <paramref name="spare"/> on top of the reserve after one day.</summary>
        ClubSimulation Club(int level, int spare, int members = 20, int tables = 2)
        {
            var sim = new ClubSimulation(100000, _data.Find, new ClubSettings(), 3u);
            sim.AddFacility(_data.Facility(level, members, tables));
            sim.MainFacility.RoomRules.catalogLookup = _data.Find;
            sim.EnsureStarted();
            Set(sim, 1);
            sim.AdvanceDay();
            Set(sim, spare);
            return sim;
        }

        static void Set(ClubSimulation sim, int spare) => sim.Ledger.Add(sim.MoneyAdvice.Reserve + spare - sim.Ledger.Money, "test");
        static void Day(ClubSimulation sim, int spare) { Set(sim, spare); sim.AdvanceDay(); Set(sim, spare); }
        static MoneyNews Open(ClubSimulation sim) => sim.MoneyAdvice.Open(out _);

        [Test]
        public void AStage_IsAnnounced_ForThreeSeenDays_ThenOneReminder_ThenSilence()
        {
            var sim = Club(3, 1000);
            Assert.IsFalse(sim.MoneyAdvice.Silent, "the test club earns money");
            Assert.IsNull(Open(sim), "$3,000 are not there yet");
            for (int i = 0; i < 6; i++) Day(sim, 4000);
            var n = Open(sim);
            Assert.IsNotNull(n, "it waits until it was on screen");
            int seenDays = 0, reminders = 0; bool was = false;
            for (int i = 0; i < 60; i++)
            {
                n = Open(sim);
                if (n != null) { sim.MoneyAdvice.Shown(n); seenDays++; if (!was) reminders++; }
                was = n != null;
                Day(sim, 4000);
            }
            Assert.AreEqual(2, reminders, "the message and one reminder");
            Assert.AreEqual(2 * MoneyAdvice.ShowDays, seenDays);
        }

        [Test]
        public void ATap_EndsTheMessage_AndThePaidStageMakesRoomForTheNext()
        {
            var sim = Club(3, 0);
            Day(sim, 10000);
            var n = sim.MoneyAdvice.Open(out var hall);
            Assert.AreSame(sim.MainFacility, hall);
            sim.MoneyAdvice.Tapped(n);
            Assert.IsNull(Open(sim));
            Assert.IsTrue(hall.TryPayUpgradeStage(sim.Ledger));
            Day(sim, 10000);
            Assert.IsNotNull(Open(sim), "the second stage is news of its own");
            Assert.AreEqual(hall.NextUpgradeStage.title, sim.MoneyAdvice.Stage(hall).Title);
        }

        [Test]
        public void Silent_WithoutTheReserve_WhileLosingMoney_WhileBuilding_AndOnTheFirstLevel()
        {
            var sim = Club(3, 0);
            Day(sim, 2999);
            Assert.IsNull(Open(sim), "five days of costs stay");
            Day(sim, 3000);
            Assert.IsNotNull(Open(sim));
            Set(sim, 2000);
            Assert.IsNull(Open(sim), "spent on something else meanwhile");

            var loses = Club(3, 50000, members: 0, tables: 1);
            Assert.Less(loses.RunningNet, 0);
            loses.AdvanceDay();
            Assert.IsNull(Open(loses));
            Assert.IsEmpty(loses.MoneyAdvice.List(loses.MainFacility));

            var builds = Club(3, 40000);
            Assert.IsTrue(builds.MainFacility.TryUpgrade(builds.Ledger));
            Day(builds, 200000);
            Assert.IsNull(Open(builds));

            var first = Club(1, 0, members: 10, tables: 1);
            Day(first, 5000);
            Assert.IsNull(Open(first), "the tutorial's tip does that");
        }

        [Test]
        public void WhatWasTold_IsSaved_AndAnOlderSaveLoads()
        {
            var sim = Club(3, 0);
            Day(sim, 4000);
            sim.MoneyAdvice.Tapped(Open(sim));
            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out _));
            var copy = Club(3, 0);
            copy.Restore(data);
            Assert.IsNull(Open(copy));
            Day(copy, 4000);
            Assert.IsNull(Open(copy), "not told again after loading");
            data.moneyNews = null;
            copy.Restore(data);
            Assert.IsNull(Open(copy));
            Day(copy, 4000);
            Assert.IsNotNull(Open(copy));
        }

        [Test]
        public void TheList_NamesOnlyWhatCanBePaid_AtMostThree()
        {
            foreach (int spare in new[] { 100, 1500, 3000, 12000, 200000 })
                for (int level = 1; level <= 5; level++)
                {
                    var sim = Club(level, spare);
                    var list = sim.MoneyAdvice.List(sim.MainFacility);
                    Assert.LessOrEqual(list.Count, MoneyAdvice.Most);
                    foreach (var u in list)
                    {
                        Assert.That(u.Cost, Is.InRange(1, spare), $"{u.Kind} level {level}");
                        Assert.IsFalse(string.IsNullOrEmpty(u.Title) || string.IsNullOrEmpty(u.Effect), u.Kind.ToString());
                        if (u.Kind == MoneyUseKind.Stage) Assert.IsTrue(sim.MainFacility.CanPayUpgradeStage(sim.Ledger, out _) || sim.MainFacility.CanUpgrade(sim.Ledger, out _));
                    }
                }
        }

        [Test]
        public void BetterTables_AsManyAsTheMoneyBuys_WithTheirPayback()
        {
            var sim = Club(3, 1100, members: 24);
            var h = sim.MainFacility;
            var one = sim.MoneyAdvice.List(h).FirstOrDefault(u => u.Kind == MoneyUseKind.Tables);
            Assert.IsNotNull(one);
            Assert.AreEqual(1000, one.Cost, "one of two");
            Assert.Greater(one.PayDays, 0);
            Set(sim, 2500);
            Assert.AreEqual(2000, sim.MoneyAdvice.List(h).First(u => u.Kind == MoneyUseKind.Tables).Cost);
        }

        [Test]
        public void TheWholeUpgrade_IsOfferedOnlyWhenTheReserveStays()
        {
            var sim = Club(3, 29000);
            var h = sim.MainFacility;
            Assert.AreEqual(3000, sim.MoneyAdvice.Stage(h).Cost);
            Set(sim, 30000);
            Assert.AreEqual(30000, sim.MoneyAdvice.Stage(h).Cost);
        }

        [Test]
        public void LevelThree_InThreeStages_CostsTheSame()
        {
            var sim = Club(2, 20000);
            var h = sim.MainFacility;
            int money = sim.Ledger.Money;
            for (int i = 0; i < 3; i++) Assert.IsTrue(h.TryPayUpgradeStage(sim.Ledger));
            Assert.AreEqual(8000, money - sim.Ledger.Money);
            Assert.IsTrue(h.IsUpgrading);
            Assert.AreEqual(0.05f, h.StageBonus(ClubStageBenefit.Visitors), 1e-5f);
            Assert.AreEqual(0.05f, h.StageBonus(ClubStageBenefit.Joins), 1e-5f);
        }
    }
}
