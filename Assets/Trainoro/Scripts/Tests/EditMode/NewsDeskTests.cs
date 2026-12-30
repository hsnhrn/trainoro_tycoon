using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>UI-018: what big news becomes, one at a time; every event and letter has its picture; every text has German.</summary>
    public class NewsDeskTests
    {
        TestData _data;
        ClubSimulation _sim;
        bool _before;

        [SetUp]
        public void SetUp()
        {
            _before = NewsDesk.PicturesOn;
            NewsDesk.PicturesOn = true;
            _data = new TestData();
            _sim = new ClubSimulation(50000, _data.Find, new ClubSettings(), 5u);
            _sim.AddFacility(_data.Facility(3, 20, 3));
            _sim.EnsureStarted();
        }
        [TearDown] public void TearDown() { NewsDesk.PicturesOn = _before; _data.Dispose(); }

        static SeasonReview Review(int position, int change) => new SeasonReview
        {
            season = 4, division = 1, position = position, change = change, won = 11, lost = 3, gamesFor = 61, gamesAgainst = 37, bestPlayer = "Mia Novak", bestWon = 25, bestLost = 6,
            improved = "Ben Adler", improvedBy = 3.4f, matchOpponent = "Harbour TTC", matchUs = 4, matchThem = 2, matchGap = 5f, membersFrom = 84, membersTo = 131, moneyFrom = 1476, moneyTo = 18250,
            trophies = 2, records = new List<int> { 0, 2 },
        };
        static TournamentResult Cup(bool grand, bool hosted) => new TournamentResult { WinnerName = "Mia Novak", RunnerUpName = "Ida Berg", WinnerClubId = League.Us, Grand = grand, Hosted = hosted, Spectators = 230, HostingIncome = 940 };
        ClubPlayer Star => _sim.Club.Players.Count > 0 ? _sim.Club.Players[0] : new ClubPlayer { Name = "Zoe Lane", Age = 22, Skill = 61, Wage = 40 };

        IEnumerable<NewsItem> Everything()
        {
            foreach (var (p, c) in new[] { (1, 1), (8, -1), (1, 0), (3, 0), (6, 0) }) yield return NewsDesk.SeasonOver(_sim, Review(p, c));
            yield return NewsDesk.TournamentWon(_sim, Cup(false, false), 500);
            yield return NewsDesk.TournamentWon(_sim, Cup(true, true), 9000);
            yield return NewsDesk.StarSigned(_sim, Star);
            yield return NewsDesk.ClubBought(_sim, _sim.Facilities[0], null, 24000);
            yield return NewsDesk.ClubBought(_sim, _sim.Facilities[0], new MapClub(new MapClubDefinition { tier = ClubTier.Crown }), 24000);
        }

        [Test]
        public void EachEvent_GivesTheRightForm()
        {
            var cup = NewsDesk.TournamentWon(_sim, Cup(false, false), 500);
            Assert.AreEqual(NewsForm.Scene, cup.form);
            Assert.IsNotNull(cup.page, "the front page follows the trophy scene");
            Assert.AreEqual("promotion", NewsDesk.SeasonOver(_sim, Review(2, 1)).page.picture);
            Assert.AreEqual("relegation", NewsDesk.SeasonOver(_sim, Review(9, -1)).page.picture);
            Assert.AreEqual("season", NewsDesk.SeasonOver(_sim, Review(5, 0)).page.picture);
            Assert.IsFalse(NewsDesk.SeasonOver(_sim, Review(9, -1)).party, "no confetti for going down");
            Assert.AreEqual(NewsForm.Paper, NewsDesk.StarSigned(_sim, Star).form);
        }

        [Test]
        public void OneAtATime_ShopLast_AndTwoStepsAreOneWindow()
        {
            var d = new NewsDesk();
            Assert.IsNull(d.Next());
            NewsItem season = NewsDesk.SeasonOver(_sim, Review(1, 1)), cup = NewsDesk.TournamentWon(_sim, Cup(false, false), 500);
            Assert.IsTrue(d.Post(new NewsItem { form = NewsForm.ShopStep, from = 2, to = 3 }));
            Assert.IsTrue(d.Post(season));
            Assert.IsTrue(d.Post(new NewsItem { form = NewsForm.ShopStep, from = 3, to = 4 }));
            Assert.IsTrue(d.Post(cup));
            Assert.AreEqual(3, d.Waiting);
            Assert.AreSame(season, d.Next());
            Assert.AreSame(cup, d.Next());
            var step = d.Next();
            Assert.AreEqual((2, 4), (step.from, step.to));
            Assert.IsNull(d.Next());
            d.Post(season); d.Clear();
            Assert.AreEqual(0, d.Waiting);
        }

        [Test]
        public void PicturesOff_MeansMessagesOnly()
        {
            NewsDesk.PicturesOn = false;
            var d = new NewsDesk();
            foreach (var n in Everything()) Assert.IsFalse(d.Post(n));
            Assert.AreEqual(0, d.Waiting);
            Assert.IsTrue(d.Post(new NewsItem { form = NewsForm.ShopStep, from = 1, to = 2 }), "the shop's news is a window with things to choose, not a picture scene");
        }

        [Test]
        public void EveryEventAndLetter_HasAPicture()
        {
            foreach (var n in Everything())
            {
                if (n.form == NewsForm.Scene) Assert.IsNotNull(ArcadeKit.Scene(n.picture), n.picture);
                Assert.IsNotNull(ArcadeKit.Scene(n.page.picture), n.page.picture);
                Assert.LessOrEqual(n.page.results.Count, 8, "all results fit on the page");
            }
            foreach (var p in new[] { "win", "lose", "delivery", "desk" }) Assert.IsNotNull(ArcadeKit.Scene(p), p);
            foreach (var k in Stories.Kinds)
            {
                Assert.IsNotNull(StoryUI.Picture(k.Id), k.Id);
                Assert.IsNotNull(ArcadeKit.Scene(StoryUI.Picture(k.Id)), k.Id);
            }
            Assert.IsNotNull(UIKit.Frame("stamp"));
        }

        [Test]
        public void TheSeasonEdition_KeepsEveryNumberOfTheReview()
        {
            var p = NewsDesk.SeasonPage(_sim, Review(2, 0));
            string all = p.date + "\n" + p.headline + "\n" + p.story + "\n" + string.Join("\n", p.results.Select(r => r.what + "|" + r.value));
            foreach (var s in new[] { "Season 4", "2nd", "11 won, 3 lost", "61–37", "Mia Novak", "25 won, 6 lost", "Ben Adler", "+3.4", "Harbour TTC", "4–2", "favourites", "84 → 131", "1,476", "18,250", "Tournaments won: 2", SeasonBook.RecordNames[0], SeasonBook.RecordNames[2] })
                StringAssert.Contains(s, all);
        }

        [Test]
        public void EveryTextHasGerman()
        {
            var de = new LocTable(Resources.Load<TextAsset>("Text/de").text);
            var names = new[] { _sim.Club.Name, _sim.Club.Name.ToUpperInvariant(), "Mia Novak", "Ida Berg", "Ben Adler", "Harbour TTC", Star.Name, _sim.Facilities[0].DisplayName, "GRAND MASTERS!" };
            var bad = new List<string>();
            void Check(string t)
            {
                if (string.IsNullOrEmpty(t) || names.Contains(t) || !t.Any(char.IsLetter)) return;
                string whole = de.Translate(t); // also as it is shown: a hole must not swallow the next sentence
                foreach (var word in new[] { " the ", "The ", " and ", " plays ", " with " }) if (whole.Contains(word)) bad.Add(whole);
                foreach (var line in t.Split('\n')) if (de.Translate(line) == line) bad.Add(line);
            }
            foreach (var n in Everything())
            {
                Check(n.title);
                Check(n.page.headline); Check(n.page.date); Check(n.page.caption); Check(n.page.story);
                foreach (var (what, value) in n.page.results) { Check(what); if (!value.StartsWith("$") && !value.EndsWith("st") && !value.EndsWith("th") && !value.EndsWith("rd")) Check(value); }
            }
            foreach (var t in new[] { "NEXT TIME!", "VICTORY!", "2 : 4 against Harbour TTC", "MATCH WON 4 : 2", "against Harbour TTC", "Place 2", "85 spectators", "Pictures: on", "Pictures: off", "THE DAILY BOUNCE", "Price: one ball" }) Check(t);
            Assert.IsEmpty(bad, string.Join("\n", bad.Distinct()));
        }

        /// <summary>KI-204: behind a full-screen picture the hall is not drawn; after the last one the camera is as before.</summary>
        [Test]
        public void HallBehindAPicture_IsNotDrawn()
        {
            var old = Camera.main; string tag = old != null ? old.tag : null;
            if (old != null) old.tag = "Untagged";
            var cam = new GameObject("cam") { tag = "MainCamera" }.AddComponent<Camera>();
            var one = new GameObject("scene").AddComponent<HallHidden>(); var two = new GameObject("paper").AddComponent<HallHidden>();
            void Call(HallHidden h, string m) => typeof(HallHidden).GetMethod(m, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(h, null);
            try
            {
                cam.cullingMask = 0x35; cam.clearFlags = CameraClearFlags.Skybox;
                Call(one, "OnEnable"); Assert.AreEqual(0, cam.cullingMask); Assert.IsTrue(HallHidden.Now);
                Call(two, "OnEnable"); Call(one, "OnDisable"); // the newspaper opens as the scene closes
                Assert.AreEqual(0, cam.cullingMask);
                Call(two, "OnDisable");
                Assert.AreEqual(0x35, cam.cullingMask); Assert.AreEqual(CameraClearFlags.Skybox, cam.clearFlags); Assert.IsFalse(HallHidden.Now);
            }
            finally
            {
                foreach (var g in new[] { cam.gameObject, one.gameObject, two.gameObject }) Object.DestroyImmediate(g);
                if (old != null) old.tag = tag;
            }
        }
    }
}
