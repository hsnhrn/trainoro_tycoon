using System.Collections.Generic;
using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>CLUB-LOGO: the club's logo and flag.</summary>
    public class EmblemTests
    {
        TestData _data;
        [SetUp] public void SetUp() => _data = new TestData();
        [TearDown] public void TearDown() => _data.Dispose();

        ClubSimulation NewClub()
        {
            var sim = new ClubSimulation(1000, _data.Find, new ClubSettings(), 7u);
            sim.AddFacility(_data.Facility(1, 3, 1));
            sim.EnsureStarted();
            return sim;
        }

        [Test]
        public void WithoutADesign_TheLogoFollowsNameAndKit()
        {
            var club = NewClub().Club;
            Assert.IsTrue(club.Rename("Blue Bay TTC"));
            club.Kits.Set(KitRole.Squad, new KitDesign(4, 10));
            var d = club.Emblem.Design;
            Assert.IsFalse(club.Emblem.IsOwn);
            Assert.AreEqual("BBT", d.Letters);
            Assert.AreEqual(4, d.Main);
            Assert.AreEqual(10, d.Second);
        }

        [Test]
        public void Design_IsFree_Saved_AndRaisesOneChange()
        {
            var sim = NewClub();
            int changes = 0, money = sim.Ledger.Money;
            sim.Club.Emblem.Changed += () => changes++;
            var d = new ClubEmblemDesign(3, 6, "ab1", 4, 8, 10, 1);
            sim.Club.Emblem.Set(d); sim.Club.Emblem.Set(d);
            Assert.AreEqual(1, changes);
            Assert.AreEqual(money, sim.Ledger.Money);

            var json = JsonUtility.ToJson(sim.CreateSaveData());
            var copy = NewClub();
            copy.Restore(JsonUtility.FromJson<SaveData>(json));
            Assert.IsTrue(copy.Club.Emblem.IsOwn);
            Assert.AreEqual(d, copy.Club.Emblem.Design);
            Assert.AreEqual("AB1", copy.Club.Emblem.Design.Letters);
        }

        [Test]
        public void OldSave_ShowsTheDefault()
        {
            var sim = NewClub();
            var data = sim.CreateSaveData();
            data.club.emblem = null;
            var copy = NewClub();
            copy.Club.Emblem.Set(new ClubEmblemDesign(1, 2, "X", 1, 1, 2, 3));
            copy.Restore(JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(data)));
            Assert.IsFalse(copy.Club.Emblem.IsOwn);
            Assert.AreEqual(sim.Club.Emblem.Design, copy.Club.Emblem.Design);
        }

        [Test]
        public void DamagedValues_AreIgnored_AndNeverEmpty()
        {
            var d = new ClubEmblemDesign(99, 0, "<é >", -4, 77, -1, 500);
            Assert.AreEqual(0, d.Shape); Assert.AreEqual(1, d.Symbol); Assert.AreEqual("", d.Letters); Assert.AreEqual(0, d.Pattern);
            Assert.AreEqual(0, new ClubEmblemDesign(0, 0, "A", 0, 0, 0, 0).Symbol, "letters alone are a logo");
            Assert.AreEqual("ÖTT", ClubEmblemDesign.CleanLetters("ött-club"));
            Assert.AreEqual("", default(ClubEmblemDesign).Letters);
        }

        [Test]
        public void Opponents_KeepTheirLogo_AndDiffer()
        {
            var seen = new HashSet<ClubEmblemDesign>();
            for (int i = 0; i < 40; i++)
            {
                var a = ClubEmblemDesign.For("club" + i, "TTC Test", i);
                Assert.AreEqual(a, ClubEmblemDesign.For("club" + i, "TTC Test", i));
                Assert.AreNotEqual(a.Main, a.Second);
                Assert.AreNotEqual(a.Main, a.Ink);
                seen.Add(a);
            }
            Assert.Greater(seen.Count, 38);
        }

        [Test]
        public void Picture_HasTheColours_AndATransparentRim()
        {
            var t = EmblemArt.New(256);
            for (int shape = 0; shape < ClubEmblemDesign.ShapeNames.Length; shape++)
                for (int symbol = 1; symbol < ClubEmblemDesign.SymbolNames.Length; symbol += 3)
                {
                    EmblemArt.Draw(new ClubEmblemDesign(shape, symbol, "TTC", shape, 1, 4, 7), t);
                    Assert.AreEqual(0f, t.GetPixel(1, 1).a, 0.01f, "round the logo");
                    int ink = 0;
                    for (int y = 0; y < 128; y += 2) for (int x = 0; x < 128; x += 2) { var c = t.GetPixel(x, y); if (c.a > 0.9f && c.g > 0.9f && c.b > 0.9f) ink++; }
                    Assert.Greater(ink, 250, $"symbol and letters show ({shape}, {symbol})");
                    var spot = t.GetPixelBilinear(EmblemArt.Spots[1].x, EmblemArt.Spots[1].y);
                    Assert.AreEqual(KitPalette.Colours[4].g, spot.g, 0.02f);
                }
            Object.DestroyImmediate(t);
        }

        [Test]
        public void LogoDrawnOnAnotherCore_IsTheSamePicture()
        {
            var designs = new List<ClubEmblemDesign>();
            for (int i = 0; i < 4; i++) designs.Add(new ClubEmblemDesign(i, 3 + i, "KI" + i, i, 2, 5, 8));
            var got = new Dictionary<ClubEmblemDesign, Texture2D>();
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (got.Count < designs.Count && clock.ElapsedMilliseconds < 10000)
            {
                foreach (var d in designs) { var t = EmblemArt.TryGet(d); if (t != null) got[d] = t; }
                System.Threading.Thread.Sleep(5);
                var frame = typeof(EmblemArt).GetField("_finishedFrame", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                frame.SetValue(null, -1); // no frames pass in a test
            }
            Assert.AreEqual(designs.Count, got.Count, "all are drawn");
            var direct = EmblemArt.New(256);
            foreach (var d in designs)
            {
                EmblemArt.Draw(d, direct);
                CollectionAssert.AreEqual(direct.GetPixels32(), got[d].GetPixels32());
                Assert.AreSame(got[d], EmblemArt.Get(d, true), "drawn once only");
            }
            Object.DestroyImmediate(direct);
        }

        /// <summary>KI-225: a letter that isn't prepared makes its page stop when it is first shown.</summary>
        [Test]
        public void EveryLetterOfTheGame_IsPrepared()
        {
            var missing = new HashSet<char>();
            string ready = FontWarmup.Letters + FontWarmup.Signs;
            foreach (char c in Resources.Load<TextAsset>("Text/de").text) if (c >= ' ' && ready.IndexOf(c) < 0) missing.Add(c);
            for (char c = ' '; c <= '~'; c++) if (ready.IndexOf(c) < 0) missing.Add(c);
            Assert.IsEmpty(missing, string.Join(" ", missing));
            Assert.AreEqual(ready.Length, new HashSet<char>(ready).Count, "each once");
        }

        [Test]
        public void Badge_SitsAboveTheSponsorsName_OnEveryBody()
        {
            // Upright name (Member_B) and one turned by 270 degrees (Member_E): the badge is square on the shirt (the name's place is 3 : 1) and doesn't touch the name.
            var flat = new Vector4(0.746f, 0.442f, 0.812f, 0.457f); var turned = new Vector4(0.890f, 0.393f, 0.917f, 0.448f);
            var a = ClubLifeDirector.BadgeRect(flat, 0); var b = ClubLifeDirector.BadgeRect(turned, 3);
            Assert.AreEqual(3f, (a.w - a.y) / (flat.w - flat.y) / ((a.z - a.x) / (flat.z - flat.x)), 0.01f);
            Assert.AreEqual(3f, (b.z - b.x) / (turned.z - turned.x) / ((b.w - b.y) / (turned.w - turned.y)), 0.01f);
            Assert.Greater(a.y, flat.w); Assert.Greater(a.x, (flat.x + flat.z) / 2f);
            Assert.Greater(b.x, turned.z); Assert.Less(b.w, (turned.y + turned.w) / 2f);
            Assert.AreEqual(Vector4.zero, ClubLifeDirector.BadgeRect(Vector4.zero, 0), "no place, no badge");
        }

        [Test]
        public void EveryLetter_FitsItsPlace()
        {
            // The picture sheet has one cell per letter: 64 cells, letters from 20.
            Assert.LessOrEqual(20 + ClubEmblemDesign.Alphabet.Length, 64);
            Assert.LessOrEqual(ClubEmblemDesign.SymbolNames.Length - 1, 12);
        }
    }
}
