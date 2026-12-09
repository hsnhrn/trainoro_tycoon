using System.Linq;
using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;

namespace Trainoro.Tests
{
    /// <summary>DR-048: rooms on plots on the hall's other free sides (east / south / north) work like the west plot's.</summary>
    public class SidePlotTests
    {
        TestData _data;

        [SetUp] public void SetUp() => _data = new TestData();
        [TearDown] public void TearDown() => _data.Dispose();

        RoomSettings Settings => _data.Hall.rooms;

        /// <summary>The first hall's west plot (as in <see cref="RoomTests"/>).</summary>
        static readonly RoomPlot West = new RoomPlot
        {
            width = 16, depth = 21, hallY0 = 6, hallY1 = 20, doorY0 = 12, doorY1 = 14, streetSide = PlotSide.West, starterDepth = 6,
            hallCellShift = -12,
        };

        /// <summary>A side plot along the whole hall (21 × 13 m; hall grid 42 × 26), its cell 0 at the hall grid's cell 0.</summary>
        static RoomPlot Side(PlotSide side)
        {
            bool alongX = side == PlotSide.South || side == PlotSide.North;
            return new RoomPlot
            {
                side = side, width = alongX ? 21 : 10, depth = alongX ? 6 : 13,
                hallY0 = 0, hallY1 = alongX ? 21 : 13, doorY0 = 0, doorY1 = 1, streetSide = side, hallCellShift = 0,
            };
        }

        FacilityState Hall(params PlotSide[] sides)
        {
            var f = _data.Facility(3, 20, 0);
            f.AttachRooms(RoomLayout.WithStarterRooms(West, Settings));
            f.AttachHallRooms(new RoomLayout(RoomPlot.HallFloor(TestData.GridWidth / 2, TestData.GridDepth / 2), Settings));
            foreach (var s in sides) f.AttachSidePlot(new RoomLayout(Side(s), Settings));
            return f;
        }

        ClubSimulation Sim(FacilityState hall, int money = 100000)
        {
            var sim = new ClubSimulation(money, _data.Find, new ClubSettings(), 5u);
            sim.AddFacility(hall);
            sim.EnsureStarted();
            return sim;
        }

        /// <summary>A 4 × 4 room against the hall's wall on that plot, with its hall door (2 m, 1 m from the room's corner).</summary>
        static (Room room, RoomOpening door) RoomWithHallDoor(FacilityState f, RoomLayout zone, Ledger ledger)
        {
            var p = zone.Plot;
            int x, y; // the room's south-west corner
            switch (p.side)
            {
                case PlotSide.East: x = 0; y = 4; break;
                case PlotSide.South: x = 4; y = p.depth - 4; break;
                default: x = 4; y = 0; break; // north
            }
            foreach (var r in new[] { (x, y, x + 4, y), (x + 4, y, x + 4, y + 4), (x, y + 4, x + 4, y + 4), (x, y, x, y + 4) })
            {
                var plan = f.PlanWalls(zone, r.Item1, r.Item2, r.Item3, r.Item4, false);
                if (plan.Error == WallError.Exists) continue; // the hall's own wall
                Assert.IsTrue(f.TryApplyWalls(plan, zone, ledger, out string why), $"{p.side} {r}: {why}");
            }
            var room = zone.RoomAt(x + 1, y + 1);
            Assert.IsNotNull(room, $"{p.side}: the walls and the hall's wall close a room");
            Assert.AreEqual(zone, f.LayoutOf(room.Id), "its id is in the plot's own range");
            int dx = p.side == PlotSide.East ? 0 : x + 1, dy = p.side == PlotSide.East ? y + 1 : p.side == PlotSide.South ? p.depth : 0;
            bool vertical = p.side == PlotSide.East;
            Assert.IsTrue(f.TryPlaceOpening(zone, OpeningKind.HallDoor, dx, dy, vertical, ledger, out var door, out string why2), $"{p.side}: {why2}");
            return (room, door);
        }

        [TestCase(PlotSide.East)]
        [TestCase(PlotSide.South)]
        [TestCase(PlotSide.North)]
        public void SidePlot_RoomAgainstTheHall_IsReachedThroughItsHallDoor(PlotSide side)
        {
            var f = Hall(side);
            var sim = Sim(f);
            var zone = f.PlotOn(side);
            Assert.IsNotNull(zone);
            Assert.AreEqual(0, zone.Rooms.Count, "a side plot starts empty (the starter rooms stay on the street side)");
            var (room, door) = RoomWithHallDoor(f, zone, sim.Ledger);
            for (int i = 0; i < 60 && !room.IsBuilt; i++) sim.AdvanceDay();
            Assert.IsTrue(room.IsBuilt);
            Assert.IsTrue(zone.LeadsToHall(door), "the door opens onto the hall");
            Assert.IsTrue(zone.Status(room).Reached, string.Join("; ", zone.Status(room).Problems));
            Assert.AreEqual(1, zone.HallDoorCount);
            Assert.IsEmpty(f.RoomProblems(), "the club still has its entrance on the west plot");
        }

