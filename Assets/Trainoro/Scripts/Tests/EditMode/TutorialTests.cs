using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;

namespace Trainoro.Tests
{
    /// <summary>UI-015: the guided tutorial and the one-time hints.</summary>
    public class TutorialTests
    {
        TestData _data;
        [SetUp] public void SetUp() => _data = new TestData();
        [TearDown] public void TearDown() => _data.Dispose();

        ClubSimulation NewClub(out FacilityState hall, int money = 1000, int members = 0, uint seed = 7u, int level = 1)
        {
            var sim = new ClubSimulation(money, _data.Find, new ClubSettings(), seed);
            hall = _data.Facility(level, members, 1);
            sim.AddFacility(hall);
            sim.EnsureStarted();
            return sim;
        }

        static void GoTo(Tutorial t, string id) { while (t.Current != null && t.Current.Id != id) t.Next(); Assert.IsNotNull(t.Current, id); }

        [Test]
        public void StepsAndHints_AreComplete()
        {
            var ids = new HashSet<string>();
            foreach (var s in Tutorial.Steps.Concat(Tutorial.Hints))
            {
                Assert.IsTrue(ids.Add(s.Id), "twice: " + s.Id);
                Assert.IsNotEmpty(s.Title, s.Id); Assert.IsNotEmpty(s.Text, s.Id);
                Assert.IsTrue(s.Read || s.When != null || s.Event != null, s.Id + " could never end");
                foreach (var t in s.Targets) Assert.GreaterOrEqual(t.Name.Split('/').Length, 2, t.Name);
            }
            foreach (var h in Tutorial.Hints) Assert.IsNotNull(h.When, h.Id);
        }

        [Test]
        public void ANewPlayer_CanDoEveryStep_WithTheStartMoney()
        {
            for (uint seed = 1; seed <= 40; seed++)
            {
                var sim = NewClub(out var hall, seed: seed);
                var t = sim.Tutorial;
                Assert.AreEqual("look", t.Current.Id);
                Assert.IsFalse(t.Report("panel"), "only what the step asks for counts");
                Assert.IsTrue(t.Report("camera"));
                Assert.IsFalse(t.Check(sim), "one table so far");
                var c = TestData.TableCell(1);
                Assert.IsTrue(hall.TryBuy(_data.Table, c.x, c.y, 0, sim.Ledger, out _, out _));
                Assert.IsTrue(t.Check(sim));
                Assert.IsTrue(t.Report("panel"));
                Assert.IsTrue(t.Current.Read); t.Next();
                Assert.AreEqual("squad", t.Current.Id);
                foreach (var p in sim.Club.PlayerCandidates.ToList()) Assert.IsTrue(sim.TrySignPlayer(p.Id, out string why), $"seed {seed}: {why}");
                Assert.IsTrue(t.Check(sim));
                Assert.Greater(sim.Ledger.Money, 200, "enough left for the first days");
                Assert.IsTrue(t.Report("walk")); Assert.IsTrue(t.Report("talk"));
                Assert.AreEqual("play", t.Current.Id); Assert.IsFalse(t.Check(sim), "not played yet");
                sim.Club.RecordManagerMatch(false); Assert.IsTrue(t.Check(sim), "losing counts too");
                Assert.IsTrue(t.Report("match"));
                Assert.AreEqual("end", t.Current.Id); t.Next();
                Assert.IsNull(t.Current); Assert.IsTrue(t.Finished);
            }
        }

        [Test]
        public void TheFirstLeagueMatch_ComesWithinTwoWeeks()
        {
            var sim = NewClub(out _);
            sim.LeagueEnabled = true;
            int played = 0;
            sim.League.MatchPlayed += (m, money) => played++;
            for (int i = 0; i < 14 && played == 0; i++) sim.AdvanceDay();
            Assert.Greater(played, 0);
        }

        [Test]
        public void Save_KeepsTheStepAndTheHints()
        {
            var sim = NewClub(out _);
            GoTo(sim.Tutorial, "squad");
            sim.Tutorial.MarkSeen(Tutorial.Hints[0]);
            sim.Tutorial.SetTips(false);
            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out string error), error);
            var copy = NewClub(out _);
            copy.Restore(data);
            Assert.IsTrue(copy.Tutorial.TipsOff);
            Assert.IsNull(copy.Tutorial.Current, "switched off");
            copy.Tutorial.SetTips(true);
            Assert.AreEqual("squad", copy.Tutorial.Current.Id);
            Assert.IsTrue(copy.Tutorial.Seen(Tutorial.Hints[0].Id));
        }

        [TestCase(5, false)]
        [TestCase(4420, true)]
        public void AClubFromBeforeTheTutorial_GetsNoFirstSteps(int day, bool knowsHints)
        {
            var sim = NewClub(out _);
            var data = sim.CreateSaveData();
            data.day = day; data.tutorial = null;
            var copy = NewClub(out _);
            copy.Restore(data);
            Assert.IsTrue(copy.Tutorial.Finished);
            Assert.IsNull(copy.Tutorial.Current);
            foreach (var h in Tutorial.Hints) Assert.AreEqual(knowsHints, copy.Tutorial.Seen(h.Id), h.Id);
        }

        [Test]
        public void AStepThatNoLongerExists_EndsTheTutorial()
        {
            var t = new Tutorial();
            t.Restore(new TutorialSaveData { saved = true, step = "gone" }, 3);
            Assert.IsTrue(t.Finished);
        }

        [Test]
        public void Hints_ComeOnce_OnlyAfterTheSteps_AndOnlyWhenTheyFit()
        {
            var sim = NewClub(out var hall);
            var t = sim.Tutorial;
            hall.Layout.Items.First(i => i.Definition.isTable).Condition = 60f;
            Assert.IsNull(t.DueHint(sim), "not during the first steps");
            t.Finish();
            var h = t.DueHint(sim);
            Assert.AreEqual("worn", h.Id);
            t.MarkSeen(h);
            Assert.IsNull(t.DueHint(sim));
            sim.Ledger.Add(5000, "test");
            Assert.AreEqual("upgrade", t.DueHint(sim).Id);
            t.SetTips(false);
            Assert.IsNull(t.DueHint(sim));
        }

        [Test]
        public void Restart_PassesOverWhatTheClubHas()
        {
            var sim = NewClub(out var hall, money: 5000);
            var c = TestData.TableCell(1);
            hall.TryBuy(_data.Table, c.x, c.y, 0, sim.Ledger, out _, out _);
            sim.Tutorial.KnowsItAll();
            sim.Tutorial.Restart();
            Assert.AreEqual("look", sim.Tutorial.Current.Id);
            sim.Tutorial.Report("camera");
            sim.Tutorial.Check(sim);
            Assert.AreEqual("hall", sim.Tutorial.Current.Id);
        }
    }
}
