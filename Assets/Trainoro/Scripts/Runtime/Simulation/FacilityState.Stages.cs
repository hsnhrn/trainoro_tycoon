using System;
using UnityEngine;

namespace Trainoro.Simulation
{
    /// <summary>ECO-007 (DR-120): dear hall upgrades paid in stages, and better tables in the place of old ones.</summary>
    public sealed partial class FacilityState
    {
        // ---------------------------------------------------------------- Upgrade in stages

        int _stagesPaid;

        /// <summary>Stages of the next upgrade; none when it is paid at once.</summary>
        public int UpgradeStageCount => IsMaxLevel || Next.stages == null ? 0 : Next.stages.Length;
        /// <summary>Paid stages of the next upgrade (all of them while it is being built).</summary>
        public int UpgradeStagesPaid => IsUpgrading ? UpgradeStageCount : Math.Min(_stagesPaid, UpgradeStageCount);
        /// <summary>The stage to pay next, or null.</summary>
        public ClubStage NextUpgradeStage => UpgradeStagesPaid < UpgradeStageCount ? Next.stages[UpgradeStagesPaid] : null;

        int StageMoneyPaid
        {
            get { int sum = 0; for (int i = 0; i < Math.Min(_stagesPaid, UpgradeStageCount); i++) sum += Math.Max(0, Next.stages[i].price); return sum; }
        }

        /// <summary>What is still to pay for the next level.</summary>
        public int UpgradeLeftToPay => IsMaxLevel || IsUpgrading ? 0 : Math.Max(0, Next.upgradeCost - StageMoneyPaid);

        /// <summary>The next payment: the last stage costs whatever is left, so all together always cost the upgrade's price.</summary>
        public int NextStagePrice => NextUpgradeStage == null ? 0 : UpgradeStagesPaid == UpgradeStageCount - 1 ? UpgradeLeftToPay : Math.Max(0, NextUpgradeStage.price);

        /// <summary>A stage was paid: its benefit starts now.</summary>
        public event Action StagePaid;

        public bool CanPayUpgradeStage(Ledger ledger, out string reason)
        {
            if (IsMaxLevel) { reason = "Maximum level reached"; return false; }
            if (IsUpgrading) { reason = $"Under construction ({UpgradeDaysLeft} days left)"; return false; }
            if (NextUpgradeStage == null) { reason = "Not paid in stages"; return false; }
            if (ledger == null) { reason = "No ledger"; return false; }
            if (!ledger.CanAfford(NextStagePrice)) { reason = $"Need ${NextStagePrice - ledger.Money:N0} more"; return false; }
            reason = null;
            return true;
        }

        /// <summary>Pays the next stage. The last one starts the building work exactly as paying at once does.</summary>
        public bool TryPayUpgradeStage(Ledger ledger)
        {
            if (!CanPayUpgradeStage(ledger, out _)) return false;
            if (UpgradeStagesPaid == UpgradeStageCount - 1) return TryUpgrade(ledger);
            if (!ledger.TrySpend(NextStagePrice, $"{DisplayName}: {NextUpgradeStage.title}", FinanceCategory.Construction, Id)) return false;
            _stagesPaid++;
            StagePaid?.Invoke();
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// What the stages paid in this hall give together. They stay after the upgrade; paid at once they count just the same.
        /// Levels a hall already had when it was bought give nothing: the club did not pay for them.
        /// </summary>
        public float StageBonus(ClubStageBenefit benefit)
        {
            float sum = 0f;
            for (int level = Math.Max(1, BoughtLevel) + 1; level <= Math.Min(Level + 1, Definition.MaxLevel); level++)
            {
                var stages = Definition.levels[level - 1].stages;
                if (stages == null) continue;
                int paid = level <= Level ? stages.Length : UpgradeStagesPaid;
                for (int i = 0; i < paid; i++) if (stages[i].benefit == benefit) sum += Math.Max(0f, stages[i].amount);
            }
            return sum;
        }

        // ---------------------------------------------------------------- Better tables

        static readonly string[] TableRanks = { "table_competition", "table_training" }; // best first

        /// <summary>The best table the shop sells this hall that is better than this one and stands in the same place; null: none.</summary>
        public EquipmentDefinition BetterTableFor(PlacedItem table)
        {
            if (table == null || !table.Definition.isTable || Layout.Find(table.Id) != table) return null;
            foreach (var id in TableRanks)
            {
                var d = RoomRules.FindItem(id);
                if (d != null && Unlocked(d) && d.quality > table.Definition.quality + 0.01f && d.footprint == table.Definition.footprint) return d;
            }
            return null;
        }

        /// <summary>The new table less what the old one sells for. Its add-ons stay.</summary>
        public int SwapCost(PlacedItem table, EquipmentDefinition better) =>
            table == null || better == null ? 0 : Math.Max(0, better.PriceFor(table.ColorIndex) - table.Definition.SellValueFor(table.ColorIndex));

        /// <summary>Puts a better table in the old one's place, with its add-ons and colour.</summary>
        public bool TrySwapTable(PlacedItem table, Ledger ledger, out PlacedItem swapped, out string reason)
        {
            swapped = null;
            var better = BetterTableFor(table);
            if (better == null) { reason = "No better table to buy yet"; return false; }
            int cost = SwapCost(table, better);
            if (ledger == null || !ledger.CanAfford(cost)) { reason = $"Need ${cost - (ledger?.Money ?? 0):N0} more"; return false; }
            if (!Layout.TrySwap(table.Id, better, out swapped, out var error)) { reason = HallLayout.Describe(error); return false; }
            ledger.TrySpend(cost, $"Swapped {table.Definition.displayName} for {better.displayName}", FinanceCategory.Equipment, Id);
            _called.Remove(table);
            _replaceCalls.Remove(table);
            reason = null;
            Changed?.Invoke();
            return true;
        }

        /// <summary>Within how many days new tables must have earned their price for the hall panel to advise them.</summary>
        const int TablesPayBackDays = 45;

        /// <summary>Old tables on the hall floor swapped for the best ones, as many as <paramref name="money"/> buys; false when there are none or they would not pay soon.</summary>
        public bool BetterTables(int money, out EquipmentDefinition better, out int n, out int cost, out int gain)
        {
            float before = 0f, after = 0f; cost = n = gain = 0; better = null;
            foreach (var t in TrainingTables())
            {
                int c = CapacityOf(t);
                var d = BetterTableFor(t);
                int price = SwapCost(t, d);
                before += c * t.Definition.quality;
                if (d == null || cost + price > money) { after += c * t.Definition.quality; continue; }
                after += c * d.quality;
                better = d; n++; cost += price;
            }
            if (n == 0 || before <= 0f) return false;
            gain = Mathf.FloorToInt((MemberIncomePerDay + LastDayVisitors * VisitPrice) * (after / before - 1f));
            return gain > 0 && cost <= gain * TablesPayBackDays;
        }

        /// <summary>"Better tables pay off" for all of them, for the hall panel; null when they would not pay soon.</summary>
        public string BetterTablesAdvice()
        {
            if (!BetterTables(int.MaxValue / 2, out var better, out int n, out int cost, out int gain)) return null;
            string which = better.displayName.ToLowerInvariant();
            return n == 1
                ? $"A better table pays off: swap 1 for a {which} (${cost:N0}, about +${gain:N0} a day). EDIT HALL → tap the table"
                : $"Better tables pay off: swap {n} for {which}s (${cost:N0}, about +${gain:N0} a day). EDIT HALL → tap a table";
        }
    }
}
