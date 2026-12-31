using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>KI-215: a tap on a wall finds that wall, whatever floor lies behind it.</summary>
    public class WallPickerTests
    {
        TestData _data;
        FacilityState _f;
        List<WallPicker.Zone> _zones;
        static readonly WallPicker.Heights Heights = new WallPicker.Heights { partition = 2.6f, stub = 1.2f, hall = 6f };

        /// <summary>A 12 × 5 m plot south of the hall with a 6 × 5 m room in its west corner, against the hall's wall (z = 0).</summary>
        [SetUp]
        public void SetUp()
        {
            _data = new TestData();
            _f = _data.Facility(3, 20, 3);
            var plot = new RoomPlot { width = 12, depth = 5, side = PlotSide.South, hallY0 = 0, hallY1 = 12, doorY0 = 0, doorY1 = 2, streetSide = PlotSide.South };
            _f.AttachRooms(new RoomLayout(plot, _data.Hall.rooms));
            var ledger = new Ledger(100000);
            foreach (var r in new[] { (0, 0, 6, 0), (0, 0, 0, 5), (6, 0, 6, 5) })
                Assert.IsTrue(_f.TryApplyWalls(_f.PlanWalls(r.Item1, r.Item2, r.Item3, r.Item4, false, false), false, ledger, out string why), why);
            Assert.AreEqual(1, _f.Rooms.Rooms.Count());
            _zones = new List<WallPicker.Zone> { new WallPicker.Zone { layout = _f.Rooms, origin = new Vector2(0f, -5f), hallWall = 0.4f } };
        }

        [TearDown] public void TearDown() => _data.Dispose();

        bool Tap(Vector3 eye, Vector3 seen, out Vector3 at, float slack = 0f) =>
            WallPicker.First(new Ray(eye, (seen - eye).normalized), _zones, Heights, slack, out _, out at);

        [Test]
        public void HallWallBehindARoom_IsFoundAtAnyHeight_FromBothSides()
        {
            foreach (float h in new[] { 0.1f, 1f, 2.2f })
            {
                Assert.IsTrue(Tap(new Vector3(3f, 12f, -14f), new Vector3(3.5f, h, 0f), out var at), $"from the room, {h} m");
                Assert.AreEqual(0f, at.z, 1e-3f, $"from the room, {h} m");
                Assert.AreEqual(3.5f, at.x, 0.05f);
                Assert.IsTrue(Tap(new Vector3(3f, 12f, 14f), new Vector3(3.5f, h, 0.4f), out at), $"from the hall, {h} m");
                Assert.AreEqual(0f, at.z, 1e-3f, $"from the hall, {h} m");
            }
        }

        [Test]
        public void OuterWallCutLowNearTheCamera_LetsTheTapThrough()
        {
            var eye = new Vector3(3f, 6f, -14f);
            Assert.IsTrue(Tap(eye, new Vector3(3.5f, 1f, -5.25f), out var at)); // on the stub
            Assert.AreEqual(-5f, at.z, 1e-3f);
            Assert.IsTrue(Tap(eye, new Vector3(3.5f, 0.2f, 0f), out at)); // just over it (at 2.3 m): the wall behind
            Assert.AreEqual(0f, at.z, 1e-3f);
        }

        [Test]
        public void BesideAWall_CountsOnlyWithSlack()
        {
            var eye = new Vector3(9f, 12f, -10f);
            var floor = new Vector3(6.25f, 0f, -2.5f); // just east of the room's wall at x = 6, seen from the east
            Assert.IsTrue(Tap(eye, floor, out var at, 0.3f));
            Assert.AreEqual(6f, at.x, 1e-3f);
            Assert.IsFalse(Tap(new Vector3(9f, 12f, -10f), new Vector3(9f, 0f, -3f), out _, 0.3f));
        }
    }
}
