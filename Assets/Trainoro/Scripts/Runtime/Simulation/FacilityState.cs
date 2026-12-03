using System;
using System.Collections.Generic;

namespace Trainoro.Simulation
{
    /// <summary>
    /// Simulation state of one upgradeable facility: level, placed equipment, members, visitors, happiness, prices.
    /// Hall level sets members per table, fair prices, upkeep and which equipment can be bought; the number of tables
    /// is limited only by space. Happiness (space, separators, comfort, value for money) drives joining, leaving and
    /// visitors. Plain C# so it can be unit-tested and saved.
    /// </summary>
    public enum HallTenure { Owned = 0, Rented = 1 }

    public sealed class FacilityState
    {
        /// <summary>Stable save id. Never change it once players have saves.</summary>
        public string Id { get; }
        public FacilityDefinition Definition { get; }
        public HallLayout Layout { get; }

        public int Level { get; private set; }
        public int Members { get; private set; }
        public int UpgradeDaysLeft { get; private set; }
        public int LastDayIncome { get; private set; }
        public int LastDayUpkeep { get; private set; }
        public int LastDayVisitors { get; private set; }
        public int LastDayJoined { get; private set; }
        public int LastDayLeft { get; private set; }
        /// <summary>Repairs paid on the last day (0 with maintenance off).</summary>
        public int LastDayMaintenance { get; private set; }
        /// <summary>Paid daily repairs keep equipment at full condition (ECO-001). On by default.</summary>
        public bool MaintenanceOn { get; private set; } = true;

        /// <summary>Daily membership fee set by the player.</summary>
        public int MemberFee { get; private set; }
        /// <summary>Price per drop-in visit set by the player.</summary>
        public int VisitPrice { get; private set; }
        public float MemberHappiness { get; private set; }
        public float VisitorHappiness { get; private set; }

        public const int MaxPrice = 100;

        // ---------------------------------------------------------------- Locality & tenure (LOC-001)

        /// <summary>Locality the hall stands in (home for the club's first hall).</summary>
        public string LocalityId { get; internal set; } = "home";
        /// <summary>Player-facing hall name ("Riverside Hall"); the definition's name when not set.</summary>
        public string HallName { get; internal set; }
        public HallTenure Tenure { get; internal set; } = HallTenure.Owned;
        /// <summary>Daily rent of a rented hall (0 when owned).</summary>
        public int RentPerDay { get; internal set; }
        /// <summary>Purchase price of an owned hall (0 for the first hall: never sold).</summary>
        public int Value { get; internal set; }
        /// <summary>Rented hall with notice given: the day it closes (−1 = none).</summary>
        public int NoticeEndDay { get; internal set; } = -1;
        /// <summary>People in the locality who would still join this hall (set daily by the club; no limit by default).</summary>
        public int PotentialMembers { get; private set; } = int.MaxValue;

        /// <summary>Set by the club: the locality's potential members left for this hall.</summary>
        public void SetMarket(int potential)
        {
            potential = Math.Max(0, potential);
            if (potential == PotentialMembers) return;
            PotentialMembers = potential;
            Changed?.Invoke();
        }

        /// <summary>Members the hall can still take: the admission limit, or fewer when the locality is saturated.</summary>
        public int JoinLimit => Math.Min(AdmissionLimit, PotentialMembers);

        /// <summary>Reputation and coaching effects from the club (neutral until the club sets them).</summary>
        public ClubEffects Effects { get; private set; } = ClubEffects.Neutral;
        HappinessSettings Rules => Definition.happiness ?? (Definition.happiness = new HappinessSettings());
        MaintenanceSettings Upkeep => Definition.maintenance ?? (Definition.maintenance = new MaintenanceSettings());
        CrowdingSettings Crowd => Definition.crowding ?? (Definition.crowding = new CrowdingSettings());

        // ---------------------------------------------------------------- Admissions (HAP-006)

        /// <summary>−1 = follow the optimal number automatically (default; old saves).</summary>
        int _admissionLimit = -1;
        /// <summary>HAP-004: fractional members lost to overpricing, carried to the next day (deterministic, no "at least one").</summary>
        float _priceChurnCarry, _priceJoinCarry;

