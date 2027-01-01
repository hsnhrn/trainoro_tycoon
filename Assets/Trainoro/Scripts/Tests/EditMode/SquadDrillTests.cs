using System.Linq;
using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>PLAY-002: training with a squad player: the drills, what they are worth, once a day, and the save.</summary>
    public class SquadDrillTests
    {
        static readonly PlaySettings S = new PlaySettings();
        static readonly DrillKind[] Kinds = { DrillKind.Rally, DrillKind.Targets, DrillKind.HardBalls };
        static readonly DrillKind[] Focused = { DrillKind.ForehandRally, DrillKind.BackhandRally, DrillKind.ServeAccuracy, DrillKind.Footwork, DrillKind.Reflexes }; // TRAIN-001

        /// <summary>Plays a drill with swipes that scatter by <paramref name="scatter"/> seconds, some forgotten.</summary>
        static SquadDrill Session(DrillKind kind, float playerSkill, SimRandom rng, float scatter, float forget, float aim, out float seconds)
        {
            var d = new SquadDrill(kind, S);
            var g = d.NewRally(S, rng.NextUInt(), playerSkill);
            seconds = 0f;
            while (!d.Over)
            {
                seconds += 3.2f;
                Swipe Pick() => new Swipe { aim = rng.NextFloat() < aim && g.Bonus != BonusTarget.None ? g.BonusSide : rng.Range(-0.6f, 0.6f), power = rng.Range(0.1f, 0.7f) };
                if (kind == DrillKind.ServeAccuracy)
                {
                    Assert.AreEqual(BonusTarget.Flames, g.Bonus, "a star for every serve");
                    float off = (rng.NextFloat() + rng.NextFloat() + rng.NextFloat() - 1.5f) * 2f * (1.15f - aim);
                    var serve = g.ServeByYou(new Swipe { aim = Mathf.Clamp(g.ServeStar + off * 0.62f, -1f, 1f), power = 0.4f });
                    Assert.IsFalse(serve.reached);
                    d.Struck(true, serve.hit != BonusTarget.None, 1); g.Point(true); d.RallyEnded(false); g.NextServeStar();
                    seconds += 0.7f;
                    continue;
                }
                var b = g.ServeByYou(Pick());
                float used = S.startFlight;
                bool missed = false;
                while (!d.Over)
                {
                    seconds += b.seconds;
                    Assert.IsTrue(b.reached, "a squad player gets every ball");
                    b = g.ByThem();
                    Assert.AreEqual(ShotOutcome.In, b.outcome);
                    Assert.AreEqual(kind == DrillKind.HardBalls, b.hard);
                    Assert.AreEqual(kind != DrillKind.Rally && kind != DrillKind.HardBalls && kind != DrillKind.Reflexes, g.Bonus != BonusTarget.None);
                    if (kind == DrillKind.ForehandRally) Assert.IsTrue(SwipeRally.Forehand(-b.target) && g.BonusSide == -1);
                    if (kind == DrillKind.BackhandRally) Assert.IsTrue(!SwipeRally.Forehand(-b.target) && g.BonusSide == 1);
                    seconds += b.seconds;
                    float quick = S.startFlight / b.seconds;
                    float e = S.bestMoment + scatter * quick * (rng.NextFloat() + rng.NextFloat() + rng.NextFloat() - 1.5f) * 2f + (used - b.seconds) * 0.25f;
                    used = b.seconds;
                    if (rng.NextFloat() < forget * quick || e > g.LateLimit) { missed = true; break; }
                    b = g.ByYou(Pick(), g.Judge(e));
                    d.Struck(b.outcome == ShotOutcome.In, b.hit != BonusTarget.None, g.Length, !b.soft);
                    if (b.outcome != ShotOutcome.In) break;
                }
                d.RallyEnded(missed);
                g.Point(false);
            }
            return d;
        }

        static float Stars(DrillKind kind, int who, float playerSkill, out float seconds)
        {
            var rng = new SimRandom(11);
            float scatter = new[] { 0.16f, 0.12f, 0.08f }[who], forget = new[] { 0.1f, 0.05f, 0.02f }[who], aim = new[] { 0.45f, 0.7f, 0.92f }[who];
            float stars = 0f; seconds = 0f;
            const int n = 1000;
            for (int i = 0; i < n; i++) { stars += Session(kind, playerSkill, rng, scatter, forget, aim, out float s).Stars / (float)n; seconds += s / n; }
            return stars;
        }

        [Test]
        public void BeginnersGetAStar_GoodPlayersThree_InAboutAMinute()
        {
            var wrong = new System.Collections.Generic.List<string>(); // all drills are reported, then judged
            void Check(float v, float lo, float hi, string what) { if (v < lo || v > hi) wrong.Add($"{what} {v:0.00}, not {lo}-{hi}"); }
            foreach (var kind in Kinds.Concat(Focused))
            {
                var got = new float[3];
                for (int who = 0; who < 3; who++)
                {
                    got[who] = Stars(kind, who, 45f, out float t);
                    float strong = Stars(kind, who, 95f, out _);
                    TestContext.WriteLine($"{kind} {new[] { "beginner", "average", "good" }[who]}: {got[who]:0.0} stars, {t:0} s; with a top player {strong:0.0}");
                    Check(strong, 0f, got[who] + 0.05f, $"{kind}: a better player is harder to train with");
                    Check(t, 8f, 75f, $"{kind} seconds");
                }
                Check(got[0], 0.5f, 1.6f, $"{kind} beginner");
                Check(got[1], 1.3f, 2.5f, $"{kind} average");
                Check(got[2], 2.3f, 3f, $"{kind} good");
            }
            CollectionAssert.IsEmpty(wrong);
        }

        /// <summary>Somebody who swipes every so many seconds without looking: the first swipe at a ball counts.</summary>
        static float BlindStars(DrillKind kind, float every, float playerSkill)
        {
            var rng = new SimRandom(5); float stars = 0f; const int n = 400;
            for (int i = 0; i < n; i++)
            {
                var d = new SquadDrill(kind, S); var g = d.NewRally(S, rng.NextUInt(), playerSkill);
                while (!d.Over)
                {
                    g.ServeByYou(new Swipe()); bool missed = false;
                    while (!d.Over)
                    {
                        var b = g.ByThem();
                        float e = rng.NextFloat() * every - b.seconds;
                        if (e > g.LateLimit) { missed = true; break; }
                        b = g.ByYou(new Swipe { aim = rng.Range(-0.6f, 0.6f), power = 0.5f }, g.Judge(e));
                        d.Struck(b.outcome == ShotOutcome.In, b.hit != BonusTarget.None, g.Length, !b.soft);
                        if (b.outcome != ShotOutcome.In) break;
                    }
                    d.RallyEnded(missed); g.Point(false);
                }
                stars += d.Stars / (float)n;
            }
            return stars;
        }

        [Test]
        public void Reflexes_SwipingBlindly_BringsNextToNothing()
        {
            // Fast: hardly a star. About once a ball is a beginner's rhythm, so it may bring a beginner's star, never more.
            float fast = 0f, worst = 0f;
            foreach (float skill in new[] { 20f, 45f, 75f, 95f })
                foreach (float every in new[] { 0.2f, 0.25f, 0.3f, 0.35f, 0.5f, 0.7f, 0.9f, 1.1f })
                {
                    float got = BlindStars(DrillKind.Reflexes, every, skill); worst = Mathf.Max(worst, got); if (every <= 0.35f) fast = Mathf.Max(fast, got);
                    TestContext.WriteLine($"player {skill}, a swipe every {every:0.00} s: {got:0.00} stars");
                }
            Assert.Less(fast, 0.4f); Assert.Less(worst, 1.5f);
            var d = new SquadDrill(DrillKind.Reflexes, S);
            d.Struck(true, false, 1, false); Assert.AreEqual(0, d.Score, "too early: it goes over, but doesn't count");
            d.Struck(true, false, 2); Assert.AreEqual(1, d.Score); Assert.AreEqual(S.drillReflexes.balls - 2, d.Left);
        }

        [Test]
        public void ADrillCountsItsOwnThing_AndEndsWhenDone()
        {
            var rr = S.drillRally;
            var r = new SquadDrill(DrillKind.Rally, S);
            r.Struck(true, false, rr.star1); r.RallyEnded(true);
            r.Struck(true, false, 3); r.RallyEnded(true);
            Assert.AreEqual(rr.star1, r.Score); Assert.AreEqual(rr.balls - 2, r.Left); Assert.IsFalse(r.Over);
            r.Struck(true, false, rr.star2); r.Struck(false, false, rr.star3); r.RallyEnded(false);
            Assert.IsTrue(r.Over); Assert.AreEqual(2, r.Stars, "a ball that didn't go over is no hit");
            r.Struck(true, false, rr.star3);
            Assert.AreEqual(rr.star2, r.Score, "over is over");

            var t = new SquadDrill(DrillKind.Targets, S);
            for (int i = 0; i < 6; i++) t.Struck(true, i < 5, 1);
            t.RallyEnded(true);  // a ball missed
            t.RallyEnded(false); // your error was counted when you hit it
            Assert.AreEqual(5, t.Score); Assert.AreEqual(S.drillTargets.balls - 7, t.Left); Assert.AreEqual(1, t.Stars);

            var h = new SquadDrill(DrillKind.HardBalls, S);
            for (int i = 0; i < S.drillHard.star3; i++) { Assert.IsFalse(h.Over); h.Struck(true, false, i); }
            Assert.IsTrue(h.Over, "three stars are reached"); Assert.AreEqual(3, h.Stars);
        }

        [Test]
        public void ARallyOnTheLitSide_CountsTheBallsOntoTheStar()
        {
            var d = new SquadDrill(DrillKind.ForehandRally, S);
            for (int i = 0; i < 5; i++) d.Struck(true, true, i);
            d.Struck(true, false, 6);
            Assert.AreEqual(5, d.Score, "a ball beside it doesn't count"); Assert.AreEqual(S.drillSide.balls, d.Left);
            d.RallyEnded(true);
            for (int i = 0; i < 2; i++) { d.Struck(true, true, i); d.Struck(false, false, 1); d.RallyEnded(false); }
            Assert.AreEqual(5, d.Score); Assert.IsTrue(d.Over); Assert.AreEqual(1, d.Stars);
        }

        [Test]
        public void Footwork_GoesLeftAndRightInTurn_AndEveryAttributeHasADrill()
        {
            var g = new SquadDrill(DrillKind.Footwork, S).NewRally(S, 3u, 50f);
            g.ServeByYou(new Swipe());
            int last = 0;
            for (int i = 0; i < 8; i++)
            {
                var b = g.ByThem(); int side = b.target < 0f ? 1 : -1;
                Assert.AreNotEqual(last, side); Assert.AreEqual(side, g.BonusSide); last = side;
                g.ByYou(new Swipe { aim = side }, HitTiming.Good);
            }
            for (int i = 0; i < Attributes.Count; i++) Assert.AreNotEqual(DrillKind.None, AttributeDrills.For((PlayerAttribute)i));
        }

        /// <summary>PLAY-003: alone with the ball machine. Every ball is fed; a long rally counts your own hits in a row.</summary>
        static SquadDrill MachineSession(DrillKind kind, SimRandom rng, float scatter, float forget, float aim)
        {
            var d = SquadDrill.WithMachine(kind, S);
            var g = d.NewRally(S, rng.NextUInt(), S.machineSkill);
            int streak = 0; float used = S.startFlight, first = 0f;
            while (!d.Over)
            {
                bool fresh = kind != DrillKind.Rally || streak == 0;
                var b = g.Feed(fresh);
                Assert.AreEqual(ShotOutcome.In, b.outcome, "the machine never misses");
                Assert.AreEqual(kind == DrillKind.HardBalls, b.hard);
                Assert.AreEqual(kind == DrillKind.Targets, g.Bonus != BonusTarget.None);
                if (fresh) first = b.seconds; else if (streak > 3) Assert.LessOrEqual(b.seconds, first * 1.3f, "it gets faster, never much slower");
                float quick = S.startFlight / b.seconds;
                float e = S.bestMoment + scatter * quick * (rng.NextFloat() + rng.NextFloat() + rng.NextFloat() - 1.5f) * 2f + (used - b.seconds) * 0.25f;
                used = b.seconds;
                if (rng.NextFloat() < forget * quick || e > g.LateLimit) { streak = 0; d.RallyEnded(true); continue; }
                var hit = g.ByYou(new Swipe { aim = rng.NextFloat() < aim && g.Bonus != BonusTarget.None ? g.BonusSide : rng.Range(-0.6f, 0.6f), power = rng.Range(0.1f, 0.7f) }, g.Judge(e));
                bool over = hit.outcome == ShotOutcome.In;
                if (over) streak++;
                d.Struck(over, hit.hit != BonusTarget.None, streak);
                if (!over) { streak = 0; d.RallyEnded(false); }
            }
            return d;
        }

        [Test]
        public void BallMachine_BeginnersGetAStar_GoodPlayersThree()
        {
            foreach (var kind in Kinds)
            {
                var got = new float[3];
                for (int who = 0; who < 3; who++)
                {
                    var rng = new SimRandom(11);
                    for (int i = 0; i < 1000; i++)
                        got[who] += MachineSession(kind, rng, new[] { 0.16f, 0.12f, 0.08f }[who], new[] { 0.1f, 0.05f, 0.02f }[who], new[] { 0.45f, 0.7f, 0.92f }[who]).Stars / 1000f;
                }
                TestContext.WriteLine($"{kind}: beginner {got[0]:0.0}, average {got[1]:0.0}, good {got[2]:0.0} stars");
                Assert.That(got[0], Is.InRange(0.5f, 1.8f), $"{kind} beginner");
                Assert.That(got[1], Is.InRange(1.3f, 2.6f), $"{kind} average");
                Assert.That(got[2], Is.InRange(2.2f, 3f), $"{kind} good");
            }
        }

        // ---------------------------------------------------------------- What it brings

        TestData _data;
        [SetUp] public void SetUp() => _data = new TestData();
        [TearDown] public void TearDown() => _data.Dispose();

        ClubSimulation ClubWithPlayer(out ClubPlayer p)
        {
            var sim = new ClubSimulation(100000, _data.Find, new ClubSettings(), 7u);
            sim.AddFacility(_data.Facility(1, 3, 1));
            sim.EnsureStarted();
            Assert.IsTrue(sim.TrySignPlayer(sim.Club.PlayerCandidates[0].Id, out string reason), reason);
            p = sim.Club.Players[0];
            p.Age = 20; p.Skill = 40f; p.Potential = 80; p.BirthDay = (sim.Day + 300) % 365;
            return sim;
        }

        [Test]
        public void ASession_BringsSkillPerStar_OnceADay()
        {
            var sim = ClubWithPlayer(out var p);
            float morale = p.Morale, fresh = p.Freshness, quality = sim.MainFacility.TrainingQuality;
            float expected = sim.Club.SessionGain(p, 3, quality);
            Assert.AreEqual(3f * sim.Club.SessionGain(p, 1, quality), expected, 1e-4);
            Assert.IsTrue(sim.TryTrainWithPlayer(p.Id, 3, out float gained, out string why), why);
            Assert.AreEqual(expected, gained, 1e-3);
            Assert.AreEqual(40f + expected, p.Skill, 1e-3);
            Assert.Greater(p.Morale, morale); Assert.Less(p.Freshness, fresh);
            Assert.IsFalse(sim.TryTrainWithPlayer(p.Id, 3, out gained, out why));
            StringAssert.Contains("tomorrow", why); Assert.AreEqual(0f, gained);
            sim.AdvanceDay();
            float before = p.Skill;
            Assert.IsTrue(sim.TryTrainWithPlayer(p.Id, 0, out gained, out why), why);
            Assert.AreEqual(before, p.Skill, "no star, no skill");
        }

        [Test]
        public void ASessionForOneAttribute_RaisesThatOne_SharesTheDay_AndBringsLessEachTime()
        {
            var sim = ClubWithPlayer(out var p); sim.Club.AttributesEnabled = true;
            var a = PlayerAttribute.Backhand; var old = Athlete.Of(p);
            float one = sim.FocusGain(p, a, 1), three = sim.FocusGain(p, a, 3);
            Assert.Greater(one, 0.05f); Assert.AreEqual(3f * one, three, 0.02f);
            Assert.Less(three * Attributes.Weight(a), sim.Club.SessionGain(p, 3, sim.MainFacility.TrainingQuality), "all of them together brings more overall");
            Assert.IsTrue(sim.TryTrainWithPlayer(p.Id, 3, out float gained, out string why, a), why);
            var now = Athlete.Of(p);
            Assert.AreEqual(three, gained, 1e-3f); Assert.AreEqual(old[a] + gained, now[a], 1e-2f); Assert.AreEqual(old[PlayerAttribute.Serve], now[PlayerAttribute.Serve], 0.05f);
            Assert.IsFalse(sim.TryTrainWithPlayer(p.Id, 3, out _, out _), "one session a day, either kind");
            Assert.AreEqual(TrainingMethod.You, p.Log.entries.Last().method); Assert.AreEqual((int)a, p.Log.entries.Last().attribute);
            Assert.AreEqual(0.8f * three, sim.FocusGain(p, a, 3), 0.1f * three);
            sim.AdvanceDay(); float skill = p.Skill;
            Assert.IsTrue(sim.TryTrainWithPlayer(p.Id, 0, out gained, out why, a), why);
            Assert.AreEqual(0f, gained); Assert.AreEqual(skill, p.Skill);
        }

        [Test]
        public void ASession_NeverPassesThePotential_AndNeedsAFreshPlayer()
        {
            var sim = ClubWithPlayer(out var p);
            p.Skill = 79.999f;
            Assert.IsTrue(sim.TryTrainWithPlayer(p.Id, 3, out _, out _));
            Assert.LessOrEqual(p.Skill, 80f);
            sim.AdvanceDay();
            p.Skill = 85f; // past it (an older player whose potential fell)
            Assert.IsTrue(sim.TryTrainWithPlayer(p.Id, 3, out float gained, out _));
            Assert.AreEqual(0f, gained); Assert.AreEqual(85f, p.Skill);
            sim.AdvanceDay();
            p.Freshness = 10f;
            Assert.IsFalse(sim.TryTrainWithPlayer(p.Id, 3, out _, out string why));
            StringAssert.Contains("tired", why);
        }

        [Test]
        public void TheSessionDay_IsSaved_AndOldSavesCanTrain()
        {
            var sim = ClubWithPlayer(out var p);
            Assert.IsTrue(sim.TryTrainWithPlayer(p.Id, 1, out _, out _));
            string json = SaveService.ToJson(sim.CreateSaveData());
            Assert.IsFalse(CanTrain(json), "still today after loading");
            Assert.IsTrue(CanTrain(System.Text.RegularExpressions.Regex.Replace(json, "\"lastSessionDay\": *-?[0-9]+,?", "")), "a save from before");
        }

        bool CanTrain(string json)
        {
            Assert.IsTrue(SaveService.TryFromJson(json, out var data, out string error), error);
            var copy = new ClubSimulation(0, _data.Find, new ClubSettings(), 1u);
            copy.AddFacility(_data.Facility(1, 0, 1));
            CollectionAssert.IsEmpty(copy.Restore(data));
            return copy.Club.CanTrainWith(copy.Club.Players[0], copy.Day, out _);
        }

        [Test]
        public void ThreeMonthsOfSessions_IsAtMostThreeTimesAsFast()
        {
            float Gain(int stars, out float fresh)
            {
                var sim = ClubWithPlayer(out var p);
                p.ContractEndDay = 9999;
                float sum = 0f; fresh = 0f;
                for (int i = 0; i < 90; i++)
                {
                    if (stars > 0) Assert.IsTrue(sim.TryTrainWithPlayer(p.Id, stars, out _, out string why), why);
                    sim.AdvanceDay();
                    sum = p.Skill - 40f; fresh = p.Freshness;
                    p.QuitDay = -1;
                }
                return sum;
            }
            float none = Gain(0, out float f0);
            for (int stars = 1; stars <= 3; stars++)
            {
                float got = Gain(stars, out float f);
                TestContext.WriteLine($"{stars} stars every day, 90 days: +{got:0.0} instead of +{none:0.0} skill ({got / none:0.00} times), freshness {f:0} instead of {f0:0}");
                Assert.That(got / none, Is.InRange(1.15f, 3.1f));
                Assert.Greater(f, 35f, "a daily session must not wear a player out");
            }
        }
    }
}
