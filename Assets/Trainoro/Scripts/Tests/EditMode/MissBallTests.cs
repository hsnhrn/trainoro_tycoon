using NUnit.Framework;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>KI-106: a ball scored as a miss (net, long, wide) must not bounce on the receiver's half.</summary>
    public class MissBallTests
    {
        static readonly float[] Xs = { -0.75f, -0.5f, -0.25f, 0f, 0.25f, 0.5f, 0.75f };
        static readonly float[] Ys = { -0.5f, -0.3f, -0.1f, 0.05f };
        static readonly float[] Zs = { 0.08f, 0.2f, 0.35f, 0.5f };
        static readonly float[] Spins = { -25f, 0f, 25f };
        static readonly float[] LandXs = { 10f, 60f, 76f, 77f, 100f, 145f };
        static readonly float[] Rs = { 0f, 0.5f, 1f };

        [TestCase(ShotOutcome.Wide)]
        [TestCase(ShotOutcome.Long)]
        [TestCase(ShotOutcome.Net)]
        public void MissedBalls_NeverBounceOnTheReceiversHalf(ShotOutcome outcome)
        {
            int n = 0, good = 0, oldGood = 0;
            foreach (var x in Xs)
            foreach (var y in Ys)
            foreach (var z in Zs)
            foreach (var spin in Spins)
            foreach (var landX in LandXs)
            foreach (var r in Rs)
            {
                n++;
                if (BallPhysics.BouncesOnFarHalf(BallPhysics.MissLaunch(outcome, x, y, z, spin, landX, r))) good++;
                if (outcome == ShotOutcome.Wide && BallPhysics.BouncesOnFarHalf(OldWide(x, y, z, spin, landX))) oldGood++;
            }
            if (outcome == ShotOutcome.Wide) Debug.Log($"KI-106 wide balls landing in: old launch {oldGood}/{n}, new {good}/{n}");
            Assert.AreEqual(0, good, $"{good} of {n} {outcome} balls bounced on the receiver's half");
        }

        /// <summary>The launch before KI-106: sideways speed for a fixed 0.55 s.</summary>
        static BallPhysics OldWide(float x, float y, float z, float spin, float landX)
        {
            var b = BallPhysics.Aimed(x, y, z, 2.1f, Mathf.Max(z, 0.35f), topspin: spin * 0.04f);
            float side = landX < 76f ? -1f : 1f;
            b.vx = (side * 1.15f - x) / 0.55f;
            return b;
        }
    }
}