        /// <summary>Members the tables serve without waiting (= capacity: Σ tables × members per table).</summary>
        public int OptimalMembers => Capacity;
        /// <summary>Highest admission limit the hall allows (maxLimitFactor × optimal).</summary>
        public int MaxAdmission => (int)Math.Floor(Capacity * Crowd.maxLimitFactor + 1e-4);
        /// <summary>Members the club accepts; joins stop here. Follows optimal until the player sets another value.</summary>
        public int AdmissionLimit => _admissionLimit < 0 ? Capacity : Math.Min(_admissionLimit, MaxAdmission);
        public bool AdmissionFollowsOptimal => _admissionLimit < 0;
        /// <summary>Members above optimal: they wait for court time.</summary>
        public int Overflow => Math.Max(0, Members - Capacity);
        /// <summary>Σ waiting places of benches, lounges… (covers overflow).</summary>
        public int WaitingPlaces
        {
            get { int n = 0; foreach (var i in Layout.Items) n += i.Definition.waitingPlaces; return n; }
        }

        /// <summary>Sets the admission limit (clamped 0…max). Setting it to optimal makes it follow optimal again. Never removes members.</summary>
        public void SetAdmissionLimit(int limit)
        {
            limit = Clamp(limit, 0, MaxAdmission);
            int stored = limit == Capacity ? -1 : limit;
            if (stored == _admissionLimit) return;
            _admissionLimit = stored;
            Changed?.Invoke();
        }

        public bool IsUpgrading => UpgradeDaysLeft > 0;
        public bool IsMaxLevel => Level >= Definition.MaxLevel;
        public FacilityLevel Current => Definition.levels[Level - 1];
        public FacilityLevel Next => IsMaxLevel ? null : Definition.levels[Level];
        public int Tables => Layout.TableCount;

        /// <summary>Σ floor(table capacity factor × level members-per-table).</summary>
        public int Capacity
        {
            get
            {
                int cap = 0;
                foreach (var i in Layout.Items) cap += TableCapacity(i.Definition);
                return cap;
            }
        }

        /// <summary>Capacity-weighted average table quality (1 with no tables).</summary>
        public float AverageTableQuality
        {
            get
            {
                float sum = 0f; int cap = 0;
                foreach (var i in Layout.Items)
                {
                    int c = TableCapacity(i.Definition);
                    sum += c * i.Definition.quality;
                    cap += c;
                }
                return cap > 0 ? sum / cap : 1f;
            }
        }

        /// <summary>Fee members consider fair: level base × table quality × reputation.</summary>
        public int FairMemberFee => RoundPrice(Current.feePerMemberPerDay * AverageTableQuality * Effects.priceMultiplier
                                               * Happiness.CrowdFeeFactor(Members, Capacity, Crowd));
        /// <summary>Visit price visitors consider fair: level base × table quality × reputation.</summary>
        public int FairVisitPrice => RoundPrice(Current.visitPricePerVisit * AverageTableQuality * Effects.priceMultiplier);
        /// <summary>Hall level × capacity-weighted court training quality (table quality × (1 + add-on bonus), BUILD-004).</summary>
        public float TrainingQuality => Current.trainingQuality * AverageCourtTraining;

        /// <summary>Capacity-weighted table quality × (1 + the court's add-on training bonus); 1 with no tables.</summary>
        public float AverageCourtTraining
        {
            get
            {
                float sum = 0f; int cap = 0;
                foreach (var i in Layout.Items)
                {
                    int c = TableCapacity(i.Definition);
                    sum += c * i.Definition.quality * (1f + i.TrainingBonus);
                    cap += c;
                }
                return cap > 0 ? sum / cap : 1f;
            }
        }
        /// <summary>Estimate for one day at today's members and yesterday's visitors (upkeep and maintenance included, wages not).</summary>
        public int NetPerDay => Members * MemberFee + LastDayVisitors * VisitPrice - Current.upkeepPerDay - (MaintenanceOn ? EstimatedMaintenance : 0);

        // ---------------------------------------------------------------- Wear & maintenance (ECO-001)

