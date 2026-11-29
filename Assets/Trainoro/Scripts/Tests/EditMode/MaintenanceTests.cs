using System.Linq;
using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;

namespace Trainoro.Tests
{
    /// <summary>ECO-001: equipment wear, paid maintenance, condition penalty, contract renewals and the v6 save.</summary>
    public class MaintenanceTests
    {
        TestData _data;

        [SetUp]
        public void SetUp() => _data = new TestData();

        [TearDown]
        public void TearDown() => _data.Dispose();

        /// <summary>1 club table ($400), capacity 10 at L1. A full hall has no free places, so no joins or visitors.</summary>
        ClubSimulation NewClub(out FacilityState hall, int members = 10, int money = 10000, ClubSettings club = null)
        {
            var sim = new ClubSimulation(money, _data.Find, club ?? new ClubSettings(), 5u);
            hall = _data.Facility(1, members, 1);
            sim.AddFacility(hall);
            sim.EnsureStarted();
            return sim;
        }

        static PlacedItem Table(FacilityState hall) => hall.Layout.Items.First(i => i.Definition.isTable);

        // ---------------------------------------------------------------- Wear

        [Test]
        public void FullHall_TableWearsOnePointPerDay_WithMaintenanceOff()
        {
            var sim = NewClub(out var hall);
            hall.SetMaintenance(false);
            sim.AdvanceDay();
            Assert.AreEqual(10, hall.Members);
            Assert.AreEqual(99f, Table(hall).Condition, 1e-3);
            Assert.AreEqual(0, hall.LastDayMaintenance);
            Assert.AreEqual(0, sim.Ledger.Finance.LastDay.Get(FinanceCategory.Maintenance));
        }

        [Test]
        public void IdleTable_WearsAQuarter_OtherEquipmentATenth()
        {
            _data.Hall.levels[0].visitorDemand = 0f;
            var sim = NewClub(out var hall, members: 0);
            _data.Hall.happiness.joinThreshold = 101f; // nobody joins either
            hall.SetMaintenance(false);
            Assert.IsTrue(hall.TryBuy(_data.Barrier, 30, 20, 0, sim.Ledger, out var barrier, out string reason), reason);
            sim.AdvanceDay();
            Assert.AreEqual(0, hall.Members);
            Assert.AreEqual(99.75f, Table(hall).Condition, 1e-3);
            Assert.AreEqual(99.9f, barrier.Condition, 1e-3);
        }

        [Test]
        public void MaintenanceOn_KeepsFullCondition_AndCostsFourPercentOfPricePerPoint()
        {
            var sim = NewClub(out var hall);
            Assert.IsTrue(hall.MaintenanceOn, "on by default");
            Assert.AreEqual(16, hall.EstimatedMaintenance); // 1.0 point × $400 × 4 %
            int before = sim.Ledger.Money;
            sim.AdvanceDay();
            Assert.AreEqual(100f, Table(hall).Condition, 1e-3);
            Assert.AreEqual(16, hall.LastDayMaintenance);
            Assert.AreEqual(-16, sim.Ledger.Finance.LastDay.Get(FinanceCategory.Maintenance));
            Assert.AreEqual(before + 10 * 10 - 20 - 16, sim.Ledger.Money);
        }

        [Test]
        public void DearerTables_CostMoreToMaintain()
        {
            var club = _data.Facility(3, 0, 1);
            var pro = new FacilityState("pro", _data.Hall, new HallLayout(TestData.GridWidth, TestData.GridDepth), 3, 0);
            var c = TestData.TableCell(0);
            Assert.IsTrue(pro.Layout.TryPlace(_data.ProTable, c.x, c.y, 0, out _, out _));
            Assert.AreEqual(3 * club.EstimatedMaintenance, pro.EstimatedMaintenance); // $1,200 vs $400
        }

        [Test]
        public void WornTables_LowerHappiness_RepairsCatchUpWhenTurnedBackOn()
        {
            var sim = NewClub(out var hall);
            float fresh = hall.EvaluateHappiness().memberTarget;
            hall.SetMaintenance(false);
            for (int i = 0; i < 40; i++) sim.AdvanceDay();
            Assert.AreEqual(60f, Table(hall).Condition, 1e-3);
            var b = hall.EvaluateHappiness();
            Assert.AreEqual(10f, b.conditionPenalty, 1e-3); // (80 − 60) × 0.5
            Assert.AreEqual(fresh - 10f, b.memberTarget, 1e-3);

            hall.SetMaintenance(true);
            sim.AdvanceDay(); // wear 1 → 59, repair 1 + 5 catch-up → 65
            Assert.AreEqual(65f, Table(hall).Condition, 1e-3);
            Assert.AreEqual(6 * 16, hall.LastDayMaintenance);
        }

