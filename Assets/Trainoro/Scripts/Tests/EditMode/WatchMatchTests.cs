using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>MATCH-007 (DR-134): matches of other leagues watched as a spectator.</summary>
    public class WatchMatchTests
    {
        TestData _data;
        [SetUp] public void SetUp() => _data = new TestData();
        [TearDown] public void TearDown() => _data.Dispose();

        ClubSimulation Club(uint seed = 11u, int money = 50000)
        {
            var sim = new ClubSimulation(money, _data.Find, new ClubSettings(), seed);
            sim.AddFacility(_data.Facility(3, 20, 3));
            sim.EnsureStarted();
            var save = sim.CreateSaveData();
            save.club.players.Clear();
            for (int i = 0; i < 3; i++)
                save.club.players.Add(new PlayerSaveData { id = 900 + i, name = $"Player {i}", age = 20, skill = 24, potential = 60, wage = 0, contractEndDay = 9999, careerSet = true, morale = 50f, birthDay = 300 });
            sim.Restore(save);
            sim.LeagueEnabled = true;
            sim.AdvanceDay(); // starts the season
            return sim;
        }

        static WatchTicket Buy(ClubSimulation sim, int division, int match = 0, WatchSeat seat = WatchSeat.Stand, int guess = 0, bool squad = false, bool forHome = true)
        {
            var (h, a) = sim.League.NextMatches(division)[match];
            Assert.IsTrue(sim.TryBuyTicket(division, h, a, seat, forHome, guess, squad, out var t, out string reason), reason);
            return t;
        }

        static void PlayTheRound(ClubSimulation sim)
        {
            int round = sim.League.RoundsPlayed;
            for (int i = 0; i < 40 && sim.League.RoundsPlayed == round; i++) sim.AdvanceDay();
            Assert.AreNotEqual(round, sim.League.RoundsPlayed);
        }

        static string Row(League l, int id) { var r = l.Row(id); return $"{id}: {r.Played} {r.Won} {r.Lost} {r.GamesFor} {r.GamesAgainst}"; }

        ClubSimulation Reload(ClubSimulation sim, System.Action<SaveData> change = null)
        {
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(sim.CreateSaveData()));
            change?.Invoke(data);
            var copy = new ClubSimulation(0, _data.Find, new ClubSettings(), 5u);
            copy.Restore(data);
            copy.LeagueEnabled = true;
            return copy;
        }

        [Test]
        public void EveryOtherLeagueHasFourMatches_OurOwnCannotBeVisited()
        {
            var sim = Club(); var lg = sim.League;
            for (int d = 0; d < 4; d++)
            {
                var m = lg.NextMatches(d);
                Assert.AreEqual(4, m.Count);
                Assert.AreEqual(8, m.SelectMany(x => new[] { x.home, x.away }).Distinct().Count());
                Assert.AreEqual(d != lg.Division, lg.CanWatch(d, m[0].home, m[0].away, out _));
            }
            Assert.AreEqual(0, lg.NextMatches(-1).Count + lg.NextMatches(9).Count);
            Assert.IsFalse(sim.TryBuyTicket(3, 1, 1, WatchSeat.Stand, true, 0, false, out _, out string reason));
            Assert.IsNotEmpty(reason);
        }

        [Test]
        public void TheSeenResultIsTheOneInTheTable_AndEveryOtherMatchStaysTheSame()
        {
            for (uint seed = 1; seed <= 12; seed++)
            {
                var a = Club(seed); var b = Club(seed);
                int d = 1 + (int)(seed % 3);
                var t = Buy(b, d, (int)(seed % 4));
                var m = b.League.WatchMatch(t); m.Finish();
                PlayTheRound(a); PlayTheRound(b);
                var row = b.League.Row(t.HomeId);
                Assert.AreEqual(m.Won ? 1 : 0, row.Won);
                Assert.AreEqual((m.GamesUs, m.GamesThem), (row.GamesFor, row.GamesAgainst));
                foreach (int id in b.League.Clubs.Select(c => c.Id).Append(League.Us))
                    if (id != t.HomeId && id != t.AwayId) Assert.AreEqual(Row(a.League, id), Row(b.League, id));
                Assert.AreEqual(a.League.Rng.State, b.League.Rng.State);
            }
        }

        [Test]
        public void WatchedMatchesAreWonAsOftenAsCalculatedOnes()
        {
            int calc = 0, seen = 0, n = 0;
            for (uint seed = 1; seed <= 90; seed++)
            {
                var a = Club(seed); var b = Club(seed);
                var tickets = new List<WatchTicket>();
                for (int d = 0; d < 4; d++) if (d != b.League.Division) for (int i = 0; i < 4; i++) tickets.Add(Buy(b, d, i));
                PlayTheRound(a);
                foreach (var t in tickets) { n++; if (t.HomeWon) seen++; if (a.League.Row(t.HomeId).Won == 1) calc++; }
            }
            Assert.AreEqual(1080, n);
            Assert.AreEqual(calc / (float)n, seen / (float)n, 0.06f, $"{calc} calculated, {seen} watched of {n}");
        }

        [Test]
        public void TheSameTicketShowsTheSameMatch_AfterLeavingAndAfterLoading()
        {
            var sim = Club();
            var t = Buy(sim, 2, 1, WatchSeat.Court, 2, true, false);
            string Points(LiveMatch m) { var s = ""; while (!m.Over) s += m.PlayPoint() ? "1" : "0"; return s + m.Games; }
            string first = Points(sim.League.WatchMatch(t));
            StringAssert.EndsWith(t.Games, first);
            Assert.AreEqual(first, Points(sim.League.WatchMatch(t)));
            var copy = Reload(sim);
            var u = copy.League.TicketFor(t.HomeId, t.AwayId);
            Assert.AreEqual(first, Points(copy.League.WatchMatch(u)));
            Assert.AreEqual((WatchSeat.Court, 2, false, 3), (u.Seat, u.Guess, u.ForHome, u.Squad.Count));
            PlayTheRound(copy);
            Assert.AreEqual(t.HomeGames, copy.League.Row(t.HomeId).GamesFor);
            Assert.AreEqual(0, copy.League.Tickets.Count, "a ticket ends with the match day");
        }

        [Test]
        public void PricesFollowTheLeagueAndTheSeat_NoTicketWithoutMoney()
        {
            var sim = Club();
            CollectionAssert.AreEqual(new[] { 4, 6, 10, 15 }, Enumerable.Range(0, 4).Select(d => sim.League.SeatPrice(d, WatchSeat.Stand)));
            CollectionAssert.AreEqual(new[] { 16, 24, 40, 60 }, Enumerable.Range(0, 4).Select(d => sim.League.SeatPrice(d, WatchSeat.Court)));
            int before = sim.Ledger.Money;
            var t = Buy(sim, 3, 0, WatchSeat.Court, 0, true);
            Assert.AreEqual(240, before - sim.Ledger.Money);
            Assert.IsFalse(sim.TryBuyTicket(3, t.HomeId, t.AwayId, WatchSeat.Stand, true, 0, false, out _, out _), "one ticket per match");
            sim.Ledger.Add(-sim.Ledger.Money + 14, "test");
            var (h, a) = sim.League.NextMatches(3)[1];
            Assert.IsFalse(sim.TryBuyTicket(3, h, a, WatchSeat.Stand, true, 0, false, out var none, out string reason));
            Assert.IsNull(none); StringAssert.Contains("$15", reason);
            Assert.AreEqual((14, 1), (sim.Ledger.Money, sim.League.Tickets.Count));
        }

        [Test]
        public void TheSquadLearnsOncePerWeek_AndOnlyFromHigherLeagues()
        {
            var sim = Club(); var lg = sim.League;
            Assert.AreEqual(0, lg.Division);
            var p = sim.Club.Players[0];
            float gain = sim.Club.DailyGain(p, sim.MainFacility.TrainingQuality), skill = p.Skill, mood = p.Morale;
            var t = Buy(sim, 1, 0, WatchSeat.Stand, 0, true);
            Assert.AreEqual(0, sim.LeaveMatch(t, 1, false).Learned.Count, "one game is too little");
            Assert.AreEqual(3, sim.LeaveMatch(t, 2, false).Learned.Count);
            Assert.AreEqual(skill + gain, p.Skill, 1e-4f); Assert.AreEqual(mood + 3f, p.Morale, 1e-3f);
            Assert.AreEqual(0, sim.LeaveMatch(t, 5, true).Learned.Count, "once per ticket");
            Assert.AreEqual(0, sim.LeaveMatch(Buy(sim, 2, 0, WatchSeat.Stand, 0, true), 5, true).Learned.Count, "once per week");
            sim = Reload(sim);
            Assert.IsFalse(sim.League.CanLearn(sim.Club.Players[0], sim.Day), "saved");
            Assert.IsTrue(sim.League.CanLearn(sim.Club.Players[0], sim.Day + 7));

            sim.League.StartSeason(sim.Day, 2, null);
            for (int i = 0; i < 7; i++) sim.AdvanceDay();
            Assert.AreEqual(0, sim.LeaveMatch(Buy(sim, 1, 0, WatchSeat.Stand, 0, true), 5, true).Learned.Count, "a lower league teaches nothing");
        }

        [Test]
        public void GuessesCountOnce()
        {
            var sim = Club();
            var t = Buy(sim, 1, 0, WatchSeat.Stand, 1);
            sim.LeaveMatch(t, 3, false);
            Assert.AreEqual(0, sim.League.Guesses, "we don't know the result yet");
            Assert.IsTrue(sim.LeaveMatch(t, 5, true).GuessCounted);
            Assert.IsFalse(sim.LeaveMatch(t, 5, true).GuessCounted);
            Buy(sim, 1, 1, WatchSeat.Stand, 2); Buy(sim, 1, 2); // not visited; no guess
            int right = sim.League.Tickets.Count(x => x.GuessRight);
            PlayTheRound(sim);
            Assert.AreEqual((2, right), (sim.League.Guesses, sim.League.GuessesRight));
            var copy = Reload(sim);
            Assert.AreEqual((2, right), (copy.League.Guesses, copy.League.GuessesRight));
        }

        [Test]
        public void DamagedTicketsAreDropped_OldSavesLoad()
        {
            var sim = Club(); Buy(sim, 1);
            int Left(System.Action<WatchTicketSaveData> change) => Reload(sim, s => change(s.league.tickets[0])).League.Tickets.Count;
            Assert.AreEqual(1, Left(_ => { }));
            Assert.AreEqual(0, Left(t => t.games = "HHHX"));
            Assert.AreEqual(0, Left(t => t.games = t.games == "HHHHH" ? "AAAAA" : "HHHHH"));
            Assert.AreEqual(0, Left(t => t.start = null));
            Assert.AreEqual(0, Left(t => t.start.ours[0].skill = float.NaN));
            Assert.AreEqual(0, Left(t => t.away = t.home));
            Assert.AreEqual(0, Left(t => t.division = 7));
            Assert.AreEqual(0, Left(t => t.round = 5));
            Assert.AreEqual(0, Left(t => t.seat = 9));
            var old = Reload(sim, s => { s.league.tickets = null; s.league.guesses = -3; });
            Assert.AreEqual((0, 0), (old.League.Tickets.Count, old.League.Guesses));
            PlayTheRound(old);
        }

        [Test]
        public void TheMoodRisesAtTheRightMoment_AndSinksWithNoiseInARally()
        {
            var m = new CrowdMood();
            Assert.AreEqual(FanEffect.Alone, m.Do(FanAction.Clap), "nothing has happened yet");
            m.RallyStarts();
            Assert.AreEqual(FanEffect.TooLoud, m.Do(FanAction.Cheer));
            Assert.AreEqual(CrowdMood.Start - CrowdMood.Noise, m.Value, 1e-5f);
            m.PointOver(false, false); float before = m.Value;
            Assert.AreEqual(FanEffect.Joined, m.Do(FanAction.Clap)); Assert.AreEqual(before + CrowdMood.Clap, m.Value, 1e-5f);
            Assert.AreEqual(FanEffect.Alone, m.Do(FanAction.Clap), "each once per point");
            Assert.AreEqual(FanEffect.Joined, m.Do(FanAction.Flag));
            m.PointOver(true, false); before = m.Value;
            m.Do(FanAction.Clap); Assert.AreEqual(before + CrowdMood.Clap * CrowdMood.OursFactor, m.Value, 1e-5f, "more for our team");
            m.Tick(CrowdMood.Moment + 0.1f);
            Assert.IsFalse(m.RightMoment); Assert.AreEqual(FanEffect.Alone, m.Do(FanAction.Cheer), "too late");
            before = m.Value; m.Tick(10f); Assert.Less(m.Value, before);
            for (int i = 0; i < 100; i++) { m.RallyStarts(); m.Do(FanAction.Cheer); }
            Assert.AreEqual(0f, m.Value);
        }

        [Test]
        public void AFullMoodStartsAWave()
        {
            var m = new CrowdMood(); int points = 0;
            while (m.Waves == 0 && points < 50) { m.RallyStarts(); m.PointOver(points++ % 2 == 0, false); foreach (FanAction a in System.Enum.GetValues(typeof(FanAction))) if (m.Waves == 0) m.Do(a); m.Tick(8f); }
            Assert.AreEqual(1, m.Waves); Assert.AreEqual(CrowdMood.AfterWave, m.Value, 0.05f);
            Assert.That(points, Is.InRange(2, 8), "a busy fan sees one within a game");
        }

        [Test]
        public void TheTextsAreGerman()
        {
            var de = new LocTable(System.IO.File.ReadAllText("Assets/Trainoro/Resources/Text/de.txt"));
            Assert.AreEqual("NÄCHSTE SPIELE  ·  in 1 Tag  ·  setz dich in die Halle und schau zu  ·  Plätze $4 oder $16", de.Translate("NEXT MATCHES  ·  in 1 day  ·  sit in the hall and watch  ·  seats $4 or $16"));
            Assert.AreEqual("<color=#AABBCC>Siegprämie</color>\n<size=28><b>$1,500</b></size>\n<color=#AABBCC>jetzt $50</color>", de.Translate("<color=#AABBCC>Win bonus</color>\n<size=28><b>$1,500</b></size>\n<color=#AABBCC>now $50</color>"));
            Assert.AreEqual("Ansicht: von oben", de.Translate("View: From above"));
            string end = de.Translate("Port Vesper World Club wins, and you were there!\nYour guess was wrong.  1 of 3 right so far.\nThe next step: the Regional league.");
            foreach (string english in new[] { " and ", " right ", " step", " was " }) StringAssert.DoesNotContain(english, end);
        }

        [Test]
        public void BothTeamsShirtsCanBeToldApart()
        {
            var rng = new SimRandom(4u); int alike = 0;
            for (int i = 0; i < 3000; i++)
            {
                var (h, a) = ClubLifeDirector.ShirtColours(ClubEmblemDesign.Random(rng, "AB"), ClubEmblemDesign.Random(rng, "CD"));
                Color x = ClubLifeDirector.KitColour(h), y = ClubLifeDirector.KitColour(a);
                if (new Vector3(x.r - y.r, x.g - y.g, x.b - y.b).magnitude < 0.45f) alike++;
            }
            Assert.Less(alike, 30, "at most one match in a hundred");
        }

        /// <summary>*Simulated:* a visit every week with the squad is a small help, not a way round training.</summary>
        [Test]
        public void AVisitEveryWeekAddsLittle()
        {
            float Season(bool visits)
            {
                var sim = Club(3u);
                for (int day = 0; day < 98; day++)
                {
                    if (visits && day % 7 == 1 && sim.League.NextMatches(3).Count > 0 && sim.League.TicketFor(sim.League.NextMatches(3)[0].home, sim.League.NextMatches(3)[0].away) == null)
                        sim.LeaveMatch(Buy(sim, 3, 0, WatchSeat.Stand, 0, true), 5, true);
                    sim.AdvanceDay();
                }
                return sim.Club.Players.Where(p => p.Id >= 900 && p.Id < 903).Sum(p => p.Skill - 24f);
            }
            float with = Season(true), without = Season(false);
            TestContext.WriteLine($"skill gained in 14 weeks by three players: {without:0.00} without, {with:0.00} with a visit a week");
            Assert.Greater(with, without);
            Assert.Less(with, without * 1.35f);
        }
    }
}
