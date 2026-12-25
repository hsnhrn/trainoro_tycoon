using NUnit.Framework;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>HAP-004 (KI-020): overpricing must not pay, even in a perfect hall; a mild premium may.</summary>
    public class PricingTests
    {
        TestData _data;
        static readonly HappinessSettings S = new HappinessSettings();

        [SetUp] public void SetUp() => _data = new TestData();
        [TearDown] public void TearDown() => _data.Dispose();

        [Test]
        public void PriceChurn_StartsAboveTheTolerance()
        {
            Assert.AreEqual(0f, Happiness.PriceChurnShare(10, 10, S));
            Assert.AreEqual(0f, Happiness.PriceChurnShare(12, 10, S), "20 % premium: tolerated");
            Assert.AreEqual(0.3f * S.priceChurnRate, Happiness.PriceChurnShare(15, 10, S), 1e-4);
            Assert.AreEqual(5, Happiness.VisitorCap(1, S), "an emptied hall draws no drop-in crowd");
            Assert.AreEqual(1f, Happiness.PriceJoinFactor(8, 10, S));
            Assert.AreEqual(Mathf.Pow(10f / 15f, S.joinPriceExponent), Happiness.PriceJoinFactor(15, 10, S), 1e-4);
        }

        /// <summary>ECO-002: the user's club still charged $10 when $34 was fair.</summary>
        [Test]
        public void Prices_FollowTheFairPrice_UntilTheManagerSetsOne()
        {
            var sim = new ClubSimulation(100000, _data.Find, new ClubSettings(), 5u);
            var hall = _data.Facility(5, 0, 0);
            sim.AddFacility(hall); sim.EnsureStarted();
            Assert.IsTrue(hall.AutoPrices, "on in a new club");
            hall.SetMemberFee(3);
            Assert.IsFalse(hall.AutoPrices, "the manager's own price");
            sim.AdvanceDay();
            Assert.AreEqual(3, hall.MemberFee, "and it stays");
            var saved = hall.ToSaveData();
            Assert.IsTrue(saved.manualPrices, "also in the save");
            hall.SetAutoPrices(true);
            Assert.AreEqual(hall.FairMemberFee, hall.MemberFee, "back at once");
            Assert.AreEqual(hall.FairVisitPrice, hall.VisitPrice);
            Assert.IsFalse(new FacilitySaveData().manualPrices, "older saves follow the fair price");
        }

        /// <summary>A perfect hall (enclosed court, comfort, top level), 150 days at a fixed price multiple of fair.</summary>
        int Run(float priceFactor, out int members, out float happiness)
        {
            var sim = new ClubSimulation(1000000, _data.Find, new ClubSettings(), 5u); // one table can't pay for a level 5 hall
            var hall = _data.Facility(5, 0, 0);
            foreach (var p in CourtKitLayout.Expand(10, 8, 0))
                Assert.IsTrue(hall.Layout.TryPlace(_data.Find(p.equipmentId), p.x, p.y, p.rotation, out _, out var e), e.ToString());
            hall.Layout.TryPlace(_data.Bench, 2, 25, 0, out _, out _);
            sim.AddFacility(hall);
            sim.EnsureStarted();
            hall.SetMaintenanceStaff(2); // MAINT-001: a sensible club keeps its tables in repair
            int income = 0;
            for (int d = 1; d <= 150; d++)
            {
                hall.SetMemberFee(Mathf.RoundToInt(hall.FairMemberFee * priceFactor));
                hall.SetVisitPrice(hall.FairVisitPrice);
                sim.AdvanceDay();
                if (d > 120) income += hall.LastDayIncome;
            }
            members = hall.Members;
            happiness = hall.MemberHappiness;
            return income;
        }

        [Test]
        public void Overpricing_DoesNotPay_AMildPremiumMay()
        {
            int fair = Run(1.0f, out int mFair, out float hFair);
            int premium = Run(1.2f, out int mPrem, out float hPrem);
            int greedy = Run(1.5f, out int mGreedy, out float hGreedy);
            int double_ = Run(2.0f, out int mDouble, out float hDouble);
            TestContext.WriteLine($"1.0×: income/30d ${fair,6}  members {mFair}  happiness {hFair:0}");
            TestContext.WriteLine($"1.2×: income/30d ${premium,6}  members {mPrem}  happiness {hPrem:0}");
            TestContext.WriteLine($"1.5×: income/30d ${greedy,6}  members {mGreedy}  happiness {hGreedy:0}");
            TestContext.WriteLine($"2.0×: income/30d ${double_,6}  members {mDouble}  happiness {hDouble:0}");
            Assert.LessOrEqual(greedy, fair * 1.02f, "1.5× fair must not out-earn the fair fee (was +50 %, KI-020)");
            Assert.Less(double_, fair, "2× loses money");
            Assert.GreaterOrEqual(premium, fair * 0.98f, "a 20 % premium in a perfect hall is still a fair choice");
            Assert.Less(mGreedy, mFair, "overpricing costs members even in a perfect hall");
        }
    }
}
