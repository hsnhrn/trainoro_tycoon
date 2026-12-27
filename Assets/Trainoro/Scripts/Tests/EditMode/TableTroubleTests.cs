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
            Assert.AreEqual(TableLevel.Fine, hall.TableTrouble.level, "their job");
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
        }
    }
}