        [Test]
        public void SidePlot_HallDoorFront_IsAlongThatHallWall_AndKeptFree()
        {
            var f = Hall(PlotSide.East, PlotSide.South, PlotSide.North);
            Assert.AreEqual(new GridRect(38, 10, 4, 4), f.HallDoorFront(f.PlotOn(PlotSide.East).Plot, 5, 2), "east wall: last 2 m of columns");
            Assert.AreEqual(new GridRect(10, 0, 4, 4), f.HallDoorFront(f.PlotOn(PlotSide.South).Plot, 5, 2), "south wall: first 2 m of rows");
            Assert.AreEqual(new GridRect(10, 22, 4, 4), f.HallDoorFront(f.PlotOn(PlotSide.North).Plot, 5, 2), "north wall: last 2 m of rows");

            var sim = Sim(f);
            Assert.AreEqual(PlacementError.None, f.Layout.Check(_data.Bench, 39, 10, 1), "free before the door");
            RoomWithHallDoor(f, f.PlotOn(PlotSide.East), sim.Ledger);
            Assert.AreEqual(PlacementError.Blocked, f.Layout.Check(_data.Bench, 39, 10, 1), "the hall floor in front of the east door stays free");
        }

        [Test]
        public void SidePlot_ClubProblems_LookAcrossEveryPlot()
        {
            var f = Hall(PlotSide.East);
            var sim = Sim(f);
            // Take the west plot's hall doors out: without any hall door the club warns…
            foreach (var o in f.Rooms.Openings.Where(o => o.Kind == OpeningKind.HallDoor).ToList())
                Assert.IsTrue(f.TryRemoveOpening(o.Id, sim.Ledger, out _));
            Assert.IsTrue(f.RoomProblems().Contains(RoomLayout.NoHallDoorProblem));
            // …and a hall door on the east plot ends that warning.
            RoomWithHallDoor(f, f.PlotOn(PlotSide.East), sim.Ledger);
            Assert.IsFalse(f.RoomProblems().Contains(RoomLayout.NoHallDoorProblem));
        }

        [Test]
        public void SidePlots_SurviveSaveAndLoad_OldSavesGetThemEmpty()
        {
            var f = Hall(PlotSide.East, PlotSide.South);
            var sim = Sim(f);
            var (room, _) = RoomWithHallDoor(f, f.PlotOn(PlotSide.South), sim.Ledger);
            Assert.IsTrue(f.TrySetRoomPlate(room.Id, RoomType.Changing, "South changing", out string why), why);

            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out string error), error);
            var copy = Hall(PlotSide.East, PlotSide.South);
            var copySim = new ClubSimulation(0, _data.Find, new ClubSettings(), 5u);
            copySim.AddFacility(copy);
            var warnings = copySim.Restore(data);
            var south = copy.PlotOn(PlotSide.South);
            Assert.AreEqual(1, south.Rooms.Count, string.Join("; ", warnings));
            Assert.AreEqual("South changing", south.Rooms[0].Name);
            Assert.AreEqual(1, south.HallDoorCount);
            Assert.AreEqual(0, copy.PlotOn(PlotSide.East).Rooms.Count);
            Assert.AreEqual(2, copy.Rooms.Rooms.Count, "the west plot's starter rooms came back as saved");

            // A save from before side plots: no sidePlots field → the side plots are empty, the west plot is restored.
            foreach (var fd in data.facilities) fd.sidePlots = null;
            var old = Hall(PlotSide.South);
            var oldSim = new ClubSimulation(0, _data.Find, new ClubSettings(), 5u);
            oldSim.AddFacility(old);
            oldSim.Restore(data);
            Assert.AreEqual(0, old.PlotOn(PlotSide.South).Rooms.Count);
            Assert.AreEqual(2, old.Rooms.Rooms.Count);
        }

        [Test]
        public void SidePlot_Demolish_UsesItsOwnLayout()
        {
            var f = Hall(PlotSide.North);
            var sim = Sim(f);
            var zone = f.PlotOn(PlotSide.North);
            var (room, _) = RoomWithHallDoor(f, zone, sim.Ledger);
            Assert.IsTrue(f.TryDemolishRoom(room.Id, sim.Ledger, out _, out string why), why);
            Assert.AreEqual(0, zone.Rooms.Count);
            Assert.AreEqual(2, f.Rooms.Rooms.Count, "the west plot is untouched");
        }
    }
}
