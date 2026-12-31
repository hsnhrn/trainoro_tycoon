using System.Linq;
using NUnit.Framework;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>MAINT-010: the player hears about worn tables before they are out of play, and about broken ones first of all.</summary>
    public class TableTroubleTests
    {
        TestData _data;
        [SetUp] public void SetUp() => _data = new TestData();
        [TearDown] public void TearDown() => _data.Dispose();

        FacilityState Hall(out PlacedItem[] tables, int count = 2)
        {
            var hall = _data.Facility(1, 5, count);
            tables = hall.TrainingTables().ToArray();
            Assert.AreEqual(count, tables.Length);
            return hall;
        }

        [Test]
        public void GoodTables_NoWarning()
        {
            var hall = Hall(out var t);
            t[0].Condition = 61f;
            Assert.AreEqual(TableLevel.Fine, hall.TableTrouble.level);
            TableTrouble.Worst(new[] { hall }, out var where);
            Assert.IsNull(where);
        }

        [Test]
        public void WornTable_WarnsBeforeItBreaks()
        {
            var hall = Hall(out var t);
            t[0].Condition = 58f; t[1].Condition = 55f;
            var w = hall.TableTrouble;
            Assert.AreEqual(TableLevel.Worn, w.level);
            Assert.AreSame(t[1], w.table, "the worst one");
            StringAssert.Contains("55%", w.title);
            StringAssert.Contains("hire maintenance staff", w.advice);
            Assert.IsFalse(w.Urgent);
        }

        [Test]
        public void BrokenTables_ComeBeforeOtherAdvice()
        {
            var hall = Hall(out var t);
            t[1].Condition = 45f;
            Assert.AreEqual(TableLevel.Broken, hall.TableTrouble.level);
            StringAssert.StartsWith("1 table is out of use.", hall.JoinHint());
            t[0].Condition = 48f;
            var w = hall.TableTrouble;
            Assert.AreEqual(TableLevel.NoneLeft, w.level);
            Assert.AreEqual(0, hall.AdmissionLimit, "nobody can play");
            StringAssert.StartsWith("No table can be played on.", hall.JoinHint(), "also with no members and no room");
        }

        [Test]
        public void EnoughStaff_OnlyWarnWhenNothingIsLeft()
        {
            var hall = Hall(out var t);
            hall.SetMaintenanceStaff(2);
            Assert.GreaterOrEqual(hall.StaffRepairPerDay, hall.DailyWearPoints);
            t[0].Condition = 45f;
            Assert.AreEqual(TableLevel.Broken, hall.TableTrouble.level, "MAINT-011: a closed table is always told");
            StringAssert.Contains("staff are on it", hall.TableTrouble.advice);
            t[0].Condition = 55f;
            Assert.AreEqual(TableLevel.Fine, hall.TableTrouble.level, "a worn one is their job");
            t[0].Condition = 45f;
            t[1].Condition = 45f;
            Assert.AreEqual(TableLevel.NoneLeft, hall.TableTrouble.level);
            StringAssert.Contains("staff are on it", hall.TableTrouble.advice);
        }

        [Test]
        public void NetGone_AndTooOld_HaveTheirOwnAdvice()
        {
            var hall = Hall(out var t);
            t[0].Net = 0f;
            StringAssert.Contains("net is worn through", hall.TableTrouble.advice);
            t[0].Net = 100f; t[0].Condition = 45f; t[0].Age = 5000f;
            StringAssert.Contains("replace it", hall.TableTrouble.advice);
        }

        [Test]
        public void WorstHall_IsShown()
        {
            var a = _data.Facility(1, 5, 2, "a"); var b = _data.Facility(1, 5, 2, "b");
            a.TrainingTables().First().Condition = 55f;
            b.TrainingTables().First().Condition = 40f;
            Assert.AreEqual(TableLevel.Broken, TableTrouble.Worst(new[] { a, b }, out var where).level);
            Assert.AreSame(b, where);
        }

        [Test]
        public void ManagersFix_EndsTheAlert()
        {
            var hall = Hall(out var t);
            t[0].Condition = 48f; t[1].Condition = 48f;
            hall.ManagerRepair(t[0]); hall.ManagerRepair(t[1]);
            Assert.AreEqual(TableLevel.Fine, hall.TableTrouble.level);
            Assert.Greater(hall.AdmissionLimit, 0);
        }

        [Test]
        public void NoOtherTip_CoversTheAlert()
        {
            var sim = new ClubSimulation(100000, _data.Find, new ClubSettings(), 5u);
            var hall = _data.Facility(1, 5, 2);
            sim.AddFacility(hall);
            sim.EnsureStarted();
            sim.Tutorial.KnowsItAll(); sim.Tutorial.Restart(); sim.Tutorial.Finish();
            foreach (var h in Tutorial.Hints) if (h.Id != "upgrade" && h.Id != "worn") sim.Tutorial.MarkSeen(h);
            Assert.AreEqual("upgrade", sim.Tutorial.DueHint(sim)?.Id, "good tables: the tip comes");
            foreach (var t in hall.TrainingTables()) t.Condition = 48f;
            Assert.AreEqual("worn", sim.Tutorial.DueHint(sim)?.Id);
            sim.Tutorial.MarkSeen(sim.Tutorial.DueHint(sim));
            Assert.IsNull(sim.Tutorial.DueHint(sim), "nothing over the alert");
        }

        // ------------------------------------------------ MAINT-011 / KI-208

        [Test]
        public void MembersWithoutATable_PayNothing_AndLeaveFromTheSecondDay()
        {
            var hall = _data.Facility(1, 20, 2); // 2 tables, 10 places each
            int places = hall.Capacity;
            Assert.AreEqual(places, hall.Members);
            int full = hall.MemberIncomePerDay;
            Assert.AreEqual(0, hall.ShutOut);
            var t = hall.TrainingTables().ToArray();
            t[0].Condition = 20f;
            Assert.AreEqual(places - hall.Capacity, hall.ShutOut);
            Assert.AreEqual(full / 2, hall.MemberIncomePerDay, 1);
            t[1].Condition = 20f;
            Assert.AreEqual(places, hall.ShutOut);
            Assert.AreEqual(0, hall.MemberIncomePerDay, "nobody plays, nobody pays");
            StringAssert.Contains($"{places} members can't play and pay nothing.", hall.TableTrouble.title);
            var ledger = new Ledger(1000);
            hall.AdvanceDay(ledger, 1);
            Assert.AreEqual(0, hall.LastDayShutOutLeft, "one bad day is forgiven");
            hall.AdvanceDay(ledger, 2);
            Assert.Greater(hall.LastDayShutOutLeft, 0);
            StringAssert.Contains("no table to play on", hall.TableNews());
            for (int d = 3; d < 60; d++) hall.AdvanceDay(ledger, d);
            Assert.AreEqual(0, hall.Members, "all gone in the end");
        }

        [Test]
        public void CrowdingByChoice_IsNotShutOut()
        {
            var hall = _data.Facility(1, 20, 2);
            typeof(FacilityState).GetProperty("Members").SetValue(hall, 30);
            Assert.Greater(hall.Members, hall.Capacity);
            Assert.AreEqual(0, hall.ShutOut);
        }

        [Test]
        public void ClosedTable_IsTold_ByTheDaysNews()
        {
            var hall = Hall(out var t);
            t[0].Condition = 50.05f;
            hall.AdvanceDay(new Ledger(1000), 1);
            Assert.AreEqual(1, hall.LastDayTablesClosed);
            StringAssert.StartsWith("A table went out of use.", hall.TableNews());
            hall.AdvanceDay(new Ledger(1000), 2);
            Assert.AreEqual(0, hall.LastDayTablesClosed, "told once");
        }

        [Test]
        public void TooFewStaff_KeepSomeTablesOpen_EnoughReopenAll()
        {
            var hall = _data.Facility(1, 5, 4);
            var t = hall.TrainingTables().ToArray();
            float[] at = { 52f, 48f, 58f, 46f };
            for (int i = 0; i < 4; i++) t[i].Condition = at[i];
            CollectionAssert.AreEqual(new[] { t[2], t[0], t[1], t[3] }, hall.RepairOrder(), "too few: the best stay open, the nearest reopens next");
            hall.SetMaintenanceStaff(2);
            CollectionAssert.AreEqual(new[] { t[0], t[2], t[1], t[3] }, hall.RepairOrder(), "enough: save the one about to close, then reopen");
            Assert.AreEqual(0, hall.WorkersShort);
        }

        [Test]
        public void EnoughStaff_ReopenEveryTable_BeforeMakingOneAsNew()
        {
            var hall = _data.Facility(1, 5, 4);
            var t = hall.TrainingTables().ToArray();
            foreach (var x in t) x.Condition = 45f;
            hall.SetMaintenanceStaff(4); // 48 points
            hall.AdvanceDay(new Ledger(1000), 1);
            Assert.GreaterOrEqual(t.Count(x => !x.Broken), 2);
            Assert.Less(t.Max(x => x.Condition), 66f);
            hall.AdvanceDay(new Ledger(1000), 2);
            Assert.AreEqual(0, hall.BrokenTables);
        }

        [Test]
        public void LostBalls_StayWithinLimits_AndArePickedUpWhereTheyLie() // LIFE-002
        {
            Assert.IsTrue(ClubLifeDirector.StaysOnFloor(0, 0, 0.1f));
            Assert.IsFalse(ClubLifeDirector.StaysOnFloor(0, 0, 0.9f));
            Assert.IsFalse(ClubLifeDirector.StaysOnFloor(ClubLifeDirector.MaxStrays, 0, 0f));
            Assert.IsFalse(ClubLifeDirector.StaysOnFloor(3, ClubLifeDirector.MaxStraysPerTable, 0f));
            var ball = new Vector3(3f, 0f, -2f);
            for (int i = 0; i < 8; i++)
            {
                ClubLifeDirector.PickUpPose(ball, i * 45f, out var at, out var f);
                var hand = at - Vector3.Cross(Vector3.up, f) * 0.10f + f * 0.45f;
                Assert.Less((hand - ball).magnitude, 1e-3f);
            }
        }

        [Test]
        public void NoTableText_NamesTheReason()
        {
            var loc = new LocTable(Resources.Load<TextAsset>("Text/de").text);
            foreach (var (text, has) in new[] { (ClubLifeDirector.NoTableText(6, 5, false), "5 of 6"), (ClubLifeDirector.NoTableText(6, 0, true), "no balls"), (ClubLifeDirector.NoTableText(6, 0, false), "right now") })
            {
                StringAssert.Contains(has, text);
                Assert.AreNotEqual(text, loc.Translate(text));
            }
        }

        [Test]
        public void EveryText_IsGerman()
        {
            var loc = new LocTable(Resources.Load<TextAsset>("Text/de").text);
            var hall = Hall(out var t);
            void Check()
            {
                var w = hall.TableTrouble;
                string de = loc.Translate($"<b>{w.title}</b> {w.advice}");
                StringAssert.Contains("Tisch", de);
                foreach (var word in new[] { "table ", "walk mode", "nobody", "staff", "net is", "repairs" }) StringAssert.DoesNotContain(word, de);
            }
            t[0].Condition = 55f; Check();
            t[0].Condition = 45f; Check();
            t[1].Condition = 45f; Check();
            hall.SetMaintenanceStaff(2); Check();
            hall.SetMaintenanceStaff(0); t[1].Condition = 100f; t[0].Age = 5000f; Check();
            t[0].Condition = 100f; t[0].Net = 0f; Check();
            hall = _data.Facility(1, 20, 2, "full"); t = hall.TrainingTables().ToArray(); t[0].Condition = t[1].Condition = 45f; Check();
            foreach (var news in new[] { "A table went out of use.", "2 tables went out of use. 5 members can't play and pay nothing.", "1 member left: no table to play on.", "A table went out of use. 3 members left: no table to play on." })
                foreach (var word in new[] { "table ", "member ", "members", "use." }) StringAssert.DoesNotContain(word, loc.Translate(news));
        }
    }
}
