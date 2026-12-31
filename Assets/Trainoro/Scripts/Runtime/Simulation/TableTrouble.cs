using System;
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

        // ------------------------------------------------ MAINT-011: closed tables cost members and money

        /// <summary>Share of the staff's day that goes into keeping old tables repairable, before the repairs.</summary>
        const float TableOverhaulShare = 0.25f;
        /// <summary>Closed and nearly closed tables are brought up to this first, before any one is made as good as new.</summary>
        const float TableReopenAt = 65f;

        /// <summary>Members all tables take, closed ones too.</summary>
        int AllPlaces { get { int n = 0; foreach (var i in TrainingTables()) n += CapacityOf(i); return n; } }

        /// <summary>Share of the members without a table who leave each day (at least one), from the second day on.</summary>
        const float ShutOutLeaveShare = 0.2f;

        /// <summary>Members who have no table to play on because tables are out of use (more members than places by the
        /// player's own choice don't count). They pay nothing, and leave from the second day on.</summary>
        public int ShutOut
        {
            get
            {
                int members = Members;
                if (members <= 0) return 0;
                int open = 0, closed = 0;
                foreach (var i in TrainingTables()) if (TablePlayable(i)) open += CapacityOf(i); else closed += CapacityOf(i);
                return closed <= 0 ? 0 : Math.Max(0, Math.Min(closed, members - open));
            }
        }

        /// <summary>Days in a row on which members had no table.</summary>
        public int ShutOutDays { get; private set; }
        /// <summary>Tables that went out of use last night (worn or without a net).</summary>
        public int LastDayTablesClosed { get; private set; }

        int ShutOutLeaves()
        {
            int out_ = ShutOut;
            ShutOutDays = out_ > 0 ? ShutOutDays + 1 : 0;
            LastDayShutOutLeft = 0;
            if (ShutOutDays < 2) return 0;
            int n = Math.Max(0, Math.Min(Members, Math.Max(1, (int)Math.Ceiling(out_ * ShutOutLeaveShare - 1e-4)) - LastDayRatingLeft)); // those the rating sent away count
            RemoveEvenly(n);
            LastDayShutOutLeft = n + LastDayRatingLeft;
            return LastDayShutOutLeft;
        }

        /// <summary>Members who left yesterday because they had no table.</summary>
        public int LastDayShutOutLeft { get; private set; }

        /// <summary>The message after a night in which tables went out of use or members left for want of one (null: nothing).</summary>
        public string TableNews()
        {
            int closed = LastDayTablesClosed, left = LastDayShutOutLeft, now = ShutOut;
            if (closed <= 0 && left <= 0) return null;
            string text = closed == 1 ? "A table went out of use." : closed > 1 ? $"{closed} tables went out of use." : "";
            if (left > 0) text += (text.Length > 0 ? " " : "") + (left == 1 ? "1 member left: no table to play on." : $"{left} members left: no table to play on.");
            else if (now > 0) text += " " + ShutOutText(now);
            return text;
        }

        static string ShutOutText(int n) => n == 1 ? "1 member can't play and pays nothing." : $"{n} members can't play and pay nothing.";

        /// <summary>Tables near 50 % and closed ones before anything else. Staff who keep up save the worst open table first
        /// and then reopen; too few staff keep the best ones open, so tables close one by one and not all on one day.</summary>
        static int CompareJobs(PlacedItem a, PlacedItem b, bool keepUp)
        {
            int ga = JobGroup(a), gb = JobGroup(b);
            if (ga != gb) return ga.CompareTo(gb);
            bool bestFirst = ga == 1 || (ga == 0 && !keepUp);
            return bestFirst ? b.Condition.CompareTo(a.Condition) : a.Condition.CompareTo(b.Condition);
        }
        static int JobGroup(PlacedItem i) =>
            !i.Definition.isTable || i.Condition >= TableWarnBelow ? 2 : i.Broken ? 1 : 0;

        /// <summary>Condition points a day the hall needs to stay as it is: the wear, and the ageing of old items.</summary>
        public float RepairNeed
        {
            get
            {
                float need = DailyWearPoints, perPoint = Upkeep.overhaulDaysPerPoint;
                if (perPoint > 0f) foreach (var i in AllItems()) if (Ageing(i)) need += 1f / perPoint;
                return need;
            }
        }

        /// <summary>How many more one-star workers the hall needs (0: the staff keep up).</summary>
        public int WorkersShort
        {
            get
            {
                if (StaffKeepUp || DailyWearPoints <= 0.01f) return 0;
                float one = ClubRules?.staff?.RepairPerDay(1, 1) ?? Upkeep.staffRepairPerDay;
                return Math.Max(1, (int)Math.Ceiling((RepairNeed - StaffRepairPerDay) / Math.Max(1f, one) - 1e-3));
            }
        }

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
                    if (keepUp && !dead) continue; // the staff will get to it (a closed one is always told: MAINT-011)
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
                int shut = t.level >= TableLevel.Broken ? ShutOut : 0;
                if (shut > 0) t.title += " " + ShutOutText(shut);
                return t;
            }
        }

        /// <summary>Lower = worse: a table without a net counts as one at 0.</summary>
        static float Rank(PlacedItem i) => i.Net <= 0f && !i.Broken ? 0f : i.Condition;

        /// <summary>Repairing would not bring it out of the warning (maintenance staff overhaul it: then it does).</summary>
        bool TooOldToHelp(PlacedItem i) => StaffRepairPerDay <= 0f && i.Condition < TableWarnBelow && MaxConditionOf(i) < TableWarnBelow;

        string AdviceFor(PlacedItem i, bool keepUp)
        {
            if (i.Net <= 0f && !i.Broken) return "The net is worn through: buy a new one in the hall panel.";
            if (TooOldToHelp(i)) return "It is old and repairs no longer last: replace it in walk mode.";
            if (keepUp) return "Your maintenance staff are on it. You can help in walk mode: FIX is free.";
            int more = WorkersShort;
            return StaffRepairPerDay > 0f
                ? $"Too few maintenance staff: hire {more} more (CLUB → Staff) or press FIX in walk mode (free)."
                : "Below 50% a table is out of use. Press FIX in walk mode (free) or hire maintenance staff.";
        }
    }
}
