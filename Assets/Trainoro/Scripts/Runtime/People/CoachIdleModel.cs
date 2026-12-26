namespace Trainoro
{
    /// <summary>What a club coach does when no table needs a coach (KI-051, STAFF-007).</summary>
    public enum CoachIdle { Help, Talk, Rest, Round }

    /// <summary>
    /// Pure rule for idle club coaches: help at a table that already has a coach, talk to someone waiting on a bench, now
    /// and then sit down (leaving enough seats for waiting pairs), or go round the hall. Never just stand (STAFF-007).
    /// </summary>
    public static class CoachIdleModel
    {
        /// <summary>Seats always left free for waiting pairs (a pair needs two).</summary>
        public const int SeatsKeptFree = 2;

        /// <summary>Upper ends of the roll for helping and talking; a rest from <see cref="RestFrom"/> up; else a round.</summary>
        public const float HelpBelow = 0.6f, TalkBelow = 0.8f, RestFrom = 0.92f;

        /// <param name="waitingSeated">People sitting on hall benches, waiting for a table.</param>
        /// <param name="freeSeats">Free hall bench seats.</param>
        /// <param name="canHelp">People are playing at a table with room for a second coach.</param>
        /// <param name="roll">Uniform random number in [0, 1).</param>
        public static CoachIdle Choose(int waitingSeated, int freeSeats, bool canHelp, float roll)
        {
            if (canHelp && roll < HelpBelow) return CoachIdle.Help;
            if (waitingSeated > 0 && roll < TalkBelow) return CoachIdle.Talk;
            return roll >= RestFrom && freeSeats > SeatsKeptFree ? CoachIdle.Rest : CoachIdle.Round;
        }

        /// <summary>A pair's table is worth coaching only once both players are there (not while they change).</summary>
        public static bool TableNeedsCoaching(bool hasPair, bool squad, bool leaving, bool arrivedA, bool arrivedB) =>
            hasPair && !squad && !leaving && arrivedA && arrivedB;
    }
}
