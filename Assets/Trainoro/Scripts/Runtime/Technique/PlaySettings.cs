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
        public float helpFactor = 1.5f;

        [Header("They raise their game when you win points in a row")]
        [Tooltip("From the second point in a row, full effect after this many. Then: times their chance to miss, times your windows, times the flight time of their balls, this much more chance that a badly timed swipe is an error, and times the chance that your power shot isn't returned.")]
        public int pushAfterWon = 2;
        public float pushMiss = 0.25f, pushWindow = 0.6f, pushPace = 0.85f, pushPunish = 0.6f, pushPower = 0.5f;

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

        [Header("Power shot (flames)")]
        public int flamesFull = 6;
        public int flamesGood = 1, flamesPerfect = 2, flamesTarget = 3, flamesLongRally = 2;
        [Tooltip("Chance that a power shot isn't returned, against anybody.")]
        public float missPower = 0.85f;

        [Header("Long rally (hits, the serve included)")]
        public int rallyShown = 4;
        public int rallyClap = 6, rallyCheer = 10, rallyLong = 8;

        [Header("Bonus targets")]
        [Tooltip("Chance with each ball of theirs that a star appears on their half, for this many hits of yours.")]
        public float targetChance = 0.22f;
        public int targetHits = 2;
        [Tooltip("How far to the side (share of a full sideways swipe) you must aim to hit it.")]
        public float targetAim = 0.35f;
        [Tooltip("Share of the stars that are the golden x2 (once a match).")]
        public float doubleShare = 0.25f;

        [Header("Your form (CAM-006: what you used in the club today)")]
        [Tooltip("Your ball is this much faster and harder to return / you get this much more time / flames you start a match with.")]
        public float formPower = 0.05f;
        public float formTime = 0.05f;
        public int formFlames = 1;

        [Header("Kinds of opponent (OpponentKind order)")]
        public OpponentStyle[] styles =
        {
            new OpponentStyle(),
            new OpponentStyle { miss = 0.6f, attack = 0.2f, pace = 1.03f, punish = 0.1f, power = 0.7f },
            new OpponentStyle { miss = 0.7f, attack = 4.5f, pace = 0.95f, punishHard = 0.45f, window = 0.95f },
            new OpponentStyle { miss = 0.6f, attack = 1.5f, pace = 0.97f, paceRange = 0.2f, feint = 0.55f, punishHard = 0.5f, punish = 0.33f, window = 0.9f },
            new OpponentStyle { miss = 0.13f, attack = 3f, pace = 0.92f, paceRange = 0.1f, feint = 0.25f, punishHard = 0.55f, punish = 0.45f, window = 0.85f, power = 0.5f },
        };

        [Header("Training with a squad player (balls or tries; results for 1, 2, 3 stars)")]
        public DrillRules drillRally = new DrillRules(3, 10, 20, 30);
        public DrillRules drillTargets = new DrillRules(15, 5, 8, 12), drillHard = new DrillRules(15, 9, 12, 14);
        [Tooltip("Times the flight time of their balls: a player with skill 0 / 100.")]
        public float drillPaceWeak = 1.1f, drillPaceStrong = 0.85f;
        [Tooltip("Chance that a badly timed swipe is an error in a drill.")]
        public float drillPunish = 0.5f;

        [Tooltip("Ball machine (PLAY-003): long rally, your own hits in a row; and how fast it feeds, as a squad player of this skill.")]
        public DrillRules machineRally = new DrillRules(3, 4, 8, 12);
        public float machineSkill = 45f;

        [Header("Training one attribute (TRAIN-001; balls or tries; results for 1, 2, 3 stars)")]
        public DrillRules drillSide = new DrillRules(3, 2, 6, 11);
        public DrillRules drillServe = new DrillRules(12, 4, 7, 10), drillFootwork = new DrillRules(16, 6, 10, 13), drillReflexes = new DrillRules(16, 8, 12, 14);
        [Tooltip("How near the swipe must be to the star of a serve (share of a full sideways swipe): the first serve / the last.")]
        public float serveZone = 0.24f, serveZoneLast = 0.14f;
        [Tooltip("Times the flight time of their balls: placing left and right in turn / quick balls to random places, up to this share slower or faster; and how often one changes its side.")]
        public float footworkPace = 0.9f, reflexPace = 0.72f, reflexPaceRange = 0.2f, reflexFeint = 0.15f;

        public DrillRules Drill(DrillKind k)
        {
            switch (k)
            {
                case DrillKind.Targets: return drillTargets;
                case DrillKind.HardBalls: return drillHard;
                case DrillKind.ForehandRally: case DrillKind.BackhandRally: return drillSide;
                case DrillKind.ServeAccuracy: return drillServe;
                case DrillKind.Footwork: return drillFootwork;
                case DrillKind.Reflexes: return drillReflexes;
                default: return drillRally;
            }
        }

        public OpponentStyle Style(OpponentKind k) => styles != null && (int)k < styles.Length ? styles[(int)k] : new OpponentStyle();
    }

    /// <summary>How a kind of opponent differs from the friendly one.</summary>
    [Serializable]
    public class OpponentStyle
    {
        [Tooltip("Times the chance to miss / to hit hard, and times the flight time of their balls.")]
        public float miss = 1f, attack = 1f, pace = 1f;
        [Tooltip("Their balls are up to this share slower or faster, at random.")]
        public float paceRange;
        [Tooltip("Chance that a ball changes its side at the bounce.")]
        public float feint;
        [Tooltip("Chance that your badly timed swipe (too early, too late) makes an error: at a hard ball of theirs / at any other.")]
        public float punishHard, punish;
        [Tooltip("Times your time windows, and times the chance that your power shot isn't returned.")]
        public float window = 1f, power = 1f;
    }
}
