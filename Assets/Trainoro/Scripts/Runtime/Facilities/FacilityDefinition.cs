using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace Trainoro
{
    [Serializable]
    public class FacilityLevel
    {
        public string title = "Level";
        [TextArea] public string description;
        [Tooltip("Cost to upgrade INTO this level. Ignored for level 1.")]
        public int upgradeCost;
        [Tooltip("In-game days of construction to reach this level.")]
        public int constructionDays;
        [Tooltip("ECO-007: payments on the way to this level (none: paid at once). The last one costs what is left of the upgrade cost and starts the work.")]
        public Trainoro.Simulation.ClubStage[] stages = new Trainoro.Simulation.ClubStage[0];
        public int membersPerTable = 8;
        [Tooltip("Fair daily membership fee for a quality-1.0 table (the player sets the real fee).")]
        public int feePerMemberPerDay = 10;
        [Tooltip("Fair price per drop-in visit for a quality-1.0 table.")]
        public int visitPricePerVisit = 15;
        [Range(0f, 1f), Tooltip("Share of free table capacity filled by visitors per day at normal happiness and a fair price.")]
        public float visitorDemand = 0.6f;
        public int upkeepPerDay = 20;
        [Tooltip("Multiplier for player skill gain (used by future training systems).")]
        public float trainingQuality = 1f;
        public float lightingMultiplier = 1f;
        [Tooltip("Short list of what this level adds, shown in the upgrade panel.")]
        public string unlocks;
    }

    [CreateAssetMenu(menuName = "Trainoro/Facility Definition", fileName = "FacilityDefinition")]
    public class FacilityDefinition : ScriptableObject
    {
        public string facilityName = "Training Hall";
        [Range(0.05f, 1f), Tooltip("Share of free capacity that joins per day.")]
        public float memberJoinRate = 0.25f;
        public List<FacilityLevel> levels = new List<FacilityLevel>();
        [Tooltip("How space, separators, comfort and prices turn into member / visitor happiness.")]
        public Trainoro.Simulation.HappinessSettings happiness = new Trainoro.Simulation.HappinessSettings();
        [Tooltip("Equipment wear (ECO-001) and maintenance staff (MAINT-001).")]
        public Trainoro.Simulation.MaintenanceSettings maintenance = new Trainoro.Simulation.MaintenanceSettings();
        [Tooltip("Admission limit and crowding (HAP-006).")]
        public Trainoro.Simulation.CrowdingSettings crowding = new Trainoro.Simulation.CrowdingSettings();
        [Tooltip("Rooms on the hall's building plot: types, prices, effects (ROOM-001).")]
        public Trainoro.Simulation.RoomSettings rooms = new Trainoro.Simulation.RoomSettings();

        public int MaxLevel => levels.Count;

        void Reset() => ApplyDefaults();

        /// <summary>Default 5-level progression for the table tennis training hall.</summary>
        public void ApplyDefaults()
        {
            facilityName = "Training Hall";
            memberJoinRate = 0.25f;
            happiness = new Trainoro.Simulation.HappinessSettings();
            maintenance = new Trainoro.Simulation.MaintenanceSettings();
            crowding = new Trainoro.Simulation.CrowdingSettings();
            rooms = new Trainoro.Simulation.RoomSettings();
            levels = new List<FacilityLevel>
            {
                new FacilityLevel
                {
                    title = "Community Hall", description = "A rented hall. Every club starts somewhere.",
                    upgradeCost = 0, constructionDays = 0, membersPerTable = 10,
                    feePerMemberPerDay = 10, visitPricePerVisit = 15, visitorDemand = 0.6f, upkeepPerDay = 25, trainingQuality = 1.0f, lightingMultiplier = 0.85f,
                    unlocks = "Tables, separators, mini tables"
                },
                new FacilityLevel
                {
                    title = "Club Hall", description = "A proper club room with spectator benches.",
                    upgradeCost = 2000, constructionDays = 2, membersPerTable = 10,
                    feePerMemberPerDay = 10, visitPricePerVisit = 15, visitorDemand = 0.65f, upkeepPerDay = 60, trainingQuality = 1.1f, lightingMultiplier = 0.9f,
                    unlocks = "Training tables, spectator benches, more visitors"
                },
                new FacilityLevel
                {
                    title = "Training Center", description = "Proper training equipment and more members per table.",
                    upgradeCost = 8000, constructionDays = 4, stages = Trainoro.Simulation.ClubStage.TrainingCenter(), membersPerTable = 12,
                    feePerMemberPerDay = 12, visitPricePerVisit = 18, visitorDemand = 0.7f, upkeepPerDay = 150, trainingQuality = 1.25f, lightingMultiplier = 1f,
                    unlocks = "+2 members per table, competition tables, ball baskets"
                },
                new FacilityLevel
                {
                    title = "Performance Center", description = "Squad training with bigger groups per table.",
                    upgradeCost = 30000, constructionDays = 8, stages = Trainoro.Simulation.ClubStage.PerformanceCenter(), membersPerTable = 14,
                    feePerMemberPerDay = 14, visitPricePerVisit = 20, visitorDemand = 0.75f, upkeepPerDay = 400, trainingQuality = 1.5f, lightingMultiplier = 1.1f,
                    unlocks = "+2 members per table, higher fair fees"
                },
                new FacilityLevel
                {
                    title = "Elite Academy", description = "Competition lighting and club branding. Attracts serious players.",
                    upgradeCost = 100000, constructionDays = 12, stages = Trainoro.Simulation.ClubStage.EliteAcademy(), membersPerTable = 16,
                    feePerMemberPerDay = 18, visitPricePerVisit = 25, visitorDemand = 0.8f, upkeepPerDay = 1000, trainingQuality = 1.8f, lightingMultiplier = 1.3f,
                    unlocks = "Competition lighting, club banner, higher fees"
                },
            };
        }
    }
}
