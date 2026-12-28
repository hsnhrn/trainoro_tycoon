using System;
using UnityEngine;

namespace Trainoro
{
    /// <summary>TECH-002…006: tunables of the training variety, faults, coaching and questions (DR-065).</summary>
    [Serializable]
    public class TechniqueSettings
    {
        [Header("Your own game (PLAY-001)")]
        public PlaySettings play = new PlaySettings();

        [Header("Session (TECH-002)")]
        [Tooltip("Share of a visit: warm-up, main drill(s), serve & receive, practice game.")]
        public float warmupShare = 0.15f, drillShare = 0.45f, serveReceiveShare = 0.20f;
        [Tooltip("Drill weight when it trains a focus of one of the player's faults.")]
        public float needWeight = 3f;
        [Tooltip("Neglect weight cap: a drill not done recently weighs up to this much more.")]
        public float neglectCap = 4f;
        [Tooltip("Recently done drills remembered per player / hall.")]
        public int recentDrills = 6;
        [Tooltip("Share of long serves when the server has one.")]
        [Range(0f, 1f)] public float longServeShare = 0.3f;
        [Tooltip("Chance to pick a good receive: beginner, intermediate, advanced.")]
        public float goodReceiveBeginner = 0.7f, goodReceiveIntermediate = 0.85f, goodReceiveAdvanced = 0.95f;

        [Header("Errors (TECH-002)")]
        public float errorPush = 0.04f, errorDrive = 0.06f, errorBlock = 0.06f, errorLoop = 0.10f, errorFlick = 0.14f, errorSmash = 0.18f, errorServe = 0.03f;
        [Tooltip("Error multiplier: beginner, intermediate, advanced.")]
        public float errorBeginner = 1.6f, errorIntermediate = 1f, errorAdvanced = 0.6f;
        [Tooltip("Extra error per unit of fault strength on a stroke the fault spoils.")]
        public float faultErrorFactor = 1.5f;
        [Tooltip("Chance per unit of strength that a low toss / hidden ball is called a fault serve.")]
        public float serveFaultChance = 0.25f;

        [Header("Faults (TECH-003)")]
        [Tooltip("Squad training gain lost per unit of total fault strength.")]
        public float gainLossPerFault = 0.12f;
        public float gainFloor = 0.7f;
        [Tooltip("A performance coach wears down their player's strongest fault by this much a day per star (the day simulation; seen coaching adds to it).")]
        public float coachFaultWorkPerStar = 0.01f;
        [Tooltip("Chance a member or visitor brings a fault to their visit.")]
        [Range(0f, 1f)] public float memberFaultChance = 0.4f;
        [Tooltip("Days for a squad player to pick up a new habit, on average.")]
        public float newHabitDays = 60f;

        [Header("Coaching (TECH-003)")]
        [Tooltip("Evidence before a coach names a fault (+1 per affected stroke seen, +2 per error it caused).")]
        public int diagnoseEvidence = 4;
        public float explainSeconds = 3f;
        public int demoBalls = 4, practiseStrokes = 8;
        [Tooltip("Success chance = base + perStar × coach stars + perLevel × player level (0–2).")]
        public float fixBase = 0.4f, fixPerStar = 0.1f, fixPerLevel = 0.1f;
        public float fixedReduce = 0.5f, partialReduce = 0.2f;

        [Header("Questions and table check (TECH-005)")]
        [Tooltip("Game days between player questions in a hall (at most one open).")]
        public float questionDays = 3f;
        public float rightAnswerHappiness = 1f, wrongAnswerHappiness = -0.5f;
        [Tooltip("TECH-012: a finished match against you lifts the hall's happiness (manager boost) by this much, won or lost.")]
        public float matchHappiness = 1f;
        [Header("Members ask you for a game (TECH-014, walk mode)")]
        [Tooltip("Seconds in walk mode before the first member asks, then between asks.")]
        public float challengeFirstSeconds = 40f, challengeEverySeconds = 150f;
        [Tooltip("Seconds they wait for your answer before giving up.")]
        public float challengeWaitSeconds = 90f;
        [Tooltip("Manager boost when you say yes / when you leave them waiting / extra when they beat you.")]
        public float challengeAcceptHappiness = 0.5f, challengeIgnoredHappiness = -0.3f, challengeBeatYouHappiness = 0.5f;
        [Tooltip("A wrong correction makes the fault this much stronger.")]
        public float wrongCorrection = 0.1f;
    }
}
