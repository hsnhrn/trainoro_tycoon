using System;
using System.Linq;
using NUnit.Framework;
using Trainoro.Simulation;
using UnityEditor;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>CAM-006: the club's services for yourself and what they do for your own games.</summary>
    public class ManagerFormTests
    {
        static ClubService[] All => ((ClubService[])Enum.GetValues(typeof(ClubService))).Where(s => s != ClubService.None).ToArray();

        /// <summary>KI-235, KI-236: the bike hid its own button; people could be spoken to through a wall.</summary>
        [TestCase("Col_Wall", true, true)]
        [TestCase("Wall_North", true, true)]
        [TestCase("Col_room.bike_12", false, false)]
        [TestCase("Col_room.cafecounter_3", false, false)]
        [TestCase("Separator_7", true, false)]
        public void WhatStandsInTheWay(string collider, bool ofAService, bool ofATalk)
        {
            Assert.AreEqual(ofAService, ClubLifeDirector.Blocks(collider, true));
            Assert.AreEqual(ofATalk, ClubLifeDirector.Blocks(collider, false));
        }

        [Test]
        public void EachEffectOnceADay_AndGoneTheNextDay()
        {
            var f = new ManagerForm();
            Assert.IsFalse(f.Active(FormEffect.Stronger, 0)); Assert.IsNull(f.Line(0));
            Assert.IsTrue(f.Use(FormEffect.Stronger, 5));
            Assert.IsFalse(f.Use(FormEffect.Stronger, 5), "once a day");
            Assert.IsTrue(f.Active(FormEffect.Stronger, 5));
            Assert.IsFalse(f.Active(FormEffect.MoreTime, 5));
            Assert.IsFalse(f.Active(FormEffect.Stronger, 6));
            Assert.IsTrue(f.Use(FormEffect.Stronger, 6));
            Assert.IsFalse(f.Use(FormEffect.None, 6));
        }

        [Test]
        public void AShowerKeepsTheDay_ForOneDayMore([Values] bool showerFirst)
        {
            var f = new ManagerForm();
            if (showerFirst) f.Use(FormEffect.Lasting, 5);
            f.Use(FormEffect.MoreTime, 5);
            if (!showerFirst) f.Use(FormEffect.Lasting, 5);
            Assert.IsTrue(f.Active(FormEffect.MoreTime, 6));
            Assert.IsFalse(f.Active(FormEffect.Stronger, 6), "only what you used");
            Assert.IsFalse(f.Active(FormEffect.MoreTime, 7));
            f.Use(FormEffect.Lasting, 6);
            Assert.IsFalse(f.Active(FormEffect.MoreTime, 7), "a shower tomorrow doesn't stretch yesterday's coffee");
        }

        [Test]
        public void SavedWithTheClub_OlderSavesHaveNone()
        {
            using var data = new TestData();
            var club = new Club(new ClubSettings(), 3u);
            club.Form.Use(FormEffect.HeadStart, 9);
            var saved = JsonUtility.FromJson<ClubSaveData>(JsonUtility.ToJson(club.ToSaveData()));
            var other = new Club(new ClubSettings(), 4u);
            other.Restore(saved, 9, null);
            Assert.IsTrue(other.Form.Active(FormEffect.HeadStart, 9));
            saved.managerForm = null;
            other.Restore(saved, 9, null);
            Assert.IsFalse(other.Form.Active(FormEffect.HeadStart, 9));
        }

        [Test]
        public void EveryServiceItemOfTheShop_HasAPlaceForYou()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<EquipmentCatalog>("Assets/Trainoro/Data/EquipmentCatalog.asset");
            foreach (var (role, kind) in new[]
            {
                (RoomRole.VendingMachine, "Snack"), (RoomRole.WaterCooler, "Snack"), (RoomRole.ProShop, "Snack"), (RoomRole.RentalRack, "Snack"), (RoomRole.FanShop, "Snack"),
                (RoomRole.SmoothieBar, "Snack"), (RoomRole.CafeTable, "Cafe"), (RoomRole.Shower, "Shower"), (RoomRole.TreatmentBed, "Physio"), (RoomRole.LoungeSeat, "Lounge"),
                (RoomRole.GymMachine, "Gym"), (RoomRole.ReactionWall, "Gym"),
            })
            {
                var items = catalog.items.Where(i => i != null && i.roomRole == role).ToList();
                foreach (var i in items) Assert.AreNotEqual(ClubService.None, ClubServices.For(kind, role, i.id), i.id);
            }
            var gym = new[] { "room.bike", "room.treadmill", "room.rower", "room.dumbbells", "room.gymmat" }.Select(id => ClubServices.For("Gym", RoomRole.GymMachine, id)).ToList();
            Assert.AreEqual(5, gym.Distinct().Count());
            foreach (var kind in new[] { "Office", "Team", "Stand", "RobotDock", "StaffIdle", "Match" })
                Assert.AreEqual(ClubService.None, ClubServices.For(kind, RoomRole.GymMachine, "x"), kind);
        }

        [Test]
        public void EveryServiceHasItsWords_AlsoInGerman()
        {
            var de = new LocTable(Resources.Load<TextAsset>("Text/de").text);
            var play = new PlaySettings();
            void German(string en) { Assert.IsNotEmpty(en); Assert.AreNotEqual(en, de.Translate(en), en); }
            foreach (var s in All)
            {
                German(ClubServices.Label(s)); German(ClubServices.Label(s) + " (U)");
                Assert.Greater(ClubServices.Seconds(s), 0f);
                foreach (bool helped in new[] { true, false }) German(ClubLifeDirector.ServiceMessage(s, ClubServices.Effect(s), helped, play));
            }
            var f = new ManagerForm();
            for (var e = FormEffect.Stronger; e <= FormEffect.Lasting; e++)
            {
                f.Use(e, 1); German(f.Line(1)); German(ClubServices.Words(e));
                StringAssert.DoesNotContain("today", de.Translate(f.Line(1)));
            }
            Assert.AreEqual("Deine Spiele heute: stärkere Schläge · mehr Zeit zum Reagieren · Power-Schlag früher bereit · wirkt bis morgen", de.Translate(f.Line(1)));
            German("STOP (U)  ·  40%"); German("STOP  ·  40%");
        }

        [Test]
        public void Form_MakesShotsFaster_GivesTime_AndAFlame()
        {
            var s = new PlaySettings();
            var swipe = new Swipe { power = 1f, aim = 0.5f };
            SwipeRally R(bool on) { var r = new SwipeRally(s, 11u, OpponentKind.Friendly, true); r.SetForm(on, on, on); return r; }
            var plain = R(false); var fit = R(true);
            Assert.AreEqual(0, plain.Flames); Assert.AreEqual(s.formFlames, fit.Flames);
            Assert.AreEqual(plain.ServeByThem().seconds * 1.05f, fit.ServeByThem().seconds, 1e-4f);
            Assert.AreEqual(plain.ByYou(swipe, HitTiming.Good).seconds / 1.05f, fit.ByYou(swipe, HitTiming.Good).seconds, 1e-4f);
            // Over many balls they miss a little more, not a lot.
            int Missed(bool on)
            {
                int n = 0;
                for (uint k = 1; k <= 6000; k++)
                {
                    var r = new SwipeRally(s, k, OpponentKind.Friendly); r.SetForm(on, false, false);
                    r.ServeByThem(); var b = r.ByYou(swipe, HitTiming.Good);
                    if (!b.reached || r.ByThem().outcome != ShotOutcome.In) n++;
                }
                return n;
            }
            int a = Missed(false), c = Missed(true);
            Assert.Greater(c, a); Assert.Less(c, a * 1.12f);
        }
    }
}
