using System.Collections.Generic;
using NUnit.Framework;
using Trainoro.Simulation;

namespace Trainoro.Tests
{
    /// <summary>TECH-005: player questions and the table check: four different answers, exactly one right.</summary>
    public class CoachQuestionTests
    {
        static TechniqueCatalog Cat => TechniqueCatalog.Load();

        static void AssertWellFormed(Mcq q, string what)
        {
            Assert.IsNotNull(q, what);
            Assert.IsFalse(string.IsNullOrEmpty(q.question), what);
            Assert.AreEqual(4, q.options.Length, what + ": " + q.question);
            int right = 0;
            var texts = new HashSet<string>();
            foreach (var o in q.options)
            {
                if (o.right) right++;
                Assert.IsFalse(string.IsNullOrEmpty(o.text), what);
                Assert.IsFalse(string.IsNullOrEmpty(o.explanation), what + ": " + o.text);
                Assert.IsTrue(texts.Add(o.text), $"{what}: answer twice: {o.text}");
            }
            Assert.AreEqual(1, right, what + ": " + q.question);
            Assert.AreEqual(q.options[q.Right].right, true);
        }

        [Test]
        public void PlayerQuestions_HaveFourAnswers_ExactlyOneRight_AndAllKindsAppear()
        {
            var kinds = new HashSet<McqKind>();
            var rightAt = new int[4];
            for (uint seed = 1; seed <= 600; seed++)
            {
                var q = CoachQuestions.PlayerQuestion(Cat, new SimRandom(seed * 2654435761u));
                AssertWellFormed(q, $"seed {seed} {q?.kind}");
                kinds.Add(q.kind);
                rightAt[q.Right]++;
            }
            CollectionAssert.IsSubsetOf(new[] { McqKind.SkillCheck, McqKind.ReturnServe, McqKind.ReadServe, McqKind.ServiceRule }, new List<McqKind>(kinds));
            foreach (int n in rightAt) Assert.Greater(n, 90, "the right answer is shuffled over all four places");
        }

        [Test]
        public void EverySkillCheck_UsesTheAppsWords_AndItsOneCorrectAnswer()
        {
            foreach (var sc in Cat.skillChecks)
            {
                Assert.AreNotEqual(sc.stimulus, Cat.SkillLabel(sc.stimulus), "label exported for " + sc.stimulus);
                foreach (var o in sc.options) Assert.AreNotEqual(o.technique, Cat.SkillLabel(o.technique), "label exported for " + o.technique);
            }
            for (uint seed = 1; seed <= 200; seed++)
            {
                var q = CoachQuestions.SkillCheck(Cat, new SimRandom(seed * 2654435761u));
                AssertWellFormed(q, "skill check " + seed);
            }
        }

        [Test]
        public void ReturnServe_RightAnswerAnswersTheServe_WrongOnesDoNot()
        {
            for (uint seed = 1; seed <= 300; seed++)
            {
                var q = CoachQuestions.ReturnServe(Cat, new SimRandom(seed * 2654435761u));
                AssertWellFormed(q, "return " + seed);
                var serve = System.Array.Find(Cat.serves, s => q.question.Contains(s.name.ToLowerInvariant() + " serve"));
                Assert.IsNotNull(serve, q.question);
                foreach (var o in q.options)
                {
                    var r = System.Array.Find(Cat.receives, x => x.name == o.text);
                    Assert.IsNotNull(r, o.text);
                    Assert.AreEqual(o.right, r.Answers(serve.id), $"{q.question} → {o.text}");
                }
            }
        }

        [Test]
        public void ServiceRules_AndReadServe_AreWellFormed()
        {
            for (uint seed = 1; seed <= 200; seed++)
            {
                AssertWellFormed(CoachQuestions.ServiceRule(new SimRandom(seed * 2654435761u)), "rule " + seed);
                var read = CoachQuestions.ReadServe(Cat, new SimRandom(seed * 2654435761u));
                if (read != null) AssertWellFormed(read, "read " + seed);
            }
        }

        [Test]
        public void TableCheck_EveryVisibleFault_HasWhatAndFixQuestions()
        {
            foreach (var f in TechniqueFaults.All)
            {
                if (f.look == FaultLook.None) continue;
                for (uint seed = 1; seed <= 20; seed++)
                {
                    var what = CoachQuestions.FaultWhat(f.id, "Kofi", new SimRandom(seed * 2654435761u));
                    AssertWellFormed(what, "what " + f.id);
                    Assert.AreEqual(f.problem, what.options[what.Right].text);
                    StringAssert.Contains("Kofi", what.question);
                    var fix = CoachQuestions.FaultFix(f.id, "Kofi", new SimRandom(seed * 2654435761u));
                    AssertWellFormed(fix, "fix " + f.id);
                    Assert.AreEqual(f.fix, fix.options[fix.Right].text);
                    Assert.AreEqual(f.id, fix.fault);
                }
            }
        }

