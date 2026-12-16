using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;

namespace Trainoro.Tests
{
    /// <summary>TECH-001…003: the Trainoro app's catalog, its ball physics, the training variety planners and faults.</summary>
    public class TechniqueTests
    {
        static TechniqueCatalog Cat => TechniqueCatalog.Load();
        static readonly TechniqueSettings S = new TechniqueSettings();

        // ---------------------------------------------------------------- Catalog (TECH-001)

        [Test]
        public void Catalog_HasTheAppsDrillsServesReceivesAndCues()
        {
            Assert.AreEqual(54, Cat.drills.Length);
            Assert.AreEqual(16, Cat.serves.Length);
            Assert.AreEqual(12, Cat.receives.Length);
            Assert.GreaterOrEqual(Cat.skillChecks.Length, 15);
            Assert.IsNotNull(Cat.Cue("kneeFlexRightLow"));
            Assert.Greater(Cat.drills.Count(d => d.AtTable && d.setup == "partner"), 15);
            Assert.Greater(Cat.drills.Count(d => d.AtTable && d.setup == "multiball" && d.strokes.Length > 0), 2);
            foreach (var r in Cat.receives)
                foreach (var s in r.answers) Assert.IsNotNull(Cat.Serve(s), $"{r.id} answers unknown serve {s}");
            foreach (var q in Cat.skillChecks)
                Assert.AreEqual(1, q.options.Count(o => o.outcome == "correct"), q.id);
        }

        [Test]
        public void Catalog_StrokeNamesMapToKinds()
        {
            Assert.AreEqual(StrokeKind.FhTopspin, TechniqueCatalog.KindOf("fhTopspin"));
            Assert.AreEqual(StrokeKind.BhPush, TechniqueCatalog.KindOf("bhPush"));
            Assert.AreEqual(StrokeKind.BhFlick, TechniqueCatalog.ReceiveStroke("rcv_bh_banana"));
            Assert.AreEqual(StrokeKind.FhTopspin, TechniqueCatalog.ReceiveStroke("rcv_fh_loop_backspin"));
            Assert.AreEqual(StrokeKind.FhPush, TechniqueCatalog.ReceiveStroke("rcv_fh_touch"));
        }

        // ---------------------------------------------------------------- Ball physics (TECH-001)

        static float SecondBounceY(float backspin)
        {
            // A short serve from the far end: bounces on its own half, then on the other.
            var b = BallPhysics.Aimed(0f, 0.05f, 0.15f, 0.6f, 0.35f, topspin: backspin);
            return BallPhysics.Landing(b, 2).y;
        }

        [Test]
        public void Physics_BackspinChecksShort_TopspinKicksForwardAndLow()
        {
            float none = SecondBounceY(0f), back = SecondBounceY(-50f), top = SecondBounceY(40f);
            Assert.Less(back, none, "backspin's second bounce is shorter");
            Assert.Greater(top, none, "topspin kicks forward");

            // After the bounce a topspin ball skids lower and faster forward than a backspin one.
            var t = BallPhysics.Aimed(0f, 0f, 0.3f, 2.0f, 0.5f, topspin: 40f);
            var k = BallPhysics.Aimed(0f, 0f, 0.3f, 2.0f, 0.5f, topspin: -40f);
            while (t.bounces == 0) t.Step(BallPhysics.MaxStep);
            while (k.bounces == 0) k.Step(BallPhysics.MaxStep);
            Assert.Greater(t.vy, k.vy);
        }

        [Test]
        public void Physics_AimedShotLandsWhereAimed_AndALowBallHitsTheNet()
        {
            var b = BallPhysics.Aimed(0f, 0f, 0.3f, 2.2f, 0.45f, topspin: 20f);
            var land = BallPhysics.Landing(b, 1);
            Assert.AreEqual(2.2f, land.y, 0.03f);
            Assert.IsFalse(land.net);

            var low = new BallPhysics { x = 0f, y = 1.1f, z = 0.10f, vy = 8f, vz = 0f };
            var r = BallPhysics.Landing(low, 1);
            Assert.IsTrue(r.net, "a ball under the net's height catches the net");
            Assert.Less(r.y, BallPhysics.TableLength / 2f, "and drops back on its own side");
        }

