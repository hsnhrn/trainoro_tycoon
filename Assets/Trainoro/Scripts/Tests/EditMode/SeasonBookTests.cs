using System;
using System.Linq;
using NUnit.Framework;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>REVIEW-001 (DR-101) the season's review and records; AWAY-001 (DR-100) income while the game was closed.</summary>
    public class SeasonBookTests
    {
        TestData _data;
        [SetUp] public void SetUp() => _data = new TestData();
        [TearDown] public void TearDown() => _data.Dispose();

        ClubSimulation Club(int skill = 50, uint seed = 11u)
        {
            var sim = new ClubSimulation(50000, _data.Find, new ClubSettings(), seed);
            sim.AddFacility(_data.Facility(3, 20, 3));
            sim.EnsureStarted();
            var save = sim.CreateSaveData();
            save.club.players.Clear();
            for (int i = 0; i < 3; i++)
                save.club.players.Add(new PlayerSaveData { id = 900 + i, name = $"Player {i}", age = 20, skill = skill - i * 8, potential = skill + 20, wage = 0, contractEndDay = 9999 });
            sim.Restore(save);
            sim.LeagueEnabled = true;
            return sim;
        }

        [Test]
        public void AFinishedSeason_GivesAReview_ThatMatchesTheTable()
        {
            var sim = Club();
            SeasonReview r = null;
            sim.SeasonBook.Ready += x => r = x;
            int won = 0, lost = 0, gamesWon = 0;
            sim.League.MatchPlayed += (m, _) => { bool home = m.HomeId == League.Us; if (m.Won(League.Us)) won++; else lost++; gamesWon += home ? m.HomeGames : m.AwayGames; };
            for (int i = 0; i < 130 && r == null; i++)
            {
                sim.AdvanceDay();
                if (i == 40) sim.Restore(JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(sim.CreateSaveData()))); // loading in between loses nothing
            }
            Assert.IsNotNull(r);
            Assert.AreEqual(1, r.season);
            Assert.AreEqual((won, lost), (r.won, r.lost));
            Assert.AreEqual(gamesWon, r.gamesFor);
            Assert.IsNotEmpty(r.bestPlayer);
            Assert.GreaterOrEqual(r.bestWon * 3, gamesWon, "the best of three has at least a third");
            Assert.IsNotEmpty(r.matchOpponent);
            Assert.Greater(r.matchUs, r.matchThem);
            Assert.IsNotEmpty(r.improved);
            Assert.AreEqual(0, r.records.Count, "the first season sets the records");
            Assert.AreEqual(r.won, sim.SeasonBook.Record(0));
            var again = Club(seed: 3u);
            again.Restore(JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(sim.CreateSaveData())));
            Assert.AreEqual(r.bestPlayer, again.SeasonBook.Last.bestPlayer);
        }

        [Test]
        public void ReviewsAreLimited_AndOldOrDamagedSavesWork()
        {
            var sim = Club();
            var save = sim.CreateSaveData();
            save.seasonBook = null;
            Assert.DoesNotThrow(() => sim.Restore(save));
            save.seasonBook = new SeasonBookSaveData { running = true, now = null };
            save.seasonBook.reviews.Add(null); save.seasonBook.reviews.Add(new SeasonReview { division = 99, records = new System.Collections.Generic.List<int> { 77 }, bestPlayer = null });
            Assert.DoesNotThrow(() => sim.Restore(save));
            Assert.AreEqual(3, sim.SeasonBook.Last.division);
            Assert.AreEqual(0, sim.SeasonBook.Last.records.Count);
            for (int i = 0; i < 1300; i++) sim.AdvanceDay();
            Assert.LessOrEqual(sim.SeasonBook.Reviews.Count, SeasonBook.KeepReviews);
        }

        [Test]
        public void AwayHours_AreLimited_AndSafe()
        {
            var now = new DateTime(2026, 12, 26, 12, 0, 0, DateTimeKind.Utc);
            string Before(double h) => now.AddHours(-h).ToString("o");
            Assert.AreEqual(3f, AwayIncome.Hours(Before(3), now), 0.01f);
            Assert.AreEqual(AwayIncome.MaxHours, AwayIncome.Hours(Before(500), now));
            Assert.AreEqual(0f, AwayIncome.Hours(Before(0.2), now), "a short break is no absence");
            Assert.AreEqual(0f, AwayIncome.Hours(Before(-5), now), "clock set back");
            foreach (var bad in new[] { null, "", "yesterday" }) Assert.AreEqual(0f, AwayIncome.Hours(bad, now));
        }

        [Test]
        public void AwayIncome_IsTheUsualProfit_AndNeverALoss()
        {
            var rich = Club();
            for (int i = 0; i < 20; i++) { rich.AdvanceDay(); rich.Ledger.Add(1000, "test", FinanceCategory.MemberFees); }
            rich.AdvanceDay();
            var now = DateTime.UtcNow;
            int before = rich.Ledger.Money, day = rich.Day;
            int paid = AwayIncome.Pay(rich, now.AddHours(-4).ToString("o"), now);
            float profit = Honours.AverageProfit(rich);
            Assert.AreEqual(profit * 4f, paid, profit * 0.2f);
            Assert.AreEqual(before + paid, rich.Ledger.Money);
            Assert.AreEqual(day, rich.Day);
            var poor = Club();
            for (int i = 0; i < 10; i++) { poor.AdvanceDay(); poor.Ledger.Add(-3000, "test", FinanceCategory.Wages); }
            Assert.AreEqual(0, AwayIncome.Pay(poor, now.AddHours(-8).ToString("o"), now));
        }
    }
}
