using System.Linq;
using NUnit.Framework;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>UI-021: who is in the pictures of the big club moments, and in which colours.</summary>
    public class ClubPictureTests
    {
        static PictureCast Cast(params (int id, string name)[] people)
        {
            var c = new PictureCast();
            foreach (var (id, name) in people) c.Actors.Add(new PictureActor { Id = id, Name = name });
            return c;
        }

        static readonly bool[] Bodies = { false, true, false, true, false };

        [Test]
        public void Bodies_FitTheName_AndNobodyIsThereTwice()
        {
            var c = Cast((7, "Arjun Ito"), (8, "Mia Kowalski"), (12, "Jonas Moreau"), (13, "Lena Dubois"), (17, "Felix Becker"));
            var got = c.Bodies(Bodies);
            Assert.AreEqual(5, got.Distinct().Count(), "five people, five bodies");
            for (int i = 0; i < got.Length; i++) Assert.AreEqual(NameGenerator.IsFemale(c.Actors[i].Name), Bodies[got[i]], c.Actors[i].Name);
            CollectionAssert.AreEqual(got, c.Bodies(Bodies), "always the same");
        }

        [Test]
        public void Bodies_MorePeopleThanBodies_StillWorks()
        {
            var got = Cast((1, "Mia Kowalski"), (2, "Lena Dubois"), (3, "Zara Yilmaz")).Bodies(Bodies);
            Assert.IsTrue(got.All(b => Bodies[b]));
            Assert.AreEqual(2, got.Distinct().Count());
            Assert.AreEqual(1, Cast((-5, null)).Bodies(new[] { true }).Length, "no name, one body");
        }

        [Test]
        public void Places_DontOverlap_AndStayInThePicture()
        {
            var x = Enumerable.Range(0, 5).Select(i => PictureCast.Place(i).x).OrderBy(v => v).ToArray();
            for (int i = 1; i < x.Length; i++) Assert.Greater(x[i] - x[i - 1], 0.45f);
            Assert.Less(x[4], 1.5f);
        }

        [Test]
        public void Background_AlwaysDarkGround_AndRaysYouCanSee()
        {
            float Light(Color c) => 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
            foreach (PictureMood mood in System.Enum.GetValues(typeof(PictureMood)))
                for (int a = 0; a < KitPalette.Count; a++)
                    for (int b = 0; b < KitPalette.Count; b++)
                    {
                        var (deep, ray) = ClubPicture.Colours(ClubLifeDirector.KitColour(a), ClubLifeDirector.KitColour(b), mood);
                        string what = $"{mood} {KitPalette.Name(a)} / {KitPalette.Name(b)}";
                        Assert.Less(Light(deep), 0.30f, what);
                        Assert.Greater(Light(ray) - Light(deep), 0.10f, what);
                    }
        }

        // ---------------------------------------------------------------- Who is in which picture

        static ClubSimulation Sim(TestData data, int players)
        {
            var sim = new ClubSimulation(50000, data.Find, new ClubSettings(), 5u);
            sim.AddFacility(data.Facility(3, 20, 3));
            sim.EnsureStarted();
            var rng = new SimRandom(9u);
            Assert.LessOrEqual(sim.Club.Players.Count, players, "a new club starts without players");
            while (sim.Club.Players.Count < players) { int n = sim.Club.Players.Count; sim.Club.TakeIn("Mia Novak" + n, 20, rng, sim.Day); Assert.AreEqual(n + 1, sim.Club.Players.Count); }
            return sim;
        }

        static int Count(PictureCast c, PictureWear w) => c.Actors.Count(a => a.Wear == w);

        [Test]
        public void EveryPicture_IsFull_WithAnySquad()
        {
            foreach (int squad in new[] { 0, 1, 2, 6 })
            {
                using var data = new TestData();
                var sim = Sim(data, squad);
                var star = squad > 0 ? sim.Club.Players[0] : new ClubPlayer { Name = "Zoe Lane" };
                foreach (var (c, people, boss) in new[]
                {
                    (PictureCast.Won(sim), 3, 0), (PictureCast.Cup(sim, star.Name), 5, 0), (PictureCast.Season(sim, 1, 1), 5, 1), (PictureCast.Season(sim, -1, 9), 5, 1),
                    (PictureCast.Season(sim, 0, 1), 5, 1), (PictureCast.Season(sim, 0, 6), 5, 1), (PictureCast.Bought(sim, null), 3, 1), (PictureCast.NewStar(sim, star), 3, 0),
                    (PictureCast.Talent(sim), 1, 0), (PictureCast.Delivery(sim), 2, 0), (PictureCast.Poster(sim, null, false), 1, 0), (PictureCast.Poster(sim, null, true), 2, 0),
                })
                {
                    Assert.AreEqual(people, c.Actors.Count);
                    Assert.AreEqual(boss, Count(c, PictureWear.Manager), "the manager only where it fits");
                    Assert.AreEqual(people, c.Actors.Select(a => (a.Id, a.Wear)).Distinct().Count(), "nobody twice");
                }
            }
        }

        [Test]
        public void Cup_TheWinnerLiftsIt()
        {
            using var data = new TestData();
            var sim = Sim(data, 4); var who = sim.Club.Players[2];
            var c = PictureCast.Cup(sim, who.Name);
            Assert.AreEqual(who.Id, c.Actors[0].Id);
            Assert.AreEqual(1, c.Actors.Count(a => a.Pose == PicturePose.Cup));
            Assert.AreEqual(PicturePose.Cup, c.Actors[0].Pose);
        }

        [Test]
        public void Letters_ShowWhoTheyAreAbout()
        {
            using var data = new TestData();
            var sim = Sim(data, 4);
            int a = sim.Club.Players[1].Id, b = sim.Club.Players[3].Id;
            foreach (var k in Stories.Kinds)
            {
                var c = PictureCast.Letter(sim, new StoryCase { Id = k.Id, PlayerId = a, OtherId = b, Name = "Ida Berg" });
                switch (k.Id)
                {
                    case "roof": case "wallet": case "fee": case "mock": Assert.IsNull(c, k.Id); break; // things only; no rival known
                    case "wrist": case "early": case "advert": case "tempt": Assert.AreEqual(a, c.Actors[0].Id, k.Id); break;
                    case "quarrel": CollectionAssert.AreEquivalent(new[] { a, b }, c.Actors.Select(x => x.Id), k.Id); break;
                    default: Assert.AreEqual(1, Count(c, PictureWear.Manager), k.Id); Assert.AreEqual(0, Count(c, PictureWear.Ours), k.Id); break;
                }
                Assert.IsNotNull(StoryUI.Picture(k.Id), "the drawn picture without figures: " + k.Id);
            }
        }

        [Test]
        public void Manager_HasTheirOwnBody_NobodyElseHasIt()
        {
            using var data = new TestData();
            var c = PictureCast.Season(Sim(data, 4), 1, 1);
            var got = c.Bodies(Bodies, 2);
            for (int i = 0; i < got.Length; i++) Assert.AreEqual(c.Actors[i].Wear == PictureWear.Manager, got[i] == 2 && c.Actors[i].Wear == PictureWear.Manager);
            Assert.AreEqual(-1, c.Bodies(Bodies, -1)[c.Actors.FindIndex(a => a.Wear == PictureWear.Manager)], "a coach's body: none of the players'");
        }

        [Test]
        public void Shapes_AreCutCompletely()
        {
            var arrow = new[] { new Vector2(0f, .52f), new Vector2(.36f, .05f), new Vector2(.16f, .05f), new Vector2(.16f, -.5f), new Vector2(-.16f, -.5f), new Vector2(-.16f, .05f), new Vector2(-.36f, .05f) };
            Assert.AreEqual((arrow.Length - 2) * 3, PictureProps.Triangles(arrow).Count);
        }

        [Test]
        public void Poster_LetteringIsReadable_OnEveryColour()
        {
            float Light(Color c) => 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
            for (int i = 0; i < KitPalette.Count; i++)
            {
                var on = ClubLifeDirector.KitColour(i);
                Assert.Greater(Mathf.Abs(Light(PosterMask.Lines(on)) - Light(on)), 0.3f, KitPalette.Name(i));
            }
        }
    }
}
