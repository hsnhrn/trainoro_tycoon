using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;
using UnityEditor;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>ECO-007 / DR-120: dear hall upgrades in stages, better tables in one tap, and the goal for them.</summary>
    public class HallStagesTests
    {
        TestData _data;
        [SetUp] public void SetUp() => _data = new TestData();
        [TearDown] public void TearDown() => _data.Dispose();

        ClubSimulation Club(int money, int level, int members = 10, int tables = 2)
        {
            var sim = new ClubSimulation(money, _data.Find, new ClubSettings(), 3u);
            sim.AddFacility(_data.Facility(level, members, tables));
            sim.EnsureStarted();
            sim.AdvanceDay();
            sim.Ledger.Add(money - sim.Ledger.Money, "test");
            return sim;
        }

        static FacilityDefinition RealHall => AssetDatabase.LoadAssetAtPath<FacilityDefinition>("Assets/Trainoro/Data/TrainingHallDefinition.asset");

        [Test]
        public void TheGamesStages_CostExactlyTheUpgrade_AndMatchTheDefaults()
        {
            for (int l = 1; l <= 5; l++)
            {
                var real = RealHall.levels[l - 1]; var plain = _data.Hall.levels[l - 1];
                Assert.AreEqual(l >= 4 ? 5 : l == 3 ? 3 : 0, real.stages.Length, $"level {l}"); // level 3: ECO-010
                if (l < 3) continue;
                Assert.AreEqual(real.upgradeCost, real.stages.Sum(s => s.price));
                Assert.AreEqual(ClubStageBenefit.None, real.stages.Last().benefit);
                for (int i = 0; i < real.stages.Length; i++)
                {
                    Assert.AreEqual(plain.stages[i].title, real.stages[i].title);
                    Assert.AreEqual(plain.stages[i].price, real.stages[i].price);
                    Assert.AreEqual(plain.stages[i].benefit, real.stages[i].benefit);
                    Assert.AreEqual(plain.stages[i].amount, real.stages[i].amount, 1e-5f);
                    if (i > 0) Assert.Greater(real.stages[i].price, real.stages[i - 1].price);
                }
            }
        }

        [Test]
        public void EachStage_HelpsAtOnce_TheLastStartsTheWork_AndTheTotalIsThePrice()
        {
            var sim = Club(30000, 3);
            var h = sim.MainFacility;
            float visitors = h.Effects.visitorMultiplier, joins = h.Effects.joinMultiplier, training = h.TrainingQuality, sponsors = sim.Club.Sponsors.PayFactor;
            Assert.IsTrue(h.TryPayUpgradeStage(sim.Ledger));
            Assert.AreEqual(27000, sim.Ledger.Money);
            Assert.AreEqual(27000, h.UpgradeLeftToPay);
            Assert.AreEqual(training * 1.1f, h.TrainingQuality, 1e-3f);
            Assert.AreEqual(visitors, h.Effects.visitorMultiplier, 1e-4f, "not before it is paid");
            for (int i = 0; i < 3; i++) Assert.IsTrue(h.TryPayUpgradeStage(sim.Ledger));
            Assert.AreEqual(visitors * 1.2f / 1.05f, h.Effects.visitorMultiplier, 1e-3f);
            Assert.AreEqual(joins * 1.25f / 1.05f, h.Effects.joinMultiplier, 1e-3f); // the 5 % of level 3 are in both (ECO-010)
            Assert.AreEqual(sponsors + 0.15f, sim.Club.Sponsors.PayFactor, 1e-3f);
            Assert.IsFalse(h.IsUpgrading);
            Assert.AreEqual(3, h.Level);
            Assert.IsTrue(h.TryPayUpgradeStage(sim.Ledger));
            Assert.AreEqual(0, sim.Ledger.Money);
            Assert.IsTrue(h.IsUpgrading);
            Assert.IsNull(h.NextUpgradeStage);
            Assert.AreEqual(0.2f, h.StageBonus(ClubStageBenefit.Visitors), 1e-5f, "stays during the work");
            Assert.AreEqual(40000, h.UpgradesPaid, "with the two upgrades before it");
            for (int i = 0; i < 8; i++) sim.AdvanceDay();
            Assert.AreEqual(4, h.Level);
            Assert.AreEqual(0.2f, h.StageBonus(ClubStageBenefit.Visitors), 1e-5f, "and after it");
            Assert.AreEqual(0, h.UpgradeStagesPaid, "the next level starts with its own first stage");
            Assert.AreEqual(100000, h.UpgradeLeftToPay);
        }

        [Test]
        public void PaidAtOnce_CostsOnlyWhatIsLeft_AndGivesTheSame()
        {
            var a = Club(30000, 3); var b = Club(30000, 3);
            Assert.IsTrue(a.MainFacility.TryUpgrade(a.Ledger));
            b.MainFacility.TryPayUpgradeStage(b.Ledger); b.MainFacility.TryPayUpgradeStage(b.Ledger);
            Assert.IsTrue(b.MainFacility.TryUpgrade(b.Ledger));
            foreach (var s in new[] { a, b })
            {
                Assert.AreEqual(0, s.Ledger.Money);
                Assert.AreEqual(0.2f, s.MainFacility.StageBonus(ClubStageBenefit.Visitors), 1e-5f);
                Assert.AreEqual(0.25f, s.MainFacility.StageBonus(ClubStageBenefit.Joins), 1e-5f);
            }
            Assert.AreEqual(a.MainFacility.Effects.visitorMultiplier, b.MainFacility.Effects.visitorMultiplier, 1e-4f);
        }

        [Test]
        public void NoMoney_NoStage_AndSmallUpgradesHaveNone()
        {
            var sim = Club(2999, 3);
            Assert.IsFalse(sim.MainFacility.TryPayUpgradeStage(sim.Ledger));
            Assert.IsFalse(sim.MainFacility.CanPayUpgradeStage(sim.Ledger, out string why));
            StringAssert.Contains("$1 more", why);
            Assert.AreEqual(2999, sim.Ledger.Money);
            var small = Club(50000, 1);
            Assert.IsNull(small.MainFacility.NextUpgradeStage);
            Assert.IsFalse(small.MainFacility.TryPayUpgradeStage(small.Ledger));
        }

        [Test]
        public void PaidStages_AreSaved_AndAnOlderSaveHasNone()
        {
            var sim = Club(30000, 3);
            sim.MainFacility.TryPayUpgradeStage(sim.Ledger); sim.MainFacility.TryPayUpgradeStage(sim.Ledger);
            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out _));
            var copy = Club(0, 1);
            copy.Restore(data);
            Assert.AreEqual(2, copy.MainFacility.UpgradeStagesPaid);
            Assert.AreEqual(22500, copy.MainFacility.UpgradeLeftToPay);
            data.facilities[0].upgradeStagesPaid = 99;
            copy.Restore(data);
            Assert.AreEqual(4, copy.MainFacility.UpgradeStagesPaid, "a broken number never gives a free upgrade");
            data.facilities[0].upgradeStagesPaid = 0;
            copy.Restore(data);
            Assert.AreEqual(0, copy.MainFacility.UpgradeStagesPaid);
            Assert.AreEqual(0f, copy.MainFacility.StageBonus(ClubStageBenefit.Training));
        }

        [Test]
        public void ABoughtHall_GivesNoStagesTheClubDidNotPay_AndSellingLosesMoney()
        {
            var sim = Club(200000, 4);
            var h = sim.MainFacility;
            h.BoughtLevel = 4;
            Assert.AreEqual(0f, h.StageBonus(ClubStageBenefit.Visitors));
            int value = sim.SaleValue(h);
            h.TryPayUpgradeStage(sim.Ledger);
            Assert.AreEqual(10000, h.UpgradesPaid);
            Assert.That(sim.SaleValue(h) - value, Is.InRange(1, 9999));
            h.ForgetStages();
            Assert.AreEqual(0, h.UpgradesPaid);
        }

        // ---------------------------------------------------------------- Better tables

        [Test]
        public void ABetterTable_TakesTheOldOnesPlace_WithAddons_ForTheDifference()
        {
            var sim = Club(5000, 3);
            var h = sim.MainFacility;
            h.RoomRules.catalogLookup = _data.Find;
            var old = h.Layout.Items.First(i => i.Definition.isTable);
            Assert.IsTrue(h.TryBuyAddon(old.Id, _data.Robot, sim.Ledger, out string why), why);
            old.Condition = 40f;
            int money = sim.Ledger.Money, members = h.Members, tables = h.Tables, fee = h.FairMemberFee;
            var space = old.Space;
            Assert.AreEqual("table_competition", h.BetterTableFor(old).id);
            Assert.AreEqual(1000, h.SwapCost(old, h.BetterTableFor(old)), "$1,200 less the $200 of the old one");
            Assert.IsTrue(h.TrySwapTable(old, sim.Ledger, out var fresh, out why), why);
            Assert.AreEqual(money - 1000, sim.Ledger.Money);
            Assert.AreEqual((old.Id, old.X, old.Y, old.Rotation, old.ColorIndex), (fresh.Id, fresh.X, fresh.Y, fresh.Rotation, fresh.ColorIndex));
            Assert.AreEqual(space, fresh.Space);
            Assert.AreEqual(100f, fresh.Condition);
            Assert.AreEqual(_data.Robot, fresh.AddonIn(AddonSlot.Robot));
            Assert.AreEqual(members, h.Members, "nobody leaves over it");
            Assert.AreEqual(tables, h.Tables);
            Assert.Greater(h.FairMemberFee, fee);
            Assert.IsNull(h.BetterTableFor(fresh));
            Assert.IsNull(h.BetterTableFor(old), "no longer in the hall");
        }

        [Test]
        public void ABetterTable_NeedsTheLevelAndTheMoney_AndCanBeUndone()
        {
            var low = Club(5000, 1);
            low.MainFacility.RoomRules.catalogLookup = _data.Find;
            Assert.IsNull(low.MainFacility.BetterTableFor(low.MainFacility.Layout.Items[0]));
            var sim = Club(999, 3);
            var h = sim.MainFacility;
            h.RoomRules.catalogLookup = _data.Find;
            var old = h.Layout.Items.First(i => i.Definition.isTable);
            Assert.IsFalse(h.TrySwapTable(old, sim.Ledger, out _, out string why));
            StringAssert.Contains("$1 more", why);
            Assert.AreSame(old, h.Layout.Find(old.Id));
            sim.Ledger.Add(1, "test");
            var edit = new EditHistory();
            edit.Begin(h, sim.Ledger, _data.Find);
            Assert.IsTrue(h.TrySwapTable(old, sim.Ledger, out _, out _));
            Assert.AreEqual(0, sim.Ledger.Money);
            Assert.IsTrue(edit.Undo(out int back, out why), why);
            Assert.AreEqual(1000, back);
            Assert.AreEqual(old.Definition, h.Layout.Find(old.Id).Definition);
            Assert.IsTrue(edit.Redo(out _, out why), why);
            Assert.AreEqual(_data.ProTable, h.Layout.Find(old.Id).Definition);
        }

        [Test]
        public void TheAdvice_NamesPriceAndGain_OnlyWhileItPays()
        {
            var sim = Club(5000, 3, 24);
            var h = sim.MainFacility;
            h.RoomRules.catalogLookup = _data.Find;
            string text = h.BetterTablesAdvice();
            StringAssert.StartsWith("Better tables pay off: swap 2 for table_competitions ($2,000, about +$", text);
            foreach (var t in h.TrainingTables().ToList()) h.TrySwapTable(t, sim.Ledger, out _, out _);
            Assert.IsNull(h.BetterTablesAdvice());
            var empty = Club(5000, 3, 1);
            empty.MainFacility.RoomRules.catalogLookup = _data.Find;
            Assert.IsNull(empty.MainFacility.BetterTablesAdvice(), "one member does not pay for new tables");
        }

        [Test]
        public void ASaveOfTheThirdList_KeepsItsPlace_AndIsNotPaidForWhatIsNew()
        {
            var old = Goals.All.Where(g => !Goals.IsNewInFourthList(g.Id)).ToList();
            Assert.AreEqual(24, old.Count);
            for (int i = 0; i <= 24; i++)
            {
                var sim = Club(5000, 3); var save = sim.CreateSaveData();
                save.club.goalList = 2; save.club.goalIndex = i; save.club.goalsSettled = new List<string>();
                var copy = new ClubSimulation(0, _data.Find, new ClubSettings(), 3u) { GoalsEnabled = true };
                copy.AddFacility(_data.Facility(1, 0, 1));
                copy.Restore(save);
                Assert.AreEqual(5000, copy.Ledger.Money);
                Assert.GreaterOrEqual(copy.Club.GoalsDone, i);
                if (i == 24) Assert.IsNull(copy.CurrentGoal, "a finished list stays finished");
                else if (!old[i].Open) Assert.AreEqual(old[i].Id, copy.CurrentGoal.Id);
            }
        }
    }
}
