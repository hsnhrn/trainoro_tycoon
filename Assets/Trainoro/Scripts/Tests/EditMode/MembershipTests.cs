using System.Collections.Generic;
using NUnit.Framework;
using Trainoro.Simulation;

namespace Trainoro.Tests
{
    /// <summary>SYS-001: membership types (casual / regular / competitive), their fees, happiness, joins, leaves and upgrades.</summary>
    public class MembershipTests
    {
        TestData _data;

        [SetUp]
        public void SetUp() => _data = new TestData();

        [TearDown]
        public void TearDown() => _data.Dispose();

        static MembershipSettings M => new MembershipSettings();

        ClubSimulation NewClub(out FacilityState hall, int members = 10, int money = 10000)
        {
            var sim = new ClubSimulation(money, _data.Find, new ClubSettings(), 5u);
            hall = _data.Facility(1, members, 1);
            sim.AddFacility(hall);
            sim.EnsureStarted();
            return sim;
        }

        [Test]
        public void Fees_FollowTheFixedRatios()
        {
            Assert.AreEqual(7, Membership.Fee(10, MembershipType.Casual, M));
            Assert.AreEqual(10, Membership.Fee(10, MembershipType.Regular, M));
            Assert.AreEqual(15, Membership.Fee(10, MembershipType.Competitive, M));
            Assert.AreEqual(0, Membership.Fee(0, MembershipType.Competitive, M));
        }

        [Test]
        public void NewHall_IsAllRegular_AndIncomeIsUnchanged()
        {
            NewClub(out var hall, 10);
            Assert.AreEqual(10, hall.MembersOf(MembershipType.Regular));
            Assert.AreEqual(0, hall.MembersOf(MembershipType.Casual) + hall.MembersOf(MembershipType.Competitive));
            Assert.AreEqual(10 * hall.MemberFee, hall.MemberIncomePerDay);
            Assert.AreEqual(hall.MemberHappiness, hall.AverageMemberHappiness, 1e-4);
        }

        [Test]
        public void Income_SumsEachTypesFee()
        {
            NewClub(out var hall, 10);
            hall.SetMixForTest(4, 3, 3);
            int fee = hall.MemberFee;
            int expected = 4 * Membership.Fee(fee, MembershipType.Casual, M) + 3 * fee + 3 * Membership.Fee(fee, MembershipType.Competitive, M);
            Assert.AreEqual(expected, hall.MemberIncomePerDay);
            Assert.AreEqual(10, hall.Members);
        }

        [Test]
        public void Competitive_WithoutCoach_IsUnhappierThanRegular_Casual_ShrugsOffWornTables()
        {
            var s = new HappinessSettings();
            var b = new HappinessBreakdown { memberTarget = 70f, memberValue = s.fairPriceScore, coaching = 0f, conditionPenalty = 10f };
            float regular = Membership.Target(b, MembershipType.Regular, s, M);
            Assert.AreEqual(70f, regular, 1e-4);
            Assert.Less(Membership.Target(b, MembershipType.Competitive, s, M), regular - M.competitiveNoCoach + 0.01f);
            Assert.Greater(Membership.Target(b, MembershipType.Casual, s, M), regular, "casual players mind worn tables less");
            b.coaching = 5f; b.conditionPenalty = 0f;
            Assert.Greater(Membership.Target(b, MembershipType.Competitive, s, M), Membership.Target(b, MembershipType.Casual, s, M),
                           "coaching counts for more with competitive members");
        }

        [Test]
        public void Casual_IsMorePriceSensitive()
        {
            var s = new HappinessSettings();
            var b = new HappinessBreakdown { memberTarget = 50f, memberValue = s.fairPriceScore - 40f, coaching = 2f };
            Assert.Less(Membership.Target(b, MembershipType.Casual, s, M), Membership.Target(b, MembershipType.Regular, s, M));
            Assert.Greater(Membership.Target(b, MembershipType.Competitive, s, M) + M.competitiveNoCoach,
                           Membership.Target(b, MembershipType.Regular, s, M));
            var w = Membership.Wish(b, MembershipType.Casual, s);
            Assert.AreEqual(HappinessCause.Price, w.cause);
            Assert.AreEqual(2, w.mood);
        }

        [Test]
        public void Wishes_PerType()
        {
            var s = new HappinessSettings();
            var b = new HappinessBreakdown { memberTarget = 70f, memberValue = s.fairPriceScore, coaching = 0f, hasRooms = true, hasCafe = false };
            Assert.IsTrue(Membership.Wish(b, MembershipType.Competitive, s).needsCoach);
            Assert.IsTrue(Membership.Wish(b, MembershipType.Casual, s).needsCafe);
            Assert.IsFalse(Membership.Wish(b, MembershipType.Regular, s).IsSet, "regulars share the hall's reasons");
            b.coaching = 4f; b.courtTimePenalty = 5f;
            Assert.AreEqual(HappinessCause.CourtTime, Membership.Wish(b, MembershipType.Competitive, s).cause);
        }

