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
        /// <summary>REGION-001: players sold (+) and bought (−).</summary>
        Transfers = 19,
        /// <summary>REGION-001: training programs.</summary>
        Training = 20,
        /// <summary>REGION-001: Crown Bay's VIP members and TV show.</summary>
        Vip = 21,
        Television = 22,
        /// <summary>ECO-002: running more than one club (a share of each club's income).</summary>
        HeadOffice = 23,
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
        /// <summary>Income from running the club: no sold items, clubs or players and no goal rewards.</summary>
        public int RunningIncome => Income - Math.Max(0, Get(FinanceCategory.Sales)) - Math.Max(0, Get(FinanceCategory.Transfers)) - Math.Max(0, Get(FinanceCategory.Rewards))
                                           - Math.Max(0, Get(FinanceCategory.Property)) - Math.Max(0, Get(FinanceCategory.Other));
    }

    /// <summary>ECO-004: what the bank tells the player.</summary>
    public enum BankNews
    {
        /// <summary>Losing money, and it lasts only a few more days (days).</summary>
        LowMoney,
        /// <summary>The club went into debt (days until the bank sells).</summary>
        InDebt,
        /// <summary>Still in debt (days until the bank sells).</summary>
        DaysLeft,
        /// <summary>The bank sold a club (its name).</summary>
        Sold,
        OutOfDebt,
    }

    /// <summary>KI-147: an estimate of one hall's day as it runs now (<see cref="ClubSimulation.RunningDayOf"/>).</summary>
    public struct RunningDay
    {
        public int Income, Upkeep, Wages;
        /// <summary>Head office, rent and training programs.</summary>
        public int Other;
        public int Net => Income - Upkeep - Wages - Other;
    }

    /// <summary>
    /// Records every ledger movement into today's bucket; <see cref="CloseDay"/> files it under a day number.
    /// Keeps the last <see cref="MaxDays"/> days for the finance panel.
    /// </summary>
    public sealed class FinanceHistory
    {
        public const int CategorySlots = 24;
        public const int MaxDays = 30;

        public static readonly FinanceCategory[] IncomeCategories =
            { FinanceCategory.MemberFees, FinanceCategory.Vip, FinanceCategory.Visitors, FinanceCategory.Cafe, FinanceCategory.Shop, FinanceCategory.Tickets, FinanceCategory.Television, FinanceCategory.Sponsors, FinanceCategory.Prizes, FinanceCategory.Transfers, FinanceCategory.Sales, FinanceCategory.Rewards };
        public static readonly FinanceCategory[] ExpenseCategories =
            { FinanceCategory.Upkeep, FinanceCategory.Rent, FinanceCategory.Maintenance, FinanceCategory.Wages, FinanceCategory.HeadOffice, FinanceCategory.Training, FinanceCategory.Signings, FinanceCategory.Equipment, FinanceCategory.Construction, FinanceCategory.Property, FinanceCategory.League, FinanceCategory.Other };

        readonly List<DayFinance> _days = new List<DayFinance>();
        DayFinance _open = new DayFinance();

        /// <summary>Closed days, oldest first.</summary>
        public IReadOnlyList<DayFinance> Days => _days;
        /// <summary>Money moved since the last close (purchases made during the current day).</summary>
        public DayFinance Open => _open;
        public DayFinance LastDay => _days.Count > 0 ? _days[_days.Count - 1] : null;

        public event Action Closed;

        // ---------------------------------------------------------------- Per club (FIN-001)

        readonly Dictionary<string, FinanceHistory> _halls = new Dictionary<string, FinanceHistory>();
        /// <summary>The main club's hall: money that belongs to no single hall is booked there, so all halls add up to the total.</summary>
        internal Func<string> MainHall;

        /// <summary>One hall's own days (empty until something was booked on it).</summary>
        public FinanceHistory OfHall(string hallId)
        {
            if (string.IsNullOrEmpty(hallId)) return this;
            if (!_halls.TryGetValue(hallId, out var h)) _halls[hallId] = h = new FinanceHistory();
            return h;
        }

        internal void ForgetHall(string hallId) => _halls.Remove(hallId);
        internal void ForgetHalls() => _halls.Clear();

        internal void Record(int delta, FinanceCategory category, string hallId = null)
        {
            int i = (int)category;
            if (i < 0 || i >= CategorySlots) i = 0;
            _open.Amounts[i] += delta;
            hallId = hallId ?? MainHall?.Invoke();
            if (!string.IsNullOrEmpty(hallId)) OfHall(hallId)._open.Amounts[i] += delta;
        }

        internal void CloseDay(int day)
        {
            _open.Day = day;
            _days.Add(_open);
            while (_days.Count > MaxDays) _days.RemoveAt(0);
            _open = new DayFinance();
            foreach (var h in _halls.Values) h.CloseDay(day);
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
                case FinanceCategory.Vip: return "VIP members";
                case FinanceCategory.Television: return "TV show";
                case FinanceCategory.HeadOffice: return "Head office";
                case FinanceCategory.Cafe: return "Café";
                case FinanceCategory.Shop: return "Shop & vending";
                case FinanceCategory.Transfers: return "Player transfers";
                case FinanceCategory.Training: return "Training programs";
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
