using System.Linq;
using NUnit.Framework;
using Trainoro.Simulation;

namespace Trainoro.Tests
{
    /// <summary>MATCH-005 (DR-096): tactics, the match played point by point, and its place in the league.</summary>
    public class LiveMatchTests
    {
        TestData _data;
        [SetUp] public void SetUp() => _data = new TestData();
        [TearDown] public void TearDown() => _data.Dispose();

        ClubSimulation Club(int skill, uint seed = 11u, int squad = 3)
        {
            var sim = new ClubSimulation(50000, _data.Find, new ClubSettings(), seed);
            sim.AddFacility(_data.Facility(3, 20, 3));
            sim.EnsureStarted();
            var save = sim.CreateSaveData();
            save.club.players.Clear();
            for (int i = 0; i < squad; i++)
                save.club.players.Add(new PlayerSaveData { id = 900 + i, name = $"Player {i}", age = 20, skill = skill, potential = skill, wage = 0, contractEndDay = 9999 });
            sim.Restore(save);
            sim.LeagueEnabled = true;
            sim.AdvanceDay(); // starts the season
            return sim;
        }

        static void ToLiveDay(ClubSimulation sim)
        {
            for (int i = 0; i < 30 && !sim.League.CanPlayLive(sim.Day, sim.Club); i++) sim.AdvanceDay();
            Assert.IsTrue(sim.League.CanPlayLive(sim.Day, sim.Club));
        }

        [Test]
        public void PointChance_GivesTheGameChance()
        {
            Assert.AreEqual(0.5f, MatchTactics.GameChance(0.5f), 1e-4f);
            foreach (float g in new[] { 0.05f, 0.3f, 0.5f, 0.8f, 0.97f })
                Assert.AreEqual(g, MatchTactics.GameChance(MatchTactics.PointChance(g)), 1e-3f);
        }

        [Test]
        public void EveryStyle_HasOneRightTactic_AndBalancedChangesNothing()
        {
            foreach (PlayStyle s in System.Enum.GetValues(typeof(PlayStyle)))
            {
                Assert.AreEqual(0f, MatchTactics.Bonus(MatchTactic.Balanced, s));
                Assert.AreEqual(1, new[] { MatchTactic.Attack, MatchTactic.Defend, MatchTactic.Backhand }.Count(t => MatchTactics.Bonus(t, s) > 0f));
            }
            var styles = Enumerable.Range(1, 600).GroupBy(MatchTactics.StyleOf).Select(g => g.Count()).ToList();
            Assert.AreEqual(3, styles.Count);
            Assert.Greater(styles.Min(), 120, "all styles are about as common");
        }

        [Test]
        public void WithoutHelp_LiveMatchesAreWonAsOftenAsCalculatedOnes_AndGoodCoachingHelps()
        {
            int calc = 0, live = 0, coached = 0, n = 0;
            for (uint seed = 1; seed <= 60; seed++)
            {
                var a = Club(24, seed); var b = Club(24, seed);
                for (int r = 0; r < 6; r++)
                {
                    ToLiveDay(b);
                    var m = b.League.PlayLive(b.Club); m.Finish(); if (m.Won) live++;
                    var c = b.League.PlayLive(b.Club);
                    while (!c.Over)
                    {
                        if (c.Them != null) c.SetTactic(MatchTactics.Counter(c.Them.Style));
                        if (c.PointsUs + 2 < c.PointsThem) c.TakeTimeout();
                        if (c.KeyPoint) c.PlayKeyPoint(LiveMatch.Hit.Good); else c.PlayPoint();
                    }
                    if (c.Won) coached++;
                    int round = a.League.RoundsPlayed;
                    while (a.League.RoundsPlayed == round) a.AdvanceDay();
                    while (b.League.RoundsPlayed == round) b.AdvanceDay();
                    if (a.League.Results.Last(x => x.Involves(League.Us)).Won(League.Us)) calc++;
                    n++;
                }
            }
            TestContext.WriteLine($"{n} matches: calculated {calc}, live alone {live}, live coached {coached}");
            Assert.AreEqual(calc / (float)n, live / (float)n, 0.1f);
            Assert.Greater(coached, live + n / 40);
            Assert.Less(coached / (float)n, live / (float)n + 0.35f, "coaching helps, it doesn't decide everything");
        }

        [Test]
        public void ALiveResult_CountsOnTheMatchDay_OnceOnly_AndIsSaved()
        {
            var sim = Club(30);
            ToLiveDay(sim);
            var m = sim.League.PlayLive(sim.Club);
            m.Finish();
            sim.League.KeepLive(m);
            Assert.IsTrue(sim.League.LiveDone);
            Assert.IsFalse(sim.League.CanPlayLive(sim.Day, sim.Club), "no second try");
            var json = UnityEngine.JsonUtility.ToJson(sim.CreateSaveData());
            sim.Restore(UnityEngine.JsonUtility.FromJson<SaveData>(json));
            Assert.IsTrue(sim.League.LiveDone);
            int round = sim.League.RoundsPlayed;
            while (sim.League.RoundsPlayed == round) sim.AdvanceDay();
            var r = sim.League.Results.Last(x => x.Involves(League.Us));
            Assert.AreEqual(m.Games, r.Games);
            Assert.AreEqual(m.Won, r.Won(League.Us));
            Assert.IsFalse(sim.League.LiveDone);
        }

        [Test]
        public void ADamagedLiveResult_IsIgnored()
        {
            var sim = Club(30);
            var save = sim.CreateSaveData();
            save.league.liveSeason = sim.League.Season; save.league.liveRound = sim.League.RoundsPlayed;
            foreach (var bad in new[] { "HHHH", "HHHHHH", "HHXHHH", "HAHAHAHA" })
            {
                save.league.liveGames = bad; save.league.tactic = 77;
                sim.Restore(save);
                Assert.IsFalse(sim.League.LiveDone, bad);
                Assert.AreEqual(MatchTactic.Balanced, sim.League.Tactic);
            }
        }

        [Test]
        public void TryingAgain_DealsTheSameMatch()
        {
            var sim = Club(30);
            ToLiveDay(sim);
            var a = sim.League.PlayLive(sim.Club); a.Finish();
            var b = sim.League.PlayLive(sim.Club); b.Finish();
            Assert.AreEqual(a.Games, b.Games);
        }

        [Test]
        public void Timeout_WorksOnce_AndKeyPointsComeOncePerGame()
        {
            var sim = Club(24);
            ToLiveDay(sim);
            var m = sim.League.PlayLive(sim.Club);
            float before = m.WinChance;
            Assert.IsTrue(m.TakeTimeout());
            Assert.Greater(m.WinChance, before);
            Assert.IsFalse(m.TakeTimeout());
            int game = -1;
            while (!m.Over)
            {
                if (m.KeyPoint)
                {
                    Assert.AreNotEqual(game, m.GameNumber, "one per game");
                    game = m.GameNumber;
                    m.SkipKeyPoint();
                    Assert.IsFalse(m.KeyPoint);
                }
                m.PlayPoint();
            }
            Assert.IsTrue(m.GamesUs == m.Need ^ m.GamesThem == m.Need);
        }

        [Test]
        public void MissingPlayers_LoseTheirGames()
        {
            var sim = Club(60, squad: 1);
            ToLiveDay(sim);
            var m = sim.League.PlayLive(sim.Club);
            m.Finish();
            Assert.LessOrEqual(m.GamesUs, 3);
            Assert.IsFalse(m.Won);
        }
    }
}
