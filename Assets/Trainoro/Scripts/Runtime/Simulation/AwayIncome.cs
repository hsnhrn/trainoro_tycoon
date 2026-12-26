using System;
using System.Globalization;

namespace Trainoro.Simulation
{
    /// <summary>
    /// AWAY-001 (DR-100): what the club earned while the game was closed: one day's usual profit per real hour, for at most
    /// eight hours. Only money: no days pass, nobody joins or leaves, no match is missed. A club that loses money gets nothing
    /// and loses nothing.
    /// </summary>
    public static class AwayIncome
    {
        public const float MinHours = 0.5f, MaxHours = 8f, DaysPerHour = 1f;

        /// <summary>Real hours since then, 0 to <see cref="MaxHours"/>; 0 for a broken date or a clock set back.</summary>
        public static float Hours(string savedAtUtc, DateTime nowUtc)
        {
            if (string.IsNullOrEmpty(savedAtUtc)) return 0f;
            if (!DateTime.TryParse(savedAtUtc, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var then)) return 0f;
            double h = (nowUtc - then).TotalHours;
            return h < MinHours ? 0f : (float)Math.Min(h, MaxHours);
        }

        public static int Amount(ClubSimulation sim, float hours)
        {
            if (sim == null || sim.GameOver || hours <= 0f || sim.Day < 3) return 0;
            float profit = Honours.AverageProfit(sim) * hours * DaysPerHour;
            return profit < 1f ? 0 : Honours.Round(profit);
        }

        /// <summary>Pays it; returns the amount (0: nothing).</summary>
        public static int Pay(ClubSimulation sim, string savedAtUtc, DateTime nowUtc)
        {
            int amount = Amount(sim, Hours(savedAtUtc, nowUtc));
            if (amount > 0) sim.Ledger.Add(amount, "While you were away", FinanceCategory.Rewards);
            return amount;
        }
    }
}
