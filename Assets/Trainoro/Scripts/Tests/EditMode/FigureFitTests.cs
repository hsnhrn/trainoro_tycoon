using System.Linq;
using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>KI-181: names fit the figures. KI-182: a coach who corrects the racket stands beside the table, not in it.</summary>
    public class FigureFitTests
    {
        [Test]
        public void EveryFirstName_IsAWomans_AMans_OrEither()
        {
            for (int i = 0; i < NameGenerator.FirstNameCount; i++)
            {
                string n = NameGenerator.FirstName(i);
                if (n == "Alex" || n == "Sam") Assert.IsNull(NameGenerator.IsFemale(n));
                else Assert.IsNotNull(NameGenerator.IsFemale(n), n);
                Assert.AreEqual(true, NameGenerator.IsFemale(NameGenerator.FirstName(i, true) + " Kim"));
                Assert.AreEqual(false, NameGenerator.IsFemale(NameGenerator.FirstName(i, false)));
            }
            Assert.IsNull(NameGenerator.IsFemale(null));
            Assert.IsNull(NameGenerator.IsFemale("Kim"));
        }

        [Test]
        public void Fit_ChangesOnlyAFirstNameThatDoesNotFit()
        {
            Assert.AreEqual("Maya Kim", NameGenerator.Fit("Maya Kim", true));
            Assert.AreEqual("Alex Kim", NameGenerator.Fit("Alex Kim", true));
            Assert.AreEqual("Omar Kim", NameGenerator.Fit("Omar Kim", null));
            string f = NameGenerator.Fit("Omar Kim", true);
            Assert.AreEqual(true, NameGenerator.IsFemale(f));
            StringAssert.EndsWith(" Kim", f);
            Assert.AreEqual(f, NameGenerator.Fit("Omar Kim", true)); // the same every time
            Assert.AreEqual("Omar Kim", NameGenerator.Fit(f, false));
        }

        [Test]
        public void HallStaff_NamesFitTheirJobsFigure_NewOnes()
        {
            // The body list lives in the editor assembly, which the tests don't reference.
            var isFemaleBody = System.AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("Trainoro.EditorTools.CharacterBuilder"))
                .First(t => t != null).GetMethod("IsFemaleBody");
            foreach (StaffJob job in new[] { StaffJob.Reception, StaffJob.Cleaner, StaffJob.Cafe, StaffJob.Physio })
                Assert.AreEqual(isFemaleBody.Invoke(null, new object[] { "Staff_" + job }), HallStaff.FigureFemale(job), job.ToString());
            using (var data = new TestDataScope())
            {
                for (uint seed = 1; seed <= 20; seed++)
                {
                    var sim = data.NewClub(seed);
                    foreach (var c in sim.Club.Staff.Candidates)
                    {
                        var want = HallStaff.FigureFemale(c.Job); var got = NameGenerator.IsFemale(c.Name);
                        Assert.IsTrue(want == null || got == null || want == got, $"{c.Job} {c.Name}");
                    }
                }
            }
        }

        [Test]
        public void HallStaff_FromAnOlderSave_GetsAFittingFirstName_OthersKeepTheirs()
        {
            using (var data = new TestDataScope())
            {
                var save = data.NewClub(7u).CreateSaveData();
                save.club.staff.Add(new StaffSaveData { id = 901, name = "Omar Kim", job = (int)StaffJob.Reception, stars = 2, wage = 50 });
                save.club.staff.Add(new StaffSaveData { id = 902, name = "Mateo Kim", job = (int)StaffJob.Cleaner, stars = 2, wage = 50 });
                save.club.staff.Add(new StaffSaveData { id = 903, name = "Leila Kim", job = (int)StaffJob.Maintenance, stars = 2, wage = 50 });
                var loaded = data.NewClub(7u);
                loaded.Restore(save);
                string Of(int id) => loaded.Club.Staff.All.First(x => x.Id == id).Name;
                Assert.AreEqual(true, NameGenerator.IsFemale(Of(901)));
                StringAssert.EndsWith(" Kim", Of(901));
                Assert.AreEqual("Mateo Kim", Of(902));
                Assert.AreEqual("Leila Kim", Of(903));
            }
        }

        sealed class TestDataScope : System.IDisposable
        {
            readonly TestData _data = new TestData();
            public ClubSimulation NewClub(uint seed)
            {
                var sim = new ClubSimulation(5000, _data.Find, new ClubSettings(), seed);
                sim.AddFacility(_data.Facility(1, 10, 2));
                sim.EnsureStarted();
                return sim;
            }
            public void Dispose() => _data.Dispose();
        }

        [Test]
        public void RacketLesson_CoachStandsAndWalksClearOfTheTable_AtBothEnds_FromBothSides()
        {
            float before = 9f; // facing the coach straight, as it was: at one end of the table he stood in the table top
            foreach (float yaw in new[] { 0f, 90f, 37f })
                foreach (float end in new[] { -1f, 1f })
                    foreach (float side in new[] { -1f, 1f })
                    {
                        var turn = Quaternion.Euler(0f, yaw, 0f);
                        var centre = new Vector3(3f, 0f, 7f); var along = turn * Vector3.right;
                        var player = centre + turn * new Vector3(end * 2.05f, 0f, 0f);
                        var coach = centre + turn * new Vector3(0f, 0f, side * 1.2f);
                        string what = $"yaw {yaw} end {end} side {side}";
                        before = Mathf.Min(before, CharacterKit.FromTable(CharacterKit.OfferSpot(player, coach - player), centre, along));
                        Assert.IsTrue(CharacterKit.OfferDirection(player, coach, centre, along, null, out var fwd), what);
                        var spot = CharacterKit.OfferSpot(player, fwd);
                        for (int i = 0; i <= 50; i++)
                            Assert.GreaterOrEqual(CharacterKit.FromTable(Vector3.Lerp(coach, spot, i / 50f), centre, along), CharacterKit.TableClear - 0.02f, what);
                        Assert.Less(Vector3.Angle(fwd, coach - player), 91f, what + ": still turned towards the coach's side");
                        Assert.Greater(Vector3.Distance(spot, player), 0.8f, what);
                    }
            Assert.AreEqual(0f, before);
        }

        [Test]
        public void RacketLesson_NoRoomAnywhere_NoHandsOnCorrection()
        {
            Assert.IsFalse(CharacterKit.OfferDirection(new Vector3(2f, 0f, 0f), new Vector3(0f, 0f, 1.2f), Vector3.zero, Vector3.right, p => true, out _));
            Assert.AreEqual(0f, CharacterKit.FromTable(new Vector3(1.3f, 0f, 0.7f), Vector3.zero, Vector3.right));
            Assert.AreEqual(1f, CharacterKit.FromTable(new Vector3(2.37f, 0f, 0f), Vector3.zero, Vector3.right), 1e-4f);
        }
    }
}
