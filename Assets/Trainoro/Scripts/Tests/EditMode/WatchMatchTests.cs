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

        // ---------------------------------------------------------------- MATCH-008

        static string Points(LiveMatch m) { var s = ""; while (!m.Over) { if (m.KeyPoint) m.SkipKeyPoint(); s += m.PlayPoint() ? "1" : "0"; } return s + m.Games; }

        [Test]
        public void AMatchGoesOnWhereWeLeftIt_AlsoAfterLoading()
        {
            for (uint seed = 1; seed <= 6; seed++)
            {
                var sim = Club(seed);
                var t = Buy(sim, 2, 1);
                string whole = Points(sim.League.WatchMatch(t));
                int all = whole.Length - t.Games.Length;
                Assert.IsFalse(t.Begun);
                for (int stop = 1; stop < all; stop += 7)
                {
                    t.Left = null;
                    var m = sim.League.WatchMatch(t); string first = "";
                    for (int i = 0; i < stop; i++) { if (m.KeyPoint) m.SkipKeyPoint(); first += m.PlayPoint() ? "1" : "0"; }
                    sim.League.KeepPlace(t, m);
                    Assert.IsTrue(t.Begun); Assert.AreEqual((m.GamesUs, m.GamesThem), (t.HomeSoFar, t.AwaySoFar));
                    Assert.AreEqual(whole, first + Points(sim.League.WatchMatch(t)));
                    var copy = Reload(sim); var u = copy.League.Tickets[0];
                    var on = copy.League.WatchMatch(u);
                    Assert.AreEqual((m.GamesUs, m.GamesThem, m.PointsUs, m.PointsThem, m.Us.Name), (on.GamesUs, on.GamesThem, on.PointsUs, on.PointsThem, on.Us.Name));
                    Assert.AreEqual(whole, first + Points(on));
                }
                PlayTheRound(sim);
                Assert.AreEqual((t.HomeGames, t.AwayGames), (sim.League.Row(t.HomeId).GamesFor, sim.League.Row(t.HomeId).GamesAgainst));
            }
        }

        [Test]
        public void ADamagedOrFinishedPlaceStartsFromTheBeginning()
        {
            var sim = Club(); var t = Buy(sim, 1);
            var m = sim.League.WatchMatch(t);
            sim.League.KeepPlace(t, m); Assert.IsFalse(t.Begun, "nothing seen yet");
            for (int i = 0; i < 30; i++) m.PlayPoint();
            sim.League.KeepPlace(t, m);
            bool Begun(System.Action<WatchTicketSaveData> change) { var l = Reload(sim, s => change(s.league.tickets[0])).League; Assert.AreEqual(1, l.Tickets.Count); return l.Tickets[0].Begun; }
            Assert.IsTrue(Begun(_ => { }));
            Assert.IsFalse(Begun(s => s.left = null));
            Assert.IsFalse(Begun(s => s.left = new LiveMatchSaveData()));
            Assert.IsFalse(Begun(s => s.left.form = float.NaN));
            Assert.IsFalse(Begun(s => s.left.pointsUs = 40));
            m.Finish(); int before = t.HomeSoFar + t.AwaySoFar;
            sim.League.KeepPlace(t, m);
            Assert.AreEqual(before, t.HomeSoFar + t.AwaySoFar, "a finished match is no place to go on");
        }

        static bool AllPassesOf(ClubSimulation sim, int days, List<(int day, FreePass pass)> got)
        {
            sim.League.PassArrived += p => got.Add((sim.Day, p));
            for (int i = 0; i < days; i++) { sim.Ledger.Add(3000, "test"); sim.AdvanceDay(); }
            return got.Count > 0;
        }

        [Test]
        public void PassesComeEveryThreeToFiveWeeks_TheFirstIsTheBest()
        {
            var kinds = new HashSet<(WatchSeat, bool)>(); var gaps = new HashSet<int>();
            for (uint seed = 1; seed <= 8; seed++)
            {
                var sim = Club(seed); sim.League.PassesOn = true;
                int start = sim.League.SeasonStartDay;
                var got = new List<(int day, FreePass pass)>();
                sim.League.PassArrived += p =>
                {
                    var lg = sim.League;
                    Assert.AreEqual(6, lg.RoundDay(lg.RoundsPlayed) - sim.Day, "nearly a week to use it");
                    Assert.AreEqual(lg.Division == 3 ? 2 : 3, p.Division);
                    Assert.IsTrue(lg.NextMatches(p.Division).Contains((p.HomeId, p.AwayId)));
                    float Of((int home, int away) m) => lg.RivalStrength(lg.Rival(m.home)) + lg.RivalStrength(lg.Rival(m.away));
                    Assert.AreEqual(lg.NextMatches(p.Division).Max(Of), Of((p.HomeId, p.AwayId)), 1e-3f);
                };
                Assert.IsTrue(AllPassesOf(sim, 400, got));
                Assert.That(got[0].day - start, Is.InRange(7, 14));
                Assert.AreEqual((WatchSeat.Court, true), (got[0].pass.Seat, got[0].pass.Squad));
                for (int i = 1; i < got.Count; i++) { int g = got[i].day - got[i - 1].day; gaps.Add(g); Assert.GreaterOrEqual(g, 21); Assert.LessOrEqual(g, 35 + 7 + sim.League.Settings.breakDays); }
                foreach (var g in got.Skip(1)) kinds.Add((g.pass.Seat, g.pass.Squad));
            }
            Assert.AreEqual(4, kinds.Count); Assert.IsTrue(gaps.IsSupersetOf(new[] { 21, 28, 35 }));
        }

        [Test]
        public void APassIsFree_UsedOnce_AndEndsWithTheMatchDay()
        {
            var sim = Club(); var lg = sim.League;
            Assert.IsFalse(sim.TryUsePass(true, 0, out _, out string no)); Assert.IsNotEmpty(no);
            sim.Ledger.Add(-sim.Ledger.Money, "test");
            Assert.IsTrue(lg.GivePass(WatchSeat.Court, true, sim.Club));
            sim = Reload(sim); lg = sim.League;
            var p = lg.OpenPass; Assert.IsNotNull(p, "saved");
            Assert.IsTrue(sim.TryUsePass(false, 2, out var t, out _));
            Assert.AreEqual((0, 0, WatchSeat.Court, 3, false, 2, 3), (sim.Ledger.Money, t.Price, t.Seat, t.Squad.Count, t.ForHome, t.Guess, t.Division));
            Assert.IsNull(lg.OpenPass); Assert.IsFalse(sim.TryUsePass(true, 0, out _, out _), "once");
            Assert.AreEqual(3, sim.LeaveMatch(t, 2, false).Learned.Count);

            Assert.IsTrue(lg.GivePass(WatchSeat.Stand, false, sim.Club), "another match");
            Assert.AreNotEqual(p.HomeId, lg.OpenPass.HomeId); Assert.IsFalse(lg.OpenPass.Squad);
            PlayTheRound(sim);
            Assert.IsNull(lg.OpenPass, "it ends with the match day");
            Assert.IsNull(Reload(sim).League.OpenPass);

            sim.Ledger.Add(5000, "test");
            for (int i = 0; i < 4; i++) Buy(sim, 3, i);
            Assert.IsFalse(lg.GivePass(WatchSeat.Stand, false, sim.Club), "we have them all");
            lg.StartSeason(sim.Day, 3, null);
            Assert.IsTrue(lg.GivePass(WatchSeat.Stand, true, sim.Club)); Assert.AreEqual(2, lg.OpenPass.Division, "our own league can't be visited");
        }

        [Test]
        public void WithoutASquadAPassIsForUsAlone_DamagedPassesAreDropped()
        {
            var sim = Club(); var lg = sim.League;
            lg.GivePass(WatchSeat.Court, true, sim.Club);
            bool There(System.Action<LeagueSaveData> change) => Reload(sim, s => change(s.league)).League.OpenPass != null;
            Assert.IsTrue(There(_ => { }));
            Assert.IsFalse(There(s => s.pass = null));
            Assert.IsFalse(There(s => s.pass.seat = 7));
            Assert.IsFalse(There(s => s.pass.round = 3));
            Assert.IsFalse(There(s => s.pass.division = 9));
            Assert.IsFalse(There(s => s.pass.away = s.pass.home));
            var late = Reload(sim, s => s.league.nextPassDay = 99999999); late.League.PassesOn = true;
            Assert.IsTrue(AllPassesOf(late, 60, new List<(int, FreePass)>()));
            var alone = Reload(sim, s => s.club.players.Clear());
            Assert.IsTrue(alone.League.GivePass(WatchSeat.Court, true, alone.Club)); Assert.IsFalse(alone.League.OpenPass.Squad);
        }

        [Test]
        public void PassesChangeNoOtherResult()
        {
            for (uint seed = 1; seed <= 4; seed++)
            {
                var a = Club(seed); var b = Club(seed); b.League.PassesOn = true;
                for (int i = 0; i < 80; i++) { a.AdvanceDay(); b.AdvanceDay(); }
                Assert.Greater(b.League.PassesGiven, 1); Assert.AreEqual(0, a.League.PassesGiven);
                Assert.AreEqual(a.League.Rng.State, b.League.Rng.State); Assert.AreEqual(a.Ledger.Money, b.Ledger.Money);
                foreach (int id in a.League.Clubs.Select(c => c.Id)) Assert.AreEqual(Row(a.League, id), Row(b.League, id));
            }
        }

        /// <summary>*Simulated:* every pass used for a season.</summary>
        [Test]
        public void UsingEveryPassIsASmallGift()
        {
            float Season(bool use, out int money, out int n)
            {
                var sim = Club(3u); sim.League.PassesOn = true; n = 0;
                for (int day = 0; day < 98; day++)
                {
                    sim.AdvanceDay();
                    if (use && sim.TryUsePass(true, 0, out var t, out _)) { n++; sim.LeaveMatch(t, 5, true); }
                }
                money = sim.Ledger.Money;
                return sim.Club.Players.Where(p => p.Id >= 900 && p.Id < 903).Sum(p => p.Skill - 24f);
            }
            float with = Season(true, out int rich, out int used), without = Season(false, out int plain, out _);
            TestContext.WriteLine($"{used} passes in 14 weeks: skill {without:0.00} -> {with:0.00}, money {plain} -> {rich}");
            Assert.That(used, Is.InRange(2, 5));
            Assert.Less(with, without * 1.1f);
        }

        [Test]
        public void OnlyPlayersWhoGotBetterAreNamed() // KI-222
        {
            var r = new WatchReport();
            Assert.IsNull(WatchMatchUI.Learned(r));
            r.Learned.Add(("Ann", 0f)); Assert.AreEqual("Your players enjoyed the match.", WatchMatchUI.Learned(r));
            r.Learned.Add(("Ben", 0.04f)); Assert.AreEqual($"Your players learned: Ben +{0.04f:0.00}", WatchMatchUI.Learned(r));
        }

        [Test]
        public void ThePassTextsAreGerman()
        {
            var de = new LocTable(System.IO.File.ReadAllText("Assets/Trainoro/Resources/Text/de.txt"));
            Assert.AreEqual("<b>FREIKARTEN</b> für dich und dein Team: A Club gegen B Club, Liga International. <b>Tippe zum Hingehen</b> (noch 6 Tage).",
                de.Translate("<b>FREE PASS</b> for you and your team: A Club vs B Club, International league. <b>Tap to go</b> (6 days left)."));
            Assert.AreEqual("<b>FREIKARTE</b> für dich: A Club gegen B Club, Liga National. <b>Tippe zum Hingehen</b> (noch 1 Tag).",
                de.Translate("<b>FREE PASS</b> for you: A Club vs B Club, National league. <b>Tap to go</b> (1 day left)."));
            Assert.AreEqual("FREIKARTE", de.Translate("FREE PASS"));
            Assert.AreEqual("WEITER bei 2 : 1", de.Translate("GO ON at 2 : 1"));
        }
    }
}
