using NUnit.Framework;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>M6 step 8: who uses the changing room and where (pure rules of <see cref="ChangingRoomModel"/>).</summary>
    public class ChangingRoomTests
    {
        static ChangingRoomSettings S() => new ChangingRoomSettings
        {
            arriveChance = 0.75f, leaveChance = 0.45f, visitorFactor = 0.6f, coachesUse = false, benchShare = 0.55f,
            benchSeconds = new Vector2(8f, 14f), lockerSeconds = new Vector2(5f, 9f),
        };

        [Test]
        public void Members_ChangeOnArrival_ByChance_AndLessOftenWhenLeaving()
        {
            var s = S();
            Assert.IsTrue(ChangingRoomModel.WantsToChange(MoodRole.Member, true, 0.74f, s));
            Assert.IsFalse(ChangingRoomModel.WantsToChange(MoodRole.Member, true, 0.75f, s));
            Assert.IsTrue(ChangingRoomModel.WantsToChange(MoodRole.Squad, false, 0.44f, s));
            Assert.IsFalse(ChangingRoomModel.WantsToChange(MoodRole.Squad, false, 0.5f, s), "fewer change before going home");
        }

        [Test]
        public void Visitors_ChangeLessOften()
        {
            var s = S(); // 0.75 × 0.6 = 0.45
            Assert.IsTrue(ChangingRoomModel.WantsToChange(MoodRole.Visitor, true, 0.44f, s));
            Assert.IsFalse(ChangingRoomModel.WantsToChange(MoodRole.Visitor, true, 0.5f, s));
        }

        [Test]
        public void Coaches_SkipIt_UnlessAllowed()
        {
            var s = S();
            Assert.IsFalse(ChangingRoomModel.WantsToChange(MoodRole.ClubCoach, true, 0f, s));
            Assert.IsFalse(ChangingRoomModel.WantsToChange(MoodRole.PerformanceCoach, true, 0f, s));
            s.coachesUse = true;
            Assert.IsTrue(ChangingRoomModel.WantsToChange(MoodRole.PerformanceCoach, true, 0f, s));
            Assert.IsFalse(ChangingRoomModel.WantsToChange(MoodRole.Member, true, 0.5f, null), "no settings: nobody");
        }

        [Test]
        public void Seconds_FollowTheKindsRange()
        {
            var s = S();
            Assert.AreEqual(8f, ChangingRoomModel.Seconds(true, 0f, s), 1e-4f);
            Assert.AreEqual(14f, ChangingRoomModel.Seconds(true, 1f, s), 1e-4f);
            Assert.AreEqual(7f, ChangingRoomModel.Seconds(false, 0.5f, s), 1e-4f);
            Assert.AreEqual(9f, ChangingRoomModel.Seconds(false, 3f, s), 1e-4f, "roll is clamped");
        }

        [Test]
        public void PickSpot_PrefersKindByShare_SpreadsOut_AndSkipsTaken()
        {
            var s = S();
            var bench = new[] { true, true, false, false };
            var free = new[] { true, true, true, true };
            Assert.AreEqual(0, ChangingRoomModel.PickSpot(bench, free, 0.1f, 0f, s), "bench share: first bench");
            Assert.AreEqual(1, ChangingRoomModel.PickSpot(bench, free, 0.1f, 0.99f, s), "pick roll spreads over the benches");
            Assert.AreEqual(2, ChangingRoomModel.PickSpot(bench, free, 0.9f, 0f, s), "above the share: a locker");

            var lockersTaken = new[] { true, false, false, false };
            Assert.AreEqual(0, ChangingRoomModel.PickSpot(bench, lockersTaken, 0.9f, 0.5f, s), "only a bench left: use it");
            Assert.AreEqual(-1, ChangingRoomModel.PickSpot(bench, new[] { false, false, false, false }, 0f, 0f, s), "full");
            Assert.AreEqual(-1, ChangingRoomModel.PickSpot(new bool[0], new bool[0], 0f, 0f, s), "no changing room");
        }
    }
}
