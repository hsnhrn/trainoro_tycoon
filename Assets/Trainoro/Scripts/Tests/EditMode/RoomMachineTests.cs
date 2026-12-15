using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>ART-014: the gym machines' moving parts are split off before the room's furniture is merged.</summary>
    public class RoomMachineTests
    {
        static GameObject Make(string key)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Trainoro/Prefabs/Rooms/{key}.prefab");
            if (prefab == null) Assert.Ignore($"{key} prefab not built (Trainoro → Rooms → Build Room Kit)");
            return Object.Instantiate(prefab);
        }

        [TestCase("ExerciseBike", "ExerciseBike_Crank")]
        [TestCase("Rower", "Rower_Seat")]
        [TestCase("Rower", "Rower_Handle")]
        [TestCase("WeightBench", "WeightBench_Bar")]
        [TestCase("Treadmill", "Treadmill_Belt")]
        public void Split_MovesThePartOutOfTheMergedFurniture(string key, string part)
        {
            var inst = Make(key);
            var parent = new GameObject("room");
            try
            {
                var at = inst.transform.GetChild(0).Find(part).position;
                var m = RoomMachine.Split(inst, parent.transform);
                Assert.IsNotNull(m);
                Assert.IsNull(inst.transform.GetChild(0).Find(part), "left in the merged furniture");
                var moved = m.transform.Find(part);
                Assert.IsNotNull(moved);
                Assert.Less((moved.position - at).magnitude, 0.001f, "stays where it was");
                Assert.Greater(moved.GetComponentsInChildren<MeshRenderer>().Length, 0);
                Assert.Greater(m.CycleSeconds, 0.5f);
            }
            finally { Object.DestroyImmediate(inst); Object.DestroyImmediate(parent); }
        }

        [Test]
        public void Split_IgnoresItemsWithoutMovingParts()
        {
            var inst = Make("CafeTable");
            try { Assert.IsNull(RoomMachine.Split(inst, null)); }
            finally { Object.DestroyImmediate(inst); }
        }

        [Test]
        public void EveryGymMachine_HasAnActivity()
        {
            foreach (var id in new[] { "room.bike", "room.treadmill", "room.rower", "room.weightbench", "room.dumbbells", "room.computer", "room.physiobed" })
            {
                Assert.IsTrue(RoomActivities.For(id, out var u), id);
                Assert.AreNotEqual(0, u.state, id);
            }
            Assert.IsFalse(RoomActivities.For("room.gymmat", out _));
        }

        [Test]
        public void CafeReach_IsFullAtPickUpAndPutDown_AndOffAtTheMouthAndLap()
        {
            Assert.AreEqual(1f, RoomActivities.ReachWeight(RoomActivities.CupFrom), 1e-4f);
            Assert.AreEqual(1f, RoomActivities.ReachWeight(RoomActivities.CupTo), 1e-4f);
            Assert.AreEqual(0f, RoomActivities.ReachWeight(0.47f), 1e-4f); // sipping
            Assert.AreEqual(0f, RoomActivities.ReachWeight(0.95f), 1e-4f); // hand on the lap
            Assert.AreEqual(0f, RoomActivities.ReachWeight(-1f), 1e-4f);   // clip not playing
            Assert.Greater(RoomActivities.ReachWeight(RoomActivities.CupFrom - 0.03f), 0.2f); // reaching in
        }
    }
}
