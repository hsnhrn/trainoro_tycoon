using System;

namespace Trainoro.Simulation
{
    /// <summary>The club's money. Plain C#; owned by <see cref="ClubSimulation"/>.</summary>
    public sealed class Ledger
    {
        public int Money { get; private set; }

        /// <summary>(newBalance, delta, reason)</summary>
        public event Action<int, int, string> MoneyChanged;

        public Ledger(int startingMoney)
        {
            Money = startingMoney;
        }

        public bool CanAfford(int amount) => Money >= amount;

        /// <summary>Spends money only if the balance covers it. Negative amounts are rejected.</summary>
        public bool TrySpend(int amount, string reason)
        {
            if (amount < 0 || !CanAfford(amount)) return false;
            Apply(-amount, reason);
            return true;
        }

        /// <summary>Adds (or, if negative, deducts) money. Balance may go negative for running costs.</summary>
        public void Add(int amount, string reason)
        {
            if (amount != 0) Apply(amount, reason);
        }

        /// <summary>Sets the balance from a save file.</summary>
        internal void Restore(int money)
        {
            Money = money;
            MoneyChanged?.Invoke(Money, 0, "Loaded");
        }

        void Apply(int delta, string reason)
        {
            Money += delta;
            MoneyChanged?.Invoke(Money, delta, reason);
        }
    }
}
