using NUnit.Framework;

namespace Trainoro.Tests
{
    /// <summary>KI-051: club coaches only coach tables with players, otherwise talk, rest or stand aside.</summary>
    public class CoachIdleTests
    {
        [Test]
        public void Table_NeedsCoaching_OnlyWhenBothPlayersArrived()
        {
            Assert.IsTrue(CoachIdleModel.TableNeedsCoaching(true, false, false, true, true));
            Assert.IsFalse(CoachIdleModel.TableNeedsCoaching(true, false, false, true, false), "one still changing");
            Assert.IsFalse(CoachIdleModel.TableNeedsCoaching(false, false, false, false, false), "empty table");
            Assert.IsFalse(CoachIdleModel.TableNeedsCoaching(true, false, true, true, true), "pair leaving");
            Assert.IsFalse(CoachIdleModel.TableNeedsCoaching(true, true, false, true, true), "squad has its own coach");
        }

        [Test]
        public void Idle_Helps_Talks_Rests_OrGoesRound_ButNeverJustStands()
        {
            Assert.AreEqual(CoachIdle.Help, CoachIdleModel.Choose(2, 6, true, 0.1f), "a second coach joins a game");
            Assert.AreEqual(CoachIdle.Talk, CoachIdleModel.Choose(2, 6, false, 0.1f));
            Assert.AreEqual(CoachIdle.Talk, CoachIdleModel.Choose(2, 6, true, 0.7f));
            Assert.AreEqual(CoachIdle.Rest, CoachIdleModel.Choose(0, 5, true, 0.95f), "a short rest now and then");
            Assert.AreEqual(CoachIdle.Round, CoachIdleModel.Choose(0, 2, false, 0.95f), "keeps two seats for a waiting pair");
            Assert.AreEqual(CoachIdle.Round, CoachIdleModel.Choose(0, 0, false, 0.5f));
        }
    }
}
