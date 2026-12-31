using System;

namespace Trainoro.Simulation
{
    /// <summary>
    /// MATCH-006 (DR-131): which points of a coached match are shown in the arena; the others pass on the scoreboard. Always
    /// shown: the point that ends a game, the deciding point, the first two of a game and the two after a new tactic or a
    /// time-out. Close scores late in a game and long runs add a few.
    /// </summary>
    public sealed class MatchHighlights
    {
        public const int First = 2, AfterChange = 2, CloseFrom = 8, MostClose = 2, LongestRun = 6;

        int _due, _close, _skipped;

        /// <summary>A new tactic or a time-out: the next points are shown.</summary>
        public void Changed() => _due = AfterChange;

        /// <summary>Is the point played at <paramref name="us"/> : <paramref name="them"/> shown? Asked once per point, in order.</summary>
        public bool Shows(int us, int them, bool endsGame, bool deciding)
        {
            bool close = Math.Max(us, them) >= CloseFrom && Math.Abs(us - them) <= 1 && _close < MostClose;
            bool show = endsGame || deciding || us + them < First || _due > 0 || close || _skipped >= LongestRun;
            if (show)
            {
                _skipped = 0;
                if (_due > 0) _due--;
                if (close) _close++;
            }
            else _skipped++;
            if (endsGame) _close = _skipped = _due = 0;
            return show;
        }
    }
}
