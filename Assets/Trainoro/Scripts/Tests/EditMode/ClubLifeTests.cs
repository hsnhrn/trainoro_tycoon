using NUnit.Framework;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>M3b people in the hall: pure rules of <see cref="ClubLifeModel"/>.</summary>
    public class ClubLifeTests
    {
        [Test]
        public void DesiredPairs_FollowFill_AndHappiness_AndCanExceedTables()
        {
            Assert.AreEqual(0, ClubLifeModel.DesiredPairs(0, 10, 10, 0, 80f));      // no tables
            Assert.AreEqual(0, ClubLifeModel.DesiredPairs(4, 0, 40, 0, 80f));       // nobody in the club
            int full = ClubLifeModel.DesiredPairs(4, 40, 40, 0, 100f);              // 4 × 1.25 × 1 × 1.1 = 5.5 → 6
            Assert.AreEqual(6, full);
            Assert.Greater(full, 4, "a full, happy club has people waiting");
            int unhappy = ClubLifeModel.DesiredPairs(4, 40, 40, 0, 0f);             // × 0.5 → 2.5 → 2
            Assert.Less(unhappy, full);
            Assert.AreEqual(1, ClubLifeModel.DesiredPairs(4, 1, 40, 0, 50f));       // at least one pair when anyone is a member
            Assert.AreEqual(ClubLifeModel.MaxPeople / 2, ClubLifeModel.DesiredPairs(40, 400, 400, 0, 100f)); // pool cap
        }

        [Test]
        public void VisitorShare_IsVisitorsOverEveryone()
        {
            Assert.AreEqual(0f, ClubLifeModel.VisitorShare(0, 0));
            Assert.AreEqual(0.25f, ClubLifeModel.VisitorShare(30, 10), 1e-5);
        }

        [Test]
        public void Mood_UnhappyWhenCrampedOrClubUnhappy_HappyWhenRoomyAndContent()
        {
            Assert.AreEqual(Mood.Happy, ClubLifeModel.MoodFor(80f, SpaceTier.Optimal));
            Assert.AreEqual(Mood.Happy, ClubLifeModel.MoodFor(80f, SpaceTier.None));     // waiting on a bench
            Assert.AreEqual(Mood.Neutral, ClubLifeModel.MoodFor(80f, SpaceTier.Medium));
            Assert.AreEqual(Mood.Neutral, ClubLifeModel.MoodFor(60f, SpaceTier.Optimal));
            Assert.AreEqual(Mood.Unhappy, ClubLifeModel.MoodFor(90f, SpaceTier.Small));
            Assert.AreEqual(Mood.Unhappy, ClubLifeModel.MoodFor(40f, SpaceTier.Optimal));
        }

        [Test]
        public void PlaySpots_AreBeyondBothTableEnds_AlongTheLongAxis()
        {
            // Full table 6×4 cells at (4,2): centre (3.5 m, 2 m), half length 1.5 m + 0.55 m gap.
            ClubLifeModel.PlaySpots(new GridRect(4, 2, 6, 4), out var a, out var b);
            Assert.AreEqual(1.45f, a.x, 1e-4); Assert.AreEqual(2f, a.y, 1e-4);
            Assert.AreEqual(5.55f, b.x, 1e-4); Assert.AreEqual(2f, b.y, 1e-4);

            // Rotated (4×6 at (4,2)): centre (3 m, 2.5 m), spots along y at 2.5 ∓ 2.05.
            ClubLifeModel.PlaySpots(new GridRect(4, 2, 4, 6), out a, out b);
            Assert.AreEqual(3f, a.x, 1e-4); Assert.AreEqual(0.45f, a.y, 1e-4);
            Assert.AreEqual(3f, b.x, 1e-4); Assert.AreEqual(4.55f, b.y, 1e-4);
        }

        [Test]
        public void PlaySpots_StayInsideTheSmallPlayZone()
        {
            var table = new GridRect(10, 10, 6, 4);  // small zone 10×6 at (8,9): x 4..9 m
            ClubLifeModel.PlaySpots(table, out var a, out var b);
            Assert.GreaterOrEqual(a.x, 8 * HallLayout.CellSize);
            Assert.LessOrEqual(b.x, 18 * HallLayout.CellSize);
        }

        [Test]
        public void BenchSeats_ThreeAlongATwoAndAHalfMetreBench()
        {
            var seats = ClubLifeModel.BenchSeats(new GridRect(0, 0, 5, 1), out var facing);
            Assert.AreEqual(3, seats.Count);                 // (2.5 − 0.3) / 0.7 = 3.1 → 3
            Assert.AreEqual(1.25f, seats[1].x, 1e-4);        // middle seat at the centre
            Assert.AreEqual(0.7f, seats[2].x - seats[1].x, 1e-4);
            Assert.AreEqual(Vector2.down, facing);
        }
    }
}
