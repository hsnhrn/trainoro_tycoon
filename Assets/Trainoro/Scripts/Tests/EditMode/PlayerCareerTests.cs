using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;

namespace Trainoro.Tests
{
    /// <summary>PLAYER-002 (DR-073): squad players age, decline, retire, and have a morale.</summary>
    public class PlayerCareerTests
    {
        TestData _data;

        [SetUp] public void SetUp() => _data = new TestData();
        [TearDown] public void TearDown() => _data.Dispose();

        ClubSimulation NewClubWithPlayer(out ClubPlayer p, int level = 1)
        {
            var sim = new ClubSimulation(100000, _data.Find, new ClubSettings(), 7u);
            sim.AddFacility(_data.Facility(level, 3, 1));
            sim.EnsureStarted();
            Assert.IsTrue(sim.TrySignPlayer(sim.Club.PlayerCandidates[0].Id, out string reason), reason);
            p = sim.Club.Players[0];
            return sim;
        }

        /// <summary>Advances until the day before the player's next birthday.</summary>
        static void ToEveOfBirthday(ClubSimulation sim, ClubPlayer p)
        {
            int year = sim.Club.Settings.career.daysPerYear;
            while ((sim.Day + 1) % year != p.BirthDay % year) sim.AdvanceDay();
        }

        [Test]
        public void Signed_PlayerStartsAtStartMorale_WithABirthday()
        {
            NewClubWithPlayer(out var p);
            Assert.AreEqual(60f, p.Morale, 1e-4);
            Assert.That(p.BirthDay, Is.InRange(0, 364));
            Assert.AreEqual(-1, p.QuitDay);
            Assert.AreEqual(-1, p.RetireDay);
        }

        [Test]
        public void Birthday_MakesThePlayerAYearOlder()
        {
            var sim = NewClubWithPlayer(out var p);
            p.Age = 20;
            ToEveOfBirthday(sim, p);
            Assert.AreEqual(20, p.Age);
            sim.AdvanceDay();
            Assert.AreEqual(21, p.Age);
        }

        [Test]
        public void OldPlayers_LoseSkillAndPotential()
        {
            var sim = NewClubWithPlayer(out var p);
            p.Age = 33; p.Potential = 60; p.Skill = 60f; p.BirthDay = (sim.Day + 200) % 365;
            for (int i = 0; i < 30; i++) sim.AdvanceDay();
            Assert.Less(p.Skill, 60f, "skill slides every day after 30");
            ToEveOfBirthday(sim, p);
            sim.AdvanceDay(); // turns 34: potential −1.5 × 4 = −6
            Assert.AreEqual(54, p.Potential);
            Assert.LessOrEqual(p.Skill, p.Potential);
        }

        [Test]
        public void At38_ThePlayerAlwaysAnnouncesRetirement_ThenLeaves()
        {
            var sim = NewClubWithPlayer(out var p);
            p.Age = 37; p.Skill = 60f; p.Potential = 70;
            ClubPlayer announced = null, retired = null; float rep = -1f;
            sim.Club.PlayerRetiring += x => announced = x;
            sim.Club.PlayerRetired += (x, r) => { retired = x; rep = r; };
            ToEveOfBirthday(sim, p);
            sim.AdvanceDay();
            Assert.AreSame(p, announced);
            Assert.AreEqual(sim.Day + 30, p.RetireDay);
            float before = sim.Club.Reputation;
            while (retired == null) sim.AdvanceDay();
            Assert.IsFalse(sim.Club.Players.Contains(p));
            Assert.Greater(rep, 0f, "a good player leaves a farewell bonus");
        }

        [Test]
        public void YoungPlayers_NeverRetire()
        {
            var sim = NewClubWithPlayer(out var p);
            p.Age = 25;
            bool retiring = false;
            sim.Club.PlayerRetiring += _ => retiring = true;
            for (int i = 0; i < 370; i++) sim.AdvanceDay();
            Assert.IsFalse(retiring);
            Assert.AreEqual(26, p.Age);
        }

        [Test]
        public void Morale_DriftsTowardTheTarget()
        {
            var sim = NewClubWithPlayer(out var p);
            float target = sim.Club.MoraleTarget(p, sim.Day, out float coach, out float playing);
            Assert.AreEqual(-5f, coach, "trains alone");
            Assert.AreEqual(0f, playing, "no league matches yet");
            Assert.AreEqual(45f, target, 1e-4);
            for (int i = 0; i < 60; i++) sim.AdvanceDay();
            Assert.AreEqual(45f, p.Morale, 1.5f);
        }

        [Test]
        public void Benched_LowersTheTarget_PlayingRaisesIt()
        {
            var sim = NewClubWithPlayer(out var p);
            var other = new List<ClubPlayer>();
            for (int i = 0; i < 3; i++) sim.Club.AfterLeagueMatch(other, true, sim.Day);
            sim.Club.MoraleTarget(p, sim.Day, out _, out float playing);
            Assert.AreEqual(-12f, playing, 1e-4, "3 matches benched × 4");
            sim.Club.AfterLeagueMatch(new List<ClubPlayer> { p }, true, sim.Day);
            sim.Club.MoraleTarget(p, sim.Day, out _, out playing);
            Assert.AreEqual(6f, playing, 1e-4);
            Assert.AreEqual(63f, p.Morale, 1e-4, "a win lifts the lineup by 3");
        }

