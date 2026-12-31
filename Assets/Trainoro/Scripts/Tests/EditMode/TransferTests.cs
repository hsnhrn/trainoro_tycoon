using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>REGION-001: transfer windows, values, buying and selling players, and training programs.</summary>
    public class TransferTests
    {
        TestData _data;
        [SetUp] public void SetUp() => _data = new TestData();
        [TearDown] public void TearDown() => _data.Dispose();

        ClubSimulation NewSim(int money = 100000, uint seed = 5u)
        {
            var sim = new ClubSimulation(money, _data.Find, new ClubSettings(), seed) { ClubFurnisher = null };
            sim.AddFacility(new FacilityState("training_hall_1", _data.Hall, new HallLayout(TestData.GridWidth, TestData.GridDepth), 1, 3));
            sim.EnsureStarted();
            sim.LeagueEnabled = true;
            sim.AdvanceDay();
            return sim;
        }

        static ClubPlayer Give(ClubSimulation sim, float skill, int potential = 60, int age = 20) =>
            sim.Club.AddPlayer("Test " + sim.Club.Players.Count, age, skill, potential, sim.Club.MarketWage(skill), 300, sim.Day, 0).Settled();

        static void ToWindow(ClubSimulation sim, bool open = true)
        {
            for (int i = 0; i < 200 && sim.Transfers.IsOpen(sim.Day) != open; i++) sim.AdvanceDay();
            Assert.AreEqual(open, sim.Transfers.IsOpen(sim.Day));
        }

        static List<string> AllPlayers(ClubSimulation sim) => sim.League.Clubs.SelectMany(c => c.Players).Select(p => $"r{p.Id}")
            .Concat(sim.Transfers.FreeAgents.Select(p => $"r{p.Id}")).ToList();

        // ---------------------------------------------------------------- Windows and value

        [Test]
        public void Windows_TwoOfFourteenDaysASeason()
        {
            var sim = NewSim();
            while (sim.League.Season < 2) sim.AdvanceDay();
            int start = sim.League.SeasonStartDay, open = 0, changes = 0;
            bool was = sim.Transfers.IsOpen(start);
            for (int d = start; d < sim.League.SeasonEndDay; d++)
            {
                bool o = sim.Transfers.IsOpen(d);
                if (o) open++;
                if (o != was) changes++;
                Assert.Greater(sim.Transfers.DaysToChange(d), 0);
                was = o;
            }
            Assert.AreEqual(28, open);
            Assert.AreEqual(4, changes);
            // The countdown is right: it says when the window changes.
            for (int d = start; d < sim.League.SeasonEndDay - 7; d++)
            {
                int n = sim.Transfers.DaysToChange(d);
                if (d + n >= sim.League.SeasonEndDay) continue;
                Assert.AreNotEqual(sim.Transfers.IsOpen(d), sim.Transfers.IsOpen(d + n), $"day {d - start} says {n}");
                Assert.AreEqual(sim.Transfers.IsOpen(d), sim.Transfers.IsOpen(d + n - 1));
            }
        }

        [Test]
        public void Value_GrowsWithSkillAndPotential_FallsWithAge()
        {
            Assert.That(TransferMarket.Value(30, 30, 25), Is.InRange(1500, 2500));
            Assert.That(TransferMarket.Value(50, 50, 25), Is.InRange(8000, 12000));
            Assert.That(TransferMarket.Value(70, 70, 25), Is.InRange(40000, 60000));
            Assert.That(TransferMarket.Value(85, 85, 25), Is.InRange(180000, 220000));
            Assert.Greater(TransferMarket.Value(40, 80, 17), TransferMarket.Value(40, 50, 17));
            Assert.Greater(TransferMarket.Value(60, 60, 25), TransferMarket.Value(60, 60, 32));
        }

        // ---------------------------------------------------------------- Selling

        [Test]
        public void ListedPlayer_GetsBids_OnlyInTheWindow_AndIsSoldForTheMoney()
        {
            var sim = NewSim();
            var p = Give(sim, 32, 45);
            Assert.IsTrue(sim.Transfers.TryList(p.Id, sim.Transfers.ValueOf(p), sim.Day, out string why), why);
            for (int i = 0; i < 20; i++) { sim.AdvanceDay(); if (!sim.Transfers.IsOpen(sim.Day)) Assert.AreEqual(0, sim.Transfers.Offers.Count); }
            ToWindow(sim);
            for (int i = 0; i < 12 && sim.Transfers.Offers.Count == 0; i++) sim.AdvanceDay();
            Assert.Greater(sim.Transfers.Offers.Count, 0, "somebody wants a 32 in the Local league");
            var o = sim.Transfers.Offers[0];
            var buyer = sim.League.Rival(o.ClubId);
            int money = sim.Ledger.Money, theirs = buyer.Money, squad = buyer.Players.Count;
            Assert.IsTrue(sim.Transfers.TryAccept(o.Id, sim.Day, out why), why);
            Assert.AreEqual(money + o.Amount, sim.Ledger.Money);
            Assert.AreEqual(theirs - o.Amount, buyer.Money);
            Assert.IsFalse(sim.Club.Players.Contains(p));
            Assert.IsTrue(buyer.Players.Any(x => x.Name == p.Name && Mathf.Approximately(x.Skill, p.Skill)));
            Assert.LessOrEqual(buyer.Players.Count, Math.Max(squad, sim.Transfers.Settings.maxClubPlayers));
            Assert.AreEqual(0, sim.Transfers.Offers.Count(x => x.PlayerId == p.Id));
            Assert.AreEqual(o.Amount, sim.Ledger.Finance.Open.Get(FinanceCategory.Transfers));
        }

        [Test]
        public void NewPlayers_CantBeSoldAtOnce()
        {
            var sim = NewSim();
            var c = sim.Club.PlayerCandidates[0];
            Assert.IsTrue(sim.TrySignPlayer(c.Id, out string why), why);
            Assert.IsFalse(sim.Transfers.TryList(c.Id, 500, sim.Day, out why));
            for (int i = 0; i < 30; i++) sim.AdvanceDay();
            Assert.IsTrue(sim.Transfers.TryList(c.Id, 500, sim.Day, out why), why);
        }

        [Test]
        public void BiggerClubs_AskForGoodPlayers_AndRefusingCostsMorale()
        {
            var sim = NewSim(0, 9u);
            var p = Give(sim, 36, 70, 18);
            TransferOffer asked = null;
            for (int i = 0; i < 400 && asked == null; i++)
            {
                sim.AdvanceDay();
                p.Skill = 36f; p.Age = 18; p.Morale = 70f;
                asked = sim.Transfers.Offers.FirstOrDefault(o => o.PlayerId == p.Id && sim.Transfers.UpsetsPlayer(o));
            }
            Assert.IsNotNull(asked, "a bigger club asks within four seasons");
            Assert.IsTrue(asked.Unasked);
            sim.Transfers.Refuse(asked.Id);
            Assert.AreEqual(58f, p.Morale, 0.01f);
        }

        [Test]
        public void AskMore_WorksOnce()
        {
            var sim = NewSim();
            var p = Give(sim, 32, 45);
            sim.Transfers.TryList(p.Id, 100000, sim.Day, out _);
            ToWindow(sim);
            for (int i = 0; i < 12 && sim.Transfers.Offers.Count == 0; i++) sim.AdvanceDay();
            var o = sim.Transfers.Offers[0];
            int before = o.Amount;
            bool more = sim.Transfers.TryAskMore(o.Id, out _);
            if (more) Assert.Greater(o.Amount, before); else Assert.AreEqual(before, o.Amount);
            if (sim.Transfers.Offers.Contains(o)) { int now = o.Amount; Assert.IsFalse(sim.Transfers.TryAskMore(o.Id, out _)); Assert.AreEqual(now, o.Amount); }
        }

        // ---------------------------------------------------------------- Buying

        [Test]
        public void Buying_MovesThePlayerAndTheMoney_OnlyInTheWindow()
        {
            var sim = NewSim(1000000);
            var pick = sim.League.Rivals.SelectMany(c => c.Players.Select(p => (c, p))).First(x => sim.Transfers.Interested(x.p, x.c, out _, out _));
            ToWindow(sim, false);
            Assert.IsFalse(sim.Transfers.TryBuy(pick.p.Id, false, sim.Day, out _));
            ToWindow(sim);
            pick = sim.League.Clubs.SelectMany(c => c.Players.Select(p => (c, p))).First(x => sim.Transfers.CanBuy(x.c, x.p, sim.Day, out _));
            int price = sim.Transfers.AskingPrice(pick.c, pick.p), money = sim.Ledger.Money, theirs = pick.c.Money;
            Assert.IsTrue(sim.Transfers.TryBuy(pick.p.Id, false, sim.Day, out string why), why);
            Assert.AreEqual(money - price, sim.Ledger.Money);
            Assert.AreEqual(theirs + price, pick.c.Money);
            Assert.IsFalse(pick.c.Players.Contains(pick.p));
            Assert.AreEqual(pick.p.Name, sim.Club.Players.Last().Name);
            Assert.GreaterOrEqual(pick.c.Players.Count, 4);
        }

        [Test]
        public void Stars_DontJoinAnUnknownClub()
        {
            var sim = NewSim(50000000);
            var top = sim.League.Clubs.Where(c => c.Division == 3).SelectMany(c => c.Players.Select(p => (c, p)));
            foreach (var (c, p) in top) Assert.IsFalse(sim.Transfers.Interested(p, c, out _, out _), p.Name);
        }

        [Test]
        public void OwnClubsPlayers_MoveFree_AndCantBeSoldOn()
        {
            var sim = NewSim();
            var c = sim.League.Rivals[0];
            c.OwnedByUs = true;
            ToWindow(sim);
            c.OwnedByUs = true;
            var p = c.Players[0];
            int money = sim.Ledger.Money;
            Assert.IsTrue(sim.Transfers.TryBuy(p.Id, false, sim.Day, out string why), why);
            Assert.AreEqual(money, sim.Ledger.Money);
            var ours = sim.Club.Players.Last();
            Assert.IsFalse(sim.Transfers.CanSell(ours, sim.Day + 200, out _));
            Assert.IsTrue(sim.Transfers.CanSell(ours, sim.Day + 210, out _));
            Assert.IsTrue(sim.Transfers.TrySendTo(ours.Id, c, sim.Day, out why), why);
            Assert.IsFalse(sim.Club.Players.Contains(ours));
        }

        [Test]
        public void ComputerClubs_TradeUpwards_WithoutLosingOrDoublingAnybody()
        {
            var sim = NewSim();
            int news = 0;
            for (int i = 0; i < 105 * 6; i++)
            {
                sim.AdvanceDay();
                var all = AllPlayers(sim);
                Assert.AreEqual(all.Count, all.Distinct().Count(), "nobody is in two places");
                foreach (var c in sim.League.Clubs)
                {
                    Assert.That(c.Players.Count, Is.InRange(4, 8), c.Name);
                    Assert.GreaterOrEqual(c.Money, 0, c.Name);
                }
                if (sim.Transfers.News.Any(n => n.day == sim.Day)) { news++; Assert.IsTrue(sim.Transfers.IsOpen(sim.Day)); }
            }
            Assert.Greater(news, 10);
            var strength = Enumerable.Range(0, 4).Select(d => sim.League.Clubs.Where(c => c.Division == d).Average(c => sim.League.RivalStrength(c))).ToList();
            TestContext.WriteLine("strengths " + string.Join(" / ", strength.Select(s => s.ToString("0"))) + $", deals on {news} days; " + string.Join(" | ", sim.Transfers.News.Take(4).Select(n => n.text)));
            for (int d = 1; d < 4; d++) Assert.Greater(strength[d], strength[d - 1]);
        }

        [Test]
        public void SaveAndLoad_KeepsTheMarketAndThePrograms()
        {
            var sim = NewSim();
            var p = Give(sim, 32, 45);
            sim.Transfers.TryList(p.Id, 5000, sim.Day, out _);
            sim.Club.SetSquadProgram(TrainingProgram.Fitness);
            sim.Club.SetProgram(p.Id, TrainingProgram.Intensive);
            ToWindow(sim);
            for (int i = 0; i < 12 && sim.Transfers.Offers.Count == 0; i++) sim.AdvanceDay();
            var json = JsonUtility.ToJson(sim.CreateSaveData());
            var copy = NewSim(0, 77u);
            copy.Restore(JsonUtility.FromJson<SaveData>(json));
            var q = copy.Club.Players.First(x => x.Id == p.Id);
            Assert.AreEqual(TrainingProgram.Intensive, copy.Club.ProgramOf(q));
            Assert.AreEqual(TrainingProgram.Fitness, copy.Club.SquadProgram);
            Assert.AreEqual(p.Freshness, q.Freshness, 0.01f);
            Assert.AreEqual(p.AskPrice, q.AskPrice);
            Assert.AreEqual(sim.Transfers.Offers.Count, copy.Transfers.Offers.Count);
            Assert.AreEqual(sim.Transfers.FreeAgents.Count, copy.Transfers.FreeAgents.Count);
            for (int i = 0; i < 30; i++) { sim.AdvanceDay(); copy.AdvanceDay(); }
            Assert.AreEqual(sim.Ledger.Money, copy.Ledger.Money, "the same future");
            CollectionAssert.AreEqual(sim.Transfers.News.Select(n => n.text), copy.Transfers.News.Select(n => n.text));
        }

        // ---------------------------------------------------------------- Programs

        (float gain, float fresh, float morale) Train(TrainingProgram program, int days, int age = 20, bool coach = true)
        {
            var sim = new ClubSimulation(1000000, _data.Find, new ClubSettings(), 5u);
            sim.AddFacility(new FacilityState("training_hall_1", _data.Hall, new HallLayout(TestData.GridWidth, TestData.GridDepth), 1, 3));
            sim.EnsureStarted();
            var p = Give(sim, 40, 80, age);
            sim.Club.SetProgram(p.Id, program);
            for (int i = 0; i < days; i++) sim.AdvanceDay();
            return (p.Skill - 40f, p.Freshness, p.Morale);
        }

        [Test]
        public void Programs_DoWhatTheySay()
        {
            var bal = Train(TrainingProgram.Balanced, 14);
            var hard = Train(TrainingProgram.Intensive, 14);
            var rest = Train(TrainingProgram.Rest, 14);
            var fit = Train(TrainingProgram.Fitness, 14);
            Assert.AreEqual(85f, bal.fresh, 0.01f);
            Assert.Greater(hard.gain, bal.gain * 1.2f);
            Assert.Less(hard.fresh, 65f);
            Assert.Less(hard.morale, bal.morale);
            Assert.Less(rest.gain, bal.gain * 0.3f);
            Assert.Greater(rest.fresh, 95f);
            Assert.Greater(rest.morale, bal.morale);
            Assert.Greater(fit.fresh, 94f);
            var longHard = Train(TrainingProgram.Intensive, 150);
            var longBal = Train(TrainingProgram.Balanced, 150);
            TestContext.WriteLine($"150 days: balanced +{longBal.gain:0.0}, intensive +{longHard.gain:0.0} (fresh {longHard.fresh:0}, morale {longHard.morale:0})");
            Assert.Less(longHard.gain, longBal.gain * 1.25f, "always training hard hardly pays");
        }

        [Test]
        public void Programs_CostMoney_AndBalancedIsFree()
        {
            Assert.AreEqual(0, TrainingPrograms.CostPerDay(TrainingProgram.Balanced, 60));
            Assert.AreEqual(15, TrainingPrograms.CostPerDay(TrainingProgram.Intensive, 50));
            var sim = NewSim();
            var p = Give(sim, 50, 80);
            sim.Club.SetSquadProgram(TrainingProgram.Intensive);
            sim.AdvanceDay();
            Assert.That(sim.Ledger.Finance.LastDay.Get(FinanceCategory.Training), Is.EqualTo(-15).Within(1));
        }

        [Test]
        public void TalentCamp_RaisesPotential_UpToFive_OnlyWithAGoodCoach()
        {
            var sim = NewSim(1000000);
            var p = Give(sim, 30, 60, 16);
            sim.Club.SetProgram(p.Id, TrainingProgram.TalentCamp);
            for (int i = 0; i < 60; i++) sim.AdvanceDay();
            Assert.AreEqual(60, p.Potential, "no coach");
            Assert.IsFalse(sim.Club.CampWorks(p, out _));
            var data = sim.CreateSaveData();
            data.club.coaches.Add(new CoachSaveData { id = 9001, name = "Coach", role = (int)CoachRole.Performance, stars = 5, wage = 10, contractEndDay = 99999 });
            sim.Restore(data);
            p = sim.Club.Players.First(x => x.Name == p.Name);
            for (int i = 0; i < 400; i++) sim.AdvanceDay();
            Assert.AreEqual(65, p.Potential);
            Assert.AreEqual(5, p.CampGain);
        }

        /// <summary>ECO-008: a camp that can't help costs nothing and is normal training; one that helps costs its price, until it is done.</summary>
        [Test]
        public void TalentCamp_ThatCantHelp_IsFreeNormalTraining()
        {
            (float skill, float fresh, float morale, long paid) Run(TrainingProgram squad)
            {
                var sim = NewSim(1000000);
                var p = Give(sim, 30, 60, 25); // too old, and no coach
                sim.Club.SetSquadProgram(squad);
                Assert.AreEqual(0, sim.Club.ProgramCosts);
                long paid = 0;
                for (int i = 0; i < 40; i++) { sim.AdvanceDay(); paid += (long)sim.Ledger.Finance.LastDay.Get(FinanceCategory.Training); }
                Assert.AreEqual(squad, sim.Club.ProgramOf(p), "the choice itself stays");
                return (p.Skill, p.Freshness, p.Morale, paid);
            }
            Assert.AreEqual(Run(TrainingProgram.Balanced), Run(TrainingProgram.TalentCamp));

            var s = NewSim(1000000);
            Give(s, 50, 90, 16);
            var data = s.CreateSaveData();
            data.club.coaches.Add(new CoachSaveData { id = 9001, name = "Coach", role = (int)CoachRole.Performance, stars = 5, wage = 10, contractEndDay = 99999 });
            s.Restore(data);
            var young = s.Club.Players.First(x => x.Age == 16);
            s.Club.SetProgram(young.Id, TrainingProgram.TalentCamp);
            s.AdvanceDay();
            Assert.AreEqual(TrainingPrograms.CostPerDay(TrainingProgram.TalentCamp, young.Skill), s.Club.ProgramCost(young));
            young.CampGain = TrainingPrograms.CampMaxGain;
            Assert.AreEqual(0, s.Club.ProgramCost(young), "all of it won: no more to pay");
            Assert.AreEqual(TrainingProgram.Balanced, s.Club.WorkingProgram(young));
        }

        [Test]
        public void Tired_PlaysWorse_MatchPrepPlaysBetter()
        {
            var sim = NewSim();
            var p = Give(sim, 50);
            float normal = sim.Club.MatchSkill(p);
            p.Freshness = 20f;
            Assert.Less(sim.Club.MatchSkill(p), normal * 0.93f);
            p.Freshness = 85f;
            sim.Club.SetProgram(p.Id, TrainingProgram.MatchPreparation);
            Assert.AreEqual(normal * 1.06f, sim.Club.MatchSkill(p), 0.01f);
        }

        // ---------------------------------------------------------------- Balance

        /// <summary>Scouting, training and selling on for six seasons: a useful income, not a money machine.</summary>
        [Test]
        public void TradingPlayers_HelpsButDoesntReplaceTheClub()
        {
            var sim = NewSim(20000, 21u);
            int seasons = 6, sold = 0;
            long transfers = 0, signings = 0, wages = 0;
            var perSeason = new List<string>();
            int start = sim.League.Season;
            for (int s = 0; s < seasons; s++)
            {
                long t0 = transfers, c0 = signings + wages;
                for (int d = 0; d < 105; d++)
                {
                    // The most promising scouted player joins whenever there's room and money.
                    var best = sim.Club.PlayerCandidates.Where(p => sim.Club.CanSign(p, sim.Ledger, out _)).OrderByDescending(p => p.Potential).FirstOrDefault();
                    if (best != null) sim.TrySignPlayer(best.Id, out _);
                    foreach (var p in sim.Club.Players.ToList())
                        if (p.AskPrice == 0) sim.Transfers.TryList(p.Id, sim.Transfers.ValueOf(p), sim.Day, out _);
                    foreach (var o in sim.Transfers.Offers.OrderByDescending(o => o.Amount).ToList())
                        if (sim.Transfers.TryAccept(o.Id, sim.Day, out _)) sold++;
                    sim.AdvanceDay();
                    var day = sim.Ledger.Finance.LastDay;
                    transfers += day.Get(FinanceCategory.Transfers); signings += day.Get(FinanceCategory.Signings); wages += day.Get(FinanceCategory.Wages);
                }
                perSeason.Add($"{transfers - t0:N0} - {-(signings + wages - c0):N0}");
            }
            TestContext.WriteLine($"{sold} sold in {seasons} seasons; sales - costs per season: {string.Join(" | ", perSeason)}; division {sim.League.Division}, reputation {sim.Club.Reputation:0}");
            Assert.Greater(sold, 0);
            Assert.Less((transfers + signings + wages) / (double)(seasons * 105), 400, "profit per day from pure trading in a small club");
        }

        /// <summary>The same in a famous club with two 5-star coaches and Intensive training: the clubs' budgets are the limit.</summary>
        [Test]
        public void TradingPlayers_InAFamousClub_IsLimitedByTheClubsBudgets()
        {
            var sim = NewSim(2000000, 33u);
            long net = 0; int sold = 0;
            const int seasons = 6;
            var each = new List<string>();
            for (int s = 0; s < seasons; s++)
            {
                var data = sim.CreateSaveData();
                data.club.reputation = 80f;
                data.club.coaches.Clear();
                for (int i = 0; i < 2; i++) data.club.coaches.Add(new CoachSaveData { id = 9001 + i, name = "Coach", role = (int)CoachRole.Performance, stars = 5, wage = 300, contractEndDay = 99999 });
                sim.Restore(data);
                sim.Club.SetSquadProgram(TrainingProgram.Intensive);
                long before = net;
                for (int d = 0; d < 105; d++)
                {
                    var best = sim.Club.PlayerCandidates.Where(p => sim.Club.CanSign(p, sim.Ledger, out _)).OrderByDescending(p => p.Potential).FirstOrDefault();
                    if (best != null) sim.TrySignPlayer(best.Id, out _);
                    foreach (var p in sim.Club.Players.ToList())
                        if (p.Skill > 50f) sim.Transfers.TryList(p.Id, sim.Transfers.ValueOf(p), sim.Day, out _);
                    foreach (var o in sim.Transfers.Offers.OrderByDescending(o => o.Amount).ToList())
                        if (sim.Transfers.TryAccept(o.Id, sim.Day, out _)) sold++;
                    sim.AdvanceDay();
                    var day = sim.Ledger.Finance.LastDay;
                    net += day.Get(FinanceCategory.Transfers) + day.Get(FinanceCategory.Signings) + day.Get(FinanceCategory.Wages) + day.Get(FinanceCategory.Training);
                }
                each.Add($"{net - before:N0}");
            }
            TestContext.WriteLine($"{sold} sold in {seasons} seasons; net per season {string.Join(" | ", each)}; {net / (seasons * 105):N0}/day; division {sim.League.Division}");
            Assert.Less(net / (double)(seasons * 105), 12000);
        }
    }

    static class TransferTestHelp
    {
        /// <summary>As if the player had been in the squad for a long time (may be sold).</summary>
        public static ClubPlayer Settled(this ClubPlayer p) { p.SignedDay = 0; return p; }
    }
}
