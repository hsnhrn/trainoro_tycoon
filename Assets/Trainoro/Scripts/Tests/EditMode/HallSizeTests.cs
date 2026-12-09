using System.Linq;
using NUnit.Framework;
using Trainoro.Persistence;
using Trainoro.Simulation;

namespace Trainoro.Tests
{
    /// <summary>LOC-001 phase B: hall sizes (Small / Medium / Large): listings, prices, upkeep, save.</summary>
    public class HallSizeTests
    {
        TestData _data;
        static readonly RegionSettings R = new RegionSettings();

        [SetUp] public void SetUp() => _data = new TestData();
        [TearDown] public void TearDown() => _data.Dispose();

        ClubSimulation Club(float reputation = 70f, int money = 500000)
        {
            var sim = new ClubSimulation(money, _data.Find, new ClubSettings(), 5u);
            sim.AddFacility(_data.Facility(3, 20, 3));
            sim.HallFactory = (id, size, loc) => _data.Facility(1, 0, 2, id);
            sim.EnsureStarted();
            var save = sim.CreateSaveData();
            save.club.reputation = reputation;
            sim.Restore(save);
            sim.RefreshListings();
            return sim;
        }

        [Test]
        public void Listings_OfferTheLocalitysSizes_PricedBySize()
        {
            var sim = Club();
            foreach (var l in R.localities.Where(x => !x.home))
            {
                var sizes = sim.Listings.Where(x => x.LocalityId == l.id).Select(x => x.Size).Distinct().ToList();
                CollectionAssert.AreEquivalent(l.sizes, sizes, $"{l.id} lists each of its sizes");
            }
            var village = R.localities.First(x => x.id == "village");
            var small = sim.Listings.First(x => x.LocalityId == "village" && x.Size == HallSize.Small);
            float expected = R.mediumHallPrice * R.Size(HallSize.Small).priceFactor * village.priceLevel;
            Assert.That(small.Price, Is.InRange(expected * 0.88f, expected * 1.12f), "price = medium price × size × locality (±10 %)");
            var city = sim.Listings.Where(x => x.LocalityId == "city").ToList();
            Assert.Greater(city.First(x => x.Size == HallSize.Large).Price, city.First(x => x.Size == HallSize.Medium).Price * 1.4f);
        }

        [Test]
        public void BoughtHall_HasTheListingsSize_UpkeepScalesWithIt()
        {
            var sim = Club();
            HallSize madeWith = HallSize.Medium;
            sim.HallFactory = (id, size, loc) => { madeWith = size; return _data.Facility(1, 0, 2, id); };
            var small = sim.Listings.First(x => x.LocalityId == "village" && x.Size == HallSize.Small);
            Assert.IsTrue(sim.TryTakeHall(small.Id, false, out var hall, out string why), why);
            Assert.AreEqual(HallSize.Small, madeWith, "the factory is asked for the listing's size");
            Assert.AreEqual(HallSize.Small, hall.Size);
            int baseUpkeep = hall.Current.upkeepPerDay;
            Assert.AreEqual((int)System.Math.Round(baseUpkeep * R.Size(HallSize.Small).upkeepFactor), hall.UpkeepPerDay);
            Assert.Less(hall.UpkeepPerDay, baseUpkeep);
            Assert.AreEqual(HallSize.Medium, sim.MainFacility.Size, "the first hall is Medium");
            Assert.AreEqual(sim.MainFacility.Current.upkeepPerDay, sim.MainFacility.UpkeepPerDay);

            int money = sim.Ledger.Money;
            sim.AdvanceDay();
            Assert.AreEqual(hall.UpkeepPerDay, hall.LastDayUpkeep, "the scaled upkeep is what's paid");
        }