        /// <summary>Capacity-weighted condition of the tables (100 with no tables).</summary>
        public float AverageTableCondition
        {
            get
            {
                float sum = 0f; int cap = 0;
                foreach (var i in Layout.Items)
                {
                    int c = TableCapacity(i.Definition);
                    if (c <= 0) continue;
                    sum += c * i.Condition;
                    cap += c;
                }
                return cap > 0 ? sum / cap : 100f;
            }
        }

        /// <summary>Lowest condition of any item (100 when empty).</summary>
        public float WorstCondition
        {
            get { float w = 100f; foreach (var i in Layout.Items) if (i.Condition < w) w = i.Condition; return w; }
        }

        float Usage => Capacity > 0 ? Math.Min(1f, (Members + LastDayVisitors) / (float)Capacity) : 0f;

        /// <summary>Condition points an item loses per day at the current use.</summary>
        public float DailyWear(PlacedItem item)
        {
            var m = Upkeep;
            if (!item.Definition.isTable) return m.otherWearPerDay;
            return m.tableWearAtFullUse * (m.idleWearShare + (1f - m.idleWearShare) * Usage);
        }

        // Add-ons wear and are repaired with their table (BUILD-004).
        float RepairCost(PlacedItem item, float points) =>
            points * (item.Definition.PriceFor(item.ColorIndex) + item.AddonValue) * Upkeep.repairCostPerPoint;

        /// <summary>Daily maintenance bill when everything is in full condition (wear only, no catch-up).</summary>
        public int EstimatedMaintenance
        {
            get
            {
                float sum = 0f;
                foreach (var i in Layout.Items) sum += RepairCost(i, DailyWear(i));
                return (int)Math.Round(sum, MidpointRounding.AwayFromZero);
            }
        }

        public void SetMaintenance(bool on)
        {
            if (on == MaintenanceOn) return;
            MaintenanceOn = on;
            Changed?.Invoke();
        }

        /// <summary>Wear every item, then (if maintenance is on) repair it, catching up on older wear; returns the cost.</summary>
        int WearAndRepair()
        {
            var m = Upkeep;
            float cost = 0f;
            foreach (var i in Layout.Items)
            {
                float wear = DailyWear(i);
                i.Condition = Math.Max(0f, i.Condition - wear);
                if (!MaintenanceOn) continue;
                float points = Math.Min(100f - i.Condition, wear + m.catchUpPerDay);
                if (points <= 0f) continue;
                i.Condition += points;
                cost += RepairCost(i, points);
            }
            return (int)Math.Round(cost, MidpointRounding.AwayFromZero);
        }

        /// <summary>Current factor scores and happiness targets (computed on demand).</summary>
        public HappinessBreakdown EvaluateHappiness()
        {
            var b = Happiness.Evaluate(Layout, TableCapacity, Rules);
            Happiness.ApplyPrices(ref b, MemberFee, FairMemberFee, VisitPrice, FairVisitPrice, Rules);
            Happiness.ApplyCoaching(ref b, Effects.coachingBonus);
            Happiness.ApplyCondition(ref b, AverageTableCondition, Rules);
            Happiness.ApplyCrowding(ref b, Members, Capacity, WaitingPlaces, Crowd);
            return b;
        }

        /// <summary>The biggest cause of lost member happiness and what to do (None when nothing stands out).</summary>
        public HappinessProblem DiagnoseMembers() => Happiness.Diagnose(EvaluateHappiness(), MemberFee, Rules);

        /// <summary>Members left yesterday, or happiness is low (&lt; 55) and still falling: worth an alert.</summary>
        public bool MembersAtRisk
        {
            get
            {
                if (LastDayLeft > 0) return true;
                return MemberHappiness < Rules.leaveThreshold + 5f && EvaluateHappiness().memberTarget < MemberHappiness - 0.5f;
            }
        }

        /// <summary>Set by the club after each day and whenever coaches or reputation change.</summary>
        public void SetEffects(ClubEffects effects)
        {
            if (effects.SameAs(Effects)) return;
            Effects = effects;
            Changed?.Invoke();
        }

