using System.Linq;
using NUnit.Framework;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>STORY-001 (DR-098): player traits, the arch-rival and letters with a choice.</summary>
    public class StoriesTests
    {
        TestData _data;
        [SetUp] public void SetUp() => _data = new TestData();
        [TearDown] public void TearDown() => _data.Dispose();

        ClubSimulation Club(uint seed = 11u, bool stories = true)
        {
            var sim = new ClubSimulation(50000, _data.Find, new ClubSettings(), seed);
            sim.AddFacility(_data.Facility(3, 20, 3));
            sim.EnsureStarted();
            var save = sim.CreateSaveData();
            save.club.players.Clear(); save.club.reputation = 30f;
            for (int i = 0; i < 4; i++)
                save.club.players.Add(new PlayerSaveData { id = 900 + i, name = $"Player {i}", age = 20, skill = 40, potential = 60, wage = 20, contractEndDay = 9999, morale = 60f });
            sim.Restore(save);
            sim.LeagueEnabled = true;
            sim.Stories.Enabled = stories; sim.Club.TraitsEnabled = stories;
            return sim;
        }

        static void ToLetter(ClubSimulation sim, int max = 80)
        {
            for (int i = 0; i < max && sim.Stories.Open == null; i++) sim.AdvanceDay();
            Assert.IsNotNull(sim.Stories.Open);
        }

        [Test]
        public void Traits_AreFixed_AndSpreadEvenly()
        {
            var groups = Enumerable.Range(1, 4000).GroupBy(PlayerTraits.Of).ToDictionary(g => g.Key, g => g.Count());
            Assert.AreEqual(8, groups.Count);
            Assert.That(groups[PlayerTrait.None], Is.InRange(1100, 1900));
            foreach (var g in groups) { Assert.Greater(g.Value, 250, g.Key.ToString()); if (g.Key != PlayerTrait.None) Assert.IsNotEmpty(PlayerTraits.Text(g.Key)); }
        }

        [Test]
        public void Traits_ChangeTrainingAndBigMatches_OnlyWhenOn()
        {
            int Id(PlayerTrait t) => Enumerable.Range(1000, 500).First(i => PlayerTraits.Of(i) == t);
            var sim = Club();
            var save = sim.CreateSaveData();
            var ids = new[] { Id(PlayerTrait.None), Id(PlayerTrait.TrainsHard), Id(PlayerTrait.Nervous), Id(PlayerTrait.BigMatch) };
            for (int i = 0; i < 4; i++) save.club.players[i].id = ids[i];
            sim.Restore(save);
            ClubPlayer P(int i) => sim.Club.Players.First(p => p.Id == ids[i]);
            float hard = sim.Club.DailyGain(P(1), 1f);
            Assert.AreEqual(sim.Club.MatchSkill(P(2)) - PlayerTraits.BigMatchPoints, sim.Club.MatchSkill(P(2), true), 1e-3f);
            Assert.AreEqual(sim.Club.MatchSkill(P(3)) + PlayerTraits.BigMatchPoints, sim.Club.MatchSkill(P(3), true), 1e-3f);
            sim.Club.TraitsEnabled = false;
            Assert.AreEqual(sim.Club.DailyGain(P(1), 1f) * PlayerTraits.HardGain, hard, 1e-5f);
            Assert.AreEqual(sim.Club.MatchSkill(P(2)), sim.Club.MatchSkill(P(2), true), 1e-5f);
        }

        [Test]
        public void EveryLetter_HasTextAndAnswers_AndEveryAnswerWorks()
        {
            Assert.AreEqual(Stories.Kinds.Length, Stories.Kinds.Select(k => k.Id).Distinct().Count());
            int tried = 0;
            foreach (var kind in Stories.Kinds)
                for (int option = 0; option < 3; option++)
                {
                    var sim = Club((uint)(option + 5));
                    sim.AdvanceDay(); sim.AdvanceDay();
                    var c = new StoryCase { Id = kind.Id };
                    if (kind.Id == "advert") // needs a sponsor
                    {
                        var s = sim.CreateSaveData();
                        s.club.sponsors.Add(new SponsorSaveData { id = 5, name = "Acme", pay = 10, endDay = 900 });
                        sim.Restore(s);
                    }
                    if (!kind.Fits(sim.Stories, c)) { Assert.AreEqual("advert", kind.Id, $"{kind.Id} should fit"); continue; }
                    var save = sim.CreateSaveData();
                    save.stories.open = new StoryCaseSaveData { id = c.Id, player = c.PlayerId, other = c.OtherId, club = c.ClubId, amount = c.Amount, name = c.Name, expires = sim.Day + 3 };
                    sim.Restore(JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(save)));
                    Assert.IsNotNull(sim.Stories.Open, kind.Id);
                    Assert.IsNotEmpty(sim.Stories.TextNow);
                    StringAssert.DoesNotContain("?.", sim.Stories.TextNow);
                    var options = sim.Stories.OptionsNow;
                    Assert.AreEqual(0, options[options.Length - 1].Cost, $"{kind.Id}: the answer nobody gives must be free");
                    if (option >= options.Length) continue;
                    int before = sim.Ledger.Money;
                    string result = sim.Stories.Answer(option);
                    Assert.IsNotEmpty(result, kind.Id);
                    Assert.LessOrEqual(before - sim.Ledger.Money, options[option].Cost);
                    Assert.IsNull(sim.Stories.Open);
                    sim.AdvanceDay();
                    tried++;
                }
            Assert.Greater(tried, 35);
        }

        [Test]
        public void Letters_Come_AndSettleThemselves_WithoutRepeating()
        {
            var sim = Club();
            var seen = new System.Collections.Generic.List<string>();
            sim.Stories.Arrived += c => seen.Add(c.Id);
            for (int i = 0; i < 200; i++) sim.AdvanceDay();
            Assert.That(seen.Count, Is.InRange(8, 16));
            for (int i = 8; i < seen.Count; i++) Assert.IsFalse(seen.Skip(i - 8).Take(8).Contains(seen[i]), seen[i]);
        }

        [Test]
        public void TheArchRival_IsPicked_Remembered_AndSaved()
        {
            var sim = Club();
            for (int i = 0; i < 14 * 7 + 3; i++) sim.AdvanceDay();
            int id = sim.League.ArchRivalId;
            Assert.IsNotNull(sim.League.Rival(id));
            var (won, lost) = sim.Stories.RecordAgainst(id);
            Assert.AreEqual(2, won + lost, "home and away");
            var again = Club(5u);
            again.Restore(JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(sim.CreateSaveData())));
            Assert.AreEqual(id, again.League.ArchRivalId);
            Assert.AreEqual((won, lost), again.Stories.RecordAgainst(id));
        }

        [Test]
        public void ADamagedLetter_IsDropped()
        {
            var sim = Club();
            var save = sim.CreateSaveData();
            save.stories = new StoriesSaveData { rngState = 5, nextDay = 50, open = new StoryCaseSaveData { id = "wrist", player = 77777, expires = 900 }, archRival = 5555 };
            Assert.DoesNotThrow(() => sim.Restore(save));
            Assert.IsNull(sim.Stories.Open);
            Assert.AreEqual(0, sim.League.ArchRivalId);
            save.stories = null;
            Assert.DoesNotThrow(() => sim.Restore(save));
        }

        [Test]
        public void SwitchedOff_NothingChanges()
        {
            var a = Club(stories: false); 
            for (int i = 0; i < 60; i++) a.AdvanceDay();
            Assert.IsNull(a.Stories.Open);
            Assert.AreEqual(0, a.League.ArchRivalId);
        }
    }
}
