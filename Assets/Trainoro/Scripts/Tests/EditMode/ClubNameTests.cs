using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;

namespace Trainoro.Tests
{
    /// <summary>SITE-001 club sign: the club's own name (cleaning rules, rename, save, older saves).</summary>
    public class ClubNameTests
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
        public void Clean_TrimsCollapsesStripsTagsAndLimits()
        {
            Assert.AreEqual("Riverside TTC", ClubNames.Clean("  Riverside   TTC  "));
            Assert.AreEqual("bRed/b", ClubNames.Clean("<b>Red</b>"), "angle brackets are removed, so no rich-text tag survives");
            string tagged = ClubNames.Clean("<color=red>X</color>");
            Assert.IsFalse(tagged.Contains("<") || tagged.Contains(">"));
            Assert.AreEqual("A B", ClubNames.Clean("A\nB"), "line breaks become spaces");
            Assert.IsNull(ClubNames.Clean(""));
            Assert.IsNull(ClubNames.Clean("   "));
            Assert.IsNull(ClubNames.Clean("X"), "one character is too short");
            string longName = ClubNames.Clean(new string('a', 40));
            Assert.AreEqual(ClubNames.MaxLength, longName.Length);
            Assert.AreEqual("Ümlaut Club Ñ", ClubNames.Clean("Ümlaut Club Ñ"), "letters beyond ASCII are kept");
        }

        [Test]
        public void NewClub_HasTheDefaultName_RenameRaisesChanged()
        {
            var sim = NewClub();
            Assert.AreEqual(ClubNames.Default, sim.Club.Name);
            int changed = 0;
            sim.Club.Changed += () => changed++;
            Assert.IsTrue(sim.Club.Rename("  Harbour  Spin "));
            Assert.AreEqual("Harbour Spin", sim.Club.Name);
            Assert.AreEqual(1, changed);
            Assert.IsTrue(sim.Club.Rename("Harbour Spin"), "the same name is accepted without a change event");
            Assert.AreEqual(1, changed);
            Assert.IsFalse(sim.Club.Rename(" "), "an empty name is refused");
            Assert.AreEqual("Harbour Spin", sim.Club.Name);
            Assert.AreEqual(1, changed);
        }

        [Test]
        public void Name_SurvivesSaveAndLoad_OldSavesGetTheDefault()
        {
            var sim = NewClub();
            sim.Club.Rename("Harbour Spin");
            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out string error), error);
            var copy = NewClub();
            copy.Restore(data);
            Assert.AreEqual("Harbour Spin", copy.Club.Name);

            data.club.name = null; // a save from before the club sign
            var old = NewClub();
            old.Club.Rename("Something Else");
            old.Restore(data);
            Assert.AreEqual(ClubNames.Default, old.Club.Name);
        }
    }
}
