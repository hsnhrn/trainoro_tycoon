using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Trainoro.Simulation;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>MATCH-006 (DR-131): the shown points of a coached match follow the score and the tactics.</summary>
    public class MatchArenaTests
    {
        static readonly TechniqueCatalog Cat = TechniqueCatalog.Load();
        static readonly TechniqueSettings S = new TechniqueSettings();

        static RallyPlanner Planner(SkillLevel level, uint seed, MatchTactic a = MatchTactic.Balanced, MatchTactic b = MatchTactic.Balanced)
        {
            TechniqueParticipant P(uint n, MatchTactic way)
            {
                var p = new TechniqueParticipant { level = level, way = way };
                SessionPlanner.Repertoire(Cat, level, true, new SimRandom(n), p.serves);
                return p;
            }
            return new RallyPlanner(Cat, S, seed) { A = P(seed, a), B = P(seed + 7, b), Block = new SessionBlock { kind = BlockKind.Game, share = 1f } };
        }

        [Test]
        public void AShownPoint_IsWonByWhoeverTheScoreSays()
        {
            int winners = 0, points = 0, longest = 0;
            foreach (SkillLevel level in System.Enum.GetValues(typeof(SkillLevel)))
                foreach (MatchTactic a in System.Enum.GetValues(typeof(MatchTactic)))
                    foreach (MatchTactic b in System.Enum.GetValues(typeof(MatchTactic)))
                    {
                        var r = Planner(level, (uint)(5 + (int)a * 17 + (int)b), a, b);
                        for (int i = 0; i < 60; i++)
                        {
                            bool aWins = i % 2 == 0;
                            r.PointTo = aWins; r.MaxHits = 2 + i % 7;
                            var s = r.Serve(i % 4 < 2);
                            while (s.outcome == ShotOutcome.In && !s.winner) s = r.Next();
                            Assert.AreEqual(aWins, s.winner ? s.byA : !s.byA, $"{level} {a} {b} point {i}");
                            Assert.LessOrEqual(r.Hits, r.MaxHits + 1);
                            longest = System.Math.Max(longest, r.Hits);
                            if (s.winner) winners++;
                            points++;
                        }
                    }
            Assert.Greater(winners, points / 10, "some points are won with a clean winner");
            Assert.Greater(longest, 6);
        }

        [Test]
        public void EveryTactic_ChangesTheStrokesOrThePlacing()
        {
            (float attack, float defend, float backhand) Mix(MatchTactic way)
            {
                var r = Planner(SkillLevel.Advanced, 11, way);
                int n = 0, att = 0, def = 0, bh = 0;
                for (int i = 0; i < 1500; i++)
                {
                    r.PointTo = i % 2 == 0; r.MaxHits = 7;
                    var s = r.Serve(i % 4 < 2);
                    while (s.outcome == ShotOutcome.In && !s.winner)
                    {
                        s = r.Next();
                        if (!s.byA || !string.IsNullOrEmpty(s.receiveId)) continue;
                        n++;
                        if (s.kind == StrokeKind.FhTopspin || s.kind == StrokeKind.BhTopspin || s.kind == StrokeKind.FhSmash || s.kind == StrokeKind.FhFlick || s.kind == StrokeKind.BhFlick
                            || s.kind == StrokeKind.FhCounter || s.kind == StrokeKind.BhCounter) att++;
                        if (s.kind == StrokeKind.FhChop || s.kind == StrokeKind.BhChop || s.kind == StrokeKind.FhLob || s.kind == StrokeKind.FhBlock || s.kind == StrokeKind.BhBlock
                            || s.kind == StrokeKind.FhPush || s.kind == StrokeKind.BhPush) def++;
                        if (s.landX >= 100f) bh++;
                    }
                }
                TestContext.WriteLine($"{way}: {n} strokes, attacking {att * 100 / n} %, defending {def * 100 / n} %, to the backhand corner {bh * 100 / n} %");
                return (att / (float)n, def / (float)n, bh / (float)n);
            }
            var bal = Mix(MatchTactic.Balanced); var attack = Mix(MatchTactic.Attack); var defend = Mix(MatchTactic.Defend); var back = Mix(MatchTactic.Backhand);
            Assert.Greater(attack.attack, bal.attack + 0.2f);
            Assert.Greater(defend.defend, bal.defend + 0.3f);
            Assert.Greater(back.backhand, bal.backhand + 0.4f);
        }

        [Test]
        public void Highlights_AlwaysShowTheEndOfAGame_TheDecidingPoint_AndWhatFollowsAChange()
        {
            var rng = new SimRandom(4);
            var perGame = new List<int>();
            for (int g = 0; g < 400; g++)
            {
                var h = new MatchHighlights();
                int us = 0, them = 0, shown = 0, due = 0, n = 0;
                while (true)
                {
                    if (g % 3 == 0 && n == 9) { h.Changed(); due = 2; }
                    bool won = rng.NextFloat() < 0.5f, deciding = n == 17;
                    int a = us + (won ? 1 : 0), b = them + (won ? 0 : 1);
                    bool ends = System.Math.Max(a, b) >= 11 && System.Math.Abs(a - b) >= 2;
                    bool show = h.Shows(us, them, ends, deciding);
                    if (ends || deciding || n < 2 || due > 0) Assert.IsTrue(show, $"game {g} point {n}");
                    if (due > 0) due--;
                    if (show) shown++;
                    us = a; them = b; n++;
                    if (ends) break;
                }
                perGame.Add(shown);
            }
            TestContext.WriteLine($"shown per game: {perGame.Average():0.0}, most {perGame.Max()}");
            Assert.That(perGame.Average(), Is.InRange(4.0, 8.0));
            Assert.LessOrEqual(perGame.Max(), 12);
        }

        [Test]
        public void Serves_ChangeEveryTwoPoints_AndFromTenAllEveryPoint()
        {
            Assert.IsTrue(LiveMatch.ServesFirst(0, 0)); Assert.IsTrue(LiveMatch.ServesFirst(1, 0));
            Assert.IsFalse(LiveMatch.ServesFirst(1, 1)); Assert.IsFalse(LiveMatch.ServesFirst(3, 0));
            Assert.IsTrue(LiveMatch.ServesFirst(2, 2));
            Assert.IsTrue(LiveMatch.ServesFirst(10, 10)); Assert.IsFalse(LiveMatch.ServesFirst(11, 10)); Assert.IsTrue(LiveMatch.ServesFirst(11, 11));
        }

        [Test]
        public void Rallies_AreShorterForAttackers_AndLongerForDefenders()
        {
            for (float roll = 0f; roll <= 1f; roll += 0.1f)
            {
                int even = ClubLifeDirector.RallyLength(MatchTactic.Balanced, MatchTactic.Balanced, roll);
                Assert.Greater(ClubLifeDirector.RallyLength(MatchTactic.Defend, MatchTactic.Defend, roll), even);
                Assert.LessOrEqual(ClubLifeDirector.RallyLength(MatchTactic.Attack, MatchTactic.Attack, roll), even);
                Assert.GreaterOrEqual(ClubLifeDirector.RallyLength(MatchTactic.Attack, MatchTactic.Attack, roll), 2);
            }
        }

        [TestCase(0, "Arena_Regional"), TestCase(1, "Arena_Regional"), TestCase(2, "Arena_National"), TestCase(3, "Arena_International")]
        public void EveryLeague_HasItsArena_WithFreeSeatsForItsCrowd(int division, string scene)
        {
            var pick = MatchArena.Planned(division);
            Assert.AreEqual(scene, pick.scene);
            string path = $"Assets/Trainoro/Scenes/Arenas/{scene}.unity";
            Assert.IsTrue(UnityEditor.EditorBuildSettings.scenes.Any(x => x.enabled && x.path == path), "the arena is in the build");
            var open = EditorSceneManager.OpenPreviewScene(path);
            try
            {
                var info = open.GetRootGameObjects().Select(r => r.GetComponent<ArenaInfo>()).First(x => x != null);
                Assert.GreaterOrEqual(info.seats.Length, pick.crowd);
                Assert.IsTrue(info.seats.All(t => t != null));
                foreach (var t in new[] { info.spotA, info.spotB, info.coach, info.otherCoach, info.umpire, info.shotFrom, info.shotTo, info.shotLook }) Assert.IsNotNull(t);
                Assert.IsNotNull(info.courtLight); Assert.IsNotNull(info.boardNames);
                var at = info.seats.Select(t => info.transform.InverseTransformPoint(t.position)).ToArray();
                for (int i = 0; i < at.Length; i++)
                {
                    Assert.IsFalse(Mathf.Abs(at[i].x) < info.courtHalfX && Mathf.Abs(at[i].z) < info.courtHalfZ, $"seat {i} is on the court");
                    Assert.Greater(Vector3.Distance(at[i], info.transform.InverseTransformPoint(info.coach.position)), 1.5f, $"seat {i} is in the coach's way");
                    for (int k = 0; k < i; k++) Assert.Greater(Vector3.Distance(at[i], at[k]), 0.4f, $"seats {i} and {k}");
                }
                if (division < 2) return;
                Assert.AreEqual(info.seats.Length, info.seatStand.Length);
                Assert.IsNotNull(info.crowdMaterial);
                Assert.That(new[] { info.crowdSit.Length, info.crowdClap.Length, info.crowdCheer.Length }, Is.All.EqualTo(info.crowdSit.Length).And.GreaterThan(0));
                var host = new GameObject("CrowdTest");
                try
                {
                    var figures = CrowdFigures.Create(info, Enumerable.Range(0, pick.crowd).ToList(), host.transform);
                    Assert.AreEqual(pick.crowd, figures.Count);
                    long tris = host.GetComponentsInChildren<MeshFilter>().Sum(f => (long)f.sharedMesh.GetIndexCount(0) / 3);
                    int drawn = host.GetComponentsInChildren<MeshRenderer>().Length;
                    TestContext.WriteLine($"{scene}: {info.seats.Length} seats, {figures.Count} figures, {tris} triangles in {drawn} meshes");
                    Assert.LessOrEqual(tris, 200000); Assert.LessOrEqual(drawn, 15);
                }
                finally { Object.DestroyImmediate(host); }
            }
            finally { EditorSceneManager.ClosePreviewScene(open); }
        }
    }
}