        public int TableCapacity(EquipmentDefinition def) =>
            def != null && def.isTable ? (int)Math.Floor(def.capacityFactor * Current.membersPerTable + 1e-4) : 0;
        public string DisplayName => string.IsNullOrEmpty(HallName) ? Definition.facilityName : HallName;

        /// <summary>Raised whenever level, members, layout or upgrade state changes.</summary>
        public event Action Changed;
        /// <summary>Raised when a new level finishes construction (argument: new level).</summary>
        public event Action<int> LevelCompleted;

        /// <param name="layout">Hall grid, already holding any starter items.</param>
        public FacilityState(string id, FacilityDefinition definition, HallLayout layout, int startLevel = 1, int startMembers = 0)
        {
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("Facility id is required.", nameof(id));
            if (definition == null) throw new ArgumentNullException(nameof(definition));
            if (definition.levels == null || definition.levels.Count == 0)
                throw new ArgumentException($"Facility definition '{definition.facilityName}' has no levels.", nameof(definition));

            Id = id;
            Definition = definition;
            Layout = layout ?? throw new ArgumentNullException(nameof(layout));
            Level = Clamp(startLevel, 1, definition.MaxLevel);
            Members = Clamp(startMembers, 0, Capacity);
            MemberFee = FairMemberFee;
            // (admission limit follows optimal by default)
            VisitPrice = FairVisitPrice;
            MemberHappiness = VisitorHappiness = Rules.startHappiness;
        }

        // ---------------------------------------------------------------- Prices

        public void SetMemberFee(int fee)
        {
            fee = Clamp(fee, 0, MaxPrice);
            if (fee == MemberFee) return;
            MemberFee = fee;
            Changed?.Invoke();
        }

        public void SetVisitPrice(int price)
        {
            price = Clamp(price, 0, MaxPrice);
            if (price == VisitPrice) return;
            VisitPrice = price;
            Changed?.Invoke();
        }

        // ---------------------------------------------------------------- Upgrades

        public bool CanUpgrade(Ledger ledger, out string reason)
        {
            if (IsMaxLevel) { reason = "Maximum level reached"; return false; }
            if (IsUpgrading) { reason = $"Under construction ({UpgradeDaysLeft} days left)"; return false; }
            if (ledger == null) { reason = "No ledger"; return false; }
            if (!ledger.CanAfford(Next.upgradeCost))
            {
                reason = $"Need ${Next.upgradeCost - ledger.Money:N0} more";
                return false;
            }
            reason = null;
            return true;
        }

        public bool TryUpgrade(Ledger ledger)
        {
            if (!CanUpgrade(ledger, out _)) return false;
            var next = Next;
            if (!ledger.TrySpend(next.upgradeCost, $"Upgrade {DisplayName} to {next.title}", FinanceCategory.Construction)) return false;

            if (next.constructionDays <= 0) CompleteUpgrade();
            else UpgradeDaysLeft = next.constructionDays;
            Changed?.Invoke();
            return true;
        }

        void CompleteUpgrade()
        {
            UpgradeDaysLeft = 0;
            Level++;
            LevelCompleted?.Invoke(Level);
        }

        // ---------------------------------------------------------------- Equipment

        /// <summary>Level and money rules for buying (ignores where it goes; space is checked on placement).</summary>
        public bool CanBuy(EquipmentDefinition def, Ledger ledger, out string reason, int colorIndex = 0)
        {
            if (def == null) { reason = "No item"; return false; }
            if (Level < def.minHallLevel) { reason = $"Requires hall level {def.minHallLevel}"; return false; }
            int price = def.PriceFor(colorIndex);
            if (ledger == null || !ledger.CanAfford(price))
            {
                reason = $"Need ${price - (ledger?.Money ?? 0):N0} more";
                return false;
            }
            reason = null;
            return true;
        }

