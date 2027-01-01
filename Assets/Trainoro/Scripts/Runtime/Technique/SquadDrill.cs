using System;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    /// <summary>PLAY-002: what you train with a squad player.</summary>
    public enum DrillKind { None = 0, Rally = 1, Targets = 2, HardBalls = 3, ForehandRally = 4, BackhandRally = 5, ServeAccuracy = 6, Footwork = 7, Reflexes = 8 }

    /// <summary>TRAIN-001: which drill trains which attribute.</summary>
    public static class AttributeDrills
    {
        public static DrillKind For(PlayerAttribute a)
        {
            switch (a)
            {
                case PlayerAttribute.Forehand: case PlayerAttribute.Topspin: return DrillKind.ForehandRally;
                case PlayerAttribute.Backhand: return DrillKind.BackhandRally;
                case PlayerAttribute.Serve: return DrillKind.ServeAccuracy;
                case PlayerAttribute.Footwork: case PlayerAttribute.Speed: return DrillKind.Footwork;
                case PlayerAttribute.Reflexes: case PlayerAttribute.Return: return DrillKind.Reflexes;
                case PlayerAttribute.Blocking: return DrillKind.HardBalls;
                case PlayerAttribute.Tactics: return DrillKind.Targets;
                default: return DrillKind.Rally;
            }
        }
    }

    /// <summary>One drill's task: how many balls (or tries), and the results that give 1, 2 and 3 stars.</summary>
    [Serializable]
    public class DrillRules
    {
        public int balls;
        public int star1, star2, star3;
        public DrillRules(int balls, int star1, int star2, int star3) { this.balls = balls; this.star1 = star1; this.star2 = star2; this.star3 = star3; }
        public int StarsFor(int score) => score >= star3 ? 3 : score >= star2 ? 2 : score >= star1 ? 1 : 0;
    }

    /// <summary>
    /// PLAY-002: a short training session with a squad player: counts what a drill asks for and says when it is over.
    /// <see cref="SwipeRally"/> plays the balls (the player never misses; the better they are, the faster they play). Plain C#.
    /// </summary>
    public sealed class SquadDrill
    {
        public DrillKind Kind { get; }
        public DrillRules Rules { get; }
        /// <summary>Best rally (all hits, or those onto the star), stars hit, balls brought back, or balls hit in time.</summary>
        public int Score { get; private set; }
        /// <summary>Tries (rally) or balls played so far.</summary>
        public int Used { get; private set; }
        /// <summary>A forehand or backhand rally: balls onto the star in the rally being played.</summary>
        public int Run { get; private set; }
        /// <summary>Counted in tries that end, not in balls.</summary>
        public bool InTries => Kind == DrillKind.Rally || OneSide;
        bool OneSide => Kind == DrillKind.ForehandRally || Kind == DrillKind.BackhandRally;
        public int Left => Mathf.Max(0, Rules.balls - Used);
        public bool Over => Left == 0 || Score >= Rules.star3;
        public int Stars => Rules.StarsFor(Score);

        public SquadDrill(DrillKind kind, PlaySettings s) : this(kind, s.Drill(kind)) { }
        SquadDrill(DrillKind kind, DrillRules rules) { Kind = kind; Rules = rules; }

        /// <summary>PLAY-003: the same drill alone with the ball machine (a long rally counts only your own hits).</summary>
        public static SquadDrill WithMachine(DrillKind kind, PlaySettings s) => new SquadDrill(kind, kind == DrillKind.Rally ? s.machineRally : s.Drill(kind));

        /// <summary>The rally for this drill against a player with <paramref name="skill"/> 0–100.</summary>
        public SwipeRally NewRally(PlaySettings s, uint seed, float skill) =>
            new SwipeRally(s, seed, new OpponentStyle
            {
                miss = 0f, attack = 0f, punish = s.drillPunish, punishHard = s.drillPunish,
                pace = Mathf.Lerp(s.drillPaceWeak, s.drillPaceStrong, skill / 100f) * (Kind == DrillKind.Footwork ? s.footworkPace : Kind == DrillKind.Reflexes ? s.reflexPace : 1f),
                paceRange = Kind == DrillKind.Reflexes ? s.reflexPaceRange : 0f, feint = Kind == DrillKind.Reflexes ? s.reflexFeint : 0f,
            }, Kind);

        /// <summary>You hit the ball: it went over (or not), and onto the star. <paramref name="length"/>: hits of this rally. <paramref name="timed"/>: neither too early nor too late.</summary>
        public void Struck(bool over, bool onTarget, int length, bool timed = true)
        {
            if (Over) return;
            if (Kind == DrillKind.Rally) { if (over) Score = Mathf.Max(Score, length); return; }
            if (OneSide) { if (over && onTarget) Score = Mathf.Max(Score, ++Run); return; } // a ball beside it doesn't count, the rally goes on
            Used++;
            if (over && (Kind == DrillKind.HardBalls || (Kind == DrillKind.Reflexes ? timed : onTarget))) Score++; // reflexes: swiping blindly brings balls back too
        }

        /// <summary>The rally ended. <paramref name="missed"/>: the ball went past you (a ball you hit is counted already).</summary>
        public void RallyEnded(bool missed)
        {
            if (Over) return;
            if (InTries || missed) Used++;
            Run = 0;
        }
    }
}
