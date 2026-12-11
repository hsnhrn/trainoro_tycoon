using System;
using System.Collections.Generic;

namespace Trainoro.Simulation
{
    /// <summary>What a money movement was for. Keep the numeric values stable: they are saved.</summary>
    public enum FinanceCategory
    {
        Other = 0,
        MemberFees = 1,
        Visitors = 2,
        Sales = 3,
        Rewards = 4,
        Sponsors = 5,
        /// <summary>League win bonuses, season and tournament prizes (SYS-004).</summary>
        Prizes = 6,
        /// <summary>League entry fees and travel (SYS-004).</summary>
        League = 7,
        /// <summary>Hall bought or rent deposit paid (LOC-001).</summary>
        Property = 8,
        /// <summary>Daily rent of rented halls (LOC-001).</summary>
        Rent = 9,
        Upkeep = 10,
        Wages = 11,
        Signings = 12,
        Equipment = 13,
        Construction = 14,
        Maintenance = 15,
        /// <summary>ROOM-006: café takings.</summary>
        Cafe = 16,
        /// <summary>ROOM-007: pro shop and vending machine takings.</summary>
        Shop = 17,
        /// <summary>ROOM-001 step 6: tickets at home matches and hosted tournaments, and hosting fees.</summary>
        Tickets = 18,
    }

    /// <summary>Money in and out for one closed day, per category.</summary>
    public sealed class DayFinance
    {
        public int Day;
        public readonly int[] Amounts = new int[FinanceHistory.CategorySlots];

        public int Get(FinanceCategory c) => Amounts[(int)c];
        public int Income { get { int s = 0; foreach (var a in Amounts) if (a > 0) s += a; return s; } }
        public int Expenses { get { int s = 0; foreach (var a in Amounts) if (a < 0) s -= a; return s; } }
        public int Net => Income - Expenses;
    }

    /// <summary>
    /// Records every ledger movement into today's bucket; <see cref="CloseDay"/> files it under a day number.
    /// Keeps the last <see cref="MaxDays"/> days for the finance panel.
    /// </summary>
    public sealed class FinanceHistory
    {
        public const int CategorySlots = 19;
        public const int MaxDays = 30;

        public static readonly FinanceCategory[] IncomeCategories =
            { FinanceCategory.MemberFees, FinanceCategory.Visitors, FinanceCategory.Cafe, FinanceCategory.Shop, FinanceCategory.Tickets, FinanceCategory.Sponsors, FinanceCategory.Prizes, FinanceCategory.Sales, FinanceCategory.Rewards };
        public static readonly FinanceCategory[] ExpenseCategories =
            { FinanceCategory.Upkeep, FinanceCategory.Rent, FinanceCategory.Maintenance, FinanceCategory.Wages, FinanceCategory.Signings, FinanceCategory.Equipment, FinanceCategory.Construction, FinanceCategory.Property, FinanceCategory.League, FinanceCategory.Other };

        readonly List<DayFinance> _days = new List<DayFinance>();
        DayFinance _open = new DayFinance();

        /// <summary>Closed days, oldest first.</summary>
        public IReadOnlyList<DayFinance> Days => _days;
        /// <summary>Money moved since the last close (purchases made during the current day).</summary>
        public DayFinance Open => _open;
        public DayFinance LastDay => _days.Count > 0 ? _days[_days.Count - 1] : null;

        public event Action Closed;

        internal void Record(int delta, FinanceCategory category)
        {
            int i = (int)category;
            if (i < 0 || i >= CategorySlots) i = 0;
            _open.Amounts[i] += delta;
        }

        internal void CloseDay(int day)
        {
            _open.Day = day;
            _days.Add(_open);
            while (_days.Count > MaxDays) _days.RemoveAt(0);
            _open = new DayFinance();
            Closed?.Invoke();
        }

        /// <summary>Sum of the last <paramref name="days"/> closed days.</summary>
        public DayFinance Total(int days)
        {
            var t = new DayFinance();
            int start = Math.Max(0, _days.Count - days);
            for (int d = start; d < _days.Count; d++)
                for (int i = 0; i < CategorySlots; i++) t.Amounts[i] += _days[d].Amounts[i];
            t.Day = _days.Count - start;
            return t;
        }

        public static string Label(FinanceCategory c)
        {
            switch (c)
            {
                case FinanceCategory.MemberFees: return "Membership fees";
                case FinanceCategory.Visitors: return "Visitors";
                case FinanceCategory.Cafe: return "Café";
                case FinanceCategory.Shop: return "Shop & vending";
                case FinanceCategory.Tickets: return "Tickets & hosting";
                case FinanceCategory.Sales: return "Sold equipment";
                case FinanceCategory.Rewards: return "Goal rewards";
                case FinanceCategory.Sponsors: return "Sponsors";
                case FinanceCategory.Property: return "Halls bought";
                case FinanceCategory.Prizes: return "Prize money";
                case FinanceCategory.League: return "League fees & travel";
                case FinanceCategory.Rent: return "Rent";
                case FinanceCategory.Upkeep: return "Hall upkeep";
                case FinanceCategory.Wages: return "Wages";
                case FinanceCategory.Signings: return "Signing fees";
                case FinanceCategory.Equipment: return "Equipment";
                case FinanceCategory.Construction: return "Construction";
                case FinanceCategory.Maintenance: return "Maintenance";
                default: return "Other";
            }
        }

        // ---------------------------------------------------------------- Save

        internal List<DayFinanceSaveData> ToSaveData()
        {
            var list = new List<DayFinanceSaveData>(_days.Count);
            foreach (var d in _days) list.Add(new DayFinanceSaveData { day = d.Day, amounts = (int[])d.Amounts.Clone() });
            return list;
        }

        internal void Restore(List<DayFinanceSaveData> saved)
        {
            _days.Clear();
            _open = new DayFinance();
            if (saved == null) return;
            foreach (var s in saved)
            {
                if (s == null || s.amounts == null) continue;
                var d = new DayFinance { Day = s.day };
                Array.Copy(s.amounts, d.Amounts, Math.Min(s.amounts.Length, CategorySlots));
                _days.Add(d);
            }
            while (_days.Count > MaxDays) _days.RemoveAt(0);
        }
    }
}
