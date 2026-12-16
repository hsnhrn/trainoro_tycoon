using NUnit.Framework;
using Trainoro.Simulation;

namespace Trainoro.Tests
{
    /// <summary>TECH-006: the manager's own rally: which stroke answers which ball, the timing windows, the verdict.</summary>
    public class ManagerRallyTests
    {
        static Shot Ball(BallSpin spin, bool shortBall = false, bool high = false, float landX = 40f) =>
            new Shot { byA = true, kind = StrokeKind.FhDrive, spin = spin, shortBall = shortBall, high = high, landX = landX, landY = 230f };

        [Test]
        public void Answer_FollowsTheBall()
        {
            // Short backspin: push or flick; a loop or a drive goes into the net.
            var shortBack = Ball(BallSpin.Backspin, shortBall: true);
            Assert.AreEqual(ShotOutcome.In, ManagerRally.Answer(PlayChoice.Push, shortBack, out _));
            Assert.AreEqual(ShotOutcome.In, ManagerRally.Answer(PlayChoice.Flick, shortBack, out _));
            Assert.AreEqual(ShotOutcome.Net, ManagerRally.Answer(PlayChoice.Loop, shortBack, out var why));
            Assert.IsFalse(string.IsNullOrEmpty(why));
            Assert.AreEqual(ShotOutcome.Net, ManagerRally.Answer(PlayChoice.Drive, shortBack, out _));
            // Long backspin: loop it (or push); flat goes into the net.
            var longBack = Ball(BallSpin.Backspin);
            Assert.AreEqual(ShotOutcome.In, ManagerRally.Answer(PlayChoice.Loop, longBack, out _));
            Assert.AreEqual(ShotOutcome.Net, ManagerRally.Answer(PlayChoice.Block, longBack, out _));
            // Topspin: block or counter; a push goes long.
            var top = Ball(BallSpin.Topspin);
            Assert.AreEqual(ShotOutcome.In, ManagerRally.Answer(PlayChoice.Block, top, out _));
            Assert.AreEqual(ShotOutcome.Long, ManagerRally.Answer(PlayChoice.Push, top, out _));
            // A high ball: smash it.
            var high = Ball(BallSpin.Topspin, high: true);
            Assert.AreEqual(ShotOutcome.In, ManagerRally.Answer(PlayChoice.Smash, high, out _));
            Assert.AreEqual(ShotOutcome.Long, ManagerRally.Answer(PlayChoice.Push, high, out _));
            // Sidespin: a passive block goes off the side.
            Assert.AreEqual(ShotOutcome.Wide, ManagerRally.Answer(PlayChoice.Block, Ball(BallSpin.Sidespin), out _));
            // A float: attack it; a block has no pace and drops into the net.
            Assert.AreEqual(ShotOutcome.In, ManagerRally.Answer(PlayChoice.Drive, Ball(BallSpin.None), out _));
            Assert.AreEqual(ShotOutcome.Net, ManagerRally.Answer(PlayChoice.Block, Ball(BallSpin.None), out _));
        }

        [Test]
        public void EveryBall_HasARightAnswer_AndEveryWrongOneSaysWhy()
        {
            foreach (BallSpin spin in System.Enum.GetValues(typeof(BallSpin)))
                foreach (bool shortBall in new[] { false, true })
                    foreach (bool high in new[] { false, true })
                    {
                        var ball = Ball(spin, shortBall, high);
                        int right = 0;
                        foreach (var c in ManagerRally.Buttons)
                        {
                            var o = ManagerRally.Answer(c, ball, out var why);
                            if (o == ShotOutcome.In) { right++; Assert.IsNull(why); }
                            else Assert.IsFalse(string.IsNullOrEmpty(why), $"{spin} short={shortBall} high={high} {c}");
                        }
                        Assert.Greater(right, 0, $"{spin} short={shortBall} high={high}");
                        Assert.Less(right, ManagerRally.Buttons.Length, $"{spin} short={shortBall} high={high}: every stroke works");
                    }
        }

