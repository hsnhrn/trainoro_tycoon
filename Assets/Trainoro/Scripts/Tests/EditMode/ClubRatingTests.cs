using System.Linq;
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
            if (hall.Members >= hall.RatedMemberLimit) StringAssert.Contains("the club rating only draws", hall.JoinHint());
        }

        // ------------------------------------------------ PACE-001: advice that fits the size

        [Test]
        public void SmallClub_IsToldToPlaceATable_BeforePaidStaff()
        {
            var sim = new ClubSimulation(10000, _data.Find, new ClubSettings(), 5u);
            var hall = _data.Facility(1, 10, 1);
            sim.AddFacility(hall);
            sim.EnsureStarted();
            Assert.IsTrue(hall.RoomForTable);
            Assert.IsFalse(hall.CoachPays, "one table: a coach costs more than the members they bring");
            StringAssert.Contains("The hall is full. Place another table", hall.JoinHint());
            StringAssert.Contains("Next: Place another table", hall.RatingAdvice());
            var hints = hall.RatingHints();
            int firstPaid = hints.FindIndex(h => h.part == RatingPart.Coaches || h.part == RatingPart.Cleaners || h.part == RatingPart.Reception);
            int lastOnce = hints.FindLastIndex(h => h.part != RatingPart.Coaches && h.part != RatingPart.Cleaners && h.part != RatingPart.Reception);
            Assert.Greater(firstPaid, lastOnce, string.Join(" | ", hints.Select(h => h.text)));
        }

        [Test]
        public void FullHall_NeverSaysAnotherTable()
        {
            var sim = new ClubSimulation(100000, _data.Find, new ClubSettings(), 5u);
            var hall = _data.Facility(1, 10, 1);
            sim.AddFacility(hall);
            sim.EnsureStarted();
            for (int y = 0; y < hall.Layout.Depth; y++) for (int x = 0; x < hall.Layout.Width; x++) hall.TryBuy(_data.Table, x, y, 0, sim.Ledger, out _, out _);
            Assert.Greater(hall.Tables, 3);
            Assert.IsFalse(hall.RoomForTable);
            StringAssert.DoesNotContain("another table", hall.JoinHint() ?? "");
            Assert.IsTrue(hall.CoachPays, "enough members to pay a coach now");
        }

        // ------------------------------------------------ HAP-008: more coaches, or better ones?

        /// <summary>A small hall with these club coaches (stars) and this reputation.</summary>
        ClubSimulation WithCoaches(float reputation, out FacilityState hall, params int[] stars)
        {
            var sim = new ClubSimulation(100000, _data.Find, new ClubSettings(), 5u);
            var h = _data.Facility(1, 10, 1);
            sim.AddFacility(h);
            sim.EnsureStarted();
            var save = UnityEngine.JsonUtility.FromJson<SaveData>(UnityEngine.JsonUtility.ToJson(sim.CreateSaveData()));
            save.club.reputation = reputation;
            save.club.coaches.Clear();
            for (int i = 0; i < stars.Length; i++)
                save.club.coaches.Add(new CoachSaveData { id = 900 + i, name = "Coach " + i, role = 0, stars = stars[i], wage = 28, contractEndDay = 400, homeHallId = h.Id });
            sim.Restore(save);
            hall = sim.MainFacility;
            return sim;
        }

        static string CoachText(FacilityState hall, out int place)
        {
            var hints = hall.RatingHints();
            place = hints.FindIndex(h => h.part == RatingPart.Coaches);
            return place < 0 ? null : hints[place].text;
        }

        static Coach Candidate(ClubSimulation sim)
        {
            foreach (var c in sim.Club.CoachCandidates) if (c.Role == CoachRole.Club) return c;
            return null;
        }

        [Test]
        public void NoCoach_SaysHire()
        {
            var sim = WithCoaches(0f, out var hall);
            StringAssert.StartsWith("Hire club coaches", CoachText(hall, out _));
            Assert.IsFalse(sim.Club.AddsNothing(Candidate(sim), hall));
        }

        [Test]
        public void EnoughCoaches_NoBetterOnTheMarket_IsNeverTheNextStep()
        {
            var sim = WithCoaches(0f, out var hall, 1, 1);
            Assert.LessOrEqual(hall.AdmissionLimit, sim.Club.Settings.clubCoach.capacity, "one coach covers this hall");
            StringAssert.Contains("more reputation", CoachText(hall, out int place));
            Assert.Greater(place, 0);
            Assert.AreEqual(hall.RatingHints().Count - 1, place, "last: nothing the player can do today");
            Assert.IsFalse(sim.Club.IsSpare(sim.Club.Coaches[0], hall), "the first is needed");
            Assert.IsTrue(sim.Club.IsSpare(sim.Club.Coaches[1], hall), "the second changes nothing");
            Assert.IsTrue(sim.Club.AddsNothing(Candidate(sim), hall), "a third one-star coach neither");
        }

        [Test]
        public void BetterCoachOnTheMarket_SaysReplace()
        {
            var sim = WithCoaches(60f, out var hall, 1);
            Offer(sim, ref hall, 1, 2, 5);
            Assert.Greater(sim.Club.MaxCandidateStars, 2);
            StringAssert.Contains("replace one with a 2-star club coach", CoachText(hall, out _), "the one on offer, not the best the reputation allows");
        }

        /// <summary>KI-216: the game asked for a 2-star coach while only 1-star club coaches (and better performance coaches) were on offer.</summary>
        [Test]
        public void NoBetterClubCoachOnOffer_SaysWait_AndIsNotTheNextStep()
        {
            var sim = WithCoaches(38f, out var hall, 1);
            Offer(sim, ref hall, 1, 1, 2);
            Assert.AreEqual(2, sim.Club.MaxCandidateStars);
            StringAssert.Contains("No better club coach is on offer now", CoachText(hall, out int place));
            Assert.AreEqual(hall.RatingHints().Count - 1, place, "nothing the player can do today");
        }

        /// <summary>In every week the advice names a coach who is really on the list.</summary>
        [Test]
        public void TheAdvice_AlwaysFitsTheCoachesOnOffer()
        {
            var sim = WithCoaches(60f, out var hall, 1);
            int replace = 0, wait = 0;
            for (int d = 0; d < 200; d++)
            {
                sim.AdvanceDay();
                string text = CoachText(hall, out _);
                if (text == null || !text.StartsWith("You have enough club coaches, but")) continue;
                int best = 0, own = 5;
                foreach (var c in sim.Club.CoachCandidates) if (c.Role == CoachRole.Club) best = System.Math.Max(best, c.Stars);
                foreach (var c in sim.Club.Coaches) if (c.Role == CoachRole.Club) own = System.Math.Min(own, c.Stars);
                if (text.Contains("No better")) { wait++; Assert.LessOrEqual(best, own, $"day {sim.Day}"); }
                else { replace++; Assert.Greater(best, own); StringAssert.Contains($"with a {best}-star club coach", text, $"day {sim.Day}"); }
            }
            TestContext.WriteLine($"{replace} days replace, {wait} days wait");
            Assert.Greater(replace, 0);
        }

        /// <summary>Two club coaches and a performance coach with these stars are the ones on offer.</summary>
        static void Offer(ClubSimulation sim, ref FacilityState hall, int a, int b, int performance)
        {
            var save = UnityEngine.JsonUtility.FromJson<SaveData>(UnityEngine.JsonUtility.ToJson(sim.CreateSaveData()));
            save.club.coachCandidates.Clear();
            var stars = new[] { a, b, performance };
            for (int i = 0; i < 3; i++) save.club.coachCandidates.Add(new CoachSaveData { id = 950 + i, name = "Offer " + i, role = i == 2 ? 1 : 0, stars = stars[i], wage = 30 });
            sim.Restore(save);
            hall = sim.MainFacility;
        }

        [Test]
        public void TooFewCoachesForTheHall_SaysOneMore()
        {
            var sim = WithCoaches(0f, out var hall, 1);
            sim.Club.Settings.clubCoach.capacity = 2;
            sim.AdvanceDay();
            StringAssert.Contains($"look after 2 of {hall.AdmissionLimit} members: hire one more", CoachText(hall, out _));
            Assert.IsFalse(sim.Club.AddsNothing(Candidate(sim), hall));
        }
    }
}
