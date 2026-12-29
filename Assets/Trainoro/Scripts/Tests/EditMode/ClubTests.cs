using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;

namespace Trainoro.Tests
{
    /// <summary>M4: coaches, squad players, training, reputation, finance history, goals and the v5 save.</summary>
    public class ClubTests
    {
        TestData _data;

        [SetUp]
        public void SetUp() => _data = new TestData();

        [TearDown]
        public void TearDown() => _data.Dispose();

        ClubSimulation NewClub(out FacilityState hall, int money = 5000, int level = 1, int members = 3, int tables = 1, uint seed = 7u)
        {
            var sim = new ClubSimulation(money, _data.Find, new ClubSettings(), seed);
            hall = _data.Facility(level, members, tables);
            sim.AddFacility(hall);
            sim.EnsureStarted();
            return sim;
        }

        static Coach Candidate(ClubSimulation sim, CoachRole role) => sim.Club.CoachCandidates.First(c => c.Role == role);

        // ---------------------------------------------------------------- Start

        [Test]
        public void NewClub_HasNeutralReputation_AndFirstCandidates()
        {
            var sim = NewClub(out var hall);
            Assert.AreEqual(0f, sim.Club.Reputation);
            Assert.AreEqual(1f, hall.Effects.priceMultiplier);
            Assert.AreEqual(0f, hall.Effects.coachingBonus);
            Assert.AreEqual(2, sim.Club.CoachCandidates.Count(c => c.Role == CoachRole.Club));
            Assert.AreEqual(2, sim.Club.CoachCandidates.Count(c => c.Role == CoachRole.Performance));
            Assert.AreEqual(3, sim.Club.PlayerCandidates.Count);
            Assert.IsTrue(sim.Club.CoachCandidates.All(c => c.Stars == 1), "Reputation 0 → only 1-rated coaches on the market");
            Assert.AreEqual(8, sim.Club.NextRefreshDay); // day 1 + 7
        }

        [Test]
        public void SameSeed_GivesSameCandidates()
        {
            var a = NewClub(out _, seed: 99u);
            var b = NewClub(out _, seed: 99u);
            CollectionAssert.AreEqual(a.Club.PlayerCandidates.Select(p => $"{p.Name}/{p.Skill}/{p.Potential}/{p.Age}").ToList(),
                                      b.Club.PlayerCandidates.Select(p => $"{p.Name}/{p.Skill}/{p.Potential}/{p.Age}").ToList());
        }

        // ---------------------------------------------------------------- Coaches

        [Test]
        public void HireCoach_ChargesSigningFee_AndWagesDaily()
        {
            var sim = NewClub(out _, money: 1000);
            var c = Candidate(sim, CoachRole.Club); // 1 star: $18 + $10 = $28/day, signing 5 days = $140
            Assert.AreEqual(28, c.Wage);
            Assert.IsTrue(sim.TryHireCoach(c.Id, out string reason), reason);
            Assert.AreEqual(860, sim.Ledger.Money);
            Assert.AreEqual(-140, sim.Ledger.Finance.Open.Get(FinanceCategory.Signings));
            Assert.IsFalse(sim.Club.CoachCandidates.Contains(c));
            Assert.AreEqual(1, sim.Club.Coaches.Count);

            sim.AdvanceDay();
            Assert.AreEqual(-28, sim.Ledger.Finance.LastDay.Get(FinanceCategory.Wages));
            Assert.AreEqual(28, sim.Club.DailyWages);
        }

        [Test]
        public void PerformanceCoach_NeedsHallLevel2()
        {
            var sim = NewClub(out _, level: 1);
            var c = Candidate(sim, CoachRole.Performance);
            Assert.IsFalse(sim.TryHireCoach(c.Id, out string reason));
            StringAssert.Contains("hall level 2", reason);
            Assert.AreEqual(5000, sim.Ledger.Money);
        }

