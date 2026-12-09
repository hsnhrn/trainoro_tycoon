using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>ART-008: façade faces get a plinth strip at their foot (one band, never tiled up the wall).</summary>
    public class FacadePlinthTests
    {
        Material _facade, _plinth, _other;
        GameObject _root;

        [SetUp]
        public void SetUp()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _facade = new Material(shader) { name = "Facade" };
            _plinth = new Material(shader) { name = "Plinth" };
            _other = new Material(shader) { name = "Other" };
            _root = new GameObject("PlinthTest");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var mf in _root.GetComponentsInChildren<MeshFilter>(true)) Object.DestroyImmediate(mf.sharedMesh);
            Object.DestroyImmediate(_root);
            Object.DestroyImmediate(_facade); Object.DestroyImmediate(_plinth); Object.DestroyImmediate(_other);
        }

        static void Wall(RoomMeshes m, Material mat, float y0, float y1) =>
            m.Quad(mat, new Vector3(0f, y0, 0f), new Vector3(4f, y0, 0f), new Vector3(4f, y1, 0f), new Vector3(0f, y1, 0f), Vector3.back);

        Mesh MeshOf(string material) =>
            _root.GetComponentsInChildren<MeshRenderer>(true).First(r => r.sharedMaterial.name == material).GetComponent<MeshFilter>().sharedMesh;

        [Test]
        public void FacadeWall_SplitsAtThePlinthTop_PlinthUvsFromTheGround()
        {
            var m = new RoomMeshes().WithPlinth(_facade, _plinth, 0.5f);
            Wall(m, _facade, 0f, 3f);
            m.Save(_root.transform, "T");

            var plinth = MeshOf("Plinth");
            Assert.AreEqual(0f, plinth.vertices.Min(v => v.y), 1e-4f);
            Assert.AreEqual(0.5f, plinth.vertices.Max(v => v.y), 1e-4f, "the plinth stops at its top");
            Assert.AreEqual(0f, plinth.uv.Min(u => u.y), 1e-4f, "V starts at the ground");
            Assert.AreEqual(0.5f, plinth.uv.Max(u => u.y), 1e-4f, "V is the height in metres (upwards)");

            var facade = MeshOf("Facade");
            Assert.AreEqual(0.5f, facade.vertices.Min(v => v.y), 1e-4f, "the façade starts where the plinth ends");
            Assert.AreEqual(3f, facade.vertices.Max(v => v.y), 1e-4f);
        }

        [Test]
        public void OnlyLowVerticalFacadeFaces_GetThePlinth()
        {
            var m = new RoomMeshes().WithPlinth(_facade, _plinth, 0.5f);
            Wall(m, _facade, 1.2f, 3f);   // above the plinth (a lintel band)
            Wall(m, _other, 0f, 3f);      // another material
            m.Quad(_facade, new Vector3(0f, 0.3f, 0f), new Vector3(4f, 0.3f, 0f), new Vector3(4f, 0.3f, 1f), new Vector3(0f, 0.3f, 1f), Vector3.up); // a top
            m.Save(_root.transform, "T");
            Assert.IsFalse(_root.GetComponentsInChildren<MeshRenderer>(true).Any(r => r.sharedMaterial.name == "Plinth"));
        }

        [Test]
        public void NoPlinthMaterial_LeavesTheWallWhole()
        {
            var m = new RoomMeshes().WithPlinth(_facade, null, 0.5f);
            Wall(m, _facade, 0f, 3f);
            m.Save(_root.transform, "T");
            Assert.AreEqual(0f, MeshOf("Facade").vertices.Min(v => v.y), 1e-4f);
        }
    }
}
