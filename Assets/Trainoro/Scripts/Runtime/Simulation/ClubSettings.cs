using System;
using UnityEngine;

namespace Trainoro.Simulation
{
    public enum CoachRole { Club = 0, Performance = 1 }

    /// <summary>Wages, limits and effect of one coach role.</summary>
    [Serializable]
    public class CoachRoleSettings
    {
        public string title = "Club coach";
        [TextArea] public string description;
        public int minHallLevel = 1;
        public int baseWage = 18;
        public int wagePerStar = 10;
        [Tooltip("Members (club coach) or squad players (performance coach) one coach looks after.")]
        public int capacity = 25;

        public int WageFor(int stars) => baseWage + wagePerStar * stars;
    }

    /// <summary>
    /// Tunable rules for staff, squad players and reputation (M4). Lives on <c>ClubDefinition</c>; tests use the
    /// defaults. Reputation and all its effects are neutral at 0, so a new club behaves exactly as in M3.
    /// </summary>
    [Serializable]
    public class ClubSettings
    {
        [Header("Coaches")]
        public CoachRoleSettings clubCoach = new CoachRoleSettings
        {
            title = "Club coach",
            description = "Runs group sessions for members. Happier members.",
            minHallLevel = 1, baseWage = 18, wagePerStar = 10, capacity = 25,
        };
        public CoachRoleSettings performanceCoach = new CoachRoleSettings
        {
            title = "Performance coach",
            description = "Trains up to 4 squad players. Faster skill growth.",
            minHallLevel = 2, baseWage = 25, wagePerStar = 15, capacity = 4,
        };
        [Tooltip("Coach slots = base + hall level.")]
        public int coachSlotsBase = 1;
        [Tooltip("Signing fee in days of wage.")]
        public int coachSigningDays = 5;
        [Tooltip("Severance when a coach is let go, in days of wage.")]
        public int coachSeveranceDays = 3;
        [Tooltip("Coach market wage bonus at reputation 100 (1 = double). Famous clubs pay more (ECO-001).")]
        public float coachWageBonusAt100 = 1f;
        [Tooltip("Days between contract renegotiations for coaches and players (wage moves to the market rate).")]
        public int contractDays = 90;
        [Tooltip("Member happiness points added by fully covering all members with 5-star club coaches.")]
        public float maxCoachingBonus = 15f;

        [Header("Squad players")]
        public int maxPlayers = 8;
        public float playerBaseWage = 2f;
        public float playerWagePerSkill = 0.12f;
        [Tooltip("Quadratic part of the player wage: good players get expensive (skill 80 ≈ $50/day).")]
        public float playerWagePerSkillSquared = 0.006f;
        [Tooltip("Signing fee in days of wage.")]
        public int playerSigningDays = 10;
        [Tooltip("REGION-001: a scouted player's signing fee also has this share of their market value above scoutFreeValue.")]
        public float scoutValueShare = 0.5f;
        public int scoutFreeValue = 1000;
        [Tooltip("REGION-001: the transfer market.")]
        public TransferSettings transfers = new TransferSettings();
        [Tooltip("Skill points per day at hall quality 1, coach factor 1, young enough and far from potential.")]
        public float baseSkillGain = 0.08f; // ECO-002: was 0.3 at a 15 s day
        [Tooltip("Training factor without a performance coach.")]
        public float selfTrainingFactor = 0.4f;
        public float coachFactorBase = 0.6f;
        public float coachFactorPerStar = 0.2f;
        [Tooltip("Gain slows when skill is within this many points of potential.")]
        public float potentialSlowdown = 25f;

        [Header("Reputation target (0–100)")]
        public float pointsPerHallLevel = 6f;
        public float maxSizePoints = 15f;
        [Tooltip("Members for the full size points (also scales the mood points).")]
        public int membersForFullSize = 40;
        [Tooltip("Points at 100 member happiness (negative at 0); 0 at 50.")]
        public float maxMoodPoints = 15f;
        [Tooltip("Reputation points per skill point of the best squad players' average.")]
        public float pointsPerSquadSkill = 0.35f;
        [Tooltip("How many of the best players count for the squad average (missing players count as 0).")]
        public int squadPlayersCounted = 4;
        public float pointsPerCoachStar = 1.5f;
        public float maxCoachPoints = 15f;
        [Range(0.01f, 1f), Tooltip("Share of the gap to the target closed per day.")]
        public float reputationDrift = 0.01f; // ECO-002: was 0.05
        [Tooltip("Overflow share (members above optimal ÷ optimal) the reputation shrugs off (HAP-006).")]
        public float reputationFreeOverflow = 0.30f;
        [Tooltip("Reputation-target points lost per percent of overflow above the free share (20 for 10 = −35).")]
        public float reputationPerOverflowPct = 0.5f;

        [Header("Reputation effects at 100 (linear, none at 0)")]
        public float joinBonusAt100 = 0.8f;
        public float visitorBonusAt100 = 0.6f;
        [Tooltip("Fair member fee / visit price bonus.")]
        public float priceBonusAt100 = 0.5f;

