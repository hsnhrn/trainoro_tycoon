using NUnit.Framework;

namespace Trainoro.Tests
{
    /// <summary>TECH-012: your game as a real match (to 11, 2 clear, best of 3, 2 serves each).</summary>
    public class TableMatchTests
    {
        static void Play(TableMatch m, string points) { foreach (char c in points) m.Point(c == 'y'); }

        [Test]
        public void ElevenWinsAGame_AndTheScoreResets()
        {
            var m = new TableMatch(false);
            for (int i = 0; i < 10; i++) Assert.AreEqual(TableMatch.Result.Point, m.Point(true));
            Assert.AreEqual(1, m.GamePoint);
            Assert.IsFalse(m.MatchPoint);
            Assert.AreEqual(TableMatch.Result.GameWon, m.Point(true));
            Assert.AreEqual(1, m.GamesYou);
            Assert.AreEqual(0, m.You);
            Assert.AreEqual("11-0", m.History);
        }

        [Test]
        public void AtTenAll_TwoClearPointsAreNeeded()
        {
            var m = new TableMatch(true);
            Play(m, "yyyyyyyyyy" + "tttttttttt"); // 10-10
            Assert.IsTrue(m.Deuce);
            Assert.AreEqual(TableMatch.Result.Point, m.Point(true)); // 11-10: not yet
            Assert.AreEqual(1, m.GamePoint);
            Assert.AreEqual(TableMatch.Result.Point, m.Point(false)); // 11-11
            Assert.AreEqual(TableMatch.Result.Point, m.Point(false)); // 11-12
            Assert.AreEqual(-1, m.GamePoint);
            Assert.AreEqual(TableMatch.Result.GameLost, m.Point(false)); // 11-13
            Assert.AreEqual("11-13", m.History);
        }

        [Test]
        public void TwoServesEach_ThenOneEachFromTenAll()
        {
            var m = new TableMatch(false); // they serve first
            var seq = new System.Text.StringBuilder();
            for (int i = 0; i < 24; i++) { seq.Append(m.YouServe ? 'Y' : 'T'); m.Point(i % 2 == 0); } // 12-12 after 24 points
            Assert.AreEqual("TTYYTTYYTTYYTTYYTTYY" + "TYTY", seq.ToString());
        }

        [Test]
        public void TheOtherPlayerServesFirstInTheNextGame()
        {
            var m = new TableMatch(false);
            Assert.IsFalse(m.YouServe);
            Play(m, "yyyyyyyyyyy");
            Assert.AreEqual(1, m.Game);
            Assert.IsTrue(m.YouServe);
            Play(m, "ttttttttttt");
            Assert.AreEqual(2, m.Game);
            Assert.IsTrue(m.Deciding);
            Assert.IsFalse(m.YouServe);
        }

        [Test]
        public void BestOfThree_EndsAtTwoGames_AndKeepsTheLastScore()
        {
            var m = new TableMatch(true);
            Play(m, "yyyyyyyyyyy");      // 11-0
            Play(m, "ttttttttttt");      // 0-11
            Play(m, "yyyyyyyyyytttt");   // 10-4
            Assert.AreEqual(1, m.GamePoint);
            Assert.IsTrue(m.MatchPoint);
            Assert.AreEqual(TableMatch.Result.MatchWon, m.Point(true));
            Assert.IsTrue(m.Over);
            Assert.IsTrue(m.YouWon);
            Assert.AreEqual(11, m.You);
            Assert.AreEqual(4, m.Them);
            Assert.AreEqual("11-0, 0-11, 11-4", m.History);
            Assert.AreEqual(TableMatch.Result.MatchWon, m.Point(false)); // no points after the end
            Assert.AreEqual(4, m.Them);
        }
    }
}
