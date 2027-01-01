using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>HR-001: the club computer's list of pending work, what its buttons do, and the day's bonus.</summary>
    public class ClubTasksTests
    {
        TestData _data;
        FacilityState _hall;

        [SetUp] public void SetUp() => _data = new TestData();
        [TearDown] public void TearDown() => _data.Dispose();

        /// <summary>A club with four squad players and the given changes in its save.</summary>
        ClubSimulation Club(Action<SaveData, ClubSimulation> change = null, int money = 50000)
        {
            var sim = new ClubSimulation(money, _data.Find, new ClubSettings(), 11u);
            _hall = _data.Facility(3, 20, 3);
            sim.AddFacility(_hall);
            sim.EnsureStarted();
            sim.LeagueEnabled = true;
            for (int i = 0; i < 2; i++) sim.AdvanceDay(); // the league has started
            _hall.SetAutoRestock(false);
            var save = sim.CreateSaveData();
            save.club.players.Clear();
            for (int i = 0; i < 4; i++)
                save.club.players.Add(new PlayerSaveData { id = 900 + i, name = $"Player {i}", age = 20, skill = 40, potential = 60, wage = 20, contractEndDay = 9999, morale = 60f, lastTalkDay = -100, careerSet = true });
            for (int i = 0; i < 2; i++) save.club.sponsorCompanies.Add(new CompanySaveData { id = 9001 + i, name = "Company " + i, maxDivision = 3, clubId = -1 });
            change?.Invoke(save, sim);
            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(save), out var data, out string error), error);
            sim.Restore(data);
            _hall = sim.MainFacility;
            return sim;
        }

        List<ClubTask> List(ClubSimulation sim) => ClubTasks.List(sim, _hall);
        ClubTask One(ClubSimulation sim, ClubTaskKind kind) => List(sim).First(t => t.Kind == kind);

        bool Do(ClubSimulation sim, ClubTask t, bool yes, out float bonus, out string said) => ClubTasks.Do(sim, _hall, t, yes, out said, out bonus);

        [Test]
        public void TooFewMaintenanceStaff_HiresTheBestYouCanPay()
        {
            var sim = Club();
            Assume.That(_hall.WorkersShort, Is.GreaterThan(0));
            var t = One(sim, ClubTaskKind.Hire);
            var best = sim.Club.Staff.Candidates.Where(c => c.Job == StaffJob.Maintenance).Max(c => c.Stars);
            StringAssert.Contains(best == 1 ? "1 star" : $"{best} stars", t.Detail);
            int money = sim.Ledger.Money;
            Assert.IsTrue(Do(sim, t, true, out float bonus, out _));
            Assert.AreEqual(money - t.Cost, sim.Ledger.Money);
            Assert.AreEqual(1, sim.Club.Staff.Count(_hall.Id, StaffJob.Maintenance));
            Assert.AreEqual(0.5f, bonus, 1e-4f);
        }

        [Test]
        public void NoMoney_SaysSo_AndHiresNobody()
        {
            var sim = Club((s, _) => s.money = 0);
            var t = One(sim, ClubTaskKind.Hire);
            StringAssert.StartsWith("Need $", t.Blocked);
            Assert.IsFalse(Do(sim, t, true, out float bonus, out string said));
            StringAssert.StartsWith("Need $", said);
            Assert.AreEqual(0f, bonus);
            Assert.AreEqual(0, sim.Club.Staff.All.Count);
        }

        [Test]
        public void HireDismissHire_CountsOnce()
        {
            var sim = Club();
            Assert.IsTrue(Do(sim, One(sim, ClubTaskKind.Hire), true, out float first, out _));
            Assert.IsTrue(sim.TryDismissStaff(sim.Club.Staff.All[0].Id, out string why), why);
            var again = List(sim).FirstOrDefault(x => x.Kind == ClubTaskKind.Hire);
            Assert.IsNotNull(again, "a second applicant is on the market");
            Assert.IsTrue(Do(sim, again, true, out float second, out why), why);
            Assert.Greater(first, 0f);
            Assert.AreEqual(0f, second);
        }

        [Test]
        public void UnhappyPlayers_AreTalkedTo_WithTheUsualWait()
        {
            var sim = Club((s, _) => { s.club.players[1].morale = 30f; s.club.players[2].morale = 20f; s.club.players[2].quitDay = 9; });
            var talks = List(sim).Where(t => t.Kind == ClubTaskKind.Talk).ToList();
            Assert.AreEqual(new[] { 902, 901 }, talks.Select(t => t.Id).ToArray(), "who wants to leave comes first");
            Assert.IsTrue(talks[0].Urgent);
            Assert.IsTrue(Do(sim, talks[1], true, out _, out _));
            Assert.AreEqual(30f + sim.Club.Settings.career.talkBoost, sim.Club.Players.First(p => p.Id == 901).Morale, 1e-3f);
            Assert.IsFalse(List(sim).Any(t => t.Id == 901 && t.Kind == ClubTaskKind.Talk));
            Assert.IsFalse(Do(sim, talks[1], true, out _, out string said), "not twice");
            Assert.AreEqual("That is settled already.", said);
        }

        [Test]
        public void SponsorOffer_SignOrDecline([Values] bool yes)
        {
            var sim = Club((s, _) => s.club.sponsorOffers.Add(new SponsorSaveData { id = 77, companyId = 9001, category = 0, name = "Oak Bank", pay = 12, contractDays = 120, signingBonus = 60, expiresDay = 50 }));
            var t = One(sim, ClubTaskKind.Sponsor);
            int money = sim.Ledger.Money;
            Assert.IsTrue(Do(sim, t, yes, out float bonus, out _));
            Assert.AreEqual(yes ? 1 : 0, sim.Club.Sponsors.Active.Count);
            Assert.AreEqual(0, sim.Club.Sponsors.Offers.Count);
            Assert.AreEqual(yes ? money + 60 : money, sim.Ledger.Money);
            Assert.Greater(bonus, 0f);
        }

        [Test]
        public void TransferOffer_AsksTwice_AndCanBeTakenOrRefusedAnyDay() // DR-129
        {
            foreach (bool sell in new[] { true, false })
            {
                var sim = Club((s, was) => s.transfers.offers.Add(new TransferOfferSaveData { id = 5, playerId = 900, clubId = was.League.Rivals.First().Id, amount = 100, expiresDay = 50 }));
                var t = One(sim, ClubTaskKind.Transfer);
                Assert.IsTrue(t.AskTwice);
                StringAssert.Contains("Player 0", t.Title);
                Assert.IsNull(t.Blocked);
                Assert.IsTrue(Do(sim, t, sell, out _, out string why), why);
                Assert.AreEqual(sell ? 3 : 4, sim.Club.Players.Count);
                Assert.AreEqual(0, sim.Transfers.Offers.Count);
            }
        }

        [Test]
        public void BallsAndNets_AreOrdered()
        {
            var sim = Club((s, _) => { s.facilities[0].balls = 0; s.facilities[0].nets = 0; foreach (var i in s.facilities[0].items) i.net = 0f; });
            Assume.That(_hall.TablesWithoutNet, Is.EqualTo(3));
            var list = List(sim).Where(t => t.Kind == ClubTaskKind.Supplies).ToList();
            Assert.AreEqual(2, list.Count);
            Assert.IsTrue(list.All(t => t.Urgent));
            int money = sim.Ledger.Money;
            foreach (var t in list) Assert.IsTrue(Do(sim, t, true, out _, out string why), why);
            Assert.AreEqual(money - list.Sum(t => t.Cost), sim.Ledger.Money, "what the button said");
            Assert.AreEqual(0, _hall.TablesWithoutNet);
            Assert.Greater(_hall.Balls, 0);
            Assert.IsFalse(List(sim).Any(t => t.Kind == ClubTaskKind.Supplies));
        }

        [Test]
        public void ALetter_IsOnTheList_AndCountsWhenAnswered()
        {
            var sim = Club();
            sim.LeagueEnabled = sim.Stories.Enabled = true;
            for (int i = 0; i < 80 && sim.Stories.Open == null; i++) sim.AdvanceDay();
            var t = One(sim, ClubTaskKind.Letter);
            sim.Club.Desk.Opened(t.Key);
            Assert.IsFalse(sim.Club.Desk.FinishOpened(sim, _hall, out _), "only opened");
            for (int i = sim.Stories.OptionsNow.Length - 1; i >= 0 && sim.Stories.Open != null; i--) sim.Stories.Answer(i);
            Assert.IsTrue(sim.Club.Desk.FinishOpened(sim, _hall, out float bonus));
            Assert.Greater(bonus, 0f);
            Assert.IsFalse(sim.Club.Desk.Waiting);
        }

        [Test]
        public void AStaffWish_OnlyWhatYouCanDo()
        {
            var sim = Club();
            Assert.IsFalse(List(sim).Any(t => t.Kind == ClubTaskKind.Wish), "nobody employed, no wishes");
            var c = sim.Club.Staff.Candidates.First(x => x.Job == StaffJob.Cleaner);
            Assert.IsTrue(sim.TryHireStaff(c.Id, _hall, out string why), why);
            var wishes = StaffWishes.For(_hall, StaffJob.Cleaner);
            var tasks = List(sim).Where(t => t.Kind == ClubTaskKind.Wish).ToList();
            Assert.AreEqual(Math.Min(1, wishes.Count), tasks.Count);
            foreach (var t in tasks)
            {
                Assert.IsTrue(t.Elsewhere);
                Assert.IsNull(ClubTasks.RoomFor(_hall, t), "no staff room yet: the shop shows the rooms");
                Assert.IsFalse(ClubTasks.DoneElsewhere(sim, _hall, t.Key));
            }
        }

        [Test]
        public void Bonus_NeverAboveTheDaysLimit_NorTheBoostsOwn()
        {
            var sim = Club();
            var desk = sim.Club.Desk;
            float sum = 0f;
            for (int i = 0; i < 6; i++) sum += desk.Finish("task" + i, 3, _hall);
            Assert.AreEqual(1f, sum, 1e-4f);
            Assert.AreEqual(1f, _hall.ManagerBoost, 1e-4f);
            for (int day = 4; day < 12; day++) for (int i = 0; i < 6; i++) desk.Finish("task" + i, day, _hall);
            Assert.AreEqual(_hall.ManagerBoostMax, _hall.ManagerBoost, 1e-4f);
            Assert.AreEqual(0f, desk.Finish("one more", 20, _hall), "the boost is full");
        }

        [Test]
        public void SavedWithTheClub_NoSecondBonusAfterLoading()
        {
            var sim = Club();
            sim.Club.Desk.Finish("a", sim.Day, _hall);
            sim.Club.Desk.Finish("b", sim.Day, _hall);
            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out string error), error);
            sim.Restore(data);
            Assert.AreEqual(2, sim.Club.Desk.DoneOn(sim.Day));
            Assert.AreEqual(0f, sim.Club.Desk.Finish("c", sim.Day, sim.MainFacility));
            data.club.deskDone = null; data.club.deskDay = 0;
            sim.Restore(data);
            Assert.AreEqual(0, sim.Club.Desk.DoneOn(sim.Day));
        }

        /// <summary>Everything the list can say is there in German.</summary>
        [Test]
        public void AllTexts_AreGerman()
        {
            var sim = Club((s, was) =>
            {
                s.club.players[1].morale = 30f; s.club.players[2].morale = 20f; s.club.players[2].quitDay = 9;
                s.club.sponsorOffers.Add(new SponsorSaveData { id = 77, companyId = 9001, category = 0, name = "Oak Bank", pay = 12, contractDays = 120, signingBonus = 60, expiresDay = 50 });
                s.club.sponsorOffers.Add(new SponsorSaveData { id = 78, companyId = 9002, category = 0, name = "Elm Bank", pay = 12, contractDays = 120, renewal = true, expiresDay = 50 });
                s.transfers.offers.Add(new TransferOfferSaveData { id = 5, playerId = 900, clubId = was.League.Rivals.First().Id, amount = 3000, expiresDay = 50 });
                s.facilities[0].balls = 0;
            });
            var de = new LocTable(Resources.Load<TextAsset>("Text/de").text);
            var texts = List(sim).SelectMany(t => new[] { t.Title, t.Detail, t.Action, t.Decline, t.Blocked }).Where(x => x != null)
                .Concat(new[] { "3 things to do", "1 thing to do", "All done for today.", "WORK AT THE COMPUTER", "CLUB COMPUTER", "SURE?", ComputerUI.DoneText(null, 0.5f), ComputerUI.DoneText("Mia Novak starts today.", 0.5f),
                    ComputerUI.DoneText("You said no.", 0f), "Finished work makes the members happier: up to +1 a day." }).Distinct().ToList();
            foreach (var x in texts)
            {
                string g = de.Translate(x);
                Debug.Log($"HR-001: {x} → {g}");
                if (x != "Shop") Assert.AreNotEqual(x, g, x);
                Assert.IsFalse(Regex.IsMatch(g, @"\b(the|wants|for|days|stars|star|needed|now|happiness|day|is)\b"), g);
            }
        }
    }
}
