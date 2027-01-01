using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;

namespace Trainoro.Tests
{
    /// <summary>ROOM-001…004: rooms on a hall's plot and floor: walls, rooms they close, hall doors, doors and windows,
    /// furniture, name plates, money, save.</summary>
    public class RoomTests
    {
        TestData _data;

        /// <summary>Like the first hall: 16 × 21 m west of the hall (hall wall on y 6…20, the starter hall door on y 12–13),
        /// street to the west. Hall grid row = 2 × plot y − 12.</summary>
        static readonly RoomPlot Plot = new RoomPlot
        {
            width = 16, depth = 21, hallY0 = 6, hallY1 = 20, doorY0 = 12, doorY1 = 14, streetSide = PlotSide.West, starterDepth = 6,
            hallCellShift = -12,
        };

        [SetUp] public void SetUp() => _data = new TestData();
        [TearDown] public void TearDown() => _data.Dispose();

        RoomSettings Settings => _data.Hall.rooms;

        FacilityState Hall(int level = 3, int members = 20, int tables = 3)
        {
            var f = _data.Facility(level, members, tables);
            f.AttachRooms(RoomLayout.WithStarterRooms(Plot, Settings));
            return f;
        }

        ClubSimulation Sim(FacilityState hall, int money = 100000)
        {
            var sim = new ClubSimulation(money, _data.Find, new ClubSettings(), 5u);
            sim.AddFacility(hall);
            sim.EnsureStarted();
            return sim;
        }

        static Room Of(FacilityState f, RoomType purpose) => f.Rooms.Rooms.First(r => r.Purpose == purpose);

        static void Finish(ClubSimulation sim, Room room)
        {
            for (int i = 0; i < 60 && !room.IsBuilt; i++) sim.AdvanceDay();
        }

        /// <summary>Builds straight wall runs (grid point to grid point); runs that are all wall already are skipped.</summary>
        static void Walls(FacilityState f, Ledger ledger, bool inHall, params (int x0, int y0, int x1, int y1)[] runs)
        {
            foreach (var r in runs)
            {
                var plan = f.PlanWalls(r.x0, r.y0, r.x1, r.y1, false, inHall);
                if (plan.Error == WallError.Exists) continue;
                Assert.IsTrue(f.TryApplyWalls(plan, inHall, ledger, out string why), $"{r}: {why}");
            }
        }

        /// <summary>A rectangular room from four wall runs (shared or fixed walls are reused).</summary>
        static Room Box(FacilityState f, Ledger ledger, int x, int y, int w, int h, bool inHall = false)
        {
            Walls(f, ledger, inHall, (x, y, x + w, y), (x + w, y, x + w, y + h), (x, y + h, x + w, y + h), (x, y, x, y + h));
            var room = (inHall ? f.HallRooms : f.Rooms).RoomAt(x, y);
            Assert.IsNotNull(room, $"walls round {x},{y} {w}×{h} close a room");
            Assert.AreEqual(new GridRect(x, y, w, h), room.Rect);
            return room;
        }

        /// <summary>The first spot (furniture cells, any rotation) where an item fits in a room.</summary>
        static (int x, int y, int rot) FreeSpot(RoomLayout rooms, Room room, EquipmentDefinition def)
        {
            for (int rot = 0; rot < 4; rot++)
                for (int y = 0; y < room.Rect.h * 2; y++)
                    for (int x = 0; x < room.Rect.w * 2; x++)
                        if (rooms.CheckItem(room, def, x, y, rot, keepDoorsClear: true) == PlacementError.None) return (x, y, rot);
            Assert.Fail($"no room for {def.id} in {room.Rect.w}×{room.Rect.h} m: " + string.Join(", ",
                room.Furniture.Items.Select(i => $"{i.Definition.id} {i.Rect.x},{i.Rect.y} {i.Rect.w}×{i.Rect.h} r{i.Rotation}"))
                + " | rot 0 by row: " + string.Join("/", Enumerable.Range(0, room.Rect.h * 2).Select(y => string.Concat(Enumerable.Range(0, room.Rect.w * 2)
                    .Select(x => (int)rooms.CheckItem(room, def, x, y, 0, keepDoorsClear: true))))));
            return default;
        }

        [Test]
        public void StarterRooms_AreFurnished_WithDoors_AndWork()
        {
            var rooms = RoomLayout.WithStarterRooms(Plot, Settings);
            Assert.AreEqual(2, rooms.Rooms.Count);
            var reception = rooms.Rooms[0];
            var changing = rooms.Rooms[1];
            Assert.AreEqual(new GridRect(10, 6, 6, 8), reception.Rect, "reception: x −17…−11, z −7…1 in the first hall");
            Assert.AreEqual(new GridRect(10, 14, 6, 6), changing.Rect, "changing room: z 1…7");
            Assert.AreEqual(RoomType.Room, reception.Type, "a room shell…");
            Assert.AreEqual(RoomType.Reception, reception.Purpose, "…with a name plate");
            Assert.AreEqual(RoomType.Changing, changing.Purpose);
            Assert.IsTrue(rooms.Rooms.All(r => r.IsBuilt));
            Assert.AreEqual(8 + 6 + 6 + 6 + 6, rooms.WallCount, "ROOM-004: walls round both rooms (the shared one once, the hall's wall is fixed)");
            Assert.IsTrue(rooms.Walls.All(w => w.IsBuilt));

            // Doors: a hall door into the reception, a door between the rooms, a street door on the reception's street side.
            var hallDoor = rooms.Openings.Single(o => o.Kind == OpeningKind.HallDoor);
            Assert.AreEqual((16, 12, true, 2), (hallDoor.X, hallDoor.Y, hallDoor.Vertical, hallDoor.Length), "where the fixed hall door was");
            CollectionAssert.AreEqual(new[] { reception }, rooms.HallDoorRooms());
            Assert.AreEqual(1, rooms.Openings.Count(o => o.Kind == OpeningKind.Door));
            var street = rooms.Openings.Single(o => o.Kind == OpeningKind.StreetDoor);
            Assert.IsTrue(street.Vertical);
            Assert.AreEqual(10, street.X, "west wall of the reception");
            Assert.IsTrue(rooms.Doors().Any(d => d.otherId == -2 && d.roomId == reception.Id && d.side == PlotSide.East), "the hall door");

            // Furniture: a desk and waiting chairs, lockers and benches; everything works.
            Assert.IsTrue(reception.Has(RoomRole.ReceptionDesk));
            Assert.AreEqual(9, reception.Units(RoomRole.WaitingChairs), "48 m²: 3 sets of 3 chairs");
            Assert.GreaterOrEqual(changing.Units(RoomRole.Locker), 10);
            Assert.IsTrue(changing.Has(RoomRole.Bench));
            Assert.IsTrue(rooms.Status(reception).Works, string.Join("; ", rooms.Status(reception).Problems));
            Assert.IsTrue(rooms.Status(changing).Works, string.Join("; ", rooms.Status(changing).Problems));
            Assert.AreEqual(reception, rooms.Entrance);
            Assert.AreEqual(changing.Units(RoomRole.Locker), rooms.Capacity(RoomType.Changing));
            Assert.AreEqual(9, rooms.Capacity(RoomType.Reception));
            Assert.AreEqual(0, rooms.Upkeep, "the hall's upkeep already pays for the starter rooms");
            Assert.IsEmpty(rooms.ClubProblems());

            // Nothing stands in front of a door.
            foreach (var room in rooms.Rooms)
                foreach (var zone in rooms.ClearZones(room))
                    Assert.IsFalse(room.Furniture.Items.Any(i => i.Definition.roomRole != RoomRole.DoorMat && i.Rect.Overlaps(zone)), $"{rooms.Title(room)}: a door is blocked");
        }

        [Test]
        public void WallRules_OnTheGrid_InsideThePlot()
        {
            var rooms = RoomLayout.WithStarterRooms(Plot, Settings);
            CollectionAssert.AreEqual(new[] { (0, 0, false), (1, 0, false), (2, 0, false) }, RoomLayout.Run(0, 0, 3, 1), "snapped to the longer axis");
            CollectionAssert.AreEqual(new[] { (4, 2, true), (4, 3, true) }, RoomLayout.Run(4, 4, 5, 2));
            Assert.AreEqual(WallError.Empty, rooms.PlanWalls(3, 3, 3, 3, false).Error);
            Assert.AreEqual(WallError.OutOfPlot, rooms.PlanWalls(-1, 0, -1, 4, false).Error);
            Assert.AreEqual(WallError.OutOfPlot, rooms.PlanWalls(0, 20, 0, 23, false).Error);
            Assert.AreEqual(WallError.Exists, rooms.PlanWalls(10, 6, 10, 14, false).Error, "the reception's west wall");
            Assert.AreEqual(WallError.Exists, rooms.PlanWalls(16, 6, 16, 10, false).Error, "the hall's wall");
            Assert.AreEqual(WallError.NoWall, rooms.PlanWalls(5, 5, 5, 8, true).Error);
            Assert.AreEqual(WallError.NoWall, rooms.PlanWalls(16, 6, 16, 10, true).Error, "the hall's wall can't be taken down");
            var partly = rooms.PlanWalls(10, 2, 10, 8, false);
            Assert.IsTrue(partly.Ok);
            Assert.AreEqual(4, partly.Segments.Count, "only the new metres (y 2…5) are built and paid");
            Assert.AreEqual(4 * Settings.wallPricePerM, partly.Cost);
            Assert.AreEqual(0, partly.RoomsAdded, "an open wall closes nothing");
        }

        [Test]
        public void Walls_CloseAnLShapedRoom_PaidPerMetreAndFloor_ThenItWorks()
        {
            var f = Hall();
            var sim = Sim(f);
            int money = sim.Ledger.Money;
            // An L west of the changing room, using its west wall (x = 10, y 14…20):
            // x 6…10 × y 14…20 plus x 2…6 × y 14…17 = 24 + 12 = 36 m².
            Walls(f, sim.Ledger, false, (2, 14, 10, 14), (6, 20, 10, 20), (6, 17, 6, 20), (2, 17, 6, 17));
            Assert.AreEqual(2, f.Rooms.Rooms.Count, "still open on the west");
            Assert.AreEqual(money - 19 * Settings.wallPricePerM, sim.Ledger.Money, "walls only, no floor yet");

            var plan = f.PlanWalls(2, 14, 2, 17, false);
            Assert.IsTrue(plan.Ok, RoomLayout.Describe(plan.Error));
            Assert.AreEqual(1, plan.RoomsAdded);
            Assert.AreEqual(36, plan.CellsGained);
            Assert.AreEqual(3 * Settings.wallPricePerM + 36 * Settings.floorPricePerM2, plan.Cost);
            Assert.AreEqual(1, plan.Days, "3 m of wall: a day");
            money = sim.Ledger.Money;
            Assert.IsTrue(f.TryApplyWalls(plan, false, sim.Ledger, out string why), why);
            Assert.AreEqual(money - plan.Cost, sim.Ledger.Money);

            var room = f.Rooms.RoomAt(3, 15);
            Assert.IsNotNull(room);
            Assert.AreEqual(new GridRect(2, 14, 8, 6), room.Rect, "bounding box");
            Assert.AreEqual(36, room.Area);
            Assert.IsFalse(room.IsRectangle);
            Assert.IsTrue(room.Contains(7, 19));
            Assert.IsFalse(room.Contains(3, 18), "outside the L");
            Assert.IsNull(f.Rooms.RoomAt(3, 18));
            Assert.AreEqual(RoomType.Room, room.Purpose, "no name plate yet");
            Assert.IsFalse(room.IsBuilt);
            Finish(sim, room);
            Assert.IsTrue(room.IsBuilt);

            var status = f.Rooms.Status(room);
            Assert.IsFalse(status.Works);
            Assert.IsTrue(status.Problems.Any(p => p.StartsWith("No way in")));
            Assert.IsTrue(status.Problems.Any(p => p.StartsWith("No name plate")));

            // A door into the changing room (the wall line x = 10).
            money = sim.Ledger.Money;
            Assert.IsTrue(f.TryPlaceOpening(OpeningKind.Door, 10, 16, true, sim.Ledger, out var door, out why), why);
            Assert.AreEqual(money - Settings.doorPrice, sim.Ledger.Money);
            Assert.IsTrue(f.Rooms.Status(room).Reached);

            int lockersBefore = f.Rooms.Capacity(RoomType.Changing);
            Assert.IsTrue(f.TrySetRoomPlate(room.Id, RoomType.Changing, "  Ladies   changing ", out why), why);
            Assert.AreEqual("Ladies changing", f.Rooms.Title(room));
            Assert.IsTrue(f.Rooms.Status(room).Problems.Contains("Needs lockers"));

            // Furniture only inside the L: not in the cut-out corner.
            Assert.AreNotEqual(PlacementError.None, f.Rooms.CheckItem(room, _data.Locker, 1, 9, 0), "x 2.5 m, y 18.5 m: outside the shape");
            var spot = FreeSpot(f.Rooms, room, _data.Locker);
            Assert.IsTrue(f.TryPlaceRoomItem(room.Id, _data.Locker, spot.x, spot.y, spot.rot, sim.Ledger, out _, out why), why);
            Assert.IsTrue(f.Rooms.Status(room).Works, string.Join("; ", f.Rooms.Status(room).Problems));
            Assert.AreEqual(lockersBefore + 2, f.Rooms.Capacity(RoomType.Changing));

            // Without its door it stops counting.
            Assert.IsTrue(f.TryRemoveOpening(door.Id, sim.Ledger, out int refund));
            Assert.AreEqual(Settings.doorPrice / 2, refund);
            Assert.IsFalse(f.Rooms.Status(room).Works);
            Assert.AreEqual(lockersBefore, f.Rooms.Capacity(RoomType.Changing));

            // A second reception is refused.
            Assert.IsFalse(f.CanSetRoomPlate(room.Id, RoomType.Reception, null, out why));
            StringAssert.Contains("already", why);
        }

        [Test]
        public void AWall_SplitsARoom_TheBiggerPartKeepsIt_RemovingItMergesThemBack()
        {
            var f = Hall();
            var sim = Sim(f);
            var changing = Of(f, RoomType.Changing); // x 10…16 × y 14…20
            int id = changing.Id, items = changing.Furniture.Items.Count, openings = f.Rooms.Openings.Count;

            var split = f.PlanWalls(12, 14, 12, 20, false);
            Assert.IsTrue(split.Ok, RoomLayout.Describe(split.Error));
            Assert.AreEqual(1, split.RoomsAdded);
            Assert.AreEqual(0, split.RoomsGone);
            Assert.AreEqual(0, split.CellsGained, "no new floor");
            Assert.AreEqual(6 * Settings.wallPricePerM, split.Cost);
            Assert.AreEqual(split.LostItems.Sum(i => i.Definition.SellValueFor(i.ColorIndex)), split.ItemRefund);
            int money = sim.Ledger.Money;
            Assert.IsTrue(f.TryApplyWalls(split, false, sim.Ledger, out string why), why);
            Assert.AreEqual(money - split.Net, sim.Ledger.Money);
            Assert.AreEqual(openings - split.LostOpenings.Count, f.Rooms.Openings.Count);

            var east = f.Rooms.RoomAt(14, 16);
            var west = f.Rooms.RoomAt(10, 16);
            Assert.AreEqual(id, east.Id, "24 m² beats 12 m²");
            Assert.AreEqual(RoomType.Changing, east.Purpose);
            Assert.AreEqual(new GridRect(12, 14, 4, 6), east.Rect);
            Assert.AreNotEqual(id, west.Id);
            Assert.AreEqual(RoomType.Room, west.Purpose, "the new part has no name plate");
            Assert.AreEqual(new GridRect(10, 14, 2, 6), west.Rect);
            Assert.AreEqual(items, east.Furniture.Items.Count + west.Furniture.Items.Count + split.LostItems.Count,
                            "furniture moves with the part it stands in, or is sold");

            // Take the wall down again: one room, its id.
            var merge = f.PlanWalls(12, 14, 12, 20, true);
            Assert.IsTrue(merge.Ok);
            Assert.AreEqual(1, merge.RoomsGone);
            Assert.AreEqual(6 * (int)System.Math.Floor(Settings.wallPricePerM * Settings.refund), merge.WallRefund);
            Assert.IsTrue(f.TryApplyWalls(merge, false, sim.Ledger, out why), why);
            Assert.AreEqual(2, f.Rooms.Rooms.Count);
            Assert.AreEqual(id, f.Rooms.RoomAt(10, 16).Id);
            Assert.AreEqual(new GridRect(10, 14, 6, 6), f.Rooms.Find(id).Rect);
        }

        [Test]
        public void RemovingAWall_OpensTheRoom_ItsFurnitureAndDoorsAreSold()
        {
            var f = Hall();
            var sim = Sim(f);
            var changing = Of(f, RoomType.Changing);
            int items = changing.Furniture.Items.Count;
            Assert.Greater(items, 0);
            int doors = f.Rooms.Openings.Count(o => o.Kind == OpeningKind.Door);

            var plan = f.PlanWalls(10, 20, 16, 20, true); // its north wall: it opens onto the plot
            Assert.IsTrue(plan.Ok, RoomLayout.Describe(plan.Error));
            Assert.AreEqual(1, plan.RoomsGone);
            Assert.AreEqual(36, plan.CellsLost);
            Assert.AreEqual(items, plan.LostItems.Count);
            Assert.AreEqual(changing.Furniture.Items.Sum(i => i.Definition.SellValueFor(i.ColorIndex)), plan.ItemRefund);
            Assert.AreEqual((int)System.Math.Floor(36 * Settings.floorPricePerM2 * Settings.refund), plan.FloorRefund);
            Assert.AreEqual(0, plan.LostOpenings.Count, "the door from the reception now leads outside: it stays");
            Assert.Less(plan.Net, 0, "money back");

            int money = sim.Ledger.Money;
            Assert.IsTrue(f.TryApplyWalls(plan, false, sim.Ledger, out string why), why);
            Assert.AreEqual(money + plan.Refund, sim.Ledger.Money);
            Assert.AreEqual(1, f.Rooms.Rooms.Count);
            Assert.IsNull(f.Rooms.RoomAt(12, 16));
            Assert.AreEqual(doors, f.Rooms.Openings.Count(o => o.Kind == OpeningKind.Door));
            Assert.AreEqual(32 - 6, f.Rooms.WallCount, "the other walls stay");

            // A stale plan is refused once the layout changed.
            var stale = f.PlanWalls(0, 0, 0, 3, false);
            Assert.IsTrue(f.TryWalls(4, 0, 4, 3, false, sim.Ledger, out _, out why), why);
            Assert.IsFalse(f.TryApplyWalls(stale, false, sim.Ledger, out why));
        }

        [Test]
        public void Openings_GoOnTheRightWalls()
        {
            var f = Hall();
            var sim = Sim(f);
            var rooms = f.Rooms;
            // ROOM-004: any door or window on any wall with a room behind it.
            Assert.AreEqual(OpeningError.None, rooms.CheckOpening(OpeningKind.Door, 10, 7, true, out _, out _), "a door to the outside");
            Assert.AreEqual(OpeningError.None, rooms.CheckOpening(OpeningKind.Window, 13, 14, false, out _, out _), "a window between two rooms");
            Assert.AreEqual(OpeningError.None, rooms.CheckOpening(OpeningKind.StreetDoor, 13, 14, false, out _, out _), "a wide door between two rooms");
            Assert.AreEqual(OpeningError.HallWall, rooms.CheckOpening(OpeningKind.Window, 16, 8, true, out _, out _), "no windows in the hall's own wall");
            Assert.AreEqual(OpeningError.NotAWall, rooms.CheckOpening(OpeningKind.Window, 12, 9, true, out _, out _), "in the middle of a room");
            var street = rooms.Openings.Single(o => o.Kind == OpeningKind.StreetDoor);
            Assert.AreEqual(OpeningError.Taken, rooms.CheckOpening(OpeningKind.Window, 10, street.Y, true, out _, out _), "the street door is there");

            int money = sim.Ledger.Money;
            Assert.IsTrue(f.TryPlaceOpening(OpeningKind.Window, 11, 6, false, sim.Ledger, out _, out string why), why); // reception's south wall
            Assert.AreEqual(money - Settings.windowPrice, sim.Ledger.Money);
            Assert.AreEqual(1, rooms.Windows().Count);
            Assert.AreEqual(PlotSide.South, rooms.Windows()[0].side);
            Assert.AreEqual(6, rooms.Windows()[0].line);

            // ROOM-004: openings need a wall: none in thin air, none in a free-standing wall.
            Assert.AreEqual(OpeningError.NotAWall, rooms.CheckOpening(OpeningKind.Window, 3, 2, true, out _, out _));
            Walls(f, sim.Ledger, false, (3, 1, 3, 5));
            Assert.AreEqual(OpeningError.NotAWall, rooms.CheckOpening(OpeningKind.Window, 3, 2, true, out _, out _), "no room on either side");
        }

        [Test]
        public void Furniture_StaysInsideTheRoom_MayBlockADoor_SellsForHalf()
        {
            var f = Hall();
            var sim = Sim(f);
            var reception = Of(f, RoomType.Reception);
            var street = f.Rooms.Openings.Single(o => o.Kind == OpeningKind.StreetDoor);
            int doorCell = (street.Y - reception.Rect.y) * 2 + 1; // just inside the street door
            // DR-043: furniture may go in front of a door; the door is then blocked (the player's choice).
            Assert.IsTrue(f.CanPlaceRoomItem(reception.Id, _data.Plant, 0, doorCell, 0, sim.Ledger, out string why), why);
            Assert.IsTrue(f.Rooms.CoversDoor(reception, _data.Plant, 0, doorCell, 0));
            Assert.AreEqual(PlacementError.Blocked, f.Rooms.CheckItem(reception, _data.Plant, 0, doorCell, 0, keepDoorsClear: true), "the game's own furnishing keeps doors clear");
            Assert.IsTrue(f.TryPlaceRoomItem(reception.Id, _data.Plant, 0, doorCell, 0, sim.Ledger, out var inTheWay, out why), why);
            Assert.IsTrue(f.Rooms.IsBlocked(street), "the street door is blocked now");
            Assert.IsTrue(f.TrySellRoomItem(reception.Id, inTheWay.Id, sim.Ledger, out _));
            Assert.IsFalse(f.Rooms.IsBlocked(street), "free again once it's sold");
            Assert.IsFalse(f.CanPlaceRoomItem(reception.Id, _data.Plant, 12, 3, 0, sim.Ledger, out why));
            Assert.AreEqual(RoomLayout.DescribeItem(PlacementError.OutOfBounds), why);
            Assert.IsFalse(f.CanPlaceRoomItem(reception.Id, _data.Robot, 4, 4, 0, sim.Ledger, out _), "BUILD-010: anything but a court add-on goes in rooms");

            var free = Enumerable.Range(0, 12).SelectMany(x => Enumerable.Range(0, 16).Select(y => (x, y)))
                .First(c => f.Rooms.CheckItem(reception, _data.Plant, c.x, c.y, 0, keepDoorsClear: true) == PlacementError.None);
            int money = sim.Ledger.Money;
            Assert.IsTrue(f.TryPlaceRoomItem(reception.Id, _data.Plant, free.x, free.y, 0, sim.Ledger, out var plant, out why), why);
            Assert.AreEqual(money - _data.Plant.price, sim.Ledger.Money);
            Assert.IsTrue(f.TrySellRoomItem(reception.Id, plant.Id, sim.Ledger, out int refund));
            Assert.AreEqual(_data.Plant.SellValue, refund);
            Assert.AreEqual(money - _data.Plant.price + refund, sim.Ledger.Money);
        }