        [Test]
        public void ConditionPenalty_OnlyBelowThreshold()
        {
            var s = new HappinessSettings();
            var b = new HappinessBreakdown { memberTarget = 70f, visitorTarget = 70f };
            Happiness.ApplyCondition(ref b, 85f, s);
            Assert.AreEqual(0f, b.conditionPenalty);
            Assert.AreEqual(70f, b.memberTarget);
            b = new HappinessBreakdown { memberTarget = 70f, visitorTarget = 70f };
            Happiness.ApplyCondition(ref b, 30f, s);
            Assert.AreEqual(25f, b.conditionPenalty, 1e-4);
            Assert.AreEqual(45f, b.memberTarget, 1e-4);
            Assert.AreEqual(45f, b.visitorTarget, 1e-4);
        }

        // ---------------------------------------------------------------- Contracts

        [Test]
        public void MarketWages_CoachesRiseWithReputation_PlayersSteeplyWithSkill()
        {
            var sim = NewClub(out _);
            Assert.AreEqual(28, sim.Club.MarketWage(CoachRole.Club, 1)); // rep 0
            Assert.AreEqual(7, sim.Club.MarketWage(20f));               // 2 + 2.4 + 2.4 = 6.8
            Assert.AreEqual(50, sim.Club.MarketWage(80f));               // 2 + 9.6 + 38.4
        }

        [Test]
        public void Contracts_RenewAtMarketRate_EveryContractPeriod()
        {
            var settings = new ClubSettings { contractDays = 5 };
            var sim = NewClub(out _, club: settings, money: 100000);
            var p = sim.Club.PlayerCandidates[0];
            Assert.IsTrue(sim.TrySignPlayer(p.Id, out _));
            Assert.AreEqual(6, p.ContractEndDay); // signed day 1
            int oldWage = p.Wage;
            string renewed = null;
            sim.Club.ContractRenewed += (name, before, after) => renewed = $"{name}:{before}->{after}";

            settings.playerWagePerSkillSquared = 0.1f; // the market got dearer
            for (int i = 0; i < 4; i++) sim.AdvanceDay(); // day 5
            Assert.AreEqual(oldWage, p.Wage, "contract still running");
            sim.AdvanceDay(); // day 6
            Assert.AreEqual(sim.Club.MarketWage(p.Skill - p.LastGain), p.Wage);
            Assert.Greater(p.Wage, oldWage);
            Assert.AreEqual(11, p.ContractEndDay);
            Assert.AreEqual($"{p.Name}:{oldWage}->{p.Wage}", renewed);
        }

        // ---------------------------------------------------------------- Save

        [Test]
        public void Save_KeepsConditionMaintenanceAndContracts()
        {
            var sim = NewClub(out var hall, money: 100000);
            hall.SetMaintenance(false);
            sim.TrySignPlayer(sim.Club.PlayerCandidates[0].Id, out _);
            for (int i = 0; i < 10; i++) sim.AdvanceDay();
            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out string error), error);

            var copy = new ClubSimulation(0, _data.Find, new ClubSettings(), 1u);
            var copyHall = _data.Facility(1, 0, 0);
            copy.AddFacility(copyHall);
            CollectionAssert.IsEmpty(copy.Restore(data));
            Assert.IsFalse(copyHall.MaintenanceOn);
            Assert.AreEqual(Table(hall).Condition, Table(copyHall).Condition, 1e-3);
            Assert.AreEqual(sim.Club.Players[0].ContractEndDay, copy.Club.Players[0].ContractEndDay);
        }

        [Test]
        public void V5Save_LoadsWithMaintenanceOn_FullCondition_AndContractsFromNow()
        {
            const string v5 = "{\"version\":5,\"day\":50,\"money\":900,\"hasClub\":true," +
                              "\"club\":{\"reputation\":10,\"rngState\":7,\"nextId\":3,\"nextRefreshDay\":55,\"goalIndex\":0," +
                              "\"players\":[{\"id\":2,\"name\":\"A B\",\"age\":18,\"skill\":30,\"potential\":60,\"wage\":6,\"signedDay\":10}]}," +
                              "\"facilities\":[{\"id\":\"training_hall\",\"level\":1,\"members\":5,\"hasLayout\":true,\"nextItemId\":2," +
                              "\"memberFee\":10,\"visitPrice\":15,\"memberHappiness\":70,\"visitorHappiness\":70,\"items\":[" +
                              "{\"id\":1,\"equipmentId\":\"table_club\",\"x\":4,\"y\":2,\"rotation\":0,\"colorIndex\":0}]}]}";
            Assert.IsTrue(SaveService.TryFromJson(v5, out var data, out string error), error);
            Assert.AreEqual(SaveData.CurrentVersion, data.version);
            var sim = new ClubSimulation(0, _data.Find, new ClubSettings(), 1u);
            var hall = _data.Facility(1, 0, 0);
            sim.AddFacility(hall);
            CollectionAssert.IsEmpty(sim.Restore(data));
            Assert.IsTrue(hall.MaintenanceOn);
            Assert.AreEqual(100f, Table(hall).Condition);
            Assert.AreEqual(6, sim.Club.Players[0].Wage, "wage kept until the first renegotiation");
            Assert.AreEqual(50 + 90, sim.Club.Players[0].ContractEndDay);
        }
    }
}