        [Test]
        public void Hire_RefusedWhenSlotsFullOrUnaffordable_NotCharged()
        {
            var sim = NewClub(out _, money: 100);
            var c = Candidate(sim, CoachRole.Club);
            Assert.IsFalse(sim.TryHireCoach(c.Id, out string reason));
            StringAssert.StartsWith("Need $", reason);
            Assert.AreEqual(100, sim.Ledger.Money);

            sim = NewClub(out _, money: 5000, level: 1); // L1: 1 + 1 = 2 slots
            foreach (var cc in sim.Club.CoachCandidates.Where(x => x.Role == CoachRole.Club).ToList())
                Assert.IsTrue(sim.TryHireCoach(cc.Id, out _));
            sim.Club.RefreshCandidates(sim.Day);
            Assert.IsFalse(sim.TryHireCoach(Candidate(sim, CoachRole.Club).Id, out reason));
            StringAssert.Contains("slots", reason);
        }

        [Test]
        public void Dismiss_PaysSeverance_IntoDebtIfNeedBe()
        {
            var sim = NewClub(out _, money: 168); // signing $140 leaves $28 < severance $84
            var c = Candidate(sim, CoachRole.Club);
            Assert.IsTrue(sim.TryHireCoach(c.Id, out _));
            Assert.IsTrue(sim.TryDismissCoach(c.Id, out string reason), reason);
            Assert.AreEqual(28 - 84, sim.Ledger.Money, "KI-146: a broke club can still cut its wages");
            Assert.AreEqual(0, sim.Club.Coaches.Count);
        }

        [Test]
        public void ClubCoach_BonusScalesWithStarsAndCoverage_AndRaisesMemberTarget()
        {
            var sim = NewClub(out var hall, members: 10);
            float before = hall.EvaluateHappiness().memberTarget;
            Assert.IsTrue(sim.TryHireCoach(Candidate(sim, CoachRole.Club).Id, out _));
            // 1 star covers 25 ≥ 10 members: 1/5 × 15 = 3 points.
            Assert.AreEqual(3f, sim.Club.CoachingBonus(10), 1e-4);
            Assert.AreEqual(3f, hall.Effects.coachingBonus, 1e-4);
            Assert.AreEqual(before + 3f, hall.EvaluateHappiness().memberTarget, 1e-3);
            Assert.AreEqual(1.5f, sim.Club.CoachingBonus(50), 1e-4); // only half covered
        }

        // ---------------------------------------------------------------- Squad & training

        [Test]
        public void SignPlayer_FeeIsTenDaysWage_SquadCapped()
        {
            var sim = NewClub(out _, money: 100000);
            var p = sim.Club.PlayerCandidates[0];
            int fee = p.Wage * 10;
            Assert.IsTrue(sim.TrySignPlayer(p.Id, out string reason), reason);
            Assert.AreEqual(100000 - fee, sim.Ledger.Money);
            for (int i = 0; sim.Club.Players.Count < 8 && i < 10; i++)
            {
                if (sim.Club.PlayerCandidates.Count == 0) sim.Club.RefreshCandidates(sim.Day);
                sim.TrySignPlayer(sim.Club.PlayerCandidates[0].Id, out _);
            }
            Assert.AreEqual(8, sim.Club.Players.Count);
            if (sim.Club.PlayerCandidates.Count == 0) sim.Club.RefreshCandidates(sim.Day);
            Assert.IsFalse(sim.TrySignPlayer(sim.Club.PlayerCandidates[0].Id, out reason));
            StringAssert.Contains("Squad full", reason);
            Assert.IsTrue(sim.TryReleasePlayer(sim.Club.Players[0].Id));
            Assert.AreEqual(7, sim.Club.Players.Count);
        }

        [Test]
        public void Training_FasterWithCoach_NeverAbovePotential()
        {
            var sim = NewClub(out var hall, money: 100000, level: 2);
            var club = sim.Club;
            var p = club.PlayerCandidates[0];
            Assert.IsTrue(sim.TrySignPlayer(p.Id, out _));
            float alone = club.DailyGain(p, hall.TrainingQuality);
            Assert.IsTrue(sim.TryHireCoach(Candidate(sim, CoachRole.Performance).Id, out string reason), reason);
            Assert.AreNotEqual(0, p.CoachId);
            float coached = club.DailyGain(p, hall.TrainingQuality);
            Assert.AreEqual(0.8f / 0.4f, coached / alone, 1e-3); // 1-star coach 0.6 + 0.2 vs alone 0.4

            float start = p.Skill;
            sim.AdvanceDay();
            Assert.AreEqual(start + coached, p.Skill, 1e-3);
            club.Settings.baseSkillGain = 0.3f; // quick, or the player grows old before the end
            for (int i = 0; i < 2000; i++) sim.AdvanceDay();
            Assert.AreEqual(p.Potential, p.Skill, 1e-3);
        }

