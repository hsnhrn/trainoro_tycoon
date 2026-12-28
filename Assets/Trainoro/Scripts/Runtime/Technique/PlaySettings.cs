using System;
using UnityEngine;

namespace Trainoro
{
    /// <summary>PLAY-001: how your own game at a table feels (swipe, timing, ball speed). Seconds are real seconds.</summary>
    [Serializable]
    public class PlaySettings
    {
        [Header("Match")]
        public int pointsToWin = 5;

        [Header("Ball speed (seconds from bat to bat)")]
        public float startFlight = 0.95f;
        public float minFlight = 0.6f, serveFlight = 1.05f, smashFlight = 0.5f;
        [Tooltip("Each hit of a rally makes the next flight this much shorter.")]
        public float fasterPerHit = 0.025f;
        [Tooltip("Flight time of a hard / a soft ball, as a share of the rally's.")]
        public float hardShare = 0.8f, softShare = 1.12f;

        [Header("Timing (seconds round the moment the ball reaches the bat)")]
        [Tooltip("The best moment: a little before the ball reaches the bat.")]
        public float bestMoment = -0.06f;
        [Tooltip("Up to this far from the best moment: perfect / good. Further off: early or late, a softer ball.")]
        public float perfectWindow = 0.09f, goodWindow = 0.2f;
        [Tooltip("A swipe this long after the ball reached the bat still gets it back. Later: missed.")]
        public float lateLimit = 0.24f;
        [Tooltip("After this many lost points in a row the windows get wider by the factor.")]
        public int helpAfterLost = 2;
        public float helpFactor = 1.35f;

        [Header("Swipe (share of the screen height)")]
        [Tooltip("The finger must move this far within the reading time to count as a swipe.")]
        public float swipeTravel = 0.06f;
        public float swipeReadSeconds = 0.1f, swipeRefineSeconds = 0.12f, tapSeconds = 0.25f;
        [Tooltip("Swipe speed (screen heights per second) of the softest and the hardest hit.")]
        public float slowSwipe = 1.5f, fastSwipe = 5f;
        [Tooltip("How far to the side (m, from the table's middle line, at the other player) a full sideways swipe goes.")]
        public float aimWidth = 0.55f;

        [Header("Chop (swipe down)")]
        [Tooltip("Flight time of a chop, as a share of the rally's, and how many hits' worth of speed it takes out of the rally.")]
        public float chopShare = 1.3f;
        public int chopCalms = 5;
        [Tooltip("Chance that they put a chop into the net: normally / when you chopped a hard ball of theirs. Each further chop in a row: times the share.")]
        public float missChop = 0.08f, missChopHard = 0.28f, chopAgainShare = 0.4f;
        [Tooltip("Chance that they hit hard after a chop.")]
        public float attackChop = 0.03f;

        [Header("Opponent (friendly)")]
        [Tooltip("Chance to miss: always, plus for the way to the ball, for a hard hit, for a perfect hit, per hit of the rally.")]
        public float missBase = 0.05f;
        public float missWay = 0.5f, missHard = 0.16f, missPerfect = 0.07f, missPerHit = 0.012f;
        [Tooltip("A soft ball: the chance to miss is multiplied by this.")]
        public float softMissShare = 0.35f;
        [Tooltip("Chance that they hit hard: normally / after a soft ball of yours.")]
        public float attack = 0.12f, attackSoft = 0.55f;
    }
}