        [Test]
        public void AdjustRacket_CoachStandsSoTheHandMeetsTheBlade_AndTurnsItRightBetweenGrabAndRelease()
        {
            var blade = new UnityEngine.Vector3(2f, 0.95f, 5f);
            foreach (var facing in new[] { UnityEngine.Vector3.forward, UnityEngine.Vector3.right, new UnityEngine.Vector3(-1f, 0f, 1f) })
            {
                var spot = CharacterKit.AdjustSpot(blade, facing, 0f);
                var rot = UnityEngine.Quaternion.LookRotation(facing.normalized, UnityEngine.Vector3.up);
                var hand = spot + rot * CharacterKit.AdjustTarget;
                Assert.Less(UnityEngine.Vector2.Distance(new UnityEngine.Vector2(hand.x, hand.z), new UnityEngine.Vector2(blade.x, blade.z)), 1e-4f, facing.ToString());
                Assert.AreEqual(0f, spot.y, 1e-5f);
            }
            Assert.AreEqual(1f, CharacterKit.AdjustFault(0.5f), 1e-5f);   // before the grab: the player's own angle
            Assert.AreEqual(1f, CharacterKit.AdjustFault(CharacterKit.AdjustGrab), 1e-5f);
            Assert.AreEqual(0f, CharacterKit.AdjustFault(CharacterKit.AdjustRelease), 1e-5f); // put right when let go
            Assert.AreEqual(0f, CharacterKit.AdjustFault(CharacterKit.AdjustSeconds), 1e-5f);
            float mid = CharacterKit.AdjustFault((CharacterKit.AdjustGrab + CharacterKit.AdjustRelease) / 2f);
            Assert.Greater(mid, 0.2f); Assert.Less(mid, 0.8f);
        }

        [Test]
        public void AdjustReach_PullsTheHandOntoTheBlade_OnlyAroundTheGrip()
        {
            Assert.AreEqual(0f, Trainoro.CharacterKit.AdjustReach(0f), 1e-4f);
            Assert.AreEqual(0f, Trainoro.CharacterKit.AdjustReach(Trainoro.CharacterKit.AdjustGrab - 0.31f), 1e-4f);
            Assert.AreEqual(1f, Trainoro.CharacterKit.AdjustReach(Trainoro.CharacterKit.AdjustGrab), 1e-4f);
            Assert.AreEqual(1f, Trainoro.CharacterKit.AdjustReach(1.3f), 1e-4f);
            Assert.AreEqual(1f, Trainoro.CharacterKit.AdjustReach(Trainoro.CharacterKit.AdjustRelease), 1e-4f);
            Assert.AreEqual(0f, Trainoro.CharacterKit.AdjustReach(Trainoro.CharacterKit.AdjustRelease + 0.31f), 1e-4f);
            Assert.AreEqual(0f, Trainoro.CharacterKit.AdjustReach(Trainoro.CharacterKit.AdjustSeconds), 1e-4f);
        }

        [Test]
        public void Gestures_PointAtTheFaultsArea_AndShowTheFix()
        {
            Assert.AreEqual(CharacterKit.PointLow, CharacterKit.PointFor(TechniqueFaults.AreaOf(FaultId.StraightLegs)));
            Assert.AreEqual(CharacterKit.PointMid, CharacterKit.PointFor(TechniqueFaults.AreaOf(FaultId.ClosedFace)));
            Assert.AreEqual(CharacterKit.PointHigh, CharacterKit.PointFor(TechniqueFaults.AreaOf(FaultId.Upright)));
            Assert.AreEqual(CharacterKit.ShowBlade, CharacterKit.ShowFor(FaultLook.FaceOpen));
            Assert.AreEqual(CharacterKit.ShowReady, CharacterKit.ShowFor(FaultLook.Recovery));
            Assert.AreEqual(CharacterKit.ShowToss, CharacterKit.ShowFor(FaultLook.Toss));
            int shown = 0;
            foreach (var f in TechniqueFaults.All) if (f.look != FaultLook.None && CharacterKit.ShowFor(f.look) != 0) shown++;
            Assert.GreaterOrEqual(shown, 10, "every visible fault but the free arm has a demonstration");
        }

        [Test]
        public void FaultHint_EveryVisibleFaultHasAnArea_AndTheCheckOffersThatAreasOtherFaultsFirst()
        {
            var byArea = new Dictionary<FaultArea, List<FaultDef>>();
            foreach (var f in TechniqueFaults.All)
            {
                var area = TechniqueFaults.AreaOf(f.id);
                Assert.AreEqual(f.look == FaultLook.None, area == FaultArea.None, f.id + " area");
                if (area == FaultArea.None) continue;
                Assert.IsNotEmpty(TechniqueFaults.AreaLabel(area));
                if (!byArea.TryGetValue(area, out var list)) byArea[area] = list = new List<FaultDef>();
                list.Add(f);
            }
            Assert.AreEqual(FaultArea.Racket, TechniqueFaults.AreaOf(FaultId.ClosedFace));
            Assert.AreEqual(FaultArea.LegsFeet, TechniqueFaults.AreaOf(FaultId.StraightLegs));
            foreach (var kv in byArea)
                foreach (var f in kv.Value)
                    for (uint seed = 1; seed <= 20; seed++)
                    {
                        var what = CoachQuestions.FaultWhat(f.id, "Kofi", new SimRandom(seed * 2654435761u));
                        int sameArea = 0;
                        foreach (var o in kv.Value)
                            if (o.id != f.id) foreach (var opt in what.options) if (opt.text == o.problem) sameArea++;
                        Assert.AreEqual(System.Math.Min(3, kv.Value.Count - 1), sameArea, f.id + " seed " + seed);
                    }
        }

        [Test]
        public void ManagerBoost_RightAnswerRaises_WrongLowers_NeverBelowZero()
        {
            using var data = new TestData();
            var sim = new ClubSimulation(10000, data.Find, new ClubSettings(), 5u);
            var hall = data.Facility(1, 10, 1);
            sim.AddFacility(hall);
            sim.EnsureStarted();
            float up = hall.AddManagerBoost(1f);
            Assert.AreEqual(1f, up, 1e-4f);
            Assert.AreEqual(0.5f, hall.LowerManagerBoost(0.5f), 1e-4f);
            Assert.AreEqual(0f, hall.LowerManagerBoost(5f), 1e-4f);
        }
    }
}
