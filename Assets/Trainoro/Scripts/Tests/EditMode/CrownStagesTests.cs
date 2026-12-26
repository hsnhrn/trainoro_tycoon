using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;
using UnityEditor;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>ECO-006 / DR-092: Crown Bay is paid in stages; each gives the club a small benefit, the last hands it over.</summary>
    public class CrownStagesTests
    {
        const string Id = "crown";
        const int Price = 25000000;
        static FacilityDefinition RealHall => AssetDatabase.LoadAssetAtPath<FacilityDefinition>("Assets/Trainoro/Data/TrainingHallDefinition.asset");
        static HallSiteCatalog Sites => AssetDatabase.LoadAssetAtPath<HallSiteCatalog>("Assets/Trainoro/Data/HallSites.asset");
        static EquipmentCatalog Shop => AssetDatabase.LoadAssetAtPath<EquipmentCatalog>("Assets/Trainoro/Data/EquipmentCatalog.asset");

        static EquipmentDefinition Find(string id)
        {
            var d = Shop.Find(id);
            return d != null ? d : RealHall.rooms.furniture.FirstOrDefault(x => x != null && x.id == id);
        }

        static ClubSimulation Real(int money)
        {
            var sim = new ClubSimulation(money, Find, new ClubSettings(), 7u);
            sim.HallFactory = (id, size, town) =>
            {
                var s = Sites.Find(sim.Locality(town).SiteId, size);
                return s != null ? s.CreateEmptyState(id, RealHall) : new FacilityState(id, RealHall, new HallLayout(42, 26), 1, 0);
            };
            sim.AddFacility(new FacilityState("training_hall_1", RealHall, new HallLayout(42, 26), 1, 3));
            sim.EnsureStarted();
            sim.LeagueEnabled = true;
            return sim;
        }

        /// <summary>Pays this many stages; returns the hall the last one hands over.</summary>
        static FacilityState Pay(ClubSimulation sim, int stages)
        {
            FacilityState hall = null;
            for (int i = 0; i < stages; i++) Assert.IsTrue(sim.TryPayStage(Id, out hall, out string r), r);
            return hall;
        }

        static ClubSimulation Reload(ClubSimulation sim, System.Action<SaveData> change = null)
        {
            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out string e), e);
            change?.Invoke(data);
            var copy = Real(0);
            copy.Restore(data);
            return copy;
        }

        [Test]
        public void Stages_AddUpToThePrice_AndGetDearer()
        {
            var c = Real(0).MapClubById(Id);
            Assert.That(c.StageCount, Is.InRange(4, 6));
            Assert.AreEqual(Price, c.Definition.stages.Sum(s => s.price));
            Assert.AreEqual(Price, Enumerable.Range(0, c.StageCount).Sum(c.StagePrice));
            for (int i = 1; i < c.StageCount; i++) Assert.Greater(c.StagePrice(i), c.StagePrice(i - 1));
            foreach (var s in c.Definition.stages.Take(c.StageCount - 1)) Assert.IsTrue(s.benefit != ClubStageBenefit.None && s.amount > 0f, s.title);
            Assert.IsTrue(RegionClubs.Defaults().Where(d => d.id != Id).All(d => d.stages.Length == 0), "every other club is bought at once");
            c.AskPrice = 31234500; // sold before for a lot: every stage gets dearer
            Assert.AreEqual(31234500, Enumerable.Range(0, c.StageCount).Sum(c.StagePrice));
        }

        [Test]
        public void Stages_ArePaidInOrder_BookedAsProperty_AndTheLastHandsOverTheClub()
        {
            var sim = Real(Price);
            var c = sim.MapClubById(Id);
            for (int i = 0; i < c.StageCount; i++)
            {
                Assert.AreSame(c.Definition.stages[i], c.NextStage);
                int price = c.NextPrice, before = sim.Ledger.Money;
                Assert.AreEqual(c.Definition.stages[i].price, price);
                Assert.AreEqual(before, c.LeftToPay);
                Assert.IsTrue(sim.TryPayStage(Id, out var hall, out string r), r);
                Assert.AreEqual(before - price, sim.Ledger.Money);
                bool last = i == c.StageCount - 1;
                Assert.AreEqual(last, hall != null);
                Assert.AreEqual(last, c.Ours);
                Assert.AreEqual(last ? 2 : 1, sim.Facilities.Count);
            }
            Assert.AreEqual(0, sim.Ledger.Money);
            Assert.AreEqual(-Price, sim.Ledger.Finance.Open.Get(FinanceCategory.Property));
            Assert.AreEqual(0, sim.Ledger.Finance.Open.RunningIncome);
            Assert.IsNull(c.NextStage);
            Assert.IsFalse(sim.TryPayStage(Id, out _, out _), "already ours");
        }

        [Test]
        public void LastStage_HandsOverTheSameClubAsBuyingIt()
        {
            var staged = Real(Price); var whole = Real(Price);
            var a = Pay(staged, staged.MapClubById(Id).StageCount);
            Assert.IsTrue(whole.TryBuyClub(Id, out var b, out string r), r);
            Assert.IsTrue(a.IsCrown && b.IsCrown);
            Assert.AreEqual(whole.Ledger.Money, staged.Ledger.Money);
            Assert.AreEqual(b.Members, a.Members);
            Assert.AreEqual(b.Tables, a.Tables);
            Assert.AreEqual(b.Level, a.Level);
            Assert.AreEqual(whole.SaleValue(b), staged.SaleValue(a));
            Assert.AreEqual(whole.Club.Staff.All.Count, staged.Club.Staff.All.Count);
            Assert.AreEqual(whole.Club.Coaches.Count, staged.Club.Coaches.Count);
            Assert.IsTrue(staged.League.TeamOf(Id).OwnedByUs);
        }

        [Test]
        public void Stage_IsRefused_WithoutTheMoney_InDebt_AndForOtherClubs()
        {
            var sim = Real(0);
            var c = sim.MapClubById(Id);
            sim.Ledger.Add(c.NextPrice - 1, "test");
            Assert.IsFalse(sim.TryPayStage(Id, out _, out string r));
            StringAssert.Contains("$1 more", r);
            Assert.AreEqual(0, c.StagesPaid);
            Assert.AreEqual(c.Definition.stages[0].price - 1, sim.Ledger.Money);
            sim.Ledger.Add(-c.NextPrice, "test");
            Assert.IsFalse(sim.TryPayStage(Id, out _, out _), "in debt");
            sim.Ledger.Add(10000000, "test");
            Assert.IsFalse(sim.TryPayStage("willow", out _, out _), "bought at once");
            Assert.IsFalse(sim.MapClubById("willow").Ours);
        }

        [Test]
        public void Benefits_ComeWithTheirStage_StayWithTheClub_AndEndWhenItIsSold()
        {
            var sim = Real(Price * 2);
            var c = sim.MapClubById(Id);
            var home = sim.MainFacility;
            float visitors = home.Effects.visitorMultiplier, joins = home.Effects.joinMultiplier;
            float Amount(ClubStageBenefit b) => c.Definition.stages.Where(s => s.benefit == b).Sum(s => s.amount);
            for (int i = 0; i < c.StageCount - 1; i++)
            {
                Assert.AreEqual(0f, sim.StageBonus(c.NextStage.benefit), "not before it is paid");
                Pay(sim, 1);
                Assert.Greater(sim.StageBonus(c.Definition.stages[i].benefit), 0f);
            }
            Assert.AreEqual(visitors * (1f + Amount(ClubStageBenefit.Visitors)), home.Effects.visitorMultiplier, 1e-3f);
            Assert.AreEqual(joins * (1f + Amount(ClubStageBenefit.Joins)), home.Effects.joinMultiplier, 1e-3f);
            Assert.AreEqual(1f + Amount(ClubStageBenefit.Sponsors), sim.Club.Sponsors.PayFactor, 1e-4f);
            Assert.AreEqual(Amount(ClubStageBenefit.Training), sim.Club.PartnerGain, 1e-4f);
            for (int d = 0; d < 8; d++) sim.AdvanceDay();
            Assert.AreEqual((int)Amount(ClubStageBenefit.Talents), sim.Club.PlayerCandidates.Count(p => p.FromAcademy));
            Assert.IsFalse(sim.Club.HostsGrandMasters, "the big rights only come with the club");

            var hall = Pay(sim, 1);
            Assert.AreEqual(1.25f, sim.Club.Sponsors.PayFactor, 1e-4f, "the TV studio's bonus instead of the stage's, not both");
            Assert.AreEqual(Amount(ClubStageBenefit.Training), sim.Club.PartnerGain, 1e-4f);
            for (int d = 0; d < 8; d++) sim.AdvanceDay();
            Assert.AreEqual(2, sim.Club.PlayerCandidates.Count(p => p.FromAcademy), "the own academy's two, not three");

            Assert.IsTrue(sim.TryLeaveHall(hall.Id, out string r), r);
            foreach (ClubStageBenefit b in System.Enum.GetValues(typeof(ClubStageBenefit))) Assert.AreEqual(0f, sim.StageBonus(b), b.ToString());
            Assert.AreEqual(1f, sim.Club.Sponsors.PayFactor);
            Assert.AreEqual(0f, sim.Club.PartnerGain);
            Assert.IsFalse(sim.Club.PlayerCandidates.Any(p => p.FromAcademy));
        }

        [Test]
        public void SellingAndBuyingBack_StartsFromTheFirstStage_AndNeverGainsMoney()
        {
            var sim = Real(Price * 3);
            var c = sim.MapClubById(Id);
            int start = sim.Ledger.Money;
            for (int round = 0; round < 2; round++)
            {
                int price = c.Price;
                var hall = Pay(sim, c.StageCount);
                int value = sim.SaleValue(hall);
                Assert.Less(value, price);
                Assert.IsTrue(sim.TryLeaveHall(hall.Id, out string r), r);
                Assert.AreEqual(0, c.StagesPaid);
                Assert.AreSame(c.Definition.stages[0], c.NextStage);
                Assert.Greater(c.LeftToPay, value);
                Assert.AreEqual(c.Price, c.LeftToPay);
            }
            Assert.Less(sim.Ledger.Money, start);
        }

        [Test]
        public void PaidStages_AreSaved()
        {
            var sim = Real(Price);
            Pay(sim, 5);
            for (int d = 0; d < 8; d++) sim.AdvanceDay();
            Assert.IsTrue(sim.Club.PlayerCandidates.Any(p => p.FromAcademy));
            var copy = Reload(sim);
            var c = copy.MapClubById(Id);
            Assert.AreEqual(5, c.StagesPaid);
            Assert.IsFalse(c.Ours);
            Assert.AreEqual(sim.MapClubById(Id).NextPrice, c.NextPrice);
            Assert.AreEqual(sim.Club.Sponsors.PayFactor, copy.Club.Sponsors.PayFactor, 1e-4f);
            Assert.AreEqual(sim.MainFacility.Effects.visitorMultiplier, copy.MainFacility.Effects.visitorMultiplier, 1e-3f);
            Assert.AreEqual(sim.Club.PlayerCandidates.Count(p => p.FromAcademy), copy.Club.PlayerCandidates.Count(p => p.FromAcademy), "the trial goes on after loading");
            copy.Ledger.Add(Price, "test");
            Assert.IsNotNull(Pay(copy, 1));
            Assert.IsTrue(c.Ours);
        }

        [Test]
        public void OlderSaves_StartAtTheFirstStage_AndAnOwnedCrownBayStaysOwned()
        {
            var sim = Real(Price);
            Assert.AreEqual(0, Reload(sim).MapClubById(Id).StagesPaid);
            Assert.IsTrue(sim.TryBuyClub(Id, out _, out string r), r);
            var copy = Reload(sim, d => { foreach (var m in d.mapClubs) m.stagesPaid = 0; }); // as saved before ECO-006
            var c = copy.MapClubById(Id);
            Assert.IsTrue(c.Ours);
            Assert.AreEqual(c.StageCount, c.StagesPaid);
            Assert.IsNull(c.NextStage);
            Assert.IsNotNull(copy.HallOf(c));
        }

        [Test]
        public void Bank_SellsClubs_ButPaidStagesStayPaid_AndBringNothing()
        {
            var sim = Real(10000000);
            sim.BankEnabled = true;
            Assert.IsTrue(sim.TryBuyClub("campus", out var campus, out string r), r);
            Pay(sim, 2);
            sim.Ledger.Add(-sim.Ledger.Money - 10000, "test");
            int days = 0;
            while (sim.MapClubById("campus").Ours && days++ < 200) { sim.Ledger.Add(-5000, "test"); sim.AdvanceDay(); }
            Assert.IsFalse(sim.MapClubById("campus").Ours, "the bank sells the other club");
            Assert.IsFalse(sim.GameOver);
            Assert.AreEqual(2, sim.MapClubById(Id).StagesPaid);
            sim.Ledger.Add(-sim.Ledger.Money - 10000, "test");
            while (!sim.GameOver && days++ < 400) { sim.Ledger.Add(-5000, "test"); sim.AdvanceDay(); }
            Assert.IsTrue(sim.Bankrupt, "paid stages don't pay a debt");
            Assert.Less(sim.Record().money, 1000000, "and aren't carried to the next club");
            Assert.IsFalse(sim.TryPayStage(Id, out _, out _));
        }
    }
}