        [Test]
        public void ATypedPurpose_IsRecognised()
        {
            Assert.AreEqual(RoomType.Gym, Settings.PurposeNamed("Gym")?.type);
            Assert.AreEqual(RoomType.Gym, Settings.PurposeNamed("  gym ")?.type);
            Assert.AreEqual(RoomType.Cafe, Settings.PurposeNamed("cafe")?.type, "without the accent");
            Assert.AreEqual(RoomType.Cafe, Settings.PurposeNamed("Café")?.type);
            Assert.AreEqual(RoomType.Physio, Settings.PurposeNamed("Physio")?.type);
            Assert.AreEqual(RoomType.Showers, Settings.PurposeNamed("Showers")?.type);
            Assert.AreEqual(RoomType.Showers, Settings.PurposeNamed("shower room")?.type);
            Assert.AreEqual(RoomType.Changing, Settings.PurposeNamed("Changing room")?.type);
            Assert.IsNull(Settings.PurposeNamed("Ladies changing"), "an own name stays a name");
            Assert.IsNull(Settings.PurposeNamed("Room"), "no purpose");
            Assert.IsNull(Settings.PurposeNamed(""));
        }

        [Test]
        public void ADoor_BlockedByFurniture_DoesntCount()
        {
            var f = Hall();
            var sim = Sim(f);
            var changing = Of(f, RoomType.Changing); // x 10…16 × y 14…20, reached from the reception through the door at y = 14
            var inner = f.Rooms.Openings.Single(o => o.Kind == OpeningKind.Door);
            Assert.IsTrue(f.TryRemoveOpening(inner.Id, sim.Ledger, out _));
            Assert.IsFalse(f.Rooms.Status(changing).Reached);
            // A spot on the shared wall where a door is free on both sides…
            int lx = -1;
            string why;
            for (int x = 10; x < 16 && lx < 0; x++)
            {
                if (!f.TryPlaceOpening(OpeningKind.Door, x, 14, false, sim.Ledger, out var probe, out _)) continue;
                bool free = !f.Rooms.IsBlocked(probe);
                f.TryRemoveOpening(probe.Id, sim.Ledger, out _);
                if (free && f.Rooms.CheckItem(changing, _data.Plant, (x - 10) * 2, 0, 0, keepDoorsClear: true) == PlacementError.None) lx = (x - 10) * 2;
            }
            Assert.GreaterOrEqual(lx, 0, "a free spot along the shared wall");
            // …then a plant just inside it, and the door right there: allowed, but blocked.
            Assert.IsTrue(f.TryPlaceRoomItem(changing.Id, _data.Plant, lx, 0, 0, sim.Ledger, out var plant, out why), why);
            Assert.IsTrue(f.TryPlaceOpening(OpeningKind.Door, 10 + lx / 2, 14, false, sim.Ledger, out var door, out why), why);
            Assert.IsTrue(f.Rooms.IsBlocked(door));
            var status = f.Rooms.Status(changing);
            Assert.IsFalse(status.Works);
            Assert.IsTrue(status.Problems.Any(p => p.Contains("blocked")), string.Join("; ", status.Problems));
            Assert.IsTrue(f.TrySellRoomItem(changing.Id, plant.Id, sim.Ledger, out _));
            Assert.IsTrue(f.Rooms.Status(changing).Works, string.Join("; ", f.Rooms.Status(changing).Problems));
        }

        [Test]
        public void Reception_NeedsItsStreetDoor_ElseFewVisitors()
        {
            var f = Hall();
            var sim = Sim(f);
            Assert.AreEqual(1f, f.ReceptionFactor);
            Assert.AreEqual((int)(9 * Settings.visitorsPerWaitingPlace), f.ReceptionVisitorCap, "9 waiting seats");
            var street = f.Rooms.Openings.Single(o => o.Kind == OpeningKind.StreetDoor);
            Assert.IsTrue(f.TryRemoveOpening(street.Id, sim.Ledger, out _));
            Assert.IsNull(f.Rooms.Entrance);
            Assert.IsTrue(f.Rooms.Status(Of(f, RoomType.Reception)).Problems.Any(p => p.Contains("street")));

            Assert.AreEqual(Settings.noReceptionVisitorFactor, f.ReceptionFactor);
            Assert.IsNotEmpty(f.Rooms.ClubProblems());

            // Any door to the outside will do as the club's way in, as long as nothing stands inside it.
            RoomOpening side = null;
            for (int y = 6; y < 13 && side == null; y++)
            {
                if (!f.TryPlaceOpening(OpeningKind.Door, 10, y, true, sim.Ledger, out var d, out _)) continue;
                if (f.Rooms.IsBlocked(d)) { f.TryRemoveOpening(d.Id, sim.Ledger, out _); continue; }
                side = d;
            }
            Assert.IsNotNull(side, "a free spot on the reception's west wall");
            Assert.AreEqual(Of(f, RoomType.Reception), f.Rooms.Entrance);
            Assert.AreEqual(1f, f.ReceptionFactor);
        }

        [Test]
        public void ChangingRoom_LockersFromFurniture_DriveMemberHappiness()
        {
            var b = new HappinessBreakdown { memberTarget = 80f };
            Happiness.ApplyRooms(ref b, 40, true, 18, Settings);
            Assert.AreEqual(10, b.lockersNeeded, "40 members × 25 % at the busiest time");
            Assert.AreEqual(0f, b.changingPenalty, 1e-4);
            b.memberTarget = 80f;
            Happiness.ApplyRooms(ref b, 144, true, 18, Settings);
            Assert.AreEqual(36, b.lockersNeeded);
            Assert.AreEqual(Settings.changingPenalty * 0.5f, b.changingPenalty, 1e-3, "half the lockers needed: half the penalty");

            Settings.changingPenalty = 30f; // clearly the biggest problem below (an unenclosed test court costs 20)
            var f = Hall();
            var sim = Sim(f);
            float with = f.EvaluateHappiness().memberTarget;
            Assert.AreEqual(0f, f.EvaluateHappiness().changingPenalty, 1e-4, "20 members, enough lockers");
            Assert.IsTrue(f.TryDemolishRoom(Of(f, RoomType.Changing).Id, sim.Ledger, out int refund, out string why), why);
            Assert.Greater(refund, 0);
            var after = f.EvaluateHappiness();
            Assert.AreEqual(Settings.changingPenalty, after.changingPenalty, 1e-4);
            Assert.AreEqual(with - Settings.changingPenalty, after.memberTarget, 1e-3);
            var problem = f.DiagnoseMembers();
            Assert.AreEqual(HappinessCause.Changing, problem.cause);
            StringAssert.Contains("No changing room", problem.advice);
        }

        [Test]
        public void Halls_WithoutAPlot_AreUnaffected()
        {
            var f = _data.Facility(3, 20, 3);
            Assert.IsNull(f.Rooms);
            var b = f.EvaluateHappiness();
            Assert.IsFalse(b.hasRooms);
            Assert.AreEqual(0f, b.changingPenalty);
            Assert.AreEqual(int.MaxValue, f.ReceptionVisitorCap);
            Assert.AreEqual(f.UpkeepPerDay, f.TotalUpkeepPerDay);
        }

        [Test]
        public void HallDoors_GoInTheHallWall_FromARoom_AndKeepTheHallFloorFree()
        {
            var f = Hall();
            var sim = Sim(f);
            var rooms = f.Rooms;
            var changing = Of(f, RoomType.Changing);
            Assert.AreEqual(OpeningError.None, rooms.CheckOpening(OpeningKind.HallDoor, 10, 16, true, out _, out _), "a wide door in an inner wall");
            Assert.AreEqual(OpeningError.NotAWall, rooms.CheckOpening(OpeningKind.HallDoor, 16, 3, true, out _, out _), "south of the hall: no wall");
            Assert.AreEqual(OpeningError.None, rooms.CheckOpening(OpeningKind.HallDoor, 12, 20, false, out _, out _), "a wide door to the outside");
            Assert.AreEqual(OpeningError.NotAWall, rooms.CheckOpening(OpeningKind.HallDoor, 16, 13, true, out _, out _), "half reception, half changing room");
            Assert.AreEqual(OpeningError.Taken, rooms.CheckOpening(OpeningKind.HallDoor, 16, 11, true, out _, out _), "overlaps the starter hall door");
            Assert.AreEqual(OpeningError.None, rooms.CheckOpening(OpeningKind.Door, 16, 17, true, out _, out _), "a single door into the hall");

            // Hall equipment in front doesn't refuse it, but the door is blocked: it doesn't count as a way in
            // (hall rows 2 × 17 − 12 = 22…25, 2 m deep).
            Assert.AreEqual(new GridRect(0, 22, 4, 4), f.HallDoorFront(17, 2));
            Assert.IsTrue(f.Layout.TryPlace(_data.Bench, 0, 23, 0, out var bench, out _));
            Assert.AreEqual(OpeningError.None, rooms.CheckOpening(OpeningKind.HallDoor, 16, 17, true, out _, out _));
            Assert.IsTrue(f.TryPlaceOpening(OpeningKind.HallDoor, 16, 17, true, sim.Ledger, out var blockedDoor, out string why0), why0);
            Assert.IsTrue(rooms.IsBlocked(blockedDoor));
            CollectionAssert.DoesNotContain(rooms.HallDoorRooms(), changing, "its only way to the hall is blocked");
            Assert.IsTrue(f.Layout.Remove(bench.Id, out _));
            Assert.IsFalse(rooms.IsBlocked(blockedDoor));
            Assert.IsTrue(f.TryRemoveOpening(blockedDoor.Id, sim.Ledger, out _));

            int money = sim.Ledger.Money;
            Assert.IsTrue(f.TryPlaceOpening(OpeningKind.HallDoor, 16, 17, true, sim.Ledger, out var door, out string why), why);
            Assert.AreEqual(money - Settings.hallDoorPrice, sim.Ledger.Money);
            Assert.AreEqual(2, rooms.HallDoorCount);
            Assert.AreEqual(PlacementError.Blocked, f.Layout.Check(_data.Bench, 0, 23, 0), "the floor in front stays free");
            Assert.AreEqual(PlacementError.None, f.Layout.Check(_data.Bench, 5, 23, 0), "2 m out it's free again");
            Assert.IsTrue(rooms.ClearZones(changing).Any(z => z.x == changing.Rect.w * 2 - 2), "and 1 m inside the room");

            // Removing it frees the hall floor again.
            Assert.IsTrue(f.TryRemoveOpening(door.Id, sim.Ledger, out int refund));
            Assert.AreEqual(Settings.hallDoorPrice / 2, refund);
            Assert.AreEqual(PlacementError.None, f.Layout.Check(_data.Bench, 0, 23, 0));
        }

        [Test]
        public void Rooms_AreReachedFromAnyHallDoor()
        {
            var f = Hall();
            var sim = Sim(f);
            var rooms = f.Rooms;
            var reception = Of(f, RoomType.Reception);
            var changing = Of(f, RoomType.Changing);
            var inner = rooms.Openings.Single(o => o.Kind == OpeningKind.Door);
            Assert.IsTrue(f.TryRemoveOpening(inner.Id, sim.Ledger, out _));
            Assert.IsFalse(rooms.Status(changing).Reached, "no door to the reception any more");
            Assert.IsTrue(f.TryPlaceOpening(OpeningKind.HallDoor, 16, 16, true, sim.Ledger, out _, out string why), why);
            Assert.IsTrue(rooms.Status(changing).Works, "its own hall door: " + string.Join("; ", rooms.Status(changing).Problems));

            var receptionDoor = rooms.Openings.Single(o => o.Kind == OpeningKind.HallDoor && o.Y == 12);
            Assert.IsTrue(f.TryRemoveOpening(receptionDoor.Id, sim.Ledger, out _));
            Assert.IsFalse(rooms.Status(reception).Reached);
            Assert.IsNull(rooms.Entrance);
            Assert.IsTrue(f.TryRemoveOpening(rooms.Openings.Single(o => o.Kind == OpeningKind.HallDoor).Id, sim.Ledger, out _));
            Assert.IsTrue(rooms.ClubProblems().Any(p => p.StartsWith("No hall door")));
        }