        [Test]
        public void Physics_SidespinMovesTheLanding()
        {
            var plain = BallPhysics.Landing(BallPhysics.Aimed(0f, 0f, 0.2f, 2f, 0.4f), 1);
            var side = BallPhysics.Landing(BallPhysics.Aimed(0f, 0f, 0.2f, 2f, 0.4f, sidespin: 30f), 1);
            Assert.Greater(UnityEngine.Mathf.Abs(side.x - plain.x), 0.03f);
        }

        // ---------------------------------------------------------------- Session planner (TECH-002)

        static TechniqueParticipant Person(SkillLevel l, uint seed, params FaultId[] faults)
        {
            var p = new TechniqueParticipant { level = l };
            foreach (var f in faults) p.faults.Add(f, 0.7f);
            SessionPlanner.Repertoire(Cat, l, l == SkillLevel.Advanced, new SimRandom(seed), p.serves);
            return p;
        }

        [Test]
        public void Sessions_VaryTheDrills_AndFitTheTable([Values(SkillLevel.Beginner, SkillLevel.Intermediate, SkillLevel.Advanced)] SkillLevel level)
        {
            var rng = new SimRandom(11u);
            var count = new Dictionary<string, int>();
            var recent = new List<string>();
            const int n = 500;
            for (int i = 0; i < n; i++)
            {
                var plan = SessionPlanner.Plan(Cat, S, rng, Person(level, (uint)i + 1), Person(level, (uint)i + 99), false, recent);
                Assert.AreEqual(BlockKind.Warmup, plan[0].kind);
                Assert.AreEqual(BlockKind.Game, plan[plan.Count - 1].kind);
                Assert.AreEqual(1f, plan.Sum(b => b.share), 1e-3f);
                foreach (var b in plan.Where(b => b.kind == BlockKind.Drill))
                {
                    Assert.AreEqual("partner", b.drill.setup);
                    Assert.LessOrEqual((int)b.drill.Level, (int)level + 1);
                    count[b.drill.id] = count.TryGetValue(b.drill.id, out int c) ? c + 1 : 1;
                    SessionPlanner.Remember(recent, b.drill.id, S.recentDrills);
                }
            }
            Assert.GreaterOrEqual(count.Count, 8, "many different drills");
            Assert.LessOrEqual(count.Values.Max(), n * 0.15f, "no drill takes more than 15 %");
        }

        [Test]
        public void Sessions_RobotTablesPlayMultiball_AndCoachesPickTheDrillForTheFault()
        {
            var rng = new SimRandom(5u);
            var robot = SessionPlanner.Plan(Cat, S, rng, Person(SkillLevel.Intermediate, 1), null, true, null);
            Assert.AreEqual(1, robot.Count);
            Assert.AreEqual("multiball", robot[0].drill.setup);

            var p = Person(SkillLevel.Intermediate, 2, FaultId.ClosedFace);
            var coached = SessionPlanner.Plan(Cat, S, rng, p, Person(SkillLevel.Intermediate, 3), false, null, FaultId.ClosedFace);
            var first = coached.First(b => b.kind == BlockKind.Drill).drill;
            Assert.IsTrue(first.HasFocus("push") || first.HasFocus("ballControl"), first.id);
            Assert.AreEqual(2, coached.Count(b => b.kind == BlockKind.Drill));
        }

        [Test]
        public void Neglect_GrowsWithTimeSinceADrillWasDone()
        {
            var recent = new List<string> { "a", "b", "c" };
            Assert.AreEqual(1f, SessionPlanner.Neglect("c", recent, S), 1e-4f);
            Assert.Greater(SessionPlanner.Neglect("a", recent, S), SessionPlanner.Neglect("b", recent, S));
            Assert.AreEqual(S.neglectCap, SessionPlanner.Neglect("never", recent, S));
        }

        // ---------------------------------------------------------------- Rally planner (TECH-002)

        static RallyPlanner Rally(BlockKind kind, SkillLevel level, uint seed, DrillData drill = null, params FaultId[] faults) =>
            new RallyPlanner(Cat, S, seed)
            {
                A = Person(level, seed, faults), B = Person(level, seed + 7),
                Block = new SessionBlock { kind = kind, drill = drill, share = 1f },
            };

