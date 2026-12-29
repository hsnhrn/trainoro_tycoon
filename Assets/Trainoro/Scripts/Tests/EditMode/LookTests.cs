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
            Assert.AreEqual(2, rp.msaaSampleCount, "4 costs too much in the big halls");
            Assert.IsTrue(rp.supportsSoftShadows);
            var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/ClubLook.asset");
            Assert.IsTrue(p.TryGet<Tonemapping>(out var t) && t.mode.value == TonemappingMode.ACES);
            Assert.IsTrue(p.TryGet<Bloom>(out var b) && b.intensity.value <= 0.3f, "a light glow only");
        }

        [Test]
        public void LowerTiersSmoothLess()
        {
            Assert.AreEqual(2, GraphicsQuality.Samples(QualityTier.High, 2));
            Assert.AreEqual(1, GraphicsQuality.Samples(QualityTier.Medium, 2));
            Assert.AreEqual(1, GraphicsQuality.Samples(QualityTier.Low, 2));
        }

        /// <summary>Seconds of play at this speed; the graphics chip needs <paramref name="gpu"/> ms.</summary>
        static void Play(AutoSharpness a, float seconds, float fps, float gpu, int target = 60)
        {
            for (float t = 0f; t < seconds; t += 1f / fps) a.Frame(1f / fps, gpu, target);
        }

        [Test]
        public void AWarmPhoneGetsASofterPictureInSmallSteps()
        {
            var a = new AutoSharpness();
            Play(a, 60f, 60f, 15.5f); Assert.AreEqual(0f, a.Drop, "keeps up: nothing changes");
            Play(a, 6f, 55f, 18f); Assert.AreEqual(0f, a.Drop, "a short dip");
            Play(a, 6f, 55f, 18f); Assert.AreEqual(0.05f, a.Drop, 0.001f);
            Play(a, 300f, 55f, 18f); Assert.AreEqual(AutoSharpness.MaxDrop, a.Drop, 0.001f, "never more than this");
            Play(a, 300f, 60f, 15f); Assert.AreEqual(AutoSharpness.MaxDrop, a.Drop, 0.001f, "just enough: stays, no going up and down");
            Play(a, 70f, 60f, 11f); Assert.AreEqual(0.1f, a.Drop, 0.001f, "clear reserve");
            Play(a, 300f, 60f, 11f); Assert.AreEqual(0f, a.Drop, 0.001f);
        }

        [Test]
        public void ABusyProcessorOrTheSlowSettingDoesNotSoftenThePicture()
        {
            var a = new AutoSharpness();
            Play(a, 60f, 45f, 10f); Assert.AreEqual(0f, a.Drop, "the graphics chip is not the reason");
            Play(a, 60f, 45f, 0f); Assert.AreEqual(0f, a.Drop, "no measurement");
            Play(a, 60f, 30f, 18f, 30); Assert.AreEqual(0f, a.Drop, "30 frames wanted, 30 shown");
            Play(a, 60f, 2f, 18f); Assert.AreEqual(0f, a.Drop, "loading");
            Assert.AreEqual(0.65f, GraphicsQuality.Scale(QualityTier.High, 0.8f, 0.15f), 0.001f);
            Assert.AreEqual(0.5f, GraphicsQuality.Scale(QualityTier.Low, 0.8f, 0.15f), 0.001f);
        }
    }
}
