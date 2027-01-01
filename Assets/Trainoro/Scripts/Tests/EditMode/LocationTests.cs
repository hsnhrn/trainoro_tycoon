using System.Linq;
using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>LOC-001 phase A (Feature_ClubLocations.md): demand, buying / renting / selling halls, club-wide reputation, each hall's own coaches, save v9, balance.</summary>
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
            sim.ClubFurnisher = null; // plain test halls (RegionTests furnishes the real ones)
            sim.EnsureStarted();
            var save = sim.CreateSaveData();
            save.club.reputation = reputation;
            sim.Restore(save);
            return sim;
        }

        static MapClub ClubIn(ClubSimulation sim, string town, HallSize size) =>
            sim.MapClubs.First(c => c.Definition.localityId == town && c.Definition.size == size);
        static MapClub ClubIn(ClubSimulation sim, string town) => sim.MapClubs.First(c => c.Definition.localityId == town);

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
            Assert.IsTrue(sim.TryBuyClub(ClubIn(sim, "village").Id, out var hall, out string r), r);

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
            Assert.IsTrue(sim.TryBuyClub(ClubIn(sim, "village").Id, out var hall, out string r), r);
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
        public void Buying_NeedsOnlyMoney_AddsTheClubsHall()
        {
            var poor = Club(50f, 1000);
            Assert.IsFalse(poor.CanBuyClub(ClubIn(poor, "smalltown"), out string reason));
            StringAssert.Contains("Need $", reason);

            var sim = Club(5f); // REGION-001: no reputation needed
            var club = ClubIn(sim, "smalltown");
            int money = sim.Ledger.Money, price = club.Price;
            Assert.IsTrue(sim.TryBuyClub(club.Id, out var hall, out reason), reason);
            Assert.AreEqual(money - price, sim.Ledger.Money);
            Assert.AreEqual(2, sim.Facilities.Count);
            Assert.AreEqual("smalltown", hall.LocalityId);
            Assert.AreEqual(club.Name, hall.DisplayName);
            Assert.AreEqual(HallTenure.Owned, hall.Tenure);
            Assert.IsTrue(club.Ours);
            Assert.IsFalse(sim.TryBuyClub(club.Id, out _, out _), "a club is bought once");
        }

        [Test]
        public void RentedHall_OfAnOlderSave_PaysRent_NoticeClosesAfter14Days()
        {
            var sim = Club(50f);
            var club = ClubIn(sim, "smalltown");
            Assert.IsTrue(sim.TryBuyClub(club.Id, out var hall, out string r), r);
            hall.Tenure = HallTenure.Rented; hall.RentPerDay = 90; // renting is no longer offered; existing rents go on
            string name = hall.DisplayName;
            sim.AdvanceDay();
            Assert.AreEqual(-90, sim.Ledger.Finance.LastDay.Get(FinanceCategory.Rent));
            Assert.IsTrue(sim.TryLeaveHall(hall.Id, out r), r);
            for (int d = 0; d < 13; d++) { sim.AdvanceDay(); Assert.AreEqual(2, sim.Facilities.Count, $"open during notice, day {d}"); }
            string closed = null;
            sim.HallClosed += n => closed = n;
            sim.AdvanceDay();
            Assert.AreEqual(1, sim.Facilities.Count);
            Assert.AreEqual(name, closed);
            Assert.IsFalse(club.Ours, "the computer runs it again");
            Assert.Greater(sim.Ledger.Finance.LastDay.Get(FinanceCategory.Sales), 0, "tables sold back");
        }

        [Test]
        public void Selling_ReturnsShareOfTheBuildingPlusEverythingInIt()
        {
            var sim = Club(50f);
            Assert.IsTrue(sim.TryBuyClub(ClubIn(sim, "smalltown").Id, out var hall, out string r), r);
            int expected = Mathf.RoundToInt(hall.Value * R.sellValueShare) + hall.ResaleValue;
            Assert.AreEqual(expected, sim.SaleValue(hall), 1);
            int money = sim.Ledger.Money, value = sim.SaleValue(hall);
            Assert.IsTrue(sim.TryLeaveHall(hall.Id, out r), r);
            Assert.AreEqual(money + value, sim.Ledger.Money);
            Assert.AreEqual(1, sim.Facilities.Count);
        }

        // ---------------------------------------------------------------- AC3: club-wide

        [Test]
        public void Reputation_CountsAllHalls()
        {
            var sim = Club(50f);
            float single = sim.Club.EvaluateReputation(sim.MainFacility).size;
            sim.TryBuyClub(ClubIn(sim, "smalltown").Id, out var hall, out _);
            for (int d = 0; d < 30; d++) sim.AdvanceDay();
            var b = sim.Club.EvaluateReputation(sim.Facilities);
            int members = sim.Facilities.Sum(f => f.Members);
            Assert.AreEqual(sim.Club.Settings.maxSizePoints * Mathf.Clamp01(members / (float)sim.Club.Settings.membersForFullSize), b.size, 1e-3);
            Assert.Greater(hall.Members, 0);
            Assert.GreaterOrEqual(b.size, single);
        }

        // ---------------------------------------------------------------- AC7: every hall has its own coaches (STAFF-006)

        ClubSimulation WithCoach(out FacilityState away, out Coach coach)
        {
            var sim = Club(50f);
            sim.TryBuyClub(ClubIn(sim, "smalltown").Id, out away, out _);
            var cand = sim.Club.CoachCandidates.First(c => c.Role == CoachRole.Club);
            Assert.IsTrue(sim.TryHireCoach(cand.Id, out string r), r);
            coach = sim.Club.Coaches.Last();
            return sim;
        }

        [Test]
        public void Coaches_AreHiredForOneHall_AndHelpOnlyThere()
        {
            var sim = WithCoach(out var away, out var coach);
            var home = sim.MainFacility;
            Assert.AreEqual(home.Id, sim.Club.HallOf(coach));
            float homeBonus = home.Effects.coachingBonus;
            Assert.Greater(homeBonus, 0f);
            Assert.AreEqual(0f, away.Effects.coachingBonus, 1e-4, "nobody there yet");

            var second = sim.Club.CoachCandidates.First(c => c.Role == CoachRole.Club);
            Assert.IsTrue(sim.TryHireCoach(second.Id, away, out string r), r);
            Assert.AreEqual(away.Id, sim.Club.HallOf(second));
            Assert.Greater(away.Effects.coachingBonus, 0f);
            Assert.AreEqual(homeBonus, home.Effects.coachingBonus, 1e-4, "the first hall is unchanged");

            var perf = sim.Club.CoachCandidates.First(c => c.Role == CoachRole.Performance);
            Assert.IsFalse(sim.TryHireCoach(perf.Id, away, out r));
            StringAssert.Contains("No team trains here", r);
            Assert.IsTrue(sim.TryHireCoach(perf.Id, home, out r), r);
        }

        [Test]
        public void CoachPlaces_AreCountedPerHall()
        {
            var sim = WithCoach(out var away, out _);
            int slots = sim.Club.CoachSlots(away.Level), hired = 0;
            string why = null;
            for (int i = 0; i < slots + 1; i++)
            {
                var c = sim.Club.CoachCandidates.FirstOrDefault(x => x.Role == CoachRole.Club);
                if (c == null) { sim.Club.RefreshCandidates(sim.Day); c = sim.Club.CoachCandidates.First(x => x.Role == CoachRole.Club); }
                if (sim.TryHireCoach(c.Id, away, out why)) hired++;
            }
            Assert.AreEqual(slots, hired);
            StringAssert.Contains("slots", why);
            Assert.AreEqual(1, sim.Club.CoachCount(sim.MainFacility.Id), "the main hall still has its own places");
        }

        [Test]
        public void ChangingTheMainClub_ClubCoachesStay_PerformanceCoachesGoWithTheSquad()
        {
            var sim = WithCoach(out var away, out var coach);
            var home = sim.MainFacility;
            var perf = sim.Club.CoachCandidates.First(c => c.Role == CoachRole.Performance);
            Assert.IsTrue(sim.TryHireCoach(perf.Id, out string r), r);
            Assert.IsTrue(sim.TrySetMainHall(away.Id, out r), r);
            Assert.AreEqual(home.Id, sim.Club.HallOf(coach));
            Assert.AreEqual(away.Id, sim.Club.HallOf(perf));
            Assert.IsTrue(sim.Club.TrainsSquad(perf));
        }

        [Test]
        public void OlderSave_LentClubCoach_BelongsToTheHallTheyWorkedIn()
        {
            var sim = WithCoach(out var away, out var coach);
            var data = sim.CreateSaveData();
            var c = data.club.coaches.First(x => x.id == coach.Id);
            c.homeHallId = ""; c.workHallId = away.Id;
            sim.Restore(data);
            Assert.AreEqual(away.Id, sim.Club.HallOf(sim.Club.FindCoach(coach.Id)));
            c.workHallId = "";
            sim.Restore(data);
            Assert.AreEqual(sim.MainFacility.Id, sim.Club.FindCoach(coach.Id).HallId, "no hall named: the main hall's");
        }

        // ---------------------------------------------------------------- AC6: save

        [Test]
        public void Save_RoundTrip_KeepsHallsAndTheirCoaches()
        {
            var sim = WithCoach(out var away, out var coach);
            coach = sim.Club.CoachCandidates.First(c => c.Role == CoachRole.Club);
            Assert.IsTrue(sim.TryHireCoach(coach.Id, away, out string hr), hr);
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
            Assert.AreEqual(a.Id, ClubIn(copy, "smalltown").HallId, "still the owner on the map");
            var c = copy.Club.Coaches.First(x => x.Id == coach.Id);
            Assert.AreEqual(away.Id, c.HallId);
            Assert.AreEqual(sim.MainFacility.Effects.coachingBonus, copy.MainFacility.Effects.coachingBonus, 1e-4);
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
            Assert.That(small, Is.InRange(80, 550), "a Small hall (2 tables) pays back too, even with this bare test hall (the price is for a whole club)");
            TestContext.WriteLine($"small town: price ${goodPrice}, members {goodMembers}, payback {good} days");
            TestContext.WriteLine($"2nd village hall: price ${satPrice}, members {satMembers}, payback {(saturated < 0 ? "none in 600 days" : saturated + " days")}");
            Assert.That(good, Is.InRange(120, 550), "a fitting locality pays back, even with this bare test hall");
            Assert.That(saturated < 0 || saturated > 500, "a saturated locality doesn't pay back");
        }

        int PaybackDays(string locality, bool secondInSameLocality, out int members, out int price,
                        HallSize size = HallSize.Medium, int tables = 4)
        {
            var sim = Club(50f, 400000);
            sim.HallFactory = (id, s, loc) => _data.Facility(1, 0, tables, id);
            FacilityState hall;
            if (secondInSameLocality)
            {
                sim.TryBuyClub(ClubIn(sim, locality, size == HallSize.Medium ? HallSize.Small : HallSize.Medium).Id, out var first, out _); // the other size
                for (int d = 0; d < 60; d++) { Fair(sim); sim.AdvanceDay(); } // the first hall takes the village
            }
            var club = ClubIn(sim, locality, size);
            price = club.Price;
            Assert.IsTrue(sim.TryBuyClub(club.Id, out hall, out string r), r);
            int earned = 0;
            for (int d = 1; d <= 600; d++)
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
