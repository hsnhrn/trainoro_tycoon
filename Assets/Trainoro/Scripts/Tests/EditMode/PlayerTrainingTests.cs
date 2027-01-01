using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>TRAIN-001: exercises, lessons with a coach, coach fields and the training history.</summary>
    public class PlayerTrainingTests
    {
        TestData _data;
        [SetUp] public void SetUp() => _data = new TestData();
        [TearDown] public void TearDown() => _data.Dispose();

        ClubSimulation NewSim(int performance = 2, int club = 1, int stars = 3, uint seed = 5u)
        {
            var sim = new ClubSimulation(1000000, _data.Find, new ClubSettings(), seed) { ClubFurnisher = null };
            sim.AddFacility(new FacilityState("training_hall_1", _data.Hall, new HallLayout(TestData.GridWidth, TestData.GridDepth), 1, 3));
            sim.EnsureStarted();
            var d = sim.CreateSaveData();
            for (int i = 0; i < performance; i++) d.club.coaches.Add(new CoachSaveData { id = 500 + i, name = "P" + i, role = 1, stars = stars, wage = 1, contractEndDay = 9999 });
            for (int i = 0; i < club; i++) d.club.coaches.Add(new CoachSaveData { id = 600 + i, name = "C" + i, role = 0, stars = stars, wage = 1, contractEndDay = 9999 });
            for (int i = 0; i < 4; i++) d.club.players.Add(new PlayerSaveData { id = 900 + i, name = "Player " + i, age = 17, skill = 35, potential = 80, wage = 1, contractEndDay = 9999, careerSet = true, morale = 60f, birthDay = 300 });
            sim.Restore(d);
            sim.Club.AttributesEnabled = true;
            return sim;
        }

        static readonly TrainingExercise Counter = TrainingExercises.Get("bh_counter"), Flick = TrainingExercises.Get("bh_flick");

        [Test]
        public void EveryAttribute_HasFourExercises_WithARealDrill_AndAnEasyOne()
        {
            var cat = JsonUtility.FromJson<TechniqueCatalog>(Resources.Load<TextAsset>("Technique/coaching_catalog").text);
            Assert.AreEqual(52, TrainingExercises.All.Length);
            Assert.AreEqual(52, TrainingExercises.All.Select(e => e.Id).Distinct().Count());
            foreach (PlayerAttribute a in Enum.GetValues(typeof(PlayerAttribute)))
            {
                var l = TrainingExercises.For(a);
                Assert.AreEqual(4, l.Count, $"{a}");
                Assert.IsTrue(l.Any(e => e.Easy) && l.Any(e => !e.Easy));
                foreach (var e in l) { Assert.IsNotNull(cat.Drill(e.Drill), e.Id); Assert.That(e.Days, Is.InRange(1, 3)); Assert.That(e.Difficulty, Is.InRange(1, 3)); }
            }
        }

        [Test]
        public void Lesson_IsPaid_TakesItsDays_AndIsWrittenDown()
        {
            var sim = NewSim(); var p = sim.Club.Players[0]; var c = sim.Club.FindCoach(500);
            int cost = sim.Club.Training.Cost(p, Flick, c), money = sim.Ledger.Money;
            Assert.IsTrue(sim.TryStartLesson(p.Id, Flick.Id, c.Id, out string why), why);
            Assert.AreEqual(money - cost, sim.Ledger.Money);
            Assert.AreEqual(cost, -sim.Ledger.Finance.Open.Get(FinanceCategory.Training));
            Assert.IsFalse(sim.TryStartLesson(p.Id, Counter.Id, 501, out _), "one lesson at a time");
            Assert.IsFalse(sim.TryStartLesson(sim.Club.Players[1].Id, Flick.Id, c.Id, out _), "one player at a time");
            sim.AdvanceDay(); sim.AdvanceDay();
            Assert.IsNotNull(p.Lesson);
            sim.AdvanceDay();
            Assert.IsNull(p.Lesson);
            Assert.AreEqual(1, p.Log.sessions); Assert.AreEqual(cost, p.Log.invested);
            Assert.AreEqual(Flick.Id, p.Log.entries[0].exercise);
        }

        [Test]
        public void Lessons_SometimesBringNothing_AndNeverTakeAnythingAway()
        {
            int better = 0, nothing = 0;
            var sim = NewSim(4);
            for (int i = 0; i < 120; i++)
            {
                foreach (var p in sim.Club.Players.ToArray())
                {
                    p.Freshness = 80f;
                    var e = TrainingExercises.All[(i * 7 + p.Id) % 52];
                    var c = sim.Club.Training.CoachesFor(e).FirstOrDefault(x => sim.Club.Training.BusyWith(x) == null);
                    if (c != null && p.Lesson == null) sim.TryStartLesson(p.Id, e.Id, c.Id, out _);
                }
                sim.AdvanceDay();
            }
            foreach (var p in sim.Club.Players) foreach (var x in p.Log.entries)
            {
                Assert.GreaterOrEqual(x.Gain, 0f);
                if (x.Gain > 0f) better++; else nothing++;
                Assert.LessOrEqual(p.Skill, p.Potential);
            }
            Assert.Greater(nothing, 15); Assert.Greater(better, nothing);
        }

        [Test]
        public void Repeats_AndHighValues_BringLess_AndCostMore()
        {
            var sim = NewSim(); var p = sim.Club.Players[0]; var c = sim.Club.FindCoach(500); var t = sim.Club.Training;
            float first = t.Gain(p, Counter, c, sim.Day, 1f);
            Assert.Greater(first, 0.1f);
            p.Log.Add(new TrainingEntry { day = sim.Day, exercise = Counter.Id, attribute = 1 });
            Assert.AreEqual(first * 0.8f, t.Gain(p, Counter, c, sim.Day, 1f), 0.001f);
            for (int i = 0; i < 9; i++) p.Log.Add(new TrainingEntry { day = sim.Day, exercise = Counter.Id, attribute = 1 });
            Assert.AreEqual(first * 0.3f, t.Gain(p, Counter, c, sim.Day, 1f), 0.001f);
            Assert.AreEqual(first, t.Gain(p, Counter, c, sim.Day + 14, 1f), 0.001f, "after two weeks it is new again");
            Assert.AreEqual(1f, PlayerTraining.LevelFactor(50f)); Assert.Less(PlayerTraining.LevelFactor(99f), 0.3f);
            int low = t.Cost(p, Counter, c); p.Potential = 98; p.Skill = 70f; int mid = t.Cost(p, Counter, c); p.Skill = 92f; int high = t.Cost(p, Counter, c);
            Assert.Greater(mid, low * 2); Assert.Greater(high, mid * 2);
        }

        [Test]
        public void Coaches_TeachTheirField_Better_AndClubCoachesOnlyTheEasyOnes()
        {
            var sim = NewSim(0, 1); var t = sim.Club.Training; var club = sim.Club.FindCoach(600); var p = sim.Club.Players[0];
            Assert.IsTrue(t.CanTeach(club, Counter)); Assert.IsFalse(t.CanTeach(club, Flick));
            Assert.IsEmpty(CoachFields.Of(club));
            var all = Enumerable.Range(1, 300).Select(i => new Coach { Id = i, Role = CoachRole.Performance, Stars = 3 }).ToList();
            Assert.AreEqual(6, all.Select(c => CoachFields.Of(c)[0]).Distinct().Count());
            var knows = all.First(c => CoachFields.Knows(c, PlayerAttribute.Backhand)); var not = all.First(c => !CoachFields.Knows(c, PlayerAttribute.Backhand));
            Assert.AreEqual(1.35f, t.Gain(p, Counter, knows, 1, 1f) / t.Gain(p, Counter, not, 1, 1f), 0.01f);
            Assert.AreEqual(0.1f, t.Chance(p, Counter, knows) - t.Chance(p, Counter, not), 0.001f);
            foreach (var c in all) { c.Stars = 4; var f = CoachFields.Of(c); Assert.AreEqual(2, f.Distinct().Count()); }
            Assert.IsTrue(t.Gain(p, Counter, club, 1, 1f) < t.Gain(p, Counter, not, 1, 1f));
        }

        [Test]
        public void CoachLeaves_TheFeeComesBack()
        {
            var sim = NewSim(); var p = sim.Club.Players[0]; var end = LessonEnd.Better;
            sim.Club.Training.Ended += (a, b, c, d, e) => end = c;
            Assert.IsTrue(sim.TryStartLesson(p.Id, Flick.Id, 500, out string why), why);
            int cost = p.Lesson.cost, money = sim.Ledger.Money, pay = sim.Club.CoachSeverance(sim.Club.FindCoach(500));
            Assert.IsTrue(sim.TryDismissCoach(500, out why), why);
            Assert.IsNull(p.Lesson); Assert.AreEqual(LessonEnd.PaidBack, end);
            Assert.AreEqual(money + cost - pay, sim.Ledger.Money);
            Assert.AreEqual(0, p.Log.sessions);
        }

        [Test]
        public void TiredPlayers_AndFinishedOnes_GetNoLesson()
        {
            var sim = NewSim(); var p = sim.Club.Players[0];
            p.Freshness = 20f; Assert.IsFalse(sim.TryStartLesson(p.Id, Counter.Id, 500, out _));
            p.Freshness = 80f; p.Potential = 35; Assert.IsFalse(sim.TryStartLesson(p.Id, Counter.Id, 500, out _));
            p.Potential = 80; sim.Club.AttributesEnabled = false; Assert.IsFalse(sim.TryStartLesson(p.Id, Counter.Id, 500, out _));
        }

        [Test]
        public void RunningLesson_AndHistory_AreSaved_AndLoadingAgainChangesNoResult()
        {
            var sim = NewSim(); var p = sim.Club.Players[0];
            for (int i = 0; i < 12; i++) { if (p.Lesson == null) sim.TryStartLesson(p.Id, TrainingExercises.All[i * 4].Id, sim.Club.Training.CoachesFor(TrainingExercises.All[i * 4])[0].Id, out _); sim.AdvanceDay(); }
            p.Lesson = null; p.Freshness = 80f;
            Assert.IsTrue(sim.TryStartLesson(p.Id, Flick.Id, 500, out string why), why);
            string json = SaveService.ToJson(sim.CreateSaveData());
            float After(bool again)
            {
                Assert.IsTrue(SaveService.TryFromJson(json, out var d, out _));
                var s = NewSim(seed: again ? 99u : 5u); s.Restore(d); s.Club.AttributesEnabled = true;
                var q = s.Club.Players[0];
                Assert.AreEqual(p.Log.sessions, q.Log.sessions); Assert.AreEqual(p.Log.entries.Count, q.Log.entries.Count); Assert.AreEqual(Flick.Id, q.Lesson.exercise);
                for (int i = 0; i < 3; i++) s.AdvanceDay();
                return q.Log.entries.Last().Gain;
            }
            Assert.AreEqual(After(false), After(true), 1e-4f);
        }

        [Test]
        public void OldSaves_HaveNoLesson_AndAnEmptyHistory()
        {
            var sim = NewSim();
            var d = sim.CreateSaveData(); d.club.players[0].log = null; d.club.players[0].lesson = null;
            var s = NewSim(); s.Restore(d);
            Assert.IsNull(s.Club.Players[0].Lesson); Assert.IsNull(s.Club.Players[1].Lesson); Assert.AreEqual(0, s.Club.Players[0].Log.sessions);
        }

        [Test]
        public void History_StaysSmall_AndKeepsTheTotals()
        {
            var l = new TrainingLog();
            for (int i = 0; i < 200; i++) l.Add(new TrainingEntry { day = i, cost = 10 });
            for (int day = 0; day < 9000; day++) l.Note(day, day * 0.01f);
            Assert.AreEqual(60, l.entries.Count); Assert.AreEqual(200, l.sessions); Assert.AreEqual(2000, l.invested);
            Assert.LessOrEqual(l.days.Count, 60); Assert.AreEqual(0, l.days[0]); Assert.Greater(l.days.Last(), 8000);
            Assert.That(l.days, Is.Ordered);
        }

        [Test]
        public void Lessons_SpeedUpGrowth_ButNotByMuch()
        {
            float Grow(bool lessons, int coaches, out float fresh)
            {
                var sim = NewSim(coaches); float before = sim.Club.Players.Sum(p => p.Skill);
                for (int i = 0; i < 80; i++)
                {
                    if (lessons) foreach (var p in sim.Club.Players.OrderBy(x => x.Log.sessions).ToArray())
                    {
                        if (p.Lesson != null) continue;
                        var e = TrainingExercises.For(Athlete.Of(p).Weakest).OrderBy(x => p.Log.entries.Count(y => y.exercise == x.Id)).First();
                        foreach (var c in sim.Club.Training.CoachesFor(e)) if (sim.TryStartLesson(p.Id, e.Id, c.Id, out _)) break;
                    }
                    sim.AdvanceDay();
                }
                fresh = sim.Club.Players.Average(p => p.Freshness);
                return sim.Club.Players.Sum(p => p.Skill) - before;
            }
            foreach (int coaches in new[] { 1, 2, 4 })
            {
                float without = Grow(false, coaches, out float f0), with = Grow(true, coaches, out float f1);
                Debug.Log($"growth in 80 days, {coaches} coaches for 4 players: {without:0.0} alone, {with:0.0} with lessons ({with / without:0.00}x), freshness {f0:0} and {f1:0}");
                Assert.That(with / without, Is.InRange(1.05f, 1.35f));
            }
        }
    }
}
