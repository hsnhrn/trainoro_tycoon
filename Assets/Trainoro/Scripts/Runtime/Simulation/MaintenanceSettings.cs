using System;
using UnityEngine;

namespace Trainoro.Simulation
{
    /// <summary>
    /// Equipment wear and repair costs (ECO-001). Tables wear with use; with maintenance on, wear is repaired every
    /// day for a fee proportional to the item's price, so costs grow with the number and quality of tables.
    /// </summary>
    [Serializable]
    public class MaintenanceSettings
    {
        [Tooltip("Condition points a table loses per day in a full hall (members + visitors = capacity).")]
        public float tableWearAtFullUse = 1f;
        [Tooltip("Share of the full-use wear an idle table still has (ageing).")]
        [Range(0f, 1f)] public float idleWearShare = 0.25f;
        [Tooltip("Condition points other equipment (separators, benches…) loses per day.")]
        public float otherWearPerDay = 0.1f;
        [Tooltip("Repair cost per condition point, as a share of the item's price (0.04 = 4 %).")]
        public float repairCostPerPoint = 0.04f;
        [Tooltip("Extra condition points repaired per day when catching up after maintenance was off.")]
        public float catchUpPerDay = 5f;
    }
}
