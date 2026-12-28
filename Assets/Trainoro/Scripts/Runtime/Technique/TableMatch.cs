namespace Trainoro
{
    /// <summary>
    /// TECH-012: the score of a real table tennis match (ITTF rules): games to 11 with 2 clear points,
    /// best of <see cref="GamesToWin"/> × 2 − 1, two serves each, every point from 10-10, the first server
    /// alternates per game. Plain C#, tested in TableMatchTests. "You" is the manager; "them" the opponent.
    /// </summary>
    public sealed class TableMatch
    {
        public enum Result { Point, GameWon, GameLost, MatchWon, MatchLost }

        public const int PointsToWin = 11;
        public int GamesToWin { get; }
        public bool FirstServerYou { get; }
        /// <summary>PLAY-001: points for a game, and whether the next point decides when both need one (no 2 clear points;
        /// then the serve changes with every point).</summary>
        public int PointsTo { get; }
        public bool NextPointDecides { get; }

        public int You { get; private set; }
        public int Them { get; private set; }
        public int GamesYou { get; private set; }
        public int GamesThem { get; private set; }
        public bool Over => GamesYou >= GamesToWin || GamesThem >= GamesToWin;
        public bool YouWon => GamesYou >= GamesToWin;
        /// <summary>0-based number of the game being played (or the last one, when over).</summary>
        public int Game => Over ? GamesYou + GamesThem - 1 : GamesYou + GamesThem;
        public bool Deciding => GamesYou == GamesToWin - 1 && GamesThem == GamesToWin - 1;
        /// <summary>The scores of the finished games, "11-7, 9-11".</summary>
        public string History => _history.ToString();

        readonly System.Text.StringBuilder _history = new System.Text.StringBuilder();

        public TableMatch(bool firstServerYou, int gamesToWin = 2, int pointsTo = PointsToWin, bool nextPointDecides = false)
        {
            PointsTo = pointsTo < 1 ? 1 : pointsTo;
            NextPointDecides = nextPointDecides;
            FirstServerYou = firstServerYou;
            GamesToWin = gamesToWin < 1 ? 1 : gamesToWin;
        }

        /// <summary>Who serves the next point: 2 serves each, then 1 each from 10-10; game 2 starts with the other player.</summary>
        public bool YouServe
        {
            get
            {
                int p = You + Them;
                if (NextPointDecides) p = _played; // a point may count double
                bool first = !NextPointDecides && p < 2 * (PointsTo - 1) ? (p / 2) % 2 == 0 : p % 2 == 0;
                bool gameFirstYou = Game % 2 == 0 ? FirstServerYou : !FirstServerYou;
                return first ? gameFirstYou : !gameFirstYou;
            }
        }

        /// <summary>One side needs one more point to win the game (you: +1, them: −1, nobody: 0).</summary>
        public int GamePoint
        {
            get
            {
                if (Over) return 0;
                if (You >= PointsTo - 1 && You > Them) return 1;
                if (Them >= PointsTo - 1 && Them > You) return -1;
                return 0;
            }
        }

        /// <summary>The game point is also match point.</summary>
        public bool MatchPoint => GamePoint > 0 ? GamesYou == GamesToWin - 1 : GamePoint < 0 && GamesThem == GamesToWin - 1;

        /// <summary>10-10 or later and level.</summary>
        public bool Deuce => You >= PointsTo - 1 && You == Them;

        int _played;

        /// <param name="worth">PLAY-001: 2 for a point that counts double.</param>
        public Result Point(bool youWon, int worth = 1)
        {
            if (Over) return YouWon ? Result.MatchWon : Result.MatchLost;
            _played++;
            if (youWon) You = NextPointDecides ? System.Math.Min(PointsTo, You + worth) : You + 1; else Them++;
            bool done = (You >= PointsTo || Them >= PointsTo) && (NextPointDecides || System.Math.Abs(You - Them) >= 2);
            if (!done) return Result.Point;
            if (_history.Length > 0) _history.Append(", ");
            _history.Append(You).Append('-').Append(Them);
            bool won = You > Them;
            if (won) GamesYou++; else GamesThem++;
            if (Over) return won ? Result.MatchWon : Result.MatchLost; // the last game's score stays on the board
            You = Them = 0;
            return won ? Result.GameWon : Result.GameLost;
        }
    }
}
