using System.Collections.Generic;
using NUnit.Framework;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>KI-098: can people walk from a room's door to its stand, past court barriers?</summary>
    public class RoomWalkTests
    {
        static EquipmentDefinition Def(string id, int w, int d, EquipmentCategory cat, RoomRole role)
        {
            var e = ScriptableObject.CreateInstance<EquipmentDefinition>();
            e.id = id; e.displayName = id; e.footprint = new Vector2Int(w, d); e.category = cat; e.roomRole = role;
            return e;
        }

        static readonly EquipmentDefinition Barrier = Def("room.barrier", 4, 1, EquipmentCategory.Separator, RoomRole.CourtBarrier);
        static readonly EquipmentDefinition Stand = Def("room.stand", 4, 2, EquipmentCategory.Room, RoomRole.SpectatorStand);

        /// <summary>A w × d m room, door zone on its west wall (cells x 0–1, y 2–5), a stand against the east wall facing
        /// west, and a line of barriers (turned to run north–south) at cell x = 4 starting at each of <paramref name="ys"/>.</summary>
        static (RoomWalk walk, PlacedItem stand) Hall(int w, int d, params int[] ys)
        {
            var room = new Room(1, RoomType.Room, new GridRect(0, 0, w, d), 0, 0);
            foreach (int y in ys)
                Assert.IsTrue(room.Furniture.TryPlace(Barrier, 4, y, 1, out _, out var e), $"barrier at y {y}: {e}");
            Assert.IsTrue(room.Furniture.TryPlace(Stand, w * 2 - 2, 4, 3, out var stand, out var se), "stand: " + se);
            return (new RoomWalk(room, new List<GridRect> { new GridRect(0, 2, 2, 4) }), stand);
        }

        [Test]
        public void BarriersEndToEnd_WallToWall_NobodyGetsThrough()
        {
            var (walk, stand) = Hall(6, 6, 0, 4, 8); // 0–2, 2–4, 4–6 m: touching
            Assert.IsFalse(walk.ReachesFront(stand, 0.8f), "joints in a line are no way through");
            Assert.IsTrue(walk.ReachesAny(0.5f, 1f, 1.5f, 3f), "the door side is walkable");
        }

        [Test]
        public void AHalfMetreGap_InTheLine_OrToTheWall_IsAWayThrough()
        {
            var (walk, stand) = Hall(6, 7, 0, 5, 9); // 0–2 m, gap 2–2.5, 2.5–4.5, 4.5–6.5, gap to the wall 6.5–7
            Assert.IsTrue(walk.ReachesFront(stand, 0.8f), "½ m gap between barriers");

            var (walk2, stand2) = Hall(6, 7, 1, 5, 9); // gap to the south wall 0–0.5, joints at 2.5 and 4.5, gap 6.5–7 to the north wall
            Assert.IsTrue(walk2.ReachesFront(stand2, 0.8f), "½ m gap to a wall");
        }

        [Test]
        public void SolidShapes_MatchTheView()
        {
            Assert.IsTrue(RoomWalk.IsBarrier(Barrier));
            Assert.IsTrue(RoomWalk.Solid(Stand));
            var mat = Def("room.doormat", 2, 1, EquipmentCategory.Room, RoomRole.DoorMat);
            Assert.IsFalse(RoomWalk.Solid(mat), "people walk over mats");
        }
    }
}
