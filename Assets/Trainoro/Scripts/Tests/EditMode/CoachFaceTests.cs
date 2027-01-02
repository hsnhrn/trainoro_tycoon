using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;
using UnityEditor;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>CHAR-012: eight coach looks, each coach's own one saved with them.</summary>
    public class CoachFaceTests
    {
        TestData _data;
        [SetUp] public void SetUp() => _data = new TestData();
        [TearDown] public void TearDown() => _data.Dispose();

        ClubSimulation NewSim(uint seed = 5u)
        {
            var sim = new ClubSimulation(1000000, _data.Find, new ClubSettings(), seed) { ClubFurnisher = null };
            sim.AddFacility(new FacilityState("training_hall_1", _data.Hall, new HallLayout(TestData.GridWidth, TestData.GridDepth), 1, 3));
            sim.EnsureStarted();
            return sim;
        }

        static SaveData Saved(ClubSimulation sim) { Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var d, out _)); return d; }
        static Coach C(string name, CoachRole role = CoachRole.Club, string hall = "a", int face = 0) => new Coach { Name = name, Role = role, HallId = hall, Face = face };
        static CoachSaveData Row(int id, string name, int role = 0) => new CoachSaveData { id = id, name = name, role = role, stars = 2, wage = 40, hiredDay = 1, contractEndDay = 300 };

        [Test]
        public void ColleaguesLookDifferent_WhileThereAreOtherFaces()
        {
            string[] men = { "Kenji Moreau", "Daniel Rossi", "Omar Kim", "Felix Kaya", "Ivan Meyer", "Hugo Costa" };
            string[] women = { "Mia Silva", "Lena Ito", "Nora Costa", "Sofia Kaya" };
            foreach (var n in men) Assert.AreEqual(false, NameGenerator.IsFemale(n), n);
            foreach (var n in women) Assert.AreEqual(true, NameGenerator.IsFemale(n), n);
            foreach (bool keep in new[] { false, true })
            {
                var l = men.Concat(women).Select(n => C(n)).ToList();
                CoachFaces.Share(l, c => c.HallId, keep);
                foreach (var c in l) Assert.IsTrue(CoachFaces.Fits(c.Face, c.Name), c.Name);
                Assert.AreEqual(8, l.Select(c => c.Face).Distinct().Count(), "every face is used before one comes twice");
                Assert.LessOrEqual(l.GroupBy(c => c.Face).Max(g => g.Count()), 2);
            }
        }

        [Test]
        public void TheSameHallCountsFirst()
        {
            var l = new List<Coach> { C("Kenji Moreau", hall: "a", face: 6), C("Omar Kim", hall: "a", face: 7), C("Felix Kaya", hall: "b", face: 1), C("Ivan Meyer", hall: "b", face: 8), C("Daniel Rossi", hall: "b", face: 8) };
            var another = C("Hugo Costa", hall: "a"); l.Add(another);
            CoachFaces.Share(l, c => c.HallId);
            Assert.AreEqual(1, another.Face, "free in this hall, and the rarer one elsewhere");
        }

        [Test]
        public void Candidates_HaveAFace_ThatNoCoachOfOursHas()
        {
            for (uint seed = 1; seed < 9; seed++)
            {
                var sim = NewSim(seed);
                foreach (var c in sim.Club.CoachCandidates)
                {
                    Assert.IsTrue(CoachFaces.Fits(c.Face, c.Name), c.Name);
                    foreach (var o in sim.Club.Coaches) Assert.AreNotEqual(o.Face, c.Face);
                }
            }
        }

        [Test]
        public void Face_StaysThroughHiring_AndSaving()
        {
            var sim = NewSim();
            var c = sim.Club.CoachCandidates.First(x => x.Role == CoachRole.Club); int face = c.Face;
            Assert.IsTrue(sim.Club.TryHire(c.Id, sim.MainFacility, sim.Day, sim.Ledger, out string why), why);
            Assert.AreEqual(face, sim.Club.Coaches.Single().Face);
            var others = sim.Club.CoachCandidates.Select(x => x.Face).ToList();
            var copy = NewSim(77u); copy.Restore(Saved(sim));
            Assert.AreEqual(face, copy.Club.Coaches.Single().Face);
            CollectionAssert.AreEqual(others, copy.Club.CoachCandidates.Select(x => x.Face));
        }

        /// <summary>Four men who all looked the same: the first keeps his look, the others get their own. Alex stays the woman she was.</summary>
        [Test]
        public void OldSave_TheFirstKeepsTheLook()
        {
            var old = Saved(NewSim());
            old.club.coaches = new List<CoachSaveData> { Row(901, "Kenji Moreau"), Row(902, "Omar Kim"), Row(903, "Felix Kaya"), Row(904, "Ivan Meyer", 1), Row(905, "Nora Costa"), Row(906, "Alex Kim") };
            old.club.coaches[2].face = 99; // from a later version
            foreach (var c in old.club.coachCandidates) c.face = 0;
            var copy = NewSim(9u); copy.Restore(old); var l = copy.Club.Coaches;
            Assert.AreEqual(1, l[0].Face); Assert.AreEqual(2, l[4].Face);
            Assert.AreEqual(6, l.Select(c => c.Face).Distinct().Count());
            Assert.IsNull(NameGenerator.IsFemale("Alex Kim")); Assert.IsTrue(CoachFaces.All[l[5].Face - 1].Female);
            foreach (var c in l.Concat(copy.Club.CoachCandidates)) Assert.IsTrue(CoachFaces.Fits(c.Face, c.Name), c.Name);
            var again = NewSim(11u); again.Restore(old);
            CollectionAssert.AreEqual(l.Select(c => c.Face), again.Club.Coaches.Select(c => c.Face), "always the same");
        }

        [Test]
        public void TheBodyIsTheOneOfTheFace_AndWithoutOneAsBefore()
        {
            var kit = new CharacterKit(); var made = new List<GameObject>();
            foreach (var look in CoachFaces.All.Reverse())
            {
                var go = new GameObject(look.Body); made.Add(go);
                kit.coaches.Add(new CharacterBody { prefab = go, coach = true, female = look.Female, coachRole = look.Body == "Coach_A" ? CoachRole.Performance : CoachRole.Club });
            }
            for (int f = 1; f <= CoachFaces.All.Length; f++) Assert.AreEqual(CoachFaces.All[f - 1].Body, kit.coaches[kit.CoachBodyOf("Kenji Moreau", CoachRole.Club, f)].prefab.name);
            Assert.IsFalse(kit.coaches[kit.CoachBodyOf("Kenji Moreau", CoachRole.Club)].female);
            Assert.IsTrue(kit.coaches[kit.CoachBodyOf("Nora Costa", CoachRole.Club, 99)].female, "unknown face");
            foreach (var go in made) Object.DestroyImmediate(go);
        }

        // ---------------------------------------------------------------- The models

        [Test]
        public void EveryFace_HasItsBody_ItsOwnPicture_AndTheClothesOfItsBaseBody()
        {
            Assert.AreEqual(4, CoachFaces.All.Count(l => l.Female)); Assert.AreEqual(4, CoachFaces.All.Count(l => !l.Female));
            string scene = System.IO.File.ReadAllText("Assets/Trainoro/Scenes/TrainingHall.unity");
            const string Art = "Assets/Trainoro/Art/Characters/";
            foreach (var look in CoachFaces.All)
            {
                string path = $"Assets/Trainoro/Prefabs/Characters/{look.Body}.prefab";
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                Assert.IsNotNull(go, look.Body);
                var r = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single();
                Assert.AreEqual(look.Body + "_Mesh", r.sharedMesh.name);
                Assert.IsTrue(r.bones.All(b => b != null && b.IsChildOf(go.transform)), look.Body);
                Assert.IsNotNull(go.GetComponent<Animator>().avatar, look.Body);
                Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<Mesh>($"{Art}Far/{look.Body}_Mesh_Far.asset"), look.Body);
                var coach = AssetDatabase.LoadAssetAtPath<Material>($"{Art}{look.Body}/{look.Body}_Coach.mat");
                Assert.AreEqual(look.Body + "_Atlas", coach.GetTexture("_BaseMap").name);
                var wears = AssetDatabase.LoadAssetAtPath<Material>(look.Female ? Art + "Coach_B/Coach_B_Coach.mat" : Art + "Coach_A/Coach_A_Coach.mat");
                Assert.AreEqual(wears.GetTexture("_ClothMask"), coach.GetTexture("_ClothMask"), look.Body);
                foreach (var p in new[] { path, $"{Art}{look.Body}/{look.Body}_Coach.mat" })
                    StringAssert.Contains(AssetDatabase.AssetPathToGUID(p), scene, p + ": Trainoro → Build Player and Coach Looks, save the scene");
            }
        }
    }
}
