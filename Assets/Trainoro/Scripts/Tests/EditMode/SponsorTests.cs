using System.Linq;
using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>DR-035 sponsor market: categories, visibility shares, results-driven offers, transfers both ways, save, balance.</summary>
    public class SponsorTests
    {
        TestData _data;
        [SetUp] public void SetUp() => _data = new TestData();
        [TearDown] public void TearDown() => _data.Dispose();

        /// <summary>A club with a hall, league on, and a squad of <paramref name="squad"/> players.</summary>
        ClubSimulation Club(float skill, int potential = -1, int squad = 3, float reputation = 10f, uint seed = 21u, int money = 100000)
        {
            var sim = new ClubSimulation(money, _data.Find, new ClubSettings(), seed);
            sim.AddFacility(_data.Facility(3, 20, 3));
            sim.EnsureStarted();
            var save = sim.CreateSaveData();
            save.club.reputation = reputation;
            save.club.players.Clear();
            for (int i = 0; i < squad; i++)
                save.club.players.Add(new PlayerSaveData { id = 900 + i, name = $"Player {i}", age = 18, skill = skill, potential = potential < 0 ? (int)skill : potential, wage = 0, contractEndDay = 9999 });
            sim.Restore(save);
            sim.LeagueEnabled = true;
            return sim;
        }

        static void SignEverything(ClubSimulation sim)
        {
            foreach (var o in sim.Club.Sponsors.Offers.ToArray()) sim.TrySignSponsor(o.Id, out _);
        }

        /// <summary>Sets every squad player's skill (and potential) through a save round trip.</summary>
        static void SetSquadSkill(ClubSimulation sim, float skill)
        {
            var save = sim.CreateSaveData();
            foreach (var p in save.club.players) { p.skill = skill; p.potential = (int)skill; }
            sim.Restore(save);
            sim.LeagueEnabled = true;
        }

        [Test]
        public void Categories_PayAndSlots()
        {
            var b = new SponsorBook(new SponsorSettings(), new SimRandom(1), () => 1);
            Assert.AreEqual(60, b.PayFor(SponsorCategory.Title, 0));
            Assert.AreEqual(30, b.PayFor(SponsorCategory.Premium, 0));
            Assert.AreEqual(900, b.PayFor(SponsorCategory.Title, 3));
            Assert.Less(b.PayFor(SponsorCategory.Supporter, 2), b.PayFor(SponsorCategory.Partner, 2));
            Assert.AreEqual(1, b.SlotsFor(SponsorCategory.Title));
            Assert.AreEqual(2, b.SlotsFor(SponsorCategory.Premium));
            Assert.AreEqual(10, b.TotalSlots);
        }

        [Test]
        public void BoardShares_FollowTheCategory_AndSumToOne()
        {
            var sim = Club(80);
            for (int d = 0; d < 70; d++) { sim.AdvanceDay(); SignEverything(sim); }
            var book = sim.Club.Sponsors;
            Assume.That(book.Active.Count, Is.GreaterThanOrEqualTo(2), "a winning club got sponsors");
            var shares = book.BoardShares();
            Assert.AreEqual(1f, shares.Sum(e => e.share), 1e-4);
            float Share(SponsorCategory c) => shares.Where(e => e.sponsor.Category == c).Select(e => e.share).DefaultIfEmpty(-1f).Max();
            if (Share(SponsorCategory.Title) > 0 && Share(SponsorCategory.Partner) > 0) Assert.Greater(Share(SponsorCategory.Title), Share(SponsorCategory.Partner));
        }

        [Test]
        public void NoOffers_WithoutResults()
        {
            var sim = Club(30);
            for (int d = 0; d < 6; d++) sim.AdvanceDay(); // league started, no match yet
            Assert.AreEqual(0, sim.Club.Sponsors.Offers.Count, "no random offers (user, 2026-12-02)");
        }

        [Test]
        public void Winning_BringsOffers_SomeTakenFromRivals()
        {
            var sim = Club(80);
            int fromRivals = 0, offers = 0;
            sim.Club.Sponsors.Offered += o => { offers++; if (o.Reason != null && o.Reason.StartsWith("Leaving")) fromRivals++; };
            for (int d = 0; d < 9 * 7; d++) sim.AdvanceDay();
            TestContext.WriteLine($"offers {offers}, from rivals {fromRivals}, position {sim.League.Position(League.Us)}");
            Assert.Greater(offers, 0, "results bring offers");
            Assert.Greater(fromRivals, 0, "rivals' sponsors want a winning club");
            foreach (var o in sim.Club.Sponsors.Offers) Assert.IsFalse(string.IsNullOrEmpty(o.Reason), "every offer says why");
        }

        [Test]
        public void ExpiredOffers_DisappearAlsoAtTheSeasonBreak()
        {
            // KI-158: the weekly market waits for the new season's first match; old offers stayed on the list until then.
            var sim = Club(80);
            int seen = 0;
            sim.Club.Sponsors.Offered += _ => seen++;
            for (int d = 0; d < 20 * 7; d++)
            {
                sim.AdvanceDay();
                foreach (var o in sim.Club.Sponsors.Offers) Assert.GreaterOrEqual(o.ExpiresDay, sim.Day - 1, $"day {sim.Day}: an old offer is still listed");
            }
            Assert.Greater(seen, 0);
        }

        [Test]
        public void LosingStreak_SponsorsMoveToARival()
        {
            var sim = Club(80);
            for (int d = 0; d < 9 * 7; d++) { sim.AdvanceDay(); SignEverything(sim); }
            var book = sim.Club.Sponsors;
            Assume.That(book.Active.Count, Is.GreaterThanOrEqualTo(1));
            int before = book.Active.Count;
            Sponsor left = null;
            int warned = 0, ended = 0;
            SetSquadSkill(sim, 1f); // the squad collapses: every match lost
            book = sim.Club.Sponsors;
            int holder = -1; // at that moment (a season change the same day can take the rival out of our division again, REGION-001)
            book.Left += s => { left = s; holder = book.Company(s.CompanyId).ClubId; };
            book.Warned += _ => warned++;
            book.Ended += (_, __) => ended++;
            int startActive = book.Active.Count;
            TestContext.WriteLine($"day {sim.Day}: end days " + string.Join(",", book.Active.Select(x => x.EndDay)));
            sim.League.MatchPlayed += (m, _) =>
            {
                float best = sim.League.Rivals.Max(r => SponsorBook.Exposure(r.Id, sim.League, sim.Club.Reputation));
                TestContext.WriteLine($"day {sim.Day}: us {SponsorBook.Exposure(League.Us, sim.League, sim.Club.Reputation):0} vs best rival {best:0}, active {book.Active.Count}");
            };
            for (int d = 0; d < 14 * 7; d++) sim.AdvanceDay();
            TestContext.WriteLine($"sponsors {before} (after reload {startActive}) → {book.Active.Count}, warned {warned}, ended {ended}, left {(left != null ? left.Name : "none")}, our wins {sim.League.Row(League.Us).Won}");
            Assert.IsNotNull(left, "a sponsor left");
            Assert.Greater(left.MovingToClubId, 0, "to a rival");
            Assert.AreEqual(left.MovingToClubId, holder, "the rival has it now");
            Assert.Less(book.Active.Count, before);
        }

        [Test]
        public void Save_V10_KeepsMarketContractsAndOffers()
        {
            var sim = Club(80);
            for (int d = 0; d < 6 * 7; d++) { sim.AdvanceDay(); if (d == 30) SignEverything(sim); }
            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out string error), error);
            var copy = new ClubSimulation(0, _data.Find, new ClubSettings(), 21u);
            copy.AddFacility(_data.Facility(3, 0, 3));
            copy.Restore(data);
            copy.LeagueEnabled = true;
            var a = sim.Club.Sponsors; var b = copy.Club.Sponsors;
            Assert.AreEqual(a.Companies.Count, b.Companies.Count);
            Assert.AreEqual(a.Active.Count, b.Active.Count);
            Assert.AreEqual(a.Offers.Count, b.Offers.Count);
            for (int i = 0; i < a.Companies.Count; i++) Assert.AreEqual(a.Companies[i].ClubId, b.Companies[i].ClubId, a.Companies[i].Name);
            if (a.Active.Count > 0) Assert.AreEqual(a.Active[0].Category, b.Active[0].Category);
        }

        [Test]
        public void OldTierContracts_BecomeCategories()
        {
            var sim = Club(30);
            var data = sim.CreateSaveData();
            data.version = 9;
            data.club.sponsorCompanies = null;
            data.club.sponsors.Add(new SponsorSaveData { id = 501, name = "Redwood Coffee Roasters", tier = 3, category = -1, pay = 524, contractDays = 120, endDay = 300 });
            data.club.sponsors.Add(new SponsorSaveData { id = 502, name = "Maple Energy Drinks", tier = 2, category = -1, pay = 238, contractDays = 120, endDay = 300 });
            data.club.sponsorOffers.Add(new SponsorSaveData { id = 503, name = "Random Offer Ltd", tier = 3, category = -1, pay = 411, contractDays = 120, expiresDay = 999 });
            Assert.IsTrue(SaveService.TryFromJson(JsonUtility.ToJson(data), out var loaded, out string error), error);
            var copy = new ClubSimulation(0, _data.Find, new ClubSettings(), 21u);
            copy.AddFacility(_data.Facility(3, 0, 3));
            copy.Restore(loaded);
            var book = copy.Club.Sponsors;
            Assert.AreEqual(2, book.Active.Count, "the user's sponsors are kept");
            Assert.AreEqual(0, book.Offers.Count, "old random offers are dropped (user: no random offers)");
            Assert.AreEqual(SponsorCategory.Title, book.Active.First(s => s.Name.StartsWith("Redwood")).Category);
            Assert.AreEqual(SponsorCategory.Premium, book.Active.First(s => s.Name.StartsWith("Maple")).Category);
            Assert.AreEqual(524, book.Active.First(s => s.Name.StartsWith("Redwood")).Pay);
            foreach (var s in book.Active) Assert.AreEqual(League.Us, book.Company(s.CompanyId).ClubId);
        }

        // ---------------------------------------------------------------- Balance (user: spending drives results → sponsors → money)

        /// <summary>
        /// Two seasons from the same young squad (skill 22, potential 90). One club hires a performance coach, the other
        /// spends nothing on coaching. Investing must win more, attract more sponsors and earn more from prizes + sponsors.
        /// </summary>
        [Test]
        public void Balance_CoachSpending_WinsSponsorsAndMoney()
        {
            int invested = Run(true, out int invWins, out int invSponsors, out int invPos);
            int saver = Run(false, out int savWins, out int savSponsors, out int savPos);
            TestContext.WriteLine($"with performance coach: wins {invWins}, sponsors {invSponsors}, prizes+sponsors ${invested}, last position {invPos}");
            TestContext.WriteLine($"no coaching:           wins {savWins}, sponsors {savSponsors}, prizes+sponsors ${saver}, last position {savPos}");
            Assert.Greater(invWins, savWins, "coaching wins matches");
            Assert.Greater(invested, saver, "and money (prizes + sponsors)");
            Assert.GreaterOrEqual(invSponsors, savSponsors);
        }

        int Run(bool hireCoach, out int wins, out int sponsors, out int position)
        {
            var sim = Club(22f, potential: 90, reputation: 10f, seed: 31u, money: 200000);
            if (hireCoach)
            {
                var c = sim.Club.CoachCandidates.Where(x => x.Role == CoachRole.Performance).OrderByDescending(x => x.Stars).First();
                Assert.IsTrue(sim.TryHireCoach(c.Id, out string r), r);
            }
            int income = 0, won = 0;
            sim.League.MatchPlayed += (m, _) => { if (m.Won(League.Us)) won++; };
            for (int d = 0; d < 2 * 105; d++)
            {
                SignEverything(sim);
                sim.AdvanceDay();
                var last = sim.Ledger.Finance.LastDay;
                income += last.Get(FinanceCategory.Prizes) + last.Get(FinanceCategory.Sponsors);
            }
            wins = won;
            sponsors = sim.Club.Sponsors.Active.Count;
            position = sim.League.Position(League.Us);
            return income;
        }

        /// <summary>KI-202: every wall sign stays on the wall and clear of its neighbour; halls from 21 m on keep their places.</summary>
        [TestCase(26)] [TestCase(42)] [TestCase(58)] [TestCase(70)]
        public void WallSigns_StayOnTheWall(int cells)
        {
            float half = cells * HallLayout.CellSize / 2f;
            foreach (float sign in new[] { 4.8f, 3.2f })
                for (int count = 1; count <= 3; count++)
                {
                    if (sign > 4f && count == 3) continue; // two Premium places
                    for (int i = 0; i < count; i++)
                    {
                        float x = SponsorVisibility.BayX(i, count, half, sign);
                        Assert.LessOrEqual(Mathf.Abs(x) + sign / 2f, half);
                        Assert.AreEqual(-x, SponsorVisibility.BayX(count - 1 - i, count, half, sign), 1e-4f);
                        if (i > 0) Assert.Greater(x - SponsorVisibility.BayX(i - 1, count, half, sign), sign + 0.5f);
                        if (cells >= 42 && count > 1 && i == count - 1) Assert.AreEqual(8f, x, 1e-4f);
                    }
                }
        }
    }
}
