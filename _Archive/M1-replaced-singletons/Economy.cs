using System;
using UnityEngine;

namespace Trainoro
{
    /// <summary>Holds the club's money.</summary>
    [DefaultExecutionOrder(-100)]
    public class Economy : MonoBehaviour
    {
        public static Economy Instance { get; private set; }

        [SerializeField] int startingMoney = 1000;

        public int Money { get; private set; }

        /// <summary>(newBalance, delta, reason)</summary>
        public event Action<int, int, string> MoneyChanged;

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
            Money = startingMoney;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public bool CanAfford(int amount) => Money >= amount;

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

        void Apply(int delta, string reason)
        {
            Money += delta;
            MoneyChanged?.Invoke(Money, delta, reason);
        }
    }
}