        [Test]
        public void LowMorale_SlowsTraining_AndWeakensMatchPlay()
        {
            var sim = NewClubWithPlayer(out var p);
            p.Skill = 30f; p.Potential = 80;
            float normal = sim.Club.DailyGain(p, 1f);
            float match = sim.Club.MatchSkill(p);
            Assert.AreEqual(30f, match, 1e-4, "start morale is neutral in matches");
            p.Morale = 30f;
            Assert.AreEqual(normal * 0.85f, sim.Club.DailyGain(p, 1f), 1e-5);
            Assert.Less(sim.Club.MatchSkill(p), match);
            p.Morale = 90f;
            Assert.AreEqual(normal * 1.1f, sim.Club.DailyGain(p, 1f), 1e-5);
            Assert.Greater(sim.Club.MatchSkill(p), match);
        }

        [Test]
        public void VeryLowMorale_Warns_ThenThePlayerLeaves()
        {
            var sim = NewClubWithPlayer(out var p);
            p.Morale = 10f;
            ClubPlayer warned = null, left = null;
            sim.Club.PlayerUnhappy += x => warned = x;
            sim.Club.PlayerLeft += x => left = x;
            sim.AdvanceDay();
            Assert.AreSame(p, warned);
            Assert.AreEqual(sim.Day + 14, p.QuitDay);
            for (int i = 0; i < 14 && left == null; i++) sim.AdvanceDay();
            Assert.AreSame(p, left);
            Assert.IsFalse(sim.Club.Players.Contains(p));
        }

        [Test]
        public void Talking_LiftsMorale_KeepsAnUnhappyPlayer_AndHasACooldown()
        {
            var sim = NewClubWithPlayer(out var p);
            p.Morale = 15f;
            sim.AdvanceDay(); // warned
            Assert.GreaterOrEqual(p.QuitDay, 0);
            bool stays = false;
            sim.Club.PlayerStays += _ => stays = true;
            p.Morale = 25f;
            Assert.IsTrue(sim.TryTalkToPlayer(p.Id, out string reason), reason);
            Assert.AreEqual(35f, p.Morale, 1e-4);
            Assert.IsTrue(stays);
            Assert.AreEqual(-1, p.QuitDay);
            Assert.IsFalse(sim.TryTalkToPlayer(p.Id, out reason));
            StringAssert.Contains("14 days", reason);
        }

        [Test]
        public void LowMorale_AsksMoreAtRenewal()
        {
            var sim = NewClubWithPlayer(out var p);
            p.Morale = 30f; p.QuitDay = -1;
            int market = sim.Club.MarketWage(p);
            p.ContractEndDay = sim.Day + 1;
            p.Morale = 30f;
            sim.AdvanceDay();
            Assert.AreEqual(UnityEngine.Mathf.RoundToInt(sim.Club.MarketWage(p) * 1.2f), p.Wage);
        }

        [Test]
        public void Save_RoundTrip_KeepsCareer_AndOldSavesGetDefaults()
        {
            var sim = NewClubWithPlayer(out var p);
            p.Morale = 33f; p.RetireDay = 400; p.BenchRun = 2; p.LastPlayedDay = 5; p.LastTalkDay = 3;
            string json = SaveService.ToJson(sim.CreateSaveData());
            Assert.IsTrue(SaveService.TryFromJson(json, out var data, out string error), error);
            var copy = new ClubSimulation(0, _data.Find, new ClubSettings(), 1u);
            copy.AddFacility(_data.Facility(1, 0, 1));
            CollectionAssert.IsEmpty(copy.Restore(data));
            var q = copy.Club.Players[0];
            Assert.AreEqual(33f, q.Morale, 1e-4);
            Assert.AreEqual(p.BirthDay, q.BirthDay);
            Assert.AreEqual(400, q.RetireDay);
            Assert.AreEqual(-1, q.QuitDay);
            Assert.AreEqual(2, q.BenchRun);
            Assert.AreEqual(5, q.LastPlayedDay);
            Assert.AreEqual(3, q.LastTalkDay);

            // A save from before PLAYER-002: no career fields.
            data.club.players[0].careerSet = false;
            data.club.players[0].quitDay = 0; data.club.players[0].retireDay = 0; data.club.players[0].morale = 0f;
            var old = new ClubSimulation(0, _data.Find, new ClubSettings(), 1u);
            old.AddFacility(_data.Facility(1, 0, 1));
            CollectionAssert.IsEmpty(old.Restore(data));
            var o = old.Club.Players[0];
            Assert.AreEqual(60f, o.Morale, 1e-4);
            Assert.AreEqual(-1, o.QuitDay);
            Assert.AreEqual(-1, o.RetireDay);
            Assert.AreEqual(Club.BirthDayOf(o.Id), o.BirthDay);
        }
    }
}
