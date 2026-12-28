using NUnit.Framework;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro.Tests
{
    /// <summary>PLAY-001: reading a swipe, timing, the short match, and how often the opponent gets a ball back.</summary>
    public class SwipePlayTests
    {
        static readonly PlaySettings S = new PlaySettings();
        const float H = 1000f, Frame = 1f / 60f;

        /// <summary>A finger moving at <paramref name="speed"/> (screen heights per second) for some frames, then lifted.</summary>
        static bool Drag(SwipeReader r, Vector2 dir, float speed, int frames, out int hitFrame, int rest = 0)
        {
            var at = new Vector2(500f, 300f);
            bool hit = false; hitFrame = -1;
            for (int i = 0; i <= rest + frames; i++)
            {
                if (i > rest) at += dir.normalized * (speed * H * Frame);
                if (r.Feed(10f + i * Frame, i == 0, i < rest + frames, at, H) == SwipeReader.Read.Hit) { Assert.IsFalse(hit, "one hit per touch"); hit = true; hitFrame = i; }
            }
            return hit;
        }

        [Test]
        public void ASwipeAims_AndCountsBeforeTheFingerIsLifted()
        {
            var r = new SwipeReader(S);
            Assert.IsTrue(Drag(r, Vector2.up, 3f, 20, out int f));
            Assert.Less(f, 5);
            Assert.AreEqual(0f, r.Last.aim, 0.01f);
            Assert.IsTrue(Drag(r, new Vector2(1f, 1f), 3f, 12, out _));
            Assert.Greater(r.Last.aim, 0.8f);
            Assert.IsTrue(Drag(r, new Vector2(-1f, 0.2f), 3f, 12, out _));
            Assert.AreEqual(-1f, r.Last.aim, 0.01f);
            Assert.IsTrue(Drag(r, Vector2.up, 3f, 12, out f, rest: 60)); // a finger that lay on the screen first
            Assert.Less(f - 60, 5);
        }

        [Test]
        public void AFastSwipeIsHard_ASlowOneSoft_ATapGoesToTheMiddle()
        {
            var r = new SwipeReader(S);
            Drag(r, Vector2.up, 6f, 8, out _);
            Assert.Greater(r.Last.power, 0.9f);
            Drag(r, Vector2.up, 1.2f, 20, out _);
            Assert.Less(r.Last.power, 0.1f);
            Assert.AreEqual(SwipeReader.Read.None, r.Feed(20f, true, true, Vector2.one * 300f, H));
            Assert.AreEqual(SwipeReader.Read.Hit, r.Feed(20.1f, false, false, Vector2.one * 303f, H));
            Assert.AreEqual(0f, r.Last.aim);
            Assert.AreEqual(0.1f, r.Age, 0.001f);
            // Held for long and lifted: not a hit. A touch on a button never starts one.
            r.Feed(21f, true, true, Vector2.one * 300f, H);
            Assert.AreEqual(SwipeReader.Read.None, r.Feed(22f, false, false, Vector2.one * 300f, H));
            Assert.AreEqual(SwipeReader.Read.None, r.Feed(23f, false, true, Vector2.one * 900f, H));
        }

        [Test]
        public void TheBodyStaysAtTheTable_WhenTheClipStepsFarBack()
        {
            Assert.AreEqual(0f, Person.LineShift(-0.1f)); // a normal stroke is left as it is
            Assert.AreEqual(0f, Person.LineShift(0.2f));
            Assert.AreEqual(-0.15f, -1f + Person.LineShift(-1f), 0.001f); // the chop: only a small step back
        }

        [Test]
        public void ASwipeDownIsAChop()
        {
            var r = new SwipeReader(S);
            Drag(r, Vector2.down, 3f, 12, out _);
            Assert.IsTrue(r.Last.chop);
            Drag(r, new Vector2(0.6f, -1f), 3f, 12, out _);
            Assert.IsTrue(r.Last.chop); Assert.Greater(r.Last.aim, 0.5f);
            Drag(r, new Vector2(1f, -0.3f), 3f, 12, out _); // a sideways swipe that dips a little
            Assert.IsFalse(r.Last.chop);
        }

        [Test]
        public void AChopSlowsTheRally_AndStopsAttacks_ButChoppingAlwaysIsNoTrick()
        {
            var chop = new Swipe { chop = true };
            var g = new SwipeRally(S, 3);
            g.ServeByThem();
            for (int i = 0; i < 12; i++) g.ByThem();
            float before = g.Flight;
            Assert.Greater(g.ByYou(chop, HitTiming.Good).seconds, before * 1.2f);
            Assert.Greater(g.Flight, before);
            Assert.IsFalse(g.ByYou(chop, HitTiming.Late).chop, "badly timed: only a soft ball");
            int hard = 0;
            for (int i = 0; i < 2000; i++) { g.ServeByThem(); g.ByYou(chop, HitTiming.Good); if (g.ByThem().hard) hard++; }
            Assert.Less(hard, 120);
            // Chopping every ball wins less per ball than playing to the sides.
            int won = 0, balls = 0;
            for (int i = 0; i < 2000; i++)
            {
                g.ServeByThem();
                for (int k = 0; k < 6; k++) { balls++; var b = g.ByYou(chop, HitTiming.Good); if (!b.reached || g.ByThem().outcome != ShotOutcome.In) { won++; break; } }
            }
            Assert.Less(won / (float)balls, WinShare(1f, 0f, HitTiming.Good));
        }

        [Test]
        public void Timing_AndMoreTimeAfterTwoLostPoints()
        {
            var g = new SwipeRally(S, 1);
            Assert.AreEqual(HitTiming.Perfect, g.Judge(S.bestMoment));
            Assert.AreEqual(HitTiming.Good, g.Judge(S.bestMoment - 0.15f));
            Assert.AreEqual(HitTiming.Early, g.Judge(-0.6f));
            Assert.AreEqual(HitTiming.Late, g.Judge(0.2f));
            float limit = g.LateLimit;
            g.Point(false); Assert.AreEqual(limit, g.LateLimit);
            g.Point(false); Assert.Greater(g.LateLimit, limit);
            Assert.AreEqual(HitTiming.Good, g.Judge(0.2f));
            g.Point(true); Assert.AreEqual(limit, g.LateLimit);
        }

        [Test]
        public void TheRallyGetsFaster_ButNeverBelowTheLimit()
        {
            var g = new SwipeRally(S, 1);
            g.ServeByThem();
            float first = g.Flight;
            for (int i = 0; i < 40; i++) g.ByThem();
            Assert.Less(g.Flight, first);
            Assert.AreEqual(S.minFlight, g.Flight);
        }

        static float WinShare(float aim, float power, HitTiming timing)
        {
            var g = new SwipeRally(S, 7);
            int won = 0;
            const int n = 4000;
            for (int i = 0; i < n; i++)
            {
                g.ServeByThem();
                var b = g.ByYou(new Swipe { aim = aim, power = power }, timing);
                if (!b.reached || g.ByThem().outcome != ShotOutcome.In) won++;
            }
            return won / (float)n;
        }

        [Test]
        public void AimingAway_HittingHard_AndGoodTiming_WinMorePoints()
        {
            float middle = WinShare(0f, 0f, HitTiming.Good);
            Assert.Greater(WinShare(1f, 0f, HitTiming.Good), middle + 0.1f);
            Assert.Greater(WinShare(-1f, 0f, HitTiming.Good), middle + 0.1f);
            Assert.Greater(WinShare(0f, 1f, HitTiming.Good), middle + 0.05f);
            Assert.Greater(WinShare(0f, 0f, HitTiming.Perfect), middle + 0.03f);
            Assert.Less(WinShare(1f, 1f, HitTiming.Late), middle + 0.05f);
        }

        [Test]
        public void FirstToFive_AtFourAllTheNextPointDecides_AndTheServeAlternates()
        {
            var m = new TableMatch(true, 1, 5, true);
            var serves = "";
            for (int i = 0; i < 8; i++) { serves += m.YouServe ? 'Y' : 'T'; m.Point(i % 2 == 0); }
            Assert.AreEqual("YTYTYTYT", serves);
            Assert.IsTrue(m.Deuce);
            Assert.AreEqual(TableMatch.Result.MatchWon, m.Point(true));
            Assert.AreEqual(5, m.You); Assert.AreEqual(4, m.Them);
        }

        /// <summary>A player whose swipes scatter by <paramref name="scatter"/> seconds and who forgets some.</summary>
        static bool PlayMatch(SwipeRally g, SimRandom rng, float scatter, float forget, float skill, out float seconds)
        {
            var m = new TableMatch(true, 1, S.pointsToWin, true);
            seconds = 0f;
            while (!m.Over)
            {
                seconds += 3.2f; // the serve, and the wait after the point
                bool yours;
                Swipe Pick() => new Swipe { aim = rng.NextFloat() < skill ? (rng.NextFloat() < 0.5f ? -1f : 1f) : rng.Range(-0.5f, 0.5f), power = rng.Range(0f, 0.4f + skill) };
                var b = m.YouServe ? g.ServeByYou(Pick()) : g.ServeByThem();
                bool toYou = !m.YouServe;
                while (true)
                {
                    seconds += b.seconds;
                    if (toYou)
                    {
                        float e = S.bestMoment + scatter * (rng.NextFloat() + rng.NextFloat() + rng.NextFloat() - 1.5f) * 2f;
                        if (rng.NextFloat() < forget || e > g.LateLimit) { yours = false; break; }
                        b = g.ByYou(Pick(), g.Judge(e));
                    }
                    else
                    {
                        if (!b.reached) { yours = true; break; }
                        b = g.ByThem();
                        if (b.outcome != ShotOutcome.In) { yours = true; break; }
                    }
                    toYou = !toYou;
                }
                g.Point(yours); m.Point(yours);
            }
            return m.YouWon;
        }

        [Test]
        public void ABeginnerWinsMostGamesAgainstAFriendlyOpponent_InOneToTwoMinutes()
        {
            var rng = new SimRandom(5);
            int won = 0; float time = 0f;
            const int n = 1000;
            for (int i = 0; i < n; i++)
            {
                if (PlayMatch(new SwipeRally(S, rng.NextUInt()), rng, 0.16f, 0.1f, 0.2f, out float s)) won++;
                time += s;
            }
            TestContext.WriteLine($"won {won / (float)n:P0}, {time / n:0} s");
            Assert.That(won / (float)n, Is.InRange(0.55f, 0.85f));
            Assert.That(time / n, Is.InRange(35f, 120f));
        }
    }
}
