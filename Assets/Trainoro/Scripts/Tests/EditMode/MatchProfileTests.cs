using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>TRAIN-001: what strengths and weaknesses do in matches and to the market value.</summary>
    public class MatchProfileTests
    {
        TestData _data;
        [SetUp] public void SetUp() => _data = new TestData();
        [TearDown] public void TearDown() => _data.Dispose();

        static float[] Flat => new float[Attributes.Count];
        static float[] With(PlayerAttribute a, float d) { var p = Flat; p[(int)a] = d; return p; }

        ClubSimulation Club(uint seed, bool attributes)
        {
            var sim = new ClubSimulation(50000, _data.Find, new ClubSettings(), seed);
            sim.AddFacility(_data.Facility(3, 20, 3));
            sim.EnsureStarted();
            var save = sim.CreateSaveData(); save.club.players.Clear();
            for (int i = 0; i < 3; i++) save.club.players.Add(new PlayerSaveData { id = 900 + i, name = $"Player {i}", age = 20, skill = 24, potential = 24, wage = 0, contractEndDay = 9999 });
            sim.Restore(save);
            sim.Club.AttributesEnabled = attributes; sim.LeagueEnabled = true;
            sim.AdvanceDay();
            return sim;
        }

        [Test]
        public void AnAverageProfile_ChangesNothing_AndNobodyGetsMoreThanTheTactic()
        {
            foreach (MatchTactic t in Enum.GetValues(typeof(MatchTactic)))
            {
                Assert.AreEqual(0f, MatchProfile.Game(Flat, Flat, t, 6));
                Assert.AreEqual(0f, MatchProfile.Point(Flat, Flat, t, true, 10, 10, 6));
                Assert.AreEqual(0f, MatchProfile.Point(null, Flat, t, true, 10, 10, 6));
            }
            var rng = new SimRandom(4u); float most = 0f, sum = 0f; const int n = 20000;
            for (int i = 0; i < n; i++)
            {
                float[] P() => MatchProfile.Of(new Athlete { ProfileId = rng.Range(1, 99999), Age = rng.Range(14, 34), Skill = rng.Range(20f, 90f), Potential = 95 });
                float g = MatchProfile.Game(P(), P(), (MatchTactic)rng.Range(0, 4), rng.Range(0, 9));
                most = Mathf.Max(most, Mathf.Abs(g)); sum += Mathf.Abs(g);
            }
            Debug.Log($"effect of a game between random players: {sum / n:0.00} skill points on average, at most {most:0.00}");
            Assert.LessOrEqual(most, MatchTactics.Right + 1e-3f); Assert.Less(sum / n, 1.2f);
            var extreme = Enumerable.Repeat(90f, Attributes.Count).ToArray();
            Assert.AreEqual(3f, MatchProfile.Point(extreme, Flat, MatchTactic.Attack, true, 10, 10, 8));
        }

        [Test]
        public void EachStrength_CountsWhereItBelongs()
        {
            Assert.Greater(MatchProfile.Point(With(PlayerAttribute.Serve, 10f), Flat, MatchTactic.Balanced, true, 0, 0, 0), 1f);
            Assert.AreEqual(0f, MatchProfile.Point(With(PlayerAttribute.Serve, 10f), Flat, MatchTactic.Balanced, false, 0, 0, 0));
            Assert.Greater(MatchProfile.Point(With(PlayerAttribute.Return, 10f), Flat, MatchTactic.Balanced, false, 0, 0, 0), 1f);
            Assert.Less(MatchProfile.Point(Flat, With(PlayerAttribute.Return, 10f), MatchTactic.Balanced, true, 0, 0, 0), -1f);
            var calm = With(PlayerAttribute.Mental, 10f);
            Assert.AreEqual(0f, MatchProfile.Point(calm, Flat, MatchTactic.Balanced, true, 7, 7, 0));
            Assert.Greater(MatchProfile.Point(calm, Flat, MatchTactic.Balanced, true, 8, 8, 0), 1f);
            Assert.AreEqual(0f, MatchProfile.Point(calm, Flat, MatchTactic.Balanced, true, 9, 3, 0));
            var fit = With(PlayerAttribute.Stamina, 10f);
            Assert.AreEqual(0f, MatchProfile.Game(fit, Flat, MatchTactic.Balanced, 0)); Assert.Greater(MatchProfile.Game(fit, Flat, MatchTactic.Balanced, 6), 0.5f);
            Assert.Greater(MatchProfile.Game(With(PlayerAttribute.Topspin, 10f), Flat, MatchTactic.Attack, 0), 0.3f);
            Assert.Greater(MatchProfile.Game(With(PlayerAttribute.Blocking, 10f), Flat, MatchTactic.Defend, 0), 0.3f);
            Assert.Greater(MatchProfile.Game(Flat, With(PlayerAttribute.Backhand, -10f), MatchTactic.Backhand, 0), 0.5f);
        }

        [Test]
        public void LiveWithoutHelp_IsAsHardAsCalculated_AlsoWithProfiles()
        {
            int live = 0, games = 0; double calc = 0; var rng = new SimRandom(9u);
            var sim = Club(3u, true); float k = sim.League.Settings.gameK, noise = sim.League.Settings.formNoise;
            for (uint seed = 1; seed <= 1500; seed++)
            {
                List<LiveMatch.Fighter> Team(string n) => Enumerable.Range(0, 3).Select(i => new LiveMatch.Fighter
                    { Name = n + i, Skill = 50f, Profile = MatchProfile.Of(new Athlete { ProfileId = rng.Range(1, 99999), Age = 20, Skill = 50f, Potential = 80 }) }).ToList();
                var m = new LiveMatch(sim.League, true, "Them", Team("U"), Team("T"), 0f, MatchTactic.Attack, seed * 7919u + 13u);
                foreach (var f in m.Theirs) f.Style = PlayStyle.AllRounder;
                while (!m.Over)
                {
                    int g = m.GameNumber; var (us, them) = (m.Us, m.Them); int was = m.GamesUs;
                    float d = MatchTactics.Bonus(MatchTactic.Attack, m.TheirStyle) + MatchProfile.Game(us.Profile, them.Profile, MatchTactic.Attack, g);
                    double p = 0; for (int i = 0; i < 20; i++) p += League.WinChance(d + rng.Range(-noise, noise), rng.Range(-noise, noise), k) / 20.0;
                    calc += p; games++;
                    m.PlayAlone(); while (!m.Over && m.GameNumber == g) m.PlayPoint();
                    live += m.GamesUs - was;
                }
            }
            Debug.Log($"{games} games: live {live / (double)games:0.000}, calculated {calc / games:0.000}");
            Assert.AreEqual(calc / games, live / (double)games, 0.02);
        }

        [Test]
        public void ARunningMatch_KeepsItsProfiles_AndOneFromBeforeGoesOnWithoutThem()
        {
            var sim = Club(5u, true);
            for (int i = 0; i < 30 && !sim.League.CanPlayLive(sim.Day, sim.Club); i++) sim.AdvanceDay();
            var m = sim.League.BeginLive(sim.Club); Assert.IsNotNull(m.Us.Profile);
            for (int i = 0; i < 15; i++) m.PlayPoint();
            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var d, out _));
            var s = Club(6u, true); s.Restore(d);
            var again = s.League.RunningMatch;
            Assert.AreEqual(m.ProfileEffect, again.ProfileEffect, 1e-3f); Assert.AreEqual(m.NextPointChance, again.NextPointChance, 1e-4f);
            foreach (var f in d.league.liveMatch.ours.Concat(d.league.liveMatch.theirs)) f.profile = null;
            s = Club(6u, true); s.Restore(d);
            Assert.IsNull(s.League.RunningMatch.Us.Profile); Assert.AreEqual(0f, s.League.RunningMatch.ProfileEffect);
            s.League.RunningMatch.Finish();
        }

        [Test]
        public void TheLeaguesLuck_StaysTheSame()
        {
            var a = Club(21u, false); var b = Club(21u, true);
            for (int i = 0; i < 12; i++) { a.AdvanceDay(); b.AdvanceDay(); }
            Assert.AreEqual(a.League.RoundsPlayed, b.League.RoundsPlayed);
            Assert.AreEqual("", a.Club.Players[0].Singles);
            Assert.Greater(b.League.RoundsPlayed, 0); Assert.Greater(b.Club.Players[0].Singles.Length, 0);
            Assert.IsTrue(b.League.Clubs.SelectMany(c => c.Players).Any(p => p.Singles.Length > 0));
            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(b.CreateSaveData()), out var d, out _));
            var s = Club(22u, true); s.Restore(d);
            Assert.AreEqual(b.Club.Players[0].Singles, s.Club.Players[0].Singles);
        }

        [Test]
        public void MarketValue_FollowsStrengths_Weaknesses_AndResults_WithinItsLimits()
        {
            var who = new Athlete { ProfileId = 77, Age = 20, Skill = 50f, Potential = 80 };
            float plain = MatchProfile.ValueFactor(who, "");
            Assert.That(plain, Is.InRange(0.95f, 1.08f));
            Assert.AreEqual(plain + 0.07f, MatchProfile.ValueFactor(who, "1111111111"), 1e-4f);
            Assert.AreEqual(plain - 0.07f, MatchProfile.ValueFactor(who, "0000000000"), 1e-4f);
            Assert.AreEqual(plain, MatchProfile.ValueFactor(who, "1010"), 1e-4f);
            Assert.Less(MatchProfile.ValueFactor(who, "11") - plain, 0.02f, "two singles say little");
            var better = who; better.Improve(who.Weakest, 8f);
            Assert.Greater(MatchProfile.ValueFactor(better, ""), plain);
            string s = ""; for (int i = 0; i < 14; i++) s = MatchProfile.Add(s, i >= 10);
            Assert.AreEqual("0000001111", s); Assert.AreEqual("", MatchProfile.Checked("abc"));
        }
    }
}
