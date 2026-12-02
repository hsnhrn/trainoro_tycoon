using System.Linq;
using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>SPON-001 (Feature_Sponsors.md): offers by tier, slots, signing, daily pay, warnings, bonus targets, save, balance.</summary>
    public class SponsorTests
    {
        static SponsorBook Book(uint seed = 7u)
        {
            int id = 1;
            return new SponsorBook(new SponsorSettings(), new SimRandom(seed), () => id++);
        }

        static SponsorContext Ctx(float rep, int members = 20, float skill = 30f) =>
            new SponsorContext { reputation = rep, members = members, bestSkill = skill };

        // ---------------------------------------------------------------- AC1: offers, slots, signing

        [Test]
        public void Offers_OnlyFromTiersTheReputationReaches()
        {
            var b = Book();
            b.RefreshOffers(1, 8, Ctx(5f));
            Assert.AreEqual(0, b.Offers.Count, "below 10: nobody knows the club");
            for (int week = 0; week < 20; week++)
            {
                b.RefreshOffers(1 + week * 7, 8 + week * 7, Ctx(30f));
                Assert.AreEqual(2, b.Offers.Count, "old offers are replaced each week");
                foreach (var o in b.Offers)
                {
                    Assert.LessOrEqual(o.Tier, 1, "reputation 30 reaches Local and Regional only");
                    var t = b.TierOf(o);
                    Assert.That(o.Pay, Is.InRange(t.minPay, t.maxPay));
                    Assert.AreEqual(t.minReputation, o.MinReputation);
                    Assert.AreEqual(o.Pay * t.signingBonusDays, o.SigningBonus);
                    StringAssert.DoesNotContain("  ", o.Name);
                }
            }
            Assert.AreEqual(0, b.TopTier(10f));
            Assert.AreEqual(3, b.TopTier(85f));
        }

        [Test]
        public void Slots_GrowWithReputation_SigningPaysTheBonusOnce()
        {
            var b = Book();
            Assert.AreEqual(0, b.Slots(5f));
            Assert.AreEqual(1, b.Slots(15f));
            Assert.AreEqual(2, b.Slots(30f));
            Assert.AreEqual(3, b.Slots(50f));

            var ledger = new Ledger(0);
            b.RefreshOffers(1, 8, Ctx(15f));
            var first = b.Offers[0];
            Assert.IsTrue(b.TrySign(first.Id, 1, 15f, ledger, out string r), r);
            Assert.AreEqual(first.SigningBonus, ledger.Money, "signing bonus paid");
            Assert.AreEqual(first.SigningBonus, ledger.Finance.Open.Get(FinanceCategory.Sponsors));
            Assert.IsFalse(b.TrySign(first.Id, 1, 15f, ledger, out _), "the same offer can't be signed twice");
            Assert.IsFalse(b.TrySign(b.Offers[0].Id, 1, 15f, ledger, out r), "one slot at Local");
            StringAssert.Contains("slot", r);
            Assert.AreEqual(first.SigningBonus, ledger.Money, "bonus paid once");
        }

        [Test]
        public void Signing_RefusedWhenReputationFellBelowTheOffer()
        {
            var b = Book();
            b.RefreshOffers(1, 8, Ctx(30f));
            var o = b.Offers[0];
            Assert.IsFalse(b.TrySign(o.Id, 2, o.MinReputation - 1f, new Ledger(0), out string r));
            StringAssert.Contains("reputation", r);
            Assert.IsFalse(b.TrySign(o.Id, 9, 30f, new Ledger(0), out r), "expired");
        }

        // ---------------------------------------------------------------- AC2: daily pay, end, renewal

        [Test]
        public void Contract_PaysDaily_EndsAfterItsDays_ThenOffersRenewal()
        {
            var b = Book();
            var ledger = new Ledger(0);
            b.RefreshOffers(1, 8, Ctx(15f));
            var s = b.Offers[0];
            b.TrySign(s.Id, 1, 15f, ledger, out _);
            int afterBonus = ledger.Money;
            bool ended = false, renewal = false;
            b.Ended += (sp, renew) => { ended = true; renewal = renew; };
            for (int day = 2; day <= 1 + s.ContractDays; day++)
            {
                b.AdvanceDay(day, ledger, Ctx(15f, 0, 0f));
                if (day < 1 + s.ContractDays) Assert.AreEqual(1, b.Active.Count, $"active on day {day}");
            }
            Assert.IsTrue(ended && renewal);
            Assert.AreEqual(0, b.Active.Count);
            Assert.AreEqual(afterBonus + s.Pay * s.ContractDays + (s.TargetDone && s.TargetKind != SponsorTargetKind.None ? s.TargetBonus(b.Settings) : 0), ledger.Money);
            var offer = b.Offers.Count > 0 ? b.Offers[b.Offers.Count - 1] : null;
            Assert.IsNotNull(offer);
            Assert.IsTrue(offer.Renewal);
            Assert.AreEqual(s.Name, offer.Name);
            Assert.AreEqual(0, offer.SigningBonus, "no signing bonus on a renewal");
            b.RefreshOffers(s.ContractDays + 2, s.ContractDays + 9, Ctx(15f));
            Assert.IsTrue(b.Offers.Any(o => o.Renewal), "a renewal survives the weekly refresh until it expires");
        }

        // ---------------------------------------------------------------- AC3: warning, leave, recovery

        [Test]
        public void BelowMinimum_WarnsFor14Days_ThenLeaves()
        {
            var b = Book();
            var ledger = new Ledger(0);
            b.RefreshOffers(1, 8, Ctx(15f));
            b.TrySign(b.Offers[0].Id, 1, 15f, ledger, out _);
            var s = b.Active[0];
            int warned = 0, left = 0;
            b.Warned += _ => warned++;
            b.Left += _ => left++;
            b.AdvanceDay(2, ledger, Ctx(8f));
            Assert.AreEqual(1, warned);
            Assert.AreEqual(2 + 14, s.LeaveDay);
            for (int day = 3; day < 16; day++) { b.AdvanceDay(day, ledger, Ctx(8f)); Assert.AreEqual(1, b.Active.Count, $"still here on day {day}"); }
            b.AdvanceDay(16, ledger, Ctx(8f));
            Assert.AreEqual(0, b.Active.Count);
            Assert.AreEqual(1, left);
            Assert.AreEqual(1, warned, "one warning, not one per day");
        }

        [Test]
        public void Recovery_LiftsTheWarning()
        {
            var b = Book();
            var ledger = new Ledger(0);
            b.RefreshOffers(1, 8, Ctx(15f));
            b.TrySign(b.Offers[0].Id, 1, 15f, ledger, out _);
            var s = b.Active[0];
            bool recovered = false;
            b.Recovered += _ => recovered = true;
            b.AdvanceDay(2, ledger, Ctx(8f));
            Assert.IsTrue(s.Warned);
            b.AdvanceDay(3, ledger, Ctx(12f));
            Assert.IsFalse(s.Warned);
            Assert.IsTrue(recovered);
            for (int day = 4; day < 30; day++) b.AdvanceDay(day, ledger, Ctx(12f));
            Assert.AreEqual(1, b.Active.Count, "stays after recovering");
        }

        // ---------------------------------------------------------------- AC4: bonus target

        [Test]
        public void BonusTarget_PaysOnce_WhenMet()
        {
            for (uint seed = 1; seed < 30; seed++)
            {
                var b = Book(seed);
                var ledger = new Ledger(0);
                b.RefreshOffers(1, 8, Ctx(30f, 20, 30f));
                var o = b.Offers[0];
                if (o.TargetKind == SponsorTargetKind.None) continue;
                b.TrySign(o.Id, 1, 30f, ledger, out _);
                b.AdvanceDay(2, ledger, Ctx(30f, 20, 30f));
                Assert.IsFalse(o.TargetDone, $"seed {seed}: target is above today's numbers");
                int before = ledger.Money;
                var met = Ctx(100f, 500, 100f);
                b.AdvanceDay(3, ledger, met);
                Assert.IsTrue(o.TargetDone);
                Assert.AreEqual(before + o.Pay + o.TargetBonus(b.Settings), ledger.Money, "day pay + one-off bonus");
                before = ledger.Money;
                b.AdvanceDay(4, ledger, met);
                Assert.AreEqual(before + o.Pay, ledger.Money, "bonus paid only once");
                return;
            }
            Assert.Fail("no offer with a target in 30 seeds");
        }

        // ---------------------------------------------------------------- AC6: save

        [Test]
        public void Save_RoundTrip_KeepsContractsOffersAndWarnings()
        {
            var sim = new ClubSimulation(1000);
            sim.EnsureStarted(); // a real save always has a next refresh day (else loading refreshes the offers)
            var b = sim.Club.Sponsors;
            b.RefreshOffers(1, 8, Ctx(30f));
            Assert.IsTrue(b.TrySign(b.Offers[0].Id, 1, 30f, sim.Ledger, out string r), r);
            b.AdvanceDay(2, sim.Ledger, Ctx(5f)); // warned
            var json = SaveService.ToJson(sim.CreateSaveData());
            Assert.IsTrue(SaveService.TryFromJson(json, out var data, out string error), error);

            var copy = new ClubSimulation(0);
            copy.Restore(data);
            var c = copy.Club.Sponsors;
            Assert.AreEqual(1, c.Active.Count);
            Assert.AreEqual(b.Offers.Count, c.Offers.Count);
            Assert.AreEqual(b.Active[0].Name, c.Active[0].Name);
            Assert.AreEqual(b.Active[0].Pay, c.Active[0].Pay);
            Assert.AreEqual(b.Active[0].LeaveDay, c.Active[0].LeaveDay);
            Assert.AreEqual(b.Active[0].TargetKind, c.Active[0].TargetKind);
        }

        [Test]
        public void V7Save_MigratesWithoutSponsors()
        {
            var data = new ClubSimulation(500).CreateSaveData();
            data.version = 7;
            data.club.sponsors = null;
            data.club.sponsorOffers = null;
            var json = JsonUtility.ToJson(data);
            Assert.IsTrue(SaveService.TryFromJson(json, out var loaded, out string error), error);
            Assert.AreEqual(SaveData.CurrentVersion, loaded.version);
            var sim = new ClubSimulation(0);
            sim.Restore(loaded);
            Assert.AreEqual(0, sim.Club.Sponsors.Active.Count);
        }

        [Test]
        public void Finance_ListsSponsorsAsIncome()
        {
            CollectionAssert.Contains(FinanceHistory.IncomeCategories, FinanceCategory.Sponsors);
            Assert.AreEqual("Sponsors", FinanceHistory.Label(FinanceCategory.Sponsors));
        }

        // ---------------------------------------------------------------- AC5: balance

        TestData _data;
        [SetUp] public void SetUp() => _data = new TestData();
        [TearDown] public void TearDown() => _data.Dispose();

        /// <summary>
        /// Same L3 hall as the HAP-006 trade-off test, now signing every sponsor it can. Heavy overcrowding drops the
        /// reputation, so it ends with less sponsor money than staying near optimal, and not more money overall (AC5).
        /// </summary>
        [Test]
        public void Overcrowding_LosesSponsors()
        {
            int leanSponsors = Run(1.0f, out int lean, out float leanRep);
            int heavySponsors = Run(2.0f, out int heavy, out float heavyRep);
            TestContext.WriteLine($"lean  ×1.0: income/30d ${lean,6} (sponsors ${leanSponsors,5})  rep {leanRep:0.0}");
            TestContext.WriteLine($"heavy ×2.0: income/30d ${heavy,6} (sponsors ${heavySponsors,5})  rep {heavyRep:0.0}");
            Assert.Greater(leanSponsors, 0, "a well-run L3 hall earns sponsor money");
            Assert.Less(heavySponsors, leanSponsors, "overcrowding loses sponsors");
            Assert.LessOrEqual(heavy, lean * 1.05f, "overcrowding must not be the money strategy with sponsors either");
        }

        int Run(float limitFactor, out int income30, out float reputation)
        {
            var sim = new ClubSimulation(100000, _data.Find, new ClubSettings(), 9u);
            var hall = _data.Facility(3, 0, 3);
            sim.AddFacility(hall);
            sim.EnsureStarted();
            hall.Layout.TryPlace(_data.Bench, 2, 25, 0, out _, out _);
            hall.Layout.TryPlace(_data.Bench, 10, 25, 0, out _, out _);
            hall.SetAdmissionLimit(Mathf.RoundToInt(hall.OptimalMembers * limitFactor));
            income30 = 0;
            int sponsors30 = 0;
            for (int day = 1; day <= 120; day++)
            {
                hall.SetMemberFee(hall.FairMemberFee);
                hall.SetVisitPrice(hall.FairVisitPrice);
                foreach (var o in sim.Club.Sponsors.Offers.ToArray()) sim.TrySignSponsor(o.Id, out _);
                sim.AdvanceDay();
                if (day > 90)
                {
                    int s = sim.Ledger.Finance.LastDay.Get(FinanceCategory.Sponsors);
                    sponsors30 += s;
                    income30 += hall.LastDayIncome + s;
                }
            }
            reputation = sim.Club.Reputation;
            return sponsors30;
        }
    }
}
