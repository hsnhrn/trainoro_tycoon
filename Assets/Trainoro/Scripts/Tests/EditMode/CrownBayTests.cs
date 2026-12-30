using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;
using UnityEditor;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>REGION-001 phases 5–6: Crown Bay, its exclusive rooms and items, and what only its owner gets.</summary>
    public class CrownBayTests
    {
        const string Id = "crown";
        static FacilityDefinition RealHall => AssetDatabase.LoadAssetAtPath<FacilityDefinition>("Assets/Trainoro/Data/TrainingHallDefinition.asset");
        static HallSiteCatalog Sites => AssetDatabase.LoadAssetAtPath<HallSiteCatalog>("Assets/Trainoro/Data/HallSites.asset");
        static EquipmentCatalog Shop => AssetDatabase.LoadAssetAtPath<EquipmentCatalog>("Assets/Trainoro/Data/EquipmentCatalog.asset");

        static EquipmentDefinition Find(string id)
        {
            var d = Shop.Find(id);
            return d != null ? d : RealHall.rooms.furniture.FirstOrDefault(x => x != null && x.id == id);
        }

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

        static ClubSimulation Owner(out FacilityState hall, int extra = 5000000)
        {
            var sim = Real(25000000 + extra);
            Assert.IsTrue(sim.TryBuyClub(Id, out hall, out string r), r);
            sim.AdvanceDay();
            return sim;
        }

        [Test]
        public void Crown_HasItsOwnBuilding_WithEverythingInIt()
        {
            var sim = Real(0);
            var club = sim.MapClubById(Id);
            var b = sim.Blueprint(club);
            var hall = sim.BuildClubHall(club, "t");
            var built = hall.RoomLayouts.SelectMany(l => l.Rooms.Where(r => r.HasPurpose).Select(r => (l, r))).ToList();
            TestContext.WriteLine($"tables {hall.Tables}/{b.Tables}, members {hall.Members}, VIPs {hall.VipMembers}/{hall.VipLimit}, robots {hall.RobotPlayers}, net {hall.NetPerDay}/day, resale {hall.ResaleValue:N0}; " +
                                  string.Join(", ", built.Select(x => x.l.Title(x.r))));
            Assert.IsTrue(hall.IsCrown);
            Assert.AreEqual(b.Tables, hall.Tables);
            Assert.AreEqual(0, new ClubBlueprints.Walk(hall).TablesCutOff(), "people can walk to every table");
            Assert.AreEqual(b.Rooms.Count + 2, built.Count, "reception, changing room and every planned room");
            foreach (var (l, r) in built) Assert.IsTrue(l.Status(r).Works, $"{l.Title(r)}: {string.Join("; ", l.Status(r).Problems)}");
            RegionTests.AssertWayInIsFree(hall);
            Assert.IsTrue(hall.HasAcademy && hall.HasTournamentHall);
            Assert.AreEqual(1f, hall.StudioShare);
            Assert.GreaterOrEqual(hall.RobotPlayers, 2);
            Assert.Greater(hall.VipMembers, 10);
            foreach (var id in new[] { "room.crown.ledwall", "room.crown.sculpture" })
                Assert.IsTrue(hall.Layout.Items.Any(i => i.Definition.id == id), id);
            Assert.Less(hall.ResaleValue, club.Price);
        }

        [Test]
        public void ExclusiveItemsRoomsAndFloors_AreRefusedEverywhereElse()
        {
            var sim = Owner(out var crown);
            var home = sim.Facilities.First(f => !f.IsCrown);
            var items = RealHall.rooms.furniture.Where(d => d != null && d.crownOnly).ToList();
            Assert.AreEqual(11, items.Count);
            home.SetClubLevel(5);
            foreach (var d in items)
            {
                Assert.IsFalse(home.CanBuyRoomItem(d, sim.Ledger, out string why), d.id);
                Assert.AreEqual(FacilityState.CrownOnly, why, d.id);
            }
            Assert.IsTrue(items.Any(d => crown.CanBuyRoomItem(d, sim.Ledger, out _)), "but Crown Bay can buy them");
        }

        [Test]
        public void Vips_FillTheirPlaces_PayThreeTimesTheFee_AndLeaveAnUnhappyClub()
        {
            var sim = Owner(out var hall);
            Assert.AreEqual(Mathf.RoundToInt(hall.FairMemberFee * 3f), hall.VipFee);
            Assert.AreEqual(hall.VipIncomePerDay, sim.Ledger.Finance.LastDay.Get(FinanceCategory.Vip), hall.VipFee * 3);
            for (int d = 0; d < 40; d++) sim.AdvanceDay();
            Assert.Greater(hall.VipMembers, hall.VipLimit * 0.7f);
            Assert.LessOrEqual(hall.VipMembers, hall.VipLimit);
            int before = hall.VipMembers;
            hall.SetMemberFee(hall.FairMemberFee * 6); // nobody is happy at that price
            for (int d = 0; d < 60; d++) sim.AdvanceDay();
            TestContext.WriteLine($"happiness {hall.MemberHappiness:0}: VIPs {before} → {hall.VipMembers}");
            Assert.Less(hall.VipMembers, before);
        }

        [Test]
        public void TvStudio_PaysByDivision_AndSponsorsPayMore()
        {
            var sim = Owner(out var hall);
            Assert.AreEqual(hall.RoomRules.tvPayByDivision[sim.League.Division], hall.StudioPayPerDay);
            Assert.AreEqual(hall.StudioPayPerDay, sim.Ledger.Finance.LastDay.Get(FinanceCategory.Television));
            Assert.AreEqual(1.25f, sim.Club.Sponsors.PayFactor, 1e-4f);
        }

        [Test]
        public void Academy_BringsTalentsEveryWeek_AndTrainsTheMainClubsSquad()
        {
            var sim = Owner(out var hall);
            Assert.AreEqual(0f, sim.Club.AcademyGain, "the squad still trains at home");
            Assert.IsTrue(sim.TrySetMainHall(hall.Id, out string r), r);
            sim.AdvanceDay();
            Assert.AreEqual(0.25f, sim.Club.AcademyGain, 1e-4f);
            var seen = new HashSet<int>();
            for (int d = 0; d < 28; d++)
            {
                sim.AdvanceDay();
                foreach (var p in sim.Club.PlayerCandidates.Where(p => p.FromAcademy))
                {
                    seen.Add(p.Id);
                    Assert.That(p.Potential, Is.InRange(85, 98));
                    Assert.That(p.Age, Is.InRange(11, 15));
                }
            }
            Assert.That(seen.Count, Is.InRange(8, 10), "two a week");
        }

        [Test]
        public void GrandMasters_OnceASeason_SixteenPlayers_AwayFromTheMonthlyTournament()
        {
            var sim = Owner(out _);
            var held = new List<TournamentResult>(); var seasons = new List<int>(); var monthly = new List<int>();
            sim.League.TournamentPlayed += (t, _) => { if (t.Grand) { held.Add(t); seasons.Add(sim.League.Season); } else monthly.Add(t.Day); };
            int first = sim.League.Season;
            while (sim.League.Season < first + 3) sim.AdvanceDay();
            Assert.AreEqual(3, held.Count);
            CollectionAssert.AllItemsAreUnique(seasons);
            foreach (var t in held)
            {
                Assert.AreEqual(4, t.Rounds.Count);
                Assert.AreEqual(8, t.Rounds[0].Count);
                Assert.IsTrue(t.Hosted && t.Spectators > 0);
                Assert.IsTrue(monthly.All(d => Mathf.Abs(d - t.Day) >= 7));
                foreach (var club in t.Rounds[0].SelectMany(m => new[] { m.ClubA, m.ClubB }).GroupBy(c => c)) Assert.LessOrEqual(club.Count(), 2);
            }
            TestContext.WriteLine(string.Join("\n", held.Select(t => $"day {t.Day}: {t.WinnerName}, {t.Spectators} spectators, ${t.HostingIncome:N0}")));
        }

        [Test]
        public void GrandMasters_AreShownInTheHall()
        {
            var sim = Owner(out _);
            while (sim.Day < sim.League.GrandMastersDay - 1) sim.AdvanceDay();
            Assert.IsTrue(MatchDayModel.FindTournament(sim.League, sim.Club, sim.Day, out int day, out var t));
            Assert.AreEqual(sim.League.GrandMastersDay, day);
            Assert.IsNull(t);
            sim.AdvanceDay();
            Assert.IsTrue(MatchDayModel.FindTournament(sim.League, sim.Club, sim.Day, out day, out t) && t.Grand);
            StringAssert.Contains("Grand Masters", MatchDayModel.TournamentBoard(MatchShowPhase.Playing, "X", t, 0, _ => "club").top);
        }

        [Test]
        public void EverythingExclusive_EndsWhenCrownBayIsSold()
        {
            var sim = Owner(out var hall);
            Assert.IsTrue(sim.TrySetMainHall(hall.Id, out string r), r);
            for (int d = 0; d < 8; d++) sim.AdvanceDay();
            Assert.IsTrue(sim.Club.HostsGrandMasters && sim.Club.PlayerCandidates.Any(p => p.FromAcademy));
            Assert.IsTrue(sim.TryLeaveHall(hall.Id, out r), r);
            sim.AdvanceDay();
            Assert.IsFalse(sim.Club.HostsGrandMasters);
            Assert.AreEqual(0f, sim.Club.AcademyGain);
            Assert.AreEqual(1f, sim.Club.Sponsors.PayFactor);
            Assert.IsFalse(sim.Club.PlayerCandidates.Any(p => p.FromAcademy));
            Assert.AreEqual(0, sim.Ledger.Finance.LastDay.Get(FinanceCategory.Vip) + sim.Ledger.Finance.LastDay.Get(FinanceCategory.Television));
        }

        [Test]
        public void VipsTalentsAndGrandMasters_AreSaved()
        {
            var sim = Owner(out var hall);
            while (sim.League.LastGrandMasters == null) sim.AdvanceDay();
            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out string e), e);
            var copy = Real(0);
            copy.Restore(data);
            var h = copy.Facilities.First(f => f.IsCrown);
            Assert.AreEqual(hall.VipMembers, h.VipMembers);
            Assert.AreEqual(hall.RobotPlayers, h.RobotPlayers);
            Assert.AreEqual(sim.Club.PlayerCandidates.Count(p => p.FromAcademy), copy.Club.PlayerCandidates.Count(p => p.FromAcademy));
            Assert.AreEqual(sim.League.LastGrandMasters.WinnerName, copy.League.LastGrandMasters.WinnerName);
            Assert.IsTrue(copy.Club.HostsGrandMasters);
        }

        /// <summary>Not a pass/fail balance check: prints what the owner earns; only guards against it being a money machine or a sink.</summary>
        [Test]
        public void CrownBay_EarnsWell_ButPaysBackOverYears()
        {
            var sim = Owner(out var hall);
            Assert.IsTrue(sim.TrySetMainHall(hall.Id, out string r), r);
            int start = sim.Ledger.Money, from = sim.Day;
            for (int d = 0; d < 365; d++) sim.AdvanceDay();
            float perDay = (sim.Ledger.Money - start) / (float)(sim.Day - from);
            var t = sim.Ledger.Finance.Total(30);
            TestContext.WriteLine($"${perDay:N0} a day over a year; payback {25000000 / perDay:0} days; members {hall.Members}, happiness {hall.MemberHappiness:0}, VIPs {hall.VipMembers}, level {hall.Level}, division {sim.League.Division}\n" +
                string.Join(", ", System.Enum.GetValues(typeof(FinanceCategory)).Cast<FinanceCategory>().Where(c => t.Get(c) != 0).Select(c => $"{c} {t.Get(c) / t.Day}")));
            TestContext.WriteLine($"limit {hall.RatedMemberLimit}/{hall.AdmissionLimit}: " + string.Join(", ", hall.RatingHints().Select(h => $"{h.part} {h.points:0.0}")));
            Assert.Greater(perDay, 2000f);
            Assert.Greater(25000000 / perDay, 400f);
        }
    }
}
