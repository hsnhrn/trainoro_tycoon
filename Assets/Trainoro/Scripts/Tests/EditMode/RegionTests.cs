using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;
using UnityEditor;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>REGION-001: the region's computer clubs: furnishing with the real catalogue, buying, selling, main club, game over, league of 32, save v11.</summary>
    public class RegionTests
    {
        TestData _data;
        static readonly RegionSettings R = new RegionSettings();

        [SetUp] public void SetUp() => _data = new TestData();
        [TearDown] public void TearDown() => _data.Dispose();

        // ---------------------------------------------------------------- Real data

        static HallSiteCatalog Sites => AssetDatabase.LoadAssetAtPath<HallSiteCatalog>("Assets/Trainoro/Data/HallSites.asset");
        static FacilityDefinition RealHall => AssetDatabase.LoadAssetAtPath<FacilityDefinition>("Assets/Trainoro/Data/TrainingHallDefinition.asset");
        static EquipmentCatalog Shop => AssetDatabase.LoadAssetAtPath<EquipmentCatalog>("Assets/Trainoro/Data/EquipmentCatalog.asset");

        static EquipmentDefinition Find(string id)
        {
            var d = Shop.Find(id);
            return d != null || RealHall.rooms.furniture == null ? d : RealHall.rooms.furniture.FirstOrDefault(x => x != null && x.id == id);
        }

        /// <summary>The game as GameBootstrap builds it: real shop, hall definition and sites.</summary>
        static ClubSimulation Real(int money)
        {
            var sim = new ClubSimulation(money, Find, new ClubSettings(), 7u);
            sim.HallFactory = (id, size, town) =>
            {
                var s = Sites.Find(sim.Locality(town).SiteId, size);
                return s != null ? s.CreateEmptyState(id, RealHall) : new FacilityState(id, RealHall, new HallLayout(42, 26), 1, 0);
            };
            sim.AddFacility(new FacilityState("training_hall_1", RealHall, new HallLayout(42, 26), 1, 3));
            sim.EnsureStarted();
            sim.LeagueEnabled = true;
            return sim;
        }

        static IEnumerable<string> Clubs() => RegionClubs.Defaults().Where(c => !c.home && c.tier != ClubTier.Crown).Select(c => c.id);

        /// <summary>KI-205: no room stands between the street and the reception's door, nor right beside the way in.</summary>
        internal static void AssertWayInIsFree(FacilityState hall)
        {
            var reception = hall.Entrance;
            Assert.IsNotNull(reception, "a working entrance");
            var zone = hall.PlotLayouts.First(z => z.Rooms.Contains(reception));
            var door = zone.Openings.First(o => zone.LeadsOutside(o));
            Assert.IsTrue(door.Vertical && reception.Rect.x == door.X, "the street door is in the reception's west wall");
            for (int y = Mathf.Max(0, door.Y - 1); y < Mathf.Min(zone.Plot.depth, door.Y + door.Length + 1); y++)
                for (int x = 0; x < door.X; x++)
                    Assert.IsNull(zone.RoomAt(x, y), $"a room at {x},{y} in front of the entrance");
        }

        [TestCaseSource(nameof(Clubs))]
        public void Club_IsFurnishedAsPlanned_AndEverythingWorks(string id)
        {
            var sim = Real(0);
            var club = sim.MapClubById(id);
            var b = sim.Blueprint(club);
            var hall = sim.BuildClubHall(club, "t");
            Assert.AreEqual(b.Level, hall.Level);
            var built = hall.RoomLayouts.SelectMany(l => l.Rooms.Where(r => r.HasPurpose).Select(r => (l, r))).ToList();
            TestContext.WriteLine($"{club.Name}: price {club.Price:N0}, level {hall.Level}, tables {hall.Tables}/{b.Tables}, members {hall.Members} (map says {ClubBlueprints.EstimatedMembers(b, RealHall)}), " +
                                  $"rooms {built.Count}/{b.Rooms.Count + 2}, net {hall.NetPerDay}/day, resale {hall.ResaleValue:N0}, happiness {hall.MemberHappiness:0}");
            Assert.AreEqual(b.Tables, hall.Tables, "every planned table fits");
            Assert.AreEqual(0, new ClubBlueprints.Walk(hall).TablesCutOff(), "people can walk to every table");
            Assert.AreEqual(b.Rooms.Count + 2, built.Count, "reception, changing room and every planned room: " + string.Join(", ", built.Select(x => x.l.Title(x.r))));
            foreach (var (l, r) in built) Assert.IsTrue(l.Status(r).Works, $"{l.Title(r)}: {string.Join("; ", l.Status(r).Problems)}");
            AssertWayInIsFree(hall);
            Assert.Greater(hall.Members, 0);
            Assert.That(hall.Members, Is.EqualTo(ClubBlueprints.EstimatedMembers(b, RealHall)).Within(35).Percent, "the map's estimate");
            Assert.Less(hall.ResaleValue, club.Price, "can't be bought and stripped for a profit");
        }

        [Test]
        public void Clubs_AreThirtyOne_EightPerDivisionWithUs_UniqueNamesAndBuildings()
        {
            var all = RegionClubs.Defaults();
            var others = all.Where(c => !c.home).ToList();
            Assert.AreEqual(31, others.Count);
            Assert.AreEqual(31, others.Select(c => c.name).Distinct().Count());
            Assert.AreEqual(all.Length, all.Select(c => c.id).Distinct().Count());
            Assert.AreEqual(31, others.Select(c => c.localityId + c.size).Distinct().Count(), "one club per town and hall size");
            foreach (var c in all) Assert.IsNotNull(R.localities.FirstOrDefault(l => l.id == c.localityId), c.id);
            for (int i = 1; i < others.Count; i++) Assert.GreaterOrEqual(others[i].price, others[i - 1].price, "beginner to advanced");
            Assert.AreEqual(25000000, others.Last().price);
        }

        // ---------------------------------------------------------------- Buying and selling

        [Test]
        public void Bought_Clubs_KeepTheirMembers()
        {
            var bad = new List<string>();
            foreach (var tier in new[] { ClubTier.Local, ClubTier.Regional, ClubTier.National, ClubTier.International, ClubTier.Crown })
            {
                var defs = RegionClubs.Defaults().Where(c => !c.home && c.tier == tier).ToList();
                foreach (var d in new[] { defs.First(), defs.Last() }.Distinct())
                {
                    var sim = Real(40000000);
                    Assert.IsTrue(sim.TryBuyClub(d.id, out var hall, out string r), r);
                    int before = hall.Members;
                    for (int i = 0; i < 40; i++) sim.AdvanceDay();
                    string line = $"{d.name}: {before} → {hall.Members} (limit {hall.RatedMemberLimit}/{hall.AdmissionLimit}, town {hall.PotentialMembers}), happiness {hall.MemberHappiness:0}, net {hall.NetPerDay}";
                    TestContext.WriteLine(line);
                    if (hall.Members < before * 0.8f) bad.Add(line);
                }
            }
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        [Test]
        public void Bought_ClubComesWithMembersStaffAndTeam_RunsAndSaves()
        {
            var sim = Real(2000000);
            Assert.IsTrue(sim.TryBuyClub("campus", out var hall, out string r), r);
            Assert.Greater(hall.Members, 10);
            Assert.IsTrue(sim.Club.Staff.All.Any(s => s.HallId == hall.Id), "staff");
            Assert.IsTrue(sim.Club.Coaches.Any(c => c.HallId == hall.Id), "coaches");
            Assert.IsTrue(sim.League.TeamOf("campus").OwnedByUs);
            for (int d = 0; d < 60; d++) sim.AdvanceDay();
            TestContext.WriteLine($"after 60 days: members {hall.Members}, happiness {hall.MemberHappiness:0}, net {hall.NetPerDay}/day");
            Assert.Greater(hall.Members, 10, "members stay in a well-run club");

            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out string e), e);
            var copy = Real(0);
            var warnings = copy.Restore(data);
            Assert.IsEmpty(warnings);
            var again = copy.HallOf(copy.MapClubById("campus"));
            Assert.AreEqual(hall.Members, again.Members);
            Assert.AreEqual(hall.Tables, again.Tables);
            Assert.AreEqual(sim.SaleValue(hall), copy.SaleValue(again));
            Assert.IsTrue(copy.League.TeamOf("campus").OwnedByUs);
        }

        [Test]
        public void BuySellAndBuyBack_NeverGainsMoney([Values("willow", "campus", "arena", "vesper2")] string id)
        {
            var sim = Real(20000000);
            int start = sim.Ledger.Money;
            for (int i = 0; i < 3; i++)
            {
                int price = sim.MapClubById(id).Price;
                Assert.IsTrue(sim.TryBuyClub(id, out var hall, out string r), r);
                int value = sim.SaleValue(hall);
                Assert.Less(value, price, $"round {i}");
                Assert.IsTrue(sim.TryLeaveHall(hall.Id, out r), r);
                Assert.Greater(sim.MapClubById(id).Price, value, "buying back costs more than the sale brought");
            }
            Assert.Less(sim.Ledger.Money, start);
        }

        [Test]
        public void HomeCanBeSold_WhenAnotherClubIsOwned_AndIsBoughtBackAsItWas()
        {
            var sim = Real(500000);
            var home = sim.MainFacility;
            Assert.IsTrue(sim.TryBuyClub("campus", out var campus, out string r), r);
            home.Layout.TryPlace(Find("table_club"), 10, 10, 0, out _, out _);
            int tables = home.Tables;
            Assert.IsTrue(sim.TryLeaveHall(home.Id, out r), r);
            Assert.IsFalse(sim.GameOver);
            Assert.AreSame(campus, sim.MainFacility, "the squad moves to the club that is left");
            for (int d = 0; d < 10; d++) sim.AdvanceDay();

            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out string e), e);
            var copy = Real(0); // the scene always makes the home hall
            copy.Restore(data);
            Assert.AreEqual(1, copy.Facilities.Count, "the sold home hall stays sold after loading");
            Assert.AreEqual("unitown", copy.MainFacility.LocalityId);
            Assert.IsTrue(copy.TryBuyClub(RegionClubs.HomeId, out var back, out r), r);
            Assert.AreEqual(tables, back.Tables, "as it was left");
        }

        [Test]
        public void StarterClub_BringsNothing_SoRestartingCantBeFarmed()
        {
            var sim = Real(1000);
            Assert.AreEqual(0, sim.SaleValue(sim.MainFacility));
        }

        [Test]
        public void SellingTheLastClub_IsGameOver_WithAllTheMoneyKept()
        {
            var sim = Real(500000);
            sim.MainFacility.TryUpgrade(sim.Ledger);
            for (int d = 0; d < 20; d++) sim.AdvanceDay();
            int money = sim.Ledger.Money, value = sim.SaleValue(sim.MainFacility), day = sim.Day;
            bool ended = false;
            sim.GameEnded += () => ended = true;
            Assert.IsTrue(sim.TryLeaveHall(sim.MainFacility.Id, out string r), r);
            Assert.IsTrue(ended && sim.GameOver);
            Assert.AreEqual(money + value, sim.Record().money);
            sim.AdvanceDay();
            Assert.AreEqual(day, sim.Day, "time stands still");
            Assert.IsFalse(sim.TryBuyClub("willow", out _, out _));

            string dir = Path.Combine(Path.GetTempPath(), "trainoro_carry_" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var saves = new SaveService(dir);
                saves.WriteCarry("main", sim.Record());
                Assert.IsTrue(saves.TryReadCarry("main", out var c));
                Assert.AreEqual(money + value, c.money);
                saves.ClearCarry("main");
                Assert.IsFalse(saves.TryReadCarry("main", out _));
            }
            finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
        }

        // ---------------------------------------------------------------- The bank (ECO-004)

        static List<BankNews> Listen(ClubSimulation sim)
        {
            sim.BankEnabled = true;
            var news = new List<BankNews>();
            sim.BankSpoke += (n, _, __) => news.Add(n);
            return news;
        }

        static void LoseDays(ClubSimulation sim, int days)
        {
            for (int i = 0; i < days && !sim.GameOver; i++) { sim.Ledger.Add(-3000, "test"); sim.AdvanceDay(); }
        }

        [Test]
        public void Bank_ThirtyDaysInDebt_WithOneClub_IsBankruptcy()
        {
            var sim = Real(0);
            var news = Listen(sim);
            sim.Ledger.Add(-500000, "test");
            LoseDays(sim, 29);
            Assert.IsFalse(sim.GameOver);
            Assert.AreEqual(1, sim.BankDaysLeft);
            Assert.AreEqual(1, news.Count(n => n == BankNews.InDebt));
            Assert.Contains(BankNews.DaysLeft, news);
            LoseDays(sim, 1);
            Assert.IsTrue(sim.GameOver && sim.Bankrupt && sim.Record().bankrupt);
        }

        [Test]
        public void Bank_SellsAnotherClubFirst_TheSmallestThatPaysTheDebt()
        {
            var sim = Real(3_000_000);
            var home = sim.MainFacility;
            foreach (var id in new[] { "willow", "campus", "silver" }) Assert.IsTrue(sim.TryBuyClub(id, out _, out string why), why);
            var news = Listen(sim);
            sim.Ledger.Add(-sim.Ledger.Money - 10000, "test");
            LoseDays(sim, 30);
            Assert.IsFalse(sim.GameOver);
            Assert.AreEqual(1, news.Count(n => n == BankNews.Sold));
            Assert.IsFalse(sim.MapClubById("campus").Ours, "Willow Green is too small to pay it, Silverbrook more than needed");
            Assert.IsTrue(sim.MapClubById("willow").Ours && sim.MapClubById("silver").Ours);
            Assert.AreSame(home, sim.MainFacility);
            Assert.GreaterOrEqual(sim.Ledger.Money, 0);
            Assert.AreEqual(0, sim.BankDaysLeft);
        }

        [Test]
        public void Bank_ClubsThatDontCoverTheDebt_LeaveTheMainClubNewDays()
        {
            var sim = Real(100000);
            Assert.IsTrue(sim.TryBuyClub("willow", out _, out string why), why);
            Listen(sim);
            sim.Ledger.Add(-1_000_000, "test");
            LoseDays(sim, 30);
            Assert.IsFalse(sim.GameOver);
            Assert.AreEqual(1, sim.Facilities.Count);
            LoseDays(sim, 29);
            Assert.IsFalse(sim.GameOver, "30 new days");
            LoseDays(sim, 1);
            Assert.IsTrue(sim.Bankrupt);
        }

        [Test]
        public void Bank_WaitsWhileTheDebtShrinks_AndTheSaveKeepsTheDays()
        {
            var sim = Real(0);
            var news = Listen(sim);
            sim.Ledger.Add(-500000, "test");
            LoseDays(sim, 5);
            Assert.AreEqual(5, sim.DebtDays);
            for (int i = 0; i < 60; i++) { sim.Ledger.Add(3000, "test"); sim.AdvanceDay(); }
            Assert.AreEqual(5, sim.DebtDays, "the club is getting out of it");
            var copy = Real(0);
            copy.BankEnabled = true;
            copy.Restore(sim.CreateSaveData());
            Assert.AreEqual(sim.BankDaysLeft, copy.BankDaysLeft);
            sim.Ledger.Add(1_000_000, "test");
            sim.AdvanceDay();
            Assert.AreEqual(0, sim.DebtDays);
            Assert.AreEqual(BankNews.OutOfDebt, news.Last());
        }

        [Test]
        public void Bank_WarnsOnceWhenMoneyRunsLow()
        {
            var sim = Real(1_000_000);
            Assert.IsTrue(sim.TryBuyClub("campus", out var campus, out string why), why);
            for (int i = 0; i < 12; i++) sim.AdvanceDay();
            campus.SetMemberFee(0); campus.SetVisitPrice(0); // wages and upkeep go on
            var news = Listen(sim);
            Assert.Less(sim.RunningNet, 0);
            Assert.AreEqual(-1, sim.LowMoneyDays(sim.RunningNet), "plenty of money");
            sim.Ledger.Add(-sim.Ledger.Money - 5 * sim.RunningNet, "test"); // five days' worth
            Assert.AreEqual(5, sim.LowMoneyDays(sim.RunningNet));
            sim.AdvanceDay();
            sim.AdvanceDay();
            Assert.AreEqual(1, news.Count(n => n == BankNews.LowMoney));
        }

        [Test]
        public void MainClub_CanBeChosen_AndIsKeptInTheSave()
        {
            var sim = Real(500000);
            var home = sim.MainFacility;
            sim.TryBuyClub("campus", out var campus, out _);
            Assert.IsTrue(sim.TrySetMainHall(campus.Id, out string r), r);
            Assert.AreSame(campus, sim.MainFacility);
            var copy = Real(0);
            copy.Restore(sim.CreateSaveData());
            Assert.AreEqual(campus.Id, copy.MainFacility.Id);
            Assert.AreEqual(2, copy.Facilities.Count);
            Assert.IsTrue(copy.TryGetFacility(home.Id, out _));
        }

        [Test]
        public void Loading_KeepsTheMainClubsBestCoach_TrainingTheSquad()
        {
            var sim = Real(500000);
            var home = sim.MainFacility;
            sim.TryBuyClub("campus", out var campus, out _);
            Assert.IsTrue(sim.TrySetMainHall(campus.Id, out string r), r);
            var data = sim.CreateSaveData();
            data.club.coaches.Add(new CoachSaveData { id = 90001, name = "Weak", role = (int)CoachRole.Performance, stars = 1, wage = 10, homeHallId = home.Id, contractEndDay = 999 });
            data.club.coaches.Add(new CoachSaveData { id = 90002, name = "Top", role = (int)CoachRole.Performance, stars = 5, wage = 10, homeHallId = campus.Id, contractEndDay = 999 });
            data.club.players.Add(new PlayerSaveData { id = 90003, name = "P", age = 20, skill = 40f, potential = 60, wage = 5, contractEndDay = 999 });
            var copy = Real(0);
            copy.Restore(data);
            var p = copy.Club.Players.First(x => x.Id == 90003);
            Assert.AreEqual(5, copy.Club.FindCoach(p.CoachId)?.Stars, "KI-144: the main club's coach, not the first hall's");
        }

        // ---------------------------------------------------------------- League

        [Test]
        public void League_KeepsEightTeamsInEveryDivision_OverTenSeasons()
        {
            var sim = Real(100000);
            var lg = sim.League;
            sim.AdvanceDay();
            var champions = new List<string>();
            int season = lg.Season;
            for (int d = 0; d < 1300 && lg.Season < season + 10; d++)
            {
                int s = lg.Season;
                sim.AdvanceDay();
                for (int div = 0; div < 4; div++)
                {
                    int teams = lg.Clubs.Count(c => c.Division == div) + (lg.Division == div ? 1 : 0);
                    Assert.AreEqual(8, teams, $"day {sim.Day}, division {div}");
                    Assert.AreEqual(8, lg.Sorted(div).Count);
                }
                if (lg.Season != s) champions.Add(string.Join(" / ", Enumerable.Range(0, 4).Select(x => $"{lg.Clubs.Where(c => c.Division == x).Average(c => lg.RivalStrength(c)):0}")));
            }
            Assert.AreEqual(31, lg.Clubs.Count);
            Assert.GreaterOrEqual(lg.Season, season + 10);
            foreach (var c in champions) TestContext.WriteLine("average strength per division: " + c);
            float low = lg.Clubs.Where(c => c.Division == 0).Average(c => lg.RivalStrength(c)), top = lg.Clubs.Where(c => c.Division == 3).Average(c => lg.RivalStrength(c));
            Assert.Greater(top, low + 15f, "the International league stays the strongest");
        }

        [Test]
        public void OwnedClubsPrizes_AreOurs()
        {
            var sim = Real(3000000);
            Assert.IsTrue(sim.TryBuyClub("vesper", out _, out string r), r);
            int prizes = 0;
            for (int d = 0; d < 120; d++) { sim.AdvanceDay(); prizes += sim.Ledger.Finance.LastDay.Get(FinanceCategory.Prizes); }
            Assert.Greater(prizes, 0, "a National club's win bonuses reach our ledger");
        }

        // ---------------------------------------------------------------- Each club's own books (FIN-001)

        static void AssertHallsAddUp(ClubSimulation sim)
        {
            var all = sim.Ledger.Finance;
            for (int k = 1; k <= all.Days.Count; k++)
                for (int c = 0; c < FinanceHistory.CategorySlots; c++)
                {
                    int sum = 0;
                    foreach (var f in sim.Facilities) { var d = all.OfHall(f.Id).Days; if (d.Count >= k) sum += d[d.Count - k].Amounts[c]; }
                    Assert.AreEqual(all.Days[all.Days.Count - k].Amounts[c], sum, $"{(FinanceCategory)c}, {k} days ago");
                }
        }

        [Test]
        public void HeadOffice_CostsAShareOfEveryClub_FromTheSecondOn()
        {
            var r = new RegionSettings();
            Assert.AreEqual(0f, r.HeadOfficeShare(1));
            Assert.AreEqual(r.headOfficeShare, r.HeadOfficeShare(2), 1e-5f);
            Assert.AreEqual(r.headOfficeMax, r.HeadOfficeShare(32), 1e-5f, "never more");

            var sim = Real(3_000_000);
            sim.AdvanceDay();
            Assert.AreEqual(0, sim.Ledger.Finance.LastDay.Get(FinanceCategory.HeadOffice), "one club: nothing");
            Assert.IsTrue(sim.TryBuyClub("campus", out var campus, out string why), why);
            Assert.IsTrue(sim.TryBuyClub("silver", out _, out why), why);
            sim.Ledger.Add(500000, "a sold club", FinanceCategory.Sales, campus.Id);
            sim.AdvanceDay();
            var day = sim.Ledger.Finance.OfHall(campus.Id).LastDay;
            Assert.Greater(day.RunningIncome, 0);
            var books = sim.Facilities.Select(f => sim.Ledger.Finance.OfHall(f.Id).LastDay).OrderByDescending(d => d.RunningIncome).ToList();
            for (int i = 0; i < books.Count; i++)
                Assert.AreEqual(-books[i].RunningIncome * r.HeadOfficeShare(i + 1), books[i].Get(FinanceCategory.HeadOffice), 1f, $"place {i + 1}: a share of its own running income, not of the sale");
            AssertHallsAddUp(sim);
        }

        [Test]
        public void HeadOffice_OneMoreClub_NeverCostsMoreThanItsOwnMaxShare() // ECO-003
        {
            var r = new RegionSettings();
            var rng = new System.Random(5);
            for (int run = 0; run < 300; run++)
            {
                var incomes = new List<int>();
                for (int n = 0; n < 32; n++)
                {
                    int before = r.HeadOfficeCosts(incomes).Sum(), add = rng.Next(0, 3) == 0 ? rng.Next(50, 400) : rng.Next(400, 40000);
                    incomes.Add(add);
                    int more = r.HeadOfficeCosts(incomes).Sum() - before;
                    Assert.LessOrEqual(more, add * r.headOfficeMax + n + 1, "rounding of each club aside");
                    Assert.GreaterOrEqual(more, -n - 1);
                }
            }
            Assert.AreEqual(0, r.HeadOfficeCosts(new[] { 5000 })[0], "one club: nothing");
        }

        [Test]
        public void RunningDay_MatchesTheBooks_OfEveryClub() // KI-147
        {
            var sim = Real(3_000_000);
            sim.AdvanceDay();
            Assert.IsTrue(sim.TryBuyClub("campus", out var campus, out string why), why);
            Assert.IsTrue(sim.TryBuyClub("silver", out _, out why), why);
            for (int i = 0; i < 20; i++) sim.AdvanceDay();
            // The estimate for tomorrow, against what tomorrow's books say (members and visitors move a little).
            var run = sim.RunningDayOf(campus);
            int net = sim.RunningNet, sum = 0;
            foreach (var f in sim.Facilities) sum += sim.RunningDayOf(f).Net;
            Assert.AreEqual(sum, net);
            Assert.Greater(run.Wages, 0);
            Assert.AreEqual(sim.Club.WagesIn(campus.Id, false), run.Wages, "only this club's people");
            float[] shares = { 0f, sim.Club.Settings.region.HeadOfficeShare(2), sim.Club.Settings.region.HeadOfficeShare(3) };
            Assert.IsTrue(shares.Any(x => Mathf.Abs(run.Income * x - run.Other) <= 1f), "head office");
            sim.AdvanceDay();
            int Regular(DayFinance d) => d.Net - d.Get(FinanceCategory.Maintenance) - d.Get(FinanceCategory.Prizes) - d.Get(FinanceCategory.League);
            var own = sim.Ledger.Finance.OfHall(campus.Id).LastDay;
            Assert.AreEqual(Regular(own), run.Net, 0.15f * own.RunningIncome, "campus");
            var all = sim.Ledger.Finance.LastDay;
            Assert.AreEqual(Regular(all), net, 0.15f * all.RunningIncome, "all clubs");

            var visited = sim.BuildClubHall(sim.MapClubById("uni"), "visit_test");
            Assert.AreEqual(0, sim.RunningDayOf(visited).Wages + sim.RunningDayOf(visited).Other, "a visited club costs us nothing");
        }

        [Test]
        public void EachClubHasItsOwnBooks_AndTogetherTheyAreTheTotal()
        {
            var sim = Real(3_000_000);
            sim.LeagueEnabled = true;
            sim.AdvanceDay();
            Assert.IsTrue(sim.TryBuyClub("campus", out var campus, out string why), why);
            Assert.IsTrue(sim.TryBuyClub("silver", out var silver, out why), why);
            for (int i = 0; i < 20; i++) sim.AdvanceDay();
            AssertHallsAddUp(sim);
            var books = sim.Ledger.Finance.OfHall(campus.Id);
            Assert.AreEqual(campus.LastDayUpkeep, -books.LastDay.Get(FinanceCategory.Upkeep));
            Assert.AreEqual(sim.Club.WagesIn(campus.Id, false), -books.LastDay.Get(FinanceCategory.Wages));
            Assert.Greater(books.LastDay.Get(FinanceCategory.MemberFees), 0);
            Assert.Less(books.Days[0].Get(FinanceCategory.Property), 0, "its price is in its own books");
            Assert.AreEqual(0, sim.Ledger.Finance.OfHall(silver.Id).Total(30).Get(FinanceCategory.Signings));
            Assert.AreEqual(campus.Members, sim.HistoryOf(campus).Last.Members);
            Assert.AreEqual(silver.Members, sim.HistoryOf(silver).Last.Members);
            Assert.AreSame(sim.History, sim.HistoryOf(sim.MainFacility));
        }

        [Test]
        public void EachClubsBooks_SurviveSaving_AndOlderSavesStartThem()
        {
            var sim = Real(3_000_000);
            sim.LeagueEnabled = true;
            sim.AdvanceDay();
            Assert.IsTrue(sim.TryBuyClub("campus", out var campus, out string why), why);
            for (int i = 0; i < 5; i++) sim.AdvanceDay();
            Assert.IsTrue(sim.TrySetMainHall(campus.Id, out why), why);
            sim.AdvanceDay();
            var data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(sim.CreateSaveData()));

            var copy = Real(0); copy.LeagueEnabled = true;
            copy.Restore(data);
            foreach (var f in sim.Facilities)
            {
                Assert.AreEqual(sim.Ledger.Finance.OfHall(f.Id).LastDay.Net, copy.Ledger.Finance.OfHall(f.Id).LastDay.Net, f.Id);
                Assert.IsTrue(copy.TryGetFacility(f.Id, out var g));
                Assert.AreEqual(sim.HistoryOf(f).Days.Count, copy.HistoryOf(g).Days.Count, f.Id);
                Assert.AreEqual(sim.HistoryOf(f).Last.Members, copy.HistoryOf(g).Last.Members, f.Id);
            }

            data.hallRecords.Clear(); // a save from before
            var old = Real(0); old.LeagueEnabled = true;
            old.Restore(data);
            Assert.AreEqual(sim.History.Days.Count, old.History.Days.Count, "the main club keeps its charts");
            Assert.AreEqual(0, old.Ledger.Finance.OfHall(campus.Id).Days.Count);
            old.AdvanceDay();
            Assert.AreEqual(1, old.Ledger.Finance.OfHall(campus.Id).Days.Count);
            int net = 0; foreach (var f in old.Facilities) net += old.Ledger.Finance.OfHall(f.Id).LastDay.Net;
            Assert.AreEqual(old.Ledger.Finance.LastDay.Net, net);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void SellingAClub_ClosesItsBooks_AndTheMoneyStaysWithTheOthers(bool sellMain)
        {
            var sim = Real(3_000_000);
            sim.LeagueEnabled = true;
            sim.AdvanceDay();
            Assert.IsTrue(sim.TryBuyClub("campus", out var campus, out string why), why);
            if (sellMain) Assert.IsTrue(sim.TrySetMainHall(campus.Id, out why), why);
            sim.AdvanceDay();
            int value = sim.SaleValue(campus);
            Assert.IsTrue(sim.TryLeaveHall(campus.Id, out why), why);
            Assert.AreEqual(1, sim.Facilities.Count);
            Assert.AreEqual(value, sim.Ledger.Finance.OfHall(sim.MainFacility.Id).Open.Get(FinanceCategory.Sales));
            Assert.IsNull(sim.League.TeamOf("campus").HallId);
            Assert.AreEqual(0, sim.Ledger.Finance.OfHall(campus.Id).Days.Count);
        }

        [Test]
        public void ABoughtTeamsPrizes_AreInItsClubsBooks_AndItsNextMatchIsKnown()
        {
            var sim = Real(3_000_000);
            sim.LeagueEnabled = true;
            sim.AdvanceDay();
            Assert.IsTrue(sim.TryBuyClub("campus", out var campus, out string why), why);
            var team = sim.League.TeamOf("campus");
            Assert.AreEqual(campus.Id, team.HallId);
            var next = sim.League.NextPairing(team.Id);
            Assert.IsTrue(next.HasValue && (next.Value.home == team.Id || next.Value.away == team.Id));
            Assert.AreEqual(sim.League.NextOpponentPairing(), sim.League.NextPairing(League.Us));
            int prizes = 0, wins = 0;
            for (int i = 0; i < 28; i++)
            {
                int before = sim.League.Row(team.Id).Won;
                sim.AdvanceDay();
                wins += Math.Max(0, sim.League.Row(team.Id).Won - before);
                prizes += sim.Ledger.Finance.OfHall(campus.Id).LastDay.Get(FinanceCategory.Prizes);
            }
            Assert.Greater(wins, 0, "seeded: it wins at least once");
            Assert.GreaterOrEqual(prizes, wins * sim.League.Settings.divisions[team.Division].winBonus);
        }

        [Test]
        public void AClubsReputationAlone_GrowsWithItsTier()
        {
            var sim = Real(0);
            sim.LeagueEnabled = true;
            float last = -1f;
            foreach (var id in new[] { "willow", "campus", "silver", "vesper2" })
            {
                var c = sim.MapClubById(id);
                var hall = sim.BuildClubHall(c, "visit_" + id);
                float r = sim.Club.ReputationAlone(hall, c.Team, sim.PeopleOf(c, hall).Coaches).target;
                Assert.Greater(r, last, id);
                last = r;
            }
        }
    }
}
