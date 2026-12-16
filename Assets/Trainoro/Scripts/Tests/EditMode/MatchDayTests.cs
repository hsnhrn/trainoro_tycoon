using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;

namespace Trainoro.Tests
{
    /// <summary>MATCH-001 (DR-061): the 4-day match show in the tournament hall: phases, game pacing, game order, finding the match.</summary>
    public class MatchDayTests
    {
        TestData _data;
        [SetUp] public void SetUp() => _data = new TestData();
        [TearDown] public void TearDown() => _data.Dispose();

        [Test]
        public void Phases_ArriveTheDayBefore_PlayThreeDays_ThenLeave()
        {
            Assert.AreEqual(MatchShowPhase.None, MatchDayModel.Phase(18.9f, 20));
            Assert.AreEqual(MatchShowPhase.Arriving, MatchDayModel.Phase(19.0f, 20));
            Assert.AreEqual(MatchShowPhase.Arriving, MatchDayModel.Phase(19.99f, 20));
            Assert.AreEqual(MatchShowPhase.Playing, MatchDayModel.Phase(20.0f, 20));
            Assert.AreEqual(MatchShowPhase.Playing, MatchDayModel.Phase(24.99f, 20));
            Assert.AreEqual(MatchShowPhase.Leaving, MatchDayModel.Phase(25.2f, 20));
            Assert.AreEqual(MatchShowPhase.None, MatchDayModel.Phase(25.5f, 20));
            Assert.AreEqual(25, MatchDayModel.ResultDay(20), "the toast comes the day after the play");
            // DR-062: a show (arrive, play, leave) ends before the next round's crowd arrives.
            Assert.LessOrEqual(MatchDayModel.PlayDays + MatchDayModel.LeaveDays, new LeagueSettings().matchEveryDays - MatchDayModel.ArriveDays);
        }

        [Test]
        public void Games_AreSpreadOverThePlay_AndAllShownBeforeItEnds()
        {
            Assert.AreEqual(0, MatchDayModel.GamesShown(19.5f, 20, 8));
            Assert.AreEqual(0, MatchDayModel.GamesShown(20.0f, 20, 8));
            int last = 0;
            for (float t = 20f; t < 20f + MatchDayModel.PlayDays; t += 0.05f)
            {
                int n = MatchDayModel.GamesShown(t, 20, 8);
                Assert.GreaterOrEqual(n, last, "never goes back");
                last = n;
            }
            Assert.AreEqual(8, MatchDayModel.GamesShown(20f + MatchDayModel.PlayDays * MatchDayModel.LastGameAt, 20, 8));
            Assert.AreEqual(4, MatchDayModel.GamesShown(20f + MatchDayModel.PlayDays * MatchDayModel.LastGameAt * 0.5f, 20, 8), "half-way: half the games");
        }

        [Test]
        public void Spread_KeepsTheScore_AndTheWinnerTakesTheLastGame()
        {
            for (int l = 0; l < 5; l++)
            {
                foreach (var (h, a) in new[] { (5, l), (l, 5) })
                {
                    string s = MatchDayModel.Spread(h, a);
                    Assert.AreEqual(h + a, s.Length);
                    Assert.AreEqual((h, a), MatchDayModel.Score(s, s.Length));
                    Assert.AreEqual(h > a ? 'H' : 'A', s[s.Length - 1], s);
                    var before = MatchDayModel.Score(s, s.Length - 1);
                    Assert.Less(System.Math.Max(before.home, before.away), 5, $"{s}: nobody had 5 before the last game");
                }
            }
            Assert.AreEqual("", MatchDayModel.Spread(0, 0));
            Assert.AreEqual(30, MatchDayModel.Shown(45, 30, 40), "seats");
            Assert.AreEqual(12, MatchDayModel.Shown(12, 30, 40));
            Assert.AreEqual(20, MatchDayModel.Shown(45, 30, 20), "figure budget");
        }

        [Test]
        public void Scoreboard_ShowsTheClubs_TheLiveScore_TheGameOnAndTheFinal()
        {
            var home = new[] { "Ann", "Bo", "Cy" }; var away = new[] { "Xi", "Yu", "Zo" };
            Assert.AreEqual(("", ""), MatchDayModel.Board(MatchShowPhase.None, "Us", "Them", "", 0, home, away));
            var b = MatchDayModel.Board(MatchShowPhase.Arriving, "Us", "Them", "", 0, home, away);
            Assert.AreEqual("Us  v  Them", b.top); Assert.AreEqual("Match tomorrow", b.bottom);
            b = MatchDayModel.Board(MatchShowPhase.Playing, "Us", "Them", "HAHHAHH", 0, home, away);
            Assert.AreEqual("Us  0 – 0  Them", b.top); Assert.AreEqual("Game 1 · Ann v Xi", b.bottom);
            b = MatchDayModel.Board(MatchShowPhase.Playing, "Us", "Them", "HAHHAHH", 4, home, away);
            Assert.AreEqual("Us  3 – 1  Them", b.top); Assert.AreEqual("Game 5 · Ann v Zo", b.bottom, "game 5 = A v Z");
            b = MatchDayModel.Board(MatchShowPhase.Playing, "Us", "Them", "HAHHAHH", 7, home, away);
            Assert.AreEqual("Us  5 – 2  Them", b.top); Assert.AreEqual("FINAL · WIN", b.bottom);
            b = MatchDayModel.Board(MatchShowPhase.Playing, "Us", "Them", "AAHAA", 5, home, away);
            Assert.AreEqual("FINAL · LOSS", b.bottom);
            Assert.AreEqual((2, 0), MatchDayModel.Pairing(7), "game 8 = C v X");
            // DR-062: both players change after every game, and each pairing comes once.
            var seen = new HashSet<(int, int)>();
            for (int k = 0; k < 9; k++)
            {
                Assert.IsTrue(seen.Add(MatchDayModel.Pairing(k)), "each pairing once");
                if (k > 0)
                {
                    Assert.AreNotEqual(MatchDayModel.Pairing(k - 1).home, MatchDayModel.Pairing(k).home, "home player changes");
                    Assert.AreNotEqual(MatchDayModel.Pairing(k - 1).away, MatchDayModel.Pairing(k).away, "away player changes");
                }
            }
        }

