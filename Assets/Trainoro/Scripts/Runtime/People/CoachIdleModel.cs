namespace Trainoro
{
    /// <summary>What a club coach does when no table has players to coach (KI-051).</summary>
    public enum CoachIdle { Talk, Rest, StandAside }

    /// <summary>
    /// Pure rule for idle club coaches: talk to someone waiting on a bench, sit down on a free seat (leaving enough for
    /// waiting pairs), or stand aside near the door. Never stand at an empty table.
    /// </summary>
    public static class CoachIdleModel
    {
        /// <summary>Seats always left free for waiting pairs (a pair needs two).</summary>
        public const int SeatsKeptFree = 2;

        /// <summary>Share of idle spells spent talking when there's someone to talk to and a seat to rest on.</summary>
        public const float TalkShare = 0.6f;

        /// <param name="waitingSeated">People sitting on hall benches, waiting for a table.</param>
        /// <param name="freeSeats">Free hall bench seats.</param>
        /// <param name="roll">Uniform random number in [0, 1).</param>
        public static CoachIdle Choose(int waitingSeated, int freeSeats, float roll)
        {
            bool canTalk = waitingSeated > 0;
            bool canRest = freeSeats > SeatsKeptFree;
            if (canTalk && (!canRest || roll < TalkShare)) return CoachIdle.Talk;
            return canRest ? CoachIdle.Rest : CoachIdle.StandAside;
        }

        /// <summary>A pair's table is worth coaching only once both players are there (not while they change).</summary>
        public static bool TableNeedsCoaching(bool hasPair, bool squad, bool leaving, bool arrivedA, bool arrivedB) =>
            hasPair && !squad && !leaving && arrivedA && arrivedB;
    }
}
