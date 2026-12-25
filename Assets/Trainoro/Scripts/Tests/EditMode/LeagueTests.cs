using System.Linq;
using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>SYS-004 (Feature_Competitions.md, DR-035): match model, season, standings, rival training, promotion, tournaments, save.</summary>
    public class LeagueTests
    {
        TestData _data;
        [SetUp] public void SetUp() => _data = new TestData();
        [TearDown] public void TearDown() => _data.Dispose();

        /// <summary>A club with a hall and <paramref name="squad"/> players of the given skill; league on.</summary>
        ClubSimulation Club(int squadSkill, int squad = 3, int money = 50000, uint seed = 11u, float reputation = 0f, ClubSettings settings = null)
        {
            var sim = new ClubSimulation(money, _data.Find, settings ?? new ClubSettings(), seed);
            sim.AddFacility(_data.Facility(3, 20, 3));
            sim.EnsureStarted();
            var save = sim.CreateSaveData();
            save.club.reputation = reputation;
            save.club.players.Clear();
            for (int i = 0; i < squad; i++)
                save.club.players.Add(new PlayerSaveData { id = 900 + i, name = $"Player {i}", age = 20, skill = squadSkill, potential = squadSkill, wage = 0, contractEndDay = 9999 });
            sim.Restore(save);
            sim.LeagueEnabled = true;
            return sim;
        }

        [Test]
        public void WinChance_FollowsTheFormula()
        {
            Assert.AreEqual(0.5f, League.WinChance(40f, 40f, 25f), 1e-5);
            Assert.AreEqual(1f / 1.1f, League.WinChance(65f, 40f, 25f), 1e-4, "25 better: 10:1");
            Assert.Less(League.WinChance(30f, 40f, 25f), 0.5f);
        }

        [Test]
        public void Season_Has14WeeklyRounds_AndAConsistentTable()
        {
            var sim = Club(25);
            sim.AdvanceDay(); // starts the season
            var lg = sim.League;
            Assert.IsTrue(lg.Started);
            Assert.AreEqual(8, lg.Table.Count);
            Assert.AreEqual(14, lg.Rounds);
            for (int d = 0; d < 14 * 7; d++) sim.AdvanceDay();
            Assert.AreEqual(14, lg.RoundsPlayed);
            Assert.AreEqual(14 * 4, lg.Results.Count, "4 matches a round");
            foreach (var s in lg.Table) Assert.AreEqual(14, s.Played, $"club {s.ClubId}");
            Assert.AreEqual(lg.Table.Sum(s => s.Won), lg.Table.Sum(s => s.Lost), "every match has one winner");
            foreach (var m in lg.Results) Assert.IsTrue(m.HomeGames == 5 ^ m.AwayGames == 5, "first to 5");
            // Everyone meets everyone twice, once at home.
            foreach (var r in lg.Rivals)
            {
                Assert.AreEqual(1, lg.Results.Count(m => m.HomeId == League.Us && m.AwayId == r.Id));
                Assert.AreEqual(1, lg.Results.Count(m => m.HomeId == r.Id && m.AwayId == League.Us));
            }
            var sorted = lg.Sorted();
            for (int i = 1; i < sorted.Count; i++) Assert.GreaterOrEqual(sorted[i - 1].Points, sorted[i].Points);
        }

        [Test]
        public void StrongerSquad_WinsMore()
        {
            var weak = Club(5, seed: 3u);
            var strong = Club(60, seed: 3u);
            for (int d = 0; d < 14 * 7 + 1; d++) { weak.AdvanceDay(); strong.AdvanceDay(); }
            int weakWins = weak.League.Row(League.Us).Won, strongWins = strong.League.Row(League.Us).Won;
            TestContext.WriteLine($"skill 5: {weakWins}/14 wins (pos {weak.League.Position(League.Us)}), skill 60: {strongWins}/14 (pos {strong.League.Position(League.Us)})");
            Assert.Greater(strongWins, weakWins + 6);
            Assert.LessOrEqual(strong.League.Position(League.Us), 2);
        }

        [Test]
        public void ShortSquad_LosesTheEmptyGames()
        {
            var sim = Club(80, squad: 1);
            for (int d = 0; d < 7 * 7 + 1; d++) sim.AdvanceDay();
            foreach (var m in sim.League.Results.Where(r => r.Involves(League.Us)))
                Assert.LessOrEqual(m.HomeId == League.Us ? m.HomeGames : m.AwayGames, 3, "one player can win at most 3 of 9");
        }

        [Test]
        public void Rivals_ImproveWithTheirCoachBudget()
        {
            var sim = Club(25);
            sim.Transfers.Settings.windowDays = sim.Transfers.Settings.breakDaysAfter = 0; // no transfers: only coaching changes the teams
            sim.AdvanceDay();
            var rich = sim.League.Rivals.OrderByDescending(r => r.CoachBudget).First();
            var poor = sim.League.Rivals.OrderBy(r => r.CoachBudget).First();
            float richBefore = rich.Players.Sum(p => p.Skill), poorBefore = poor.Players.Sum(p => p.Skill);
            for (int d = 0; d < 70; d++) sim.AdvanceDay();
            float richGain = rich.Players.Sum(p => p.Skill) - richBefore, poorGain = poor.Players.Sum(p => p.Skill) - poorBefore;
            Assert.Greater(richGain, 0f, "rivals keep improving every week");
            TestContext.WriteLine($"rich ${rich.CoachBudget}/day: +{richGain:0.0}; poor ${poor.CoachBudget}/day: +{poorGain:0.0}");
            Assert.Greater(sim.League.RivalBonus(rich), sim.League.RivalBonus(poor));
        }

        [Test]
        public void PerformanceCoach_AddsAMatchBonus()
        {
            var sim = Club(25);
            float without = sim.League.OurStrength(sim.Club);
            var cand = sim.Club.CoachCandidates.First(c => c.Role == CoachRole.Performance);
            Assert.IsTrue(sim.TryHireCoach(cand.Id, out string r), r);
            Assert.AreEqual(without + 2f * cand.Stars, sim.League.OurStrength(sim.Club), 1e-3);
        }

        [Test]
        public void SeasonEnd_PaysPrizes_PromotesWithEnoughReputation()
        {
            var settings = new ClubSettings();
            settings.league.divisions[1].rivalSkillMin = 75; settings.league.divisions[1].rivalSkillMax = 95; // so the club enters Local
            var sim = Club(70, reputation: 40f, settings: settings); // far too strong for Local, reputation above Regional's 25
            int start = sim.Ledger.Money;
            int change = 0, pos = 0;
            sim.League.SeasonEnded += (p, c) => { pos = p; change = c; };
            for (int d = 0; d < 14 * 7 + 8; d++) sim.AdvanceDay();
            Assert.AreEqual(1, pos);
            Assert.AreEqual(1, change);
            Assert.AreEqual(1, sim.League.Division, "promoted to Regional");
            Assert.AreEqual(2, sim.League.Season);
            Assert.Greater(sim.Ledger.Finance.Total(30).Get(FinanceCategory.Prizes) + sim.Ledger.Finance.Open.Get(FinanceCategory.Prizes), 0);
        }

        [Test]
        public void SecondSeason_PlaysItsMatches()
        {
            var sim = Club(40);
            for (int d = 0; d < 14 * 7 + 8; d++) sim.AdvanceDay();
            var lg = sim.League;
            Assert.AreEqual(2, lg.Season);
            for (int d = 0; d < 3 * 7; d++) sim.AdvanceDay();
            Assert.GreaterOrEqual(lg.RoundsPlayed, 2, "KI-059: the new season's rounds are played");
            Assert.AreEqual(lg.RoundsPlayed, lg.Row(League.Us).Played);
            Assert.AreEqual(2, lg.Season, "no empty season ended in between");
        }

        [Test]
        public void StuckSave_FromKI059_ResumesTheSeason()
        {
            var sim = Club(40);
            sim.AdvanceDay();
            var save = sim.CreateSaveData();
            save.league.roundsPlayed = 14; // the bug: a fresh table with every round marked as played
            var copy = new ClubSimulation(0, _data.Find, new ClubSettings(), 11u);
            copy.AddFacility(_data.Facility(3, 0, 3));
            copy.Restore(save);
            copy.LeagueEnabled = true;
            Assert.AreEqual(0, copy.League.RoundsPlayed);
            for (int d = 0; d < 8; d++) copy.AdvanceDay();
            Assert.AreEqual(1, copy.League.Row(League.Us).Played);
        }

        [Test]
        public void Promotion_NeedsTheNextDivisionsReputation()
        {
            var settings = new ClubSettings();
            settings.league.divisions[1].minReputation = 99; // out of reach for this club
            var sim = Club(70, reputation: 0f, settings: settings);
            int pos = 0;
            sim.League.SeasonEnded += (p, c) => pos = p;
            for (int d = 0; d < 14 * 7 + 8; d++) sim.AdvanceDay();
            Assert.AreEqual(1, pos, "won the division");
            Assert.Less(sim.Club.Reputation, 99f);
            Assert.AreEqual(0, sim.League.Division, "won Local but not known enough for Regional");
        }

        [Test]
        public void Tournament_EveryFourWeeks_PrizeOnlyForOurPlacings()
        {
            var sim = Club(90, reputation: 10f);
            TournamentResult res = null; int prize = -1;
            sim.League.TournamentPlayed += (t, p) => { res = t; prize = p; };
            for (int d = 0; d < 30; d++) sim.AdvanceDay();
            Assert.IsNotNull(res, "one tournament within 30 days");
            if (res.WinnerClubId == League.Us) Assert.AreEqual(sim.League.Current.tournamentPrize + (res.RunnerUpClubId == League.Us ? sim.League.Current.tournamentPrize / 2 : 0), prize);
            else if (res.RunnerUpClubId != League.Us) Assert.AreEqual(0, prize);
        }

        [Test]
        public void Winning_RaisesTheReputationTarget()
        {
            var sim = Club(80, reputation: 10f);
            for (int d = 0; d < 5 * 7 + 1; d++) sim.AdvanceDay();
            Assert.Greater(sim.Club.LastReputation.competition, 0f, "a winning streak counts for reputation");
            var loser = Club(1, reputation: 10f);
            for (int d = 0; d < 5 * 7 + 1; d++) loser.AdvanceDay();
            Assert.Less(loser.Club.LastReputation.competition, 0f);
        }

        [Test]
        public void Save_V10_RoundTrip_KeepsTheSeason()
        {
            var sim = Club(30);
            for (int d = 0; d < 40; d++) sim.AdvanceDay();
            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out string error), error);
            var copy = new ClubSimulation(0, _data.Find, new ClubSettings(), 11u);
            copy.AddFacility(_data.Facility(3, 0, 3));
            copy.Restore(data);
            copy.LeagueEnabled = true;
            var a = sim.League; var b = copy.League;
            Assert.AreEqual(a.Season, b.Season);
            Assert.AreEqual(a.RoundsPlayed, b.RoundsPlayed);
            Assert.AreEqual(a.Rivals.Count, b.Rivals.Count);
            Assert.AreEqual(a.Rivals[0].Name, b.Rivals[0].Name);
            Assert.AreEqual(a.Rivals[0].Players[0].Skill, b.Rivals[0].Players[0].Skill, 1e-4);
            Assert.AreEqual(a.Results.Count, b.Results.Count);
            Assert.AreEqual(a.Row(League.Us).Points, b.Row(League.Us).Points);
            Assert.AreEqual(a.Rng.State, b.Rng.State, "the season continues identically");
        }

        [Test]
        public void V9Save_StartsTheLeagueNextDay()
        {
            var sim = Club(30);
            var data = sim.CreateSaveData();
            data.version = 9;
            data.league = null;
            Assert.IsTrue(SaveService.TryFromJson(JsonUtility.ToJson(data), out var loaded, out string error), error);
            var copy = new ClubSimulation(0, _data.Find, new ClubSettings(), 11u);
            copy.AddFacility(_data.Facility(3, 0, 3));
            copy.Restore(loaded);
            copy.LeagueEnabled = true;
            Assert.IsFalse(copy.League.Started);
            copy.AdvanceDay();
            Assert.IsTrue(copy.League.Started);
            Assert.AreEqual(0, copy.League.Division, "a small club starts in Local");
        }

        [Test]
        public void EstablishedClub_EntersTheDivisionItsSquadAndReputationFit()
        {
            // The user's save: reputation 84, team ~65. A typical rival (skill + coaching bonus): Regional ~42, National ~65.5.
            var sim = Club(65, reputation: 84f);
            sim.AdvanceDay();
            Assert.AreEqual(1, sim.League.Division, "Regional: known enough for International, not strong enough for National");
            var star = Club(80, reputation: 84f);
            star.AdvanceDay();
            Assert.AreEqual(2, star.League.Division, "National");
            var famousButWeak = Club(30, reputation: 84f);
            famousButWeak.AdvanceDay();
            Assert.AreEqual(0, famousButWeak.League.Division, "reputation alone doesn't skip divisions");
        }
    }
}
