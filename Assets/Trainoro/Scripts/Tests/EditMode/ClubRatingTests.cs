using NUnit.Framework;
using Trainoro.Simulation;

namespace Trainoro.Tests
{
    /// <summary>HAP-007: the club rating limits how many members a hall attracts, and says what to add.</summary>
    public class ClubRatingTests
    {
        TestData _data;

        [SetUp]
        public void SetUp()
        {
            _data = new TestData();
            _data.Hall.happiness.rating.enabled = true;
        }

        [TearDown]
        public void TearDown() => _data.Dispose();

        static ClubRatingSettings S => new ClubRatingSettings();

        static RatingInputs Full(bool rooms) => new RatingInputs
        {
            space = 1f, separators = 1f, comfort = 1f, condition = 1f, coaches = 1f, cleaners = 1f, lounge = 1f,
            hasRooms = rooms, changing = 1f, showers = 1f, cafe = 1f, reception = 1f,
        };

        [Test]
        public void EverythingInPlace_Rates100_AndDrawsTheAdmissionLimit()
        {
            Assert.AreEqual(1f, ClubRating.Evaluate(Full(true), S), 1e-5);
            Assert.AreEqual(1f, ClubRating.Evaluate(Full(false), S), 1e-5, "no rooms: room parts don't count");
            Assert.AreEqual(72, ClubRating.MemberLimit(72, 1f, S));
            Assert.AreEqual(0, ClubRating.Hints(Full(true), S).Count);
        }

        [Test]
        public void MissingCoachesAndCafe_LowerTheRating_AndTheMembers()
        {
            var i = Full(true);
            i.coaches = 0f; i.cafe = 0f;
            float r = ClubRating.Evaluate(i, S);
            Assert.AreEqual(0.8f, r, 1e-4, "coaches 15 + café 5 of 100 points");
            Assert.AreEqual((int)System.Math.Round(72 * (0.2f + 0.8f * 0.8f)), ClubRating.MemberLimit(72, r, S));
            var hints = ClubRating.Hints(i, S);
            Assert.AreEqual(RatingPart.Coaches, hints[0].part, "the biggest gain first");
            Assert.AreEqual(15f, hints[0].points, 1e-3);
            Assert.AreEqual(RatingPart.Cafe, hints[1].part);
        }

        [Test]
        public void BareClub_StillDrawsTheBaseShare()
        {
            var i = new RatingInputs();
            Assert.AreEqual(0f, ClubRating.Evaluate(i, S), 1e-5);
            Assert.AreEqual(14, ClubRating.MemberLimit(72, 0f, S), "20 % of 72");
            Assert.AreEqual(1, ClubRating.MemberLimit(2, 0f, S), "at least one");
        }

        [Test]
        public void Disabled_FillsToTheLimit_NoExcessLeaves()
        {
            var s = S; s.enabled = false;
            Assert.AreEqual(72, ClubRating.MemberLimit(72, 0f, s));
            Assert.AreEqual(0, ClubRating.ExcessLeaves(72, 20, s));
        }

        [Test]
        public void MembersAboveTheRating_DriftAway()
        {
            Assert.AreEqual(0, ClubRating.ExcessLeaves(40, 50, S));
            Assert.AreEqual(1, ClubRating.ExcessLeaves(51, 50, S), "at least one a day");
            Assert.AreEqual(3, ClubRating.ExcessLeaves(72, 50, S), "10 % of 22, rounded up");
        }

        [Test]
        public void BareTestHall_KeepsFewerMembers_AndSaysWhatToAdd()
        {
            var sim = new ClubSimulation(10000, _data.Find, new ClubSettings(), 5u);
            var hall = _data.Facility(1, 10, 1);
            sim.AddFacility(hall);
            sim.EnsureStarted();
            Assert.Less(hall.Rating, 1f, "no coach, no cleaners, no separators");
            int rated = hall.RatedMemberLimit;
            Assert.Less(rated, hall.AdmissionLimit);
            for (int d = 0; d < 40; d++) sim.AdvanceDay();
            Assert.LessOrEqual(hall.Members, hall.RatedMemberLimit, "members drift down to what the club draws");
            Assert.Greater(hall.RatingHints().Count, 0);
            if (hall.Members >= hall.RatedMemberLimit) StringAssert.Contains("Rating limits members", hall.JoinHint());
        }
    }
}