        [Test]
        public void Serves_VaryNeverThreeInARow_AndReceivesAnswerTheServe()
        {
            var r = Rally(BlockKind.ServeReceive, SkillLevel.Advanced, 3);
            Assert.GreaterOrEqual(r.A.serves.Count, 4);
            var seen = new HashSet<string>();
            string p1 = null, p2 = null;
            int good = 0, receives = 0;
            var answers = new List<ReceiveData>();
            for (int i = 0; i < 400; i++)
            {
                var s = r.Serve(true);
                Assert.IsFalse(s.serveId == p1 && s.serveId == p2, "same serve three times in a row");
                p2 = p1; p1 = s.serveId;
                seen.Add(s.serveId);
                if (s.outcome != ShotOutcome.In) continue;
                var rcv = r.Next();
                receives++;
                Cat.ReceivesFor(s.serveId, answers);
                if (answers.Count == 0) { receives--; continue; } // no catalog answer: a normal rally reply
                if (rcv.receiveId == null) continue;
                Assert.IsTrue(answers.Any(a => a.id == rcv.receiveId), $"{rcv.receiveId} doesn't answer {s.serveId}");
                good++;
            }
            Assert.GreaterOrEqual(seen.Count, 4, "several serves used");
            Assert.That(good / (float)receives, Is.InRange(0.85f, 0.99f), "advanced players mostly read the serve");
        }

        [Test]
        public void FreePlay_MixesManyStrokes_AndRalliesEnd()
        {
            var r = Rally(BlockKind.Game, SkillLevel.Intermediate, 9);
            var kinds = new HashSet<StrokeKind>();
            int rallies = 0, hits = 0;
            for (int i = 0; i < 300; i++)
            {
                var s = r.Serve(i % 2 == 0);
                rallies++;
                int guard = 0;
                while (s.outcome == ShotOutcome.In && guard++ < 200) { s = r.Next(); kinds.Add(s.kind); hits++; }
                Assert.Less(guard, 200, "a rally ends");
            }
            Assert.GreaterOrEqual(kinds.Count, 8, string.Join(",", kinds));
            Assert.That(hits / (float)rallies, Is.InRange(2f, 16f));
        }

        [Test]
        public void Drills_FollowTheAppsPattern_AndLandOnTheTable()
        {
            var drill = Cat.Drill("tt_b01_fh_drive_basics");
            var r = Rally(BlockKind.Drill, SkillLevel.Advanced, 4, drill);
            for (int i = 0; i < 50; i++)
            {
                var s = r.Serve(r.DrillServer() ?? true);
                int guard = 0;
                while (s.outcome == ShotOutcome.In && guard++ < 100)
                {
                    s = r.Next();
                    Assert.AreEqual(StrokeKind.FhDrive, s.kind);
                    if (s.outcome == ShotOutcome.In)
                    {
                        Assert.That(s.landX, Is.InRange(0f, 152.5f));
                        Assert.That(s.landY, Is.InRange(137f, 274f), "lands on the other half");
                    }
                }
            }
        }

        [Test]
        public void WarmUp_IsDrivesCrosscourt()
        {
            var r = Rally(BlockKind.Warmup, SkillLevel.Intermediate, 8);
            for (int i = 0; i < 50; i++)
            {
                var s = r.Serve(i % 2 == 0);
                while (s.outcome == ShotOutcome.In)
                {
                    s = r.Next();
                    Assert.IsTrue(s.kind == StrokeKind.FhDrive || s.kind == StrokeKind.BhDrive, s.kind.ToString());
                    if (s.outcome == ShotOutcome.In) Assert.IsTrue(s.landX < 45f || s.landX > 105f, "crosscourt to a wing");
                }
            }
        }

        [Test]
        public void MatchRallies_EndWithinMaxHits()
        {
            var r = Rally(BlockKind.Game, SkillLevel.Advanced, 6);
            r.MaxHits = 3;
            for (int i = 0; i < 100; i++)
            {
                var s = r.Serve(true);
                while (s.outcome == ShotOutcome.In) s = r.Next();
                Assert.LessOrEqual(r.Hits, 3);
            }
        }