        [Test]
        public void PerformanceCoach_TrainsAtMostFourPlayers()
        {
            var sim = NewClub(out _, money: 100000, level: 2);
            for (int i = 0; i < 5; i++)
            {
                if (sim.Club.PlayerCandidates.Count == 0) sim.Club.RefreshCandidates(sim.Day);
                Assert.IsTrue(sim.TrySignPlayer(sim.Club.PlayerCandidates[0].Id, out _));
            }
            var coach = Candidate(sim, CoachRole.Performance);
            Assert.IsTrue(sim.TryHireCoach(coach.Id, out _));
            Assert.AreEqual(4, sim.Club.Players.Count(p => p.CoachId == coach.Id));
            Assert.AreEqual(0, sim.Club.Players[4].CoachId);
            Assert.IsTrue(sim.TryHireCoach(Candidate(sim, CoachRole.Performance).Id, out _));
            Assert.IsTrue(sim.Club.Players.All(p => p.CoachId != 0));
        }

        // ---------------------------------------------------------------- Reputation

        [Test]
        public void Reputation_TargetBreakdown_AndDailyDrift()
        {
            var sim = NewClub(out var hall, members: 10);
            var b = sim.Club.EvaluateReputation(hall);
            Assert.AreEqual(6f, b.hallLevel, 1e-4);           // L1 × 6
            Assert.AreEqual(15f * 10 / 40f, b.size, 1e-4);     // 3.75
            Assert.AreEqual(1.5f, b.mood, 1e-3);              // 15 × size 0.25 × (70 − 50) / 50
            Assert.AreEqual(0f, b.squad);
            Assert.AreEqual(0f, b.coaches);

            sim.AdvanceDay();
            var after = sim.Club.LastReputation;
            Assert.AreEqual(after.target * 0.01f, sim.Club.Reputation, 1e-3);
        }

        [Test]
        public void ReputationEffects_RaiseJoinsVisitorsAndFairPrices()
        {
            var e = new Club(new ClubSettings(), 1u).EffectsFor(10); // reputation 0
            Assert.AreEqual(1f, e.joinMultiplier);
            Assert.AreEqual(1f, e.visitorMultiplier);
            Assert.AreEqual(1f, e.priceMultiplier);

            var sim = NewClub(out var hall);
            int fairBefore = hall.FairMemberFee; // $10
            hall.SetEffects(new ClubEffects { joinMultiplier = 1.4f, visitorMultiplier = 1.3f, priceMultiplier = 1.25f });
            Assert.AreEqual(10, fairBefore);
            Assert.AreEqual(13, hall.FairMemberFee);   // 12.5 → 13
            Assert.AreEqual(19, hall.FairVisitPrice);  // 15 × 1.25 = 18.75
        }

        [Test]
        public void SquadSkillAndCoaches_RaiseReputationTarget()
        {
            var sim = NewClub(out var hall, money: 100000, level: 2);
            float before = sim.Club.EvaluateReputation(hall).target;
            var p = sim.Club.PlayerCandidates[0];
            sim.TrySignPlayer(p.Id, out _);
            var b = sim.Club.EvaluateReputation(hall);
            Assert.AreEqual(0.35f * p.Skill / 4f, b.squad, 1e-3);
            sim.TryHireCoach(Candidate(sim, CoachRole.Club).Id, out _);
            Assert.AreEqual(1.5f, sim.Club.EvaluateReputation(hall).coaches, 1e-4);
            Assert.Greater(sim.Club.EvaluateReputation(hall).target, before);
        }

        [Test]
        public void Candidates_RefreshWeekly()
        {
            var sim = NewClub(out _);
            var first = sim.Club.PlayerCandidates[0];
            for (int i = 0; i < 6; i++) sim.AdvanceDay(); // day 7
            Assert.AreSame(first, sim.Club.PlayerCandidates[0]);
            sim.AdvanceDay(); // day 8
            Assert.IsFalse(sim.Club.PlayerCandidates.Contains(first));
            Assert.AreEqual(15, sim.Club.NextRefreshDay);
        }

        // ---------------------------------------------------------------- Finance

