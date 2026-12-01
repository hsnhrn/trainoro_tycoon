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
        public void Idle_TalksToWaitingPeople_OrRests_OrStandsAside()
        {
            Assert.AreEqual(CoachIdle.Talk, CoachIdleModel.Choose(2, 6, 0.1f));
            Assert.AreEqual(CoachIdle.Rest, CoachIdleModel.Choose(2, 6, 0.9f));
            Assert.AreEqual(CoachIdle.Talk, CoachIdleModel.Choose(1, 0, 0.9f), "no seat to rest on: talk");
            Assert.AreEqual(CoachIdle.Rest, CoachIdleModel.Choose(0, 5, 0.1f), "nobody waiting: rest");
            Assert.AreEqual(CoachIdle.StandAside, CoachIdleModel.Choose(0, 2, 0.1f), "keeps two seats for a waiting pair");
            Assert.AreEqual(CoachIdle.StandAside, CoachIdleModel.Choose(0, 0, 0.5f));
        }
    }
}