        [Test]
        public void League_RecordsTheGameOrder_AndFindShowsHomeMatchesAtTheVenue()
        {
            var sim = new ClubSimulation(50000, _data.Find, new ClubSettings(), 5u);
            sim.AddFacility(_data.Facility(3, 20, 3));
            sim.EnsureStarted();
            var save = sim.CreateSaveData();
            save.club.players.Clear();
            for (int i = 0; i < 3; i++)
                save.club.players.Add(new PlayerSaveData { id = 900 + i, name = $"Player {i}", age = 20, skill = 30, potential = 30, wage = 0, contractEndDay = 9999 });
            sim.Restore(save);
            sim.LeagueEnabled = true;
            sim.AdvanceDay();
            var lg = sim.League;
            int homeShows = 0, arrivals = 0;
            for (int d = 0; d < 14 * 7 + 4; d++)
            {
                sim.AdvanceDay();
                sim.Club.SetVenue(false, 0, 0f);
                Assert.IsFalse(MatchDayModel.Find(lg, sim.Club, sim.Day, out _, out _), "no tournament hall: nothing shown");
                sim.Club.SetVenue(true, 30, 3f);
                if (!MatchDayModel.Find(lg, sim.Club, sim.Day, out int day, out var res)) continue;
                if (res == null) { arrivals++; Assert.AreEqual(1, day - sim.Day, "arriving the day before"); continue; }
                Assert.AreEqual(League.Us, res.HomeId, "only home matches");
                Assert.That(sim.Day - day, Is.InRange(0, MatchDayModel.PlayDays));
                if (sim.Day == day) homeShows++;
            }
            Assert.AreEqual(7, homeShows, "7 home matches a season");
            Assert.AreEqual(7, arrivals, "each with an arrival day");
            foreach (var m in lg.Results)
            {
                Assert.AreEqual(m.HomeGames + m.AwayGames, m.Games.Length);
                Assert.AreEqual(m.Games, MatchDayModel.Order(m), "the recorded order is used");
                Assert.AreEqual((m.HomeGames, m.AwayGames), MatchDayModel.Score(m.Games, m.Games.Length));
            }
            var loaded = new MatchResult { HomeGames = 5, AwayGames = 2 };
            Assert.AreEqual(MatchDayModel.Spread(5, 2), MatchDayModel.Order(loaded), "a loaded result (no order saved) gets an even spread");
        }
    

        [Test]
        public void TournamentBoard_NamesRounds_FeaturesOurPlayer_AndShowsTheWinner()
        {
            Assert.AreEqual("Final", MatchDayModel.RoundName(3, 4));
            Assert.AreEqual("Semi-finals", MatchDayModel.RoundName(2, 4));
            Assert.AreEqual("Quarter-finals", MatchDayModel.RoundName(1, 4));
            Assert.AreEqual("Round of 16", MatchDayModel.RoundName(0, 4));
            var t = new TournamentResult { WinnerName = "Ana", WinnerClubId = League.Us, RunnerUpName = "Bo", RunnerUpClubId = 2 };
            t.Rounds.Add(new List<TournamentMatch>
            {
                new TournamentMatch { NameA = "Cy", NameB = "Bo", ClubA = 3, ClubB = 2, AWon = false },
                new TournamentMatch { NameA = "Dee", NameB = "Ana", ClubA = 4, ClubB = League.Us, AWon = false },
            });
            t.Rounds.Add(new List<TournamentMatch> { new TournamentMatch { NameA = "Bo", NameB = "Ana", ClubA = 2, ClubB = League.Us, AWon = false } });
            System.Func<int, string> club = id => id == League.Us ? "TTC" : $"Club {id}";
            Assert.AreEqual("Ana", MatchDayModel.Featured(t, 0).NameB, "our player's game is featured");
            Assert.AreEqual(("TTC Open", "Tournament tomorrow"), MatchDayModel.TournamentBoard(MatchShowPhase.Arriving, "TTC", null, 0, club));
            Assert.AreEqual(("Semi-finals · TTC Open", "Dee (Club 4) v Ana (TTC)"), MatchDayModel.TournamentBoard(MatchShowPhase.Playing, "TTC", t, 0, club));
            Assert.AreEqual(("Final · TTC Open", "Bo (Club 2) v Ana (TTC)"), MatchDayModel.TournamentBoard(MatchShowPhase.Playing, "TTC", t, 1, club));
            Assert.AreEqual(("Winner: Ana", "TTC · runner-up Bo"), MatchDayModel.TournamentBoard(MatchShowPhase.Leaving, "TTC", t, 2, club));
        }
    }
}