        [Test]
        public void Finance_RecordsCategoriesPerDay_KeepsThirtyDays()
        {
            var sim = NewClub(out var hall, money: 5000, members: 10);
            Assert.IsTrue(hall.TryBuy(_data.Mini, 30, 2, 0, sim.Ledger, out _, out string reason), reason);
            sim.AdvanceDay();
            var d = sim.Ledger.Finance.LastDay;
            Assert.AreEqual(2, d.Day);
            Assert.AreEqual(-180, d.Get(FinanceCategory.Equipment));
            Assert.AreEqual(-25, d.Get(FinanceCategory.Upkeep));
            Assert.Greater(d.Get(FinanceCategory.MemberFees), 0);
            Assert.AreEqual(d.Income - d.Expenses, d.Net);
            for (int i = 0; i < 40; i++) sim.AdvanceDay();
            Assert.AreEqual(FinanceHistory.MaxDays, sim.Ledger.Finance.Days.Count);
            Assert.AreEqual(7, sim.Ledger.Finance.Total(7).Day);
            Assert.AreEqual(-7 * 25, sim.Ledger.Finance.Total(7).Get(FinanceCategory.Upkeep));
        }

        // ---------------------------------------------------------------- Goals

        [Test]
        public void Goals_OffByDefault_WhenOnCompleteInOrderAndPayOnce()
        {
            var sim = NewClub(out var hall, money: 1000, members: 9);
            sim.CheckGoals();
            Assert.AreEqual(0, sim.Club.GoalIndex);
            Assert.AreEqual(1000, sim.Ledger.Money);

            sim.GoalsEnabled = true;
            sim.CheckGoals(); // goal 1 needs 2 tables; 5 members (has 9) waits for its turn
            Assert.AreEqual(0, sim.Club.GoalIndex);

            var cell = TestData.TableCell(1);
            Assert.IsTrue(hall.TryBuy(_data.Table, cell.x, cell.y, 0, sim.Ledger, out _, out _)); // facility Changed → goal check
            Assert.AreEqual(1, sim.Club.GoalIndex);
            Assert.AreEqual(1000 - 400 + 100, sim.Ledger.Money);
            Assert.AreEqual(100, sim.Ledger.Finance.Open.Get(FinanceCategory.Rewards));
            sim.CheckGoals();
            Assert.AreEqual(700, sim.Ledger.Money, "paid once");
        }

        [Test]
        public void Goals_SigningPlayer_CompletesGoalImmediately()
        {
            // Found in Play Mode: the fee is paid before the player joins, so the goal waited for the next day.
            var sim = NewClub(out _, money: 100000, level: 2, members: 10, tables: 2);
            sim.GoalsEnabled = true;
            sim.CheckGoals();
            Assert.AreEqual(1, sim.Club.GoalIndex); // 2 tables
            foreach (var p in sim.Club.PlayerCandidates.Take(3).ToList()) Assert.IsTrue(sim.TrySignPlayer(p.Id, out _));
            Assert.AreEqual(3, sim.Club.GoalIndex); // three players, and 5 members were there already
        }

        // ---------------------------------------------------------------- Save

        [Test]
        public void Save_RoundTrip_RestoresClubFinanceAndRandomState()
        {
            var sim = NewClub(out _, money: 100000, level: 2, members: 10);
            sim.TrySignPlayer(sim.Club.PlayerCandidates[0].Id, out _);
            sim.TryHireCoach(Candidate(sim, CoachRole.Performance).Id, out _);
            sim.GoalsEnabled = true;
            for (int i = 0; i < 10; i++) sim.AdvanceDay();

            string json = SaveService.ToJson(sim.CreateSaveData());
            Assert.IsTrue(SaveService.TryFromJson(json, out var data, out string error), error);

            var copy = new ClubSimulation(0, _data.Find, new ClubSettings(), 1u);
            copy.AddFacility(_data.Facility(1, 0, 1));
            CollectionAssert.IsEmpty(copy.Restore(data));

            Assert.AreEqual(sim.Club.Reputation, copy.Club.Reputation, 1e-4);
            Assert.AreEqual(sim.Club.GoalIndex, copy.Club.GoalIndex);
            Assert.AreEqual(sim.Club.Players[0].Name, copy.Club.Players[0].Name);
            Assert.AreEqual(sim.Club.Players[0].Skill, copy.Club.Players[0].Skill, 1e-4);
            Assert.AreEqual(sim.Club.Coaches[0].Id, copy.Club.Players[0].CoachId);
            Assert.AreEqual(sim.Club.PlayerCandidates.Count, copy.Club.PlayerCandidates.Count);
            Assert.AreEqual(sim.Ledger.Finance.Days.Count, copy.Ledger.Finance.Days.Count);
            Assert.AreEqual(sim.Ledger.Finance.LastDay.Net, copy.Ledger.Finance.LastDay.Net);
            Assert.AreEqual(sim.Club.NextRefreshDay, copy.Club.NextRefreshDay);

            // Same RNG state → the next scouting reports match.
            sim.Club.RefreshCandidates(sim.Day);
            copy.Club.RefreshCandidates(copy.Day);
            Assert.AreEqual(sim.Club.PlayerCandidates[0].Name, copy.Club.PlayerCandidates[0].Name);
            Assert.AreEqual(sim.Club.PlayerCandidates[0].Id, copy.Club.PlayerCandidates[0].Id);
        }