        [Test]
        public void Split_KeepsTheTotal_AndRespectsCaps()
        {
            var r = new int[3];
            Membership.Split(10, new[] { 0.45f, 0.40f, 0.15f }, null, r);
            Assert.AreEqual(10, r[0] + r[1] + r[2]);
            CollectionAssert.AreEqual(new[] { 5, 4, 1 }, r);
            Membership.Split(5, new[] { 1f, 1f, 1f }, new[] { 0, 1, 10 }, r);
            CollectionAssert.AreEqual(new[] { 0, 1, 4 }, r);
            Membership.Split(3, new[] { 0f, 0f, 0f }, new[] { 1, 1, 1 }, r);
            CollectionAssert.AreEqual(new[] { 1, 1, 1 }, r);
        }

        [Test]
        public void SellingTables_TrimsEveryType()
        {
            NewClub(out var hall, 10);
            hall.SetMixForTest(4, 4, 2);
            typeof(FacilityState).GetProperty("Members").SetValue(hall, 5);
            Assert.AreEqual(5, hall.Members);
            Assert.AreEqual(2, hall.MembersOf(MembershipType.Casual));
            Assert.AreEqual(2, hall.MembersOf(MembershipType.Regular));
            Assert.AreEqual(1, hall.MembersOf(MembershipType.Competitive));
        }

        [Test]
        public void UnhappyType_LeavesFirst()
        {
            var sim = NewClub(out var hall, 10);
            hall.Definition.memberJoinRate = 0f; // no joins: watch the leaves alone
            hall.SetMixForTest(0, 5, 5);
            hall.SetTypeHappinessForTest(MembershipType.Regular, 90f);
            hall.SetTypeHappinessForTest(MembershipType.Competitive, 5f);
            sim.AdvanceDay();
            Assert.GreaterOrEqual(hall.MembersOf(MembershipType.Regular), 5, "happy regulars stay");
            Assert.Less(hall.MembersOf(MembershipType.Competitive), 5, "miserable competitive members leave");
        }

        [Test]
        public void HappyCasuals_BecomeRegulars_HappyRegularsTurnCompetitive_OnlyWithACoach()
        {
            var sim = NewClub(out var hall, 100);
            hall.Definition.memberJoinRate = 0f; // no joins: watch the upgrades alone
            hall.SetMixForTest(50, 50, 0);
            for (int d = 0; d < 5; d++)
            {
                hall.SetTypeHappinessForTest(MembershipType.Casual, 95f);
                hall.SetTypeHappinessForTest(MembershipType.Regular, 95f);
                sim.AdvanceDay();
            }
            Assert.Less(hall.MembersOf(MembershipType.Casual), 50, "happy casual players sign up as regulars");
            if (hall.EvaluateHappiness().coaching <= 0f)
                Assert.AreEqual(0, hall.MembersOf(MembershipType.Competitive), "no club coach: no one turns competitive");
        }

        [Test]
        public void SaveRoundTrip_KeepsTheMix_OldSavesAreAllRegular()
        {
            NewClub(out var hall, 10);
            hall.SetMixForTest(3, 5, 2);
            hall.SetTypeHappinessForTest(MembershipType.Casual, 61f);
            hall.SetTypeHappinessForTest(MembershipType.Competitive, 42f);
            var data = hall.ToSaveData();
            NewClub(out var copy, 0);
            copy.Restore(data, _data.Find, new List<string>());
            Assert.AreEqual(3, copy.MembersOf(MembershipType.Casual));
            Assert.AreEqual(5, copy.MembersOf(MembershipType.Regular));
            Assert.AreEqual(2, copy.MembersOf(MembershipType.Competitive));
            Assert.AreEqual(61f, copy.HappinessOf(MembershipType.Casual), 1e-4);
            Assert.AreEqual(42f, copy.HappinessOf(MembershipType.Competitive), 1e-4);

            data.casualMembers = data.competitiveMembers = -1;
            data.casualHappiness = data.competitiveHappiness = -1f;
            NewClub(out var old, 0);
            old.Restore(data, _data.Find, new List<string>());
            Assert.AreEqual(old.Members, old.MembersOf(MembershipType.Regular));
            Assert.AreEqual(old.MemberHappiness, old.HappinessOf(MembershipType.Casual), 1e-4);
        }

        [Test]
        public void PickMembership_FollowsTheMix()
        {
            NewClub(out var hall, 10);
            hall.SetMixForTest(2, 6, 2);
            Assert.AreEqual(MembershipType.Casual, hall.PickMembership(0.1f));
            Assert.AreEqual(MembershipType.Regular, hall.PickMembership(0.5f));
            Assert.AreEqual(MembershipType.Competitive, hall.PickMembership(0.95f));
            Assert.AreEqual(MembershipType.Competitive, hall.PickMembership(1f));
        }
    }
}
