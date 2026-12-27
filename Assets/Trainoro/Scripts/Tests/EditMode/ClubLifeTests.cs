using NUnit.Framework;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>M3b people in the hall: pure rules of <see cref="ClubLifeModel"/>.</summary>
    public class ClubLifeTests
    {
        [Test]
        public void GlideShare_StartsWhereTheFigureWas_AndEndsAtTheSeat() // KI-178
        {
            foreach (float total in new[] { 0.35f, 1.2f })
            {
                Assert.AreEqual(1f, Person.GlideShare(total, total), 1e-4f, "starts where it was seen");
                Assert.AreEqual(0f, Person.GlideShare(0f, total), 1e-4f, "ends in place");
                float last = 1f;
                for (float left = total; left > 0f; left -= 1f / 60f)
                {
                    float k = Person.GlideShare(left, total);
                    Assert.LessOrEqual(k, last + 1e-4f, "never back"); Assert.Less(last - k, 0.1f, "no jump");
                    last = k;
                }
            }
            Assert.AreEqual(0f, Person.GlideShare(0.3f, 0f), "nothing to glide");
            Assert.AreEqual(0.5f, Person.GlideShare(0.6f, 1.2f), 1e-4f, "a walk over keeps one speed");
        }

        [Test]
        public void PlaceBlock_LeavesABlockerThatIsAlreadyThere_Alone() // KI-176
        {
            var go = new UnityEngine.GameObject("block");
            try
            {
                var o = go.AddComponent<UnityEngine.AI.NavMeshObstacle>();
                var at = new UnityEngine.Vector3(3f, 0.5f, 2f); var turn = UnityEngine.Quaternion.Euler(0f, 90f, 0f); var size = new UnityEngine.Vector3(1.2f, 1f, 3f);
                Assert.IsTrue(ClubLifeDirector.PlaceBlock(o, at, turn, size), "first time");
                Assert.IsFalse(ClubLifeDirector.PlaceBlock(o, at + new UnityEngine.Vector3(0.005f, 0f, 0f), turn, size), "same place");
                Assert.IsTrue(ClubLifeDirector.PlaceBlock(o, at + UnityEngine.Vector3.right * 0.5f, turn, size), "table moved");
                Assert.IsTrue(ClubLifeDirector.PlaceBlock(o, at + UnityEngine.Vector3.right * 0.5f, UnityEngine.Quaternion.identity, size), "table turned");
                Assert.IsTrue(ClubLifeDirector.PlaceBlock(o, at + UnityEngine.Vector3.right * 0.5f, UnityEngine.Quaternion.identity, size * 1.1f), "more room");
                o.enabled = false;
                Assert.IsTrue(ClubLifeDirector.PlaceBlock(o, at + UnityEngine.Vector3.right * 0.5f, UnityEngine.Quaternion.identity, size * 1.1f), "was switched off");
                Assert.IsTrue(o.enabled);
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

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
            // Overbooked (HAP-006): up to 2× the pairs, the extra ones wait.
            Assert.AreEqual(11, ClubLifeModel.DesiredPairs(4, 80, 40, 0, 100f)); // 4 × 1.25 × 2 × 1.1 = 11
            Assert.AreEqual(11, ClubLifeModel.DesiredPairs(4, 200, 40, 0, 100f), "capped at 2× fill");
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
        public void BlockedBehind_BackToBackPlayersShareTheGap_AndKeepAWalkingStrip()
        {
            // KI-157, the home hall's two tables: spots 1.4 m apart, half a metre across.
            const float full = 0.5f, grow = 0.25f, half = 1.1f;
            Vector2 a = new Vector2(2.45f, -3.5f), b = new Vector2(1.05f, -4f);
            float behindA = ClubLifeModel.BlockedBehind(a, Vector2.left, b, Vector2.right, full, grow, half);
            float behindB = ClubLifeModel.BlockedBehind(b, Vector2.right, a, Vector2.left, full, grow, half);
            Assert.AreEqual(behindA, behindB, 1e-4);
            Assert.AreEqual(ClubLifeModel.WalkStrip, 1.4f - behindA - behindB - 2f * grow, 1e-4);

            // The closest two small play zones allow: 0.9 m.
            float near = ClubLifeModel.BlockedBehind(Vector2.zero, Vector2.left, new Vector2(-0.9f, 0f), Vector2.right, full, grow, half);
            Assert.AreEqual(ClubLifeModel.WalkStrip, 0.9f - 2f * (near + grow), 1e-4);

            // No change with room behind, beside each other, or facing the same way.
            Assert.AreEqual(full, ClubLifeModel.BlockedBehind(a, Vector2.left, new Vector2(0f, -4f), Vector2.right, full, grow, half), 1e-4);
            Assert.AreEqual(full, ClubLifeModel.BlockedBehind(a, Vector2.left, new Vector2(1.05f, -6f), Vector2.right, full, grow, half), 1e-4);
            Assert.AreEqual(full, ClubLifeModel.BlockedBehind(a, Vector2.left, b, Vector2.left, full, grow, half), 1e-4);
        }

        [Test]
        public void BlockedBeforeWall_LeavesAStripUpToTheWall()
        {
            Assert.AreEqual(0.5f, ClubLifeModel.BlockedBeforeWall(1.45f, 0.5f, 0.25f), 1e-4);  // best play zone: as before
            Assert.AreEqual(0.05f, ClubLifeModel.BlockedBeforeWall(0.95f, 0.5f, 0.25f), 1e-4); // medium
            Assert.AreEqual(ClubLifeModel.LeastBehind, ClubLifeModel.BlockedBeforeWall(0.45f, 0.5f, 0.25f), 1e-4); // small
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

        [TestCase(0, 0f, -1f)]
        [TestCase(1, -1f, 0f)]
        [TestCase(2, 0f, 1f)]
        [TestCase(3, 1f, 0f)]
        public void BenchSeats_FacingFollowsTheItemRotation(int rotation, float fx, float fy)
        {
            var rect = rotation % 2 == 0 ? new GridRect(0, 0, 5, 1) : new GridRect(0, 0, 1, 5);
            ClubLifeModel.BenchSeats(rect, rotation, 0f, 0f, 0f, out var facing);
            Assert.AreEqual(fx, facing.x, 1e-4);
            Assert.AreEqual(fy, facing.y, 1e-4);
        }

        [Test]
        public void SofaSeats_SitForward_AndStayOnTheCushions()
        {
            // Lounge 3.5 × 1 m (7 × 2 cells): 0.3 m forward, 2.6 m of cushions centred 0.15 m off the footprint centre.
            var rect = new GridRect(0, 0, 7, 2);
            var seats = ClubLifeModel.BenchSeats(rect, 0, 0.3f, 0.15f, 2.6f, out var facing);
            Assert.AreEqual(3, seats.Count);                         // (2.6 − 0.3) / 0.7 = 3.3 → 3
            foreach (var s in seats) Assert.AreEqual(0.5f - 0.3f, s.y, 1e-4); // centre line 0.5 m, front is −y
            Assert.AreEqual(1.75f + 0.15f, seats[1].x, 1e-4);          // middle seat at the cushions' centre
            Assert.Greater(seats[0].x, 1.75f - 1.3f);                  // none past the cushions (TV end)
            Assert.Less(seats[2].x, 1.75f + 0.15f + 1.3f);

            // Turned 180°: seats mirror to the other side of the centre line and face the other way.
            var turned = ClubLifeModel.BenchSeats(rect, 2, 0.3f, 0.15f, 2.6f, out var facing2);
            Assert.AreEqual(Vector2.up, facing2);
            Assert.AreEqual(0.5f + 0.3f, turned[1].y, 1e-4);
            Assert.AreEqual(1.75f - 0.15f, turned[1].x, 1e-4);
        }

        // ---------------------------------------------------------------- Staff in the hall (STAFF-002)

        [TestCase(0, false, 0)]
        [TestCase(1, false, 0)]
        [TestCase(1, true, 1)]
        [TestCase(2, false, 1)]
        [TestCase(5, true, 2)]
        [TestCase(8, true, 2)]
        public void SquadSessions_OnePerTwoPlayers_MaxTwo(int players, bool coach, int expected)
        {
            Assert.AreEqual(expected, ClubLifeModel.SquadSessions(players, coach));
        }

        [Test]
        public void VisibleClubCoaches_AtMostTwo()
        {
            Assert.AreEqual(0, ClubLifeModel.VisibleClubCoaches(0));
            Assert.AreEqual(1, ClubLifeModel.VisibleClubCoaches(1));
            Assert.AreEqual(2, ClubLifeModel.VisibleClubCoaches(5));
        }

        [Test]
        public void CoachSpot_BesideTheLongSide_InsideTheSmallZone()
        {
            var table = new GridRect(10, 10, 6, 4); // 3 × 2 m footprint, centre (6.5, 6.0) m
            var spot = ClubLifeModel.CoachSpot(table);
            Assert.AreEqual(6.5f, spot.x, 1e-4);
            Assert.AreEqual(6.0f - 1.0f - ClubLifeModel.CoachGap, spot.y, 1e-4);
            Assert.Less(6.0f - spot.y, 1.5f, "small zone is 3 m deep: half 1.5 m");

            var rotated = ClubLifeModel.CoachSpot(new GridRect(10, 10, 4, 6)); // long side along y
            Assert.AreEqual(6.0f - 1.0f - ClubLifeModel.CoachGap, rotated.x, 1e-4);
            Assert.AreEqual(6.5f, rotated.y, 1e-4);
        }
    }
}