        [Test]
        public void Timing_Windows()
        {
            Assert.AreEqual(HitTiming.Perfect, ManagerRally.Timing(0f));
            Assert.AreEqual(HitTiming.Perfect, ManagerRally.Timing(0.05f));
            Assert.AreEqual(HitTiming.Good, ManagerRally.Timing(-0.1f));
            Assert.AreEqual(HitTiming.Good, ManagerRally.Timing(0.11f));
            Assert.AreEqual(HitTiming.Early, ManagerRally.Timing(-0.2f));
            Assert.AreEqual(HitTiming.Late, ManagerRally.Timing(0.2f));
            Assert.AreEqual(HitTiming.Late, ManagerRally.Timing(null));
            // The ring closes before contact, so a late press is still judged before the bat meets the ball.
            Assert.GreaterOrEqual(ManagerRally.RingLead, ManagerRally.GoodWindow);
        }

        [Test]
        public void Judge_StrokeFirst_ThenTiming()
        {
            var shortBack = Ball(BallSpin.Backspin, shortBall: true);
            Assert.AreEqual(ShotOutcome.In, ManagerRally.Judge(PlayChoice.Push, 0.02f, shortBack, out var t, out _));
            Assert.AreEqual(HitTiming.Perfect, t);
            Assert.AreEqual(ShotOutcome.Wide, ManagerRally.Judge(PlayChoice.Push, -0.3f, shortBack, out t, out var why));
            Assert.AreEqual(HitTiming.Early, t);
            StringAssert.Contains("early", why);
            Assert.AreEqual(ShotOutcome.Long, ManagerRally.Judge(PlayChoice.Push, 0.3f, shortBack, out _, out _));
            // The wrong stroke fails however good the timing.
            Assert.AreEqual(ShotOutcome.Net, ManagerRally.Judge(PlayChoice.Drive, 0f, shortBack, out _, out _));
            // No choice at all.
            Assert.AreEqual(ShotOutcome.Long, ManagerRally.Judge(null, null, shortBack, out _, out why));
            Assert.IsFalse(string.IsNullOrEmpty(why));
            // Serves: on time is in; early or late is a fault serve.
            Assert.AreEqual(ShotOutcome.In, ManagerRally.JudgeServe(0.03f, out _, out _));
            Assert.AreEqual(ShotOutcome.ServeFault, ManagerRally.JudgeServe(0.4f, out _, out _));
            Assert.AreEqual(ShotOutcome.ServeFault, ManagerRally.JudgeServe(null, out _, out _));
        }

        [Test]
        public void StrokeSide_AndTheRead()
        {
            Assert.AreEqual(StrokeKind.FhPush, ManagerRally.Kind(PlayChoice.Push, true));
            Assert.AreEqual(StrokeKind.BhTopspin, ManagerRally.Kind(PlayChoice.Loop, false));
            Assert.AreEqual(StrokeKind.FhSmash, ManagerRally.Kind(PlayChoice.Smash, false));
            Assert.IsTrue(ManagerRally.Forehand(Ball(BallSpin.None, landX: 30f)));
            Assert.IsFalse(ManagerRally.Forehand(Ball(BallSpin.None, landX: 120f)));
            var cat = TechniqueCatalog.Load();
            var serve = new Shot { kind = StrokeKind.Serve, serveId = ManagerRally.Serves[0], spin = BallSpin.Backspin, shortBall = true, landX = 120f };
            string read = ManagerRally.Read(serve, cat);
            StringAssert.Contains("short", read);
            StringAssert.Contains("backspin", read);
            StringAssert.Contains("backhand", read);
            // Every serve the manager can play is in the app's catalog.
            foreach (var id in ManagerRally.Serves) Assert.IsNotNull(cat.Serve(id), id);
        }
    }
}
