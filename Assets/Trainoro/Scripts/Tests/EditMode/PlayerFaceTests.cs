using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;
using UnityEditor;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>CHAR-011, CHAR-013: 18 player looks, each player's own one saved with them.</summary>
    public class PlayerFaceTests
    {
        TestData _data;
        [SetUp] public void SetUp() => _data = new TestData();
        [TearDown] public void TearDown() => _data.Dispose();

        ClubSimulation NewSim(uint seed = 5u)
        {
            var sim = new ClubSimulation(1000000, _data.Find, new ClubSettings(), seed) { ClubFurnisher = null };
            sim.AddFacility(new FacilityState("training_hall_1", _data.Hall, new HallLayout(TestData.GridWidth, TestData.GridDepth), 1, 3));
            sim.EnsureStarted();
            sim.LeagueEnabled = true;
            sim.AdvanceDay();
            return sim;
        }

        static ClubPlayer Give(ClubSimulation sim, string name, int age) => sim.Club.AddPlayer(name, age, 30f, 60, 5, 300, sim.Day, 0);
        static SaveData Saved(ClubSimulation sim) { Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var d, out _)); return d; }

        static void AssertSharedOut(IEnumerable<(int face, string name, int age)> team, string what)
        {
            var l = team.ToList();
            foreach (var p in l) Assert.IsTrue(PlayerFaces.Fits(p.face, p.name, p.age), $"{what}: {p.name}, {p.age}, face {p.face}");
            foreach (var p in l)
            {
                if (l.Count(x => x.face == p.face) < 2) continue;
                for (int f = 1; f <= PlayerFaces.All.Length; f++)
                    if (PlayerFaces.Fits(f, p.name, p.age)) Assert.Greater(l.Count(x => x.face == f), 0, $"{what}: {p.name} looks like a teammate, but face {f} was free");
            }
        }

        [Test]
        public void EverybodyHasAFace_ThatFits_AndNoTeammateHasWhileThereAreOthers()
        {
            for (uint seed = 1; seed < 8; seed++)
            {
                var sim = NewSim(seed);
                string[] names = { "Kenji Moreau", "Daniel Rossi", "Omar Kim", "Mia Silva", "Lena Ito", "Nora Costa", "Felix Kaya", "Ivan Meyer" };
                for (int i = 0; i < names.Length; i++) Give(sim, names[i], 14 + i * 4);
                sim.GiveFaces();
                AssertSharedOut(sim.Club.Players.Select(p => (p.Face, p.Name, p.Age)), "squad");
                foreach (var r in sim.League.Clubs) AssertSharedOut(r.Players.Select(p => (p.Face, p.Name, p.Age)), r.Name);
                foreach (var p in sim.Club.PlayerCandidates) Assert.IsTrue(PlayerFaces.Fits(p.Face, p.Name, p.Age), p.Name);
                foreach (var p in sim.Transfers.FreeAgents) Assert.IsTrue(PlayerFaces.Fits(p.Face, p.Name, p.Age), p.Name);
                Assert.AreEqual(PlayerFaces.All.Length, sim.League.Clubs.SelectMany(r => r.Players).Select(p => p.Face).Where(f => f != 3).Distinct().Count() + 1, "every face is used (the grey-haired man only from 40)");
            }
        }

        /// <summary>CHAR-013: who can be signed has a face of the squad only when every fitting one is in the squad; faces already given stay.</summary>
        [Test]
        public void ScoutedPlayers_LookLikeNobodyInTheSquad_WhileThereAreOtherFaces()
        {
            int seen = 0, doubles = 0, twins = 0;
            for (uint seed = 1; seed < 8; seed++)
            {
                var sim = NewSim(seed);
                string[] names = { "Mia Kowalski", "Lena Haddad", "Kenji Moreau", "Daniel Rossi" };
                for (int i = 0; i < names.Length; i++) Give(sim, names[i], 18 + i);
                sim.GiveFaces(); var before = sim.Club.Players.Select(p => p.Face).ToList();
                for (int week = 0; week < 30; week++)
                {
                    sim.Club.RefreshCandidates(sim.Day); sim.GiveFaces();
                    foreach (var p in sim.Club.PlayerCandidates)
                    {
                        seen++; Assert.IsTrue(PlayerFaces.Fits(p.Face, p.Name, p.Age), p.Name);
                        if (sim.Club.PlayerCandidates.Count(x => x.Face == p.Face) > 1) twins++;
                        if (!before.Contains(p.Face)) continue;
                        if (Enumerable.Range(1, PlayerFaces.All.Length).Any(f => PlayerFaces.Fits(f, p.Name, p.Age) && !before.Contains(f))) doubles++;
                    }
                }
                CollectionAssert.AreEqual(before, sim.Club.Players.Select(p => p.Face), "the squad keeps its faces");
            }
            string what = $"{seen} scouted players, {doubles} like somebody in the squad though another face was free, {twins} like another scouted one";
            Debug.Log("[Faces] " + what); Assert.Greater(seen, 200); Assert.AreEqual(0, doubles, what);
        }

        /// <summary>KI-233.</summary>
        [Test]
        public void GreyHairedMan_IsNobodyUnder40()
        {
            int grey = System.Array.FindIndex(PlayerFaces.All, l => l.Body == "Member_C") + 1;
            var used = new int[PlayerFaces.All.Length + 1];
            for (int id = 0; id < 400; id++) for (int age = 9; age < 40; age += 3) Assert.AreNotEqual(grey, PlayerFaces.Pick(id, "Kenji Moreau", age, used));
            Assert.IsTrue(Enumerable.Range(0, 400).Any(id => PlayerFaces.Pick(id, "Kenji Moreau", 50, used) == grey));
        }

        /// <summary>KI-232: the same face after saving, a sale, a purchase and a move to one of our clubs.</summary>
        [Test]
        public void Face_StaysThroughSaving_Sale_AndPurchase()
        {
            var sim = NewSim();
            Give(sim, "Nora Silva", 17); Give(sim, "Kenji Moreau", 14);
            var star = sim.Transfers.FreeAgents.FirstOrDefault(x => sim.Transfers.CanBuy(null, x, sim.Day, out _));
            Assume.That(star, Is.Not.Null);
            int face = sim.FaceOf(star.Id, star.Name);
            Assert.GreaterOrEqual(face, 0);
            Assert.IsTrue(sim.Transfers.TryBuy(star.Id, false, sim.Day, out string why), why);
            var mine = sim.Club.Players.Last();
            Assert.AreNotEqual(0, mine.Face); Assert.AreEqual(face, sim.FaceOf(mine.Id, mine.Name), "bought");
            var sold = RivalPlayer.From(mine, 123456);
            Assert.AreEqual(mine.Face, sold.Face, "sold"); Assert.AreEqual(mine.Face, League.Load(League.Save(sold)).Face, "saved with the other club");

            var before = sim.Club.Players.Select(p => p.Face).ToList(); var league = sim.League.Clubs.SelectMany(r => r.Players).ToDictionary(p => p.Id, p => p.Face);
            var copy = NewSim(77u); copy.Restore(Saved(sim));
            CollectionAssert.AreEqual(before, copy.Club.Players.Select(p => p.Face));
            foreach (var p in copy.League.Clubs.SelectMany(r => r.Players)) Assert.AreEqual(league[p.Id], p.Face, p.Name);
        }

        [Test]
        public void OldSave_OurPlayersKeepTheirLook_WhenItFitsAndNobodyElseHasIt()
        {
            var sim = NewSim();
            var ages = new[] { ("Nora Silva", 17), ("Kenji Moreau", 14), ("Daniel Dubois", 20), ("Tomás Novak", 21), ("Mia Kim", 30), ("Ivan Sato", 45) };
            foreach (var (n, a) in ages) Give(sim, n, a);
            var old = Saved(sim);
            foreach (var p in old.club.players) p.face = 0;
            old.club.players[0].face = 99; // from a later version
            var copy = NewSim(9u); copy.Restore(old);
            var l = copy.Club.Players; int kept = 0;
            AssertSharedOut(l.Select(p => (p.Face, p.Name, p.Age)), "squad");
            foreach (var p in l)
            {
                int was = PlayerFaces.Old(p.Id, p.Name);
                if (p.Face == was) kept++;
                else Assert.IsTrue(!PlayerFaces.Fits(was, p.Name, p.Age) || l.Any(x => x != p && x.Face == was), $"{p.Name} could have kept {was}");
            }
            Assert.Greater(kept, 1);
        }

        /// <summary>Alex and Sam can be both. Who has to get a new look in an old save stays the man or the woman they were.</summary>
        [Test]
        public void OldSave_NamesThatAreBoth_StayManOrWoman()
        {
            var sim = NewSim(); string[] names = { "Alex Haddad", "Sam Lindqvist", "Alex Kim", "Sam Rossi", "Alex Ito", "Sam Costa", "Alex Novak", "Sam Meyer" };
            Assert.IsNull(NameGenerator.IsFemale("Alex Haddad")); Assert.IsNull(NameGenerator.IsFemale("Sam Lindqvist"));
            foreach (var n in names) Give(sim, n, 24);
            var old = Saved(sim); foreach (var p in old.club.players) p.face = 0;
            var copy = NewSim(9u); copy.Restore(old); int changed = 0;
            foreach (var p in copy.Club.Players)
            {
                int was = PlayerFaces.Old(p.Id, p.Name); if (was != p.Face) changed++;
                Assert.AreEqual(PlayerFaces.All[was - 1].Female, PlayerFaces.All[p.Face - 1].Female, $"{p.Name} {p.Id}");
            }
            Assert.Greater(changed, 2);
        }

        [Test]
        public void Lookup_KnowsPlayersOnly()
        {
            var sim = NewSim(); var p = Give(sim, "Nora Silva", 17);
            Assert.AreEqual(p.Face, 0); Assert.AreEqual(sim.FaceOf(p.Id, p.Name), p.Face - 1); Assert.Greater(p.Face, 0);
            Assert.AreEqual(-1, sim.FaceOf(p.Id, "Somebody Else")); Assert.AreEqual(-1, sim.FaceOf(-12, null));
        }

        /// <summary>A known face is never changed in a group picture; the others avoid it.</summary>
        [Test]
        public void GroupPicture_KeepsKnownFaces()
        {
            var female = PlayerFaces.All.Select(l => l.Female).ToList();
            var c = new PictureCast();
            for (int i = 0; i < 4; i++) c.Actors.Add(new PictureActor { Id = i, Name = "Kenji Moreau" });
            var got = c.Bodies(female, -1, a => a.Id == 0 || a.Id == 2 ? 6 : -1);
            Assert.AreEqual(6, got[0]); Assert.AreEqual(6, got[2]);
            Assert.AreEqual(3, got.Distinct().Count());
        }

        // ---------------------------------------------------------------- The models

        [Test]
        public void EveryFace_HasItsBody_AndNewHeadsWearTheBaseBodysClothes()
        {
            Assert.AreEqual(18, PlayerFaces.All.Select(l => l.Body).Distinct().Count());
            Assert.AreEqual(10, PlayerFaces.All.Count(l => !l.Female));
            int Fit(string name, int age) => Enumerable.Range(1, PlayerFaces.All.Length).Count(f => PlayerFaces.Fits(f, name, age));
            Assert.AreEqual(6, Fit("Mia Kim", 14)); Assert.AreEqual(5, Fit("Kenji Kim", 12)); Assert.AreEqual(6, Fit("Kenji Kim", 16)); // CHAR-013
            Assert.AreEqual(0, PlayerFaces.All.Count(l => l.Body == "Look_M8" && 22 <= l.To), "a teenager's head is nobody's from 22");
            foreach (var look in PlayerFaces.All)
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Trainoro/Prefabs/Characters/{look.Body}.prefab");
                Assert.IsNotNull(go, look.Body);
                var all = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                Assert.AreEqual(5, all.Length, look.Body);
                var body = all.Single(r => r.name.EndsWith("_Body"));
                Assert.IsNotNull(body.sharedMaterial.GetTexture("_BaseMap"), look.Body);
                Assert.AreEqual(body.sharedMesh.bindposes.Length, body.bones.Length, look.Body);
                Assert.IsTrue(body.bones.All(b => b != null && b.IsChildOf(go.transform)), look.Body);
                Assert.IsNotNull(go.GetComponent<Animator>().avatar, look.Body);
                if (!look.Body.StartsWith("Look_")) continue;
                Assert.AreEqual(look.Body + "_Body", body.sharedMesh.name); Assert.AreEqual(look.Body + "_Body", body.sharedMaterial.name);
                foreach (var r in all) if (r != body) StringAssert.StartsWith("Member_", r.sharedMesh.name);
            }
        }

        [Test]
        public void TheHallsScene_KnowsEveryFace()
        {
            string scene = System.IO.File.ReadAllText("Assets/Trainoro/Scenes/TrainingHall.unity");
            foreach (var look in PlayerFaces.All)
                StringAssert.Contains(AssetDatabase.AssetPathToGUID($"Assets/Trainoro/Prefabs/Characters/{look.Body}.prefab"), scene, look.Body + ": Trainoro → Build Player and Coach Looks, save the scene");
        }
    }
}
