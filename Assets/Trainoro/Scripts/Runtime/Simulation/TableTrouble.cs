using System.Collections.Generic;

namespace Trainoro.Simulation
{
    public enum TableLevel { Fine, Worn, Broken, NoneLeft }

    /// <summary>MAINT-010: what is wrong with a hall's tables, for the alert bar and the hall panel.</summary>
    public struct TableTrouble
    {
        public TableLevel level;
        /// <summary>The table to show: the worst one.</summary>
        public PlacedItem table;
        public string title, advice;
        /// <summary>Broken, and more urgent than anything else when no table is left to play on.</summary>
        public bool Urgent => level >= TableLevel.Broken;

        /// <summary>The most serious trouble of all the club's halls (default = none).</summary>
        public static TableTrouble Worst(IEnumerable<FacilityState> halls, out FacilityState where)
        {
            var worst = default(TableTrouble);
            where = null;
            foreach (var h in halls)
            {
                var t = h.TableTrouble;
                if (t.level == TableLevel.Fine || t.level < worst.level) continue;
                if (t.level == worst.level && where != null && t.table.Condition >= worst.table.Condition) continue;
                worst = t; where = h;
            }
            return worst;
        }
    }

    public sealed partial class FacilityState
    {
        /// <summary>MAINT-010: a table this worn gets a warning; below <see cref="PlacedItem.BrokenBelow"/> it is out of play.</summary>
        public const float TableWarnBelow = 60f;

        /// <summary>Enough maintenance staff for the daily wear: single worn tables are their job, no need to warn.</summary>
        bool StaffKeepUp => StaffRepairPerDay > 0f && StaffRepairPerDay + 0.01f >= DailyWearPoints;

        public TableTrouble TableTrouble
        {
            get
            {
                bool keepUp = StaffKeepUp;
                int tables = 0, out_ = 0, broken = 0;
                PlacedItem worst = null, any = null;
                foreach (var i in TrainingTables())
                {
                    tables++;
                    bool dead = i.Broken || i.Net <= 0f;
                    if (dead) { out_++; if (any == null || Rank(i) < Rank(any)) any = i; }
                    if (!dead && i.Condition >= TableWarnBelow) continue;
                    if (keepUp && i.Net > 0f && !TooOldToHelp(i)) continue; // the staff will get to it
                    if (dead) broken++;
                    if (worst == null || Rank(i) < Rank(worst)) worst = i;
                }
                var t = new TableTrouble();
                if (tables > 0 && out_ == tables)
                {
                    t.level = TableLevel.NoneLeft; t.table = any;
                    t.title = "No table can be played on.";
                }
                else if (broken > 0)
                {
                    t.level = TableLevel.Broken; t.table = worst;
                    t.title = broken == 1 ? "1 table is out of use." : $"{broken} tables are out of use.";
                }
                else if (worst != null)
                {
                    t.level = TableLevel.Worn; t.table = worst;
                    t.title = $"A table is worn down to {worst.Condition:0}%.";
                }
                else return t;
                t.advice = AdviceFor(t.table, keepUp);
                return t;
            }
        }

        /// <summary>Lower = worse: a table without a net counts as one at 0.</summary>
        static float Rank(PlacedItem i) => i.Net <= 0f && !i.Broken ? 0f : i.Condition;

        /// <summary>Repairing would not bring it out of the warning.</summary>
        bool TooOldToHelp(PlacedItem i) => i.Condition < TableWarnBelow && MaxConditionOf(i) < TableWarnBelow;

        string AdviceFor(PlacedItem i, bool keepUp)
        {
            if (i.Net <= 0f && !i.Broken) return "The net is worn through: buy a new one in the hall panel.";
            if (TooOldToHelp(i)) return "It is old and repairs no longer last: replace it in walk mode.";
            if (keepUp) return "Your maintenance staff are on it. You can help in walk mode: FIX is free.";
            return StaffRepairPerDay > 0f
                ? "Below 50% a table is out of use. Press FIX in walk mode (free) or hire more maintenance staff."
                : "Below 50% a table is out of use. Press FIX in walk mode (free) or hire maintenance staff.";
        }
    }
}
