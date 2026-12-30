using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Trainoro.Simulation;
using UnityEditor;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>CITY-001: the new look changes surfaces, never sizes: openings, model sizes and room for the rooms stay as they were.</summary>
    public class CityLookTests
    {
        const string Models = "Assets/Trainoro/Art/Models/";
        GameObject _root;
        Material _city, _front;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("CityLookTests");
            _city = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "City" };
            _front = new Material(_city) { name = "Front" };
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var f in _root.GetComponentsInChildren<MeshFilter>()) UnityEngine.Object.DestroyImmediate(f.sharedMesh);
            UnityEngine.Object.DestroyImmediate(_root);
            UnityEngine.Object.DestroyImmediate(_city);
            UnityEngine.Object.DestroyImmediate(_front);
        }

        Mesh Saved(RoomMeshes m) => m.Save(_root.transform, "T").Single().GetComponent<MeshFilter>().sharedMesh;

        [Test]
        public void RoundDoorRing_LeavesTheDoorwayFree()
        {
            // As at a hall door: 1.8 m wide, 2.56 m high, in a wall 0.35 m thick.
            var m = new RoomMeshes().City(_city, null, null, null, 1f);
            m.RoundFrame(_city, (s, y, o) => new Vector3(s, y, o), -0.9f, 0.9f, 0f, 2.56f, 0.05f, 0.2f, 0.45f, -0.07f, 0.36f, CityColour.Orange, CityColour.Glow, true, 7);
            var v = Saved(m).vertices;
            Assert.IsNotEmpty(v);
            foreach (var p in v)
            {
                Assert.GreaterOrEqual(p.y, -0.001f, "nothing under the floor");
                Assert.LessOrEqual(Mathf.Abs(p.x), 1.101f);
                Assert.LessOrEqual(p.y, 2.761f);
                if (p.y < 2.0f) Assert.GreaterOrEqual(Mathf.Abs(p.x), 0.849f, "people walk through here: " + p);
            }
        }

        [Test]
        public void RoundWindowFrame_FillsItsHoleExactly_AndFacesBothWays()
        {
            var m = new RoomMeshes().City(_city, null, null, null, 1f);
            m.RoundFrame(_city, (s, y, o) => new Vector3(s, y, o), 1f, 3f, 1.2f, 4f, 0.07f, 0f, 0.42f, 0.1f, 0.2f, CityColour.White, CityColour.Orange);
            var mesh = Saved(m);
            var b = mesh.bounds;
            Assert.AreEqual(1f, b.min.x, 1e-3f); Assert.AreEqual(3f, b.max.x, 1e-3f);
            Assert.AreEqual(1.2f, b.min.y, 1e-3f); Assert.AreEqual(4f, b.max.y, 1e-3f);
            // Each triangle is wound the way its normal says; both sides are there.
            var v = mesh.vertices; var n = mesh.normals; var t = mesh.triangles;
            for (int i = 0; i < t.Length; i += 3)
                Assert.Greater(Vector3.Dot(Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]), n[t[i]]), 0f);
            Assert.IsTrue(n.Any(x => x.z < -0.9f) && n.Any(x => x.z > 0.9f));
            // The opening's middle cross stays free.
            foreach (var p in v) Assert.IsFalse(Mathf.Abs(p.x - 2f) < 0.9f && Mathf.Abs(p.y - 2.6f) < 1.0f, "in the pane: " + p);
        }

        [Test]
        public void OutsidePictures_StandOnTheGround_OnEverySide()
        {
            foreach (var normal in new[] { Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
            {
                var m = new RoomMeshes().City(_city, _front, null, null, 1f);
                var a = Vector3.Cross(Vector3.up, normal);
                m.Quad(_front, Vector3.zero, a * 4f, a * 4f + Vector3.up * 3f, Vector3.up * 3f, normal);
                var list = m.Save(_root.transform, "Side");
                var mesh = list[0].GetComponent<MeshFilter>().sharedMesh;
                for (int i = 0; i < 4; i++) Assert.AreEqual(mesh.vertices[i].y, mesh.uv[i].y, 1e-4f, "V = metres above the floor");
            }
        }

        [Test]
        public void Colours_AreInTheOrderOfTheirPicture()
        {
            var text = File.ReadAllText("ArtSource/Concepts/FutureCity/scripts/gamekit.py");
            text = text.Substring(text.IndexOf("PALETTE = [", StringComparison.Ordinal));
            text = text.Substring(0, text.IndexOf("\n]", StringComparison.Ordinal));
            var names = Regex.Matches(text, @"\('(\w+)'").Select(x => x.Groups[1].Value.ToLowerInvariant()).ToList();
            var ours = Enum.GetNames(typeof(CityColour)).Select(x => x.ToLowerInvariant().Replace("gloworange", "glowo").Replace("glowteal", "glowt")).ToList();
            CollectionAssert.AreEqual(names, ours);
        }

        static IEnumerable<TestCaseData> Sizes()
        {
            // width, height, depth as before the new look (m), allowed difference, triangle limit
            yield return new TestCaseData("Equipment/Barrier", 1.48f, 0.75f, 0.34f, 0.01f, 250);
            yield return new TestCaseData("Environment/Bench_Outdoor", 1.8f, 0.93f, 0.6f, 0.03f, 600);
            yield return new TestCaseData("Environment/BikeRack", 2.4f, 0.82f, 0.67f, 0.03f, 600);
            yield return new TestCaseData("Environment/Canopy_Entrance", 2.8f, 2.9f, 1.5f, 0.02f, 600);
            yield return new TestCaseData("Environment/GlassLink", 3f, 3f, 1.3f, 0.02f, 600);
            yield return new TestCaseData("Environment/Hedge_2m", 2f, 1.1f, 0.86f, 0.03f, 600);
            yield return new TestCaseData("Environment/Sign_Club", 3.6f, 2.2f, 0.25f, 0.02f, 600);
            yield return new TestCaseData("Environment/Car_Hatchback", 1.96f, 1.48f, 4.26f, 0.26f, 2500);
            yield return new TestCaseData("Environment/Car_Saloon", 1.96f, 1.47f, 4.56f, 0.2f, 2500);
            yield return new TestCaseData("Environment/Car_Estate", 1.96f, 1.51f, 4.68f, 0.2f, 2500);
            yield return new TestCaseData("Environment/Car_LuxurySaloon", 2.25f, 1.48f, 5.31f, 0.2f, 2500);
            yield return new TestCaseData("Environment/Car_LuxuryCoupe", 2.25f, 1.3f, 4.86f, 0.2f, 2500);
            yield return new TestCaseData("Environment/Car_LuxurySUV", 2.3f, 1.81f, 5.16f, 0.2f, 2500);
            yield return new TestCaseData("Environment/Car_Roadster", 2.2f, 1.23f, 4.51f, 0.2f, 2500);
        }

        [TestCaseSource(nameof(Sizes))]
        public void NewModels_KeepTheirSize_AndStayLight(string model, float w, float h, float d, float tolerance, int limit)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Models + model + ".fbx");
            Assert.IsNotNull(asset, model);
            var inst = UnityEngine.Object.Instantiate(asset, _root.transform);
            var rs = inst.GetComponentsInChildren<MeshRenderer>();
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            long tris = inst.GetComponentsInChildren<MeshFilter>().Sum(f => (long)f.sharedMesh.GetIndexCount(0) / 3);
            UnityEngine.Object.DestroyImmediate(inst);
            Assert.AreEqual(w, b.size.x, tolerance, "width"); Assert.AreEqual(h, b.size.y, tolerance, "height"); Assert.AreEqual(d, b.size.z, tolerance, "depth");
            Assert.AreEqual(0f, b.min.y, 0.012f, "stands on the ground");
            Assert.LessOrEqual(tris, limit);
        }

        /// <summary>Width, height, depth of every room prop as before the new furniture (m): footprints, seats and free floor hang on them.</summary>
        static readonly (string key, float w, float h, float d)[] PropSizes =
        {
            ("LockerBank", 1.200f, 1.900f, 0.534f), ("ChangingBench", 1.600f, 0.450f, 0.400f), ("CoatRail", 1.600f, 0.130f, 0.206f), ("ReceptionDesk", 2.200f, 1.155f, 0.800f),
            ("WaitingChairs", 1.700f, 0.835f, 0.520f), ("NoticeBoard", 1.200f, 0.900f, 0.098f), ("PlantPot", 0.837f, 1.191f, 0.823f), ("DoorMat", 1.800f, 0.009f, 1.000f),
            ("CafeCounter", 2.000f, 2.000f, 2.000f), ("CafeTable", 1.499f, 0.750f, 1.470f), ("ExerciseBike", 0.500f, 1.150f, 1.000f), ("WeightBench", 1.400f, 1.248f, 1.300f),
            ("GymMat", 0.900f, 0.033f, 1.800f), ("TreatmentBed", 1.900f, 0.677f, 0.700f), ("OfficeDesk", 1.400f, 1.150f, 1.249f), ("StorageShelf", 1.000f, 2.000f, 0.420f),
            ("ShowerStall", 0.900f, 2.100f, 0.900f), ("VendingDrinks", 0.900f, 1.850f, 0.800f), ("VendingSnacks", 0.900f, 1.850f, 0.800f), ("LoungeSofa", 2.000f, 0.850f, 0.900f),
            ("WallTv", 1.250f, 0.720f, 0.072f), ("ComputerDesk", 1.200f, 1.150f, 1.200f), ("InfoScreen", 0.620f, 1.060f, 0.067f), ("FilingCabinet", 0.470f, 1.320f, 0.639f),
            ("ProShopRack", 1.200f, 1.800f, 0.500f), ("Treadmill", 0.800f, 1.443f, 1.800f), ("Rower", 2.200f, 0.603f, 0.550f), ("DumbbellRack", 1.300f, 0.896f, 0.500f),
            ("WaterCooler", 0.330f, 1.400f, 0.330f), ("Scoreboard", 1.600f, 2.200f, 0.450f), ("UmpireChair", 0.700f, 1.700f, 0.887f), ("StaffChair", 0.440f, 0.860f, 0.475f),
            ("StaffKitchen", 2.400f, 2.100f, 0.652f), ("StaffTable", 1.440f, 0.840f, 1.440f), ("OfficeTableScreen", 1.400f, 1.175f, 1.250f), ("OfficeTablePaper", 1.400f, 1.160f, 1.250f),
            ("CompetitionTable", 2.740f, 0.926f, 1.855f), ("SpectatorStand", 3.000f, 1.400f, 2.100f), ("CourtBarrier", 2.000f, 0.697f, 0.060f), ("ScorerTable", 1.200f, 0.997f, 0.500f),
            ("TeamBench", 2.000f, 0.850f, 0.450f), ("WinnersPodium", 1.800f, 0.400f, 0.600f), ("TrophyCabinet", 1.200f, 1.900f, 0.450f), ("TableBar", 2.740f, 1.350f, 1.588f),
            ("BallChair", 1.039f, 1.250f, 0.871f), ("TableCoffee", 1.370f, 0.507f, 0.826f), ("HotTub", 2.134f, 1.168f, 2.134f), ("Sauna", 2.000f, 2.150f, 1.603f),
            ("StudioDesk", 3.000f, 2.400f, 1.980f), ("StudioCamera", 0.724f, 1.559f, 0.831f), ("LedWall", 4.000f, 2.490f, 0.440f), ("RobotDock", 1.000f, 2.060f, 0.900f),
            ("BatSculpture", 1.500f, 2.480f, 1.200f), ("AcademyStation", 2.100f, 2.000f, 1.073f), ("RentalRack", 1.400f, 1.610f, 0.500f), ("MassageChair", 0.924f, 1.238f, 1.059f),
            ("SpeedDisplay", 1.500f, 2.224f, 0.500f), ("ChampionsWall", 3.000f, 2.400f, 0.426f), ("FanShop", 3.000f, 2.535f, 1.373f), ("SmoothieBar", 2.560f, 2.300f, 1.450f),
            ("IceBath", 2.470f, 0.952f, 1.480f), ("ReactionWall", 2.500f, 2.250f, 0.440f), ("PressWall", 3.480f, 2.550f, 1.770f), ("Canopy_Entrance", 2.800f, 2.900f, 1.500f),
        };

        static RoomKit Kit => AssetDatabase.LoadAssetAtPath<RoomKit>("Assets/Trainoro/Data/RoomKit.asset");

        [Test]
        public void EveryPieceOfFurniture_KeepsItsSize()
        {
            Assert.AreEqual(PropSizes.Length, Kit.props.Count);
            foreach (var (key, w, h, d) in PropSizes)
            {
                var p = Kit.Find(key);
                Assert.IsNotNull(p, key);
                Assert.AreEqual(w, p.size.x, 0.003f, key + " width"); Assert.AreEqual(h, p.size.y, 0.003f, key + " height"); Assert.AreEqual(d, p.size.z, 0.003f, key + " depth");
                var rs = p.prefab.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name != "Picture").ToArray();
                Assert.LessOrEqual(rs.Length, 6, key + ": parts");
                foreach (var r in rs)
                {
                    Assert.IsNotNull(r.sharedMaterial, r.name);
                    Assert.IsTrue(r.GetComponent<MeshFilter>().sharedMesh.isReadable, r.name + " can be merged");
                    if (r.name.EndsWith("_City")) Assert.AreSame(Kit.city, r.sharedMaterial, r.name);
                }
            }
        }

        [Serializable] class Moving { public MovingModel[] models; }
        [Serializable] class MovingModel { public string model; public MovingPart[] parts; }
        [Serializable] class MovingPart { public string node, parent; public float[] pivot_m; }

        [Test]
        public void MovingParts_StayAtTheirPivots()
        {
            var data = JsonUtility.FromJson<Moving>(Resources.Load<TextAsset>("RoomProps/moving_parts").text);
            Assert.IsNotEmpty(data.models);
            foreach (var m in data.models)
            {
                var p = Kit.Find(m.model);
                Assert.IsNotNull(p, m.model);
                var body = p.prefab.transform.GetChild(0);
                foreach (var part in m.parts)
                {
                    var t = p.prefab.GetComponentsInChildren<Transform>(true).Single(x => x.name == part.node);
                    Assert.AreEqual(part.parent, t.parent.name, part.node);
                    var at = t.position - p.prefab.transform.position - body.localPosition;
                    Assert.Less((at - new Vector3(part.pivot_m[0], part.pivot_m[1], part.pivot_m[2])).magnitude, 0.003f, part.node + " at " + at);
                    var r = t.GetComponentsInChildren<MeshRenderer>(true);
                    Assert.IsNotEmpty(r, part.node);
                    foreach (var x in r) Assert.Less(Quaternion.Angle(x.transform.localRotation, Quaternion.identity), 0.1f, x.name + " is not turned");
                }
            }
        }

        [Test]
        public void Wave_StandsAboveTheHighestRoom_AndTheWingsDoNotTouch()
        {
            Mesh Wave(string n) => AssetDatabase.LoadAssetAtPath<Mesh>($"Assets/Trainoro/Art/Meshes/Surroundings/City_Wave_{n}.asset");
            var hall = Wave("Hall"); var next = Wave("Neighbour");
            Assert.IsNotNull(hall); Assert.IsNotNull(next);
            float highest = RoomSettings.Defaults().Max(x => x.height) + 0.1f + 0.2f; // roof and its edge
            Assert.Greater(hall.bounds.min.y, highest);
            Assert.Less(hall.bounds.max.z, next.bounds.min.z);
            Assert.LessOrEqual(hall.triangles.Length / 3, 6000);
        }

        // ------------------------------------------------------------------ The other places (step 3)

        /// <summary>Halls in the new look: name of their site, inner width and depth (m).</summary>
        static IEnumerable<TestCaseData> Halls()
        {
            yield return new TestCaseData("village_Medium", 22f, 14f);
            yield return new TestCaseData("village_Small", 14f, 10f);
            yield return new TestCaseData("smalltown_Medium", 22f, 14f);
            yield return new TestCaseData("smalltown_Small", 14f, 10f);
            yield return new TestCaseData("suburb_Medium", 22f, 14f);
            yield return new TestCaseData("suburb_Large", 30f, 18f);
            yield return new TestCaseData("unitown_Medium", 22f, 14f);
            yield return new TestCaseData("unitown_Large", 30f, 18f);
            yield return new TestCaseData("city_Medium", 22f, 14f);
            yield return new TestCaseData("city_Large", 30f, 18f);
            yield return new TestCaseData("crownbay_Grand", 36f, 22f);
        }

        [TestCaseSource(nameof(Halls))]
        public void SiteRoof_StandsAboveTheRooms_AndCoversTheWalls(string site, float w, float d)
        {
            var meshes = AssetDatabase.FindAssets($"Site_{site} t:Mesh", new[] { "Assets/Trainoro/Art/Meshes/Surroundings" })
                .Select(AssetDatabase.GUIDToAssetPath).Where(x => Path.GetFileName(x).StartsWith("City_")).Distinct()
                .Select(AssetDatabase.LoadAssetAtPath<Mesh>).ToList();
            var wave = meshes.Single(m => m.name.StartsWith("City_Wave_"));
            float highest = RoomSettings.Defaults().Max(x => x.height) + 0.1f + 0.2f; // roof and its edge
            Assert.Greater(wave.bounds.min.y, highest);
            Assert.Greater(wave.bounds.size.x, w + 0.7f, "covers the outer walls"); Assert.Greater(wave.bounds.size.z, d + 0.7f);
            Assert.LessOrEqual(meshes.Sum(m => m.triangles.Length / 3), 6000);
        }

        [TestCase("House_Pebble")] [TestCase("House_Pebble_B")] [TestCase("House_Barrel")] [TestCase("House_Barrel_B")] [TestCase("House_Pod")] [TestCase("House_Pod_B")]
        [TestCase("Barn_Round")] [TestCase("Greenhouse_Dome")] [TestCase("Chapel_Shells")]
        [TestCase("Town_Shop")] [TestCase("Town_Shop_B")] [TestCase("Town_Stack")] [TestCase("Town_Stack_B")] [TestCase("Town_Round")] [TestCase("Town_Round_B")]
        [TestCase("Market_Stall")] [TestCase("Market_Stall_B")] [TestCase("Sculpture_Bat")] [TestCase("Monorail_Train")]
        [TestCase("Villa_Pod")] [TestCase("Villa_Pod_B")] [TestCase("Villa_Wave")] [TestCase("Villa_Wave_B")] [TestCase("Mall_Wave")] [TestCase("Mall_Wave_B")] [TestCase("Expo_Dome")]
        [TestCase("Campus_Terrace")] [TestCase("Campus_Terrace_B")] [TestCase("Campus_Library")] [TestCase("Student_Homes")] [TestCase("Student_Homes_B")] [TestCase("Grandstand")]
        [TestCase("City_Disc")] [TestCase("City_Disc_B")] [TestCase("City_Leaf")] [TestCase("City_Pods")] [TestCase("City_Garage")]
        [TestCase("Crown_Leaf")] [TestCase("Crown_Leaf_B")] [TestCase("Crown_Rings")] [TestCase("Crown_Hotel")] [TestCase("Crown_Hotel_B")]
        [TestCase("Crown_Palm", 500)] [TestCase("Crown_Planter", 600)] [TestCase("Crown_Boat", 600)] [TestCase("Crown_Boat_B", 600)] [TestCase("Crown_Yacht", 600)]
        [TestCase("Crown_Parasol", 600)] [TestCase("Crown_Parasol_B", 600)] [TestCase("Crown_Gate", 600)] [TestCase("Crown_Fountain", 620)] [TestCase("Crown_Banner", 600)] [TestCase("Crown_Banner_B", 600)]
        public void Neighbours_AreLight_AndOneColourPicture(string model, int limit = 800)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Models + "Environment/Sites/" + model + ".fbx");
            Assert.IsNotNull(asset, model);
            var parts = asset.GetComponentsInChildren<MeshFilter>();
            Assert.AreEqual(1, parts.Length);
            Assert.AreEqual(1, parts[0].sharedMesh.subMeshCount);
            Assert.LessOrEqual(parts[0].sharedMesh.triangles.Length / 3, limit);
        }

        [Test]
        public void PetalRoof_StaysAboveTheCeiling_InsideTheWalls()
        {
            var v = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/Trainoro/Art/Meshes/Surroundings/City_Wave_Site_crownbay_Grand.asset").vertices;
            foreach (var p in v) if (Mathf.Abs(p.x) < 18f && Mathf.Abs(p.z) < 11f) Assert.Greater(p.y, 9.62f, "hangs into the hall: " + p);
        }
    }
}
