using System.IO;
using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;

namespace Trainoro.Tests
{
    /// <summary>Save/load round trips, versioning and file safety. Files go to a temp folder, never the real save.</summary>
    public class SaveTests
    {
        TestData _data;
        FacilityDefinition _def;
        string _dir;

        [SetUp]
        public void SetUp()
        {
            _data = new TestData();
            _def = _data.Hall;
            _dir = Path.Combine(Path.GetTempPath(), "TrainoroSaveTests_" + System.Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            _data.Dispose();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        ClubSimulation NewClub(out FacilityState hall)
        {
            var sim = new ClubSimulation(1000, _data.Find);
            hall = _data.Facility(1, 3);
            sim.AddFacility(hall);
            return sim;
        }

        /// <summary>Day 4, upgrading to L2 with 1 day left.</summary>
        ClubSimulation PlayedClub(out FacilityState hall)
        {
            var sim = NewClub(out hall);
            for (int i = 0; i < 2; i++) sim.AdvanceDay();
            sim.Ledger.Add(1000, "test grant");
            Assert.IsTrue(hall.TryUpgrade(sim.Ledger));
            sim.AdvanceDay();
            return sim;
        }

        static void AssertSameState(ClubSimulation expected, FacilityState expectedHall, ClubSimulation actual, FacilityState actualHall)
        {
            Assert.AreEqual(expected.Day, actual.Day);
            Assert.AreEqual(expected.Ledger.Money, actual.Ledger.Money);
            Assert.AreEqual(expectedHall.Level, actualHall.Level);
            Assert.AreEqual(expectedHall.Members, actualHall.Members);
            Assert.AreEqual(expectedHall.UpgradeDaysLeft, actualHall.UpgradeDaysLeft);
            Assert.AreEqual(expectedHall.LastDayIncome, actualHall.LastDayIncome);
            Assert.AreEqual(expectedHall.MemberFee, actualHall.MemberFee);
            Assert.AreEqual(expectedHall.VisitPrice, actualHall.VisitPrice);
            Assert.AreEqual(expectedHall.MemberHappiness, actualHall.MemberHappiness, 1e-4);
            Assert.AreEqual(expectedHall.VisitorHappiness, actualHall.VisitorHappiness, 1e-4);
            Assert.AreEqual(expectedHall.LastDayVisitors, actualHall.LastDayVisitors);
        }

        [Test]
        public void Json_RoundTrip_RestoresDayMoneyAndFacility()
        {
            var original = PlayedClub(out var hall);
            hall.SetMemberFee(14);
            hall.SetVisitPrice(9);
            string json = SaveService.ToJson(original.CreateSaveData());

            Assert.IsTrue(SaveService.TryFromJson(json, out var data, out string error), error);
            var loaded = NewClub(out var loadedHall);
            CollectionAssert.IsEmpty(loaded.Restore(data));
            AssertSameState(original, hall, loaded, loadedHall);

            // Both continue identically after load.
            original.AdvanceDay();
            loaded.AdvanceDay();
            AssertSameState(original, hall, loaded, loadedHall);
            Assert.AreEqual(2, loadedHall.Level);
        }

        [Test]
        public void Json_RoundTrip_KeepsManagerMatchRecord()
        {
            var original = PlayedClub(out _);
            original.Club.RecordManagerMatch(true);
            original.Club.RecordManagerMatch(true);
            original.Club.RecordManagerMatch(false);
            original.Club.RecordManagerStars(0, 3); original.Club.RecordManagerStars(0, 1); original.Club.RecordManagerStars(1, 2);
            string json = SaveService.ToJson(original.CreateSaveData());

            Assert.IsTrue(SaveService.TryFromJson(json, out var data, out string error), error);
            var loaded = NewClub(out _);
            loaded.Restore(data);
            Assert.AreEqual(2, loaded.Club.ManagerWins);
            Assert.AreEqual(1, loaded.Club.ManagerLosses);
            Assert.AreEqual(3, loaded.Club.ManagerStars(0)); Assert.AreEqual(2, loaded.Club.ManagerStars(1)); // PLAY-001: the best ones
            Assert.AreEqual(5, loaded.Club.ManagerStarsTotal);

            // Older saves have no record: it starts at 0-0.
            Assert.IsTrue(SaveService.TryFromJson(json.Replace("\"managerWins\"", "\"oldW\"").Replace("\"managerLosses\"", "\"oldL\"").Replace("\"managerStars\"", "\"oldS\""), out var old, out error), error);
            var fresh = NewClub(out _);
            fresh.Restore(old);
            Assert.AreEqual(0, fresh.Club.ManagerWins);
            Assert.AreEqual(0, fresh.Club.ManagerLosses);
            Assert.AreEqual(0, fresh.Club.ManagerStarsTotal);
        }

        [Test]
        public void File_RoundTrip_WritesAtomically_AndKeepsBackup()
        {
            var service = new SaveService(_dir);
            var original = PlayedClub(out var hall);
            service.Save("test", original.CreateSaveData());
            original.AdvanceDay();
            service.Save("test", original.CreateSaveData());

            Assert.IsTrue(File.Exists(service.GetPath("test")));
            Assert.IsTrue(File.Exists(service.GetPath("test") + ".bak"));
            Assert.IsFalse(File.Exists(service.GetPath("test") + ".tmp"));

            Assert.IsTrue(service.TryLoad("test", out var data, out string error), error);
            var loaded = NewClub(out var loadedHall);
            loaded.Restore(data);
            AssertSameState(original, hall, loaded, loadedHall);
        }

        [Test]
        public void Load_CorruptMainFile_FallsBackToBackup()
        {
            var service = new SaveService(_dir);
            var sim = NewClub(out _);
            service.Save("test", sim.CreateSaveData()); // day 1
            sim.AdvanceDay();
            service.Save("test", sim.CreateSaveData()); // day 2, day 1 → .bak
            File.WriteAllText(service.GetPath("test"), "{ not json");

            Assert.IsTrue(service.TryLoad("test", out var data, out string error));
            Assert.AreEqual(1, data.day);
            StringAssert.Contains("backup", error);
        }

        [Test]
        public void Load_MissingSlot_ReturnsFalse()
        {
            var service = new SaveService(_dir);
            Assert.IsFalse(service.Exists("nope"));
            Assert.IsFalse(service.TryLoad("nope", out _, out _));
        }

        [Test]
        public void Json_RejectsNewerVersion_AndGarbage()
        {
            var data = new SaveData { version = SaveData.CurrentVersion + 1 };
            Assert.IsFalse(SaveService.TryFromJson(SaveService.ToJson(data), out _, out string error));
            StringAssert.Contains("newer", error);
            Assert.IsFalse(SaveService.TryFromJson("", out _, out _));
        }

        /// <summary>KI-168: a club loaded again every morning goes the same way as one that is never loaded.</summary>
        [Test]
        public void Ki168_LoadingEveryDay_ChangesNoMembersOrBalls()
        {
            ClubSimulation Club(out FacilityState h)
            {
                var s = new ClubSimulation(100000, _data.Find, new ClubSettings(), 5u);
                h = _data.Facility(3, 20, 3);
                s.AddFacility(h);
                return s;
            }
            var sim = Club(out var hall);
            hall.SetMemberFee(hall.FairMemberFee * 3 / 2); // too dear: people leave and join in parts of a member
            var loaded = Club(out var loadedHall);
            loaded.Restore(sim.CreateSaveData());
            bool parts = false;
            for (int day = 0; day < 40; day++)
            {
                Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(loaded.CreateSaveData()), out var data, out string error), error);
                parts |= data.facilities[0].priceChurnCarry > 0f && data.facilities[0].ballCarry > 0f;
                loaded = Club(out loadedHall);
                loaded.Restore(data);
                sim.AdvanceDay();
                loaded.AdvanceDay();
                FacilitySaveData a = hall.ToSaveData(), b = loadedHall.ToSaveData();
                Assert.AreEqual((a.members, a.casualMembers, a.competitiveMembers, a.balls), (b.members, b.casualMembers, b.competitiveMembers, b.balls), $"day {day}");
            }
            Assert.IsTrue(parts, "the test had parts of members and balls to lose");
        }

