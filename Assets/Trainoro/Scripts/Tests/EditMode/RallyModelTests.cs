using NUnit.Framework;
using UnityEngine;

namespace Trainoro.Tests
{
    public class RallyModelTests
    {
        static readonly Vector3 A = new Vector3(0.13f, 1.11f, -1.37f), B = new Vector3(-0.15f, 1.13f, 1.37f);

        [Test]
        public void Strokes_AreMixed_AndDrillsHaveNoSmash()
        {
            int f = 0, b = 0, s = 0;
            for (int i = 0; i < 100; i++)
            {
                var k = RallyModel.Next(i / 100f, true);
                if (k == Stroke.Forehand) f++; else if (k == Stroke.Backhand) b++; else s++;
                Assert.AreNotEqual(Stroke.Smash, RallyModel.Next(i / 100f, false));
            }
            Assert.That(f, Is.InRange(40, 60)); Assert.That(b, Is.InRange(30, 50)); Assert.That(s, Is.InRange(3, 12));
        }

        [Test]
        public void Ball_StartsAndEndsAtTheBats_AndClearsTheNet([Values(false, true)] bool serve, [Values(false, true)] bool smash, [Values(false, true)] bool lob)
        {
            var from = A; var to = B;
            if (smash) from.y = 1.53f;
            if (lob) to.y = 1.53f;
            Assert.Less(Vector3.Distance(from, RallyModel.Flight(from, to, 0f, 0f, serve)), 1e-3f);
            Assert.Less(Vector3.Distance(to, RallyModel.Flight(from, to, 0f, 1f, serve)), 1e-3f);
            var last = from;
            for (float u = 0f; u <= 1f; u += 0.005f)
            {
                var p = RallyModel.Flight(from, to, 0f, u, serve);
                Assert.Less(Vector3.Distance(last, p), 0.08f, "no jump at " + u);
                if (Mathf.Abs(p.z) < 0.03f) Assert.Greater(p.y, 0.76f + 0.1525f + 0.02f, "over the net");
                last = p;
            }
        }

        [Test]
        public void Toss_RisesAtLeast16cm_AndMeetsTheBat()
        {
            var r = RallyModel.ServeRelease; var h = RallyModel.ServeContact;
            float top = 0f, total = RallyModel.ServeHitAt - RallyModel.ReleaseAt;
            for (float t = 0f; t <= total; t += 0.01f) top = Mathf.Max(top, RallyModel.Toss(r, h, t).y);
            Assert.Greater(top - r.y, 0.16f);
            Assert.Less(Vector3.Distance(h, RallyModel.Toss(r, h, total)), 1e-3f);
        }

        [Test]
        public void MissedBall_FallsToTheFloor_AndStaysThere()
        {
            Assert.AreEqual(B.y, RallyModel.Missed(B, Vector3.forward, 0f, 0f).y, 1e-3f);
            Assert.AreEqual(0.035f, RallyModel.Missed(B, Vector3.forward, 0f, RallyModel.MissSeconds).y, 1e-3f);
        }

        [Test]
        public void MatchRallies_AreShortAndInRange()
        {
            // KI-102: match points are 1–5 hits (training rallies 5–16), so the games of a match fit their play time.
            Assert.AreEqual(1, RallyModel.MatchLength(0f));
            Assert.AreEqual(5, RallyModel.MatchLength(0.999f));
            Assert.AreEqual(5, RallyModel.MatchLength(1f));
            for (float r = 0f; r <= 1f; r += 0.01f)
            {
                Assert.That(RallyModel.MatchLength(r), Is.InRange(1, 5));
                Assert.Less(RallyModel.MatchLength(r), RallyModel.Length(r) + 1);
            }
        }
    }
}
