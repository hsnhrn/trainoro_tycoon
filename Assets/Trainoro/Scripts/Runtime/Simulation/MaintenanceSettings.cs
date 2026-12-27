using System;
using UnityEngine;

namespace Trainoro.Simulation
{
    /// <summary>
    /// Equipment wear (ECO-001) and its repair by hired maintenance staff (MAINT-001). Tables wear with use; each
    /// worker repairs a fixed number of condition points a day for a wage. The manager can also repair in walk mode.
    /// </summary>
    [Serializable]
    public class MaintenanceSettings
    {
        /// <summary>MAINT-002: items with moving parts or electronics: they wear faster and break (stop working) when worn out.</summary>
        public static bool IsMachine(RoomRole role) =>
            role == RoomRole.VendingMachine || role == RoomRole.TvScreen || role == RoomRole.Computer || role == RoomRole.InfoScreen
            || role == RoomRole.WaterCooler || role == RoomRole.Scoreboard || role == RoomRole.GymMachine || role == RoomRole.Shower
            || role == RoomRole.CafeCounter
            || role == RoomRole.SpeedDisplay || role == RoomRole.SmoothieBar || role == RoomRole.IceBath || role == RoomRole.ReactionWall || role == RoomRole.MassageChair; // SHOP-001

        /// <summary>MAINT-002: decoration that doesn't wear.</summary>
        public static bool NeverWears(RoomRole role) => role == RoomRole.Plant || role == RoomRole.DoorMat;

        [Tooltip("Condition points a table loses per day in a full hall (members + visitors = capacity).")]
        public float tableWearAtFullUse = 1f;
        [Tooltip("Share of the full-use wear an idle table still has (ageing).")]
        [Range(0f, 1f)] public float idleWearShare = 0.25f;
        [Tooltip("Condition points other equipment and room furniture (separators, benches, lockers…) loses per day.")]
        public float otherWearPerDay = 0.1f;
        [Tooltip("MAINT-002: condition points a machine (vending machine, screen, computer, shower, café counter…) loses per day.")]
        public float machineWearPerDay = 0.4f;

        [Header("Breakdowns (MAINT-003)")]
        [Tooltip("Chance per hall per day that something suddenly breaks (a machine jams, a table gets damaged).")]
        [Range(0f, 1f)] public float faultChancePerDay = 0.05f;
        [Tooltip("Condition a breakdown leaves the item at (random between the two).")]
        public Vector2 faultCondition = new Vector2(15f, 45f);

        [Header("Durability and ageing (SYS-003)")]
        [Tooltip("Days a table lasts at its own durability before it is worn out (0 on an item: this default).")]
        public float tableLifeDays = 300f;
        [Tooltip("Days a machine (screen, shower, gym machine…) lasts.")]
        public float machineLifeDays = 250f;
        [Tooltip("Days other furniture (benches, lockers, separators…) lasts.")]
        public float otherLifeDays = 400f;
        [Tooltip("Share of its life after which an item starts to age: repairs no longer bring it back to 100 %.")]
        [Range(0f, 1f)] public float ageingStartsAt = 0.5f;
        [Tooltip("Most condition an item at the end of its life can be repaired to (below 50: worn out, replace it).")]
        public float endOfLifeMax = 40f;

        [Header("Supplies: balls and nets (SYS-003)")]
        [Tooltip("Balls one table uses up per day in a full hall (an idle table: the idle share).")]
        public float ballsPerTablePerDay = 2f;
        [Tooltip("Days a net lasts on a table in a full hall.")]
        public float netLifeDays = 40f;
        [Tooltip("Balls in one box (bought together).")]
        public int ballBox = 72;
        [Tooltip("Price of one box of balls.")]
        public int ballBoxPrice = 60;
        [Tooltip("Price of one net.")]
        public int netPrice = 15;
        [Tooltip("Auto-restock buys a box when fewer balls than this are left, and a net when none is left.")]
        public int restockBelowBalls = 24;
        [Tooltip("Balls and spare nets a new hall (or an older save) starts with.")]
        public int startBalls = 72;
        public int startNets = 2;

        [Header("Maintenance staff (MAINT-001)")]
        [Tooltip("Most maintenance staff one hall can hire.")]
        public int maxStaff = 5;
        [Tooltip("Daily wage of one maintenance worker.")]
        public int staffWagePerDay = 45;
        [Tooltip("Condition points one worker repairs per day (called items first, then the most worn).")]
        public float staffRepairPerDay = 12f;

        [Tooltip("MAINT-007: days of age one spare repair point takes off an ageing item (an overhaul).")]
        public float overhaulDaysPerPoint = 10f;

        [Header("The manager repairs in walk mode (CAM-004)")]
        [Tooltip("Items below this condition can be repaired by the manager.")]
        public float managerFixBelow = 95f;
        [Tooltip("Condition points one repair restores (free).")]
        public float managerFixPoints = 25f;
        [Tooltip("Condition points the manager can restore per hall per day.")]
        public float managerFixMaxPerDay = 50f;
        [Tooltip("Real seconds a repair takes.")]
        public float managerFixSeconds = 3f;
    }
}
