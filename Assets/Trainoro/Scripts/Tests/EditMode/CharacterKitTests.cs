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

        /// <summary>KI-228: the name decides first, then the coach type; the hall and the portraits ask the same question.</summary>
        [Test]
        public void CoachBody_FitsTheName_ThenTheCoachType()
        {
            const Simulation.CoachRole perf = Simulation.CoachRole.Performance, club = Simulation.CoachRole.Club;
            string woman = null, man = null;
            for (int i = 0; i < 200 && (woman == null || man == null); i++)
            {
                woman = woman ?? Simulation.NameGenerator.FirstName(i, true); man = man ?? Simulation.NameGenerator.FirstName(i, false);
            }
            Assert.AreEqual(true, Simulation.NameGenerator.IsFemale(woman)); Assert.AreEqual(false, Simulation.NameGenerator.IsFemale(man));
            var kit = new CharacterKit();
            Assert.AreEqual(-1, kit.CoachBodyOf(woman, perf), "no coach bodies");
            kit.coaches.Add(new CharacterBody { coach = true, coachRole = perf, female = false });
            kit.coaches.Add(new CharacterBody { coach = true, coachRole = club, female = true });
            foreach (var role in new[] { perf, club }) { Assert.AreEqual(1, kit.CoachBodyOf(woman, role)); Assert.AreEqual(0, kit.CoachBodyOf(man, role)); }
            Assert.AreEqual(0, kit.CoachBodyOf(null, perf)); Assert.AreEqual(1, kit.CoachBodyOf(null, club));
            kit.coaches.Add(new CharacterBody { coach = true, coachRole = perf, female = true });
            Assert.AreEqual(2, kit.CoachBodyOf(woman, perf)); Assert.AreEqual(1, kit.CoachBodyOf(woman, club));
        }

        /// <summary>KI-230: hall, arena and portraits give a player the same body, and it is always the same one.</summary>
        [Test]
        public void PlayerBody_IsTheOneOnThePortrait()
        {
            var kit = new CharacterKit();
            Assert.AreEqual(-1, kit.PlayerBodyOf(3, "Mia Kowalski"), "no bodies");
            foreach (var woman in new[] { false, true, false, true, false }) kit.members.Add(new CharacterBody { female = woman });
            var seen = new System.Collections.Generic.HashSet<int>();
            for (int id = 1; id < 40; id++)
                foreach (var name in new[] { "Mia Kowalski", "Arjun Ito" })
                {
                    int body = kit.PlayerBodyOf(id, name); seen.Add(body);
                    Assert.AreEqual(Simulation.PictureCast.BodyOf(id, name, new[] { false, true, false, true, false }), body);
                    Assert.AreEqual(Simulation.NameGenerator.IsFemale(name), kit.members[body].female, name);
                }
            Assert.AreEqual(5, seen.Count, "every body is used");
        }

        /// <summary>KI-231: no body for most of the men, over many players and within a handful who came one after the other.</summary>
        [Test]
        public void PlayerBodies_AreSharedOutEvenly()
        {
            var female = new[] { true, false, false, true, true }; // the club's five
            foreach (var name in new[] { "Mia Kowalski", "Arjun Ito" })
            {
                bool woman = name[0] == 'M'; int bodies = woman ? 3 : 2;
                var count = new int[5];
                for (int id = 0; id < 3000; id++) count[Simulation.PictureCast.BodyOf(id, name, female)]++;
                for (int b = 0; b < 5; b++)
                    if (female[b] == woman) Assert.That(count[b], Is.InRange(3000 / bodies * 0.9f, 3000 / bodies * 1.1f), $"{name} {b}"); else Assert.AreEqual(0, count[b]);
                for (int from = -20; from < 200; from++)
                {
                    var near = new int[5];
                    for (int id = from; id < from + 6; id++) near[Simulation.PictureCast.BodyOf(id, name, female)]++;
                    Assert.LessOrEqual(Mathf.Max(near), 5, $"{name}, six from {from}: not all alike");
                }
            }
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

        /// <summary>PERF-003: every body in use has light meshes that fit its skeleton and are up to date with the model.</summary>
        [Test]
        public void FarPeople_CoverEveryBody()
        {
            var list = Resources.Load<FarPeople>("Look/FarPeople");
            Assert.IsNotNull(list, "Trainoro → Build Far People");
            int seen = 0;
            foreach (var path in System.IO.Directory.GetFiles("Assets/Trainoro/Prefabs/Characters", "*.prefab"))
            {
                if (System.IO.Path.GetFileNameWithoutExtension(path) == "Member_A") continue; // replaced by Member_A_v2, not in the game
                foreach (var r in UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path.Replace('\\', '/')).GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var full = r.sharedMesh; var far = list.Find(full.name); seen++;
                    if (r.name.Contains("_Outfit_Street")) { Assert.IsNull(far, full.name + ": light street clothes tear"); continue; }
                    Assert.IsNotNull(far, full.name);
                    Assert.AreEqual(full.vertexCount, list.madeFrom[System.Array.IndexOf(list.names, full.name)], full.name + " changed: Trainoro → Build Far People");
                    Assert.AreEqual(full.subMeshCount, far.subMeshCount); Assert.AreEqual(full.bindposes, far.bindposes);
                    float share = far.GetIndexCount(0) / (float)full.GetIndexCount(0);
                    Assert.Less(share, r.name.Contains("_Outfit_") ? 0.8f : 0.35f, full.name); Assert.Greater(share, 0.15f, full.name);
                }
            }
            Assert.Greater(seen, 20);
        }

        /// <summary>PERF-003: from the usual height people are light, close up full; at the border nothing flickers.</summary>
        [Test]
        public void FarPeople_OnlyWhenSmallOnTheScreen()
        {
            Assert.IsTrue(FarPeople.Small(16f, 50f, false)); Assert.IsFalse(FarPeople.Small(6f, 50f, true));
            Assert.IsTrue(FarPeople.Small(10.8f, 50f, true)); Assert.IsFalse(FarPeople.Small(10.8f, 50f, false));
        }
    }
}