        [Header("Candidates")]
        public int candidateRefreshDays = 7;
        public int clubCoachCandidates = 2;
        public int performanceCoachCandidates = 2;
        public int playerCandidates = 3;
        [Tooltip("Best coach stars available = 1 + reputation / this.")]
        public float reputationPerCoachStar = 20f;

        [Header("Hall staff (SYS-002)")]
        public StaffSettings staff = new StaffSettings();

        [Header("Sponsors (SPON-001)")]
        public SponsorSettings sponsors = new SponsorSettings();

        [Header("Low money and bankruptcy (ECO-004)")]
        public BankSettings bank = new BankSettings();

        [Header("Localities and halls (LOC-001)")]
        public RegionSettings region = new RegionSettings();


        [Header("League, rival clubs, tournaments (SYS-004)")]
        public LeagueSettings league = new LeagueSettings();

        [Header("Training with the manager (PLAY-002)")]
        public ManagerTrainingSettings managerTraining = new ManagerTrainingSettings();

        [Header("Training variety, faults and coaching (TECH-002…006)")]
        public TechniqueSettings technique = new TechniqueSettings();

        [Header("Squad player ageing, retirement and morale (PLAYER-002)")]
        public PlayerCareerSettings career = new PlayerCareerSettings();
    }

    /// <summary>ECO-004 / DR-089: when the player is warned about money, and when the bank steps in.</summary>
    [Serializable]
    public class BankSettings
    {
        [Tooltip("Warn when the club loses money and what it has lasts fewer days than this.")]
        public int lowMoneyDays = 14;
        [Tooltip("No low-money warning before this day (a new club spends its first money on tables).")]
        public int lowMoneyFromDay = 10;
        [Tooltip("Days in debt before the bank sells clubs. Days on which the debt shrinks don't count.")]
        public int debtDays = 30;
    }

    /// <summary>PLAY-002: what a session with the manager is worth.</summary>
    [Serializable]
    public class ManagerTrainingSettings
    {
        [Tooltip("Each star of a session is worth this many normal training days.")]
        public float daysPerStar = 0.65f;
        public float moralePerStar = 1f;
        [Tooltip("What a session costs in freshness, and the least a player needs for one.")]
        public float freshness = 2f, minFreshness = 20f;
    }

    /// <summary>PLAYER-002 / DR-073: squad players age, decline, retire, and have a morale that changes how they train and play.</summary>
    [Serializable]
    public class PlayerCareerSettings
    {
        [Tooltip("Game days per year of age (each player has their own birthday).")]
        public int daysPerYear = 365;

        [Header("Decline and retirement")]
        [Tooltip("From the year after this age, skill and potential fall by declinePerYear × years past it, each year.")]
        public int declineFromAge = 30;
        public float declinePerYear = 1.5f;
        [Tooltip("From this age a birthday may bring a retirement notice; certain at retireAlwaysAge.")]
        public int retireFromAge = 33;
        public int retireAlwaysAge = 38;
        [Range(0f, 1f)] public float retireChanceAtFrom = 0.15f;
        public int retireNoticeDays = 30;
        [Tooltip("A retiring player this good gives the club reputation: (skill − farewellSkill) × farewellPerSkill, up to farewellMax.")]
        public float farewellSkill = 40f;
        public float farewellPerSkill = 0.1f;
        public float farewellMax = 5f;

        [Header("Morale (0–100): drifts each day toward a target")]
        public float start = 60f;
        [Range(0f, 1f)] public float drift = 0.05f;
        public float baseTarget = 50f;
        [Tooltip("Target points for training with a performance coach / alone.")]
        public float coached = 10f;
        public float alone = -5f;
        [Tooltip("Target points after playing in a league match in the last playedDays days.")]
        public float played = 6f;
        public int playedDays = 14;
        [Tooltip("Target points lost per league match benched in a row, up to benchedMax.")]
        public float benchedPerMatch = 4f;
        public float benchedMax = 25f;
        [Tooltip("Morale change for the lineup after a league win / loss.")]
        public float winBump = 3f;
        public float lossBump = 2f;
        [Tooltip("A talk with the manager: morale gained, and days before the same player can be talked to again.")]
        public float talkBoost = 10f;
        public int talkCooldownDays = 14;
        [Tooltip("MATCH-010: morale from the right words in a time-out (half with other words).")]
        public float timeoutTalk = 2f;

        [Header("Morale effects")]
        public float low = 40f;
        public float lowFactor = 0.85f;
        public float high = 65f;
        public float highFactor = 1.1f;
        public float lowWageRaise = 0.2f;
        [Tooltip("League / tournament strength × (1 + (morale − start) × this): ±10 % at 30 points from the start.")]
        public float matchFormPerPoint = 0.0033f;
        [Tooltip("Below this the player warns, then leaves after quitDays unless morale gets above recoverAbove.")]
        public float quit = 25f;
        public int quitDays = 14;
        public float recoverAbove = 32f;
    }
}