        /// <summary>Phase B: every (locality, size) the market can list has a built site scene in the build, with a grid
        /// that matches the size's floor (0.5 m cells, 0.5 m wall margin) and (ROOM-001 step 4) a building plot.</summary>
        [Test]
        public void SiteCatalog_CoversEveryListableHall_GridMatchesFloor()
        {
            var catalog = UnityEditor.AssetDatabase.LoadAssetAtPath<HallSiteCatalog>("Assets/Trainoro/Data/HallSites.asset");
            Assert.IsNotNull(catalog, "HallSites.asset (Trainoro → Sites → Build All Sites)");
            var inBuild = UnityEditor.EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => System.IO.Path.GetFileNameWithoutExtension(s.path)).ToList();
            foreach (var l in R.localities.Where(x => !x.home))
                foreach (var size in l.sizes)
                {
                    var site = catalog.Find(l.id, size);
                    Assert.IsNotNull(site, $"{l.id} {size} has a site");
                    CollectionAssert.Contains(inBuild, site.sceneName, $"{site.sceneName} is in the build");
                    var floor = R.Size(size).floor;
                    Assert.AreEqual(new UnityEngine.Vector2Int(UnityEngine.Mathf.RoundToInt((floor.x - 1f) * 2f), UnityEngine.Mathf.RoundToInt((floor.y - 1f) * 2f)),
                                    site.gridSize, $"{l.id} {size}: grid fits the {floor.x}×{floor.y} m floor");
                    // ROOM-001 step 4: a building plot as deep as the hall, its hall door mid-wall; the floor in front of
                    // hall doors is kept free as they change (no fixed blocked patch, which would block the door).
                    Assert.IsTrue(site.hasRoomPlot && site.roomPlot.IsValid, $"{site.sceneName} has a building plot");
                    Assert.AreEqual(UnityEngine.Mathf.RoundToInt(floor.y), site.roomPlot.depth, $"{site.sceneName}: plot as deep as the hall");
                    Assert.AreEqual(site.roomPlot.depth, site.roomPlot.hallY1, "the hall's wall runs the plot's whole east edge");
                    Assert.IsEmpty(site.blockedAreas, "no fixed patch in front of the old door");
                    // DR-048: plots on the other three sides too, each along its whole hall wall.
                    var sides = site.sidePlots.Select(s => s.plot.side).OrderBy(s => s).ToList();
                    CollectionAssert.AreEqual(new[] { PlotSide.South, PlotSide.North, PlotSide.East }.OrderBy(s => s).ToList(), sides, $"{site.sceneName}: east, south and north plots");
                    foreach (var sp in site.sidePlots)
                    {
                        Assert.IsTrue(sp.plot.IsValid, $"{site.sceneName} {sp.plot.side} plot");
                        int along = sp.plot.side == PlotSide.East ? UnityEngine.Mathf.RoundToInt(floor.y) : UnityEngine.Mathf.RoundToInt(floor.x);
                        Assert.AreEqual(along, sp.plot.hallY1, $"{site.sceneName} {sp.plot.side}: along the whole hall wall");
                        Assert.AreEqual(-1, sp.hallShift, "plot cell 0 is one 0.5 m cell before the hall grid");
                    }
                    var state = site.CreateEmptyState("site_test", _data.Hall);
                    Assert.AreEqual(4, state.PlotLayouts.Count(), $"{site.sceneName}: a new hall there gets all four plots");
                }
        }

        [Test]
        public void Size_SurvivesSaveAndLoad_OlderHallsAreMedium()
        {
            var sim = Club();
            var large = sim.Listings.First(x => x.LocalityId == "suburb" && x.Size == HallSize.Large);
            Assert.IsTrue(sim.TryTakeHall(large.Id, true, out var hall, out string why), why);
            Assert.IsTrue(SaveService.TryFromJson(SaveService.ToJson(sim.CreateSaveData()), out var data, out string error), error);
            Assert.AreEqual("Large", data.facilities[1].size);
            Assert.IsTrue(string.IsNullOrEmpty(data.facilities[0].size), "Medium is written as empty (like older saves)");

            var copy = new ClubSimulation(0, _data.Find, new ClubSettings(), 5u);
            copy.AddFacility(_data.Facility(3, 0, 3));
            HallSize asked = HallSize.Medium; string askedLocality = null;
            copy.HallFactory = (id, size, loc) => { asked = size; askedLocality = loc; return _data.Facility(1, 0, 0, id); };
            copy.Restore(data);
            Assert.AreEqual(HallSize.Large, asked, "the factory rebuilds the right size before the layout loads");
            Assert.AreEqual("suburb", askedLocality);
            Assert.AreEqual(HallSize.Large, copy.Facilities[1].Size);
            Assert.AreEqual(hall.UpkeepPerDay, copy.Facilities[1].UpkeepPerDay);

            data.facilities[1].size = null; // a phase-A save
            var old = new ClubSimulation(0, _data.Find, new ClubSettings(), 5u);
            old.AddFacility(_data.Facility(3, 0, 3));
            old.HallFactory = (id, size, loc) => { asked = size; return _data.Facility(1, 0, 0, id); };
            old.Restore(data);
            Assert.AreEqual(HallSize.Medium, asked);
            Assert.AreEqual(HallSize.Medium, old.Facilities[1].Size);
        }
    }
}