        [Test]
        public void V4Save_StartsClubFresh_MarksAchievedGoalsWithoutRewards()
        {
            const string v4 = "{\"version\":4,\"day\":300,\"money\":5000,\"facilities\":[{\"id\":\"training_hall\",\"level\":2,\"members\":15," +
                              "\"hasLayout\":true,\"nextItemId\":3,\"memberFee\":10,\"visitPrice\":15,\"memberHappiness\":75,\"visitorHappiness\":75,\"items\":[" +
                              "{\"id\":1,\"equipmentId\":\"table_club\",\"x\":4,\"y\":2,\"rotation\":0,\"colorIndex\":0}," +
                              "{\"id\":2,\"equipmentId\":\"table_club\",\"x\":18,\"y\":2,\"rotation\":0,\"colorIndex\":0}]}]}";
            Assert.IsTrue(SaveService.TryFromJson(v4, out var data, out string error), error);
            Assert.AreEqual(SaveData.CurrentVersion, data.version);
            Assert.IsFalse(data.hasClub);

            var sim = new ClubSimulation(0, _data.Find, new ClubSettings(), 3u) { GoalsEnabled = true };
            var hall = _data.Facility(1, 0, 0);
            sim.AddFacility(hall);
            CollectionAssert.IsEmpty(sim.Restore(data));
            Assert.AreEqual(2, hall.Tables);
            Assert.AreEqual(0f, sim.Club.Reputation);
            Assert.AreEqual(3, sim.Club.PlayerCandidates.Count);
            Assert.AreEqual("squad3", sim.CurrentGoal.Id);
            Assert.AreEqual(5, sim.Club.GoalsDone, "second table, 5, 10 and 15 members and Club Hall were already achieved");
            Assert.AreEqual(5000, sim.Ledger.Money, "no rewards for old achievements");
        }

        // ---------------------------------------------------------------- PACE-001: the longer goal list

        static ClubSimulation OldSave(TestData data, int goalIndex, int members, int level, int tables, out int money)
        {
            var sim = new ClubSimulation(5000, data.Find, new ClubSettings(), 3u);
            sim.AddFacility(data.Facility(level, members, tables));
            sim.EnsureStarted();
            var save = sim.CreateSaveData();
            save.club.goalIndex = goalIndex; save.club.goalList = 0; save.club.goalsSettled = null; // as the last version wrote it
            var copy = new ClubSimulation(0, data.Find, new ClubSettings(), 3u) { GoalsEnabled = true };
            copy.AddFacility(data.Facility(1, 0, 1));
            copy.Restore(save);
            money = copy.Ledger.Money;
            copy.CheckGoals();
            return copy;
        }

        [Test]
        public void GoalIds_AreUnique_AndTheOldListIsKnown()
        {
            Assert.AreEqual(Goals.All.Count, Goals.All.Select(g => g.Id).Distinct().Count());
            foreach (var id in Goals.PaidBefore(9).Concat(Goals.PaidBefore(10))) Assert.IsTrue(Goals.All.Any(g => g.Id == id), id);
        }