        [Test]
        public void Ki168_DamagedRunningTotals_AreCut()
        {
            var sim = NewClub(out var hall);
            var data = sim.CreateSaveData();
            data.facilities[0].priceChurnCarry = 1e9f;
            data.facilities[0].ballCarry = float.NaN;
            data.facilities[0].vipCarry = -0.5f;
            sim.Restore(data);
            var again = hall.ToSaveData();
            Assert.AreEqual(1f, again.priceChurnCarry);
            Assert.AreEqual(0f, again.ballCarry);
            Assert.AreEqual(-0.5f, again.vipCarry);
        }

        [Test]
        public void Restore_UnknownFacility_IsSkipped_AndValuesAreClamped()
        {
            var sim = NewClub(out var hall);
            var data = new SaveData { day = 10, money = 5 };
            data.facilities.Add(new FacilitySaveData { id = "old_gym", level = 3 });
            data.facilities.Add(new FacilitySaveData { id = "training_hall", level = 99, members = 999, upgradeDaysLeft = 4 });

            var warnings = sim.Restore(data);

            Assert.AreEqual(1, warnings.Count);
            StringAssert.Contains("old_gym", warnings[0]);
            Assert.AreEqual(10, sim.Day);
            Assert.AreEqual(5, sim.Ledger.Money);
            Assert.AreEqual(_def.MaxLevel, hall.Level);
            Assert.AreEqual(hall.MaxAdmission, hall.Members); // KI-162: more than optimal is allowed, more than the maximum isn't
            Assert.AreEqual(0, hall.UpgradeDaysLeft); // max level cannot be under construction
        }
    }
}
