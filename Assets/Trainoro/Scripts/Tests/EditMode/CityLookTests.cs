using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Trainoro.Simulation;
using UnityEditor;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>CITY-001: the new look changes surfaces, never sizes: openings, model sizes and room for the rooms stay as they were.</summary>
    public class CityLookTests
    {
        const string Models = "Assets/Trainoro/Art/Models/";
        GameObject _root;
        Material _city, _front;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("CityLookTests");
            _city = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "City" };
            _front = new Material(_city) { name = "Front" };
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var f in _root.GetComponentsInChildren<MeshFilter>()) UnityEngine.Object.DestroyImmediate(f.sharedMesh);
            UnityEngine.Object.DestroyImmediate(_root);
            UnityEngine.Object.DestroyImmediate(_city);
            UnityEngine.Object.DestroyImmediate(_front);
        }

        Mesh Saved(RoomMeshes m) => m.Save(_root.transform, "T").Single().GetComponent<MeshFilter>().sharedMesh;

        [Test]
        public void RoundDoorRing_LeavesTheDoorwayFree()
        {
            // As at a hall door: 1.8 m wide, 2.56 m high, in a wall 0.35 m thick.
            var m = new RoomMeshes().City(_city, null, null, null, 1f);
            m.RoundFrame(_city, (s, y, o) => new Vector3(s, y, o), -0.9f, 0.9f, 0f, 2.56f, 0.05f, 0.2f, 0.45f, -0.07f, 0.36f, CityColour.Orange, CityColour.Glow, true, 7);
            var v = Saved(m).vertices;
            Assert.IsNotEmpty(v);
            foreach (var p in v)
            {
                Assert.GreaterOrEqual(p.y, -0.001f, "nothing under the floor");
                Assert.LessOrEqual(Mathf.Abs(p.x), 1.101f);
                Assert.LessOrEqual(p.y, 2.761f);
                if (p.y < 2.0f) Assert.GreaterOrEqual(Mathf.Abs(p.x), 0.849f, "people walk through here: " + p);
            }
        }

        [Test]
        public void RoundWindowFrame_FillsItsHoleExactly_AndFacesBothWays()
        {
            var m = new RoomMeshes().City(_city, null, null, null, 1f);
            m.RoundFrame(_city, (s, y, o) => new Vector3(s, y, o), 1f, 3f, 1.2f, 4f, 0.07f, 0f, 0.42f, 0.1f, 0.2f, CityColour.White, CityColour.Orange);
            var mesh = Saved(m);
            var b = mesh.bounds;
            Assert.AreEqual(1f, b.min.x, 1e-3f); Assert.AreEqual(3f, b.max.x, 1e-3f);
            Assert.AreEqual(1.2f, b.min.y, 1e-3f); Assert.AreEqual(4f, b.max.y, 1e-3f);
            // Each triangle is wound the way its normal says; both sides are there.
            var v = mesh.vertices; var n = mesh.normals; var t = mesh.triangles;
            for (int i = 0; i < t.Length; i += 3)
                Assert.Greater(Vector3.Dot(Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]), n[t[i]]), 0f);
            Assert.IsTrue(n.Any(x => x.z < -0.9f) && n.Any(x => x.z > 0.9f));
            // The opening's middle cross stays free.
            foreach (var p in v) Assert.IsFalse(Mathf.Abs(p.x - 2f) < 0.9f && Mathf.Abs(p.y - 2.6f) < 1.0f, "in the pane: " + p);
        }

        [Test]
        public void OutsidePictures_StandOnTheGround_OnEverySide()
        {
            foreach (var normal in new[] { Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
            {
                var m = new RoomMeshes().City(_city, _front, null, null, 1f);
                var a = Vector3.Cross(Vector3.up, normal);
                m.Quad(_front, Vector3.zero, a * 4f, a * 4f + Vector3.up * 3f, Vector3.up * 3f, normal);
                var list = m.Save(_root.transform, "Side");
                var mesh = list[0].GetComponent<MeshFilter>().sharedMesh;
                for (int i = 0; i < 4; i++) Assert.AreEqual(mesh.vertices[i].y, mesh.uv[i].y, 1e-4f, "V = metres above the floor");
            }
        }

        [Test]
        public void Colours_AreInTheOrderOfTheirPicture()
        {
            var text = File.ReadAllText("ArtSource/Concepts/FutureCity/scripts/gamekit.py");
            text = text.Substring(text.IndexOf("PALETTE = [", StringComparison.Ordinal));
            text = text.Substring(0, text.IndexOf("\n]", StringComparison.Ordinal));
            var names = Regex.Matches(text, @"\('(\w+)'").Select(x => x.Groups[1].Value.ToLowerInvariant()).ToList();
            var ours = Enum.GetNames(typeof(CityColour)).Select(x => x.ToLowerInvariant().Replace("gloworange", "glowo").Replace("glowteal", "glowt")).ToList();
            CollectionAssert.AreEqual(names, ours);
        }

        static IEnumerable<TestCaseData> Sizes()
        {
            // width, height, depth as before the new look (m), allowed difference, triangle limit
            yield return new TestCaseData("Equipment/Barrier", 1.48f, 0.75f, 0.34f, 0.01f, 250);
            yield return new TestCaseData("Environment/Bench_Outdoor", 1.8f, 0.93f, 0.6f, 0.03f, 600);
            yield return new TestCaseData("Environment/BikeRack", 2.4f, 0.82f, 0.67f, 0.03f, 600);
            yield return new TestCaseData("Environment/Canopy_Entrance", 2.8f, 2.9f, 1.5f, 0.02f, 600);
            yield return new TestCaseData("Environment/GlassLink", 3f, 3f, 1.3f, 0.02f, 600);
            yield return new TestCaseData("Environment/Hedge_2m", 2f, 1.1f, 0.86f, 0.03f, 600);
            yield return new TestCaseData("Environment/Sign_Club", 3.6f, 2.2f, 0.25f, 0.02f, 600);
            yield return new TestCaseData("Environment/Car_Hatchback", 1.96f, 1.48f, 4.26f, 0.26f, 2500);
            yield return new TestCaseData("Environment/Car_Saloon", 1.96f, 1.47f, 4.56f, 0.2f, 2500);
            yield return new TestCaseData("Environment/Car_Estate", 1.96f, 1.51f, 4.68f, 0.2f, 2500);
            yield return new TestCaseData("Environment/Car_LuxurySaloon", 2.25f, 1.48f, 5.31f, 0.2f, 2500);
            yield return new TestCaseData("Environment/Car_LuxuryCoupe", 2.25f, 1.3f, 4.86f, 0.2f, 2500);
            yield return new TestCaseData("Environment/Car_LuxurySUV", 2.3f, 1.81f, 5.16f, 0.2f, 2500);
            yield return new TestCaseData("Environment/Car_Roadster", 2.2f, 1.23f, 4.51f, 0.2f, 2500);
        }

        [TestCaseSource(nameof(Sizes))]
        public void NewModels_KeepTheirSize_AndStayLight(string model, float w, float h, float d, float tolerance, int limit)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Models + model + ".fbx");
            Assert.IsNotNull(asset, model);
            var inst = UnityEngine.Object.Instantiate(asset, _root.transform);
            var rs = inst.GetComponentsInChildren<MeshRenderer>();
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            long tris = inst.GetComponentsInChildren<MeshFilter>().Sum(f => (long)f.sharedMesh.GetIndexCount(0) / 3);
            UnityEngine.Object.DestroyImmediate(inst);
            Assert.AreEqual(w, b.size.x, tolerance, "width"); Assert.AreEqual(h, b.size.y, tolerance, "height"); Assert.AreEqual(d, b.size.z, tolerance, "depth");
            Assert.AreEqual(0f, b.min.y, 0.012f, "stands on the ground");
            Assert.LessOrEqual(tris, limit);
        }

        [Test]
        public void Wave_StandsAboveTheHighestRoom_AndTheWingsDoNotTouch()
        {
            Mesh Wave(string n) => AssetDatabase.LoadAssetAtPath<Mesh>($"Assets/Trainoro/Art/Meshes/Surroundings/City_Wave_{n}.asset");
            var hall = Wave("Hall"); var next = Wave("Neighbour");
            Assert.IsNotNull(hall); Assert.IsNotNull(next);
            float highest = RoomSettings.Defaults().Max(x => x.height) + 0.1f + 0.2f; // roof and its edge
            Assert.Greater(hall.bounds.min.y, highest);
            Assert.Less(hall.bounds.max.z, next.bounds.min.z);
            Assert.LessOrEqual(hall.triangles.Length / 3, 6000);
        }
    }
}
