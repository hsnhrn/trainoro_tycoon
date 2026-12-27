using NUnit.Framework;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>PERF-002: large surfaces are drawn after what stands in front of them.</summary>
    public class DrawOrderTests
    {
        GameObject _root;
        Material _solid, _glass;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Site");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            _solid = new Material(shader) { renderQueue = 2000 };
            _glass = new Material(shader) { renderQueue = 3000 };
        }

        [TearDown]
        public void TearDown() { Object.DestroyImmediate(_root); Object.DestroyImmediate(_solid); Object.DestroyImmediate(_glass); }

        Renderer Part(string path, Material m)
        {
            var t = _root.transform;
            foreach (var n in path.Split('/'))
            {
                var c = t.Find(n);
                if (c == null) { c = new GameObject(n).transform; c.SetParent(t, false); }
                t = c;
            }
            var r = t.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            return r;
        }

        [Test]
        public void ASiteIsDrawnFromTheInsideOut()
        {
            var table = Part("Hall/Items/Table", _solid);
            var floor = Part("Hall/Shell/HallFloor", _solid);
            var window = Part("Hall/Shell/Window", _glass);
            var road = Part("Landscape/Solid/Road", _solid);
            DrawOrder.Apply(_root.transform.Find("Hall"));
            Assert.AreEqual(0, table.sortingOrder);
            Assert.AreEqual(DrawOrder.Building, floor.sortingOrder);
            Assert.AreEqual(0, window.sortingOrder, "glass keeps its own order");
            Assert.AreEqual(DrawOrder.Outside, road.sortingOrder);
            Assert.Greater(DrawOrder.Outside, DrawOrder.Building);
        }

        [Test]
        public void TheFirstHallHasItsOwnSurroundings()
        {
            var floor = Part("Shell/SportsFloor", _solid);
            var ground = Part("Shell/Ground", _solid);
            var street = Part("Surroundings/Street", _solid);
            DrawOrder.Apply(_root.transform);
            Assert.AreEqual(DrawOrder.Building, floor.sortingOrder);
            Assert.AreEqual(DrawOrder.Outside, ground.sortingOrder);
            Assert.AreEqual(DrawOrder.Outside, street.sortingOrder);
        }
    }
}
