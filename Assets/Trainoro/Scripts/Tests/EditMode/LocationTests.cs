using System.Linq;
using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>LOC-001 phase A (Feature_ClubLocations.md): demand, buying / renting / selling halls, club-wide reputation, coach lending + morale, save v9, balance.</summary>
    public class LocationTests
    {
        TestData _data;
        static readonly RegionSettings R = new RegionSettings();

        [SetUp] public void SetUp() => _data = new TestData();
        [TearDown] public void TearDown() => _data.Dispose();

        /// <summary>Club with a home hall (3 tables, L3), a hall factory (4 tables, L1) and the given reputation.</summary>
        ClubSimulation Club(float reputation, int money = 200000)
        {
            var sim = new ClubSimulation(money, _data.Find, new ClubSettings(), 3u);
            sim.AddFacility(_data.Facility(3, 20, 3));
            sim.HallFactory = (id, size, loc) => _data.Facility(1, 0, 4, id);
            sim.EnsureStarted();
            var save = sim.CreateSaveData();
            save.club.reputation = reputation;
            sim.Restore(save);
            sim.RefreshListings();
            return sim;
        }

        static PropertyListing ListingIn(ClubSimulation sim, string locality) => sim.Listings.First(l => l.LocalityId == locality);

        // ---------------------------------------------------------------- ROOM-001 step 4: a plot at every site

        [Test]
        public void SiteHall_HasAPlot_WithWorkingStarterRooms_AndOlderSiteSavesGetThem()
        {
            // A Small site as the Site builder makes it: 12 × 10 m plot along the hall's west wall, hall door mid-wall.
            var site = new HallSiteCatalog.Site
            {
                localityId = "village", size = HallSize.Small, gridSize = new Vector2Int(26, 18), hasRoomPlot = true,
                roomPlot = new RoomPlot { width = 12, depth = 10, hallY0 = 0, hallY1 = 10, doorY0 = 4, doorY1 = 6, streetSide = PlotSide.West, starterDepth = 6 },
                roomPlotHallShift = -1,
            };
            var sim = Club(60f);
            sim.HallFactory = (id, size, loc) => site.CreateEmptyState(id, _data.Hall);
            Assert.IsTrue(sim.TryTakeHall(ListingIn(sim, "village").Id, false, out var hall, out string r), r);

            Assert.IsNotNull(hall.HallRooms, "rooms on the hall floor too, like the first hall");
            Assert.AreEqual(2, hall.Rooms.Rooms.Count, "reception + changing room");
            foreach (var room in hall.Rooms.Rooms)
                Assert.IsTrue(hall.Rooms.Status(room).Works, $"{hall.Rooms.Title(room)}: {string.Join("; ", hall.Rooms.Status(room).Problems)}");
            Assert.IsEmpty(hall.Rooms.ClubProblems());
            Assert.Greater(hall.RoomCapacity(RoomType.Changing), 0, "lockers");
            Assert.AreEqual(new GridRect(0, 7, 4, 4), hall.HallDoorFront(4, 2), "plot rows 4–5 = hall rows 7–10 (2y − 1)");

            // A site hall saved before sites had plots (no rooms in the save): it gets the starter rooms on load.
            var data = sim.CreateSaveData();
            var saved = data.facilities.First(x => x.id == hall.Id);
            saved.hasRooms = false;
            saved.rooms = null;
            saved.hallRooms = null;
            var load = new ClubSimulation(0, _data.Find, new ClubSettings(), 3u);
            load.AddFacility(_data.Facility(3, 20, 3));
            load.HallFactory = sim.HallFactory;
            var warnings = load.Restore(data);
            Assert.IsTrue(load.TryGetFacility(hall.Id, out var loaded), string.Join("; ", warnings));
            Assert.AreEqual(2, loaded.Rooms.Rooms.Count);
            foreach (var room in loaded.Rooms.Rooms) Assert.IsTrue(loaded.Rooms.Status(room).Works, loaded.Rooms.Title(room));
        }

        // ---------------------------------------------------------------- AC1: demand

        [Test]
        public void Potential_IsPopulationTimesInterestTimesShare()
        {
            var home = R.localities.First(l => l.home);
            Assert.GreaterOrEqual(LocalityDemand.Potential(home, 0f, R), 160, "home never caps an old save (L5 max admission 160)");
            var village = R.localities.First(l => l.id == "village");
            Assert.AreEqual(16, LocalityDemand.Potential(village, 0f, R));          // 8000 × 0.005 × 0.4
            Assert.AreEqual(40, LocalityDemand.Potential(village, 100f, R));        // × 1.0
            var city = R.localities.First(l => l.id == "city");
            Assert.Less(LocalityDemand.Share(50f, city.rivals, R), LocalityDemand.Share(50f, 0, R), "rivals take a share");
            Assert.Greater(LocalityDemand.Share(80f, 1, R), LocalityDemand.Share(20f, 1, R), "reputation grows the share");
        }

        [Test]
        public void Joins_StopAtTheLocalityPotential()
        {
            var sim = Club(60f);
            Assert.IsTrue(sim.TryTakeHall(ListingIn(sim, "village").Id, false, out var hall, out string r), r);
            hall.SetMaintenanceStaff(1); // MAINT-001: a sensible club keeps its tables in repair
            int maxPotential = 0;
            for (int d = 0; d < 120; d++)
            {
                maxPotential = System.Math.Max(maxPotential, sim.LocalityPotential("village"));
                sim.AdvanceDay();
                Assert.LessOrEqual(hall.Members, maxPotential + 1, $"day {d}: joins stop at the potential"); // +1: a visitor sign-up rounds up
            }
            Assert.Greater(hall.Members, 0);
            Assert.Less(maxPotential, hall.AdmissionLimit, "a village can't fill a 40-member hall");
        }

        // ---------------------------------------------------------------- AC2: buying, renting, selling

        [Test]
        public void Buying_NeedsReputationAndMoney_AddsAnEmptyWorkingHall()
        {
            var low = Club(10f);
            Assert.IsFalse(low.CanTakeHall(ListingIn(low, "smalltown"), false, out string reason));
            StringAssert.Contains("reputation 25", reason);

            var poor = Club(50f, 1000);
            Assert.IsFalse(poor.CanTakeHall(ListingIn(poor, "smalltown"), false, out reason));
            StringAssert.Contains("Need $", reason);

            var sim = Club(50f);
            var listing = ListingIn(sim, "smalltown");
            int money = sim.Ledger.Money;
            Assert.IsTrue(sim.TryTakeHall(listing.Id, false, out var hall, out reason), reason);
            Assert.AreEqual(money - listing.Price, sim.Ledger.Money);
            Assert.AreEqual(2, sim.Facilities.Count);
            Assert.AreEqual("smalltown", hall.LocalityId);
            Assert.AreEqual(listing.Name, hall.DisplayName);
            Assert.AreEqual(HallTenure.Owned, hall.Tenure);
            Assert.IsFalse(sim.Listings.Contains(listing));
            Assert.IsFalse(sim.CanTakeHall(listing, false, out _), "a listing is bought once");
        }

        // ---------------------------------------------------------------- DR-047: a market of unique sites

        [Test]
        public void Market_ListsEveryUnownedSiteOnce_WithItsFixedName()
        {
            var sim = Club(80f);
            var sites = R.localities.Where(l => !l.home).SelectMany(l => l.sizes.Select(s => (l, s))).ToList();
            Assert.AreEqual(sites.Count, sim.Listings.Count, "one listing per site");
            foreach (var (l, s) in sites)
            {
                var listing = sim.Listings.Single(x => x.LocalityId == l.id && x.Size == s);
                Assert.AreEqual(l.HallName(s), listing.Name, $"{l.id} {s} has its own name");
            }
            Assert.AreEqual(sim.Listings.Count, sim.Listings.Select(x => x.Name).Distinct().Count(), "every site name is unique");

            for (int i = 0; i < 3; i++) sim.RefreshListings();
            Assert.AreEqual(sites.Count, sim.Listings.Count, "new periods give new prices, not more halls");
        }

        [Test]
        public void Market_NeverListsASiteTheClubHas_ASoldSiteComesBack()
        {
            var sim = Club(80f);
            var listing = sim.Listings.First(x => x.LocalityId == "village" && x.Size == HallSize.Small);
            Assert.IsTrue(sim.TryTakeHall(listing.Id, false, out var hall, out string r), r);
            Assert.IsTrue(sim.HasHallAt("village", HallSize.Small));
            Assert.IsFalse(sim.Listings.Any(x => x.LocalityId == "village" && x.Size == HallSize.Small), "bought: off the market");
            sim.RefreshListings();
            Assert.IsFalse(sim.Listings.Any(x => x.LocalityId == "village" && x.Size == HallSize.Small), "and it stays off at the next period");
            Assert.IsTrue(sim.Listings.Any(x => x.LocalityId == "village" && x.Size == HallSize.Medium), "the locality's other site is still offered");

            Assert.IsTrue(sim.TryLeaveHall(hall.Id, out r), r);
            var back = sim.Listings.SingleOrDefault(x => x.LocalityId == "village" && x.Size == HallSize.Small);
            Assert.IsNotNull(back, "sold: the site is on the market again at once");
            Assert.AreEqual(listing.Name, back.Name);
        }

        [Test]
        public void ListingSizes_SurviveSaveAndLoad_OldSavesAreTidied()
        {
            var sim = Club(80f);
            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out string error), error);
            var copy = new ClubSimulation(0, _data.Find, new ClubSettings(), 3u);
            copy.AddFacility(_data.Facility(3, 0, 3));
            copy.HallFactory = (id, size, loc) => _data.Facility(1, 0, 0, id);
            copy.Restore(data);
            CollectionAssert.AreEquivalent(sim.Listings.Select(x => x.LocalityId + x.Size + x.Name),
                                           copy.Listings.Select(x => x.LocalityId + x.Size + x.Name), "KI-072: sizes kept");

            // An older save: random names, every listing saved without a size (read back as Medium), two per locality.
            foreach (var l in data.listings) { l.size = null; l.name = "Riverside Gym"; }
            var old = new ClubSimulation(0, _data.Find, new ClubSettings(), 3u);
            old.AddFacility(_data.Facility(3, 0, 3));
            old.HallFactory = (id, size, loc) => _data.Facility(1, 0, 0, id);
            old.Restore(data);
            Assert.AreEqual(sim.Listings.Count, old.Listings.Count, "duplicates dropped, missing sites added");
            Assert.AreEqual(old.Listings.Count, old.Listings.Select(x => x.LocalityId + x.Size).Distinct().Count());
            Assert.IsTrue(old.Listings.All(x => x.Name != "Riverside Gym"), "fixed site names");
        }

        [Test]
        public void Renting_PaysADepositThenDailyRent_NoticeClosesAfter14Days()
        {
            var sim = Club(50f);
            var listing = ListingIn(sim, "smalltown");
            int money = sim.Ledger.Money;
            Assert.IsTrue(sim.TryTakeHall(listing.Id, true, out var hall, out string r), r);
            Assert.AreEqual(money - listing.RentPerDay * R.rentDepositDays, sim.Ledger.Money);
            sim.AdvanceDay();
            Assert.AreEqual(-listing.RentPerDay, sim.Ledger.Finance.LastDay.Get(FinanceCategory.Rent));
            Assert.IsTrue(sim.TryLeaveHall(hall.Id, out r), r);
            for (int d = 0; d < 13; d++) { sim.AdvanceDay(); Assert.AreEqual(2, sim.Facilities.Count, $"open during notice, day {d}"); }
            int before = sim.Ledger.Money;
            string closed = null;
            sim.HallClosed += n => closed = n;
            sim.AdvanceDay();
            Assert.AreEqual(1, sim.Facilities.Count);
            Assert.AreEqual(listing.Name, closed);
            Assert.Greater(sim.Ledger.Finance.LastDay.Get(FinanceCategory.Sales), 0, "tables sold back");
        }

        [Test]
        public void Selling_ReturnsShareOfPricePlusEquipment_HomeCantBeSold()
        {
            var sim = Club(50f);
            Assert.IsFalse(sim.TryLeaveHall(sim.MainFacility.Id, out string r));
            var listing = ListingIn(sim, "smalltown");
            sim.TryTakeHall(listing.Id, false, out var hall, out _);
            int expected = Mathf.RoundToInt(listing.Price * R.sellValueShare) + hall.Layout.Items.Sum(i => i.Definition.SellValueFor(i.ColorIndex));
            Assert.AreEqual(expected, sim.SaleValue(hall));
            int money = sim.Ledger.Money;
            Assert.IsTrue(sim.TryLeaveHall(hall.Id, out r), r);
            Assert.AreEqual(money + expected, sim.Ledger.Money);
            Assert.AreEqual(1, sim.Facilities.Count);
        }

        // ---------------------------------------------------------------- AC3: club-wide

        [Test]
        public void Reputation_CountsAllHalls()
        {
            var sim = Club(50f);
            float single = sim.Club.EvaluateReputation(sim.MainFacility).size;
            sim.TryTakeHall(ListingIn(sim, "smalltown").Id, false, out var hall, out _);
            for (int d = 0; d < 30; d++) sim.AdvanceDay();
            var b = sim.Club.EvaluateReputation(sim.Facilities);
            int members = sim.Facilities.Sum(f => f.Members);
            Assert.AreEqual(sim.Club.Settings.maxSizePoints * Mathf.Clamp01(members / (float)sim.Club.Settings.membersForFullSize), b.size, 1e-3);
            Assert.Greater(hall.Members, 0);
            Assert.GreaterOrEqual(b.size, single);
        }

        // ---------------------------------------------------------------- AC7: coach lending and morale

        ClubSimulation WithCoach(out FacilityState away, out Coach coach)
        {
            var sim = Club(50f);
            sim.TryTakeHall(ListingIn(sim, "smalltown").Id, false, out away, out _);
            var cand = sim.Club.CoachCandidates.First(c => c.Role == CoachRole.Club);
            Assert.IsTrue(sim.TryHireCoach(cand.Id, out string r), r);
            coach = sim.Club.Coaches.Last();
            return sim;
        }

        [Test]
        public void Lending_MovesTheBonus_UpsetsTheGivingHall_CostsMorale()
        {
            var sim = WithCoach(out var away, out var coach);
            var home = sim.MainFacility;
            float homeBefore = home.Effects.coachingBonus;
            Assert.Greater(homeBefore, 0f);
            Assert.AreEqual(0f, away.Effects.coachingBonus, 1e-4);
            float morale = coach.Morale;

            Assert.IsTrue(sim.TryMoveCoach(coach.Id, away.Id, out string r), r);
            Assert.AreEqual(morale - 15f, coach.Morale, 1e-4);
            Assert.AreEqual(-5f, home.Effects.coachingBonus, 1e-4, "home lost the bonus and misses its coach");
            Assert.Greater(away.Effects.coachingBonus, 0f, "the coach helps the other hall now");
            for (int d = 0; d < 7; d++) sim.AdvanceDay();
            Assert.AreEqual(0f, home.Effects.coachingBonus, 1e-4, "the −5 lasts 7 days");
            Assert.AreEqual(morale - 15f - 7f, coach.Morale, 1e-3, "−1 per day away");

            Assert.IsTrue(sim.TryMoveCoach(coach.Id, home.Id, out r), r);
            Assert.IsFalse(coach.Lent);
            float back = coach.Morale;
            Assert.AreEqual(morale - 15f - 7f - 15f, back, 1e-3, "every move costs 15");
            for (int d = 0; d < 6; d++) sim.AdvanceDay();
            Assert.AreEqual(back, coach.Morale, 1e-3, "no recovery before settling for 7 days");
            for (int d = 0; d < 3; d++) sim.AdvanceDay();
            Assert.Greater(coach.Morale, back, "+2 a day once settled at home");
        }

        /// <summary>Sets a coach's morale through a save round trip (morale is read-only outside the simulation); returns the reloaded coach.</summary>
        static Coach SetMorale(ClubSimulation sim, int coachId, float morale)
        {
            var data = sim.CreateSaveData();
            data.club.coaches.First(c => c.id == coachId).morale = morale;
            sim.Restore(data);
            return sim.Club.Coaches.First(c => c.Id == coachId);
        }

        [Test]
        public void LowMorale_WeakensTheCoach_ThenTheyQuitUnlessItRecovers()
        {
            var sim = WithCoach(out var away, out var coach);
            float full = sim.Club.CoachingBonus(sim.MainFacility.Id, sim.MainFacility.Members);
            coach = SetMorale(sim, coach.Id, 35f);
            Assert.AreEqual(full * 0.8f, sim.Club.CoachingBonus(sim.MainFacility.Id, sim.MainFacility.Members), 1e-3, "below 40: 80 %");

            Coach unhappy = null, quit = null;
            sim.Club.CoachUnhappy += c => unhappy = c;
            sim.Club.CoachQuit += c => quit = c;
            Assert.IsTrue(sim.TryMoveCoach(coach.Id, away.Id, out _)); // 35 − 15 = 20 … then −1/day away
            sim.AdvanceDay();
            Assert.AreSame(coach, unhappy);
            int quitDay = coach.QuitDay;
            Assert.AreEqual(sim.Day + 14, quitDay);
            while (sim.Day < quitDay) { Assert.IsNull(quit); sim.AdvanceDay(); }
            Assert.AreSame(coach, quit);
            Assert.IsFalse(sim.Club.Coaches.Contains(coach));
        }

        [Test]
        public void LowMorale_Recovers_TheWarningIsLifted()
        {
            var sim = WithCoach(out var away, out var coach);
            coach = SetMorale(sim, coach.Id, 15f); // settled at home: +2 → 17, still below 20
            sim.AdvanceDay();
            Assert.GreaterOrEqual(coach.QuitDay, 0);
            bool stays = false;
            sim.Club.CoachStays += _ => stays = true;
            coach = SetMorale(sim, coach.Id, 31f);
            sim.Club.CoachStays += _ => stays = true; // events are on the same Club instance (restore reuses it)
            sim.AdvanceDay();
            Assert.IsTrue(stays);
            Assert.AreEqual(-1, coach.QuitDay);
        }

        // ---------------------------------------------------------------- AC6: save

        [Test]
        public void Save_V9_RoundTrip_KeepsHallsListingsAndLentCoach()
        {
            var sim = WithCoach(out var away, out var coach);
            sim.TryMoveCoach(coach.Id, away.Id, out _);
            sim.AdvanceDay();
            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out string error), error);

            var copy = new ClubSimulation(0, _data.Find, new ClubSettings(), 3u);
            copy.AddFacility(_data.Facility(3, 0, 3));
            copy.HallFactory = (id, size, loc) => _data.Facility(1, 0, 0, id);
            copy.Restore(data);
            Assert.AreEqual(2, copy.Facilities.Count);
            var a = copy.Facilities[1];
            Assert.AreEqual(away.Id, a.Id);
            Assert.AreEqual("smalltown", a.LocalityId);
            Assert.AreEqual(away.DisplayName, a.DisplayName);
            Assert.AreEqual(away.Members, a.Members);
            Assert.AreEqual(away.Tables, a.Tables, "layout restored into the empty factory hall");
            Assert.AreEqual(sim.Listings.Count, copy.Listings.Count);
            var c = copy.Club.Coaches.First(x => x.Id == coach.Id);
            Assert.AreEqual(away.Id, c.WorkHallId);
            Assert.AreEqual(coach.Morale, c.Morale, 1e-4);
            Assert.AreEqual(-5f, copy.MainFacility.Effects.coachingBonus, 1e-4, "the lend-out penalty survives the save");
        }

        [Test]
        public void V8Save_Migrates_ToHomeLocality_PlayingAsBefore()
        {
            var sim = new ClubSimulation(500, _data.Find, new ClubSettings(), 3u);
            sim.AddFacility(_data.Facility(2, 10, 2));
            sim.EnsureStarted();
            var data = sim.CreateSaveData();
            data.version = 8;
            foreach (var f in data.facilities) f.localityId = null;
            foreach (var c in data.club.coaches) c.morale = -1f;
            data.listings = null;
            Assert.IsTrue(SaveService.TryFromJson(JsonUtility.ToJson(data), out var loaded, out string error), error);
            Assert.AreEqual(SaveData.CurrentVersion, loaded.version);
            var copy = new ClubSimulation(0, _data.Find, new ClubSettings(), 3u);
            copy.AddFacility(_data.Facility(2, 0, 2));
            copy.Restore(loaded);
            Assert.AreEqual("home", copy.MainFacility.LocalityId);
            Assert.AreEqual(10, copy.MainFacility.Members);
            Assert.GreaterOrEqual(copy.MainFacility.PotentialMembers, copy.MainFacility.MaxAdmission, "home doesn't cap an old save");
        }

        // ---------------------------------------------------------------- AC5: balance

        /// <summary>
        /// Reputation 50, home L3. A small-town hall (4 tables, L1, fair prices) should pay back its price within
        /// about 60–120 days; a second hall in the same village (shared, saturated demand) should not (AC5).
        /// </summary>
        [Test]
        public void Balance_FittingLocalityPaysBack_SaturatedOneDoesNot()
        {
            int good = PaybackDays("smalltown", false, out int goodMembers, out int goodPrice);
            int saturated = PaybackDays("village", true, out int satMembers, out int satPrice);
            int small = PaybackDays("smalltown", false, out int smallMembers, out int smallPrice, HallSize.Small, 2);
            TestContext.WriteLine($"small town, Small hall with 2 tables: price ${smallPrice}, members {smallMembers}, payback {small} days");
            Assert.That(small, Is.InRange(40, 150), "a Small hall (2 tables) pays back too");
            TestContext.WriteLine($"small town: price ${goodPrice}, members {goodMembers}, payback {good} days");
            TestContext.WriteLine($"2nd village hall: price ${satPrice}, members {satMembers}, payback {(saturated < 0 ? "none in 240 days" : saturated + " days")}");
            Assert.That(good, Is.InRange(60, 120), "a fitting locality pays back in 60–120 days");
            Assert.That(saturated < 0 || saturated > 200, "a saturated locality doesn't pay back");
        }

        int PaybackDays(string locality, bool secondInSameLocality, out int members, out int price,
                        HallSize size = HallSize.Medium, int tables = 4)
        {
            var sim = Club(50f, 400000);
            sim.HallFactory = (id, s, loc) => _data.Facility(1, 0, tables, id);
            FacilityState hall;
            if (secondInSameLocality)
            {
                sim.TryTakeHall(sim.Listings.First(l => l.LocalityId == locality && l.Size != size).Id, false, out var first, out _); // the other size
                for (int d = 0; d < 60; d++) { Fair(sim); sim.AdvanceDay(); } // the first hall takes the village
            }
            var listing = sim.Listings.First(l => l.LocalityId == locality && l.Size == size);
            price = listing.Price + tables * _data.Table.price;
            Assert.IsTrue(sim.TryTakeHall(listing.Id, false, out hall, out string r), r);
            int earned = 0;
            for (int d = 1; d <= 240; d++)
            {
                Fair(sim);
                sim.AdvanceDay();
                earned += hall.LastDayIncome - hall.LastDayUpkeep - hall.LastDayMaintenance;
                if (earned >= price) { members = hall.Members; return d; }
            }
            members = hall.Members;
            return -1;
        }

        static void Fair(ClubSimulation sim)
        {
            foreach (var f in sim.Facilities)
            {
                f.SetMemberFee(f.FairMemberFee); f.SetVisitPrice(f.FairVisitPrice);
                if (f.MaintenanceStaff == 0) f.SetMaintenanceStaff(1); // MAINT-006: unrepaired tables break below 50 %
            }
        }
    }
}
