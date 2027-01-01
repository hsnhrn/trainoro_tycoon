using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>UI-022 (DR-140): the groups and pages of the CLUB window, what waits there, portraits, and the texts that lead to a page.</summary>
    public class ClubPagesTests
    {
        TestData _data;
        [SetUp] public void SetUp() => _data = new TestData();
        [TearDown] public void TearDown() => _data.Dispose();

        static ClubPage[] All => (ClubPage[])Enum.GetValues(typeof(ClubPage));
        static ClubGroup[] Groups => (ClubGroup[])Enum.GetValues(typeof(ClubGroup));
        static LocTable German => new LocTable(Resources.Load<TextAsset>("Text/de").text);

        ClubSimulation Club(out FacilityState hall, Action<SaveData> change = null)
        {
            var sim = new ClubSimulation(100000, _data.Find, new ClubSettings(), 21u);
            hall = _data.Facility(3, 20, 3);
            sim.AddFacility(hall);
            sim.EnsureStarted();
            sim.LeagueEnabled = true;
            for (int i = 0; i < 2; i++) sim.AdvanceDay(); // the league has started
            var save = sim.CreateSaveData();
            save.club.reputation = 30f; save.club.players.Clear();
            for (int i = 0; i < 3; i++) save.club.players.Add(new PlayerSaveData { id = 900 + i, name = $"Player {i}", age = 18, skill = 30, potential = 50, wage = 0, contractEndDay = 9999 });
            save.club.sponsorOffers.Clear();
            save.club.sponsorCompanies.Add(new CompanySaveData { id = 9001, name = "Oak Bank", maxDivision = 3, clubId = -1 }); // an offer needs its company
            change?.Invoke(save);
            sim.Restore(save);
            hall = sim.MainFacility;
            return sim;
        }

        [Test]
        public void EveryPage_IsInExactlyOneGroup_WithNameAndIcon()
        {
            Assert.AreEqual(All.Length, ClubPages.Names.Length); Assert.AreEqual(All.Length, ClubPages.Icons.Length);
            Assert.AreEqual(Groups.Length, ClubPages.GroupNames.Length); Assert.AreEqual(Groups.Length, ClubPages.GroupIcons.Length);
            foreach (var p in All)
            {
                var g = Groups.Where(x => ClubPages.Of(x).Contains(p)).ToArray();
                Assert.AreEqual(1, g.Length, p.ToString()); Assert.AreEqual(g[0], ClubPages.GroupOf(p));
            }
            foreach (var i in ClubPages.Icons.Concat(ClubPages.GroupIcons)) Assert.IsNotNull(UIKit.Icon(i), i);
        }

        [Test]
        public void RedDots_ShowWhatWaits()
        {
            var sim = Club(out var hall);
            Assert.IsFalse(ClubPages.Waits(ClubPage.Squad, sim, hall, null), "everybody is well");
            var p = sim.Club.Players[0]; float was = p.Morale;
            p.Morale = sim.Club.Settings.career.low - 1f;
            Assert.IsTrue(ClubPages.Waits(ClubPage.Squad, sim, hall, null), "unhappy");
            p.Morale = was; p.Freshness = ClubPages.TiredBelow - 1f;
            Assert.IsTrue(ClubPages.Waits(ClubPage.Squad, sim, hall, null), "tired");
            p.Freshness = 90f; p.QuitDay = 50;
            Assert.IsTrue(ClubPages.Waits(ClubPage.Squad, sim, hall, null), "leaves");
            p.QuitDay = -1;
            Assert.IsFalse(ClubPages.Waits(ClubPage.Squad, sim, hall, null));
            Assert.IsFalse(ClubPages.Waits(ClubPage.Sponsors, sim, hall, null));
            sim = Club(out hall, s => s.club.sponsorOffers.Add(new SponsorSaveData { id = 77, companyId = 9001, category = 0, name = "Oak Bank", pay = 12, contractDays = 120, signingBonus = 60, expiresDay = 50 }));
            Assert.IsTrue(ClubPages.Waits(ClubPage.Sponsors, sim, hall, null), "an offer");
            var other = _data.Facility(3, 20, 3);
            Assert.IsFalse(ClubPages.Waits(ClubPage.Sponsors, sim, other, null), "the contracts belong to the main club");
        }

        [Test]
        public void OpenJob_IsOneThatCanBeFilledNow()
        {
            var sim = Club(out var hall);
            var job = ClubPages.OpenJob(sim, hall);
            Assert.AreEqual(job.HasValue, ClubPages.Waits(ClubPage.HallStaff, sim, hall, null));
            for (int i = 0; i < 20 && job.HasValue; i++)
            {
                Assert.AreEqual(0, sim.Club.Staff.Count(hall.Id, job.Value));
                var c = sim.Club.Staff.Candidates.First(x => x.Job == job.Value && sim.Club.CanHireStaff(x, hall, sim.Ledger, out _));
                Assert.IsTrue(sim.TryHireStaff(c.Id, hall, out string why), why);
                Assert.AreNotEqual(job, ClubPages.OpenJob(sim, hall), "filled");
                job = ClubPages.OpenJob(sim, hall);
            }
            Assert.IsFalse(job.HasValue);
            Assert.IsNull(ClubPages.OpenJob(sim, null));
        }

        [Test]
        public void SamePerson_SameBody_AndWomenLookLikeWomen()
        {
            var female = new List<bool> { false, true, false, true, false };
            for (int id = -7; id < 60; id++)
                foreach (var name in new[] { "Mia Kowalski", "Arjun Ito", "Lena Schmidt", "Noah Sato" })
                {
                    int body = PictureCast.BodyOf(id, name, female);
                    Assert.That(body, Is.InRange(0, 4)); Assert.AreEqual(body, PictureCast.BodyOf(id, name, female));
                    var want = NameGenerator.IsFemale(name);
                    if (want != null) Assert.AreEqual(want.Value, female[body], name);
                }
            Assert.AreEqual(-1, PictureCast.BodyOf(3, "Mia Kowalski", new List<bool>()));
        }

        [Test]
        public void Tutorial_PointsAtButtonsThatExist()
        {
            int seen = 0;
            foreach (var t in Tutorial.Steps.Concat(Tutorial.Hints).SelectMany(s => s.Targets).Select(t => t.Name))
            {
                if (!t.StartsWith("ClubCanvas/")) continue;
                var name = t.Split('/')[1]; seen++;
                if (name.StartsWith("Tab_")) Assert.IsTrue(Enum.TryParse(name.Substring(4), out ClubPage _), t);
                else if (name.StartsWith("Group_")) Assert.IsTrue(Enum.TryParse(name.Substring(6), out ClubGroup _), t);
                else Assert.AreEqual("Sign", name, t);
            }
            Assert.Greater(seen, 2);
        }

        [Test]
        public void HintsNameGroupsThatExist()
        {
            var texts = Goals.All.Select(g => g.Hint).Concat(Tutorial.Steps.Concat(Tutorial.Hints).Select(s => s.Text)).ToList();
            int seen = 0;
            foreach (var t in texts)
                foreach (Match m in Regex.Matches(t, @"CLUB(?: →|,) ([A-Za-z]+)"))
                {
                    seen++; CollectionAssert.Contains(ClubPages.GroupNames, m.Groups[1].Value.ToUpperInvariant(), t);
                }
            Assert.Greater(seen, 5);
        }

        [Test]
        public void NewTexts_AreGerman()
        {
            var de = German;
            var texts = new List<string>
            {
                "HOME", "MATCHES", "STAFF", "MONEY", "FAME", "Youth", "Hall staff", "Goals", "NEXT MATCH", "GOALS & TROPHIES", "You are the favourites", "You are the underdogs",
                "average skill 54", "Everybody is fit and happy", "4 free places", "Find a player", "In the team", "Freshness", "Release", "RELEASE PLAYER", "Mia Novak leaves the club at once. You get no money for it.",
                "Youth cup in 12 days", "No mentor", "New children come by themselves", "SCOUTED PLAYERS", "TRANSFER MARKET", "OFFERS FOR YOUR PLAYERS", "LET SOMEBODY GO", "Mia Novak leaves the club at once. You pay $144.",
                "AVAILABLE COACHES", "AVAILABLE STAFF", "Nobody yet", "round 3 of 14", "tomorrow", "YOUR LINE-UP", "THEY PLAY", "SEASON PRIZES", "LAST RESULTS", "Tap a club for its squad and sponsors",
                "INCOME", "COSTS", "All clubs", "RUNNING COSTS NOW", "Good results bring offers", "FIRST GOALS", "YOUR GOALS", "new members per day", "below 50 members start leaving",
                "home vs Kingsmead", "away at Kingsmead",
            };
            foreach (var t in texts) Assert.AreNotEqual(t, de.Translate(t), t);
            foreach (var s in Tutorial.Steps.Concat(Tutorial.Hints)) Assert.AreNotEqual(s.Text, de.Translate(s.Text), s.Id);
            foreach (var g in Goals.All) Assert.AreNotEqual(g.Hint, de.Translate(g.Hint), g.Id);
        }
    }
}
