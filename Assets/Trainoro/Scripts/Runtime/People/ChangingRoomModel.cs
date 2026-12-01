using System.Collections.Generic;
using UnityEngine;

namespace Trainoro
{
    /// <summary>What an arriving player does about changing (DR-027).</summary>
    public enum ArrivalPlan { Change, Queue, NoRoom }

    /// <summary>Tuning for changing-room visits (M6 step 8). Real seconds at 1× speed.</summary>
    [System.Serializable]
    public class ChangingRoomSettings
    {
        [Tooltip("Share of players who change after coming in (DR-027: they arrive in street clothes, so everyone).")]
        [Range(0f, 1f)] public float arriveChance = 1f;
        [Tooltip("Share who change back before going home (only if a spot is free; nobody queues to leave).")]
        [Range(0f, 1f)] public float leaveChance = 0.7f;
        [Tooltip("Visitors (guests) change back less often before leaving: multiplies the leave chance.")]
        [Range(0f, 1f)] public float visitorFactor = 0.6f;
        [Tooltip("Coaches have their own room: they don't use the members' changing room.")]
        public bool coachesUse = false;
        [Tooltip("Share of visits that go to a bench (shoes) rather than a locker, when both are free.")]
        [Range(0f, 1f)] public float benchShare = 0.55f;
        public Vector2 benchSeconds = new Vector2(8f, 14f);
        public Vector2 lockerSeconds = new Vector2(5f, 9f);
    }

    /// <summary>
    /// Who uses the changing room and for how long (M6 step 8). Plain rules, no scene access, so they can be tested.
    /// Purely visual: nothing here changes the simulation.
    /// </summary>
    public static class ChangingRoomModel
    {
        /// <param name="roll">Uniform random number in [0, 1).</param>
        public static bool WantsToChange(MoodRole role, bool arriving, float roll, ChangingRoomSettings s)
        {
            if (s == null) return false;
            bool coach = role == MoodRole.ClubCoach || role == MoodRole.PerformanceCoach;
            if (coach && !s.coachesUse) return false;
            float chance = arriving ? s.arriveChance : s.leaveChance * (role == MoodRole.Visitor ? s.visitorFactor : 1f);
            return roll < chance;
        }

        /// <summary>
        /// Arriving: change now if a spot is free and nobody is queueing (first come, first served); otherwise wait in the
        /// foyer; with the foyer full too there's no room.
        /// </summary>
        public static ArrivalPlan PlanArrival(int freeChangingSpots, int freeFoyerSpots, int queueLength)
        {
            if (freeChangingSpots > 0 && queueLength == 0) return ArrivalPlan.Change;
            return freeFoyerSpots > 0 ? ArrivalPlan.Queue : ArrivalPlan.NoRoom;
        }

        /// <summary>
        /// A group of <paramref name="people"/> may come in only if each of them gets a changing spot or a foyer place;
        /// otherwise they stay outside for now (the director tries again later).
        /// </summary>
        public static bool CanAdmit(int people, int freeChangingSpots, int freeFoyerSpots) =>
            people <= freeChangingSpots + freeFoyerSpots;

        /// <summary>How long the stop lasts, before the game-speed factor.</summary>
        public static float Seconds(bool bench, float roll, ChangingRoomSettings s)
        {
            var range = bench ? s.benchSeconds : s.lockerSeconds;
            return Mathf.Lerp(range.x, range.y, Mathf.Clamp01(roll));
        }

        /// <summary>
        /// Index of the spot to use: a bench seat with probability <see cref="ChangingRoomSettings.benchShare"/> when both kinds
        /// are free, otherwise whatever is free; −1 if every spot is taken. Among spots of the chosen kind, the one picked by
        /// <paramref name="pickRoll"/> (so people spread out instead of piling onto the first locker).
        /// </summary>
        public static int PickSpot(IReadOnlyList<bool> isBench, IReadOnlyList<bool> isFree, float kindRoll, float pickRoll, ChangingRoomSettings s)
        {
            var benches = new List<int>();
            var lockers = new List<int>();
            for (int i = 0; i < isBench.Count && i < isFree.Count; i++)
            {
                if (!isFree[i]) continue;
                (isBench[i] ? benches : lockers).Add(i);
            }
            List<int> pool;
            if (benches.Count > 0 && lockers.Count > 0) pool = kindRoll < s.benchShare ? benches : lockers;
            else pool = benches.Count > 0 ? benches : lockers;
            if (pool.Count == 0) return -1;
            return pool[Mathf.Min(pool.Count - 1, Mathf.FloorToInt(Mathf.Clamp01(pickRoll) * pool.Count))];
        }
    }
}
