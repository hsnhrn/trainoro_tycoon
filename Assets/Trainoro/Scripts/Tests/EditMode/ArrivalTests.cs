using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>LIFE-001: the ways from the street to the entrance.</summary>
    public class ArrivalTests
    {
        static IEnumerable<string> Places() => ArrivalRoutes.Keys;

        [Test]
        public void EveryPlaceHasRoutes() => Assert.AreEqual(12, ArrivalRoutes.Keys.Count());

        [TestCaseSource(nameof(Places))]
        public void CarsAndWalkers_HaveAWay_AndBaysDontOverlap(string key)
        {
            var r = ArrivalRoutes.ByKey(key);
            Assert.GreaterOrEqual(r.Bays.Count, 2); Assert.GreaterOrEqual(r.Foot.Count, 2);
            foreach (var f in r.Foot) Assert.Greater(f[0].magnitude, 50f, "they come from the edge of the place");
            for (int i = 0; i < r.Bays.Count; i++)
            {
                var b = r.Bays[i];
                Assert.GreaterOrEqual(b.walk.Length, 1);
                Assert.Greater(b.come[0].magnitude, 50f); Assert.Greater(b.go[b.go.Length - 1].magnitude, 50f);
                Assert.Less(Vector2.Distance(b.come[b.come.Length - 1], b.at), 8f, "ends in front of the bay");
                for (int k = 0; k < i; k++) Assert.Greater(Vector2.Distance(b.at, r.Bays[k].at), 2.4f);
            }
        }

        static readonly Rect Area = Rect.MinMaxRect(-30f, -16f, 15f, 16f);

        [Test]
        public void WayToDoor_GoesRoundTheRooms()
        {
            var hall = Rect.MinMaxRect(-11f, -7f, 11f, 7f);
            var reception = Rect.MinMaxRect(-17f, -7f, -11f, 1f);
            var cafe = Rect.MinMaxRect(-26f, 3f, -17f, 9f); // beside the forecourt
            var solid = new List<Rect> { hall, reception, cafe };
            var way = new WayToDoor(Area, solid, new Vector2(-20f, -3f));
            foreach (var start in new[] { new Vector2(-28f, 12f), new Vector2(5f, -14f), new Vector2(-29f, -3f), new Vector2(12f, 14f) })
            {
                var path = way.From(start);
                Assert.IsNotNull(path, start.ToString());
                Assert.AreEqual(new Vector2(-20f, -3f), path[path.Count - 1]);
                for (int i = 1; i < path.Count; i++)
                    for (float t = 0f; t <= 1f; t += 0.02f)
                        foreach (var s in solid) Assert.IsFalse(s.Contains(Vector2.Lerp(path[i - 1], path[i], t)), $"through a building from {start}");
            }
            Assert.AreEqual(2, way.From(new Vector2(-29f, -3f)).Count, "straight when nothing is in the way");
        }

        [Test]
        public void WayToDoor_NoWay_WhenTheDoorIsBuiltIn()
        {
            var solid = new List<Rect> { Rect.MinMaxRect(-25f, -8f, -24f, 2f), Rect.MinMaxRect(-25f, 1f, -11f, 2f), Rect.MinMaxRect(-25f, -8f, -11f, -7f), Rect.MinMaxRect(-17f, -8f, -11f, 2f) };
            Assert.IsNull(new WayToDoor(Area, solid, new Vector2(-20f, -3f)).From(new Vector2(-29f, -3f)));
        }

        [Test]
        public void OutOfTheCar_NeverThroughIt()
        {
            foreach (float yaw in new[] { 0f, 90f, 180f, 270f })
                foreach (float side in new[] { -1f, 1f })
                    for (int a = 0; a < 360; a += 15)
                    {
                        var next = new Vector2(Mathf.Sin(a * Mathf.Deg2Rad), Mathf.Cos(a * Mathf.Deg2Rad)) * 5f;
                        var path = new List<Vector2>();
                        ArrivalRoutes.RoundTheCar(path, Vector2.zero, yaw, side, next);
                        path.Add(next);
                        for (int i = 1; i < path.Count; i++)
                            for (float t = 0f; t <= 1f; t += 0.05f)
                            {
                                var p = Vector2.Lerp(path[i - 1], path[i], t);
                                var local = Quaternion.Euler(0f, -yaw, 0f) * new Vector3(p.x, 0f, p.y);
                                Assert.IsFalse(Mathf.Abs(local.x) < 0.85f && Mathf.Abs(local.z) < 2.1f, $"yaw {yaw} side {side} to {a}°: {local}");
                            }
                    }
        }
    }
}
