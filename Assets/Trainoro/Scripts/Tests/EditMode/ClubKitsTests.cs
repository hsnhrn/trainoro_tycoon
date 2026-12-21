using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;

namespace Trainoro.Tests
{
    /// <summary>CHAR-010: club kits (defaults = the old colours, clamping, change events, save, older saves).</summary>
    public class ClubKitsTests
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

        static (float r, float g, float b) Rgb(int i) { var c = KitPalette.Colours[i]; return (c.r, c.g, c.b); }

        [Test]
        public void Defaults_AreTheColoursUsedBefore()
        {
            var kits = new ClubKits();
            Assert.AreEqual((0.2f, 0.45f, 0.95f), Rgb(kits[KitRole.Squad].Main), "squad blue");
            Assert.AreEqual((0.78f, 0.12f, 0.16f), Rgb(kits[KitRole.Coach].Main), "coach red");
            Assert.AreEqual((1f, 0.55f, 0.05f), Rgb(kits[KitRole.Maintenance].Main), "maintenance orange");
            Assert.AreEqual((20 / 255f, 150 / 255f, 160 / 255f), Rgb(kits[KitRole.Reception].Main), "CHAR-008 reception teal");
            Assert.AreEqual((1f, 1f, 1f), Rgb(kits[KitRole.Squad].Second), "white trims");
            Assert.AreEqual(1, kits[KitRole.Squad].Design);
            Assert.AreEqual(0, kits[KitRole.Squad].Pattern);
            Assert.AreEqual(KitRole.Cafe, ClubKits.RoleOf(StaffJob.Cafe));
            Assert.AreEqual(KitRole.Physio, ClubKits.RoleOf(StaffJob.Physio));
        }

        [Test]
        public void KitDesign_ClampsOutOfRangeValues()
        {
            var k = new KitDesign(99, -1, 7, 42);
            Assert.AreEqual(0, k.Main);
            Assert.AreEqual(0, k.Second);
            Assert.AreEqual(KitDesign.Designs, k.Design);
            Assert.AreEqual(0, k.Pattern);
            Assert.AreEqual(1, new KitDesign(0, 0, 0).Design);
            Assert.AreEqual(new KitDesign(9, 7, 2, 3), new KitDesign(0, 7).WithMain(9).WithDesign(2).WithPattern(3));
        }

        [Test]
        public void Set_RaisesChangedOnlyOnAChange_ResetAllRestoresDefaults()
        {
            var kits = new ClubKits();
            int changed = 0;
            kits.Changed += () => changed++;
            kits.Set(KitRole.Squad, new KitDesign(9, 10, 3));
            kits.Set(KitRole.Squad, new KitDesign(9, 10, 3));
            Assert.AreEqual(1, changed);
            kits.ResetAll();
            Assert.AreEqual(2, changed);
            Assert.AreEqual(ClubKits.DefaultFor(KitRole.Squad), kits[KitRole.Squad]);
        }

        [Test]
        public void Kits_SurviveSaveAndLoad_OldSavesGetTheDefaults()
        {
            var sim = NewClub();
            sim.Club.Kits.Set(KitRole.Squad, new KitDesign(8, 10, 2, 1));
            sim.Club.Kits.Set(KitRole.Cleaner, new KitDesign(11, 8));
            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out string error), error);
            var copy = NewClub();
            copy.Restore(data);
            Assert.AreEqual(new KitDesign(8, 10, 2, 1), copy.Club.Kits[KitRole.Squad]);
            Assert.AreEqual(new KitDesign(11, 8), copy.Club.Kits[KitRole.Cleaner]);
            Assert.AreEqual(ClubKits.DefaultFor(KitRole.Coach), copy.Club.Kits[KitRole.Coach]);

            data.club.kits = null; // a save from before club kits
            var old = NewClub();
            old.Club.Kits.Set(KitRole.Coach, new KitDesign(4, 4));
            old.Restore(data);
            for (int i = 0; i < ClubKits.Roles; i++)
                Assert.AreEqual(ClubKits.DefaultFor((KitRole)i), old.Club.Kits[(KitRole)i]);
        }
    }
}
