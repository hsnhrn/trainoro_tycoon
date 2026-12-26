using System;

namespace Trainoro.Simulation
{
    /// <summary>The club's money. Plain C#; owned by <see cref="ClubSimulation"/>. Every movement is also filed in <see cref="Finance"/>.</summary>
    public sealed class Ledger
    {
        public int Money { get; private set; }
        public FinanceHistory Finance { get; } = new FinanceHistory();

        /// <summary>(newBalance, delta, reason)</summary>
        public event Action<int, int, string> MoneyChanged;

        /// <summary>(delta, category) for every movement: the build undo history (<see cref="EditHistory"/>) picks out its own.</summary>
        public event Action<int, FinanceCategory> Recorded;

        public Ledger(int startingMoney)
        {
            Money = startingMoney;
        }

        public bool CanAfford(int amount) => Money >= amount;

        /// <summary>Spends money only if the balance covers it. Negative amounts are rejected.
        /// <paramref name="hallId"/>: the hall it is booked on (null: the main club, e.g. squad and sponsors).</summary>
        public bool TrySpend(int amount, string reason, FinanceCategory category = FinanceCategory.Other, string hallId = null)
        {
            if (amount < 0 || !CanAfford(amount)) return false;
            Apply(-amount, reason, category, hallId);
            return true;
        }

        /// <summary>Adds (or, if negative, deducts) money. Balance may go negative for running costs.</summary>
        public void Add(int amount, string reason, FinanceCategory category = FinanceCategory.Other, string hallId = null)
        {
            if (amount != 0) Apply(amount, reason, category, hallId);
        }

        /// <summary>Sets the balance from a save file.</summary>
        internal void Restore(int money)
        {
            Money = money;
            MoneyChanged?.Invoke(Money, 0, "Loaded");
        }

        void Apply(int delta, string reason, FinanceCategory category, string hallId)
        {
            // KI-165: a balance at the end of int stays there instead of turning negative.
            Money = (int)Math.Max(int.MinValue, Math.Min(int.MaxValue, (long)Money + delta));
            Finance.Record(delta, category, hallId);
            Recorded?.Invoke(delta, category);
            MoneyChanged?.Invoke(Money, delta, reason);
        }
    }
}