        [Test]
        public void Faults_CauseErrors_AndADemonstratorNeverMisses()
        {
            float Errors(FaultId[] faults, bool flawless)
            {
                var r = Rally(BlockKind.Game, SkillLevel.Intermediate, 21, null, faults);
                if (flawless) r.Flawless = r.A;
                int caused = 0, shots = 0;
                for (int i = 0; i < 1000; i++)
                {
                    var s = r.Serve(false);
                    while (s.outcome == ShotOutcome.In)
                    {
                        s = r.Next();
                        if (!s.byA) continue;
                        shots++;
                        if (s.outcome != ShotOutcome.In) caused++;
                    }
                }
                return caused / (float)shots;
            }
            float clean = Errors(new FaultId[0], false), faulty = Errors(new[] { FaultId.StraightLegs, FaultId.LateContact }, false);
            Assert.Greater(faulty, clean * 1.5f, $"error rate with faults: {faulty:P1}, clean: {clean:P1}");
            Assert.AreEqual(0f, Errors(new[] { FaultId.StraightLegs }, true));
        }

        // ---------------------------------------------------------------- Faults (TECH-003)

        [Test]
        public void Faults_SlowTraining_FixingRemovesThem_AndReportsDiagnose()
        {
            var f = new PlayerFaults();
            Assert.AreEqual(1f, f.GainFactor(S.gainLossPerFault, S.gainFloor));
            f.Add(FaultId.StiffArm, 0.8f); f.Add(FaultId.Upright, 0.5f);
            Assert.AreEqual(1f - 0.12f * 1.3f, f.GainFactor(S.gainLossPerFault, S.gainFloor), 1e-4f);
            f.Add(FaultId.LowToss, 1f); f.Add(FaultId.LateContact, 1f); f.Add(FaultId.ArmOnly, 1f);
            Assert.AreEqual(S.gainFloor, f.GainFactor(S.gainLossPerFault, S.gainFloor), 1e-4f);

            Assert.AreEqual(0.3f, f.Reduce(FaultId.StiffArm, 0.5f), 1e-4f);
            Assert.AreEqual(0f, f.Reduce(FaultId.StiffArm, 0.5f));
            Assert.AreEqual(0f, f.Strength(FaultId.StiffArm));

            var rep = new TechniqueReport();
            var p = new PlayerFaults(); p.Add(FaultId.ClosedFace, 0.6f);
            Assert.IsFalse(rep.Diagnose(p, S.diagnoseEvidence, out _));
            rep.Record(StrokeKind.FhPush, ShotOutcome.In, p, null);
            rep.Record(StrokeKind.FhDrive, ShotOutcome.In, p, null); // not a push: no evidence
            rep.Record(StrokeKind.BhPush, ShotOutcome.Net, p, FaultId.ClosedFace);
            Assert.IsTrue(rep.Diagnose(p, S.diagnoseEvidence, out var found));
            Assert.AreEqual(FaultId.ClosedFace, found);
            StringAssert.Contains("BH push 0/1 in (1 net)", rep.Summary());
        }

        [Test]
        public void Faults_RollSeeded_FewerForBetterPlayers()
        {
            int Total(float skill)
            {
                int n = 0;
                for (int id = 1; id <= 200; id++) { var f = new PlayerFaults(); TechniqueFaults.Roll(f, id, skill); n += f.Count; }
                return n;
            }
            Assert.Greater(Total(15f), Total(80f));
            var a = new PlayerFaults(); var b = new PlayerFaults();
            TechniqueFaults.Roll(a, 42, 30f); TechniqueFaults.Roll(b, 42, 30f);
            CollectionAssert.AreEqual(a.list, b.list);
            Assert.AreEqual(TechniqueFaults.All.Length, System.Enum.GetValues(typeof(FaultId)).Length);
            for (int i = 0; i < TechniqueFaults.All.Length; i++) Assert.AreEqual((FaultId)i, TechniqueFaults.All[i].id);
        }

