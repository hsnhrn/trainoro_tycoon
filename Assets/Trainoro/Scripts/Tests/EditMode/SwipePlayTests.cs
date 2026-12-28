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

        /// <summary>A player whose swipes scatter by <paramref name="scatter"/> seconds (more with quick balls and with a change
        /// of pace), who forgets some, and aims (also at the stars) as often as <paramref name="skill"/> says.</summary>
        static bool PlayMatch(SwipeRally g, SimRandom rng, float scatter, float forget, float skill, out float seconds, out TableMatch m)
        {
            m = new TableMatch(true, 1, S.pointsToWin, true);
            seconds = 0f;
            while (!m.Over)
            {
                seconds += 3.2f; // the serve, and the wait after the point
                bool yours;
                Swipe Pick()
                {
                    bool aims = rng.NextFloat() < skill;
                    return new Swipe { aim = !aims ? rng.Range(-0.5f, 0.5f) : g.Bonus != BonusTarget.None ? g.BonusSide : rng.NextFloat() < 0.5f ? -1f : 1f, power = rng.Range(0f, 0.4f + skill) };
                }
                var b = m.YouServe ? g.ServeByYou(Pick()) : g.ServeByThem();
                bool toYou = !m.YouServe;
                float used = S.startFlight;
                while (true)
                {
                    seconds += b.seconds;
                    if (toYou)
                    {
                        float quick = S.startFlight / b.seconds;
                        float e = S.bestMoment + scatter * quick * (rng.NextFloat() + rng.NextFloat() + rng.NextFloat() - 1.5f) * 2f + (used - b.seconds) * 0.25f;
                        used = b.seconds;
                        if (rng.NextFloat() < forget * quick || e > g.LateLimit) { yours = false; break; }
                        b = g.ByYou(Pick(), g.Judge(e));
                        if (b.outcome != ShotOutcome.In) { yours = false; break; }
                    }
                    else
                    {
                        if (!b.reached) { yours = true; break; }
                        b = g.ByThem();
                        if (b.outcome != ShotOutcome.In) { yours = true; break; }
                    }
                    toYou = !toYou;
                }
                m.Point(yours, g.Point(yours, out _));
            }
            return m.YouWon;
        }

        static float Wins(OpponentKind kind, float scatter, float forget, float skill, out float time, out float stars, out float lost)
        {
            var rng = new SimRandom(5);
            int won = 0; time = 0f; stars = lost = 0f;
            const int n = 1000;
            for (int i = 0; i < n; i++)
            {
                if (PlayMatch(new SwipeRally(S, rng.NextUInt(), kind, true), rng, scatter, forget, skill, out float s, out var m)) won++;
                time += s / n; stars += Opponents.StarsFor(m.You, m.Them) / (float)n; lost += m.Them / (float)n;
            }
            return won / (float)n;
        }

        [Test]
        public void EachOpponentIsHarder_AndAMatchTakesAMinuteOrTwo()
        {
            var win = new float[3, Opponents.Count];
            for (int k = 0; k < Opponents.Count; k++)
                for (int who = 0; who < 3; who++)
                {
                    float scatter = new[] { 0.16f, 0.12f, 0.08f }[who], forget = new[] { 0.1f, 0.05f, 0.02f }[who], skill = new[] { 0.2f, 0.45f, 0.75f }[who];
                    win[who, k] = Wins((OpponentKind)k, scatter, forget, skill, out float t, out float stars, out float lost);
                    TestContext.WriteLine($"{(OpponentKind)k} {new[] { "beginner", "average", "good" }[who]}: won {win[who, k]:P0}, {t:0} s, {stars:0.0} stars, {lost:0.0} points lost");
                    if (k == 0 && who == 2) Assert.That(lost, Is.InRange(1f, 2f), "no walkover, even for a good player");
                    Assert.That(t, Is.InRange(20f, 130f));
                }
            Assert.That(win[0, 0], Is.InRange(0.55f, 0.8f), "a beginner beats the friendly one mostly");
            Assert.That(win[2, 4], Is.InRange(0.4f, 0.65f), "the champion is a match for a good player");
            for (int who = 0; who < 3; who++)
            {
                for (int k = 1; k < 4; k++) { Assert.LessOrEqual(win[who, k], win[who, 0]); if (who == 0) Assert.Less(win[0, k], win[0, 0] - 0.1f); } // the good player wins all of these
                for (int k = 0; k < 4; k++) Assert.Less(win[who, 4], win[who, k]);
            }
        }

        [Test]
        public void TheyRaiseTheirGame_WhenYouWinPointsInARow()
        {
            var g = new SwipeRally(S, 2, OpponentKind.Friendly, true);
            Assert.AreEqual(HitTiming.Good, g.Judge(S.bestMoment - 0.18f));
            g.Point(true); Assert.AreEqual(0f, g.Push, "one point is no run");
            g.Point(true); Assert.AreEqual(1f, g.Push);
            Assert.AreEqual(HitTiming.Early, g.Judge(S.bestMoment - 0.18f));
            g.Point(false); Assert.AreEqual(0f, g.Push);
            var demo = new SwipeRally(S, 2);
            demo.Point(true); demo.Point(true); demo.Point(true);
            Assert.AreEqual(0f, demo.Push, "not while you show a member their fix");
        }

        [Test]
        public void SixFlamesMakeAPowerShot_ThatIsRarelyReturned()
        {
            int gone = 0;
            const int n = 1000;
            for (uint i = 1; i <= n; i++)
            {
                var g = new SwipeRally(S, i, OpponentKind.Wall, true);
                g.ServeByThem();
                Assert.IsFalse(g.ByYou(default, HitTiming.Perfect).power);
                Assert.AreEqual(2, g.Flames);
                g.ByYou(default, HitTiming.Early); Assert.AreEqual(2, g.Flames, "a bad hit gives none");
                g.ByYou(default, HitTiming.Perfect); g.ByYou(default, HitTiming.Good); g.ByYou(default, HitTiming.Good);
                Assert.IsTrue(g.PowerReady);
                Assert.IsFalse(g.ByYou(default, HitTiming.Late).power, "a badly timed ball keeps the flames");
                Assert.IsFalse(g.ByYou(new Swipe { chop = true }, HitTiming.Good).power, "so does a chop");
                var b = g.ByYou(default, HitTiming.Good);
                Assert.IsTrue(b.power); Assert.AreEqual(0, g.Flames); Assert.AreEqual(S.smashFlight, b.seconds);
                if (!b.reached || g.ByThem().outcome != ShotOutcome.In) gone++;
            }
            Assert.That(gone / (float)n, Is.InRange(0.5f, 0.7f), "the wall gets more of them back");
            var demo = new SwipeRally(S, 1);
            demo.ServeByThem();
            for (int i = 0; i < 20; i++) { demo.ByYou(default, HitTiming.Perfect); demo.ByThem(); Assert.AreEqual(BonusTarget.None, demo.Bonus); }
            Assert.AreEqual(0, demo.Flames, "no extras while you show a member their fix");
        }

        [Test]
        public void TheStarGivesFlames_TheGoldenOneOnceAMatchADoublePoint()
        {
            int flames = 0, doubles = 0;
            for (uint seed = 1; seed <= 300; seed++)
            {
                var g = new SwipeRally(S, seed, OpponentKind.Friendly, true);
                int gold = 0;
                for (int point = 0; point < 8; point++)
                {
                    g.ServeByThem();
                    for (int i = 0; i < 6; i++)
                    {
                        if (g.ByThem().outcome != ShotOutcome.In) continue;
                        if (g.Bonus == BonusTarget.None) { g.ByYou(default, HitTiming.Early); continue; }
                        var want = g.Bonus;
                        int before = g.Flames;
                        Assert.AreEqual(BonusTarget.None, g.ByYou(new Swipe { aim = g.BonusSide }, HitTiming.Early).hit, "a soft ball doesn't count");
                        if (g.Bonus == BonusTarget.None) g.ByThem();
                        if (g.Bonus != want) continue;
                        Assert.AreEqual(want, g.ByYou(new Swipe { aim = g.BonusSide, chop = true }, HitTiming.Good).hit);
                        if (want == BonusTarget.Flames) { flames++; Assert.AreEqual(Mathf.Min(6, before + 4), g.Flames); }
                        else { gold++; Assert.IsTrue(g.DoublePoint); break; }
                    }
                    bool doubled = g.DoublePoint;
                    if (doubled) doubles++;
                    Assert.AreEqual(doubled && point % 2 == 0 ? 2 : 1, g.Point(point % 2 == 0, out _));
                }
                Assert.LessOrEqual(gold, 1);
            }
            Assert.Greater(flames, 100); Assert.Greater(doubles, 30);
        }

        [Test]
        public void ALongRallyWon_GivesFlames()
        {
            var g = new SwipeRally(S, 4, OpponentKind.Friendly, true);
            g.ServeByThem();
            for (int i = 0; i < 4; i++) { g.ByYou(default, HitTiming.Early); g.ByThem(); }
            Assert.AreEqual(9, g.Length); Assert.AreEqual(0, g.Flames);
            g.Point(true, out bool lng);
            Assert.IsTrue(lng); Assert.AreEqual(2, g.Flames);
            g.ServeByThem(); g.Point(true, out lng);
            Assert.IsFalse(lng);
        }

        [Test]
        public void ADoublePoint_CountsTwo_AndTheServeStillAlternates()
        {
            var m = new TableMatch(true, 1, 5, true);
            m.Point(true, 2);
            Assert.AreEqual(2, m.You); Assert.IsFalse(m.YouServe);
            m.Point(true); m.Point(true); Assert.IsFalse(m.YouServe);
            Assert.AreEqual(TableMatch.Result.MatchWon, m.Point(true, 2));
            Assert.AreEqual(5, m.You);
        }

        [Test]
        public void Stars_AndUnlocking()
        {
            Assert.AreEqual(new[] { 0, 1, 1, 2, 3, 3 }, new[] { Opponents.StarsFor(4, 5), Opponents.StarsFor(5, 4), Opponents.StarsFor(5, 3), Opponents.StarsFor(5, 2), Opponents.StarsFor(5, 1), Opponents.StarsFor(5, 0) });
            var stars = new int[Opponents.Count];
            Assert.AreEqual(1, Opponents.Unlocked(i => stars[i]));
            stars[0] = 1; Assert.AreEqual(2, Opponents.Unlocked(i => stars[i]));
            stars[1] = 3; Assert.AreEqual(3, Opponents.Unlocked(i => stars[i]));
            var rng = new SimRandom(3);
            var seen = new int[Opponents.Count];
            for (int i = 0; i < 1000; i++) seen[(int)Opponents.Pick(rng, k => stars[k])]++;
            Assert.AreEqual(0, seen[3] + seen[4], "not unlocked yet");
            Assert.Greater(seen[2], 550); Assert.Greater(seen[0], seen[1]); Assert.Greater(seen[1], 0);
            for (int i = 0; i < Opponents.Count; i++) stars[i] = 3;
            Assert.AreEqual(5, Opponents.Unlocked(i => stars[i]));
        }

        [Test]
        public void TheTricksterChangesSides()
        {
            var g = new SwipeRally(S, 9, OpponentKind.Trickster, true);
            int tricks = 0;
            for (int i = 0; i < 300; i++)
            {
                g.ServeByThem(); g.ByYou(default, HitTiming.Good);
                var b = g.ByThem();
                Assert.GreaterOrEqual(b.seconds, S.smashFlight);
                if (!b.feint) continue;
                tricks++;
                Assert.Greater(Mathf.Abs(b.shown - b.target), 0.5f); Assert.LessOrEqual(Mathf.Abs(b.shown), S.aimWidth + 0.001f);
            }
            Assert.Greater(tricks, 80);
        }

        [Test]
        public void EveryText_IsGerman()
        {
            var loc = new LocTable(Resources.Load<TextAsset>("Text/de").text);
            for (int i = 0; i < Opponents.Count; i++)
            {
                var k = (OpponentKind)i;
                Assert.AreNotEqual(Opponents.Name(k), loc.Translate(Opponents.Name(k)));
                Assert.AreNotEqual(Opponents.About(k), loc.Translate(Opponents.About(k)));
                string de = loc.Translate($"New opponent: {Opponents.Name(k)} wants to play you!");
                StringAssert.StartsWith("Neuer Gegner: D", de); StringAssert.DoesNotContain("The ", de);
            }
            foreach (var t in new[] { "POWER SHOT!", "DOUBLE POINT!", "ON TARGET!", "LONG RALLY!", "Rally 7", "This point: x2", "Aim at the star: more flames",
                "Aim at the golden star: this point counts double", "POWER SHOT ready: hit the next ball well!", "YOUR OPPONENTS", "Beat the one above first." })
                Assert.AreNotEqual(t, loc.Translate(t));
        }
    }
}
