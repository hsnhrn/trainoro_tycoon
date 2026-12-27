using NUnit.Framework;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>DECOR-001 (DR-102): floor colour, posters, flags, lamps and fan gallery.</summary>
    public class HallLookTests
    {
        TestData _data;
        [SetUp] public void SetUp() => _data = new TestData();
        [TearDown] public void TearDown() => _data.Dispose();

        ClubSimulation Club(int money)
        {
            var sim = new ClubSimulation(money, _data.Find, new ClubSettings(), 5u);
            sim.AddFacility(_data.Facility(3, 20, 3));
            sim.MainFacility.IgnoreShopLock = true; // SHOP-001: the steps have their own tests
            sim.EnsureStarted();
            return sim;
        }

        [Test]
        public void Extras_CostOnce_AndMakePeopleHappier()
        {
            var sim = Club(20000); var f = sim.MainFacility;
            var before = f.EvaluateHappiness();
            int money = sim.Ledger.Money, spent = 0;
            foreach (HallExtra e in System.Enum.GetValues(typeof(HallExtra)))
            {
                spent += f.ExtraPrice(e);
                Assert.IsTrue(f.TryBuyExtra(e, sim.Ledger));
                Assert.IsFalse(f.TryBuyExtra(e, sim.Ledger), "only once");
            }
            Assert.AreEqual(money - spent, sim.Ledger.Money);
            var after = f.EvaluateHappiness();
            Assert.AreEqual(5f, after.lookBonus);
            Assert.AreEqual(Mathf.Min(100f, before.memberTarget + 5f), after.memberTarget, 0.01f);
            Assert.AreEqual(Mathf.Min(100f, before.visitorTarget + 5f), after.visitorTarget, 0.01f);
            Assert.AreEqual(FacilityState.ExtraNames.Length, FacilityState.ExtraTexts.Length);
        }

        [Test]
        public void WithoutMoney_NothingChanges()
        {
            var sim = Club(10); var f = sim.MainFacility;
            Assert.IsFalse(f.TryBuyExtra(HallExtra.Posters, sim.Ledger));
            Assert.IsFalse(f.TryPaintFloor(2, sim.Ledger));
            Assert.AreEqual(0, f.LookKey);
            Assert.AreEqual(10, sim.Ledger.Money);
        }

        [Test]
        public void Look_IsSaved_AndDamagedValuesAreIgnored()
        {
            var sim = Club(20000); var f = sim.MainFacility;
            Assert.IsTrue(f.TryPaintFloor(3, sim.Ledger));
            Assert.IsFalse(f.TryPaintFloor(3, sim.Ledger), "already that colour");
            Assert.IsFalse(f.TryPaintFloor(99, sim.Ledger));
            Assert.IsTrue(f.TryBuyExtra(HallExtra.Gallery, sim.Ledger));
            var save = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(sim.CreateSaveData()));
            var again = Club(0); again.Restore(save);
            Assert.AreEqual(f.LookKey, again.MainFacility.LookKey);
            Assert.IsTrue(again.MainFacility.Has(HallExtra.Gallery));
            save.facilities[0].floorColour = -7; save.facilities[0].extras = -1;
            again.Restore(save);
            Assert.AreEqual(0, again.MainFacility.FloorColour);
            Assert.AreEqual(5f, again.MainFacility.LookBonus);
            Assert.AreEqual(FacilityState.FloorColours.Length, FacilityState.FloorNames.Length);
        }

        [Test]
        public void TheGallery_HelpsTheMainClubAtHome()
        {
            var sim = Club(20000);
            sim.AdvanceDay();
            Assert.AreEqual(0f, sim.Club.FanBonus);
            sim.MainFacility.TryBuyExtra(HallExtra.Gallery, sim.Ledger);
            sim.AdvanceDay();
            Assert.AreEqual(FacilityState.GalleryHomeBonus, sim.Club.FanBonus);
        }
    }
}
