using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>M6 / CHAR-002: which body each pooled person gets.</summary>
    public class CharacterKitTests
    {
        static CharacterKit Kit(int members, int coaches)
        {
            var kit = new CharacterKit();
            for (int i = 0; i < members; i++) kit.members.Add(new CharacterBody());
            for (int i = 0; i < coaches; i++) kit.coaches.Add(new CharacterBody { coach = true });
            return kit;
        }

        const int Pool = ClubLifeModel.MaxPeople + ClubLifeModel.MaxStaffShown;

        [Test]
        public void CoachSlots_AreEveryFifth_AndGetCoachBodies()
        {
            var kit = Kit(5, 1);
            int coachBodies = 0;
            for (int i = 0; i < Pool; i++)
            {
                var b = kit.BodyFor(i);
                Assert.AreEqual(CharacterKit.IsCoachSlot(i), b.coach, $"slot {i}");
                if (b.coach) coachBodies++;
            }
            Assert.AreEqual(Pool / CharacterKit.CoachSlotEvery, coachBodies);
            Assert.GreaterOrEqual(coachBodies, 4, "enough coach bodies for the coaches shown at once");
        }

        [Test]
        public void MemberBodies_AreUsedEvenly_AndNeighboursDiffer()
        {
            var kit = Kit(5, 1);
            var uses = new Dictionary<CharacterBody, int>();
            CharacterBody previous = null;
            for (int i = 0; i < Pool; i++)
            {
                var b = kit.BodyFor(i);
                if (b.coach) continue;
                uses[b] = uses.TryGetValue(b, out var n) ? n + 1 : 1;
                Assert.AreNotSame(previous, b, $"slot {i} repeats its neighbour");
                previous = b;
            }
            Assert.AreEqual(5, uses.Count);
            int min = int.MaxValue, max = 0;
            foreach (var n in uses.Values) { min = Mathf.Min(min, n); max = Mathf.Max(max, n); }
            Assert.LessOrEqual(max - min, 1);
        }

        [Test]
        public void TwoCoachBodies_ShareTheCoachSlotsEvenly()
        {
            var kit = Kit(5, 2);
            var uses = new Dictionary<CharacterBody, int>();
            for (int i = 0; i < Pool; i++)
            {
                var b = kit.BodyFor(i);
                if (!b.coach) continue;
                uses[b] = uses.TryGetValue(b, out var n) ? n + 1 : 1;
            }
            Assert.AreEqual(2, uses.Count);
            foreach (var n in uses.Values) Assert.AreEqual(Pool / CharacterKit.CoachSlotEvery / 2, n);
        }

        [Test]
        public void NoCoachBodies_EverySlotGetsAMember()
        {
            var kit = Kit(3, 0);
            for (int i = 0; i < Pool; i++) Assert.IsFalse(kit.BodyFor(i).coach);
        }

        [Test]
        public void OnlyCoachBodies_StillGivesEveryoneABody()
        {
            var kit = Kit(0, 1);
            for (int i = 0; i < Pool; i++) Assert.IsNotNull(kit.BodyFor(i));
        }

        [Test]
        public void EmptyKit_IsInvalid_AndHasNoBodies()
        {
            var kit = Kit(0, 0);
            Assert.IsFalse(kit.Valid);
            Assert.IsNull(kit.BodyFor(0));
        }
    }
}