        public bool TryBuy(EquipmentDefinition def, int x, int y, int rotation, Ledger ledger, out PlacedItem item, out string reason, int colorIndex = 0)
        {
            item = null;
            if (!CanBuy(def, ledger, out reason, colorIndex)) return false;
            var error = Layout.Check(def, x, y, rotation);
            if (error != PlacementError.None) { reason = HallLayout.Describe(error); return false; }
            if (!ledger.TrySpend(def.PriceFor(colorIndex), $"Bought {def.displayName}", FinanceCategory.Equipment)) { reason = "Not enough money"; return false; }
            Layout.TryPlace(def, x, y, rotation, out item, out _, colorIndex);
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// Buys a row of non-table items (separators). Valid, affordable segments are bought; invalid ones are skipped.
        /// Stops when money runs out. Returns true if at least one was bought.
        /// </summary>
        public bool TryBuyLine(EquipmentDefinition def, IReadOnlyList<UnityEngine.Vector2Int> cells, int rotation, Ledger ledger,
                               out int bought, out int skipped, out string reason, int colorIndex = 0)
        {
            bought = skipped = 0;
            reason = null;
            if (def == null || def.isTable) { reason = "Only separators and furniture can be placed in a line"; return false; }
            if (Level < def.minHallLevel) { reason = $"Requires hall level {def.minHallLevel}"; return false; }
            foreach (var c in cells)
            {
                if (!ledger.CanAfford(def.price)) { reason = "Not enough money for the whole line"; break; }
                if (Layout.Check(def, c.x, c.y, rotation) != PlacementError.None) { skipped++; continue; }
                ledger.TrySpend(def.price, $"Bought {def.displayName}", FinanceCategory.Equipment);
                Layout.TryPlace(def, c.x, c.y, rotation, out _, out _, colorIndex);
                bought++;
            }
            if (bought == 0 && reason == null) reason = "No free spot along that line";
            if (bought > 0) Changed?.Invoke();
            return bought > 0;
        }

        /// <summary>
        /// Repaints a colourable item. A dearer colour costs the price difference; a cheaper one is free (no refund).
        /// </summary>
        public bool TryRecolor(int itemId, int colorIndex, Ledger ledger, out int cost, out string reason)
        {
            cost = 0;
            reason = null;
            var item = Layout.Find(itemId);
            if (item == null || !item.Definition.IsColorable) { reason = "Can't be repainted"; return false; }
            if (colorIndex == item.ColorIndex) { reason = "Already that colour"; return false; }
            cost = Math.Max(0, item.Definition.PriceFor(colorIndex) - item.Definition.PriceFor(item.ColorIndex));
            if (cost > 0 && (ledger == null || !ledger.CanAfford(cost))) { reason = $"Need ${cost - (ledger?.Money ?? 0):N0} more"; return false; }
            if (!Layout.TryRecolor(itemId, colorIndex)) { reason = "Can't be repainted"; cost = 0; return false; }
            if (cost > 0) ledger.TrySpend(cost, $"Repainted {item.Definition.displayName}", FinanceCategory.Equipment);
            Changed?.Invoke();
            return true;
        }

        public bool TryMove(int itemId, int x, int y, int rotation, out string reason)
        {
            if (!Layout.TryMove(itemId, x, y, rotation, out var error)) { reason = HallLayout.Describe(error); return false; }
            reason = null;
            Changed?.Invoke();
            return true;
        }

        // ---------------------------------------------------------------- Court add-ons (BUILD-004)

        /// <summary>Whether <paramref name="addon"/> can go on table <paramref name="itemId"/> (slot free, hall level, money).</summary>
        public bool CanBuyAddon(int itemId, EquipmentDefinition addon, Ledger ledger, out string reason)
        {
            var item = Layout.Find(itemId);
            if (item == null || !item.Definition.isTable) { reason = "Select a table"; return false; }
            if (addon == null || !addon.IsAddon) { reason = "No add-on"; return false; }
            if (item.AddonIn(addon.addonSlot) != null) { reason = $"This table already has a {item.AddonIn(addon.addonSlot).displayName.ToLowerInvariant()}"; return false; }
            if (Level < addon.minHallLevel) { reason = $"Requires hall level {addon.minHallLevel}"; return false; }
            if (ledger == null || !ledger.CanAfford(addon.price)) { reason = $"Need ${addon.price - (ledger?.Money ?? 0):N0} more"; return false; }
            reason = null;
            return true;
        }

        /// <summary>BUILD-004 shop: can this add-on go on at least one table right now (level, money, a free slot)?</summary>
        public bool CanFitAddonSomewhere(EquipmentDefinition addon, Ledger ledger, out string reason)
        {
            if (addon == null || !addon.IsAddon) { reason = "No add-on"; return false; }
            if (Level < addon.minHallLevel) { reason = $"Requires hall level {addon.minHallLevel}"; return false; }
            if (ledger == null || !ledger.CanAfford(addon.price)) { reason = $"Need ${addon.price - (ledger?.Money ?? 0):N0} more"; return false; }
            bool anyTable = false;
            foreach (var item in Layout.Items)
            {
                if (!item.Definition.isTable) continue;
                anyTable = true;
                if (item.AddonIn(addon.addonSlot) == null) { reason = null; return true; }
            }
            reason = anyTable ? $"Every table already has a {addon.displayName.ToLowerInvariant()}" : "Buy a table first";
            return false;
        }

        public bool TryBuyAddon(int itemId, EquipmentDefinition addon, Ledger ledger, out string reason)
        {
            if (!CanBuyAddon(itemId, addon, ledger, out reason)) return false;
            if (!Layout.TrySetAddon(itemId, addon)) { reason = "Doesn't fit this table"; return false; }
            ledger.TrySpend(addon.price, $"Bought {addon.displayName}", FinanceCategory.Equipment);
            Changed?.Invoke();
            return true;
        }

        /// <summary>Takes an add-on off a table for its refund value.</summary>
        public bool TrySellAddon(int itemId, AddonSlot slot, Ledger ledger, out int refund)
        {
            refund = 0;
            if (!Layout.TryRemoveAddon(itemId, slot, out var addon)) return false;
            refund = addon.SellValue;
            ledger.Add(refund, $"Sold {addon.displayName}", FinanceCategory.Sales);
            Changed?.Invoke();
            return true;
        }

        /// <summary>Sells an item for its refund value. Members above the new capacity leave at once.</summary>
        public bool TrySell(int itemId, Ledger ledger, out int refund)
        {
            refund = 0;
            if (!Layout.Remove(itemId, out var item)) return false;
            refund = item.Definition.SellValueFor(item.ColorIndex) + item.AddonSellValue; // add-ons go with the table
            ledger.Add(refund, item.Addons.Count > 0 ? $"Sold {item.Definition.displayName} with add-ons" : $"Sold {item.Definition.displayName}", FinanceCategory.Sales);
            if (Members > AdmissionLimit) Members = AdmissionLimit; // fewer tables: members above the limit leave
            Changed?.Invoke();
            return true;
        }

        // ---------------------------------------------------------------- Daily tick

        /// <summary>
        /// One in-game day: construction, happiness drift, members leaving / joining, visitors (some sign up),
        /// fees, visit income and upkeep.
        /// </summary>
        internal void AdvanceDay(Ledger ledger)
        {
            if (IsUpgrading)
            {
                UpgradeDaysLeft--;
                if (UpgradeDaysLeft <= 0) CompleteUpgrade();
            }

            var rules = Rules;
            var b = EvaluateHappiness();
            MemberHappiness = Happiness.Drift(MemberHappiness, b.memberTarget, rules);
            VisitorHappiness = Happiness.Drift(VisitorHappiness, b.visitorTarget, rules);

            int cap = Capacity;
            int limit = JoinLimit; // LOC-001: a saturated locality stops joins before the admission limit
            int left = Happiness.Leaves(Members, MemberHappiness, rules);
            Members -= left;
            // HAP-004: even happy members compare prices; a fee well above fair loses a few every day.
            _priceChurnCarry += Members * Happiness.PriceChurnShare(MemberFee, FairMemberFee, rules);
            int priceLeft = Math.Min(Members, (int)Math.Floor(_priceChurnCarry));
            _priceChurnCarry -= priceLeft;
            if (Happiness.PriceChurnShare(MemberFee, FairMemberFee, rules) <= 0f) _priceChurnCarry = 0f;
            Members -= priceLeft;
            left += priceLeft;
            if (Members > MaxAdmission) { left += Members - MaxAdmission; Members = MaxAdmission; } // structural maximum only

            // Joins fill up to the admission limit (may be above optimal); visitors only use places below optimal.
            float priceJoin = Happiness.PriceJoinFactor(MemberFee, FairMemberFee, rules);
            int joined;
            if (priceJoin >= 1f)
            {
                joined = Happiness.Joins(limit - Members, Definition.memberJoinRate * Effects.joinMultiplier, MemberHappiness, rules);
                _priceJoinCarry = 0f;
            }
            else
            {
                // HAP-004: overpriced: few newcomers, counted with a carry (no "at least one a day" refilling the hall).
                _priceJoinCarry += Happiness.JoinsExpected(limit - Members, Definition.memberJoinRate * Effects.joinMultiplier * priceJoin, MemberHappiness, rules);
                joined = Math.Max(0, Math.Min(limit - Members, (int)Math.Floor(_priceJoinCarry)));
                _priceJoinCarry -= joined;
            }
            Members += joined;

            // LOC-001: drop-ins come from the locality's interested people who aren't members yet (a full locality sends none).
            int visitorRoom = PotentialMembers == int.MaxValue ? cap - Members : Math.Min(cap - Members, Math.Max(0, PotentialMembers - Members));
            int visitors = Happiness.Visitors(visitorRoom, Current.visitorDemand * Effects.visitorMultiplier * rules.visitorFill, VisitorHappiness, VisitPrice, FairVisitPrice);
            visitors = Math.Min(visitors, Happiness.VisitorCap(Members, rules)); // HAP-004: drop-ins come where people play
            int converted = Happiness.Conversions(visitors, VisitorHappiness, limit - Members, rules);
            int memberIncome = Members * MemberFee;   // new sign-ups pay from tomorrow; today they paid a visit
            Members += converted;
            int visitIncome = visitors * VisitPrice;

            LastDayJoined = joined + converted;
            LastDayLeft = left;
            LastDayVisitors = visitors;
            LastDayIncome = memberIncome + visitIncome;
            LastDayUpkeep = Current.upkeepPerDay;
            ledger.Add(memberIncome, $"{DisplayName} membership fees", FinanceCategory.MemberFees);
            if (visitIncome != 0) ledger.Add(visitIncome, $"{DisplayName} visitors", FinanceCategory.Visitors);
            ledger.Add(-LastDayUpkeep, $"{DisplayName} upkeep", FinanceCategory.Upkeep);
            if (Tenure == HallTenure.Rented && RentPerDay > 0) ledger.Add(-RentPerDay, $"{DisplayName} rent", FinanceCategory.Rent);
            LastDayMaintenance = WearAndRepair();
            if (LastDayMaintenance != 0) ledger.Add(-LastDayMaintenance, $"{DisplayName} maintenance", FinanceCategory.Maintenance);
            Changed?.Invoke();
        }

        // ---------------------------------------------------------------- Save / load

        public FacilitySaveData ToSaveData()
        {
            var data = new FacilitySaveData
            {
                id = Id,
                level = Level,
                members = Members,
                upgradeDaysLeft = UpgradeDaysLeft,
                lastDayIncome = LastDayIncome,
                lastDayUpkeep = LastDayUpkeep,
                lastDayVisitors = LastDayVisitors,
                lastDayJoined = LastDayJoined,
                lastDayLeft = LastDayLeft,
                lastDayMaintenance = LastDayMaintenance,
                maintenance = MaintenanceOn ? 1 : 0,
                admissionLimit = _admissionLimit,
                memberFee = MemberFee,
                visitPrice = VisitPrice,
                memberHappiness = MemberHappiness,
                visitorHappiness = VisitorHappiness,
                hasLayout = true,
                nextItemId = Layout.NextId,
                localityId = LocalityId,
                hallName = HallName,
                rented = Tenure == HallTenure.Rented,
                rentPerDay = RentPerDay,
                value = Value,
                noticeEndDay = NoticeEndDay,
            };
            foreach (var i in Layout.Items)
            {
                var s = new PlacedItemSaveData { id = i.Id, equipmentId = i.Definition.id, x = i.X, y = i.Y, rotation = i.Rotation, colorIndex = i.ColorIndex, condition = i.Condition };
                if (i.Addons.Count > 0) { s.addons = new List<string>(); foreach (var a in i.Addons) s.addons.Add(a.id); }
                data.items.Add(s);
            }
            return data;
        }

        /// <summary>
        /// Applies saved values, clamped to what the current definition allows. If the save has a layout it
        /// replaces the current one; otherwise (pre-layout saves) the starter layout is kept.
        /// </summary>
        internal void Restore(FacilitySaveData data, Func<string, EquipmentDefinition> equipmentLookup, List<string> warnings)
        {
            Level = Clamp(data.level, 1, Definition.MaxLevel);
            UpgradeDaysLeft = IsMaxLevel ? 0 : Math.Max(0, data.upgradeDaysLeft);
            LastDayIncome = data.lastDayIncome;
            LastDayUpkeep = data.lastDayUpkeep;

            if (data.hasLayout)
            {
                Layout.Clear();
                if (data.items != null)
                {
                    foreach (var s in data.items)
                    {
                        var def = equipmentLookup?.Invoke(s.equipmentId);
                        if (def == null) { warnings.Add($"{Id}: unknown equipment '{s.equipmentId}' skipped."); continue; }
                        if (!Layout.TryRestore(s.id, def, s.x, s.y, s.rotation, s.colorIndex, out var error))
                            warnings.Add($"{Id}: {def.displayName} #{s.id} could not be placed ({error}); skipped.");
                        else if (Layout.Find(s.id) is PlacedItem restored)
                        {
                            restored.Condition = s.condition >= 0f ? Math.Min(100f, s.condition) : 100f; // pre-v6: new
                            if (s.addons != null)
                                foreach (var addonId in s.addons)
                                {
                                    var a = equipmentLookup?.Invoke(addonId);
                                    if (a == null || !Layout.TrySetAddon(s.id, a)) warnings.Add($"{Id}: add-on '{addonId}' on #{s.id} skipped.");
                                }
                        }
                    }
                }
                Layout.EnsureNextId(data.nextItemId);
            }

            _admissionLimit = data.admissionLimit < 0 ? -1 : data.admissionLimit;
            Members = Clamp(data.members, 0, AdmissionLimit);
            // Pre-v4 saves have no prices / happiness (-1): start at fair prices and the default happiness.
            MemberFee = data.memberFee >= 0 ? Clamp(data.memberFee, 0, MaxPrice) : FairMemberFee;
            VisitPrice = data.visitPrice >= 0 ? Clamp(data.visitPrice, 0, MaxPrice) : FairVisitPrice;
            MemberHappiness = data.memberHappiness >= 0f ? Math.Min(100f, data.memberHappiness) : Rules.startHappiness;
            VisitorHappiness = data.visitorHappiness >= 0f ? Math.Min(100f, data.visitorHappiness) : Rules.startHappiness;
            LastDayVisitors = Math.Max(0, data.lastDayVisitors);
            LastDayJoined = Math.Max(0, data.lastDayJoined);
            LastDayLeft = Math.Max(0, data.lastDayLeft);
            LastDayMaintenance = Math.Max(0, data.lastDayMaintenance);
            MaintenanceOn = data.maintenance != 0; // -1 (pre-v6) or 1 = on
            LocalityId = string.IsNullOrEmpty(data.localityId) ? "home" : data.localityId; // pre-v9: the home hall
            HallName = string.IsNullOrEmpty(data.hallName) ? null : data.hallName;
            Tenure = data.rented ? HallTenure.Rented : HallTenure.Owned;
            RentPerDay = Math.Max(0, data.rentPerDay);
            Value = Math.Max(0, data.value);
            NoticeEndDay = data.noticeEndDay;
            Changed?.Invoke();
        }

        static int RoundPrice(float v) => (int)Math.Round(v, MidpointRounding.AwayFromZero);
        static int Clamp(int v, int min, int max) => v < min ? min : v > max ? max : v;
    }
}
