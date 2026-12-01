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

        [Test]
        public void Members_And_Visitors_WearKits_SquadAndCoaches_KeepTheirRole()
        {
            var shader = Shader.Find("Hidden/InternalErrorShader");
            Material M(string n) => new Material(shader) { name = n };
            Material member = M("member"), visitor = M("visitor"), squad = M("squad"), coach = M("coach");
            var body = new CharacterBody();
            body.materialFor[squad] = M("body_squad");
            body.materialFor[coach] = M("body_coach");
            body.materialFor[member] = M("body_member");
            var kits = new[] { M("kit_a"), M("kit_b"), M("kit_c") };
            body.kits.AddRange(kits);
            body.kitShirts.Add(member);
            body.kitShirts.Add(visitor);

            var seen = new HashSet<Material>();
            for (int i = -4; i < 12; i++) { var m = body.Resolve(member, i); Assert.Contains(m, kits); seen.Add(m); }
            Assert.AreEqual(3, seen.Count, "every kit colour gets used");
            Assert.AreSame(body.Resolve(member, 7), body.Resolve(visitor, 7), "a visitor who joins keeps the same kit");
            Assert.AreSame(body.materialFor[squad], body.Resolve(squad, 1), "squad: one uniform");
            Assert.AreSame(body.materialFor[coach], body.Resolve(coach, 1));

            body.kits.Clear();
            Assert.AreSame(body.materialFor[member], body.Resolve(member, 1), "no kits: role material as before");
        }

        [Test]
        public void SportDesign_MembersAndVisitorsVary_SquadAndCoachesWearDesignOne()
        {
            var shader = Shader.Find("Hidden/InternalErrorShader");
            Material member = new Material(shader), visitor = new Material(shader), squad = new Material(shader);
            var body = new CharacterBody();
            body.kitShirts.Add(member);
            body.kitShirts.Add(visitor);

            var seen = new HashSet<int>();
            foreach (float roll in new[] { 0f, 0.2f, 0.34f, 0.5f, 0.67f, 0.9f, 0.9999f, 1f })
            {
                int d = body.DesignFor(member, roll);
                Assert.That(d, Is.InRange(1, CharacterBody.Designs), $"roll {roll}");
                seen.Add(d);
                Assert.AreEqual(d, body.DesignFor(visitor, roll));
            }
            Assert.AreEqual(CharacterBody.Designs, seen.Count, "every design gets used");
            Assert.AreEqual(1, body.DesignFor(squad, 0.9f), "squad: one uniform");
            Assert.AreEqual(1, body.DesignFor(null, 0.9f));
        }
    }
}
