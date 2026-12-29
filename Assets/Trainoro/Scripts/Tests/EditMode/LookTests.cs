using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Trainoro.Tests
{
    /// <summary>GFX-001: the graphics upgrade's assets and the parts built at runtime.</summary>
    public class LookTests
    {
        static readonly Vector3 Min = new Vector3(-11f, 0f, -7f), Max = new Vector3(11f, 0f, 7f);

        [Test]
        public void EveryPartOfTheCeilingFacesDownOrSideways()
        {
            foreach (var (min, max, h) in new[] { (Min, Max, 6f), (new Vector3(-7f, 0f, -5f), new Vector3(7f, 0f, 5f), 5.5f), (new Vector3(-18f, 0f, -11f), new Vector3(18f, 0f, 11f), 9.5f) })
            {
                var m = HallInterior.CeilingMesh(min, max, h);
                Assert.AreEqual(4, m.subMeshCount);
                for (int i = 0; i < m.subMeshCount; i++) Assert.Greater(m.GetTriangles(i).Length, 0, $"part {i}");
                Assert.Less(m.triangles.Length / 3, 6000, "cheap enough for a phone");
                Assert.LessOrEqual(m.bounds.max.y, h + 0.02f);
                Assert.GreaterOrEqual(m.bounds.min.y, h - 1.05f, "nothing hangs near the players");
                Assert.GreaterOrEqual(m.bounds.min.x, min.x - 0.01f); Assert.LessOrEqual(m.bounds.max.x, max.x + 0.01f);
                Assert.GreaterOrEqual(m.bounds.min.z, min.z - 0.01f); Assert.LessOrEqual(m.bounds.max.z, max.z + 0.01f);
                var v = m.vertices;
                foreach (int part in new[] { 0, 2, 3 }) // deck, lamps, skylights: seen from below
                {
                    var t = m.GetTriangles(part);
                    for (int i = 0; i < t.Length; i += 3)
                        Assert.Less(Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]).y, 0f, $"part {part} faces up");
                }
                Object.DestroyImmediate(m);
            }
        }

        [Test]
        public void TheLookIsCompleteAndInTheBuild()
        {
            foreach (var n in new[] { "ContactShadow", "Sky", "CeilingDeck", "CeilingSteel", "CeilingLamp", "CeilingSkylight" })
            {
                var m = Resources.Load<Material>("Look/" + n);
                Assert.IsNotNull(m, n);
                Assert.IsTrue(m.shader != null && m.shader.isSupported && !ShaderUtil.ShaderHasError(m.shader), n + ": " + m.shader?.name);
            }
            foreach (var n in new[] { "CeilingLamp", "CeilingSkylight" }) Assert.IsTrue(Resources.Load<Material>("Look/" + n).IsKeywordEnabled("_EMISSION"), n + " glows");
            foreach (var s in new[] { "Trainoro/Foliage", "Trainoro/Character" }) Assert.IsFalse(ShaderUtil.ShaderHasError(Shader.Find(s)), s);
        }

        [Test]
        public void ThePhoneDrawsWithTheFilmLikeColours()
        {
            var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");
            Assert.IsTrue(rp.supportsHDR);
            Assert.AreEqual(4, rp.msaaSampleCount);
            Assert.IsTrue(rp.supportsSoftShadows);
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/ClubLook.asset");
            Assert.IsTrue(p.TryGet<Tonemapping>(out var t) && t.mode.value == TonemappingMode.ACES);
            Assert.IsTrue(p.TryGet<Bloom>(out var b) && b.intensity.value <= 0.3f, "a light glow only");
        }

        [Test]
        public void LowerTiersSmoothLess()
        {
            Assert.AreEqual(4, GraphicsQuality.Samples(QualityTier.High, 4));
            Assert.AreEqual(2, GraphicsQuality.Samples(QualityTier.Medium, 4));
            Assert.AreEqual(1, GraphicsQuality.Samples(QualityTier.Low, 4));
        }
    }
}
