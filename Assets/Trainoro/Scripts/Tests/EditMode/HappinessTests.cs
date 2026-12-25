using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>
    /// M3a happiness: factor scores, drift, joining / leaving, visitors and prices. Default weights
    /// space 0.25 · value 0.35 · separators 0.20 · comfort 0.20. The bare test hall (1 club table touching two walls,
    /// nothing else, fair prices) scores space 100, value 70, separators 62.5, comfort 40 → 70.
    /// </summary>
    public class HappinessTests
    {
        TestData _data;
        HappinessSettings S => _data.Hall.happiness;

        [SetUp] public void SetUp() => _data = new TestData();
        [TearDown] public void TearDown() => _data.Dispose();

        ClubSimulation Club(out FacilityState hall, int level = 1, int members = 0, int money = 5000)
        {
            var sim = new ClubSimulation(money, _data.Find);
            hall = _data.Facility(level, members);
            sim.AddFacility(hall);
            return sim;
        }

        // ---------------------------------------------------------------- Pure rules

        [Test]
        public void ValueScore_IsSeventyAtFairPrice_AndMovesWithPrice()
        {
            Assert.AreEqual(70f, Happiness.ValueScore(10, 10, S), 1e-3);
            Assert.AreEqual(100f, Happiness.ValueScore(8, 10, S), 1e-3);
            Assert.AreEqual(40f, Happiness.ValueScore(12, 10, S), 1e-3);
            Assert.AreEqual(-80f, Happiness.ValueScore(20, 10, S), 1e-3);  // 2× fair
            Assert.AreEqual(-100f, Happiness.ValueScore(40, 10, S), 1e-3); // floor
            Assert.AreEqual(100f, Happiness.ValueScore(0, 10, S), 1e-3);
        }

        [Test]
        public void Drift_ClosesAQuarterOfTheGapPerDay()
        {
            Assert.AreEqual(60f, Happiness.Drift(50f, 90f, S), 1e-3);
            Assert.AreEqual(45f, Happiness.Drift(50f, 30f, S), 1e-3);
        }

        [Test]
        public void Joins_NoneBelowFifty_NormalAtEighty_MoreWhenDelighted()
        {
            Assert.AreEqual(0, Happiness.Joins(10, 0.25f, 49f, S));
            Assert.AreEqual(3, Happiness.Joins(10, 0.25f, 80f, S)); // 10 × 0.25 × 1 = 2.5 → 3
            Assert.AreEqual(4, Happiness.Joins(10, 0.25f, 100f, S)); // factor capped at 1.5 → 3.75 → 4
            Assert.AreEqual(0, Happiness.Joins(0, 0.25f, 100f, S));
        }

        [Test]
        public void Leaves_NoneWhenContent_AtLeastOneWhenUnhappy_FifteenPercentAtWorst()
        {
            Assert.AreEqual(0, Happiness.Leaves(20, 50f, S));
            Assert.AreEqual(1, Happiness.Leaves(20, 49f, S));
            Assert.AreEqual(2, Happiness.Leaves(20, 35f, S)); // 20 × 0.15 × 0.5 = 1.5 → 2
            Assert.AreEqual(3, Happiness.Leaves(20, 10f, S)); // full rate
            Assert.AreEqual(0, Happiness.Leaves(0, 10f, S));
        }

        [Test]
        public void Visitors_DependOnFreeTables_Mood_AndPrice()
        {
            Assert.AreEqual(6, Happiness.Visitors(10, 0.6f, 80f, 15, 15));
            Assert.AreEqual(3, Happiness.Visitors(10, 0.6f, 80f, 30, 15)); // double price → half
            Assert.AreEqual(0, Happiness.Visitors(10, 0.6f, 0f, 15, 15));
            Assert.AreEqual(0, Happiness.Visitors(0, 0.6f, 80f, 15, 15));
            Assert.AreEqual(1, Happiness.Conversions(10, 75f, 5, S));
            Assert.AreEqual(0, Happiness.Conversions(10, 60f, 5, S));
        }

        // ---------------------------------------------------------------- Factors from the layout

        [Test]
        public void BareTable_ScoresAsDocumented()
        {
            Club(out var hall);
            var b = hall.EvaluateHappiness();
            Assert.AreEqual(100f, b.space, 1e-3);
            Assert.AreEqual(0.5f, b.separatorCoverage, 1e-3); // two walls of four
            Assert.AreEqual(62.5f, b.separators, 1e-3);
            Assert.AreEqual(40f, b.comfort, 1e-3);
            Assert.AreEqual(70f, b.memberValue, 1e-3);
            Assert.AreEqual(70f, b.memberTarget, 1e-3);
        }

        [Test]
        public void ConvertedCourtKit_IsFullyEnclosed()
        {
            var layout = new HallLayout(TestData.GridWidth, TestData.GridDepth);
            foreach (var p in CourtKitLayout.Expand(10, 8, 0))
                Assert.IsTrue(layout.TryPlace(_data.Find(p.equipmentId), p.x, p.y, p.rotation, out _, out var e), e.ToString());
            var table = layout.Items[0];
            Assert.IsTrue(table.Definition.isTable);
            Assert.AreEqual(SpaceTier.Optimal, table.Space);
            Assert.AreEqual(40f / 44f, Happiness.Coverage(layout, table, S), 1e-3); // ends have an entry gap
            var b = Happiness.Evaluate(layout, d => 10, S);
            Assert.AreEqual(100f, b.separators, 1e-3);
        }

        [Test]
        public void Comfort_RisesWithFurniturePerTable()
        {
            var sim = Club(out var hall, level: 2);
            Assert.IsTrue(hall.TryBuy(_data.Bench, 20, 20, 0, sim.Ledger, out _, out string r), r);
            Assert.AreEqual(100f, hall.EvaluateHappiness().comfort, 1e-3);
        }

        [Test]
        public void SmallSpace_LowersSpaceScore()
        {
            var sim = Club(out var hall, level: 2);
            Assert.IsTrue(hall.TryBuy(_data.Table, 14, 2, 0, sim.Ledger, out var b, out string r), r); // small zones touch
            Assert.AreEqual(SpaceTier.Small, b.Space);
            var score = hall.EvaluateHappiness();
            Assert.AreEqual(40f, score.space, 1e-3);
            Assert.AreEqual(2, score.smallTables);
        }

        // ---------------------------------------------------------------- Daily simulation

        [Test]
        public void Overcharging_MakesMembersUnhappy_AndTheyLeave_ThenReturnWhenCheaper()
        {
            var sim = Club(out var hall, members: 10);
            hall.SetMemberFee(20); // 2× fair: value −80 → target 17.5
            int left = 0, joined = 0;
            for (int i = 0; i < 12; i++) { sim.AdvanceDay(); left += hall.LastDayLeft; joined += hall.LastDayJoined; }
            Assert.Less(hall.MemberHappiness, 50f);
            Assert.Less(hall.Members, 10);
            Assert.AreEqual(10 - hall.Members, left - joined);
            Assert.Greater(left, 0);

            int low = hall.Members;
            hall.SetMemberFee(8); // 20% below fair: value 100 → target 80.5
            for (int i = 0; i < 20; i++) sim.AdvanceDay();
            Assert.Greater(hall.MemberHappiness, 70f);
            Assert.Greater(hall.Members, low);
        }

        [Test]
        public void PerfectHall_StillLosesMembers_WhenFeeIsDoubled()
        {
            // Everything else maxed: space 100, separators 100, comfort 100 → environment 65 of the 65 possible.
            var b = new HappinessBreakdown { space = 100f, separators = 100f, comfort = 100f };
            Happiness.ApplyPrices(ref b, 36, 18, 25, 25, S);
            Assert.Less(b.memberTarget, S.leaveThreshold);        // 65 − 28 = 37
            Happiness.ApplyPrices(ref b, 27, 18, 25, 25, S);      // 1.5× fair: a premium club is still fine
            Assert.GreaterOrEqual(b.memberTarget, S.leaveThreshold);
        }

        [Test]
        public void Visitors_PayPerVisit_AndUseFreeTables()
        {
            var sim = Club(out var hall, members: 0, money: 0);
            sim.AdvanceDay();
            // happiness 70: 2 members join (10 × 0.25 × 0.67 → 2); 8 free × 0.6 demand × 0.5 fill (HAP-004) × 0.875 = 2.1 → 2 visitors
            Assert.AreEqual(2, hall.Members);
            Assert.AreEqual(2, hall.LastDayVisitors);
            // SYS-001: the 2 newcomers split into a casual ($7) and a regular ($10).
            Assert.AreEqual(1, hall.MembersOf(MembershipType.Casual));
            Assert.AreEqual(7 + 10 + 2 * 15, hall.LastDayIncome);
            Assert.AreEqual(47 - 25, sim.Ledger.Money);
        }

        [Test]
        public void Prices_AreClamped_AndRaiseChanged()
        {
            Club(out var hall);
            int changes = 0;
            hall.Changed += () => changes++;
            hall.SetMemberFee(-5);
            Assert.AreEqual(0, hall.MemberFee);
            hall.SetVisitPrice(500);
            Assert.AreEqual(FacilityState.MaxPrice, hall.VisitPrice);
            Assert.AreEqual(2, changes);
        }

        [Test]
        public void V3Save_LoadsWithFairPrices_AndDefaultHappiness()
        {
            const string v3 = "{\"version\":3,\"day\":40,\"money\":900,\"facilities\":[{\"id\":\"training_hall\",\"level\":3,\"members\":5," +
                              "\"hasLayout\":true,\"nextItemId\":2,\"items\":[" +
                              "{\"id\":1,\"equipmentId\":\"table_competition\",\"x\":4,\"y\":2,\"rotation\":0,\"colorIndex\":1}]}]}";
            Assert.IsTrue(SaveService.TryFromJson(v3, out var data, out string error), error);
            Assert.AreEqual(SaveData.CurrentVersion, data.version); // v3 → v4 → v5
            var sim = new ClubSimulation(0, _data.Find);
            var hall = _data.Facility(1, 0, 0);
            sim.AddFacility(hall);
            CollectionAssert.IsEmpty(sim.Restore(data));
            Assert.AreEqual(15, hall.MemberFee);  // L3 $12 × 1.25
            Assert.AreEqual(23, hall.VisitPrice); // L3 $18 × 1.25 = 22.5 → 23
            Assert.AreEqual(S.startHappiness, hall.MemberHappiness, 1e-3);
            Assert.AreEqual(S.startHappiness, hall.VisitorHappiness, 1e-3);
        }
    }
}