        [Test]
        public void Demolish_AnyRoom_EvenTheLast()
        {
            var f = Hall();
            var sim = Sim(f);
            int money = sim.Ledger.Money;
            Assert.IsTrue(f.TryDemolishRoom(Of(f, RoomType.Reception).Id, sim.Ledger, out int refund, out string why), why);
            Assert.Greater(refund, 0);
            Assert.AreEqual(money + refund, sim.Ledger.Money);
            Assert.AreEqual(32 - 14, f.Rooms.WallCount, "its west and south walls; the wall to the changing room stays");
            Assert.IsNull(f.Rooms.Entrance);
            Assert.IsNotEmpty(f.Rooms.ClubProblems(), "no entrance: a warning, not a refusal");
            Assert.IsTrue(f.TryDemolishRoom(Of(f, RoomType.Changing).Id, sim.Ledger, out _, out why), why);
            Assert.AreEqual(0, f.Rooms.Rooms.Count);
            Assert.AreEqual(0, f.Rooms.WallCount);
            Assert.IsFalse(f.CanDemolishRoom(12345, out _));

            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out string error), error);
            var copy = Hall();
            var copySim = new ClubSimulation(0, _data.Find, new ClubSettings(), 5u);
            copySim.AddFacility(copy);
            var warnings = copySim.Restore(data);
            Assert.AreEqual(0, copy.Rooms.Rooms.Count, "an empty plot stays empty: " + string.Join("; ", warnings));
        }

        [Test]
        public void Rooms_SurviveSaveAndLoad_WithTheirWallsAndDesign()
        {
            var f = Hall();
            var sim = Sim(f);
            var room = Box(f, sim.Ledger, 4, 14, 6, 6); // west of the changing room
            Walls(f, sim.Ledger, false, (0, 2, 0, 6));  // a free-standing wall, still being built
            Assert.IsTrue(f.TrySetRoomPlate(room.Id, RoomType.Changing, "Ladies changing", out string why), why);
            Assert.IsTrue(f.TrySetRoomFinish(room.Id, 3, 5, sim.Ledger, out why), why);
            Assert.IsTrue(f.TryPlaceOpening(OpeningKind.Door, 10, 16, true, sim.Ledger, out _, out why), why);
            Assert.IsTrue(f.TryPlaceOpening(OpeningKind.Window, 4, 15, true, sim.Ledger, out _, out why), why);
            var spot = FreeSpot(f.Rooms, room, _data.Locker);
            Assert.IsTrue(f.TryPlaceRoomItem(room.Id, _data.Locker, spot.x, spot.y, spot.rot, sim.Ledger, out _, out why), why);
            Assert.IsTrue(f.TryPlaceOpening(OpeningKind.HallDoor, 16, 17, true, sim.Ledger, out _, out why), why);
            sim.AdvanceDay();

            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out string error), error);
            var copy = Hall();
            var copySim = new ClubSimulation(0, _data.Find, new ClubSettings(), 5u);
            copySim.AddFacility(copy);
            var warnings = copySim.Restore(data);
            Assert.IsFalse(warnings.Any(w => w.Contains("room") || w.Contains("wall")), string.Join("; ", warnings));
            Assert.AreEqual(f.Rooms.WallCount, copy.Rooms.WallCount);
            foreach (var w in f.Rooms.Walls)
                Assert.AreEqual(w.DaysLeft, copy.Rooms.WallAt(w.X, w.Y, w.Vertical)?.DaysLeft, $"wall {w.X},{w.Y}");
            Assert.AreEqual(f.Rooms.Rooms.Count, copy.Rooms.Rooms.Count);
            foreach (var o in f.Rooms.Rooms)
            {
                var c = copy.Rooms.Find(o.Id);
                Assert.IsNotNull(c, $"room #{o.Id} keeps its id");
                Assert.AreEqual(o.Rect, c.Rect);
                Assert.AreEqual(o.Purpose, c.Purpose);
                Assert.AreEqual(o.Furniture.Items.Count, c.Furniture.Items.Count);
            }
            var r = copy.Rooms.Find(room.Id);
            Assert.AreEqual(RoomType.Changing, r.Purpose);
            Assert.AreEqual("Ladies changing", r.Name);
            Assert.AreEqual(3, r.Floor);
            Assert.AreEqual(5, r.Wall);
            Assert.AreEqual(room.DaysLeft, r.DaysLeft);
            Assert.AreEqual(f.Rooms.Openings.Count, copy.Rooms.Openings.Count);
            Assert.AreEqual(2, copy.Rooms.HallDoorCount);
            Assert.AreEqual(PlacementError.Blocked, copy.Layout.Check(_data.Bench, 0, 23, 0), "the hall floor in front of the new hall door");
            Assert.AreEqual(f.Rooms.IncludedUpkeep, copy.Rooms.IncludedUpkeep);
            Assert.IsTrue(copy.TryPlaceOpening(OpeningKind.Window, 4, 17, true, copySim.Ledger, out var next, out why), why);
            Assert.Greater(next.Id, f.Rooms.Openings.Max(o => o.Id), "ids continue after the saved ones");
            var newRoom = Box(copy, copySim.Ledger, 4, 8, 4, 4);
            Assert.Greater(newRoom.Id, f.Rooms.Rooms.Max(o => o.Id));

            // Walls gone from a save: the rooms they closed are dropped with a warning (no starter rooms on top).
            data.facilities[0].rooms.walls.RemoveAll(w => w.x == 4 && w.vertical);
            var open = Hall();
            var openSim = new ClubSimulation(0, _data.Find, new ClubSettings(), 5u);
            openSim.AddFacility(open);
            warnings = openSim.Restore(data);
            Assert.IsNull(open.Rooms.Find(room.Id));
            Assert.IsTrue(warnings.Any(w => w.Contains("closed by walls")), string.Join("; ", warnings));
            Assert.AreEqual(2, open.Rooms.Rooms.Count, "the starter rooms are still there");
        }

        [Test]
        public void Room003Saves_BecomeWalls_SameRoomsDoorsAndFurniture()
        {
            var f = Hall();
            var sim = Sim(f);
            var extra = Box(f, sim.Ledger, 4, 14, 6, 6);
            Assert.IsTrue(f.TrySetRoomPlate(extra.Id, RoomType.Corridor, null, out string why), why);
            Assert.IsTrue(f.TryPlaceOpening(OpeningKind.Door, 10, 16, true, sim.Ledger, out _, out why), why);
            Finish(sim, extra);
            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out string error), error);

            // What a ROOM-003 save held: rectangles (x, y, w, h), no walls.
            var saved = data.facilities[0].rooms;
            saved.freeWalls = false;
            saved.walls.Clear();
            foreach (var r in saved.rooms) { r.seedX = r.seedY = -1; if (r.purpose == "Corridor") r.type = "Corridor"; }
            var old = Hall();
            var oldSim = new ClubSimulation(0, _data.Find, new ClubSettings(), 5u);
            oldSim.AddFacility(old);
            var warnings = oldSim.Restore(data);
            Assert.IsFalse(warnings.Any(w => w.Contains("room") || w.Contains("drop")), string.Join("; ", warnings));
            Assert.AreEqual(f.Rooms.WallCount, old.Rooms.WallCount, "each rectangle's sides became walls (shared ones once)");
            Assert.AreEqual(3, old.Rooms.Rooms.Count);
            foreach (var o in f.Rooms.Rooms)
            {
                var c = old.Rooms.Find(o.Id);
                Assert.IsNotNull(c);
                Assert.AreEqual(o.Rect, c.Rect);
                Assert.AreEqual(o.Purpose, c.Purpose);
                Assert.AreEqual(o.Furniture.Items.Count, c.Furniture.Items.Count);
                Assert.AreEqual(f.Rooms.Status(o).Works, old.Rooms.Status(c).Works);
            }
            Assert.AreEqual(f.Rooms.Openings.Count, old.Rooms.Openings.Count);
            Assert.AreEqual(RoomType.Corridor, old.Rooms.Find(extra.Id).Purpose);

            // A ROOM-002 save (the hall door was fixed): it becomes a placed hall door.
            saved.hallDoors = false;
            saved.openings.RemoveAll(o => o.kind == "HallDoor");
            var mig = Hall();
            var migSim = new ClubSimulation(0, _data.Find, new ClubSettings(), 5u);
            migSim.AddFacility(mig);
            migSim.Restore(data);
            var migrated = mig.Rooms.Openings.Single(o => o.Kind == OpeningKind.HallDoor);
            Assert.AreEqual((16, 12), (migrated.X, migrated.Y));
            Assert.IsTrue(mig.Rooms.Status(mig.Rooms.Find(extra.Id)).Reached);

            saved.rooms[0].x = 40; // no longer fits (the plot changed)
            var moved = Hall();
            var movedSim = new ClubSimulation(0, _data.Find, new ClubSettings(), 5u);
            movedSim.AddFacility(moved);
            warnings = movedSim.Restore(data);
            Assert.AreEqual(2, moved.Rooms.Rooms.Count);
            Assert.IsTrue(warnings.Any(w => w.Contains("starter rooms")));
        }

        [Test]
        public void Room003Saves_AGapBetweenRooms_StaysOpen_UntilAWallTouchesIt()
        {
            var f = Hall();
            var sim = Sim(f);
            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out string error), error);
            var saved = data.facilities[0].rooms;
            saved.freeWalls = false;
            saved.walls.Clear();
            foreach (var r in saved.rooms) r.seedX = r.seedY = -1;
            // Three rectangles and the reception round a 6 × 2 m gap (x 4…10, y 10…12) that was never a room,
            // with a window from the south room onto it.
            saved.rooms.Add(new RoomSaveData { id = 10, type = "Room", purpose = "Room", x = 4, y = 6, w = 6, h = 4 });
            saved.rooms.Add(new RoomSaveData { id = 11, type = "Room", purpose = "Room", x = 4, y = 12, w = 6, h = 4 });
            saved.rooms.Add(new RoomSaveData { id = 12, type = "Room", purpose = "Room", x = 2, y = 10, w = 2, h = 2 });
            saved.nextRoomId = 13;
            saved.openings.RemoveAll(o => o.kind == "StreetDoor"); // the new rooms cover the reception's street side
            saved.openings.Add(new OpeningSaveData { id = 100, kind = "Window", x = 5, y = 10, vertical = false, paid = Settings.windowPrice });

            var old = Hall();
            var oldSim = new ClubSimulation(100000, _data.Find, new ClubSettings(), 5u);
            oldSim.AddFacility(old);
            var warnings = oldSim.Restore(data);
            Assert.IsFalse(warnings.Any(w => w.Contains("drop")), string.Join("; ", warnings));
            Assert.AreEqual(5, old.Rooms.Rooms.Count, "no extra room in the gap");
            Assert.IsNull(old.Rooms.RoomAt(6, 10));
            Assert.IsTrue(old.Rooms.Openings.Any(o => o.Id == 100), "the window onto the gap stays");

            // A wall the player builds there closes it: now it is a room (two, split by that wall).
            var plan = old.PlanWalls(7, 10, 7, 12, false);
            Assert.IsTrue(plan.Ok);
            Assert.AreEqual(2, plan.RoomsAdded);
            Assert.IsFalse(plan.LostOpenings.Any(o => o.Id == 100), "a window between two rooms stays");
            // Taking a wall down next to it doesn't make it a room on its own.
            var down = old.PlanWalls(4, 10, 4, 12, true);
            Assert.IsTrue(down.Ok);
            Assert.AreEqual(0, down.RoomsAdded);
        }

        [Test]
        public void Room001Saves_GetDoorsFurnitureAndNamePlates()
        {
            var f = Hall();
            var sim = Sim(f);
            var data = sim.CreateSaveData();
            // What a 2026-12-05 save held: typed rooms, no doors, no furniture.
            data.facilities[0].rooms = new RoomsSaveData
            {
                nextRoomId = 4, includedUpkeep = 24,
                rooms = new List<RoomSaveData>
                {
                    new RoomSaveData { id = 1, type = "Reception", x = 10, y = 6, w = 6, h = 8, paid = 3400 },
                    new RoomSaveData { id = 2, type = "Changing", x = 10, y = 14, w = 6, h = 6, paid = 3660 },
                    new RoomSaveData { id = 3, type = "Corridor", x = 6, y = 6, w = 4, h = 4, daysLeft = 1, paid = 320 },
                },
            };
            var old = Hall();
            var oldSim = new ClubSimulation(0, _data.Find, new ClubSettings(), 5u);
            oldSim.AddFacility(old);
            var warnings = oldSim.Restore(data);
            Assert.IsFalse(warnings.Any(w => w.Contains("room")), string.Join("; ", warnings));
            Assert.AreEqual(3, old.Rooms.Rooms.Count);
            var reception = Of(old, RoomType.Reception);
            Assert.AreEqual(RoomType.Room, reception.Type);
            Assert.AreEqual(RoomType.Corridor, old.Rooms.Find(3).Purpose);
            Assert.AreEqual(1, old.Rooms.Find(3).DaysLeft);
            Assert.AreEqual(24, old.Rooms.IncludedUpkeep);
            Assert.IsTrue(reception.Has(RoomRole.ReceptionDesk));
            Assert.IsTrue(Of(old, RoomType.Changing).Has(RoomRole.Locker));
            Assert.IsTrue(old.Rooms.Openings.Any(o => o.Kind == OpeningKind.StreetDoor));
            Assert.AreEqual(1, old.Rooms.HallDoorCount);
            Assert.AreEqual(2, old.Rooms.Openings.Count(o => o.Kind == OpeningKind.Door), "reception ↔ changing room, reception ↔ corridor");
            Assert.IsTrue(old.Rooms.Status(Of(old, RoomType.Changing)).Works);
            Assert.AreEqual(reception, old.Rooms.Entrance);
            Assert.AreEqual(32 + 4 + 4 + 4, old.Rooms.WallCount, "the corridor shares the reception's west wall");

            data.facilities[0].hasRooms = false; // a save from before rooms
            var older = Hall();
            var olderSim = new ClubSimulation(0, _data.Find, new ClubSettings(), 5u);
            olderSim.AddFacility(older);
            olderSim.Restore(data);
            Assert.AreEqual(2, older.Rooms.Rooms.Count, "starter rooms");
        }
            // ---------------------------------------------------------------- ROOM-003 step 3: rooms on the hall floor

        /// <summary>A hall with its plot and its floor for rooms (21 × 13 m; the 3 table zones fill hall rows 0…4 m).</summary>
        FacilityState HallWithFloor()
        {
            var f = Hall();
            f.AttachHallRooms(new RoomLayout(RoomPlot.HallFloor(TestData.GridWidth / 2, TestData.GridDepth / 2), Settings));
            return f;
        }

        [Test]
        public void HallWalls_MayCrossTableSpace_AndRoomsBlockEquipment()
        {
            var f = HallWithFloor();
            var sim = Sim(f);
            // Walls may cross a table's play space (the player's call): the table loses space, at none it earns nothing.
            int cap = f.Capacity;
            Assert.IsTrue(f.TryWalls(1, 1, 1, 3, false, sim.Ledger, out _, out string whyT, true), "across the tables' space: " + whyT);
            var cut = f.Layout.Items.Where(i => i.Definition.HasPlayZone && i.Space == SpaceTier.None).ToList();
            Assert.IsNotEmpty(cut, "a table lost its space: " + string.Join(",", f.Layout.Items.Select(i => i.Id + ":" + i.Space)));
            Assert.AreEqual(cap - cut.Sum(i => f.TableCapacity(i.Definition)), f.Capacity, "no space, no members");
            Assert.IsTrue(f.TryWalls(1, 1, 1, 3, true, sim.Ledger, out _, out whyT, true), whyT);
            Assert.AreEqual(cap, f.Capacity, "wall gone: the table plays again");
            Assert.AreEqual(WallError.HallFloorTaken, f.PlanWalls(3, 1, 3, 3, false, true).Error, "through the table itself");
            // ROOM-004: walls may go in front of a door: it is then blocked (the player's choice).
            var hallDoor = f.Rooms.Openings.Single(o => o.Kind == OpeningKind.HallDoor);
            Assert.IsTrue(f.TryWalls(1, 5, 1, 10, false, sim.Ledger, out _, out string why0, true), "in front of the plot's hall door (hall y 6…8 m): " + why0);
            Assert.IsTrue(f.Rooms.IsBlocked(hallDoor));
            Assert.IsNull(f.Rooms.Entrance, "the reception can't be reached from the hall any more");
            Assert.IsTrue(f.Rooms.Status(Of(f, RoomType.Reception)).Problems.Any(p => p.Contains("blocked")));
            Assert.IsTrue(f.TryWalls(1, 5, 1, 10, true, sim.Ledger, out _, out why0, true), why0);
            Assert.IsFalse(f.Rooms.IsBlocked(hallDoor));
            Assert.IsNotNull(f.Rooms.Entrance);
            Assert.AreEqual(WallError.OutOfPlot, f.PlanWalls(22, 6, 22, 9, false, true).Error, "outside the hall");
            Assert.AreEqual(WallError.Exists, f.PlanWalls(21, 6, 21, 9, false, true).Error, "the hall's own wall");
            Assert.IsTrue(f.Layout.TryPlace(_data.Bench, 30, 20, 0, out var bench, out _));
            Assert.AreEqual(WallError.HallFloorTaken, f.PlanWalls(15, 8, 15, 12, false, true).Error, "through a bench");
            Assert.IsTrue(f.Layout.Remove(bench.Id, out _));

            int money = sim.Ledger.Money;
            var room = Box(f, sim.Ledger, 8, 6, 4, 4, true);
            Assert.AreEqual(money - 16 * Settings.wallPricePerM - 16 * Settings.floorPricePerM2, sim.Ledger.Money);
            Assert.Greater(room.Id, RoomLayout.HallIdBase, "hall room ids don't clash with the plot's");
            Assert.AreSame(f.HallRooms, f.LayoutOf(room.Id));
            Assert.AreSame(room, f.FindRoom(room.Id));
            Assert.AreEqual(2, f.Rooms.Rooms.Count, "the plot is untouched");
            Assert.AreEqual(PlacementError.Blocked, f.Layout.Check(_data.Bench, 17, 14, 0), "hall equipment can't go on the room");
            Assert.AreEqual(PlacementError.None, f.Layout.Check(_data.Bench, 26, 14, 0), "beside it is free");

            // A room in the hall's corner uses the hall's walls: two runs close it.
            money = sim.Ledger.Money;
            Walls(f, sim.Ledger, true, (17, 9, 21, 9));
            Assert.IsNull(f.HallRooms.RoomAt(18, 10));
            Walls(f, sim.Ledger, true, (17, 9, 17, 13));
            var corner = f.HallRooms.RoomAt(18, 10);
            Assert.IsNotNull(corner);
            Assert.AreEqual(new GridRect(17, 9, 4, 4), corner.Rect);
            Assert.AreEqual(money - 8 * Settings.wallPricePerM - 16 * Settings.floorPricePerM2, sim.Ledger.Money);
            Assert.AreEqual(2, f.HallRooms.Rooms.Count, "the open hall floor itself is not a room");

            // Demolished: the floor is free again.
            Assert.IsTrue(f.TryDemolishRoom(room.Id, sim.Ledger, out _, out string why), why);
            Assert.AreEqual(PlacementError.None, f.Layout.Check(_data.Bench, 17, 14, 0));
            Assert.AreEqual(8, f.HallRooms.WallCount, "the corner room's walls stay");
        }

        [Test]
        public void HallRooms_OpenOntoTheHall_AndWorkLikePlotRooms()
        {
            var f = HallWithFloor();
            var sim = Sim(f);
            var room = Box(f, sim.Ledger, 8, 6, 4, 4, true);
            Finish(sim, room);
            Assert.IsFalse(f.HallRooms.Status(room).Reached, "no door yet");

            Assert.IsTrue(f.CanPlaceOpening(OpeningKind.StreetDoor, 9, 6, false, sim.Ledger, out _, out string why, true), "any door on any wall: " + why);
            Assert.IsFalse(f.CanPlaceOpening(OpeningKind.HallDoor, 10, 7, true, sim.Ledger, out _, out _, true), "in the middle of the room");

            // A door in its south wall onto the hall floor (hall cells x 18…22, y 10…12 stay free).
            int money = sim.Ledger.Money;
            Assert.IsTrue(f.TryPlaceOpening(OpeningKind.HallDoor, 9, 6, false, sim.Ledger, out var door, out why, true), why);
            Assert.AreEqual(money - Settings.hallDoorPrice, sim.Ledger.Money);
            Assert.Greater(door.Id, RoomLayout.HallIdBase);
            Assert.AreEqual(new GridRect(18, 10, 4, 2), f.HallFrontOf(f.HallRooms, door));
            Assert.AreEqual(PlacementError.Blocked, f.Layout.Check(_data.Bench, 18, 10, 0), "the floor in front stays free");
            Assert.AreEqual(PlacementError.None, f.Layout.Check(_data.Bench, 18, 9, 0), "1 m out it's free again");
            Assert.IsTrue(f.HallRooms.Status(room).Reached);

            // Equipment in front of a wall blocks a door there.
            Assert.IsTrue(f.Layout.TryPlace(_data.Bench, 25, 13, 1, out _, out var e), e.ToString());
            Assert.IsTrue(f.TryPlaceOpening(OpeningKind.HallDoor, 12, 7, true, sim.Ledger, out var eastDoor, out why, true), why);
            Assert.IsTrue(f.HallRooms.IsBlocked(eastDoor), "a bench in front: blocked");
            Assert.IsTrue(f.TryRemoveOpening(eastDoor.Id, sim.Ledger, out _));

            // Name plate and furniture: its lockers count with the plot's.
            Assert.IsFalse(f.CanSetRoomPlate(room.Id, RoomType.Reception, null, out why), "the reception needs a street door");
            int lockers = f.RoomCapacity(RoomType.Changing);
            Assert.IsTrue(f.TrySetRoomPlate(room.Id, RoomType.Changing, "Ladies changing", out why), why);
            Assert.IsTrue(f.TryPlaceRoomItem(room.Id, _data.Locker, 2, 7, 2, sim.Ledger, out _, out why), why);
            Assert.IsTrue(f.HallRooms.Status(room).Works, string.Join("; ", f.HallRooms.Status(room).Problems));
            Assert.AreEqual(lockers + 2, f.RoomCapacity(RoomType.Changing));
            Assert.AreEqual(2, f.RoomCount(RoomType.Changing));
            Assert.IsEmpty(f.HallRooms.ClubProblems(), "the club's entrance is the plot's business");

            // Without its door it stops counting; the floor in front is free again.
            Assert.IsTrue(f.TryRemoveOpening(door.Id, sim.Ledger, out _));
            Assert.AreEqual(lockers, f.RoomCapacity(RoomType.Changing));
            Assert.AreEqual(PlacementError.None, f.Layout.Check(_data.Bench, 18, 10, 0));
        }

        // ---------------------------------------------------------------- ROOM-006: café, gym, physio, office, storage, showers

        /// <summary>A built 4 × 4 m hall room with a door onto the hall floor (works once it has a plate and its furniture).</summary>
        Room ReachableHallRoom(FacilityState f, ClubSimulation sim)
        {
            var room = Box(f, sim.Ledger, 8, 6, 4, 4, true);
            Assert.IsTrue(f.TryPlaceOpening(OpeningKind.HallDoor, 9, 6, false, sim.Ledger, out _, out string why, true), why);
            Finish(sim, f.HallRooms.Find(room.Id));
            return f.HallRooms.Find(room.Id);
        }

        void Label(FacilityState f, Room room, RoomType purpose, EquipmentDefinition needs, ClubSimulation sim, int count = 1, bool works = true)
        {
            Assert.IsTrue(f.TrySetRoomPlate(room.Id, purpose, null, out string why), why);
            var s = f.HallRooms.Status(room);
            Assert.IsFalse(s.Works, $"{purpose} without {needs.id}");
            StringAssert.Contains("Needs " + RoomLayout.RoleName(needs.roomRole, true), string.Join("; ", s.Problems));
            for (int i = 0; i < count; i++)
            {
                var spot = FreeSpot(f.HallRooms, room, needs);
                // STAFF-004: a café counter goes in a corner, its back to the west wall, as a real one does (with its 1 m
                // way in kept free it would leave no room for a table in the middle of a small room).
                int top = room.Rect.h * 2 - needs.footprint.y;
                if (i == 0 && needs.staffAisle.y > 0f && f.HallRooms.CheckItem(room, needs, 0, top, 1, keepDoorsClear: true) == PlacementError.None)
                    spot = (0, top, 1);
                Assert.IsTrue(f.TryPlaceRoomItem(room.Id, needs, spot.x, spot.y, spot.rot, sim.Ledger, out _, out why), why);
            }
            if (works) Assert.IsTrue(f.HallRooms.Status(room).Works, string.Join("; ", f.HallRooms.Status(room).Problems));
        }

        [Test]
        public void Cafe_EarnsPerGuest_UpToItsSeats()
        {
            var f = HallWithFloor();
            var sim = Sim(f);
            var room = ReachableHallRoom(f, sim);
            Assert.AreEqual(0, f.CafeGuests(100, 0), "no café yet");
            Label(f, room, RoomType.Cafe, _data.CafeCounter, sim);
            Assert.AreEqual(0, f.CafeSeats, "a counter but no tables");
            Assert.AreEqual(0, f.CafeGuests(100, 0));
            var spot = FreeSpot(f.HallRooms, room, _data.CafeTable);
            Assert.IsTrue(f.TryPlaceRoomItem(room.Id, _data.CafeTable, spot.x, spot.y, spot.rot, sim.Ledger, out _, out string why), why);
            Assert.AreEqual(4, f.CafeSeats);
            Assert.AreEqual(24, f.CafeGuests(100, 0), "4 seats × 6 guests");
            Assert.AreEqual(3, f.CafeGuests(8, 2), "30 % of 10 people");
            Assert.AreEqual(4, f.CafeUpkeep, "$1 a seat");
            var b = f.EvaluateHappiness();
            Assert.IsTrue(b.hasCafe);
            Assert.AreEqual(Settings.cafeHappiness, b.cafeBonus);

            sim.AdvanceDay();
            Assert.Greater(f.LastDayCafeGuests, 0);
            Assert.AreEqual(f.LastDayCafeGuests * Settings.cafeSpendPerGuest, sim.Ledger.Finance.LastDay.Get(FinanceCategory.Cafe));
        }

        // ---------------------------------------------------------------- ROOM-007: club items

        void PlaceIn(FacilityState f, RoomLayout rooms, Room room, EquipmentDefinition def, ClubSimulation sim)
        {
            var spot = FreeSpot(rooms, room, def);
            Assert.IsTrue(f.TryPlaceRoomItem(room.Id, def, spot.x, spot.y, spot.rot, sim.Ledger, out _, out string why), why);
        }

        /// <summary>Buys an item for the hall floor at the first free cell.</summary>
        static void BuyOnFloor(FacilityState f, EquipmentDefinition def, ClubSimulation sim)
        {
            for (int y = 0; y < f.Layout.Depth; y++)
                for (int x = 0; x < f.Layout.Width; x++)
                    if (f.Layout.Check(def, x, y, 0) == PlacementError.None)
                    {
                        Assert.IsTrue(f.TryBuy(def, x, y, 0, sim.Ledger, out _, out string why), why);
                        return;
                    }
            Assert.Fail($"no floor space for {def.id}");
        }

        [Test]
        public void WallItems_HangOnlyOnAWall_NotOverADoor_AndSnapToTheNearestWall()
        {
            var f = HallWithFloor();
            var sim = Sim(f);
            var room = ReachableHallRoom(f, sim); // 4 × 4 m at (8, 6), hall door in its south wall at x 9–10
            var rooms = f.HallRooms;
            var tv = _data.Tv; // 3 × 1 cells
            Assert.AreEqual(PlacementError.NotOnWall, rooms.CheckItem(room, tv, 2, 3, 0), "in the middle of the room");
            Assert.AreEqual(PlacementError.NotOnWall, rooms.CheckItem(room, tv, 2, 0, 0), "on the south wall, over the hall door");
            Assert.AreEqual(PlacementError.NotOnWall, rooms.CheckItem(room, tv, 0, 7, 0), "on the north wall but facing it");
            Assert.AreEqual(PlacementError.None, rooms.CheckItem(room, tv, 0, 7, 2), "north wall, facing into the room");
            var behind = rooms.CellsBehind(room, tv, 0, 7, 2, out var wallSide);
            Assert.AreEqual(PlotSide.North, wallSide);
            CollectionAssert.AreEqual(new[] { (8, 10), (9, 10) }, behind, "the metre cells north of the room's north wall");
            behind = rooms.CellsBehind(room, tv, 0, 0, 1, out wallSide);
            Assert.AreEqual(PlotSide.West, wallSide);
            CollectionAssert.AreEqual(new[] { (7, 6), (7, 7) }, behind, "west of the west wall");
            Assert.AreEqual(PlacementError.None, rooms.CheckItem(room, tv, 0, 0, 1), "west wall (turned), facing east");
            Assert.AreEqual(PlacementError.None, rooms.CheckItem(room, tv, 7, 4, 3), "east wall, facing west");
            Assert.AreEqual(PlacementError.NotOnWall, rooms.CheckItem(room, tv, 6, 4, 3), "half a metre off the east wall");
            Assert.IsFalse(f.TryPlaceRoomItem(room.Id, tv, 2, 3, 0, sim.Ledger, out _, out string why));
            StringAssert.Contains("wall", why);

            Assert.IsTrue(rooms.NearestWallSpot(room, tv, 4f, 6.5f, 0, out int x, out int y, out int rot));
            Assert.AreEqual(PlacementError.None, rooms.CheckItem(room, tv, x, y, rot));
            Assert.AreEqual(2, rot, "near the north wall: on it, facing south");
            Assert.IsTrue(f.TryPlaceRoomItem(room.Id, tv, x, y, rot, sim.Ledger, out _, out why), why);
        }

        [Test]
        public void WallItems_HangOverLowFurniture_NotOverTallFurniture_OrAnotherWallItem()
        {
            var f = HallWithFloor();
            var sim = Sim(f);
            var room = ReachableHallRoom(f, sim); // 4 × 4 m at (8, 6), hall door in its south wall
            var rooms = f.HallRooms;
            var tv = _data.Tv; // 3 × 1 cells, hangs from 1.39 m
            // KI-086: a gym bike (1.15 m) against the north wall; the TV goes on the wall above it.
            Assert.IsTrue(f.TryPlaceRoomItem(room.Id, _data.GymBike, 0, 6, 0, sim.Ledger, out _, out string why), why);
            Assert.AreEqual(PlacementError.None, rooms.CheckItem(room, tv, 0, 7, 2), "over the bike");
            Assert.IsTrue(f.TryPlaceRoomItem(room.Id, tv, 0, 7, 2, sim.Ledger, out var placedTv, out why), why);
            Assert.AreEqual(PlacementError.Overlaps, rooms.CheckItem(room, tv, 1, 7, 2), "not over another wall item");
            // A locker (1.9 m) can't stand under it, neither placed nor moved there.
            Assert.AreEqual(PlacementError.TooTallForWall, rooms.CheckItem(room, _data.Locker, 2, 7, 2), "under the TV");
            Assert.IsFalse(f.TryPlaceRoomItem(room.Id, _data.Locker, 2, 7, 2, sim.Ledger, out _, out why));
            StringAssert.Contains("Too tall", why);
            Assert.IsTrue(f.TryPlaceRoomItem(room.Id, _data.Locker, 5, 7, 2, sim.Ledger, out _, out why), why);
            Assert.AreEqual(PlacementError.TooTallForWall, rooms.CheckItem(room, tv, 4, 7, 2), "over the locker");
            // A bike may go under a TV that is already there.
            Assert.IsTrue(f.TrySellRoomItem(room.Id, room.Furniture.Items.First(i => i.Definition == _data.GymBike).Id, sim.Ledger, out _));
            Assert.AreEqual(PlacementError.None, rooms.CheckItem(room, _data.GymBike, 1, 6, 0), "under the TV");
            Assert.AreEqual(PlacementError.Overlaps, rooms.CheckItem(room, _data.GymBike, 4, 6, 0), "floor items still don't overlap");
            Assert.IsNotNull(placedTv);
            Assert.IsTrue(f.TryPlaceRoomItem(room.Id, _data.GymBike, 1, 6, 0, sim.Ledger, out _, out why), why);

            // KI-089: the TV over the bike survives a save and load (the load used to drop it as an overlap).
            int items = room.Furniture.Items.Count;
            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out string error), error);
            var g = HallWithFloor();
            var copySim = new ClubSimulation(0, _data.Find, new ClubSettings(), 5u);
            copySim.AddFacility(g);
            copySim.Restore(data);
            var loaded = g.FindRoom(room.Id);
            Assert.IsNotNull(loaded);
            Assert.AreEqual(items, loaded.Furniture.Items.Count, "every item back, the TV over the bike included");
            Assert.IsTrue(loaded.Furniture.Items.Any(i => i.Definition == tv && i.X == 0 && i.Y == 7), "the TV over the bike");
        }

        [Test]
        public void WallItem_InARoomWithFullWalls_StillSnapsToAWall_AndSaysWhy()
        {
            var f = HallWithFloor();
            var sim = Sim(f);
            sim.Ledger.Add(1_000_000, "test money");
            var room = ReachableHallRoom(f, sim);
            var rooms = f.HallRooms;
            var tv = _data.Tv;
            Assert.IsNull(rooms.WhyNot(room, tv, 0, 7, 2), "a free wall: nothing to say");
            int hung = 0;
            while (rooms.NearestWallSpot(room, tv, 0f, 0f, 0, out int x, out int y, out int rot) && hung < 40)
            {
                Assert.IsTrue(f.TryPlaceRoomItem(room.Id, tv, x, y, rot, sim.Ledger, out _, out string bought), bought);
                hung++;
            }
            Assert.Greater(hung, 2, "the walls took a few TVs");
            // KI-087: walls full: the item still finds the nearest wall (shown red there) and the reason says so.
            Assert.IsTrue(rooms.NearestWallSpot(room, tv, 4f, 7.5f, 0, out int wx, out int wy, out int wr, freeOnly: false));
            Assert.IsTrue(rooms.AgainstWall(room, tv, wx, wy, wr));
            string why = rooms.WhyNot(room, tv, wx, wy, wr);
            StringAssert.Contains("In the way: the ", why);
            StringAssert.Contains("No free wall left", why);
            Assert.IsFalse(f.CanPlaceRoomItem(room.Id, tv, wx, wy, wr, sim.Ledger, out string reason));
            Assert.AreEqual(why, reason, "the shop shows the same reason");
        }

        [Test]
        public void RoomItemAssets_CoatRailHangsOnAWall_AndEveryItemHasItsHeights()
        {
            var guids = UnityEditor.AssetDatabase.FindAssets("t:EquipmentDefinition", new[] { "Assets/Trainoro/Data/Equipment" });
            int rooms = 0;
            foreach (var g in guids)
            {
                var d = UnityEditor.AssetDatabase.LoadAssetAtPath<EquipmentDefinition>(UnityEditor.AssetDatabase.GUIDToAssetPath(g));
                if (d == null || !d.IsRoomItem) continue;
                rooms++;
                Assert.Greater(d.heightRange.y, d.heightRange.x, $"{d.id}: heights measured");
                if (d.onWall) Assert.Greater(d.heightRange.x, 0.9f, $"{d.id}: hangs above the floor");
                else Assert.AreEqual(0f, d.heightRange.x, 0.01f, $"{d.id}: stands on the floor");
                if (d.id == "room.coatrail") Assert.IsTrue(d.onWall, "KI-086: the coat rail hangs on a wall");
            }
            Assert.Greater(rooms, 20);
        }

        [Test]
        public void RoomMachines_Wear_BreakAndStopWorking_StaffRepairThem_AndConditionIsSaved()
        {
            var f = Hall();
            var sim = Sim(f);
            var reception = Of(f, RoomType.Reception);
            PlaceIn(f, f.Rooms, reception, _data.Vending, sim);
            var vending = reception.Furniture.Items.Last();
            Assert.AreEqual(0.4f, f.DailyWear(vending), 1e-4, "MAINT-002: a machine wears 0.4 a day");
            CollectionAssert.Contains(f.AllItems().ToList(), vending, "room furniture is maintained too");
            Assert.AreSame(reception, f.RoomOfItem(vending));
            Assert.IsNull(f.RoomOfItem(f.Layout.Items.First()), "hall floor items are in no room");
            Assert.AreEqual(1, f.WorkingItems(RoomRole.VendingMachine));

            for (int d = 0; d < 190; d++) sim.AdvanceDay(); // no staff: 100 − 190 × 0.4 = 24
            Assert.AreEqual(24f, vending.Condition, 1e-2);
            Assert.IsTrue(vending.Broken);
            Assert.AreEqual(0, f.WorkingItems(RoomRole.VendingMachine), "a broken machine doesn't work");
            Assert.AreEqual(1, f.BrokenItems);

            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out string error), error);
            var copy = Hall();
            var copySim = new ClubSimulation(0, _data.Find, new ClubSettings(), 5u);
            copySim.AddFacility(copy);
            copySim.Restore(data);
            var copied = Of(copy, RoomType.Reception).Furniture.Items.Last();
            Assert.AreEqual(24f, copied.Condition, 1e-2, "room furniture keeps its condition in the save");

            f.SetMaintenanceStaff(1);
            Assert.IsTrue(f.CallStaff(vending), "staff can be called to a machine in a room");
            sim.AdvanceDay(); // −0.4, then 12 points to the called machine first
            Assert.AreEqual(35.6f, vending.Condition, 1e-2);
            Assert.AreEqual(0, f.WorkingItems(RoomRole.VendingMachine), "MAINT-006: still below 50 %: still out of use");
            sim.AdvanceDay(); sim.AdvanceDay(); // 35.6 → 47.2 → 58.8
            Assert.Greater(vending.Condition, 50f);
            Assert.AreEqual(1, f.WorkingItems(RoomRole.VendingMachine), "repaired: it works again");
        }

        [Test]
        public void Vending_And_ProShop_EarnShopIncome_InRooms_AndOnTheHallFloor()
        {
            var f = HallWithFloor();
            var sim = Sim(f);
            var reception = Of(f, RoomType.Reception);
            Assert.AreEqual(0, f.ShopIncome(100, 0), "nothing to sell yet");
            PlaceIn(f, f.Rooms, reception, _data.Vending, sim);
            Assert.AreEqual(1, f.WorkingItems(RoomRole.VendingMachine), "a vending machine works in any working room");
            Assert.AreEqual(15, f.VendingBuyers(200, 0), "up to 15 buyers a machine");
            Assert.AreEqual(3, f.VendingBuyers(20, 0), "15 % of 20 people");
            BuyOnFloor(f, _data.Vending, sim);
            Assert.AreEqual(2, f.WorkingItems(RoomRole.VendingMachine), "…and on the hall floor");
            Assert.AreEqual(30, f.VendingBuyers(1000, 0));

            int upkeep = f.RoomUpkeep;
            PlaceIn(f, f.Rooms, reception, _data.ProShop, sim);
            Assert.AreEqual(1, f.WorkingItems(RoomRole.ProShop));
            Assert.AreEqual(8, f.ShopBuyers(1000, 0), "up to 8 buyers a rack");
            Assert.AreEqual(upkeep + 2, f.RoomUpkeep, "$2 a rack");
            Assert.AreEqual(30 * 2 + 8 * 6, f.ShopIncome(1000, 0));

            sim.AdvanceDay();
            Assert.Greater(f.LastDayShopIncome, 0);
            Assert.AreEqual(f.LastDayShopIncome, sim.Ledger.Finance.LastDay.Get(FinanceCategory.Shop));
            Assert.AreEqual("Shop & vending", FinanceHistory.Label(FinanceCategory.Shop));
        }

        [Test]
        public void ClubItems_WorkOnlyWhereTheyBelong_AndSayWhere()
        {
            var f = HallWithFloor();
            var sim = Sim(f);
            var reception = Of(f, RoomType.Reception);
            PlaceIn(f, f.Rooms, reception, _data.Computer, sim);
            Assert.AreEqual(0, f.WorkingItems(RoomRole.Computer), "a computer only helps the coaches in an office");
            string notes = string.Join("; ", f.Rooms.Status(reception).Notes);
            StringAssert.DoesNotContain("Computer does nothing", notes, "STAFF-003: the receptionist works at it between visitors");
            Assert.IsTrue(f.Rooms.Status(reception).Works, "a misplaced item doesn't stop the room working");

            var room = ReachableHallRoom(f, sim);
            Label(f, room, RoomType.Office, _data.OfficeDesk, sim);
            PlaceIn(f, f.HallRooms, room, _data.Computer, sim);
            Assert.AreEqual(1, f.WorkingItems(RoomRole.Computer));
            Assert.AreEqual(1.25f, f.OfficeComputerFactor, 1e-4f);
            Assert.IsEmpty(f.HallRooms.Status(room).Notes);
            sim.AdvanceDay();
            Assert.IsTrue(sim.Club.HasOffice);
            Assert.AreEqual(1f + f.RoomRules.officeCoachBonus * 1.25f, sim.Club.OfficeFactor(f.Id), 1e-4f, "STAFF-006: the hall's coaches do more");

            // Match-day items say where they work in any other room; on the floor (or in a tournament hall) they count.
            PlaceIn(f, f.HallRooms, room, _data.Umpire, sim);
            StringAssert.Contains("in a tournament hall, or on the hall floor", string.Join("; ", f.HallRooms.Status(room).Notes));
            Assert.AreEqual(0, f.WorkingItems(RoomRole.UmpireChair));
        }

        [Test]
        public void Sofas_Coolers_AndACafeTv_AddHappiness_UpToTheirCaps()
        {
            var f = HallWithFloor();
            var sim = Sim(f);
            for (int i = 0; i < 4; i++) BuyOnFloor(f, _data.Sofa, sim);
            BuyOnFloor(f, _data.Cooler, sim);
            var b = f.EvaluateHappiness();
            Assert.AreEqual(3, b.loungeSofas, "only 3 sofas count");
            Assert.AreEqual(3 * Settings.loungeHappiness, b.loungeBonus, 1e-4f);
            Assert.AreEqual(1, b.waterCoolers);
            Assert.AreEqual(Settings.waterHappiness, b.waterBonus, 1e-4f);

            // A TV only counts in a working café, and brings more guests.
            var room = ReachableHallRoom(f, sim);
            Label(f, room, RoomType.Cafe, _data.CafeCounter, sim);
            PlaceIn(f, f.HallRooms, room, _data.CafeTable, sim);
            Assert.AreEqual(12, f.CafeGuests(40, 0), "30 % of 40");
            PlaceIn(f, f.HallRooms, room, _data.Tv, sim);
            Assert.IsTrue(f.CafeTv);
            Assert.AreEqual(13, f.CafeGuests(40, 0), "+10 %: 33 % of 40");
            Assert.AreEqual(Settings.tvHappiness, f.EvaluateHappiness().tvBonus, 1e-4f);
        }

        [Test]
        public void InfoScreen_Scoreboard_UmpireChairs_BringVisitors_AndSponsorMoney()
        {
            var f = HallWithFloor(); // 3 tables
            var sim = Sim(f);
            Assert.AreEqual(1f, f.ItemVisitorFactor);
            PlaceIn(f, f.Rooms, Of(f, RoomType.Reception), _data.InfoScreen, sim);
            Assert.AreEqual(1.05f, f.ItemVisitorFactor, 1e-4f, "info screen in the reception");
            BuyOnFloor(f, _data.Scoreboard, sim);
            BuyOnFloor(f, _data.Scoreboard, sim);
            Assert.AreEqual(1.08f, f.ItemVisitorFactor, 1e-4f, "one scoreboard counts");
            Assert.AreEqual(Settings.scoreboardSponsorPerDay, f.ScoreboardSponsor);
            for (int i = 0; i < 5; i++) BuyOnFloor(f, _data.Umpire, sim);
            Assert.AreEqual(1.08f + 3 * 0.02f, f.ItemVisitorFactor, 1e-4f, "one umpire chair per table");

            sim.AdvanceDay();
            Assert.GreaterOrEqual(sim.Ledger.Finance.LastDay.Get(FinanceCategory.Sponsors), Settings.scoreboardSponsorPerDay);
        }

        // ---------------------------------------------------------------- BUILD-010: one catalogue, every item anywhere

        [Test]
        public void Build010_HallEquipment_GoesInARoom_AndItsTablesTrainMembers()
        {
            var f = HallWithFloor(); // 3 tables on the hall floor
            var sim = Sim(f);
            var room = ReachableHallRoom(f, sim); // 4 × 4 m with a door onto the hall floor
            int tables = f.Tables, cap = f.Capacity;
            Assert.AreEqual("Unnamed room", f.HallRooms.Title(room));

            PlaceIn(f, f.HallRooms, room, _data.Mini, sim);
            Assert.AreEqual(tables + 1, f.Tables, "a table in a room counts");
            Assert.AreEqual(cap + f.TableCapacity(_data.Mini), f.Capacity, "members train there");
            Assert.AreEqual("Training room", f.HallRooms.Title(room));
            Assert.IsFalse(f.HallRooms.Status(room).Problems.Any(p => p.Contains("name plate")), "a room with tables needs no plate");

            // A court add-on fits it (and counts for training), like on the hall floor.
            var table = room.Furniture.Items.First(i => i.Definition.isTable);
            float training = f.AverageCourtTraining;
            Assert.IsTrue(f.CanFitAddonSomewhere(_data.CourtBasket, sim.Ledger, out string why), why);
            Assert.IsTrue(f.TryBuyAddon(table.Id, _data.CourtBasket, sim.Ledger, out why, room.Id), why);
            Assert.AreSame(_data.CourtBasket, table.AddonIn(AddonSlot.Basket));
            Assert.Greater(f.AverageCourtTraining, training);

            // Seats for waiting members, and a separator, go in too.
            int waiting = f.WaitingPlaces;
            PlaceIn(f, f.HallRooms, room, _data.Bench, sim);
            Assert.AreEqual(waiting + _data.Bench.waitingPlaces, f.WaitingPlaces, "waiting places in a training room count");
            PlaceIn(f, f.HallRooms, room, _data.Barrier, sim);

            // Saved and loaded with its add-on.
            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out string error), error);
            var copy = HallWithFloor();
            var copySim = new ClubSimulation(0, _data.Find, new ClubSettings(), 5u);
            copySim.AddFacility(copy);
            var warnings = copySim.Restore(data);
            Assert.IsEmpty(warnings, string.Join("; ", warnings));
            var loaded = copy.FindRoom(room.Id);
            var loadedTable = loaded.Furniture.Items.Single(i => i.Definition.isTable);
            Assert.AreSame(_data.Mini, loadedTable.Definition);
            Assert.AreSame(_data.CourtBasket, loadedTable.AddonIn(AddonSlot.Basket));
            Assert.AreEqual(f.Tables, copy.Tables);
            Assert.AreEqual(f.Capacity, copy.Capacity);

            // Sold with its add-on: the refund covers both.
            int money = sim.Ledger.Money;
            Assert.IsTrue(f.TrySellRoomItem(room.Id, table.Id, sim.Ledger, out int refund));
            Assert.AreEqual(_data.Mini.SellValue + _data.CourtBasket.SellValue, refund);
            Assert.AreEqual(money + refund, sim.Ledger.Money);
            Assert.AreEqual(tables, f.Tables);
        }

        [Test]
        public void Build010_RoomFurniture_StandsOnTheHallFloor_ButWallItemsNeedARoom()
        {
            var f = HallWithFloor();
            var sim = Sim(f);
            Assert.IsTrue(f.CanBuy(_data.Stand, sim.Ledger, out string why), why);
            Assert.IsTrue(f.CanBuy(_data.Desk, sim.Ledger, out why), "even the reception desk: " + why);
            BuyOnFloor(f, _data.Stand, sim);
            BuyOnFloor(f, _data.Sofa, sim);
            Assert.IsFalse(f.CanBuy(_data.Tv, sim.Ledger, out why));
            StringAssert.Contains("wall", why);
            Assert.IsFalse(RoomSettings.FitsHallFloor(_data.Tv));
            Assert.IsFalse(RoomSettings.FitsHallFloor(_data.Robot), "add-ons go on a table");
            Assert.IsFalse(f.CanBuyRoomItem(_data.Robot, sim.Ledger, out _), "…not in a room either");
        }

        [Test]
        public void Build010_TournamentHall_TakesTheOtherLooks_AndItsTableIsTheMatchTable()
        {
            var f = HallWithFloor();
            var sim = Sim(f);
            var def = Settings.Find(RoomType.TournamentHall);
            def.minSide = 3; def.minArea = 9;
            // The hall's separator and competition table, made one family with the tournament looks (ShopCatalog.ApplyShared).
            var all = new List<EquipmentDefinition> { _data.Barrier, _data.ProTable, _data.CompTable, _data.CourtBarrier };
            var mini = _data.Equipment("table_mini_comp", 900, new UnityEngine.Vector2Int(4, 2), 1, EquipmentCategory.Table);
            mini.zoneOptimal = mini.zoneMedium = mini.zoneSmall = new UnityEngine.Vector2Int(8, 4);
            mini.roomRole = RoomRole.CompetitionTable; // a competition table small enough for the 4 × 4 m test room
            foreach (var d in all) ShopCatalog.ApplyShared(d, all);
            Assert.AreEqual(RoomRole.CourtBarrier, _data.Barrier.roomRole, "the separator counts as a court barrier");
            Assert.AreEqual(EquipmentCategory.Separator, _data.CourtBarrier.category, "the court barrier is laid like a separator");
            Assert.AreEqual(RoomRole.CompetitionTable, _data.ProTable.roomRole);
            Assert.IsTrue(_data.CompTable.isTable, "the tournament look is a real table");

            var room = ReachableHallRoom(f, sim);
            int tables = f.Tables;
            Assert.IsTrue(f.TrySetRoomPlate(room.Id, RoomType.TournamentHall, null, out string why), why);
            PlaceIn(f, f.HallRooms, room, mini, sim);
            for (int i = 0; i < 4; i++) PlaceIn(f, f.HallRooms, room, _data.Barrier, sim);
            PlaceIn(f, f.HallRooms, room, _data.Plant, sim);
            var problems = string.Join("; ", f.HallRooms.Status(room).Problems);
            Assert.IsFalse(problems.Contains("court barrier"), "separators count: " + problems);
            Assert.IsFalse(problems.Contains("Needs a competition table"), problems);
            Assert.AreEqual(tables, f.Tables, "the tournament hall's table is the match table: nobody trains there");
        }

        [Test]
        public void Build010_ShopCatalogue_EachItemOnce_InOneTab_FamiliesAreOneCard()
        {
            var seen = new HashSet<string>();
            foreach (var fam in ShopCatalog.Families)
            {
                Assert.AreEqual(fam.ids.Length, fam.looks.Length, fam.key);
                foreach (var id in fam.ids)
                {
                    Assert.IsTrue(seen.Add(id), $"{id} is in one family only");
                    Assert.AreSame(fam, ShopCatalog.FamilyOf(id));
                }
            }
            Assert.AreEqual("Court barrier", ShopCatalog.LookOf("room.barrier"));
            Assert.IsNull(ShopCatalog.FamilyOf("room.plant"));
            Assert.AreEqual(ShopGroup.Tables, ShopCatalog.GroupOf(_data.CompTable), "the competition table is under Tables");
            Assert.AreEqual(ShopGroup.Tables, ShopCatalog.GroupOf(_data.Mini));
            Assert.AreEqual(ShopGroup.Barriers, ShopCatalog.GroupOf(_data.Barrier));
            Assert.AreEqual(ShopGroup.Barriers, ShopCatalog.GroupOf(_data.CourtBarrier));
            Assert.AreEqual(ShopGroup.Seating, ShopCatalog.GroupOf(_data.Bench));
            Assert.AreEqual(ShopGroup.Seating, ShopCatalog.GroupOf(_data.Sofa));
            Assert.AreEqual(ShopGroup.MatchDay, ShopCatalog.GroupOf(_data.Stand));
            Assert.AreEqual(ShopGroup.Sport, ShopCatalog.GroupOf(_data.GymBike));
            Assert.AreEqual(ShopGroup.CafeShop, ShopCatalog.GroupOf(_data.Vending));
            Assert.AreEqual(ShopGroup.ClubRooms, ShopCatalog.GroupOf(_data.Locker));
            Assert.AreEqual(ShopGroup.Decor, ShopCatalog.GroupOf(_data.Tv));
            Assert.AreEqual(ShopGroup.Addons, ShopCatalog.GroupOf(_data.Robot));
            // Every saved id resolves through one lookup, also for an item kept in a room that isn't on the room list.
            var f = HallWithFloor();
            Sim(f);
            Assert.AreSame(_data.Table, f.RoomRules.FindItem(_data.Table.id));
        }

        // ---------------------------------------------------------------- ROOM-001 step 6: tournament hall

        /// <summary>A working tournament hall on the hall floor (sizes relaxed for the small test room).</summary>
        Room TournamentHall(FacilityState f, ClubSimulation sim)
        {
            var def = Settings.Find(RoomType.TournamentHall);
            def.minSide = 3; def.minArea = 9;
            var room = ReachableHallRoom(f, sim);
            Label(f, room, RoomType.TournamentHall, _data.CompTable, sim, 1, works: false);
            var problems = string.Join("; ", f.HallRooms.Status(room).Problems);
            StringAssert.Contains("4 more court barriers", problems);
            StringAssert.Contains("Needs a spectator stand", problems);
            for (int i = 0; i < 4; i++) PlaceIn(f, f.HallRooms, room, _data.CourtBarrier, sim);
            Assert.IsFalse(f.HallRooms.Status(room).Works, "no stand yet");
            PlaceIn(f, f.HallRooms, room, _data.Stand, sim);
            Assert.IsTrue(f.HallRooms.Status(room).Works, string.Join("; ", f.HallRooms.Status(room).Problems));
            return room;
        }

        [Test]
        public void Ki099_ScoreboardAndUmpireChair_WorkInATournamentHall()
        {
            var f = HallWithFloor();
            var sim = Sim(f);
            var room = TournamentHall(f, sim);
            float before = f.ItemVisitorFactor;
            PlaceIn(f, f.HallRooms, room, _data.Scoreboard, sim);
            PlaceIn(f, f.HallRooms, room, _data.Umpire, sim);
            StringAssert.DoesNotContain("does nothing", string.Join("; ", f.HallRooms.Status(room).Notes), "they belong in a tournament hall"); // (the packed test room may get a walk note)
            Assert.AreEqual(1, f.WorkingItems(RoomRole.Scoreboard));
            Assert.AreEqual(1, f.WorkingItems(RoomRole.UmpireChair));
            Assert.AreEqual(Settings.scoreboardSponsorPerDay, f.ScoreboardSponsor);
            Assert.Greater(f.ItemVisitorFactor, before);
        }

        [Test]
        public void TournamentHall_NeedsTableBarriersAndStand_AndGivesSeatsAndHomeAdvantage()
        {
            var f = HallWithFloor(); // 3 tables
            var sim = Sim(f);
            Assert.IsTrue(RoomSettings.FitsHallFloor(_data.Stand), "BUILD-010: every item may stand on the hall floor");
            var room = TournamentHall(f, sim);
            Assert.IsTrue(f.HasTournamentHall);
            Assert.AreEqual(15, f.VenueSeats);
            Assert.AreEqual(Settings.venueHomeBonus, f.VenueHomeBonus, 1e-4f);
            sim.AdvanceDay();
            Assert.IsTrue(sim.Club.HasVenue);
            Assert.AreEqual(15, sim.Club.VenueSeats);

            // Officials: a scorer's table in it and an umpire chair on the hall floor.
            PlaceIn(f, f.HallRooms, room, _data.Scorer, sim);
            Assert.AreEqual(Settings.venueHomeBonus, f.VenueHomeBonus, 1e-4f, "no umpire chair yet");
            BuyOnFloor(f, _data.Umpire, sim);
            Assert.AreEqual(Settings.venueHomeBonus + Settings.venueOfficialsBonus, f.VenueHomeBonus, 1e-4f);

            // Trophy cabinet: members and visitors happier.
            var before = f.EvaluateHappiness();
            PlaceIn(f, f.HallRooms, room, _data.Trophies, sim);
            var after = f.EvaluateHappiness();
            Assert.AreEqual(Settings.trophyHappiness, after.trophyBonus, 1e-4f);
            Assert.Greater(after.visitorTarget, before.visitorTarget - 1e-4f);
        }

        [Test]
        public void HostedTournament_RecordsTheBracket_AndIsShownInTheHall() // MATCH-003
        {
            var f = HallWithFloor();
            var sim = Sim(f, 500000);
            TournamentHall(f, sim);
            sim.LeagueEnabled = true;
            int played = 0, shows = 0, arrivals = 0;
            for (int d = 0; d < 60; d++)
            {
                sim.AdvanceDay();
                var t = sim.League.LastTournament;
                if (t != null && t.Day == sim.Day)
                {
                    played++;
                    Assert.IsTrue(t.Hosted, "hosted with a tournament hall");
                    Assert.Greater(t.Rounds.Count, 0);
                    Assert.AreEqual(1, t.Rounds[t.Rounds.Count - 1].Count, "one final");
                    for (int k = 1; k < t.Rounds.Count; k++)
                    {
                        Assert.AreEqual(t.Rounds[k - 1].Count, 2 * t.Rounds[k].Count, "half the players go through");
                        for (int g = 0; g < t.Rounds[k].Count; g++)
                        {
                            Assert.AreEqual(t.Rounds[k - 1][2 * g].Winner, t.Rounds[k][g].NameA, "winners meet in the next round");
                            Assert.AreEqual(t.Rounds[k - 1][2 * g + 1].Winner, t.Rounds[k][g].NameB);
                        }
                    }
                    var final = t.Rounds[t.Rounds.Count - 1][0];
                    Assert.AreEqual(t.WinnerName, final.Winner);
                    Assert.AreEqual(t.WinnerClubId, final.WinnerClub);
                    Assert.AreEqual(t.RunnerUpName, final.AWon ? final.NameB : final.NameA);
                }
                if (!MatchDayModel.FindTournament(sim.League, sim.Club, sim.Day, out int day, out var res)) continue;
                if (res == null) { arrivals++; Assert.AreEqual(1, day - sim.Day, "arriving the day before"); }
                else { Assert.That(sim.Day - day, Is.InRange(0, MatchDayModel.PlayDays)); if (sim.Day == day) shows++; }
            }
            Assert.GreaterOrEqual(played, 2);
            Assert.AreEqual(played, shows, "every hosted tournament is shown");
            Assert.GreaterOrEqual(arrivals, played, "each with an arrival day");
        }

        [Test]
        public void TournamentHall_SellsTickets_HostsTournaments_AndKeepsItsReputation()
        {
            var f = HallWithFloor();
            var sim = Sim(f, 500000);
            TournamentHall(f, sim);
            sim.LeagueEnabled = true;
            int tickets = 0, homeWithCrowd = 0;
            TournamentResult hosted = null;
            sim.League.MatchPlayed += (m, money) => { if (m.HomeId == League.Us && m.Spectators > 0) homeWithCrowd++; };
            sim.League.TournamentPlayed += (t, prize) => hosted = t;
            for (int d = 0; d < 40; d++)
            {
                sim.AdvanceDay();
                tickets += sim.Ledger.Finance.LastDay.Get(FinanceCategory.Tickets);
            }
            Assert.Greater(homeWithCrowd, 0, "home matches in front of spectators");
            Assert.IsNotNull(hosted, "a tournament was played");
            Assert.IsTrue(hosted.Hosted);
            Assert.GreaterOrEqual(hosted.HostingIncome, sim.League.Settings.hostingFee[0]);
            Assert.Greater(tickets, hosted.HostingIncome, "match tickets on top of the hosted tournament");
            Assert.LessOrEqual(sim.League.Spectators(sim.Club, 1f), 15, "never more spectators than seats");
            Assert.GreaterOrEqual(sim.League.SeasonVenuePoints, sim.League.Settings.hostReputation);

            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out string error), error);
            var copy = new ClubSimulation(0, _data.Find, new ClubSettings(), 5u);
            copy.AddFacility(HallWithFloor());
            copy.Restore(data);
            copy.LeagueEnabled = true;
            Assert.AreEqual(sim.League.SeasonVenuePoints, copy.League.SeasonVenuePoints, 1e-4f);
        }

        // ---------------------------------------------------------------- ROOM-008: ready-made rooms

        /// <summary>A hall with an empty 20 × 20 m plot whose east edge is the hall's wall.</summary>
        (FacilityState f, ClubSimulation sim) OpenPlot(int money = 500000, RoomTemplate forRoom = null)
        {
            var f = _data.Facility(3, 20, 3);
            if (forRoom != null && IsCrown(forRoom)) // REGION-001: Crown Bay's rooms, in a Grand hall with their real furniture
            {
                f.SetSize(HallSize.Grand, 2.4f);
                var real = UnityEditor.AssetDatabase.LoadAssetAtPath<FacilityDefinition>("Assets/Trainoro/Data/TrainingHallDefinition.asset").rooms.furniture;
                foreach (var d in real) if (d != null && d.crownOnly && !Settings.furniture.Contains(d)) Settings.furniture.Add(d);
            }
            f.AttachRooms(new RoomLayout(new RoomPlot { width = 20, depth = 20, hallY0 = 0, hallY1 = 20, doorY0 = 8, doorY1 = 10, streetSide = PlotSide.West }, Settings));
            return (f, Sim(f, money));
        }

        bool IsCrown(RoomTemplate t) => Settings.Find(t.purpose)?.crownOnly ?? false;

        [Test]
        public void ReadyMadeRooms_NextToOtherRooms_NeverPutFurnitureInFrontOfADoor() // KI-132
        {
            var bad = new List<string>();
            foreach (var t in Settings.Templates)
            {
                if (t.purpose == RoomType.Room || t.purpose == RoomType.TournamentHall) continue;
                foreach (int rot in new[] { 0, 1 })
                    for (int dy = -2; dy <= 2; dy++)
                    {
                        var (f, sim) = OpenPlot(forRoom: t);
                        // A small room against the hall (it gets a hall door), the ready-made room right beside it to the west.
                        Assert.IsTrue(RoomTemplates.TryBuild(f, f.Rooms, Settings.FindTemplate("empty.4x4"), 16, 8, 0, sim.Ledger, _data.Find, out var first, out _, out string w0), w0);
                        int w = t.WidthFor(rot), d = t.DepthFor(rot), x = 16 - w, y = System.Math.Max(0, System.Math.Min(20 - d, 8 + dy));
                        if (!RoomTemplates.Plan(f, f.Rooms, t, x, y, rot, sim.Ledger).Ok) continue;
                        if (!RoomTemplates.TryBuild(f, f.Rooms, t, x, y, rot, sim.Ledger, _data.Find, out var room, out _, out string why)) continue;
                        foreach (var r in new[] { room, first })
                            foreach (var z in f.Rooms.ClearZones(r))
                                foreach (var i in r.Furniture.Items)
                                    if (!i.Definition.onWall && i.Definition.roomRole != RoomRole.DoorMat && i.Rect.Overlaps(z))
                                        bad.Add($"{t.id} r{rot} dy{dy}: {i.Definition.id} {i.X},{i.Y} in front of a door ({z.x},{z.y} {z.w}x{z.h}) of room {r.Id}");
                    }
            }
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        [Test]
        public void ReadyMadeRooms_ExceptTheTournamentHall_FitA5mDeepSidePlot()
        {
            // The home hall's south plot is 5 m deep (sites: 6 m): every everyday room must fit one way round.
            foreach (var t in Settings.Templates)
                if (t.purpose != RoomType.TournamentHall && t.purpose != RoomType.Room && !IsCrown(t)) // empty rooms come in sizes on purpose; Crown Bay has deep plots
                    Assert.LessOrEqual(System.Math.Min(t.width, t.depth), 5, $"{t.id} is {t.width} × {t.depth} m");
        }

        /// <summary>KI-197, KI-198: at every place shown with a way in, the room gets a door and no other room stops working (the halls a new club really has).</summary>
        [Test]
        public void ReadyMadeRooms_ShownWithAWayIn_GetADoor_AndStopNoOtherRoom()
        {
            var def = UnityEditor.AssetDatabase.LoadAssetAtPath<FacilityDefinition>("Assets/Trainoro/Data/TrainingHallDefinition.asset");
            var sites = UnityEditor.AssetDatabase.LoadAssetAtPath<HallSiteCatalog>("Assets/Trainoro/Data/HallSites.asset");
            var shop = UnityEditor.AssetDatabase.LoadAssetAtPath<EquipmentCatalog>("Assets/Trainoro/Data/EquipmentCatalog.asset");
            EquipmentDefinition Look(string id) { var d = shop.Find(id); return d != null ? d : def.rooms.furniture.FirstOrDefault(x => x != null && x.id == id); }
            var f = sites.Find("suburb", HallSize.Medium).CreateEmptyState("training_hall_1", def);
            f.IgnoreShopLock = true;
            int tried = 0; var bad = new List<string>();
            foreach (var id in new[] { "showers", "changing", "cafe" })
            {
                var t = f.RoomRules.FindTemplate(id);
                foreach (var z in f.PlotLayouts)
                    for (int rot = 0; rot < 2; rot++)
                        for (int y = 0; y + t.DepthFor(rot) <= z.Plot.depth; y++)
                            for (int x = 0; x + t.WidthFor(rot) <= z.Plot.width; x++)
                            {
                                var l = new Ledger(100000);
                                if (!RoomTemplates.Plan(f, z, t, x, y, rot, l).WayIn) continue;
                                var before = f.CaptureLayout();
                                var working = f.PlotLayouts.SelectMany(q => q.Rooms.Where(r => q.Status(r).Works).Select(r => (q, r.Id))).ToList();
                                Assert.IsNotEmpty(working, "the reception");
                                tried++;
                                if (!RoomTemplates.TryBuild(f, z, t, x, y, rot, l, Look, out _, out bool door, out string why)) { bad.Add($"{id} {z.Plot.side} {x},{y} r{rot}: {why}"); Assert.AreEqual(100000, l.Money); continue; }
                                Assert.IsTrue(door);
                                foreach (var (q, room) in working) Assert.IsTrue(q.Status(q.Find(room)).Works, $"{id} {x},{y}");
                                f.RestoreLayout(before, Look);
                            }
                Assert.IsTrue(RoomTemplates.FirstSpot(f, t, new Ledger(0), out var zone, out int fx, out int fy, out int fr), "money doesn't matter for the first place");
                Assert.IsTrue(RoomTemplates.LikelyWayIn(zone, fx, fy, t.WidthFor(fr), t.DepthFor(fr)));
                TestContext.WriteLine($"{id}: first place {zone.Plot.side} {fx},{fy} r{fr}");
            }
            TestContext.WriteLine($"tried {tried}, refused although shown green {bad.Count}\n" + string.Join("\n", bad));
            Assert.Greater(tried, 10);
            Assert.IsEmpty(bad);
        }

        [Test]
        public void ReadyMadeRooms_EachBuildsInOneGo_AndWorksAfterConstruction()
        {
            var notGreen = new List<string>(); // KEEP-001: every ready-made room is all green, every planned item placed
            foreach (var t in Settings.Templates)
                foreach (int rot in new[] { 0, 1 })
                {
                    var (f, sim) = OpenPlot(forRoom: t);
                    int w = t.WidthFor(rot), y = System.Math.Min(8, 20 - t.DepthFor(rot)); // the hall floor in front is free there
                    int money = sim.Ledger.Money;
                    var plan = RoomTemplates.Plan(f, f.Rooms, t, 20 - w, y, rot, sim.Ledger);
                    Assert.IsTrue(plan.Ok, $"{t.id} r{rot}: {plan.Reason}");
                    Assert.IsTrue(RoomTemplates.TryBuild(f, f.Rooms, t, 20 - w, y, rot, sim.Ledger, _data.Find, out var room, out bool wayIn, out string why), $"{t.id} r{rot}: {why}");
                    Assert.IsTrue(wayIn, $"{t.id} r{rot}: a hall door on the hall side");
                    Assert.AreEqual(t.purpose, room.Purpose, t.id);
                    Assert.LessOrEqual(money - sim.Ledger.Money, plan.Cost, $"{t.id}: never more than the shown price");
                    Finish(sim, room);
                    var s = f.Rooms.Status(room);
                    if (t.purpose == RoomType.Room) Assert.IsTrue(s.Reached, $"{t.id} r{rot}: reached");
                    else Assert.IsTrue(s.Works, $"{t.id} r{rot}: {string.Join("; ", s.Problems)}");
                    // KEEP-001: a ready-made room follows every keep-free rule: nothing red, every planned item placed.
                    var red = f.Rooms.KeepFreeZones(room).Where(z => z.Blocked).ToList();
                    int planned = t.items.Where(i => f.RoomRules.FindItem(i.id) != null).Sum(i => System.Math.Max(1, i.count));
                    if (red.Count > 0 || planned != room.Furniture.Items.Count)
                        notGreen.Add($"{t.id} r{rot}: {room.Furniture.Items.Count}/{planned} items, red " + string.Join(", ", red.Select(z => $"{z.What} {z.Cells.x},{z.Cells.y} {z.Cells.w}x{z.Cells.h}"))
                            + " | items " + string.Join(", ", room.Furniture.Items.Select(i => $"{i.Definition.id} {i.X},{i.Y} r{i.Rotation}")));
                    if (t.purpose == RoomType.TournamentHall)
                    {
                        Assert.AreEqual(30, f.VenueSeats, "two stands");
                        Assert.GreaterOrEqual(f.VenueHomeBonus, Settings.venueHomeBonus);
                    }
                }
            Assert.IsEmpty(notGreen, string.Join("\n", notGreen));
        }


        /// <summary>
        /// KI-105: a ready-made room comes out as in its shop picture (every planned item on its planned spot, facing the
        /// planned way), whichever wall its door ends up on. On the phone the tournament hall came out unsorted: its door
        /// took the floor of planned items, which were then dropped anywhere.
        /// </summary>
        [Test]
        public void ReadyMadeRooms_KeepTheirPlannedLayout_WhereverTheDoorGoes()
        {
            var empty = Settings.FindTemplate("empty.4x4");
            foreach (var t in Settings.Templates)
            {
                if (!t.items.Any(it => it.x >= 0)) continue;
                foreach (int rot in new[] { 0, 1 })
                    foreach (bool viaRoom in new[] { false, true })
                    {
                        var (f, sim) = OpenPlot(forRoom: t);
                        int w = t.WidthFor(rot), d = t.DepthFor(rot), x, y;
                        if (!viaRoom) { x = 20 - w; y = System.Math.Min(8, 20 - d); } // a hall door on the east wall
                        else
                        {
                            // Away from the hall, reached through two small rooms north of it: the door goes on its north wall.
                            x = 16 - w; y = 0;
                            Assert.IsTrue(RoomTemplates.TryBuild(f, f.Rooms, empty, 16, d, 0, sim.Ledger, _data.Find, out _, out _, out string w1), w1);
                            Assert.IsTrue(RoomTemplates.TryBuild(f, f.Rooms, empty, 12, d, 0, sim.Ledger, _data.Find, out _, out _, out string w2), w2);
                        }
                        Assert.IsTrue(RoomTemplates.TryBuild(f, f.Rooms, t, x, y, rot, sim.Ledger, _data.Find, out var room, out bool wayIn, out string why),
                            $"{t.id} r{rot} via {viaRoom}: {why}");
                        Assert.IsTrue(wayIn, $"{t.id} r{rot} via {viaRoom}: a door");
                        var seen = new HashSet<string>();
                        foreach (var it in t.items)
                        {
                            var def = Settings.FindItem(it.id);
                            if (def == null || !RoomTemplates.Hint(it, def, t, rot, out int hx, out int hy, out int hr)) continue;
                            Assert.IsTrue(room.Furniture.Items.Any(i => i.Definition.id == it.id && i.Rect.x == hx && i.Rect.y == hy && i.Rotation == hr),
                                $"{t.id} r{rot} via {viaRoom}: {it.id} not on its planned spot {hx},{hy} r{hr}; items "
                                + string.Join(" ", room.Furniture.Items.Select(o => $"{o.Definition.id}@{o.Rect.x},{o.Rect.y} r{o.Rotation}"))
                                + "; door zones " + string.Join(" ", f.Rooms.ClearZones(room).Select(z => $"{z.x},{z.y},{z.w}x{z.h}")));
                        }
                    }
            }
        }

        /// <summary>A hall door under a high vent (the first hall's east wall): the door stays open floor to head, the vent
        /// stays a hole, wall only between and around them (it used to leave a full-height strip in the doorway).</summary>
        [Test]
        public void HallWall_DoorUnderAVent_StaysOpen()
        {
            var gaps = new List<RoomsView.Gap>
            {
                new RoomsView.Gap { c = -6f, w = 0.9f, bottom = 4.72f, top = 5.28f, window = true }, // vent
                new RoomsView.Gap { c = -6f, w = 1.8f, top = 2.56f },                                 // hall door
            };
            var spans = RoomsView.Spans(-7f, 7f, gaps).ToList();
            bool Solid(float u, float y) => spans.Any(sp => u > sp.s0 && u < sp.s1 && y > sp.y0 && (sp.cap < 0f || y < sp.cap));
            foreach (float u in new[] { -6.8f, -6.2f, -6f, -5.8f, -5.2f })
            {
                Assert.IsFalse(Solid(u, 1f), $"door open at {u}");
                Assert.IsTrue(Solid(u, 3.5f), $"wall over the door at {u}");
            }
            Assert.IsFalse(Solid(-6f, 5f), "the vent stays a hole");
            Assert.IsTrue(Solid(-6.7f, 5f), "wall beside the vent, over the door");
            Assert.IsTrue(Solid(0f, 1f) && Solid(-6.95f, 1f), "plain wall elsewhere");
            // One window alone: below the sill and above the head, as before.
            var win = RoomsView.Spans(0f, 4f, new List<RoomsView.Gap> { new RoomsView.Gap { c = 2f, w = 1f, bottom = 1f, top = 2f, window = true } }).ToList();
            Assert.AreEqual(4, win.Count, "left, under, over, right");
        }

        /// <summary>
        /// People (radius 0.25 m) need aisles of 1 m: from the door's clear zone, every floor item of every ready-made room
        /// can be walked up to over free 1 × 1 m spots (2 × 2 cells). The first tournament layout boxed its table in.
        /// </summary>
        [Test]
        public void ReadyMadeRooms_LeaveOneMetreWalkways_FromTheDoorToEveryItem()
        {
            foreach (var t in Settings.Templates)
                foreach (int rot in new[] { 0, 1 })
                {
                    if (t.items.Count == 0) continue;
                    var (f, sim) = OpenPlot(forRoom: t);
                    int y0 = System.Math.Min(8, 20 - t.DepthFor(rot));
                    Assert.IsTrue(RoomTemplates.TryBuild(f, f.Rooms, t, 20 - t.WidthFor(rot), y0, rot, sim.Ledger, _data.Find, out var room, out _, out string why), why);
                    int want = t.items.Where(it => Settings.FindItem(it.id) != null).Sum(it => System.Math.Max(1, it.count));
                    Assert.AreEqual(want, room.Furniture.Items.Count, $"{t.id} r{rot}: every item found a spot");
                    int W = room.Furniture.Width, D = room.Furniture.Depth;
                    var blocked = new bool[W, D];
                    foreach (var i in room.Furniture.Items)
                    {
                        if (i.Definition.onWall) continue;
                        for (int x = i.Rect.x; x < i.Rect.XMax; x++) for (int y = i.Rect.y; y < i.Rect.YMax; y++) blocked[x, y] = true;
                    }
                    bool Stand(int x, int y) => x >= 0 && y >= 0 && x + 1 < W && y + 1 < D && !blocked[x, y] && !blocked[x + 1, y] && !blocked[x, y + 1] && !blocked[x + 1, y + 1];
                    var reached = new bool[W, D];
                    var queue = new System.Collections.Generic.Queue<(int, int)>();
                    foreach (var z in f.Rooms.ClearZones(room))
                        for (int x = z.x - 1; x < z.XMax; x++) for (int y = z.y - 1; y < z.YMax; y++)
                            if (Stand(x, y) && !reached[x, y]) { reached[x, y] = true; queue.Enqueue((x, y)); }
                    Assert.Greater(queue.Count, 0, $"{t.id} r{rot}: room to stand inside the door");
                    while (queue.Count > 0)
                    {
                        var (x, y) = queue.Dequeue();
                        foreach (var (nx, ny) in new[] { (x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1) })
                            if (Stand(nx, ny) && !reached[nx, ny]) { reached[nx, ny] = true; queue.Enqueue((nx, ny)); }
                    }
                    foreach (var i in room.Furniture.Items)
                    {
                        if (i.Definition.onWall) continue;
                        bool near = false;
                        for (int x = i.Rect.x - 2; x <= i.Rect.XMax && !near; x++)
                            for (int y = i.Rect.y - 2; y <= i.Rect.YMax && !near; y++)
                                if (x >= 0 && y >= 0 && x < W && y < D && reached[x, y]) near = true;
                        Assert.IsTrue(near, $"{t.id} r{rot}: {i.Definition.id} at {i.Rect.x},{i.Rect.y} can't be walked up to (room {W}×{D} cells; door zones "
                            + string.Join(" ", f.Rooms.ClearZones(room).Select(z => $"{z.x},{z.y},{z.w}x{z.h}")) + "; items "
                            + string.Join(" ", room.Furniture.Items.Select(o => $"{o.Definition.id}@{o.Rect.x},{o.Rect.y},{o.Rect.w}x{o.Rect.h}")) + ")");
                    }
                }
        }

        [Test]
        public void ReadyMadeRoom_RefusesBlockedSpotsAndShortMoney_AndUndoesInOneStep()
        {
            var gym = Settings.FindTemplate("gym");
            var (poor, poorSim) = OpenPlot(100);
            Assert.IsFalse(RoomTemplates.Plan(poor, poor.Rooms, gym, 14, 2, 0, poorSim.Ledger).Ok, "too little money");
            Assert.IsFalse(RoomTemplates.TryBuild(poor, poor.Rooms, gym, 14, 2, 0, poorSim.Ledger, _data.Find, out _, out _, out _));
            Assert.AreEqual(0, poor.Rooms.Rooms.Count);
            Assert.AreEqual(100, poorSim.Ledger.Money);

            // KI-097: the bar says beforehand when no door will fit (away from the hall, no reached room beside it).
            var (open, openSim) = OpenPlot();
            Assert.IsTrue(RoomTemplates.Plan(open, open.Rooms, gym, 14, 8, 0, openSim.Ledger).WayIn, "next to the hall: a hall door");
            var far = RoomTemplates.Plan(open, open.Rooms, gym, 0, 8, 0, openSim.Ledger);
            Assert.IsTrue(far.Ok, far.Reason);
            Assert.IsFalse(far.WayIn, "nowhere near the hall: no way in");
            Assert.IsTrue(RoomTemplates.TryBuild(open, open.Rooms, gym, 0, 8, 0, openSim.Ledger, _data.Find, out _, out bool farWay, out _));
            Assert.IsFalse(farWay, "and indeed none was fitted");

            var (f, sim) = OpenPlot();
            var history = new EditHistory();
            history.Begin(f, sim.Ledger, _data.Find);
            f.Changed += history.Flush; // like the UI, which reads the history on every change (Play Mode found it split)
            int money = sim.Ledger.Money;
            Assert.IsTrue(RoomTemplates.TryBuild(f, f.Rooms, gym, 14, 2, 0, sim.Ledger, _data.Find, out _, out _, out string why), why);
            var again = RoomTemplates.Plan(f, f.Rooms, gym, 12, 3, 0, sim.Ledger);
            Assert.IsFalse(again.Ok, "overlaps the new gym");
            StringAssert.Contains("free floor", again.Reason);
            Assert.AreEqual(1, f.Rooms.Rooms.Count);
            history.Flush();
            Assert.AreEqual(1, history.UndoCount, "one undo step");
            Assert.IsTrue(history.Undo(out _, out why), why);
            Assert.AreEqual(0, f.Rooms.Rooms.Count, "the whole room went");
            Assert.AreEqual(money, sim.Ledger.Money, "all its money came back");
            f.Changed -= history.Flush;
            history.End();
        }

        [Test]
        public void ClubItems_SurviveSaveAndLoad()
        {
            var f = HallWithFloor();
            var sim = Sim(f);
            PlaceIn(f, f.Rooms, Of(f, RoomType.Reception), _data.ProShop, sim);
            BuyOnFloor(f, _data.Vending, sim);
            sim.AdvanceDay();
            int shop = sim.Ledger.Finance.LastDay.Get(FinanceCategory.Shop);
            Assert.Greater(shop, 0);
            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out string error), error);
            var g = HallWithFloor();
            var copySim = new ClubSimulation(0, _data.Find, new ClubSettings(), 5u);
            copySim.AddFacility(g);
            copySim.Restore(data);
            Assert.AreEqual(1, g.WorkingItems(RoomRole.ProShop));
            Assert.AreEqual(1, g.WorkingItems(RoomRole.VendingMachine));
            Assert.AreEqual(shop, copySim.Ledger.Finance.LastDay.Get(FinanceCategory.Shop), "the shop line in the finance history");
        }

        [Test]
        public void Cafe_TableAgainstAWall_LosesSeats_WarnsButStillWorks()
        {
            var f = HallWithFloor();
            var sim = Sim(f);
            var room = ReachableHallRoom(f, sim);
            Label(f, room, RoomType.Cafe, _data.CafeCounter, sim);
            var grid = room.Furniture;
            var fp = _data.CafeTable.footprint;
            // A table in a corner of the room: two of its four sides are against walls (KI-081).
            PlacedItem table = null;
            string why = "";
            foreach (var (x, y) in new[] { (0, 0), (grid.Width - fp.x, 0), (0, grid.Depth - fp.y), (grid.Width - fp.x, grid.Depth - fp.y) })
            {
                if (!f.TryPlaceRoomItem(room.Id, _data.CafeTable, x, y, 0, sim.Ledger, out table, out why)) continue;
                if (f.HallRooms.Status(room).Reached) break;
                Assert.IsTrue(f.TrySellRoomItem(room.Id, table.Id, sim.Ledger, out _)); // that corner is in front of the door
                table = null;
            }
            Assert.IsNotNull(table, why);
            Assert.GreaterOrEqual(RoomLayout.BlockedCafeSeats(room), 2, "a corner table has walls on two sides");
            var st = f.HallRooms.Status(room);
            Assert.IsTrue(st.Works, "blocked seats don't switch the café off: " + string.Join("; ", st.Problems));
            StringAssert.Contains("unusable", string.Join("; ", st.Notes));

            // Moved to where every side has 1 m free (in this 4 × 4 m room only the middle, so the counter goes): no warning.
            foreach (var it in new System.Collections.Generic.List<PlacedItem>(grid.Items))
                if (it.Id != table.Id) Assert.IsTrue(f.TrySellRoomItem(room.Id, it.Id, sim.Ledger, out _));
            bool moved = false;
            int d = RoomLayout.SeatDepth;
            for (int y = d; y <= grid.Depth - fp.y - d && !moved; y++)
                for (int x = d; x <= grid.Width - fp.x - d && !moved; x++)
                    if (f.TryMoveRoomItem(room.Id, table.Id, x, y, 0, out _) && RoomLayout.BlockedCafeSeats(room) == 0) moved = true;
            Assert.IsTrue(moved, "a free place in the middle of the room");
            Assert.IsEmpty(f.HallRooms.Status(room).Notes);
        }

        [Test]
        public void Gym_Physio_Office_Storage_Showers_Work_WhenLabelledAndFurnished()
        {
            var f = HallWithFloor();
            var sim = Sim(f);
            var room = ReachableHallRoom(f, sim);
            float training = f.TrainingQuality;
            Label(f, room, RoomType.Gym, _data.GymBike, sim, 2);
            Assert.AreEqual(training * 1.04f, f.TrainingQuality, 1e-4f, "+2 % per machine");

            var table = f.Layout.Items.First(i => i.Definition.isTable);
            Assert.AreEqual(0f, f.PhysioBonus);
            Label(f, room, RoomType.Physio, _data.TreatmentBed, sim);
            Assert.AreEqual(training, f.TrainingQuality, 1e-4f, "relabelled: the gym is gone");
            Assert.AreEqual(1f, f.PhysioBonus);
            sim.AdvanceDay();
            Assert.AreEqual(1f, sim.Club.RoomMatchBonus, "the league match bonus");

            Label(f, room, RoomType.Office, _data.OfficeDesk, sim);
            sim.AdvanceDay();
            Assert.IsTrue(sim.Club.HasOffice);
            Assert.AreEqual(0f, sim.Club.RoomMatchBonus);

            float wear = f.DailyWear(table);
            Label(f, room, RoomType.Storage, _data.Shelf, sim);
            Assert.AreEqual(wear * Settings.storageWearFactor, f.DailyWear(table), 1e-5f);

            int before = f.Showers;
            Assert.AreEqual(0f, f.EvaluateHappiness().showerBonus, "no showers: no bonus (and no penalty)");
            Label(f, room, RoomType.Showers, _data.Shower, sim);
            Assert.AreEqual(before + 1, f.Showers);
            var b = f.EvaluateHappiness();
            Assert.AreEqual(b.showersNeeded > 0 ? Settings.showerHappiness * System.Math.Min(1f, 1f / b.showersNeeded) : Settings.showerHappiness, b.showerBonus, 1e-4f);

            // A shower stall in a changing room counts too.
            Assert.IsTrue(f.TrySetRoomPlate(room.Id, RoomType.Changing, null, out string why), why);
            var spot = FreeSpot(f.HallRooms, room, _data.Locker);
            Assert.IsTrue(f.TryPlaceRoomItem(room.Id, _data.Locker, spot.x, spot.y, spot.rot, sim.Ledger, out _, out why), why);
            Assert.AreEqual(before + 1, f.Showers);
        }

        [Test]
        public void PlotHallDoor_IntoAHallRoom_PassesThroughIt()
        {
            var f = HallWithFloor();
            var sim = Sim(f);
            var hallDoor = f.Rooms.Openings.Single(o => o.Kind == OpeningKind.HallDoor); // hall y 6…8 m, front x 0…2 m
            var room = Box(f, sim.Ledger, 0, 5, 4, 4, true);                          // a hall room round its front
            Assert.IsTrue(f.Rooms.IsBlocked(hallDoor), "the hall room has no way onto the hall yet");
            Assert.IsNull(f.Rooms.Entrance);
            Assert.IsTrue(f.TryPlaceOpening(OpeningKind.HallDoor, 4, 6, true, sim.Ledger, out _, out string why, true), why);
            Assert.IsTrue(f.Rooms.IsBlocked(hallDoor), "still a building site");
            Finish(sim, f.HallRooms.Find(room.Id));
            Assert.IsFalse(f.Rooms.IsBlocked(hallDoor), "through the hall room and its door");
            Assert.IsNotNull(f.Rooms.Entrance);
            Assert.IsTrue(f.Rooms.Status(Of(f, RoomType.Reception)).Works);
            Assert.AreEqual(room.Id, f.HallRooms.RoomAt(1, 7).Id);
        }

        [Test]
        public void PlotHallDoor_IntoAHallRoom_WallItemsDontBlock_AndTheBlockerIsNamed() // KI-120
        {
            var f = HallWithFloor();
            var sim = Sim(f);
            var hallDoor = f.Rooms.Openings.Single(o => o.Kind == OpeningKind.HallDoor); // hall y 6…8 m, front x 0…2 m
            var room = Box(f, sim.Ledger, 0, 5, 4, 4, true);
            Assert.IsTrue(f.TryPlaceOpening(OpeningKind.HallDoor, 4, 6, true, sim.Ledger, out _, out string why, true), why);
            Finish(sim, f.HallRooms.Find(room.Id));
            room = f.HallRooms.Find(room.Id);
            Assert.IsFalse(f.Rooms.IsBlocked(hallDoor));
            Assert.IsTrue(f.TrySetRoomPlate(room.Id, RoomType.Gym, null, out why), why);

            // A wall TV on the hall wall right where the plot door comes in: it hangs above the way in.
            Assert.IsTrue(f.TryPlaceRoomItem(room.Id, _data.Tv, 0, 2, 1, sim.Ledger, out _, out why), why);
            Assert.IsFalse(f.Rooms.IsBlocked(hallDoor), "wall-mounted items don't block a door");

            // A standing machine there does, and the plot room's problem says what it is.
            Assert.IsTrue(f.TryPlaceRoomItem(room.Id, _data.GymBike, 1, 2, 0, sim.Ledger, out _, out why), why);
            Assert.IsTrue(f.Rooms.IsBlocked(hallDoor));
            string blocker = f.Rooms.BlockerOf(hallDoor);
            StringAssert.Contains("in the Gym", blocker);
            StringAssert.Contains(_data.GymBike.displayName.ToLowerInvariant(), blocker);
            var reception = Of(f, RoomType.Reception);
            Assert.IsFalse(f.Rooms.Status(reception).Works);
            Assert.IsTrue(f.Rooms.Status(reception).Problems.Any(p => p.StartsWith("No way in") && p.Contains("in the Gym")),
                          string.Join("; ", f.Rooms.Status(reception).Problems));
        }

        [Test]
        public void StaffStandWhereTheFloorIsFree_NeverInTheWall() // KI-122
        {
            var f = HallWithFloor();
            var sim = Sim(f);
            var room = Box(f, sim.Ledger, 8, 6, 4, 4, true);
            Finish(sim, f.HallRooms.Find(room.Id));
            room = f.HallRooms.Find(room.Id);
            Assert.IsTrue(f.TrySetRoomPlate(room.Id, RoomType.Physio, null, out string why), why);

            // Two beds side by side against the south wall (as in the user's physio room).
            Assert.IsTrue(f.TryPlaceRoomItem(room.Id, _data.TreatmentBed, 0, 0, 0, sim.Ledger, out var wallBed, out why), why);
            Assert.AreEqual(2, RoomLayout.StaffSide(room, wallBed), "its back is against the wall: the physio works from the front");
            Assert.IsTrue(f.TryPlaceRoomItem(room.Id, _data.TreatmentBed, 0, 2, 0, sim.Ledger, out var nextBed, out why), why);
            Assert.AreEqual(-1, RoomLayout.StaffSide(room, wallBed), "wall behind, the other bed in front: nowhere to stand");
            Assert.AreEqual(2, RoomLayout.StaffSide(room, nextBed), "the first bed behind it: the physio works from the front");
            Assert.IsTrue(f.HallRooms.Status(room).Notes.Any(n => n.Contains("treatment bed has no room for the staff")),
                          string.Join("; ", f.HallRooms.Status(room).Notes));
        }

        [Test]
        public void HallRooms_SurviveSaveAndLoad()
        {
            var f = HallWithFloor();
            var sim = Sim(f);
            var room = Box(f, sim.Ledger, 8, 6, 4, 4, true);
            Assert.IsTrue(f.TryPlaceOpening(OpeningKind.HallDoor, 9, 6, false, sim.Ledger, out var door, out string why, true), why);
            Assert.IsTrue(f.TryPlaceOpening(OpeningKind.Window, 12, 7, true, sim.Ledger, out _, out why, true), why);
            Assert.IsTrue(f.TrySetRoomPlate(room.Id, RoomType.Changing, null, out why), why);
            Assert.IsTrue(f.TryPlaceRoomItem(room.Id, _data.Locker, 2, 7, 2, sim.Ledger, out _, out why), why);
            Assert.IsTrue(f.TryWalls(1, 1, 1, 3, false, sim.Ledger, out _, out why, true), "a wall across a table's space: " + why);
            int tables = f.Layout.TableCount, cap = f.Capacity;

            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out string error), error);
            var copy = HallWithFloor();
            var copySim = new ClubSimulation(0, _data.Find, new ClubSettings(), 5u);
            copySim.AddFacility(copy);
            var warnings = copySim.Restore(data);
            Assert.IsFalse(warnings.Any(w => w.Contains("room")), string.Join("; ", warnings));
            var r = copy.FindRoom(room.Id);
            Assert.IsNotNull(r);
            Assert.AreEqual(room.Rect, r.Rect);
            Assert.AreEqual(RoomType.Changing, r.Purpose);
            Assert.AreEqual(1, r.Furniture.Items.Count);
            Assert.AreEqual(16 + 2, copy.HallRooms.WallCount, "the room and the loose wall");
            Assert.AreEqual(2, copy.HallRooms.Openings.Count);
            Assert.AreEqual(2, copy.Rooms.Rooms.Count, "the plot's rooms too");
            Assert.AreEqual(1, copy.Rooms.HallDoorCount, "no extra hall door on the plot");
            Assert.AreEqual(PlacementError.Blocked, copy.Layout.Check(_data.Bench, 17, 14, 0), "the room's floor");
            Assert.AreEqual(PlacementError.Blocked, copy.Layout.Check(_data.Bench, 18, 10, 0), "its door's front");
            Assert.AreEqual(tables, copy.Layout.TableCount, "a table whose space is under a wall is kept on load");
            Assert.AreEqual(cap, copy.Capacity, "…and still earns nothing");
            var next = Box(copy, copySim.Ledger, 14, 8, 2, 4, true);
            Assert.Greater(next.Id, room.Id, "ids continue after the saved ones");
        }
            // ---------------------------------------------------------------- ROOM-003 step 4: room items on the hall floor

        [Test]
        public void RoomItems_OnTheHallFloor_FromTheShop_CountWithLimits()
        {
            var f = Hall();
            var sim = Sim(f);
            // BUILD-010: every item may stand on the hall floor (a reception desk too: it only works in a reception).
            Assert.IsTrue(f.CanBuy(_data.Desk, sim.Ledger, out string why), why);
            Assert.IsTrue(f.CanBuyRoomItem(_data.Desk, sim.Ledger, out why), why);
            Assert.IsTrue(f.CanBuyRoomItem(_data.Bench, sim.Ledger, out why), "hall equipment goes in rooms too: " + why);
            CollectionAssert.Contains(Settings.HallFloorItems().ToList(), _data.Desk);
            CollectionAssert.Contains(Settings.HallFloorItems().ToList(), _data.Locker);

            Assert.IsTrue(f.TryBuy(_data.Locker, 10, 20, 0, sim.Ledger, out _, out why), why);
            Assert.IsTrue(f.TryBuy(_data.Locker, 13, 20, 0, sim.Ledger, out _, out why), why);
            Assert.AreEqual(4, f.HallLockers);
            Assert.AreEqual(f.Rooms.Capacity(RoomType.Changing), f.RoomCapacity(RoomType.Changing), "room capacity only counts rooms");

            // With a working changing room they simply add lockers.
            var b = new HappinessBreakdown { memberTarget = 80f };
            Happiness.ApplyRooms(ref b, 40, true, 6, Settings, 4); // 10 needed, 6 + 4
            Assert.AreEqual(10, b.lockers);
            Assert.AreEqual(0f, b.changingPenalty, 1e-4f);

            // Without one they help, but at most half the penalty goes.
            b = new HappinessBreakdown { memberTarget = 80f };
            Happiness.ApplyRooms(ref b, 40, false, 6, Settings, 10);
            Assert.AreEqual(10, b.lockers, "the room's lockers don't count without a working room");
            Assert.AreEqual(Settings.changingPenalty * Settings.hallLockerPenaltyFloor, b.changingPenalty, 1e-4f);
            b = new HappinessBreakdown { memberTarget = 80f };
            Happiness.ApplyRooms(ref b, 40, false, 0, Settings, 2);
            Assert.AreEqual(Settings.changingPenalty * 0.8f, b.changingPenalty, 1e-3f, "2 of 10: 80 % missing");
            b = new HappinessBreakdown { memberTarget = 80f };
            Happiness.ApplyRooms(ref b, 40, false, 0, Settings, 0);
            Assert.AreEqual(Settings.changingPenalty, b.changingPenalty, 1e-4f, "as before: no lockers, full penalty");
        }

        [Test]
        public void RoomItems_OnTheHallFloor_SurviveSaveAndLoad()
        {
            var f = Hall();
            var sim = Sim(f);
            Assert.IsTrue(f.TryBuy(_data.Locker, 10, 20, 0, sim.Ledger, out var locker, out string why), why);
            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out string error), error);
            var copy = Hall();
            // The game's catalog doesn't list room items: the hall's room furniture list finds them.
            var copySim = new ClubSimulation(0, id => id == _data.Locker.id ? null : _data.Find(id), new ClubSettings(), 5u);
            copySim.AddFacility(copy);
            var warnings = copySim.Restore(data);
            Assert.IsFalse(warnings.Any(w => w.Contains("locker")), string.Join("; ", warnings));
            Assert.AreSame(_data.Locker, copy.Layout.Find(locker.Id)?.Definition);
            Assert.AreEqual(2, copy.HallLockers);
        }

        // ---------------------------------------------------------------- KI-084: build undo / redo

        [Test]
        public void Undo_TakesBackAPurchase_WithAFullRefund_AndRedoBuysItAgain()
        {
            var f = HallWithFloor();
            var sim = Sim(f);
            var h = new EditHistory();
            h.Begin(f, sim.Ledger, _data.Find);
            int money = sim.Ledger.Money, items = f.Layout.Items.Count;
            Assert.IsFalse(h.CanUndo, "nothing built yet");

            BuyOnFloor(f, _data.Bench, sim);
            Assert.IsTrue(h.CanUndo);
            Assert.AreEqual(1, h.UndoCount);
            Assert.IsTrue(h.Undo(out int back, out string why), why);
            Assert.AreEqual(_data.Bench.price, back);
            Assert.AreEqual(money, sim.Ledger.Money, "refunded in full");
            Assert.AreEqual(items, f.Layout.Items.Count);
            Assert.IsFalse(h.CanUndo);
            Assert.IsTrue(h.CanRedo);

            Assert.IsTrue(h.Redo(out int cost, out why), why);
            Assert.AreEqual(_data.Bench.price, cost);
            Assert.AreEqual(money - _data.Bench.price, sim.Ledger.Money);
            Assert.AreEqual(items + 1, f.Layout.Items.Count);

            Assert.IsTrue(h.Undo(out _, out _));
            BuyOnFloor(f, _data.Plant, sim);
            Assert.IsFalse(h.CanRedo, "a new step drops the redo");
            h.End();
            Assert.IsFalse(h.CanUndo, "DONE drops the history");
        }

        [Test]
        public void Undo_RestoresRoomsWallsFurnitureAndSales_StepByStep_AndADayIsNotAStep()
        {
            var f = HallWithFloor();
            var sim = Sim(f);
            var room = ReachableHallRoom(f, sim);
            BuyOnFloor(f, _data.Bench, sim);
            var bench = f.Layout.Items.Last();
            var h = new EditHistory();
            h.Begin(f, sim.Ledger, _data.Find);
            int start = sim.Ledger.Money, other = 0;
            sim.Ledger.Recorded += (d, c) => { if (c != FinanceCategory.Equipment && c != FinanceCategory.Construction && c != FinanceCategory.Sales) other += d; };

            // The game flushes once a frame, so each player action is its own step.
            PlaceIn(f, f.HallRooms, room, _data.Desk, sim); h.Flush();          // 1: room furniture
            Assert.IsTrue(f.TrySell(bench.Id, sim.Ledger, out int refund));     // 2: a sale
            h.Flush();
            Box(f, sim.Ledger, 14, 6, 3, 3, true); h.Flush();                    // 3: walls
            Assert.AreEqual(3, h.UndoCount);
            int rooms = f.HallRooms.Rooms.Count;
            sim.AdvanceDay();
            h.Flush();
            Assert.AreEqual(3, h.UndoCount, "a day passing is not a step");

            Assert.IsTrue(h.Undo(out _, out string w0), w0);
            Assert.Less(f.HallRooms.Rooms.Count, rooms, "the new room's walls are gone");
            Assert.IsTrue(h.Undo(out int back, out string why), why);
            Assert.AreEqual(-refund, back, "undoing a sale takes its money back");
            Assert.IsNotNull(f.Layout.Find(bench.Id), "the bench is back");
            Assert.IsTrue(h.Undo(out _, out why), why);
            Assert.AreEqual(0, f.HallRooms.Find(room.Id).Furniture.Items.Count, "the desk is gone");
            Assert.AreEqual(start + other, sim.Ledger.Money, "all build money back");
            Assert.IsTrue(f.HallRooms.Find(room.Id).IsBuilt, "what was there before the history stays");

            while (h.CanRedo) Assert.IsTrue(h.Redo(out _, out string w), w);
            Assert.AreEqual(rooms, f.HallRooms.Rooms.Count);
            Assert.IsNull(f.Layout.Find(bench.Id));
            Assert.AreEqual(1, f.HallRooms.Find(room.Id).Furniture.Items.Count);
        }
    
        // ---- STAFF-003: staff room, staff chair, office tables, staff wishes ----

        [Test]
        public void StaffRoom_WorksWithAStaffChair_AndBoostsStaffTenPercent()
        {
            var f = HallWithFloor();
            var sim = Sim(f);
            var c = sim.Club.Staff.Candidates.First(m => m.Job == StaffJob.Cleaner);
            Assert.IsTrue(sim.Club.TryHireStaff(c.Id, f, sim.Day, sim.Ledger, out string why), why);
            float clean = sim.Club.EffectsFor(f, sim.Day).cleanCapacity;
            Assert.Greater(clean, 0f);
            Assert.IsFalse(f.HasWorkingRoom(RoomType.StaffRoom));

            var room = ReachableHallRoom(f, sim);
            Label(f, room, RoomType.StaffRoom, _data.StaffChair, sim);
            Assert.IsTrue(f.HasWorkingRoom(RoomType.StaffRoom));
            Assert.AreEqual(1, f.HallRooms.Capacity(RoomType.StaffRoom), "one rest place per staff chair");
            Assert.AreEqual(clean * 1.1f, sim.Club.EffectsFor(f, sim.Day).cleanCapacity, 1e-4f, "+10 % staff work");
            Assert.AreEqual(1f, sim.Club.StaffSettings.RoomBoost(false));
            Assert.AreEqual(1.1f, sim.Club.StaffSettings.RoomBoost(true), 1e-5f);
            Assert.IsEmpty(f.HallRooms.Status(room).Notes, "nothing in a staff room 'does nothing'");
        }

        [Test]
        public void StaffOnlySeat_IsTheStaffWorkRooms()
        {
            foreach (var t in new[] { RoomType.Reception, RoomType.Cafe, RoomType.Physio, RoomType.Office, RoomType.StaffRoom })
                Assert.IsTrue(RoomSettings.StaffOnlySeat(t), t.ToString());
            foreach (var t in new[] { RoomType.Gym, RoomType.Corridor, RoomType.Changing, RoomType.TournamentHall, RoomType.Room })
                Assert.IsFalse(RoomSettings.StaffOnlySeat(t), t.ToString());
        }

        [Test]
        public void OfficeTable_IsAnOfficeDesk_AndTheScreenTableAComputer()
        {
            var f = HallWithFloor();
            var sim = Sim(f);
            var room = ReachableHallRoom(f, sim);
            Assert.IsTrue(f.TrySetRoomPlate(room.Id, RoomType.Office, null, out string why), why);
            Assert.IsFalse(f.HallRooms.Status(room).Works);
            var at = FreeSpot(f.HallRooms, room, _data.PaperTable);
            Assert.IsTrue(f.TryPlaceRoomItem(room.Id, _data.PaperTable, at.x, at.y, at.rot, sim.Ledger, out _, out why), why);
            Assert.IsTrue(f.HallRooms.Status(room).Works, "a paperwork table is an office desk: " + string.Join("; ", f.HallRooms.Status(room).Problems));
            Assert.IsTrue(room.Has(RoomRole.OfficeDesk));
            Assert.IsFalse(room.Has(RoomRole.Computer));
            var spot = FreeSpot(f.HallRooms, room, _data.ScreenTable);
            Assert.IsTrue(f.TryPlaceRoomItem(room.Id, _data.ScreenTable, spot.x, spot.y, spot.rot, sim.Ledger, out _, out why), why);
            Assert.IsTrue(room.Has(RoomRole.Computer), "the screen table has a computer");
            Assert.IsTrue(RoomSettings.CountsAs(_data.ScreenTable, RoomRole.WorkDesk));
            Assert.IsFalse(RoomSettings.CountsAs(_data.PaperTable, RoomRole.Computer));
        }

        [Test]
        public void StaffWishes_MostImportantFirst()
        {
            var f = HallWithFloor();
            var sim = Sim(f);
            StringAssert.StartsWith("I've nowhere to work", StaffWishes.First(f, StaffJob.Physio));
            Assert.AreEqual(new[] { "A staff room would give us somewhere to rest (staff work 10 % better)." }, StaffWishes.For(f, StaffJob.Cleaner).ToArray(),
                            "cleaners only miss a staff room");

            var room = ReachableHallRoom(f, sim);
            Label(f, room, RoomType.Physio, _data.TreatmentBed, sim);
            var w = StaffWishes.For(f, StaffJob.Physio);
            Assert.AreEqual(3, w.Count, string.Join(" | ", w));
            StringAssert.Contains("staff chair", w[0]);
            StringAssert.Contains("treatment notes", w[1]);
            StringAssert.Contains("staff room", w[2]);

            var spot = FreeSpot(f.HallRooms, room, _data.StaffChair);
            Assert.IsTrue(f.TryPlaceRoomItem(room.Id, _data.StaffChair, spot.x, spot.y, spot.rot, sim.Ledger, out _, out string why), why);
            StringAssert.Contains("treatment notes", StaffWishes.First(f, StaffJob.Physio), "the chair is there: next wish");
        }

        // ---- STAFF-004: café counter with its own staff aisle; staff table and staff kitchen ----

        [Test]
        public void CafeCounter_BringsItsOwnStaffAisle_EvenWithItsBackToFurniture()
        {
            var f = HallWithFloor();
            var sim = Sim(f);
            var room = ReachableHallRoom(f, sim);
            Label(f, room, RoomType.Cafe, _data.CafeCounter, sim);
            var counter = room.Furniture.Items.First(i => i.Definition.roomRole == RoomRole.CafeCounter);
            Assert.AreEqual(0, RoomLayout.StaffSide(room, counter), "the barista stands in the counter's own aisle");
            // Something right against both long sides still leaves the barista room.
            foreach (var y in new[] { counter.Rect.y - 1, counter.Rect.YMax })
                for (int x = counter.Rect.x; x < counter.Rect.XMax; x++)
                    f.TryPlaceRoomItem(room.Id, _data.Plant, x, y, 0, sim.Ledger, out _, out _);
            Assert.AreEqual(0, RoomLayout.StaffSide(room, counter));
            Assert.IsFalse(string.Join("; ", f.HallRooms.Status(room).Notes).Contains("no room for the staff"));
            Assert.IsFalse(StaffWishes.For(f, StaffJob.Cafe).Any(w => w.Contains("no space")));
        }

        [Test]
        public void CafeCounter_KeepsAWayIntoItsAisle_AtOneEnd()
        {
            var f = HallWithFloor();
            var sim = Sim(f);
            var room = ReachableHallRoom(f, sim);
            Label(f, room, RoomType.Cafe, _data.CafeCounter, sim);
            var c = room.Furniture.Items.First(i => i.Definition.roomRole == RoomRole.CafeCounter);
            var r = c.Rect;
            Assert.IsTrue(RoomLayout.AisleOpen(room, r, c.Rotation, c.Id));
            var ends = c.Rotation % 2 == 1
                ? new[] { new GridRect(r.x, r.y - 2, r.w, 2), new GridRect(r.x, r.YMax, r.w, 2) }
                : new[] { new GridRect(r.x - 2, r.y, 2, r.h), new GridRect(r.XMax, r.y, 2, r.h) };
            string refused = null;
            foreach (var e in ends) // fill both ways in with plants: the last one is refused
                for (int y = e.y; y < e.YMax; y++)
                    for (int x = e.x; x < e.XMax; x++)
                        if (!f.TryPlaceRoomItem(room.Id, _data.Plant, x, y, 0, sim.Ledger, out _, out string why)
                            && why != null && why.Contains("one end of the counter or desk")) refused = why;
            Assert.IsNotNull(refused, "furniture can't close the counter's last way in");
            Assert.IsTrue(RoomLayout.AisleOpen(room, r, c.Rotation, c.Id));
            Assert.AreEqual(0, RoomLayout.StaffSide(room, c));
        }

        [Test]
        public void StaffChair_BoxedInOnAllSides_SaysItCantBeReached()
        {
            var f = HallWithFloor();
            var sim = Sim(f);
            var room = ReachableHallRoom(f, sim);
            Assert.IsTrue(f.TrySetRoomPlate(room.Id, RoomType.StaffRoom, null, out string why), why);
            int top = room.Rect.h * 2 - 1;
            // In the north-west corner, its back to the north wall: walked up to from in front or from the east.
            Assert.IsTrue(f.TryPlaceRoomItem(room.Id, _data.StaffChair, 0, top, 2, sim.Ledger, out var chair, out why), why);
            string Notes() => string.Join("; ", f.HallRooms.Status(room).Notes);
            Assert.IsTrue(RoomLayout.Reachable(room, chair));
            StringAssert.DoesNotContain("can't be reached", Notes());
            Assert.IsTrue(f.TryPlaceRoomItem(room.Id, _data.Plant, 0, top - 1, 0, sim.Ledger, out _, out why), why); // in front
            Assert.IsTrue(RoomLayout.Reachable(room, chair), "still from the east");
            Assert.IsTrue(f.TryPlaceRoomItem(room.Id, _data.Plant, 1, top, 0, sim.Ledger, out _, out why), why);   // east side
            Assert.IsFalse(RoomLayout.Reachable(room, chair));
            StringAssert.Contains("A staff chair can't be reached", Notes());
            // KEEP-001: the seat's front and sides show red, the plants are named as what stands there.
            var seat = f.HallRooms.KeepFreeZones(room).Where(z => z.What == "staff seat").ToList();
            Assert.AreEqual(3, seat.Count, "front + both sides, all shown when none is free");
            Assert.IsTrue(seat.All(z => z.Blocked));
            Assert.AreEqual(2, seat.SelectMany(z => z.Blockers).Distinct().Count(), "the two plants");
        }

        [Test]
        public void CafeSeat_UnderAWallTv_IsStillUsable() // KI-129
        {
            var f = HallWithFloor();
            var sim = Sim(f);
            var room = ReachableHallRoom(f, sim);
            Assert.IsTrue(f.TrySetRoomPlate(room.Id, RoomType.Cafe, null, out string why), why);
            int w = room.Furniture.Width, d = room.Furniture.Depth;
            // A TV on the north wall, then a café table 1 m in front of it: the TV hangs over the table's north seat side.
            PlacedItem tv = null, table = null;
            for (int x = 0; x + 3 <= w && table == null; x++)
            {
                if (!f.TryPlaceRoomItem(room.Id, _data.Tv, x, d - 1, 2, sim.Ledger, out tv, out _)) continue;
                f.TryPlaceRoomItem(room.Id, _data.CafeTable, x, d - 5, 0, sim.Ledger, out table, out _);
            }
            Assert.IsNotNull(table, "a TV on the north wall with a café table 1 m in front of it");
            var north = new GridRect(table.Rect.x, table.Rect.YMax, table.Rect.w, 2);
            Assert.IsTrue(tv.Rect.Overlaps(north), "the TV hangs over the seat side");
            Assert.AreEqual(f.HallRooms.KeepFreeZones(room).Count(z => z.What == "café seat" && z.Blocked), RoomLayout.BlockedCafeSeats(room),
                "the note counts the same sides the floor shows red");
            Assert.IsFalse(f.HallRooms.KeepFreeZones(room).Any(z => z.What == "café seat" && z.Cells.Equals(north) && z.Blocked));
        }

        [Test]
        public void KeepFreeZones_ShowWhatIsFreeAndWhatIsBlocked()
        {
            var f = HallWithFloor();
            var sim = Sim(f);
            var room = ReachableHallRoom(f, sim);
            Label(f, room, RoomType.Cafe, _data.CafeCounter, sim);
            var zones = f.HallRooms.KeepFreeZones(room);
            Assert.IsTrue(zones.Any(z => z.What == "door" && !z.Blocked), "the room's door has its 1 m free");
            var way = zones.Where(z => z.What == "café counter way in").ToList();
            Assert.IsTrue(way.Count >= 1 && way.All(z => !z.Blocked), "an open aisle shows only its free way(s) in");
            var at = FreeSpot(f.HallRooms, room, _data.CafeTable);
            Assert.IsTrue(f.TryPlaceRoomItem(room.Id, _data.CafeTable, at.x, at.y, at.rot, sim.Ledger, out _, out string why), why);
            var seats = f.HallRooms.KeepFreeZones(room).Where(z => z.What == "café seat").ToList();
            Assert.AreEqual(4, seats.Count, "one patch per table side");
            Assert.AreEqual(RoomLayout.BlockedCafeSeats(room), seats.Count(z => z.Blocked), "red sides = the seats the note counts");
        }

        [Test]
        public void StaffTable_IsFourRestPlaces_AndAKitchenAddsFivePercent()
        {
            var f = HallWithFloor();
            var sim = Sim(f);
            var room = ReachableHallRoom(f, sim);
            Assert.IsTrue(f.TrySetRoomPlate(room.Id, RoomType.StaffRoom, null, out string why), why);
            StringAssert.Contains("Needs a staff chair or a staff table", string.Join("; ", f.HallRooms.Status(room).Problems));
            var at = FreeSpot(f.HallRooms, room, _data.StaffTable);
            Assert.IsTrue(f.TryPlaceRoomItem(room.Id, _data.StaffTable, at.x, at.y, at.rot, sim.Ledger, out _, out why), why);
            Assert.IsTrue(f.HallRooms.Status(room).Works, string.Join("; ", f.HallRooms.Status(room).Problems));
            Assert.AreEqual(4, f.HallRooms.Capacity(RoomType.StaffRoom), "a staff table's 4 chairs");
            var st = sim.Club.StaffSettings;
            Assert.AreEqual(1.10f, st.RoomBoost(f), 1e-5f);
            StringAssert.Contains("staff kitchen", StaffWishes.First(f, StaffJob.Cleaner));
            var spot = FreeSpot(f.HallRooms, room, _data.Kitchen);
            Assert.IsTrue(f.TryPlaceRoomItem(room.Id, _data.Kitchen, spot.x, spot.y, spot.rot, sim.Ledger, out _, out why), why);
            Assert.IsTrue(StaffSettings.StaffKitchen(f));
            Assert.AreEqual(1.15f, st.RoomBoost(f), 1e-5f);
            Assert.IsNull(StaffWishes.First(f, StaffJob.Cleaner), "nothing left to wish for");
            Assert.IsTrue(RoomSettings.ItemWorksIn(RoomRole.Kitchenette, RoomType.StaffRoom));
            Assert.IsFalse(RoomSettings.ItemWorksIn(RoomRole.Kitchenette, RoomType.Gym), "a kitchen does nothing in a gym");
        }

        // ---- STAFF-008/009: the reception set: cabinets at the wall, floor for the staff, the desk ----

        /// <summary>The set as sold now (2.5 x 2.0 m: cabinets, floor for the staff, desk) and the desk alone of older saves.</summary>
        static void GrownDesk(EquipmentDefinition desk)
        {
            var small = UnityEngine.Object.Instantiate(desk);
            small.id = "room.desk.small";
            small.footprint = new UnityEngine.Vector2Int(5, 2);
            small.staffAisle = UnityEngine.Vector2.zero;
            small.smaller = null;
            desk.footprint = new UnityEngine.Vector2Int(5, 4);
            desk.staffAisle = new UnityEngine.Vector2(0.25f, 1.2f);
            desk.smaller = small;
        }

        /// <summary>A reception on the plot like the user's (6 x 8 m), its items at the given cells, saved before STAFF-008 and loaded.</summary>
        Room LoadOldReception(int w, int h, params (EquipmentDefinition def, int x, int y, int rot)[] items) => LoadOldReception(w, h, null, items);

        RoomLayout _loaded; // the last one LoadOldReception made
        bool _aisleSave;    // STAFF-009: saved with the desk that had only floor behind it

        /// <summary>In both save formats (rectangles; drawn walls, what every club saves now): the desk ends up in the same place.</summary>
        Room LoadOldReception(int w, int h, OpeningSaveData[] doors, params (EquipmentDefinition def, int x, int y, int rot)[] items)
        {
            GrownDesk(_data.Desk);
            Room last = null;
            foreach (bool walls in new[] { false, true })
            {
                var data = new RoomsSaveData { designed = true, freeWalls = walls, hallDoors = true, nextRoomId = 2 };
                var s = new RoomSaveData { id = 1, type = "Room", purpose = "Reception", x = 2, y = 7, w = w, h = h, seedX = 2, seedY = 7, nextItemId = 20 };
                int id = 1;
                foreach (var i in items)
                    s.items.Add(new PlacedItemSaveData { id = id++, equipmentId = i.def.id, x = i.x, y = i.y, rotation = i.rot, condition = 80f, age = 9f, aisle = _aisleSave && i.def == _data.Desk });
                data.rooms.Add(s);
                if (doors != null) data.openings.AddRange(doors);
                if (walls)
                {
                    for (int x = 2; x < 2 + w; x++) foreach (int y in new[] { 7, 7 + h }) data.walls.Add(new WallSaveData { x = x, y = y, vertical = false });
                    for (int y = 7; y < 7 + h; y++) foreach (int x in new[] { 2, 2 + w }) data.walls.Add(new WallSaveData { x = x, y = y, vertical = true });
                }
                var layout = RoomLayout.WithStarterRooms(Plot, Settings);
                layout.Restore(data, new System.Collections.Generic.List<string>(), "test");
                var room = layout.Rooms.Single();
                Assert.AreEqual(items.Length, room.Furniture.Items.Count, "nothing is lost");
                if (doors != null) Assert.AreEqual(doors.Length, layout.Openings.Count());
                foreach (var i in room.Furniture.Items.Where(i => i.Definition.roomRole == RoomRole.ReceptionDesk)) Assert.IsFalse(layout.CoversDoor(room, i.Definition, i.X, i.Y, i.Rotation));
                if (last != null)
                    foreach (var i in room.Furniture.Items)
                    {
                        var o = last.Furniture.Find(i.Id);
                        Assert.AreEqual((o.Definition.id, o.X, o.Y, o.Rotation), (i.Definition.id, i.X, i.Y, i.Rotation));
                    }
                last = room; _loaded = layout;
            }
            _aisleSave = false; // one fixture object runs every test
            return last;
        }

        [TestCase(0, 0, 1), TestCase(3, 14, 2), TestCase(10, 3, 3), TestCase(3, 0, 0)]
        public void OldSave_DeskAtTheWall_GetsFloorBehindIt(int x, int y, int rot)
        {
            var room = LoadOldReception(6, 8, (_data.Desk, x, y, rot));
            var desk = room.Furniture.Items.Single();
            Assert.AreEqual("room.desk", desk.Definition.id);
            Assert.AreEqual(rot, desk.Rotation);
            Assert.AreEqual(0, RoomLayout.StaffSide(room, desk), "the receptionist stands behind the desk");
            Assert.IsTrue(RoomLayout.AisleOpen(room, desk.Rect, desk.Rotation, desk.Id));
            Assert.IsTrue(_loaded.AgainstWall(room, desk.Definition, desk.X, desk.Y, desk.Rotation), "the cabinets stand at the wall");
            Assert.AreEqual(80f, desk.Condition); Assert.AreEqual(9f, desk.Age);
        }

        [Test]
        public void OldSave_TheUsersReception_KeepsTheDeskInItsCorner()
        {
            var room = LoadOldReception(6, 8, (_data.Desk, 0, 0, 1), (_data.WaitingChairs, 0, 15, 2), (_data.WaitingChairs, 6, 15, 2), (_data.WaitingChairs, 11, 2, 3),
                (_data.Trophies, 0, 10, 1), (_data.Plant, 7, 0, 0), (_data.Plant, 9, 0, 0));
            var desk = room.Furniture.Find(1);
            Assert.AreEqual((0, 0, 1), (desk.X, desk.Y, desk.Rotation));
            Assert.AreEqual(0, RoomLayout.StaffSide(room, desk));
            Assert.AreEqual((7, 0), (room.Furniture.Find(6).X, room.Furniture.Find(6).Y), "nothing else moved");
        }

        [Test]
        public void OldSave_TheUsersReception_WithItsDoors()
        {
            // The door to the café right beside the desk and the street door in the same wall.
            var doors = new[]
            {
                new OpeningSaveData { id = 1, kind = "Door", x = 3, y = 7, vertical = false }, new OpeningSaveData { id = 2, kind = "StreetDoor", x = 2, y = 10, vertical = true },
            };
            var room = LoadOldReception(6, 8, doors, (_data.Desk, 0, 0, 1), (_data.WaitingChairs, 0, 15, 2), (_data.WaitingChairs, 6, 15, 2), (_data.WaitingChairs, 11, 2, 3),
                (_data.Trophies, 0, 10, 1), (_data.Plant, 7, 0, 0), (_data.Plant, 9, 0, 0));
            var desk = room.Furniture.Find(1);
            Assert.AreEqual("room.desk", desk.Definition.id);
            Assert.IsTrue(_loaded.AgainstWall(room, desk.Definition, desk.X, desk.Y, desk.Rotation), $"at a wall, not at {desk.X},{desk.Y} r{desk.Rotation}");
            Assert.AreEqual(0, RoomLayout.StaffSide(room, desk));
        }

        [TestCase(false), TestCase(true)]
        public void OldSave_DeskAwayFromTheWall_GoesToTheWallBehindIt(bool withFloorBehind)
        {
            _aisleSave = withFloorBehind; // STAFF-009: the desk of 2026-12-31 stood 1.2 m off the wall
            var desk = LoadOldReception(6, 8, (_data.Desk, 2, 4, 1)).Furniture.Items.Single();
            Assert.AreEqual(("room.desk", 0, 1), (desk.Definition.id, desk.X, desk.Rotation));
            Assert.AreEqual(80f, desk.Condition);
        }

        [Test]
        public void TheReceptionSet_PutInTheMiddleByThePlayer_StaysThere()
        {
            GrownDesk(_data.Desk);
            var layout = RoomLayout.WithStarterRooms(Plot, Settings);
            var room = layout.Rooms.First(r => r.Purpose == RoomType.Reception);
            var desk = room.Furniture.Items.Single(i => i.Definition == _data.Desk);
            foreach (var i in room.Furniture.Items.Where(i => i != desk).ToList()) room.Furniture.Remove(i.Id, out _);
            room.Furniture.Remove(desk.Id, out _);
            int px = -1, py = -1;
            for (int x = 1; x < 12 && px < 0; x++) for (int y = 1; y < 12 && px < 0; y++)
                if (layout.CheckItem(room, _data.Desk, x, y, 0) == PlacementError.None && !layout.AgainstWall(room, _data.Desk, x, y, 0)) { px = x; py = y; }
            Assert.GreaterOrEqual(px, 0, "a spot off the wall");
            Assert.IsTrue(room.Furniture.TryRestore(desk.Id, _data.Desk, px, py, 0, 0, out _));
            var copy = RoomLayout.WithStarterRooms(Plot, Settings);
            copy.Restore(layout.ToSaveData(), new System.Collections.Generic.List<string>(), "test");
            var again = copy.Find(room.Id).Furniture.Find(desk.Id);
            Assert.AreEqual((px, py, 0), (again.X, again.Y, again.Rotation));
        }

        [Test]
        public void OldSave_ReceptionTooSmallForTheAisle_KeepsTheOldDesk()
        {
            var room = LoadOldReception(3, 3, (_data.Desk, 0, 0, 0), (_data.Plant, 0, 5, 0));
            var desk = room.Furniture.Find(1);
            Assert.AreEqual("room.desk.small", desk.Definition.id);
            Assert.AreEqual((0, 0, 0), (desk.X, desk.Y, desk.Rotation));
            Assert.AreEqual(80f, desk.Condition);
            Assert.AreEqual(RoomRole.ReceptionDesk, desk.Definition.roomRole, "the reception still works");
        }

        [Test]
        public void OldSave_PlantsMakeRoomForTheDesk()
        {
            // 4 x 4 m, plants all along the desk's front and ends: only with them out of the way there is room.
            var room = LoadOldReception(4, 4, (_data.Desk, 0, 0, 0), (_data.Plant, 1, 3, 0), (_data.Plant, 3, 3, 0), (_data.Plant, 6, 1, 0), (_data.Plant, 2, 5, 0), (_data.Plant, 6, 4, 0));
            var desk = room.Furniture.Find(1);
            Assert.AreEqual("room.desk", desk.Definition.id);
            Assert.AreEqual(0, RoomLayout.StaffSide(room, desk));
        }

        [Test]
        public void GrownDesk_SavedAndLoaded_StaysPut()
        {
            GrownDesk(_data.Desk);
            var layout = RoomLayout.WithStarterRooms(Plot, Settings);
            var room = layout.Rooms.First(r => r.Purpose == RoomType.Reception);
            var desk = room.Furniture.Items.Single(i => i.Definition == _data.Desk);
            Assert.AreEqual(0, RoomLayout.StaffSide(room, desk), "a new club's desk has its floor too");
            var copy = RoomLayout.WithStarterRooms(Plot, Settings);
            copy.Restore(layout.ToSaveData(), new System.Collections.Generic.List<string>(), "test");
            var again = copy.Find(room.Id).Furniture.Find(desk.Id);
            Assert.AreEqual((desk.X, desk.Y, desk.Rotation, desk.Definition), (again.X, again.Y, again.Rotation, again.Definition));
        }

        /// <summary>KI-218: the desk in the hall door shut the reception and all behind it without a word.</summary>
        [Test]
        public void FurnitureInADoor_ShutsRooms_AndTheGameNamesThem()
        {
            var f = Hall();
            var sim = Sim(f);
            var shut = new List<Room>();
            Assert.IsFalse(f.ShutRooms(shut, out _)); Assert.IsNull(f.ShutText());
            var reception = Of(f, RoomType.Reception);
            var door = f.Rooms.Openings.First(o => o.IsDoor && f.Rooms.HallDoorRooms().Contains(reception) && f.Rooms.LeadsToHall(o));
            var zone = f.Rooms.ClearZone(reception, door);
            var desk = reception.Furniture.Items.First(i => i.Definition.roomRole == RoomRole.ReceptionDesk);
            foreach (var i in reception.Furniture.Items.Where(i => i != desk).ToList()) Assert.IsTrue(f.TrySellRoomItem(reception.Id, i.Id, sim.Ledger, out _));
            bool put = false;
            for (int rot = 0; rot < 4 && !put; rot++) for (int y = 0; y < 16 && !put; y++) for (int x = 0; x < 16 && !put; x++)
                put = desk.Definition.RectAt(x, y, rot).Overlaps(zone) && f.TryMoveRoomItem(reception.Id, desk.Id, x, y, rot, out _);
            Assert.IsTrue(put);
            Assert.IsTrue(f.Rooms.IsBlocked(door));
            Assert.IsTrue(f.ShutRooms(shut, out string problem));
            Assert.AreSame(reception, shut[0], "the room with the blocked door comes first");
            StringAssert.Contains(desk.Definition.displayName.ToLowerInvariant(), problem);
            StringAssert.StartsWith("Closed: Reception", f.ShutText());
            var clerk = sim.Club.Staff.Candidates.FirstOrDefault(c => c.Job == StaffJob.Reception);
            if (clerk != null && sim.TryHireStaff(clerk.Id, f, out _)) Assert.IsFalse(ClubTasks.List(sim, f).Any(x => x.Title.StartsWith("I've nowhere")), "the reception is there, only shut");
            var task = ClubTasks.List(sim, f).First();
            Assert.AreEqual(ClubTaskKind.Room, task.Kind, "at the top of the computer's list");
            Assert.AreEqual(reception.Id, task.Id); Assert.IsTrue(task.Elsewhere);
            Assert.AreSame(reception, ClubTasks.RoomFor(f, task));
            var de = new LocTable(UnityEngine.Resources.Load<UnityEngine.TextAsset>("Text/de").text);
            string g = de.Translate(f.ShutText());
            StringAssert.StartsWith("Geschlossen: Empfang", g); StringAssert.Contains("blockiert", g);
            Assert.AreEqual("Geschlossen: Empfang · Café", de.Translate("Closed: Reception · Café"));
            Assert.AreEqual("Rezeptionist · Im Shop unter Sitzplätze".Split('·')[1], de.Translate("Receptionist · In the shop under Seating").Split('·')[1]);
        }

        /// <summary>KI-226: mini tables in an unnamed room behind a blocked hall door: nobody played there and nobody said why.</summary>
        [Test]
        public void ShutTrainingRoom_IsNamed_AndSaysWhatToClear()
        {
            var f = HallWithFloor();
            var sim = Sim(f);
            var room = ReachableHallRoom(f, sim);
            var shut = new List<Room>();
            PlaceIn(f, f.HallRooms, room, _data.Mini, sim);
            Assert.IsTrue(room.InUse); Assert.IsFalse(room.HasPurpose);
            Assert.IsFalse(f.ShutRooms(shut, out _));
            int tables = f.Tables;
            var door = f.HallRooms.Openings.First(o => o.IsDoor && f.HallRooms.LeadsToHall(o));
            var zone = f.HallRooms.ClearZone(room, door);
            var table = room.Furniture.Items.First(i => i.Definition.isTable);
            bool put = false;
            for (int rot = 0; rot < 4 && !put; rot++) for (int y = 0; y < 8 && !put; y++) for (int x = 0; x < 8 && !put; x++)
                put = table.Definition.RectAt(x, y, rot).Overlaps(zone) && f.TryMoveRoomItem(room.Id, table.Id, x, y, rot, out _);
            Assert.IsTrue(put);
            Assert.AreEqual(tables - 1, f.Tables, "nobody trains in a shut room");
            Assert.IsTrue(f.ShutRooms(shut, out string problem));
            Assert.AreSame(room, shut[0]);
            StringAssert.StartsWith("Closed: Training room", f.ShutText());
            StringAssert.Contains("keep 1 m free", problem);
            var de = new LocTable(UnityEngine.Resources.Load<UnityEngine.TextAsset>("Text/de").text);
            StringAssert.StartsWith("Geschlossen: Trainingsraum", de.Translate(f.ShutText()));
            string far = de.Translate("No way in: its door is blocked by the playing space of the club table in the hall (keep 2 m free in front of it)");
            StringAssert.Contains("2 m davor", far); StringAssert.Contains("Spielfläche", far);
            Assert.AreEqual("1 Tisch ohne Platz", de.Translate("1 table without space"));
        }

        static ClubProblem Problem(ClubSimulation sim, FacilityState f, string key) => ClubProblems.Find(sim, f).FirstOrDefault(p => p.Key.StartsWith(key));

        /// <summary>WARN-001: every problem says what is wrong and how to put it right, in both languages.</summary>
        static void Complete(IEnumerable<ClubProblem> list)
        {
            var de = new LocTable(UnityEngine.Resources.Load<UnityEngine.TextAsset>("Text/de").text);
            var keys = new HashSet<string>();
            foreach (var p in list)
            {
                Assert.IsTrue(keys.Add(p.Key), "twice: " + p.Key);
                Assert.IsNotNull(p.Hall);
                foreach (var text in new[] { p.Title, p.What, p.Fix })
                {
                    Assert.IsFalse(string.IsNullOrEmpty(text), p.Key);
                    foreach (var line in text.Split('\n'))
                        if (line.Contains(" ") && !line.StartsWith("In the way: ")) Assert.AreNotEqual(line, de.Translate(line), "not in German");
                }
            }
        }

        /// <summary>WARN-001: a blocked hall door, all that stands in it, and the table that loses its space.</summary>
        [Test]
        public void Warnings_BlockedHallDoor_NameEverythingInTheWay()
        {
            var f = HallWithFloor();
            var sim = Sim(f);
            var room = ReachableHallRoom(f, sim);
            PlaceIn(f, f.HallRooms, room, _data.Mini, sim);
            Assert.IsNull(Problem(sim, f, "door:"));
            Assert.IsFalse(ClubProblems.Find(sim, f).Any(p => p.Room == room && p.Stops), "an open training room has no red sign");
            var door = f.HallRooms.Openings.First(o => o.IsDoor && f.HallRooms.LeadsToHall(o));
            var zone = f.HallRooms.ClearZone(room, door);
            var table = room.Furniture.Items.First(i => i.Definition.isTable);
            bool put = false;
            for (int rot = 0; rot < 4 && !put; rot++) for (int y = 0; y < 8 && !put; y++) for (int x = 0; x < 8 && !put; x++)
                put = table.Definition.RectAt(x, y, rot).Overlaps(zone) && f.TryMoveRoomItem(room.Id, table.Id, x, y, rot, out _);
            Assert.IsTrue(put);
            var p1 = Problem(sim, f, "door:");
            Assert.IsNotNull(p1); Assert.IsTrue(p1.Stops); Assert.AreSame(room, p1.Room); Assert.AreSame(door, p1.Door);
            Assert.AreEqual("Closed: Training room", p1.Title);
            StringAssert.Contains(table.Definition.displayName, p1.What);
            Assert.AreEqual(ProblemFix.Rooms, p1.Action);
            Complete(ClubProblems.Find(sim, f));
        }

        /// <summary>WARN-001: worn tables, missing nets and balls, an unnamed room, furniture without effect.</summary>
        [Test]
        public void Warnings_CoverEquipmentRoomsAndSupplies()
        {
            var f = HallWithFloor();
            var sim = Sim(f);
            var tables = f.Layout.Items.Where(i => i.Definition.isTable).ToList();
            tables[0].Condition = 10f; tables[1].Net = 0f;
            var worn = Problem(sim, f, $"item:{f.Id}:0:{tables[0].Id}:worn"); Assert.IsTrue(worn.Stops); Assert.AreSame(tables[0], worn.Item);
            var net = Problem(sim, f, $"item:{f.Id}:0:{tables[1].Id}:worn"); StringAssert.Contains("net", net.What); Assert.AreEqual(ProblemFix.HallPanel, net.Action);
            tables[0].Condition = 100f; tables[1].Net = 100f;
            Assert.IsNull(Problem(sim, f, "item:"));

            var room = ReachableHallRoom(f, sim);
            var unnamed = Problem(sim, f, $"room:{f.Id}:{room.Id}:needs");
            Assert.IsFalse(unnamed.Stops, "an empty room only wants a purpose");
            f.HallRooms.SetPurpose(room, RoomType.Gym, null);
            unnamed = Problem(sim, f, $"room:{f.Id}:{room.Id}:needs");
            Assert.IsTrue(unnamed == null || unnamed.Stops, "a gym without machines is not in use");
            Complete(ClubProblems.Find(sim, f));

            // What only the floor knows.
            Complete(new[] { ClubProblems.CutOff(f, null, tables[0]), ClubProblems.RoomCutOff(f, room) });
            Assert.AreEqual(ProblemFix.EditHall, ClubProblems.CutOff(f, null, tables[0]).Action);
        }

        /// <summary>KI-219: no shipped item lands under Decor only because nobody gave it a tab.</summary>
        [Test]
        public void ShippedShop_StaffFurnitureIsWhereOneLooksForIt()
        {
            var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<EquipmentCatalog>("Assets/Trainoro/Data/EquipmentCatalog.asset");
            ShopGroup Tab(string id) => ShopCatalog.GroupOf(catalog.Find(id));
            Assert.AreEqual(ShopGroup.Seating, Tab("room.staffchair"));
            Assert.AreEqual(ShopGroup.Seating, Tab("room.stafftable"));
            Assert.AreEqual(ShopGroup.ClubRooms, Tab("room.worktable.paper"));
            Assert.AreEqual(ShopGroup.ClubRooms, Tab("room.worktable.screen"));
            Assert.AreEqual(ShopGroup.ClubRooms, Tab("room.kitchenette"));
            var decor = new[] { RoomRole.None, RoomRole.TrophyCabinet, RoomRole.NoticeBoard, RoomRole.Plant, RoomRole.TvScreen, RoomRole.InfoScreen, RoomRole.CrownDecor, RoomRole.LedWall, RoomRole.ChampionsWall };
            foreach (RoomRole role in System.Enum.GetValues(typeof(RoomRole)))
            {
                var d = UnityEngine.ScriptableObject.CreateInstance<EquipmentDefinition>();
                d.id = "x"; d.roomRole = role;
                if (!decor.Contains(role)) Assert.AreNotEqual(ShopGroup.Decor, ShopCatalog.GroupOf(d), $"{role} needs a shop tab");
                UnityEngine.Object.DestroyImmediate(d);
            }
        }

        [Test]
        public void ShippedDesk_HasItsAisle_AndTheSmallOneIsNotSold()
        {
            var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<EquipmentCatalog>("Assets/Trainoro/Data/EquipmentCatalog.asset");
            var desk = catalog.Find("room.desk");
            Assert.AreEqual(1.2f, desk.staffAisle.y, 1e-4f); Assert.AreEqual(0.25f, desk.staffAisle.x, 1e-4f, "cabinets at the back");
            Assert.Greater(desk.heightRange.y, 1.9f, "with the cabinet wall");
            Assert.AreEqual(4, desk.footprint.y);
            Assert.IsNotNull(desk.smaller); Assert.IsNotNull(desk.smaller.prefab);
            Assert.AreSame(desk.smaller, catalog.Find("room.desk.small"));
            CollectionAssert.DoesNotContain(catalog.items, desk.smaller);
            Assert.AreEqual(desk.price, desk.smaller.price);
            Assert.AreEqual(0.6f, desk.prefab.transform.GetChild(0).localPosition.z, 1e-3f, "the desk part starts where the aisle ends");
        }

        [Test]
        public void OldSave_ACounterThatGrew_IsMovedToFit_NotDropped()
        {
            // An old café counter (1.0 m deep, no aisle) with its back to the room's north wall.
            _data.CafeCounter.footprint = new UnityEngine.Vector2Int(4, 2);
            _data.CafeCounter.staffAisle = UnityEngine.Vector2.zero;
            var f = HallWithFloor();
            var sim = Sim(f);
            var room = ReachableHallRoom(f, sim);
            Assert.IsTrue(f.TrySetRoomPlate(room.Id, RoomType.Cafe, null, out string why), why);
            int top = room.Rect.h * 2 - 2;
            Assert.IsTrue(f.TryPlaceRoomItem(room.Id, _data.CafeCounter, 2, top, 2, sim.Ledger, out _, out why), why);
            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out string error), error);

            _data.CafeCounter.footprint = new UnityEngine.Vector2Int(4, 4); // the STAFF-004 counter
            _data.CafeCounter.staffAisle = new UnityEngine.Vector2(0.25f, 1.30f);
            var copy = HallWithFloor();
            var copySim = new ClubSimulation(0, _data.Find, new ClubSettings(), 5u);
            copySim.AddFacility(copy);
            var warnings = copySim.Restore(data);
            var loaded = copy.HallRooms.Find(room.Id);
            var counter = loaded.Furniture.Items.SingleOrDefault(i => i.Definition.roomRole == RoomRole.CafeCounter);
            Assert.IsNotNull(counter, string.Join("; ", warnings));
            Assert.AreEqual(2, counter.Rotation);
            Assert.AreEqual(top - 2, counter.Y, "two cells further in: the back stays at the wall");
            Assert.IsTrue(warnings.Any(w => w.Contains("moved a little")), string.Join("; ", warnings));
        }

        // ---------------------------------------------------------------- KI-153: undo keeps a paid replacement

        [Test]
        public void Ki153_UndoingAnotherItem_KeepsAReplacedRoomItemNew()
        {
            var f = Hall();
            var sim = Sim(f);
            var room = Box(f, sim.Ledger, 4, 14, 6, 6);
            Finish(sim, room);
            Assert.IsTrue(f.TrySetRoomPlate(room.Id, RoomType.Changing, null, out string why), why);
            Assert.IsTrue(f.TryPlaceRoomItem(room.Id, _data.Locker, 1, 1, 0, sim.Ledger, out var old, out why), why);
            old.Condition = 20f; old.Age = 500f;
            var before = f.CaptureLayout();
            Assert.IsTrue(f.TryPlaceRoomItem(room.Id, _data.Locker, 6, 1, 0, sim.Ledger, out var added, out why), why);
            Assert.IsTrue(f.TryReplace(old, sim.Ledger, out why), why);
            f.RestoreLayout(before, null);
            var items = f.FindRoom(room.Id).Furniture;
            Assert.IsNull(items.Find(added.Id), "undone");
            Assert.AreEqual(100f, items.Find(old.Id).Condition);
            Assert.AreEqual(0f, items.Find(old.Id).Age);
        }

        // ---------------------------------------------------------------- KI-168: undo keeps the building progress

        [Test]
        public void Ki168_UndoAndRedo_KeepTheBuildingDaysThatPassed()
        {
            var f = Hall();
            var sim = Sim(f);
            var h = new EditHistory();
            h.Begin(f, sim.Ledger, _data.Find);
            int id = Box(f, sim.Ledger, 4, 14, 4, 4).Id; h.Flush();   // built while editing
            Assert.IsFalse(f.FindRoom(id).IsBuilt);
            Box(f, sim.Ledger, 10, 14, 4, 4); h.Flush();              // a second room, undone later
            int steps = h.UndoCount;
            for (int i = 0; i < 60 && !f.FindRoom(id).IsBuilt; i++) { sim.AdvanceDay(); h.Flush(); }
            Assert.AreEqual(steps, h.UndoCount, "days are not steps");
            Assert.IsTrue(f.FindRoom(id).IsBuilt);

            Assert.IsTrue(h.Undo(out _, out string why), why);
            Assert.AreNotEqual(new GridRect(10, 14, 4, 4), f.Rooms.RoomAt(10, 14)?.Rect, "the second room is gone");
            Assert.IsTrue(f.FindRoom(id).IsBuilt, "the first room stays finished");
            Assert.IsTrue(h.Redo(out _, out why), why);
            Assert.IsTrue(f.FindRoom(id).IsBuilt, "and after redo");
            Assert.AreEqual(new GridRect(10, 14, 4, 4), f.Rooms.RoomAt(10, 14).Rect);
            Assert.IsTrue(f.Rooms.RoomAt(10, 14).IsBuilt, "the second one was finished too");
            h.End();
        }

        [Test]
        public void Ki168_ARoomThatIsUndone_IsNotBuiltWhileItIsGone()
        {
            var f = Hall();
            var sim = Sim(f);
            var h = new EditHistory();
            h.Begin(f, sim.Ledger, _data.Find);
            int days = Box(f, sim.Ledger, 4, 14, 4, 4).DaysLeft; h.Flush();
            Assert.Greater(days, 0);
            Assert.IsTrue(h.Undo(out _, out string why), why);
            for (int i = 0; i < days + 1; i++) { sim.AdvanceDay(); h.Flush(); }
            Assert.IsTrue(h.Redo(out _, out why), why);
            Assert.AreEqual(days, f.Rooms.RoomAt(4, 14).DaysLeft);
            h.End();
        }

        // ---------------------------------------------------------------- KI-065: hall equipment opens / closes a room

        [Test]
        public void Ki065_EquipmentMovedFromADoor_ShowsInTheHallStampAndTheWorkingRooms()
        {
            var f = HallWithFloor();
            var sim = Sim(f);
            var room = Box(f, sim.Ledger, 8, 6, 4, 4, true);
            Finish(sim, room);
            room = f.HallRooms.Find(room.Id);
            Assert.IsTrue(f.Layout.TryPlace(_data.Bench, 25, 13, 1, out var bench, out var e), e.ToString());
            Assert.IsTrue(f.TryPlaceOpening(OpeningKind.HallDoor, 12, 7, true, sim.Ledger, out var door, out string why, true), why);
            Assert.IsTrue(f.TrySetRoomPlate(room.Id, RoomType.Changing, null, out why), why);
            Assert.IsTrue(f.TryPlaceRoomItem(room.Id, _data.Locker, 2, 7, 2, sim.Ledger, out _, out why), why);
            Assert.IsTrue(f.HallRooms.IsBlocked(door), "the bench stands in front of its only door");
            var working = new List<int>();
            f.WorkingRooms(working);
            CollectionAssert.DoesNotContain(working, room.Id);
            int plotRooms = working.Count;
            Assert.Greater(plotRooms, 0, "the plot's starter rooms work");

            int stamp = f.HallStamp, roomChanges = 0;
            f.HallRooms.Changed += () => roomChanges++;
            Assert.IsTrue(f.Layout.Remove(bench.Id, out _));
            Assert.AreEqual(0, roomChanges, "no room changed: only the hall stamp tells");
            Assert.AreNotEqual(stamp, f.HallStamp);
            f.WorkingRooms(working);
            CollectionAssert.Contains(working, room.Id);
            Assert.AreEqual(plotRooms + 1, working.Count);
        }

        // ---------------------------------------------------------------- KI-097: a line of barriers in a tournament hall

        [Test]
        public void Ki097_BarrierLine_InAnEmptyTournamentHallOnThePlot_FitsWhole()
        {
            var f = Hall();
            var sim = Sim(f);
            var room = Box(f, sim.Ledger, 4, 14, 6, 6); // west of the changing room: 12 × 12 furniture cells
            Finish(sim, room);
            room = f.FindRoom(room.Id);
            Assert.IsTrue(f.TrySetRoomPlate(room.Id, RoomType.TournamentHall, null, out string why), why);
            foreach (var def in new[] { _data.Barrier, _data.CourtBarrier }) // both looks (BUILD-010), as RoomsUI lays them
            {
                int y = def == _data.Barrier ? 4 : 8;
                var cells = BarrierLine.Segments(new UnityEngine.Vector2Int(1, y), new UnityEngine.Vector2Int(10, y), def.FootprintFor(0), out int rot, 32);
                Assert.Greater(cells.Count, 1, "a real line");
                foreach (var c in cells)
                    Assert.IsTrue(f.TryPlaceRoomItem(room.Id, def, c.x, c.y, rot, sim.Ledger, out _, out why), $"{def.id} at {c.x},{c.y}: {why}");
            }
            Assert.IsFalse(f.TryPlaceRoomItem(room.Id, _data.Barrier, 0, 4, 0, sim.Ledger, out _, out why), "taken now");
            Assert.IsNotNull(why, "the line tool shows why nothing fitted");
        }

        [Test]
        public void Ki170_StarterRooms_OfEveryHall_KeepTheirFloorFree()
        {
            var def = UnityEditor.AssetDatabase.LoadAssetAtPath<FacilityDefinition>("Assets/Trainoro/Data/TrainingHallDefinition.asset");
            var sites = UnityEditor.AssetDatabase.LoadAssetAtPath<HallSiteCatalog>("Assets/Trainoro/Data/HallSites.asset");
            var log = new System.Text.StringBuilder();
            void Check(string name, RoomLayout l)
            {
                foreach (var r in l.Rooms)
                {
                    log.AppendLine($"{name} {r.Purpose} {r.Rect.w}x{r.Rect.h}: blocked {l.BlockedZoneCount(r)}, " + string.Join(" ", r.Furniture.Items.GroupBy(i => i.Definition.id).Select(g => g.Key + " " + g.Count())));
                    foreach (var z in l.KeepFreeZones(r)) if (z.Blocked) log.AppendLine("   BLOCKED " + z.What);
                }
            }
            // The first hall stands in the scene; its plot is measured there.
            var home = new RoomPlot { width = 16, depth = 21, hallY0 = 6, hallY1 = 20, doorY0 = 12, doorY1 = 14, streetSide = PlotSide.West, starterDepth = 6, hallCellShift = -12 };
            Check("home", RoomLayout.WithStarterRooms(home, def.rooms));
            foreach (var s in sites.sites) if (s.hasRoomPlot && s.roomPlot.IsValid) Check(s.localityId + " " + s.size, RoomLayout.WithStarterRooms(s.Plot, def.rooms));
            TestContext.WriteLine(log.ToString());
            StringAssert.DoesNotContain("BLOCKED", log.ToString());
        }
}
}