        [Test]
        public void AnOlderClub_NeverGetsARewardTwice_AndKeepsItsProgress()
        {
            for (int old = 0; old <= 12; old++)
            {
                // Paid for members and Club Hall once, but it has lost members since: still done.
                var sim = OldSave(_data, old, 3, 2, 2, out int money);
                Assert.AreEqual(5000, money);
                Assert.AreEqual(5000, sim.Ledger.Money, $"old goal {old}: no reward on loading");
                foreach (var id in Goals.PaidBefore(old))
                    Assert.IsTrue(sim.CurrentGoal == null || (sim.CurrentGoal.Id != id), $"{old}: {id} asked again");
                Assert.GreaterOrEqual(sim.Club.GoalsDone, Goals.PaidBefore(old).Count());
                if (old >= 10) Assert.IsNull(sim.CurrentGoal, "a finished list stays finished");
            }
        }

        [Test]
        public void AnOlderClub_GoesOnWithWhatIsNew_ThenItsOldGoal()
        {
            var sim = OldSave(_data, 6, 12, 2, 2, out _); // was at "Reach reputation 25"
            Assert.AreEqual("play", sim.CurrentGoal.Id);
            int before = sim.Ledger.Money, done = sim.Club.GoalsDone;
            sim.Club.RecordManagerMatch(false);
            sim.CheckGoals();
            Assert.AreEqual(before + 100, sim.Ledger.Money);
            Assert.AreEqual(done + 1, sim.Club.GoalsDone);
            Assert.AreEqual("table3", sim.CurrentGoal.Id, "10 members were reached before");
            var copy = new ClubSimulation(0, _data.Find, new ClubSettings(), 1u);
            copy.AddFacility(_data.Facility(1, 0, 1));
            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out _));
            copy.Restore(data);
            Assert.AreEqual("table3", copy.CurrentGoal.Id);
            Assert.AreEqual(done + 1, copy.Club.GoalsDone, "what is settled is saved");
        }

        // ---------------------------------------------------------------- PACE-002: open goals, scout's tip

        static ClubSimulation AtGoal(TestData data, string id, int list = Goals.ListVersion, int level = 2)
        {
            var sim = new ClubSimulation(5000, data.Find, new ClubSettings(), 3u);
            sim.AddFacility(data.Facility(level, 3, 2));
            sim.EnsureStarted();
            var save = sim.CreateSaveData();
            save.club.goalsSettled = new List<string>();
            save.club.goalList = list;
            save.club.goalIndex = list == 1 ? Enumerable.Range(0, 22).First(i => Goals.DoneInSecondList(i + 1).Last() == id) : Enumerable.Range(0, Goals.All.Count).First(i => Goals.All[i].Id == id);
            var copy = new ClubSimulation(0, data.Find, new ClubSettings(), 3u) { GoalsEnabled = true };
            copy.AddFacility(data.Facility(1, 0, 1));
            copy.Restore(save);
            return copy;
        }

        [Test]
        public void OpenGoals_NeverHoldUpTheList_AndPayWhenReached()
        {
            var sim = AtGoal(_data, "win1");
            sim.CheckGoals();
            Assert.AreEqual("members15", sim.CurrentGoal.Id, "the list goes on without the win");
            var open = new List<Goal>();
            sim.OpenGoals(open);
            CollectionAssert.AreEqual(new[] { "win1" }, open.Select(g => g.Id));
            int money = sim.Ledger.Money, done = sim.Club.GoalsDone;
            var save = sim.CreateSaveData();
            save.league.totalWins = 1;
            sim.Restore(save);
            sim.CheckGoals(); sim.CheckGoals();
            Assert.AreEqual(money + 200, sim.Ledger.Money, "paid once");
            Assert.AreEqual(done + 1, sim.Club.GoalsDone);
            Assert.AreEqual("members15", sim.CurrentGoal.Id);
            sim.OpenGoals(open);
            Assert.IsEmpty(open);
            var again = new ClubSimulation(0, _data.Find, new ClubSettings(), 1u) { GoalsEnabled = true };
            again.AddFacility(_data.Facility(1, 0, 1));
            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out _));
            again.Restore(data); again.CheckGoals();
            Assert.AreEqual(money + 200, again.Ledger.Money);
            Assert.AreEqual(done + 1, again.Club.GoalsDone);
        }

        [Test]
        public void OnlyOpenGoalsLeft_TheFirstOneLeads_TheListEnds()
        {
            var sim = AtGoal(_data, "skill40");
            var open = new List<Goal>();
            sim.OpenGoals(open);
            Assert.AreEqual("skill40", sim.CurrentGoal.Id);
            Assert.IsEmpty(open);
            sim = AtGoal(_data, "sponsor");
            sim.OpenGoals(open);
            Assert.AreEqual("sponsor", sim.CurrentGoal.Id);
            CollectionAssert.AreEqual(new[] { "rep25", "members40", "skill40" }, open.Select(g => g.Id));
        }

        [Test]
        public void ASaveOfTheSecondList_KeepsItsPlace_AndIsNotPaidForWhatIsNew()
        {
            for (int i = 0; i < 22; i++)
            {
                string id = Goals.DoneInSecondList(i + 1).Last();
                var sim = AtGoal(_data, id, 1);
                foreach (var d in Goals.DoneInSecondList(i)) Assert.AreNotEqual(d, sim.CurrentGoal.Id);
                Assert.GreaterOrEqual(sim.Club.GoalsDone, i, id);
                Assert.AreEqual(5000, sim.Ledger.Money);
                if (!Goals.All.First(g => g.Id == id).Open) Assert.AreEqual(id, sim.CurrentGoal.Id);
            }
            CollectionAssert.AreEquivalent(Goals.All.Select(g => g.Id), Goals.DoneInSecondList(22), "a finished list stays finished");
        }

        static ClubSimulation Squad(TestData data, int money, (float skill, int potential)[] squad, (float skill, int potential)[] scouted)
        {
            var sim = new ClubSimulation(money, data.Find, new ClubSettings(), 3u);
            sim.AddFacility(data.Facility(2, 3, 2));
            sim.EnsureStarted();
            var save = sim.CreateSaveData();
            int id = 900;
            PlayerSaveData P((float skill, int potential) x) => new PlayerSaveData { id = id++, name = $"P{id}", age = 20, skill = x.skill, potential = x.potential, wage = 5, contractEndDay = 9999 };
            save.club.players = squad.Select(P).ToList();
            save.club.playerCandidates = scouted.Select(P).ToList();
            sim.Restore(save);
            return sim;
        }

        [Test]
        public void ScoutTip_NamesAClearlyBetterPlayer_AndSwapsThemInOneStep()
        {
            var five = new[] { (20f, 40), (18f, 35), (12f, 20), (22f, 41), (17f, 38) };
            var sim = Squad(_data, 5000, five, new[] { (14f, 22), (24f, 45), (19f, 30) });
            var tip = sim.Club.ScoutTip(5000, out var old);
            Assert.AreEqual(24f, tip.Skill); Assert.AreEqual(12f, old.Skill);
            Assert.AreNotSame(tip, sim.Club.ScoutTip(sim.Club.PlayerSigningFee(tip), out _), "not with the last money");
            int fee = sim.Club.PlayerSigningFee(tip);
            Assert.IsTrue(sim.TryReplacePlayer(tip.Id, old.Id, out string why), why);
            Assert.AreEqual(5, sim.Club.Players.Count);
            Assert.IsFalse(sim.Club.Players.Any(p => p.Id == old.Id));
            Assert.AreEqual(5000 - fee, sim.Ledger.Money);
            Assert.IsNull(Squad(_data, 5000, five, new[] { (13f, 22) }).Club.ScoutTip(5000, out _), "hardly better: no tip");
            Assert.IsNotNull(Squad(_data, 5000, five.Take(3).ToArray(), new[] { (24f, 45) }).Club.ScoutTip(5000, out old));
            Assert.IsNull(old, "room in the squad: nobody has to go");
        }

        [Test]
        public void ReplacePlayer_WithoutTheMoney_ReleasesNobody()
        {
            var sim = Squad(_data, 10, new[] { (20f, 40), (12f, 20) }, new[] { (24f, 45) });
            Assert.IsFalse(sim.TryReplacePlayer(sim.Club.PlayerCandidates[0].Id, sim.Club.Players[1].Id, out _));
            Assert.AreEqual(2, sim.Club.Players.Count);
            Assert.AreEqual(10, sim.Ledger.Money);
        }

        // ---------------------------------------------------------------- Balance

        /// <summary>
        /// Scripted 150-day run with a sensible strategy (fair prices, tables when affordable, upgrades, a club coach,
        /// a performance coach and four squad players). Checks the core loop stays solvent and grows. Numbers are a
        /// regression guard for the prototype tuning, not a design target.
        /// </summary>
        [TestCase(false)]
        [TestCase(true)]
        public void BalanceRun_150Days_StaysSolvent_AndReputationGrows(bool fullStaff)
        {
            var sim = new ClubSimulation(1000, _data.Find, new ClubSettings(), 42u) { GoalsEnabled = true };
            var hall = _data.Facility(1, 0, 1);
            sim.AddFacility(hall);
            sim.EnsureStarted();
            hall.SetMaintenanceStaff(1); // MAINT-001: a sensible club keeps its tables in repair
            int lowest = sim.Ledger.Money;

            for (int day = 1; day <= 150; day++)
            {
                hall.SetMemberFee(hall.FairMemberFee);
                hall.SetVisitPrice(hall.FairVisitPrice);
                int money = sim.Ledger.Money;
                int tables = hall.Tables;
                if (tables < 6 && hall.Members >= hall.Capacity - 2 && money >= 400 + 300)
                {
                    var c = TestData.TableCell(tables);
                    hall.TryBuy(_data.Table, c.x, c.y, 0, sim.Ledger, out _, out _);
                }
                else if (!hall.IsUpgrading && !hall.IsMaxLevel && hall.Level < 4 && tables >= hall.Level + 1 && money >= hall.Next.upgradeCost + 500)
                    hall.TryUpgrade(sim.Ledger);
                else if (hall.Members >= 15 && !sim.Club.Coaches.Any(x => x.Role == CoachRole.Club) && money >= 800)
                    sim.TryHireCoach(Candidate(sim, CoachRole.Club).Id, out _);
                else if (hall.Level >= 2 && !sim.Club.Coaches.Any(x => x.Role == CoachRole.Performance) && money >= 1500
                         && sim.Club.CoachCandidates.Any(x => x.Role == CoachRole.Performance))
                    sim.TryHireCoach(Candidate(sim, CoachRole.Performance).Id, out _);
                else if (fullStaff && hall.Level >= 4 && sim.Club.Coaches.Count < sim.Club.CoachSlots(hall.Level) && sim.Club.CoachCandidates.Count > 0 && money >= 3000)
                    sim.TryHireCoach(sim.Club.CoachCandidates.OrderByDescending(x => x.Stars).First().Id, out _);
                else if (hall.Level >= 2 && sim.Club.Players.Count < (fullStaff && hall.Level >= 4 ? 8 : 4) && sim.Club.PlayerCandidates.Count > 0 && money >= 1500)
                {
                    var best = sim.Club.PlayerCandidates.OrderByDescending(p => p.Potential).First();
                    sim.TrySignPlayer(best.Id, out _);
                }

                sim.AdvanceDay();
                lowest = System.Math.Min(lowest, sim.Ledger.Money);
                if (day % 25 == 0)
                    TestContext.WriteLine($"{(fullStaff ? "full" : "lean")} day {sim.Day,3}: ${sim.Ledger.Money,6}  L{hall.Level} tables {hall.Tables} members {hall.Members,2}/{hall.Capacity,2} " +
                                          $"happy {hall.MemberHappiness:0} rep {sim.Club.Reputation:0.0} coaches {sim.Club.Coaches.Count} squad {sim.Club.Players.Count} " +
                                          $"best skill {(sim.Club.Players.Count > 0 ? sim.Club.Players.Max(p => p.Skill) : 0):0} fee ${hall.MemberFee} net/7d {sim.Ledger.Finance.Total(7).Net} wages/7d {-sim.Ledger.Finance.Total(7).Get(FinanceCategory.Wages)} maint/7d {-sim.Ledger.Finance.Total(7).Get(FinanceCategory.Maintenance)}");
            }

            Assert.GreaterOrEqual(lowest, 0, "money never went negative");
            Assert.GreaterOrEqual(hall.Level, 3);
            Assert.GreaterOrEqual(hall.Members, 40);
            Assert.GreaterOrEqual(sim.Club.Reputation, 25f);
            Assert.Greater(sim.Ledger.Finance.Total(7).Net, 0, "profitable at the end");
            Assert.GreaterOrEqual(sim.Club.GoalsDone, 3); // the script never plays by hand, so it stops at "Play a match yourself"
        }
    }
}
