using System;
using UnityEngine;

namespace Trainoro.Simulation
{
    /// <summary>
    /// Admissions and crowding (HAP-006, Feature_Admissions.md). Optimal members = today's capacity; the player may
    /// admit up to <see cref="maxLimitFactor"/> × that. Members above optimal wait for court time: that costs happiness
    /// (less with waiting places), lowers the fee they consider fair (they get less court time for it) and, past a free
    /// share, the club's reputation (see ClubSettings).
    /// </summary>
    [Serializable]
    public class CrowdingSettings
    {
        [Tooltip("Highest admission limit as a multiple of the optimal number of members.")]
        public float maxLimitFactor = 2.5f;
        [Tooltip("Happiness target points per court-time point below 100 (members only).")]
        public float courtTimeWeight = 0.20f;
        [Tooltip("Court-time points lost per 100 % overflow when every waiting member has a seat.")]
        public float coveredPenalty = 40f;
        [Tooltip("Court-time points lost per 100 % overflow when nobody waiting has a seat.")]
        public float uncoveredPenalty = 100f;
        [Tooltip("Fair fee × (optimal ÷ members)^this when overcrowded: members pay for court time. 0 = off, 1 = strictly per court time.")]
        public float courtTimeValueExponent = 0.75f;
    }
}
