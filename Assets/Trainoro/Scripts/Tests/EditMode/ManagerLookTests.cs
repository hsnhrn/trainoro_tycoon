using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;

namespace Trainoro.Tests
{
    /// <summary>CHAR-009: the manager's chosen look (values, stepping, save, older saves).</summary>
    public class ManagerLookTests
    {
        TestData _data;
        [SetUp] public void SetUp() => _data = new TestData();
        [TearDown] public void TearDown() => _data.Dispose();

        ClubSimulation NewClub()
        {
            var sim = new ClubSimulation(1000, _data.Find, new ClubSettings(), 7u);
            sim.AddFacility(_data.Facility(1, 3, 1));
            sim.EnsureStarted();
            return sim;
        }

        [Test]
        public void Look_ClampsOutfitAndKit_EmptyBodyMeansDefault()
        {
            var l = new ManagerLook("", 9, -3);
            Assert.IsNull(l.Body);
            Assert.AreEqual(ManagerLook.Outfits - 1, l.Outfit);
            Assert.AreEqual(0, l.Kit);
            Assert.IsTrue(new ManagerLook(null, -1, 0).Street);
            Assert.AreEqual(ManagerLook.Default, new ManagerLook(null, 0, 0));
            Assert.AreEqual(new ManagerLook("Member_B", 2, 4), ManagerLook.Default.WithBody("Member_B").WithOutfit(2).WithKit(4));
        }

        [Test]
        public void Cycle_WrapsBothWays_BodyIndexFallsBackToFirst()
        {
            Assert.AreEqual(0, ManagerLook.Cycle(3, 1, 4));
            Assert.AreEqual(3, ManagerLook.Cycle(0, -1, 4));
            Assert.AreEqual(0, ManagerLook.Cycle(5, 1, 0), "no bodies: stays at 0");
            var names = new[] { "Member_A_v2", "Member_B", "Coach_A" };
            Assert.AreEqual(2, ManagerLook.BodyIndex("Coach_A", names));
            Assert.AreEqual(0, ManagerLook.BodyIndex("Removed_Body", names), "a body that is gone: the first one");
            Assert.AreEqual(0, ManagerLook.BodyIndex(null, names));
        }

        [Test]
        public void SetLook_RaisesLookChangedOnlyOnAChange()
        {
            var sim = NewClub();
            Assert.AreEqual(ManagerLook.Default, sim.Club.Look);
            int changed = 0;
            sim.Club.LookChanged += () => changed++;
            sim.Club.SetLook(new ManagerLook("Member_C", 1, 3));
            sim.Club.SetLook(new ManagerLook("Member_C", 1, 3));
            Assert.AreEqual(1, changed);
            sim.Club.SetLook(null);
            Assert.AreEqual(ManagerLook.Default, sim.Club.Look);
            Assert.AreEqual(2, changed);
        }

        [Test]
        public void Look_SurvivesSaveAndLoad_OldSavesGetTheDefault()
        {
            var sim = NewClub();
            sim.Club.SetLook(new ManagerLook("Member_D", 3, 7));
            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out string error), error);
            var copy = NewClub();
            copy.Restore(data);
            Assert.AreEqual(new ManagerLook("Member_D", 3, 7), copy.Club.Look);

            data.club.managerBody = null; data.club.managerOutfit = 0; data.club.managerKit = 0; // a save from before CHAR-009
            var old = NewClub();
            old.Club.SetLook(new ManagerLook("Coach_A", 1, 1));
            old.Restore(data);
            Assert.AreEqual(ManagerLook.Default, old.Club.Look);
        }
    }
}
