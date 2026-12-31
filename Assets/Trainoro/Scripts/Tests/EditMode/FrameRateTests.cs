using NUnit.Framework;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>PERF-004: fewer pictures a second while nothing needs to be smooth.</summary>
    public class FrameRateTests
    {
        int _before;

        [SetUp] public void Up() { _before = Application.targetFrameRate; FrameRate.Forget(); }
        [TearDown] public void Down() { FrameRate.Forget(); FrameRate.Choose(30); Application.targetFrameRate = _before; }

        static void Run(float seconds, bool calm, bool touched = false) { for (float t = 0f; t < seconds; t += 0.1f) FrameRate.Frame(0.1f, calm, touched); }

        [Test]
        public void Calm_GoesDown_AndTheFirstTouchBringsItBack()
        {
            FrameRate.Choose(60);
            Run(FrameRate.Wait - 0.5f, true);
            Assert.AreEqual(60, FrameRate.Target);
            Run(1f, true);
            Assert.AreEqual(30, FrameRate.Target);
            Assert.AreEqual(30, Application.targetFrameRate);
            Assert.AreEqual(60, FrameRate.Chosen, "the player's setting stays");
            FrameRate.Frame(0.03f, true, true);
            Assert.AreEqual(60, Application.targetFrameRate);
            Run(FrameRate.Wait - 0.5f, true);
            Assert.IsFalse(FrameRate.Saving, "the wait starts again after a touch");
        }

        [Test]
        public void Play_IsNeverSlowedDown()
        {
            FrameRate.Choose(60);
            Run(60f, false);
            Assert.AreEqual(60, FrameRate.Target);
            Run(10f, true);
            FrameRate.Frame(0.03f, false, false); // the window closes by itself or a match starts
            Assert.AreEqual(60, Application.targetFrameRate);
        }

        [Test]
        public void Thirty_StaysThirty_AndLoadingIsNoReading()
        {
            FrameRate.Choose(30);
            Run(20f, true);
            Assert.IsFalse(FrameRate.Saving);
            FrameRate.Choose(60);
            FrameRate.Frame(30f, true, false);
            Assert.IsFalse(FrameRate.Saving);
        }

        [TestCase(true, false, false, false, true)]   // paused, looking at the hall
        [TestCase(false, false, false, false, false)] // the hall runs
        [TestCase(false, false, true, false, true)]   // reading a window while the hall runs
        [TestCase(true, true, false, false, false)]   // walking about in a paused club
        [TestCase(false, true, true, false, true)]    // the computer in walk mode
        [TestCase(true, false, true, true, false)]    // a match or a trophy picture
        public void WhatCountsAsCalm(bool paused, bool walking, bool window, bool show, bool calm) =>
            Assert.AreEqual(calm, FrameRate.IsCalm(paused, walking, window, show));
    }
}
