using System.Collections.Generic;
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
                        if (c.Them != null) c.SetTactic(MatchTactics.Counter(c.TheirStyle));
                        if (c.PointsUs + 2 < c.PointsThem) c.TakeTimeout(c.FittingTalk, out _);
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
            Assert.IsTrue(m.TakeTimeout(m.FittingTalk, out bool fits)); Assert.IsTrue(fits);
            Assert.Greater(m.WinChance, before);
            Assert.IsFalse(m.TakeTimeout(m.FittingTalk, out _));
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

        static void Reload(ClubSimulation sim) =>
            sim.Restore(UnityEngine.JsonUtility.FromJson<SaveData>(UnityEngine.JsonUtility.ToJson(sim.CreateSaveData())));

        [Test]
        public void AMatchLeftInTheMiddle_GoesOnAsIfNothingHappened([Values(0, 1, 7, 19, 33, 60)] int points)
        {
            LiveMatch Play(bool leave)
            {
                var sim = Club(30);
                ToLiveDay(sim);
                var m = sim.League.BeginLive(sim.Club);
                m.SetTactic(MatchTactic.Defend);
                m.TakeTimeout(TimeoutTalk.Breathe, out _);
                for (int i = 0; i < points; i++) { if (m.KeyPoint) m.SkipKeyPoint(); m.PlayPoint(); }
                Assert.IsFalse(m.Over, "the test needs a running match");
                if (!leave) return m;
                var before = m;
                Reload(sim);
                m = sim.League.BeginLive(sim.Club);
                Assert.AreNotSame(before, m);
                Assert.AreSame(m, sim.League.RunningMatch);
                Assert.AreEqual((before.PointsUs, before.PointsThem, before.GamesUs, before.GamesThem), (m.PointsUs, m.PointsThem, m.GamesUs, m.GamesThem));
                Assert.AreEqual(before.KeyPoint, m.KeyPoint);
                Assert.AreEqual(before.WinChance, m.WinChance, 1e-4f);
                Assert.AreEqual((before.Us.Name, before.Them.Name, before.Opponent, before.Tactic, before.TimeoutUsed), (m.Us.Name, m.Them.Name, m.Opponent, m.Tactic, m.TimeoutUsed));
                Assert.AreEqual((before.TheirStyle, before.Switches, before.StylePoints, before.TacticPoints), (m.TheirStyle, m.Switches, m.StylePoints, m.TacticPoints));
                Assert.AreEqual(before.History, m.History);
                return m;
            }
            var a = Play(false); var b = Play(true);
            a.Finish(); b.Finish();
            Assert.AreEqual(a.Games, b.Games);
            Assert.AreEqual(a.History, b.History);
        }

        [Test]
        public void AMatchNeverFinished_IsFinishedByTheTeam_OnTheMatchDay()
        {
            var sim = Club(30);
            ToLiveDay(sim);
            var m = sim.League.BeginLive(sim.Club);
            while (m.GameNumber < 3) m.PlayPoint();
            string begun = m.Games;
            Reload(sim);
            Assert.IsTrue(sim.League.CanPlayLive(sim.Day, sim.Club));
            int round = sim.League.RoundsPlayed;
            while (sim.League.RoundsPlayed == round) sim.AdvanceDay();
            var r = sim.League.Results.Last(x => x.Involves(League.Us));
            StringAssert.StartsWith(begun, r.Games);
            Assert.IsNull(sim.League.RunningMatch);
            Assert.IsFalse(sim.League.LiveDone);
        }

        [Test]
        public void AFinishedMatch_IsNoLongerRunning_AndADamagedOneIsIgnored()
        {
            var sim = Club(30);
            ToLiveDay(sim);
            var m = sim.League.BeginLive(sim.Club);
            m.PlayPoint();
            string json = UnityEngine.JsonUtility.ToJson(sim.CreateSaveData());
            var damages = new System.Action<LiveMatchSaveData>[]
            {
                d => d.pointsUs = 11, d => d.pointsThem = -1, d => d.tactic = 9, d => d.rngState = 0, d => d.form = float.NaN, d => d.ours.Clear(),
                d => d.ours[0].style = 8, d => d.games.Add(new LiveGameSaveData { pointsUs = 4, pointsThem = 5 }), d => d.round += 1, d => d.season += 1, d => d.styleNow = 4, d => d.switches = -1,
            };
            for (int i = 0; i < damages.Length; i++)
            {
                var save = UnityEngine.JsonUtility.FromJson<SaveData>(json);
                damages[i](save.league.liveMatch);
                sim.Restore(save);
                Assert.IsNull(sim.League.RunningMatch, "damage " + i);
                Assert.IsNotNull(sim.League.BeginLive(sim.Club), "a new match starts instead");
            }
            sim.Restore(UnityEngine.JsonUtility.FromJson<SaveData>(json));
            m = sim.League.RunningMatch;
            m.Finish();
            sim.League.KeepLive(m);
            Assert.IsNull(sim.League.RunningMatch);
            Reload(sim);
            Assert.IsNull(sim.League.RunningMatch);
            Assert.IsTrue(sim.League.LiveDone);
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

        /// <summary>A match between equal teams, so only the coaching counts.</summary>
        static LiveMatch Even(ClubSimulation sim, uint seed)
        {
            List<LiveMatch.Fighter> Team(string n, int first) => Enumerable.Range(0, 3).Select(i => new LiveMatch.Fighter { Name = n + i, Skill = 30f, Style = MatchTactics.StyleOf(first + i) }).ToList();
            return new LiveMatch(sim.League, seed % 2 == 0, "Them", Team("U", 1), Team("T", (int)seed * 3), 0f, MatchTactic.Balanced, seed * 7919u + 13u);
        }

        [Test]
        public void Opponents_ChangeAtMostTwiceAGame_NeverIntoAWayYouBeat_AndOnlyWithAReason()
        {
            var sim = Club(30);
            int games = 0, changed = 0, quiet = 0;
            for (uint seed = 1; seed <= 300; seed++)
            {
                var m = Even(sim, seed);
                int inGame = 0, game = 0;
                while (!m.Over)
                {
                    if (m.PointsUs + m.PointsThem == 0) { Assert.AreEqual(m.Them.Style, m.TheirStyle, "everybody starts in their usual way"); inGame = 0; game = m.GameNumber; games++; }
                    m.SetTactic(seed % 3 == 0 ? MatchTactic.Balanced : MatchTactics.Counter(m.TheirStyle));
                    var was = m.TheirStyle; int points = m.StylePoints; bool beaten = m.TacticEffect > 0f;
                    m.PlayPoint();
                    if (m.Over || m.GameNumber != game) continue;
                    if (m.TheirStyle == was) { if (!beaten) quiet++; continue; }
                    changed++;
                    Assert.LessOrEqual(++inGame, LiveMatch.MaxSwitches);
                    Assert.AreEqual(inGame, m.Switches);
                    Assert.GreaterOrEqual(points + 1, LiveMatch.NoticeAfter);
                    Assert.IsTrue(beaten || m.PointsUs - m.PointsThem >= LiveMatch.BehindBy);
                    Assert.LessOrEqual(m.TacticEffect, 0f);
                    Assert.IsFalse(m.TacticKnown);
                }
            }
            TestContext.WriteLine($"{games} games, {changed} changes, {changed / (float)games:0.00} a game");
            Assert.That(changed / (float)games, Is.InRange(0.4f, 1.8f));
            Assert.Greater(quiet, 0);
        }

        [Test]
        public void ATeamAlone_MeetsOpponentsWhoKeepTheirWay()
        {
            var sim = Club(30);
            for (uint seed = 1; seed <= 50; seed++)
            {
                var m = Even(sim, seed);
                m.SetTactic(MatchTactic.Attack);
                m.Finish();
                Assert.AreEqual(m.Them?.Style ?? PlayStyle.AllRounder, m.TheirStyle);
                Assert.AreEqual(0, m.Switches);
            }
        }

        [Test]
        public void GoodCoaching_Pays_AndBadCoachingCosts()
        {
            var sim = Club(30);
            const int N = 3000;
            float Won(string name, System.Action<LiveMatch> coach)
            {
                int w = 0;
                for (uint seed = 1; seed <= N; seed++)
                {
                    var m = Even(sim, seed);
                    while (!m.Over) { coach(m); if (m.KeyPoint) m.SkipKeyPoint(); m.PlayPoint(); }
                    if (m.Won) w++;
                }
                TestContext.WriteLine($"TACTICS {name}: {w * 100f / N:0.0} %");
                return w / (float)N;
            }
            MatchTactic WrongFor(PlayStyle s) => MatchTactics.Counter((PlayStyle)(((int)s + 1) % 3));
            bool Fresh(LiveMatch m) => m.PointsUs + m.PointsThem == 0;
            float balanced = Won("always Balanced", m => m.SetTactic(MatchTactic.Balanced));
            float right = Won("always right at once", m => m.SetTactic(MatchTactics.Counter(m.TheirStyle)));
            float late = Won("reacts to the bench's call, two points late", m => { if (Fresh(m) || m.StylePoints >= LiveMatch.ReadAfter) m.SetTactic(MatchTactics.Counter(m.TheirStyle)); });
            float sign = Won("only watches the sign and tries the next tactic", m => { if (Fresh(m)) m.SetTactic(MatchTactics.Counter(m.Them.Style)); else if (m.TacticKnown && m.TacticEffect < 0f) m.SetTactic((MatchTactic)((int)m.Tactic % 3 + 1)); });
            float stays = Won("right at the start, never changes", m => m.SetTactic(MatchTactics.Counter(m.Them.Style)));
            float wrong = Won("always wrong", m => m.SetTactic(WrongFor(m.TheirStyle)));
            Assert.AreEqual(0.5f, balanced, 0.04f);
            Assert.Greater(right, late); Assert.Greater(late, stays + 0.03f, "watching pays"); Assert.Greater(sign, balanced); Assert.Greater(balanced, wrong + 0.05f);
            Assert.GreaterOrEqual(stays, balanced - 0.03f, "a good start is no trap");
        }

        // ---------------------------------------------------------------- MATCH-010: the talk in the time-out

        /// <summary>A match in which these points were won (+) and lost (−) in order, in its first game.</summary>
        static LiveMatch At(ClubSimulation sim, string points)
        {
            for (uint seed = 1; seed < 400000; seed++)
            {
                var m = Even(sim, seed);
                bool same = true;
                foreach (char c in points) { if (m.KeyPoint) m.SkipKeyPoint(); if (m.PlayPoint() != (c == '+')) { same = false; break; } }
                if (same && m.GameNumber == 0) return m;
            }
            Assert.Fail("no such match: " + points);
            return null;
        }

        [TestCase("", TimeoutTalk.Breathe)]
        [TestCase("+-", TimeoutTalk.Breathe)]
        [TestCase("-+-", TimeoutTalk.ForgetTheScore)]
        [TestCase("+-+", TimeoutTalk.KeepGoing)]
        [TestCase("++++---", TimeoutTalk.BeBrave)]
        [TestCase("+-+-+-+-+-+-+-+", TimeoutTalk.Breathe)]
        [TestCase("+-+-+-+-+-+--+-", TimeoutTalk.Breathe)]
        public void TheSentenceThatFits_FollowsTheScore(string points, TimeoutTalk best)
        {
            var sim = Club(30);
            Assert.AreEqual(best, At(sim, points).FittingTalk);
            foreach (TimeoutTalk t in System.Enum.GetValues(typeof(TimeoutTalk)))
            {
                var m = At(sim, points);
                float before = m.NextPointChance;
                Assert.IsTrue(m.TakeTimeout(t, out bool fits));
                Assert.AreEqual(t == best, fits);
                Assert.Greater(m.NextPointChance, before + 0.02f, "every sentence helps in the next point");
                if (t == best) continue;
                var b = At(sim, points); b.TakeTimeout(best, out _);
                Assert.Greater(b.NextPointChance, m.NextPointChance + 0.01f, "the right one most");
            }
        }

        [Test]
        public void TheTalk_Fades_AndEndsWithTheGame()
        {
            var sim = Club(30);
            int faded = 0, cut = 0;
            for (uint seed = 1; seed <= 60; seed++)
            {
                var m = Even(sim, seed);
                for (uint i = 0; i < seed % 15 && m.GameNumber == 0; i++) m.PlayPoint();
                int game = m.GameNumber;
                float before = m.NextPointChance;
                m.TakeTimeout(m.FittingTalk, out _);
                Assert.AreEqual(LiveMatch.TalkPoints, m.TalkHelpsFor);
                for (int left = LiveMatch.TalkPoints - 1; left >= 0 && !m.Over; left--)
                {
                    float was = m.NextPointChance; var style = m.TheirStyle;
                    m.PlayPoint();
                    if (m.GameNumber != game) { Assert.AreEqual(0, m.TalkHelpsFor); cut++; break; }
                    Assert.AreEqual(left, m.TalkHelpsFor);
                    if (m.TheirStyle == style) Assert.Less(m.NextPointChance, was);
                    if (left == 0) { faded++; Assert.AreEqual(before, m.NextPointChance, 1e-4f); }
                }
            }
            Assert.Greater(faded, 5); Assert.Greater(cut, 5);
        }

        [Test]
        public void AnOlderPausedMatch_KeepsItsTimeoutForTheGame()
        {
            var sim = Club(30);
            ToLiveDay(sim);
            sim.League.BeginLive(sim.Club);
            var save = UnityEngine.JsonUtility.FromJson<SaveData>(UnityEngine.JsonUtility.ToJson(sim.CreateSaveData()));
            var d = save.league.liveMatch;
            d.boost = 6f; d.boostStep = 0f; d.timeoutUsed = true;
            sim.Restore(save);
            var m = sim.League.RunningMatch;
            float with = m.NextPointChance;
            m.PlayPoint();
            Assert.AreEqual(with, m.NextPointChance, 1e-5f);
            Assert.IsFalse(m.CanTakeTimeout);
        }

        [Test]
        public void TheTalk_IsWorthAboutWhatTheTimeoutWas()
        {
            var sim = Club(30);
            const int N = 6000;
            float Won(string name, System.Action<LiveMatch> timeout)
            {
                int w = 0;
                for (uint seed = 1; seed <= N; seed++)
                {
                    var m = Even(sim, seed);
                    while (!m.Over) { if (m.CanTakeTimeout && m.PointsUs + 2 < m.PointsThem) timeout(m); if (m.KeyPoint) m.SkipKeyPoint(); m.PlayPoint(); }
                    if (m.Won) w++;
                }
                TestContext.WriteLine($"TALK {name}: {w * 100f / N:0.0} %");
                return w / (float)N;
            }
            float none = Won("no time-out", m => { });
            float other = Won("another sentence", m => m.TakeTimeout((TimeoutTalk)(((int)m.FittingTalk + 1) % 4), out _));
            float best = Won("the sentence that fits", m => m.TakeTimeout(m.FittingTalk, out _));
            Assert.Greater(other, none); Assert.Greater(best, other);
            Assert.Less(best, none + 0.08f);
        }
    }
}
