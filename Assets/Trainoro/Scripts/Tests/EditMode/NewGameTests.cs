using System.IO;
using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;

namespace Trainoro.Tests
{
    /// <summary>KI-009: New game keeps the old club as save_{slot}_previous.json and clears the slot.</summary>
    public class NewGameTests
    {
        string _dir;

        [SetUp] public void SetUp() => _dir = Path.Combine(Path.GetTempPath(), "trainoro_newgame_" + System.Guid.NewGuid().ToString("N"));
        [TearDown] public void TearDown() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

        [Test]
        public void Archive_KeepsACopy_AndClearsTheSlot()
        {
            var saves = new SaveService(_dir);
            var sim = new ClubSimulation(4321);
            saves.Save("main", sim.CreateSaveData());
            saves.Save("main", sim.CreateSaveData()); // also writes the .bak
            Assert.IsTrue(saves.Exists("main"));

            Assert.IsTrue(saves.Archive("main"));
            Assert.IsFalse(saves.Exists("main"), "slot and its backup are gone: the next start is a new club");
            Assert.IsTrue(File.Exists(saves.ArchivePath("main")));
            Assert.IsTrue(SaveService.TryFromJson(File.ReadAllText(saves.ArchivePath("main")), out var kept, out string error), error);
            Assert.AreEqual(4321, kept.money, "the old club is kept");

            Assert.IsFalse(saves.Archive("main"), "nothing left to archive");
            Assert.IsTrue(File.Exists(saves.ArchivePath("main")), "an empty slot doesn't wipe the kept copy");
        }

        [Test]
        public void Archive_ReplacesAnOlderCopy()
        {
            var saves = new SaveService(_dir);
            saves.Save("main", new ClubSimulation(1).CreateSaveData());
            saves.Archive("main");
            saves.Save("main", new ClubSimulation(2).CreateSaveData());
            saves.Archive("main");
            SaveService.TryFromJson(File.ReadAllText(saves.ArchivePath("main")), out var kept, out _);
            Assert.AreEqual(2, kept.money);
        }
    }
}