        [Test]
        public void PerformanceCoach_WearsDownTheStrongestFault_AndFaultsSlowTraining()
        {
            using (var data = new TestData())
            {
                var sim = new ClubSimulation(100000, data.Find, new ClubSettings(), 7u);
                sim.AddFacility(data.Facility(2, 10, 1));
                sim.EnsureStarted();
                Assert.IsTrue(sim.TrySignPlayer(sim.Club.PlayerCandidates[0].Id, out _));
                var p = sim.Club.Players[0];
                p.Faults.list.Clear();
                p.Faults.Add(FaultId.LateContact, 0.8f);
                float faulty = sim.Club.DailyGain(p, 1f);
                p.Faults.list.Clear();
                Assert.Greater(sim.Club.DailyGain(p, 1f), faulty, "faults slow training");
                p.Faults.Add(FaultId.LateContact, 0.8f);

                sim.AdvanceDay();
                Assert.AreEqual(0.8f, p.Faults.Strength(FaultId.LateContact), 1e-4f, "no coach, no change (no habit roll hit)");
                var coach = sim.Club.CoachCandidates.First(c => c.Role == CoachRole.Performance);
                Assert.IsTrue(sim.TryHireCoach(coach.Id, out _));
                for (int i = 0; i < 5; i++) sim.AdvanceDay();
                Assert.Less(p.Faults.Strength(FaultId.LateContact), 0.8f - 0.04f * coach.Stars * 0.9f);
            }
        }

        [Test]
        public void SquadFaults_AreSaved_AndOldSavesRollThemOnce()
        {
            using (var data = new TestData())
            {
                var sim = new ClubSimulation(100000, data.Find, new ClubSettings(), 7u);
                sim.AddFacility(data.Facility(2, 10, 1));
                sim.EnsureStarted();
                Assert.IsTrue(sim.TrySignPlayer(sim.Club.PlayerCandidates[0].Id, out _));
                var p = sim.Club.Players[0];
                p.Faults.list.Clear();
                p.Faults.Add(FaultId.OpenFace, 0.55f);
                p.RecentDrills.Add("tt_b01_fh_drive_basics");

                var save = sim.CreateSaveData();
                string json = SaveService.ToJson(save);
                Assert.IsTrue(SaveService.TryFromJson(json, out var loaded, out string error), error);
                var copy = new ClubSimulation(0, data.Find, new ClubSettings(), 1u);
                copy.AddFacility(data.Facility(1, 0, 1));
                CollectionAssert.IsEmpty(copy.Restore(loaded));
                var q = copy.Club.Players[0];
                Assert.AreEqual(1, q.Faults.Count);
                Assert.AreEqual(0.55f, q.Faults.Strength(FaultId.OpenFace), 1e-4f);
                CollectionAssert.AreEqual(new[] { "tt_b01_fh_drive_basics" }, q.RecentDrills);

                // A save from before faults: rolled on load, the same each time.
                Assert.IsTrue(SaveService.TryFromJson(json.Replace("\"faultsRolled\": true", "\"faultsRolled\": false").Replace("\"faultsRolled\":true", "\"faultsRolled\":false"), out var old, out error), error);
                var c2 = new ClubSimulation(0, data.Find, new ClubSettings(), 1u);
                c2.AddFacility(data.Facility(1, 0, 1));
                CollectionAssert.IsEmpty(c2.Restore(old));
                var expected = new PlayerFaults();
                TechniqueFaults.Roll(expected, p.Id, c2.Club.Players[0].Skill);
                CollectionAssert.AreEqual(expected.list, c2.Club.Players[0].Faults.list);
            }
        }

        [Test]
        public void Anim005_EveryServeHasAServeClip_AndStrokeStatesAreDistinct()
        {
            var own = new System.Collections.Generic.HashSet<int>();
            foreach (var srv in Cat.serves)
            {
                int st = CharacterKit.ServeState(srv.id);
                Assert.IsTrue(CharacterKit.IsServeState(st), srv.id);
                Assert.IsFalse(CharacterKit.IsStrokeState(st), srv.id);
                if (st != CharacterKit.Serve) own.Add(st);
            }
            Assert.AreEqual(6, own.Count, "all 6 ANIM-005 serve clips are used");
            Assert.AreEqual(CharacterKit.HighTossServe, CharacterKit.ServeState("srv_fh_high_toss"));
            Assert.AreEqual(CharacterKit.Serve, CharacterKit.ServeState(null));
            var strokes = new System.Collections.Generic.HashSet<int>();
            foreach (StrokeKind k in System.Enum.GetValues(typeof(StrokeKind)))
            {
                if (k == StrokeKind.Serve || k == StrokeKind.Feed) continue;
                Assert.IsTrue(strokes.Add(CharacterKit.StrokeState(k)), k.ToString());
                Assert.IsTrue(CharacterKit.IsStrokeState(CharacterKit.StrokeState(k)), k.ToString());
            }
        }
    }
}
