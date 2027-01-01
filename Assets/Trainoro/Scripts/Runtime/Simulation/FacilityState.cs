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

    public sealed partial class FacilityState
    {
        /// <summary>Stable save id. Never change it once players have saves.</summary>
        public string Id { get; }
        public FacilityDefinition Definition { get; }
        public HallLayout Layout { get; }

        public int Level { get; private set; }
        /// <summary>All members (SYS-001: the sum of the three types). Setting it trims types evenly or adds regulars.</summary>
        public int Members
        {
            get => _mix[0] + _mix[1] + _mix[2];
            private set => SetMemberTotal(value);
        }
        public int UpgradeDaysLeft { get; private set; }
        public int LastDayIncome { get; private set; }
        public int LastDayUpkeep { get; private set; }
        public int LastDayVisitors { get; private set; }
        public int LastDayJoined { get; private set; }
        public int LastDayLeft { get; private set; }
        /// <summary>Maintenance staff wages paid on the last day (MAINT-001).</summary>
        public int LastDayMaintenance { get; private set; }

        /// <summary>Daily membership fee set by the player.</summary>
        public int MemberFee { get; private set; }
        /// <summary>Price per drop-in visit set by the player.</summary>
        public int VisitPrice { get; private set; }
        public float MemberHappiness { get; private set; }
        public float VisitorHappiness { get; private set; }

        public const int MaxPrice = 100;

        // ---------------------------------------------------------------- Locality & tenure (LOC-001)

        /// <summary>LOC-001 phase B: size class (the first hall is Medium) and its upkeep factor.</summary>
        public HallSize Size { get; private set; } = HallSize.Medium;
        public float UpkeepFactor { get; private set; } = 1f;
        /// <summary>Daily upkeep of the current level for this hall's size.</summary>
        public int UpkeepPerDay => UpkeepFor(Current);
        /// <summary>ROOM-001: upkeep of the rooms beyond what the hall's upkeep includes (0 without a plot).</summary>
        public int RoomUpkeep => (Rooms != null ? Rooms.Upkeep : 0) + (HallRooms != null ? HallRooms.Upkeep : 0) + CafeUpkeep + ItemUpkeep;
        /// <summary>Hall + rooms upkeep per day.</summary>
        public int TotalUpkeepPerDay => UpkeepPerDay + RoomUpkeep;
        public int UpkeepFor(FacilityLevel level) => level == null ? 0 : (int)Math.Round(level.upkeepPerDay * UpkeepFactor);

        public void SetSize(HallSize size, float upkeepFactor)
        {
            Size = size;
            UpkeepFactor = Math.Max(0f, upkeepFactor);
        }

        internal static HallSize ParseSize(string s) =>
            !string.IsNullOrEmpty(s) && Enum.TryParse(s, out HallSize size) ? size : HallSize.Medium;

        /// <summary>Locality the hall stands in (home for the club's first hall).</summary>
        public string LocalityId { get; internal set; } = "home";
        /// <summary>Player-facing hall name ("Riverside Hall"); the definition's name when not set.</summary>
        public string HallName { get; internal set; }
        public HallTenure Tenure { get; internal set; } = HallTenure.Owned;
        /// <summary>Daily rent of a rented hall (0 when owned).</summary>
        public int RentPerDay { get; internal set; }
        /// <summary>Purchase price of an owned hall (0 for the first hall: it was free).</summary>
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
        public RoomSettings RoomRules => Definition.rooms ?? (Definition.rooms = new RoomSettings());
        public HappinessSettings HappinessRules => Rules;
        public MaintenanceSettings Upkeep => Definition.maintenance ?? (Definition.maintenance = new MaintenanceSettings());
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
        /// <summary>ROOM-003: lockers of the locker banks standing on the hall floor.</summary>
        public int HallLockers
        {
            get { int n = 0; foreach (var i in Layout.Items) if (i.Definition.roomRole == RoomRole.Locker) n += Math.Max(0, i.Definition.roomUnits); return n; }
        }

        /// <summary>Σ waiting places of benches, lounges… (covers overflow).</summary>
        public int WaitingPlaces
        {
            get { int n = 0; foreach (var lay in TrainingGrids()) foreach (var i in lay.Items) n += i.Definition.waitingPlaces; return n; }
        }

        /// <summary>BUILD-010: the grids members train on: the hall floor, then each training room's furniture.</summary>
        public IEnumerable<HallLayout> TrainingGrids()
        {
            yield return Layout;
            foreach (var lay in RoomLayouts)
                foreach (var r in lay.TrainingRooms()) yield return r.Furniture;
        }

        /// <summary>BUILD-010: every table members train at (hall floor and training rooms).</summary>
        public IEnumerable<PlacedItem> TrainingTables()
        {
            foreach (var g in TrainingGrids())
                foreach (var i in g.Items) if (i.Definition.isTable) yield return i;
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
        public int Tables { get { int n = 0; foreach (var _ in TrainingTables()) n++; return n; } } // BUILD-010: rooms too

        /// <summary>Σ floor(table capacity factor × level members-per-table).</summary>
        public int Capacity
        {
            get
            {
                int cap = 0;
                foreach (var i in TrainingTables()) if (TablePlayable(i)) cap += CapacityOf(i); // MAINT-006 / SYS-003: broken, no net or no balls: nobody plays
                return cap;
            }
        }

        /// <summary>Capacity-weighted average table quality (1 with no tables).</summary>
        public float AverageTableQuality
        {
            get
            {
                float sum = 0f; int cap = 0;
                foreach (var i in TrainingTables())
                {
                    int c = CapacityOf(i);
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
        public float TrainingQuality => Current.trainingQuality * AverageCourtTraining * (1f + GymBonus) * (1f + StageBonus(ClubStageBenefit.Training));

        /// <summary>Capacity-weighted table quality × (1 + the court's add-on training bonus); 1 with no tables.</summary>
        public float AverageCourtTraining
        {
            get
            {
                float sum = 0f; int cap = 0;
                foreach (var i in TrainingTables())
                {
                    int c = CapacityOf(i);
                    sum += c * i.Definition.quality * (1f + i.TrainingBonus);
                    cap += c;
                }
                return cap > 0 ? sum / cap : 1f;
            }
        }
        /// <summary>Estimate of the hall's own income for one day at today's members and yesterday's visitors.</summary>
        public int IncomePerDay => MemberIncomePerDay + LastDayVisitors * VisitPrice + CafeIncome(Members, LastDayVisitors) + ShopIncome(Members, LastDayVisitors) + ScoreboardSponsor + VipIncomePerDay + StudioPayPerDay;
        /// <summary>The same less upkeep. Wages, head office and rent are not in it: see <see cref="ClubSimulation.RunningDayOf"/>.</summary>
        public int NetPerDay => IncomePerDay - TotalUpkeepPerDay - EstimatedMaintenance;

        // ---------------------------------------------------------------- Wear & maintenance (ECO-001)

        /// <summary>Capacity-weighted condition of the tables (100 with no tables).</summary>
        public float AverageTableCondition
        {
            get
            {
                float sum = 0f; int cap = 0;
                foreach (var i in TrainingTables())
                {
                    int c = CapacityOf(i);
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

        /// <summary>SYS-003: share of full-use wear at today's use (an idle table still ages).</summary>
        float UseShare => Upkeep.idleWearShare + (1f - Upkeep.idleWearShare) * Usage;

        float Usage => Capacity > 0 ? Math.Min(1f, (Members + LastDayVisitors) / (float)Capacity) : 0f;

        /// <summary>Condition points an item loses per day at the current use.</summary>
        public float DailyWear(PlacedItem item)
        {
            var m = Upkeep;
            if (!item.Definition.isTable)
            {
                var role = item.Definition.roomRole; // MAINT-002: furniture and machines wear too
                if (MaintenanceSettings.NeverWears(role)) return 0f;
                return (MaintenanceSettings.IsMachine(role) ? m.machineWearPerDay : m.otherWearPerDay) * StorageWearFactor / Durability(item);
            }
            return m.tableWearAtFullUse * UseShare * StorageWearFactor / Durability(item);
        }

        // Add-ons wear and are repaired with their table (BUILD-004).

        /// <summary>MAINT-003: something in the hall suddenly broke (a machine jammed, a table got damaged).</summary>
        public event Action<PlacedItem> Breakdown;

        /// <summary>MAINT-003: the item that broke down most recently (null: none yet). Not saved.</summary>
        public PlacedItem LastBreakdown { get; private set; }

        /// <summary>
        /// MAINT-003: now and then something breaks: machines most often, then tables, then other furniture. The roll
        /// depends only on the hall and the day (no saved random state).
        /// </summary>
        void RollBreakdown(int day)
        {
            var m = Upkeep;
            if (m.faultChancePerDay <= 0f) return;
            uint h = 2166136261u;
            foreach (char c in Id ?? "") h = (h ^ c) * 16777619u;
            var rng = new SimRandom(h ^ ((uint)day * 2654435761u) ^ 0x5bd1e995u);
            rng.NextUInt();
            if (rng.NextFloat() >= m.faultChancePerDay) return;
            ForceBreakdown(rng.NextFloat(), rng.Range(Math.Min(m.faultCondition.x, m.faultCondition.y), Math.Max(m.faultCondition.x, m.faultCondition.y)));
        }

        /// <summary>MAINT-003: breaks the item picked by <paramref name="pick"/> (0–1, weighted) down to <paramref name="condition"/>.</summary>
        public PlacedItem ForceBreakdown(float pick, float condition)
        {
            float total = 0f;
            foreach (var i in AllItems()) total += BreakdownWeight(i);
            if (total <= 0f) return null;
            float at = Math.Max(0f, Math.Min(0.9999f, pick)) * total;
            foreach (var i in AllItems())
            {
                at -= BreakdownWeight(i);
                if (at > 0f) continue;
                i.Condition = Math.Min(i.Condition, Math.Max(0f, condition));
                LastBreakdown = i;
                Breakdown?.Invoke(i);
                Changed?.Invoke();
                return i;
            }
            return null;
        }

        static float BreakdownWeight(PlacedItem i)
        {
            var role = i.Definition.roomRole;
            if (MaintenanceSettings.NeverWears(role)) return 0f;
            if (MaintenanceSettings.IsMachine(role)) return 3f;
            return i.Definition.isTable ? 2f : 0.5f;
        }

        /// <summary>MAINT-001: maintenance staff hired for this hall (0 in new halls and old saves).</summary>
        public int MaintenanceStaff { get; private set; }

        /// <summary>The most maintenance staff one hall can hire.</summary>
        public int MaxMaintenanceStaff => Math.Max(0, Upkeep.maxStaff);

        /// <summary>MAINT-001: daily wages of the hall's maintenance staff booked here as Maintenance (0 for staff hired
        /// from the market, MAINT-007: the club pays those with the other staff wages).</summary>
        public int EstimatedMaintenance => _crewHired ? 0 : MaintenanceStaff * Math.Max(0, Upkeep.staffWagePerDay);

        /// <summary>Condition points the staff repair per day together.</summary>
        public float StaffRepairPerDay => _crewHired ? _crewRepair : MaintenanceStaff * Math.Max(0f, Upkeep.staffRepairPerDay);

        bool _crewHired;
        float _crewRepair;

        /// <summary>MAINT-007: the hall's maintenance staff are hired from the staff market (set by the club every day and
        /// whenever they change): how many and the condition points their stars repair a day.</summary>
        public void SetMaintenanceCrew(int count, float repairPerDay)
        {
            count = Math.Max(0, count);
            repairPerDay = Math.Max(0f, repairPerDay);
            if (_crewHired && count == MaintenanceStaff && Math.Abs(repairPerDay - _crewRepair) < 1e-4f) return;
            _crewHired = true;
            MaintenanceStaff = count;
            _crewRepair = repairPerDay;
            if (count == 0) { _called.Clear(); _replaceCalls.Clear(); } // KI-152
            Changed?.Invoke();
        }

        /// <summary>MAINT-007: the crew comes from the staff market (not a count set on the hall).</summary>
        public bool MaintenanceCrewHired => _crewHired;

        /// <summary>Condition points all items (hall floor and rooms) lose per day at the current use.</summary>
        public float DailyWearPoints
        {
            get { float sum = 0f; foreach (var i in AllItems()) sum += DailyWear(i); return sum; }
        }

        /// <summary>MAINT-002: every item that wears and can be repaired: the hall floor, then the furniture of every room.</summary>
        public IEnumerable<PlacedItem> AllItems()
        {
            foreach (var i in Layout.Items) yield return i;
            foreach (var lay in RoomLayouts)
                foreach (var r in lay.Rooms)
                    foreach (var i in r.Furniture.Items) yield return i;
        }

        /// <summary>MAINT-002: the room a piece of furniture stands in (null: on the hall floor, or not in this hall).</summary>
        public Room RoomOfItem(PlacedItem item)
        {
            if (item == null) return null;
            foreach (var lay in RoomLayouts)
                foreach (var r in lay.Rooms)
                    foreach (var i in r.Furniture.Items) if (i == item) return r;
            return null;
        }

        /// <summary>MAINT-002: club items that are broken (worn below <see cref="PlacedItem.BrokenBelow"/>) and don't work.</summary>
        public int BrokenItems { get { int n = 0; foreach (var i in AllItems()) if (!i.Definition.isTable && i.Broken) n++; return n; } }

        /// <summary>MAINT-006: tables below <see cref="PlacedItem.BrokenBelow"/>: out of play until repaired.</summary>
        public int BrokenTables { get { int n = 0; foreach (var i in TrainingTables()) if (i.Broken || i.Net <= 0f) n++; return n; } } // SYS-003: no net counts too

        /// <summary>Hires (+) or lets go (−) maintenance staff, between 0 and <see cref="MaxMaintenanceStaff"/>.</summary>
        public void SetMaintenanceStaff(int count)
        {
            count = Clamp(count, 0, MaxMaintenanceStaff);
            if (count == MaintenanceStaff && !_crewHired) return;
            _crewHired = false;
            MaintenanceStaff = count;
            if (count == 0) { _called.Clear(); _replaceCalls.Clear(); }
            Changed?.Invoke();
        }

        readonly List<PlacedItem> _called = new List<PlacedItem>();

        /// <summary>Items the manager called the staff to (repaired first). Not saved.</summary>
        public IReadOnlyList<PlacedItem> CalledItems => _called;

        bool Holds(PlacedItem item)
        {
            if (item == null) return false;
            foreach (var i in AllItems()) if (i == item) return true;
            return false;
        }

        // ---------------------------------------------------------------- MAINT-009: fix or replace, by the manager or the staff

        /// <summary>MAINT-009: worn enough to offer fixing or replacing.</summary>
        public bool NeedsWork(PlacedItem i) => i != null && i.Condition < Upkeep.managerFixBelow;

        /// <summary>MAINT-009: work on it would help: a repair, or an overhaul when it is as good as its age allows.</summary>
        public bool CanRestore(PlacedItem i) =>
            NeedsWork(i) && (i.Condition < MaxConditionOf(i) - 0.5f || (Upkeep.overhaulDaysPerPoint > 0f && Ageing(i)));

        /// <summary>
        /// MAINT-009: spends up to <paramref name="points"/> of work on one item: repairs it, and when it is as good as its
        /// age allows, overhauls it (the same days of age per point as the staff's overhauls) so it can be repaired further.
        /// Returns the points used.
        /// </summary>
        float Restore(PlacedItem i, float points)
        {
            float perPoint = Math.Max(0f, Upkeep.overhaulDaysPerPoint), used = 0f;
            float life = LifeDaysOf(i), start = life * Math.Max(0f, Math.Min(0.99f, Upkeep.ageingStartsAt));
            while (points - used > 1e-4f && i.Condition < 100f)
            {
                float left = points - used, room = MaxConditionOf(i) - i.Condition;
                if (room > 1e-3f)
                {
                    float p = Math.Min(left, room);
                    i.Condition = Math.Min(100f, i.Condition + p);
                    used += p;
                    continue;
                }
                if (perPoint <= 0f || i.Age <= start) break;
                if (i.Age > life) i.Age = life; // days past its life cost nothing extra: it was at its worst already
                float step = Math.Min(Math.Min(left, 0.25f), (i.Age - start) / perPoint);
                i.Age = step * perPoint >= i.Age - start - 1e-3f ? start : i.Age - step * perPoint;
                used += step;
            }
            return used;
        }

        /// <summary>MAINT-009: items the staff were told to replace, with the day changes they have waited. Not saved.</summary>
        readonly Dictionary<PlacedItem, int> _replaceCalls = new Dictionary<PlacedItem, int>();
        /// <summary>MAINT-009: day changes after which a replacement is done even if no worker was seen doing it (another hall is shown).</summary>
        const int ReplaceLatestAfterDays = 3;
        float _staffWorkToday;

        public bool IsReplaceCalled(PlacedItem item) => item != null && _replaceCalls.ContainsKey(item);

        /// <summary>MAINT-009: tells the staff to replace this item with a new one (paid when it is done). False with no staff.</summary>
        public bool CallStaffToReplace(PlacedItem item)
        {
            if (MaintenanceStaff <= 0 || !Holds(item)) return false;
            _called.Remove(item);
            if (!_replaceCalls.ContainsKey(item)) _replaceCalls.Add(item, 0);
            StaffCalled?.Invoke(item);
            Changed?.Invoke();
            return true;
        }

        /// <summary>MAINT-009: a worker finished replacing. False with a reason (no money), or null when it was no longer asked for.</summary>
        public bool TryStaffReplace(PlacedItem item, Ledger ledger, out string reason)
        {
            reason = null;
            return item != null && _replaceCalls.Remove(item) && TryReplace(item, ledger, out reason);
        }

        /// <summary>MAINT-009: a worker finished a job they were called to: that work counts now, out of the staff's repair
        /// points for the day (not extra). Returns the points used (0: none left today, it stays first for tomorrow).</summary>
        public float StaffRepairNow(PlacedItem item)
        {
            if (MaintenanceStaff <= 0 || !Holds(item)) return 0f;
            float points = Restore(item, Math.Min(Upkeep.managerFixPoints, StaffRepairPerDay - _staffWorkToday));
            if (points <= 0f) return 0f;
            _staffWorkToday += points;
            _called.Remove(item);
            Changed?.Invoke();
            return points;
        }

        void ReplaceWaiting(Ledger ledger)
        {
            if (_replaceCalls.Count == 0) return;
            foreach (var i in new List<PlacedItem>(_replaceCalls.Keys))
                if (!Holds(i)) _replaceCalls.Remove(i);
                else if (++_replaceCalls[i] >= ReplaceLatestAfterDays && ledger.CanAfford(ReplaceCost(i))) TryStaffReplace(i, ledger, out _); // KI-152: no money yet: the call waits
        }

        bool Worn(PlacedItem i) => i.Condition < MaxConditionOf(i) - 0.001f;

        /// <summary>MAINT-001: asks the staff to repair this item first. False with no staff or nothing to repair.</summary>
        public bool CallStaff(PlacedItem item)
        {
            if (MaintenanceStaff <= 0 || !Holds(item) || !(Worn(item) || CanRestore(item))) return false;
            _replaceCalls.Remove(item);
            if (!_called.Contains(item)) _called.Add(item);
            StaffCalled?.Invoke(item);
            Changed?.Invoke();
            return true;
        }

        /// <summary>MAINT-001: the manager called the staff to this item (the crew sends a worker at once).</summary>
        public event Action<PlacedItem> StaffCalled;

        public bool IsCalled(PlacedItem item) => item != null && (_called.Contains(item) || IsReplaceCalled(item));

        /// <summary>
        /// MAINT-001: the order the staff repair in: called items first, then tables near or below 50 % (MAINT-011), then
        /// the most worn. Only worn items.
        /// </summary>
        public List<PlacedItem> RepairOrder()
        {
            var list = new List<PlacedItem>();
            foreach (var c in _called) if (Holds(c) && (Worn(c) || CanRestore(c))) list.Add(c);
            var rest = new List<PlacedItem>();
            foreach (var i in AllItems()) if (Worn(i) && !list.Contains(i)) rest.Add(i);
            bool keepUp = StaffKeepUp;
            rest.Sort((a, b) => CompareJobs(a, b, keepUp)); // MAINT-011
            list.AddRange(rest);
            return list;
        }

        /// <summary>Wear every item, then the staff repair in <see cref="RepairOrder"/>; returns their wages.</summary>
        int WearAndRepair()
        {
            foreach (var i in AllItems())
            {
                if (MaintenanceSettings.NeverWears(i.Definition.roomRole) && !i.Definition.isTable) continue;
                i.Age += 1f; // SYS-003: older, and a little less repairable
                i.Condition = Math.Max(0f, Math.Min(MaxConditionOf(i), i.Condition - DailyWear(i)));
            }
            float budget = Math.Max(0f, StaffRepairPerDay - _staffWorkToday); // MAINT-009: less the called jobs done today
            _staffWorkToday = 0f;
            var order = RepairOrder();
            foreach (var i in order) if (budget > 0f && _called.Contains(i)) budget -= Restore(i, budget); // MAINT-009: overhauled too
            float tableDays = Overhaul(budget * TableOverhaulShare, true); // MAINT-011: a little of it keeps the tables repairable
            budget -= tableDays / Math.Max(1e-3f, Upkeep.overhaulDaysPerPoint);
            foreach (var i in order) // MAINT-011: first every table to working order, then each job to the end
            {
                if (JobGroup(i) == 2 || _called.Contains(i)) continue;
                float points = Math.Max(0f, Math.Min(budget, Math.Min(MaxConditionOf(i), TableReopenAt) - i.Condition));
                i.Condition += points;
                budget -= points;
            }
            foreach (var i in order)
            {
                if (budget <= 0f) break;
                if (_called.Contains(i)) continue;
                float points = Math.Max(0f, Math.Min(budget, MaxConditionOf(i) - i.Condition));
                i.Condition += points;
                budget -= points;
            }
            _called.RemoveAll(c => !Holds(c) || !(Worn(c) || CanRestore(c)));
            LastDayOverhaulDays = tableDays + Overhaul(budget, false);
            return EstimatedMaintenance;
        }

        /// <summary>MAINT-007: days of age the staff's overhauls took off the hall's items yesterday.</summary>
        public float LastDayOverhaulDays { get; private set; }

        /// <summary>
        /// MAINT-007: repair points the staff have left after the day's repairs go into overhauls: each takes
        /// <see cref="MaintenanceSettings.overhaulDaysPerPoint"/> days of age off an ageing item (the one that can be repaired
        /// least first), back to where ageing starts. So enough staff keep everything repairable to 100 %; too few, and old
        /// items still wear out (replace them).
        /// </summary>
        float Overhaul(float points, bool tablesOnly)
        {
            float perPoint = Math.Max(0f, Upkeep.overhaulDaysPerPoint);
            if (points <= 0f || perPoint <= 0f) return 0f;
            var old = new List<PlacedItem>();
            foreach (var i in AllItems()) if (Ageing(i) && (!tablesOnly || i.Definition.isTable)) old.Add(i);
            old.Sort((a, b) => MaxConditionOf(a).CompareTo(MaxConditionOf(b)));
            float days = points * perPoint, done = 0f;
            foreach (var i in old)
            {
                if (days <= 0f) break;
                float start = LifeDaysOf(i) * Math.Max(0f, Math.Min(0.99f, Upkeep.ageingStartsAt));
                i.Age = Math.Min(i.Age, LifeDaysOf(i)); // days past its life cost nothing extra (as in Restore)
                float back = Math.Min(days, Math.Max(0f, i.Age - start));
                i.Age -= back;
                days -= back; done += back;
            }
            return done;
        }


        // ---------------------------------------------------------------- Durability, ageing, supplies (SYS-003)

        static float Durability(PlacedItem i) => Math.Max(0.1f, i.Definition.durability > 0f ? i.Definition.durability : 1f);

        /// <summary>SYS-003: days the item lasts before it is worn out: its own life (or the default for its kind) × durability.</summary>
        public float LifeDaysOf(PlacedItem i)
        {
            var m = Upkeep;
            float life = i.Definition.lifeDays > 0f ? i.Definition.lifeDays
                : i.Definition.isTable ? m.tableLifeDays
                : MaintenanceSettings.IsMachine(i.Definition.roomRole) ? m.machineLifeDays : m.otherLifeDays;
            return Math.Max(1f, life * Durability(i));
        }

        /// <summary>SYS-003: the most a repair can bring it back to: 100 until <see cref="MaintenanceSettings.ageingStartsAt"/>
        /// of its life, then down to <see cref="MaintenanceSettings.endOfLifeMax"/> at the end of its life (and no lower).</summary>
        public float MaxConditionOf(PlacedItem i)
        {
            if (i == null) return 100f;
            if (MaintenanceSettings.NeverWears(i.Definition.roomRole) && !i.Definition.isTable) return 100f;
            var m = Upkeep;
            float life = LifeDaysOf(i), start = life * Math.Max(0f, Math.Min(0.99f, m.ageingStartsAt));
            if (i.Age <= start) return 100f;
            float k = Math.Min(1f, (i.Age - start) / (life - start));
            return 100f - k * (100f - Math.Max(0f, Math.Min(100f, m.endOfLifeMax)));
        }

        /// <summary>SYS-003: too old to be repaired to working order: only a replacement helps.</summary>
        public bool WornOut(PlacedItem i) => i != null && MaxConditionOf(i) < PlacedItem.BrokenBelow;

        /// <summary>SYS-003: getting old (can't be repaired to 100 % any more).</summary>
        public bool Ageing(PlacedItem i) => i != null && MaxConditionOf(i) < 99.5f;

        /// <summary>SYS-003: what a replacement costs: a new one (same colour) less what the old one sells for, so it
        /// is never dearer than selling it and buying again.</summary>
        public int ReplaceCost(PlacedItem i) =>
            i == null ? 0 : Math.Max(0, i.Definition.PriceFor(i.ColorIndex) - i.Definition.SellValueFor(i.ColorIndex));

        /// <summary>SYS-003: a new one of the same in the same place: new condition, age 0, a new net.</summary>
        public bool TryReplace(PlacedItem item, Ledger ledger, out string reason)
        {
            reason = null;
            if (item == null || !Holds(item)) { reason = "Nothing to replace here."; return false; }
            int cost = ReplaceCost(item);
            if (ledger == null || !ledger.TrySpend(cost, $"{DisplayName}: new {item.Definition.displayName.ToLowerInvariant()}", FinanceCategory.Maintenance, Id)) // not building: kept out of EDIT HALL undo
            { reason = $"A new {item.Definition.displayName.ToLowerInvariant()} costs ${cost:N0}."; return false; }
            item.Condition = 100f; item.Age = 0f; item.Net = 100f;
            _called.Remove(item);
            _replaceCalls.Remove(item);
            Changed?.Invoke();
            return true;
        }

        /// <summary>SYS-003: items too old to repair (replace them).</summary>
        public int WornOutItems { get { int n = 0; foreach (var i in AllItems()) if (WornOut(i)) n++; return n; } }

        /// <summary>SYS-003: balls in stock in this hall.</summary>
        public int Balls { get; private set; }

        /// <summary>SYS-003: spare nets in stock.</summary>
        public int Nets { get; private set; }

        /// <summary>SYS-003: buy a box of balls / a net by itself when running low (on by default).</summary>
        public bool AutoRestock { get; private set; } = true;

        float _ballCarry;

        /// <summary>SYS-003: balls the tables use up per day at today's use (about).</summary>
        public float BallsPerDay
        {
            get { float n = 0f; foreach (var i in TrainingTables()) if (!i.Broken && i.Net > 0f) n += Upkeep.ballsPerTablePerDay * i.Definition.capacityFactor * UseShare; return n; }
        }

        /// <summary>SYS-003: tables whose net is worn through, with no spare to fit.</summary>
        public int TablesWithoutNet { get { int n = 0; foreach (var i in TrainingTables()) if (i.Net <= 0f) n++; return n; } }

        /// <summary>SYS-003: nobody plays without balls (a hall with tables and an empty ball box).</summary>
        public bool OutOfBalls => Balls <= 0 && Tables > 0;

        /// <summary>MAINT-006 / SYS-003: a table people can play on: working, with a net, and balls in the hall.</summary>
        public bool TablePlayable(PlacedItem i) => i != null && !i.Broken && i.Net > 0f && Balls > 0;

        public void SetAutoRestock(bool on)
        {
            if (AutoRestock == on) return;
            AutoRestock = on;
            Changed?.Invoke();
        }

        /// <summary>SYS-003: buys a box of balls (<paramref name="nets"/> false) or a spare net. Allowed in debt (KI-146): without them nobody plays or pays.</summary>
        public bool TryBuySupplies(bool nets, Ledger ledger, out string reason)
        {
            var m = Upkeep;
            int cost = nets ? m.netPrice : m.ballBoxPrice;
            reason = null;
            if (ledger == null)
            { reason = nets ? $"A net costs ${cost:N0}." : $"A box of balls costs ${cost:N0}."; return false; }
            ledger.Add(-cost, nets ? $"{DisplayName}: table net" : $"{DisplayName}: box of {m.ballBox} balls", FinanceCategory.Maintenance, Id);
            if (nets) Nets++; else Balls += Math.Max(1, m.ballBox);
            if (nets) FitSpareNets();
            Changed?.Invoke();
            return true;
        }

        /// <summary>SYS-003: tables with a worn-through net get a spare from stock.</summary>
        void FitSpareNets()
        {
            foreach (var i in TrainingTables())
            {
                if (i.Net > 0f || Nets <= 0) continue;
                Nets--; i.Net = 100f;
            }
        }

        /// <summary>SYS-003: the day's balls and net wear; auto-restock buys what runs out.</summary>
        void UseSupplies(Ledger ledger)
        {
            var m = Upkeep;
            _ballCarry += BallsPerDay;
            int used = (int)Math.Floor(_ballCarry);
            _ballCarry -= used;
            Balls = Math.Max(0, Balls - used);
            float netWear = 100f / Math.Max(1f, m.netLifeDays) * UseShare;
            foreach (var i in TrainingTables())
                if (!i.Broken && i.Net > 0f) i.Net = Math.Max(0f, i.Net - netWear / Durability(i));
            if (AutoRestock && ledger != null)
            {
                for (int k = 0; k < 4 && Balls < m.restockBelowBalls; k++) // a few boxes at most in one day
                    if (!TryBuySupplies(false, ledger, out _)) break;
                int needed = 0;
                foreach (var i in TrainingTables()) if (i.Net <= 0f) needed++;
                for (int k = Nets; k < needed; k++) if (!TryBuySupplies(true, ledger, out _)) break;
            }
            FitSpareNets();
        }

        /// <summary>Current factor scores and happiness targets (computed on demand).</summary>
        public HappinessBreakdown EvaluateHappiness()
        {
            var b = Happiness.Evaluate(TrainingGrids(), TableCapacity, Rules); // BUILD-010: training rooms too
            Happiness.ApplyPrices(ref b, MemberFee, FairMemberFee, VisitPrice, FairVisitPrice, Rules);
            Happiness.ApplyCoaching(ref b, Effects.coachingBonus);
            Happiness.ApplyCondition(ref b, AverageTableCondition, Rules);
            Happiness.ApplyBroken(ref b, BrokenTables, BrokenItems, Rules); // MAINT-006
            Happiness.ApplyCrowding(ref b, Members, Capacity, WaitingPlaces, Crowd);
            if (Rooms != null)
            {
                Happiness.ApplyRooms(ref b, Members, HasWorkingRoom(RoomType.Changing), RoomCapacity(RoomType.Changing), RoomRules, HallLockers);
                Happiness.ApplyRoomBonuses(ref b, Members, HasWorkingRoom(RoomType.Cafe), Showers, RoomRules); // ROOM-006
            }
            Happiness.ApplyItemBonuses(ref b, WorkingItems(RoomRole.LoungeSeat), WorkingItems(RoomRole.WaterCooler), CafeTv, RoomRules, VenueTrophies); // ROOM-007, ROOM-001 step 6
            Happiness.ApplyShopItems(ref b, SpeedDisplayPoints, ChampionsPoints); // SHOP-001
            Happiness.ApplyLook(ref b, LookBonus); // DECOR-001
            Happiness.ApplyCleaning(ref b, Effects.cleanCapacity, Effects.cleanHappiness, Members + LastDayVisitors); // SYS-002
            Happiness.ApplyManagerBoost(ref b, ManagerBoost, Rules); // CAM-003 / CAM-004
            Happiness.ApplyInterruptions(ref b, Interruptions, Rules); // ANIM-004
            return b;
        }

        /// <summary>
        /// CAM-003 / CAM-004: happiness target points from the manager talking to people and coaching games in walk
        /// mode. Fades a little every day. Not saved.
        /// </summary>
        public float ManagerBoost { get; private set; }

        /// <summary>Adds to <see cref="ManagerBoost"/> (capped); returns the new boost.</summary>
        public float AddManagerBoost(float points)
        {
            ManagerBoost = Math.Min(Math.Max(0f, Rules.managerBoostMax), ManagerBoost + Math.Max(0f, points));
            return ManagerBoost;
        }

        /// <summary>TECH-005: a wrong answer to a player costs some of the boost (not below 0); returns the new boost.</summary>
        public float LowerManagerBoost(float points)
        {
            ManagerBoost = Math.Max(0f, ManagerBoost - Math.Max(0f, points));
            return ManagerBoost;
        }

        /// <summary>CAM-003: the manager talked to a member or visitor (counted once per person per visit by the caller).</summary>
        public float RegisterManagerChat() => AddManagerBoost(Rules.managerChatHappiness);

        /// <summary>CAM-004: the manager coached one game at a table.</summary>
        public float RegisterManagerCoaching() => AddManagerBoost(Rules.managerCoachHappiness);

        /// <summary>The most <see cref="ManagerBoost"/> can be.</summary>
        public float ManagerBoostMax => Rules.managerBoostMax;

        /// <summary>ANIM-004: happiness target points lost to games interrupted by people in the ball's way; fades daily.</summary>
        public float Interruptions { get; private set; }

        /// <summary>ANIM-004: a rally or drill was interrupted (someone stood in the ball's way).</summary>
        public void RegisterInterruption()
        {
            Interruptions = Math.Min(Math.Max(0f, Rules.interruptionPenaltyMax), Interruptions + Math.Max(0f, Rules.interruptionPenalty));
            Changed?.Invoke();
        }

        /// <summary>CAM-004: condition points the manager repaired today (walk mode). Not saved; reset each day.</summary>
        public float ManagerRepairToday { get; private set; }

        /// <summary>CAM-004: worn enough for the manager to repair, and today's repair allowance isn't used up.</summary>
        public bool ManagerCanRepair(PlacedItem item) =>
            CanRestore(item) && ManagerRepairToday < Upkeep.managerFixMaxPerDay; // MAINT-009: old items are overhauled

        /// <summary>CAM-004: free repair by the manager (capped per day). Returns the points restored.</summary>
        public float ManagerRepair(PlacedItem item)
        {
            if (!ManagerCanRepair(item) || !Holds(item)) return 0f;
            var m = Upkeep;
            float points = Restore(item, Math.Min(m.managerFixPoints, m.managerFixMaxPerDay - ManagerRepairToday));
            ManagerRepairToday += points;
            return points;
        }




        /// <summary>The biggest cause of lost member happiness and what to do (None when nothing stands out).</summary>
        public HappinessProblem DiagnoseMembers() => ProblemOf(EvaluateHappiness());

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

        /// <summary>A placed table's capacity; 0 when it has no play space left (walls or a room built across it).</summary>
        public int CapacityOf(PlacedItem i) => i.Definition.HasPlayZone && i.Space == SpaceTier.None ? 0 : TableCapacity(i.Definition);

        public int TableCapacity(EquipmentDefinition def) =>
            def != null && def.isTable ? (int)Math.Floor(def.capacityFactor * Current.membersPerTable + 1e-4) : 0;
        public string DisplayName => string.IsNullOrEmpty(HallName) ? Definition.facilityName : HallName;

        /// <summary>Raised whenever level, members, layout or upgrade state changes.</summary>
        public event Action Changed;

        /// <summary>ROOM-008: several changes that belong together are being made (a ready-made room): the undo history
        /// waits until they are all done, so they become one step.</summary>
        public bool Batching => _batch > 0;
        int _batch;
        public void BeginBatch() => _batch++;
        public void EndBatch() { if (_batch > 0) _batch--; }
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
            Balls = Math.Max(0, Upkeep.startBalls); Nets = Math.Max(0, Upkeep.startNets); // SYS-003
            Members = Clamp(startMembers, 0, Capacity);
            MemberFee = FairMemberFee;
            // (admission limit follows optimal by default)
            VisitPrice = FairVisitPrice;
            MemberHappiness = VisitorHappiness = Rules.startHappiness;
            _typeHappiness[0] = _typeHappiness[2] = Rules.startHappiness; // SYS-001
        }

        // ---------------------------------------------------------------- Prices

        /// <summary>ECO-002: the member fee and visit price follow the fair price every day, until the manager sets one.</summary>
        public bool AutoPrices { get; private set; } = true;

        public void SetAutoPrices(bool on)
        {
            if (on == AutoPrices) return;
            AutoPrices = on;
            FollowFairPrices();
            Changed?.Invoke();
        }

        void FollowFairPrices()
        {
            if (!AutoPrices) return;
            MemberFee = Clamp(FairMemberFee, 0, MaxPrice);
            VisitPrice = Clamp(FairVisitPrice, 0, MaxPrice);
        }

        public void SetMemberFee(int fee)
        {
            fee = Clamp(fee, 0, MaxPrice);
            if (fee == MemberFee && !AutoPrices) return;
            AutoPrices = false; // the manager's own price stays
            MemberFee = fee;
            Changed?.Invoke();
        }

        public void SetVisitPrice(int price)
        {
            price = Clamp(price, 0, MaxPrice);
            if (price == VisitPrice && !AutoPrices) return;
            AutoPrices = false;
            VisitPrice = price;
            Changed?.Invoke();
        }

        // ---------------------------------------------------------------- Upgrades

        public bool CanUpgrade(Ledger ledger, out string reason)
        {
            if (IsMaxLevel) { reason = "Maximum level reached"; return false; }
            if (IsUpgrading) { reason = $"Under construction ({UpgradeDaysLeft} days left)"; return false; }
            if (ledger == null) { reason = "No ledger"; return false; }
            if (!ledger.CanAfford(UpgradeLeftToPay))
            {
                reason = $"Need ${UpgradeLeftToPay - ledger.Money:N0} more";
                return false;
            }
            reason = null;
            return true;
        }

        /// <summary>Pays all that is left (ECO-007: of an upgrade in stages) and starts the building work.</summary>
        public bool TryUpgrade(Ledger ledger)
        {
            if (!CanUpgrade(ledger, out _)) return false;
            var next = Next;
            if (!ledger.TrySpend(UpgradeLeftToPay, $"Upgrade {DisplayName} to {next.title}", FinanceCategory.Construction, Id)) return false;

            if (next.constructionDays <= 0) CompleteUpgrade();
            else UpgradeDaysLeft = next.constructionDays;
            _stagesPaid = 0; // while it is built, all of them count
            StagePaid?.Invoke();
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
            if (def.onWall) { reason = "Hangs on a wall: put it in a room"; return false; } // BUILD-010: everything else may stand here
            if (!Sells(def.unlockStep, def.crownOnly, out reason)) return false; // SHOP-001, REGION-001
            int price = def.PriceFor(colorIndex);
            if (ledger == null || !ledger.CanAfford(price))
            {
                reason = $"Need ${price - (ledger?.Money ?? 0):N0} more";
                return false;
            }
            reason = null;
            return true;
        }

        /// <summary>
        /// DR-045: can the SHOP sell this room item at all (hall level, money)? Where it goes (a room, or the hall floor if it
        /// may stand there) is checked when it is placed.
        /// </summary>
        public bool CanBuyRoomItem(EquipmentDefinition def, Ledger ledger, out string reason)
        {
            if (def == null || def.IsAddon) { reason = "Not an item for a room"; return false; } // BUILD-010: any other item
            if (!Sells(def.unlockStep, def.crownOnly, out reason)) return false; // SHOP-001, REGION-001
            if (ledger == null || !ledger.CanAfford(def.price)) { reason = $"Need ${def.price - (ledger?.Money ?? 0):N0} more"; return false; }
            reason = null;
            return true;
        }

        public bool TryBuy(EquipmentDefinition def, int x, int y, int rotation, Ledger ledger, out PlacedItem item, out string reason, int colorIndex = 0)
        {
            item = null;
            if (!CanBuy(def, ledger, out reason, colorIndex)) return false;
            var error = Layout.Check(def, x, y, rotation);
            if (error != PlacementError.None) { reason = HallLayout.Describe(error); return false; }
            if (!ledger.TrySpend(def.PriceFor(colorIndex), $"Bought {def.displayName}", FinanceCategory.Equipment, Id)) { reason = "Not enough money"; return false; }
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
            if (!Sells(def.unlockStep, def.crownOnly, out reason)) return false; // SHOP-001, REGION-001
            foreach (var c in cells)
            {
                if (!ledger.CanAfford(def.PriceFor(colorIndex))) { reason = "Not enough money for the whole line"; break; }
                if (Layout.Check(def, c.x, c.y, rotation) != PlacementError.None) { skipped++; continue; }
                ledger.TrySpend(def.PriceFor(colorIndex), $"Bought {def.displayName}", FinanceCategory.Equipment, Id);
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
            if (cost > 0) ledger.TrySpend(cost, $"Repainted {item.Definition.displayName}", FinanceCategory.Equipment, Id);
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
        public bool CanBuyAddon(int itemId, EquipmentDefinition addon, Ledger ledger, out string reason, int roomId = 0)
        {
            var item = roomId == 0 ? Layout.Find(itemId) : FindRoom(roomId)?.Furniture.Find(itemId); // BUILD-010: or a room's table
            if (item == null || !item.Definition.isTable) { reason = "Select a table"; return false; }
            if (addon == null || !addon.IsAddon) { reason = "No add-on"; return false; }
            if (item.AddonIn(addon.addonSlot) != null) { reason = $"This table already has a {item.AddonIn(addon.addonSlot).displayName.ToLowerInvariant()}"; return false; }
            if (!Sells(addon.unlockStep, addon.crownOnly, out reason)) return false; // SHOP-001, REGION-001
            if (ledger == null || !ledger.CanAfford(addon.price)) { reason = $"Need ${addon.price - (ledger?.Money ?? 0):N0} more"; return false; }
            reason = null;
            return true;
        }

        /// <summary>BUILD-004 shop: can this add-on go on at least one table right now (level, money, a free slot)?</summary>
        public bool CanFitAddonSomewhere(EquipmentDefinition addon, Ledger ledger, out string reason)
        {
            if (addon == null || !addon.IsAddon) { reason = "No add-on"; return false; }
            if (!Sells(addon.unlockStep, addon.crownOnly, out reason)) return false; // SHOP-001, REGION-001
            if (ledger == null || !ledger.CanAfford(addon.price)) { reason = $"Need ${addon.price - (ledger?.Money ?? 0):N0} more"; return false; }
            bool anyTable = false;
            foreach (var item in TrainingTables()) // BUILD-010: tables in training rooms too
            {
                anyTable = true;
                if (item.AddonIn(addon.addonSlot) == null) { reason = null; return true; }
            }
            reason = anyTable ? $"Every table already has a {addon.displayName.ToLowerInvariant()}" : "Buy a table first";
            return false;
        }

        public bool TryBuyAddon(int itemId, EquipmentDefinition addon, Ledger ledger, out string reason, int roomId = 0)
        {
            if (!CanBuyAddon(itemId, addon, ledger, out reason, roomId)) return false;
            bool fitted = roomId == 0 ? Layout.TrySetAddon(itemId, addon) : LayoutOf(roomId).SetAddon(FindRoom(roomId), itemId, addon);
            if (!fitted) { reason = "Doesn't fit this table"; return false; }
            ledger.TrySpend(addon.price, $"Bought {addon.displayName}", FinanceCategory.Equipment, Id);
            Changed?.Invoke();
            return true;
        }

        /// <summary>Takes an add-on off a table for its refund value.</summary>
        public bool TrySellAddon(int itemId, AddonSlot slot, Ledger ledger, out int refund)
        {
            refund = 0;
            if (!Layout.TryRemoveAddon(itemId, slot, out var addon)) return false;
            refund = addon.SellValue;
            ledger.Add(refund, $"Sold {addon.displayName}", FinanceCategory.Sales, Id);
            Changed?.Invoke();
            return true;
        }

        /// <summary>Sells an item for its refund value. Members above the new capacity leave at once.</summary>
        public bool TrySell(int itemId, Ledger ledger, out int refund)
        {
            refund = 0;
            if (!Layout.Remove(itemId, out var item)) return false;
            refund = item.Definition.SellValueFor(item.ColorIndex) + item.AddonSellValue; // add-ons go with the table
            ledger.Add(refund, item.Addons.Count > 0 ? $"Sold {item.Definition.displayName} with add-ons" : $"Sold {item.Definition.displayName}", FinanceCategory.Sales, Id);
            if (Members > AdmissionLimit) Members = AdmissionLimit; // fewer tables: members above the limit leave
            Changed?.Invoke();
            return true;
        }

        // ---------------------------------------------------------------- Rooms (ROOM-001/002/003)

        /// <summary>The building plot beside the hall with its rooms (null: this hall has no plot, rooms have no effect).</summary>
        public RoomLayout Rooms { get; private set; }

        /// <summary>ROOM-003: rooms built on the hall floor (1 m grid from the hall grid's origin; null: none possible).
        /// Their ids start above <see cref="RoomLayout.HallIdBase"/>.</summary>
        public RoomLayout HallRooms { get; private set; }

        /// <summary>A room finished construction today.</summary>
        public event Action<Room> RoomFinished;

        /// <summary>DR-048: plots on the hall's other free sides (east / south / north), each its own layout.</summary>
        readonly List<RoomLayout> _sidePlots = new List<RoomLayout>();
        public IReadOnlyList<RoomLayout> SidePlots => _sidePlots;

        /// <summary>Every plot beside the hall (the west / street plot first), not the hall floor.</summary>
        public IEnumerable<RoomLayout> PlotLayouts
        {
            get
            {
                if (Rooms != null) yield return Rooms;
                foreach (var p in _sidePlots) yield return p;
            }
        }

        /// <summary>Every room layout that exists (plots first, then the hall floor).</summary>
        public IEnumerable<RoomLayout> RoomLayouts
        {
            get
            {
                foreach (var p in PlotLayouts) yield return p;
                if (HallRooms != null) yield return HallRooms;
            }
        }

        /// <summary>The layout a room (or opening) id belongs to (each layout has its own id range).</summary>
        public RoomLayout LayoutOf(int id)
        {
            if (id <= RoomLayout.HallIdBase) return Rooms;
            if (id <= 2 * RoomLayout.HallIdBase) return HallRooms;
            foreach (var p in _sidePlots) if (id > p.IdBase && id <= p.IdBase + RoomLayout.HallIdBase) return p;
            return null;
        }

        /// <summary>The plot on this side of the hall (null if it has none).</summary>
        public RoomLayout PlotOn(PlotSide side)
        {
            foreach (var p in PlotLayouts) if (p.Plot.side == side) return p;
            return null;
        }

        /// <summary>The plot (false) or the hall floor (true).</summary>
        public RoomLayout Zone(bool inHall) => inHall ? HallRooms : Rooms;

        public Room FindRoom(int id) => LayoutOf(id)?.Find(id);

        /// <summary>Gives the hall its plot (the factory does this before a save is restored).</summary>
        public void AttachRooms(RoomLayout rooms)
        {
            if (Rooms != null) { Rooms.Changed -= OnRoomsChanged; Rooms.HallSideFree = null; Rooms.HallSideBlocker = null; UnhookPlotLinks(Rooms); }
            Rooms = rooms;
            if (Rooms != null)
            {
                Rooms.Changed += OnRoomsChanged;
                Rooms.HallSideFree = o => HallFloorFree(HallFrontOf(Rooms, o), true);
                Rooms.HallSideBlocker = o => HallFloorBlocker(HallFrontOf(Rooms, o)); // KI-120
                HookPlotLinks(Rooms);
                HookHallStamp(Rooms);
            }
            UpdateHallDoorBlocks();
            Changed?.Invoke();
        }

        /// <summary>DR-048: gives the hall a plot on another side (east / south / north; replaces one on the same side).</summary>
        public void AttachSidePlot(RoomLayout plot)
        {
            if (plot == null || plot.Plot.inHall || plot.Plot.side == PlotSide.West) return;
            var old = _sidePlots.Find(p => p.Plot.side == plot.Plot.side);
            if (old != null) { old.Changed -= OnRoomsChanged; old.HallSideFree = null; old.HallSideBlocker = null; UnhookPlotLinks(old); _sidePlots.Remove(old); }
            _sidePlots.Add(plot);
            plot.Changed += OnRoomsChanged;
            plot.HallSideFree = o => HallFloorFree(HallFrontOf(plot, o), true);
            plot.HallSideBlocker = o => HallFloorBlocker(HallFrontOf(plot, o)); // KI-120
            HookPlotLinks(plot);
            HookHallStamp(plot);
            UpdateHallDoorBlocks();
            Changed?.Invoke();
        }

        /// <summary>ROOM-003: gives the hall its floor for rooms (a layout made with <see cref="RoomPlot.HallFloor"/>).</summary>
        public void AttachHallRooms(RoomLayout rooms)
        {
            if (HallRooms != null) { HallRooms.Changed -= OnRoomsChanged; HallRooms.HallSideFree = null; HallRooms.HallSideBlocker = null; HallRooms.FloorFree = null; }
            HallRooms = rooms;
            if (HallRooms != null)
            {
                HallRooms.Changed += OnRoomsChanged;
                HallRooms.HallSideFree = o => HallFloorFree(HallFrontOf(HallRooms, o), true, 0, o);
                HallRooms.HallSideBlocker = o => HallFloorBlocker(HallFrontOf(HallRooms, o), o); // KI-120
                HallRooms.FloorFree = (cells, id) => HallFloorFree(cells, false, id);
                HookHallStamp(HallRooms);
            }
            UpdateHallDoorBlocks();
            Changed?.Invoke();
        }

        int _hallStamp;

        /// <summary>KI-065: goes up with every change on the hall floor or in the rooms; a door can open or close without a room change.</summary>
        public int HallStamp => _hallStamp;

        /// <summary>KI-065: the ids of all rooms that work right now (reached, built, furnished), plots first.</summary>
        public void WorkingRooms(List<int> into)
        {
            into.Clear();
            foreach (var lay in RoomLayouts)
                foreach (var r in lay.Rooms) if (lay.Status(r).Works) into.Add(r.Id);
        }
        bool _hallStampHooked;

        // ---------------------------------------------------------------- KI-121: doors between plots

        /// <summary>A plot's outer door that opens into a room of another plot (their walls stand back to back).</summary>
        sealed class PlotLink
        {
            public RoomLayout a, b;
            public RoomOpening door;
            public Room roomA, roomB;
            public GridRect zoneB; // roomB's furniture cells (0.5 m, room-local) kept free inside the door
        }

        /// <summary>The widest gap between two plots' walls that still makes one doorway (the hall's plots: 0.35 m).</summary>
        public const float MaxPlotWallGap = 0.6f;
        readonly Dictionary<PlotSide, (float x, float y)> _plotOrigins = new Dictionary<PlotSide, (float x, float y)>();
        readonly List<PlotLink> _links = new List<PlotLink>();
        readonly HashSet<Room> _reachedAcross = new HashSet<Room>();
        int _linksKey = int.MinValue, _reachedKey = int.MinValue;

        /// <summary>
        /// KI-121: where a plot stands (hall-local metres of its cell (0, 0); set by the hall's view). With two plots placed,
        /// an outer door of one that opens into a room of the other joins those rooms like any door.
        /// </summary>
        public void SetPlotOrigin(PlotSide side, float x, float y)
        {
            if (_plotOrigins.TryGetValue(side, out var o) && o.x == x && o.y == y) return;
            _plotOrigins[side] = (x, y);
            _hallStamp++;
            _linksKey = _reachedKey = int.MinValue;
        }

        void HookPlotLinks(RoomLayout l)
        {
            l.OpensNextDoor = o => LinkOf(l, o) != null;
            l.NextDoorBlocker = o => NextDoorBlocker(l, o);
            l.ReachedAcrossPlots = ReachedAcrossPlots;
            l.NextDoorZonesInto = r => NextDoorZonesInto(l, r);
            l.NextDoorBlockerInto = r => NextDoorBlockerInto(l, r);
        }

        static void UnhookPlotLinks(RoomLayout l)
        {
            l.OpensNextDoor = null; l.NextDoorBlocker = null; l.ReachedAcrossPlots = null;
            l.NextDoorZonesInto = null; l.NextDoorBlockerInto = null;
        }

        /// <summary>KI-133: the 1 m inside room <paramref name="r"/> of plot <paramref name="b"/> that doors of other plots open into.</summary>
        List<GridRect> NextDoorZonesInto(RoomLayout b, Room r)
        {
            if (_plotOrigins.Count < 2) return null;
            List<GridRect> list = null;
            foreach (var k in Links())
                if (k.b == b && k.roomB == r) (list ??= new List<GridRect>()).Add(k.zoneB);
            return list;
        }

        /// <summary>KI-133: "the treatment bed inside the door from the Gym": furniture of <paramref name="r"/> blocking a door into it from another plot.</summary>
        string NextDoorBlockerInto(RoomLayout b, Room r)
        {
            if (_plotOrigins.Count < 2) return null;
            foreach (var k in Links())
            {
                if (k.b != b || k.roomB != r) continue;
                foreach (var it in r.Furniture.Items)
                {
                    if (it.Definition.onWall || it.Definition.roomRole == RoomRole.DoorMat) continue;
                    if (it.Rect.Overlaps(k.zoneB)) return $"the {it.Definition.displayName.ToLowerInvariant()} inside the door from the {k.a.Title(k.roomA)}";
                }
            }
            return null;
        }

        int PlotsKey()
        {
            int k = _hallStamp;
            foreach (var l in PlotLayouts) k = unchecked(k * 31 + l.Version);
            return k;
        }

        List<PlotLink> Links()
        {
            int key = PlotsKey();
            if (key == _linksKey) return _links;
            _linksKey = key;
            _links.Clear();
            if (_plotOrigins.Count < 2) return _links;
            foreach (var a in PlotLayouts)
            {
                if (!_plotOrigins.TryGetValue(a.Plot.side, out var oa)) continue;
                foreach (var o in a.Openings)
                {
                    if (!o.IsDoor || a.LeadsToHall(o)) continue;
                    a.RoomsOf(o, out var ra, out var rb);
                    if (ra == null || rb != null) continue;
                    foreach (var b in PlotLayouts)
                    {
                        if (b == a || !_plotOrigins.TryGetValue(b.Plot.side, out var ob)) continue;
                        var link = LinkTo(a, oa, o, ra, b, ob);
                        if (link != null) { _links.Add(link); break; }
                    }
                }
            }
            return _links;
        }

        /// <summary>Does outer door <paramref name="o"/> of room <paramref name="ra"/> open into a room of plot <paramref name="b"/>?</summary>
        static PlotLink LinkTo(RoomLayout a, (float x, float y) oa, RoomOpening o, Room ra, RoomLayout b, (float x, float y) ob)
        {
            bool v = o.Vertical;
            float line = v ? oa.x + o.X : oa.y + o.Y;              // the door's wall line, hall-local metres
            int dir = ra.Contains(o.X, o.Y) ? -1 : 1;              // away from its room (west / south: −1)
            float s0 = (v ? oa.y + o.Y : oa.x + o.X), s1 = s0 + o.Length;
            float bAcross = v ? ob.x : ob.y, bAlong = v ? ob.y : ob.x;
            int bc = (int)Math.Floor(line + dir * (MaxPlotWallGap + 0.25f) - bAcross); // b's cell just past the gap
            float bLine = bAcross + (dir > 0 ? bc : bc + 1);       // b's wall facing the door
            if (Math.Abs(bLine - line) > MaxPlotWallGap) return null;
            Room rb = null;
            foreach (var s in new[] { s0 + 0.3f, (s0 + s1) / 2f, s1 - 0.3f })
            {
                int bs = (int)Math.Floor(s - bAlong);
                var r = v ? b.RoomAt(bc, bs) : b.RoomAt(bs, bc);
                if (r == null || (rb != null && r != rb)) return null;
                rb = r;
            }
            int d = RoomLayout.DoorClearDepth;
            int c0 = dir > 0 ? bc : bc - d + 1;
            var g = rb.Rect;
            // The door's own width in b's half-metre cells: plots needn't sit on one metre grid (0.35 m apart), and whole
            // metres here would reach up to a metre past the door's ends (waiting chairs beside it "blocked" it).
            // KI-133: only the cells wholly inside the doorway (rounded inwards): a bed reaching 15 cm into a 1 m door
            // leaves it usable; rounded outwards, the patch stuck out past the door and that bed "blocked" it.
            float along0 = (v ? g.y : g.x) + bAlong;
            int h0 = (int)Math.Ceiling((s0 - 0.05f - along0) * 2f), h1 = (int)Math.Floor((s1 + 0.05f - along0) * 2f);
            if (h1 <= h0) { h0 = (int)Math.Floor((s0 + 0.1f - along0) * 2f); h1 = (int)Math.Ceiling((s1 - 0.1f - along0) * 2f); } // a door under ½ m of cells
            var zone = v ? new GridRect((c0 - g.x) * 2, h0, d * 2, h1 - h0)
                         : new GridRect(h0, (c0 - g.y) * 2, h1 - h0, d * 2);
            return new PlotLink { a = a, b = b, door = o, roomA = ra, roomB = rb, zoneB = zone };
        }

        PlotLink LinkOf(RoomLayout a, RoomOpening o)
        {
            if (o == null || _plotOrigins.Count < 2) return null;
            foreach (var l in Links()) if (l.a == a && l.door == o) return l;
            return null;
        }

        /// <summary>Standing furniture in the 1 m inside the door, in the room next door ("the treatment bed inside the door (Physio)").</summary>
        string NextDoorBlocker(RoomLayout a, RoomOpening o)
        {
            var l = LinkOf(a, o);
            if (l == null) return null;
            foreach (var it in l.roomB.Furniture.Items)
            {
                if (it.Definition.onWall || it.Definition.roomRole == RoomRole.DoorMat) continue;
                if (it.Rect.Overlaps(l.zoneB)) return $"the {it.Definition.displayName.ToLowerInvariant()} inside the door ({l.b.Title(l.roomB)})";
            }
            return null;
        }

        /// <summary>Reached from the hall through any plot: every plot's doors plus the doors between plots.</summary>
        bool ReachedAcrossPlots(Room r)
        {
            if (_plotOrigins.Count < 2) return false;
            int key = PlotsKey();
            if (key != _reachedKey)
            {
                _reachedKey = key;
                _reachedAcross.Clear();
                var next = new Dictionary<Room, List<Room>>();
                void Join(Room x, Room y)
                {
                    if (!next.TryGetValue(x, out var lx)) next[x] = lx = new List<Room>();
                    if (!next.TryGetValue(y, out var ly)) next[y] = ly = new List<Room>();
                    lx.Add(y); ly.Add(x);
                }
                var queue = new Queue<Room>();
                foreach (var l in PlotLayouts)
                {
                    foreach (var s in l.HallDoorRooms()) if (_reachedAcross.Add(s)) queue.Enqueue(s);
                    foreach (var o in l.Openings)
                    {
                        if (!o.IsDoor || l.IsBlocked(o)) continue;
                        l.RoomsOf(o, out var x, out var y);
                        if (x != null && y != null) Join(x, y);
                    }
                }
                foreach (var k in Links()) if (!k.a.IsBlocked(k.door)) Join(k.roomA, k.roomB);
                while (queue.Count > 0)
                {
                    var q = queue.Dequeue();
                    if (!next.TryGetValue(q, out var list)) continue;
                    foreach (var n in list) if (_reachedAcross.Add(n)) queue.Enqueue(n);
                }
            }
            return _reachedAcross.Contains(r);
        }

        /// <summary>ROOM-004: room status depends on the hall floor (a door onto it can be blocked by equipment or a hall room).</summary>
        void HookHallStamp(RoomLayout rooms)
        {
            if (rooms != null) rooms.HallStamp = () => _hallStamp;
            if (_hallStampHooked || Layout == null) return;
            _hallStampHooked = true;
            Layout.ItemAdded += _ => _hallStamp++;
            Layout.ItemMoved += _ => _hallStamp++;
            Layout.ItemRemoved += _ => _hallStamp++;
        }

        void OnRoomsChanged()
        {
            _hallStamp++;
            UpdateHallDoorBlocks();
            Changed?.Invoke();
        }

        /// <summary>ROOM-003: hall floor cells (0.5 m) kept free in front of a west-plot hall door on plot rows [y, y + length).</summary>
        public GridRect HallDoorFront(int y, int length) => Rooms == null ? default : HallDoorFront(Rooms.Plot, y, length);

        /// <summary>
        /// DR-048: hall floor cells (0.5 m) kept free in front of a hall door of a plot on any side, at
        /// [<paramref name="along"/>, along + length) of the plot's hall edge: a strip along that hall wall.
        /// </summary>
        public GridRect HallDoorFront(RoomPlot plot, int along, int length)
        {
            int a0 = 2 * along + plot.hallCellShift, a1 = a0 + 2 * length;
            int d = RoomLayout.HallDoorClearDepth * 2;
            if (plot.AlongX)
            {
                a0 = Math.Max(0, a0); a1 = Math.Min(Layout.Width, a1);
                if (a1 <= a0) return default;
                int dd = Math.Min(Layout.Depth, d);
                return plot.side == PlotSide.South ? new GridRect(a0, 0, a1 - a0, dd) : new GridRect(a0, Layout.Depth - dd, a1 - a0, dd);
            }
            a0 = Math.Max(0, a0); a1 = Math.Min(Layout.Depth, a1);
            if (a1 <= a0) return default;
            int dw = Math.Min(Layout.Width, d);
            return plot.side == PlotSide.East ? new GridRect(Layout.Width - dw, a0, dw, a1 - a0) : new GridRect(0, a0, dw, a1 - a0);
        }

        /// <summary>Hall floor cells (0.5 m) in front of a hall door of any layout (the side away from its room).</summary>
        public GridRect HallFrontOf(RoomLayout layout, RoomOpening o)
        {
            if (layout == null || o == null) return default;
            if (!layout.Plot.inHall) return HallDoorFront(layout.Plot, layout.Plot.AlongX ? o.X : o.Y, o.Length);
            layout.RoomsOf(o, out var room, out _);
            int d = RoomLayout.HallFloorDoorClearDepth * 2, len = o.Length * 2;
            GridRect r;
            if (o.Vertical)
            {
                bool roomWest = room != null && room.Contains(o.X - 1, o.Y);
                r = new GridRect(roomWest ? o.X * 2 : o.X * 2 - d, o.Y * 2, d, len);
            }
            else
            {
                bool roomSouth = room != null && room.Contains(o.X, o.Y - 1);
                r = new GridRect(o.X * 2, roomSouth ? o.Y * 2 : o.Y * 2 - d, len, d);
            }
            int x0 = Math.Max(0, r.x), y0 = Math.Max(0, r.y), x1 = Math.Min(Layout.Width, r.XMax), y1 = Math.Min(Layout.Depth, r.YMax);
            return x1 > x0 && y1 > y0 ? new GridRect(x0, y0, x1 - x0, y1 - y0) : default;
        }

        /// <summary>Hall cells (0.5 m) a hall room stands on, as row strips.</summary>
        static IEnumerable<GridRect> HallCells(Room r)
        {
            foreach (var s in r.Strips()) yield return new GridRect(s.x * 2, s.y * 2, s.w * 2, s.h * 2);
        }

        /// <summary>
        /// Is this bit of hall floor free for a hall door's front (<paramref name="doorFront"/>) or a hall wall / room? No
        /// equipment or table space, no fixed block; a door front also needs no hall room or wall across it.
        /// </summary>
        bool HallFloorFree(GridRect cells, bool doorFront, int roomId = 0, RoomOpening door = null)
        {
            if (cells.IsEmpty) return true;
            if (Layout.OverlapsFixedBlock(cells)) return false;
            if (doorFront)
            {
                if (!Layout.AreaFree(cells)) return false;
                if (HallRooms != null)
                {
                    Room into = null;
                    foreach (var r in HallRooms.Rooms)
                        foreach (var c in HallCells(r))
                            if (c.Overlaps(cells))
                            {
                                // A plot door may open into a room built in the hall, if that room has a way onto the hall.
                                if (door != null || !PassesThrough(r, cells)) return false;
                                into = r;
                            }
                    if (into != null && !HallRoomOpen(into)) return false;
                    foreach (var w in HallRooms.Walls)
                    {
                        // The door's own wall line runs along its front: only walls across the front block it.
                        if (door != null && w.Vertical == door.Vertical && (w.Vertical ? w.X == door.X : w.Y == door.Y)) continue;
                        if (RoomLayout.LineCells(w.X, w.Y, w.Vertical).Overlaps(cells)) return false;
                    }
                }
                return true;
            }
            // ROOM-004: walls and rooms may go in front of doors and across a table's space (the door stops counting, the
            // table loses space and earnings); only the equipment itself is in the way.
            return Layout.FootprintsFree(cells);
        }

        /// <summary>The whole door front lies inside this hall room, clear of its furniture.</summary>
        static bool PassesThrough(Room r, GridRect cells)
        {
            for (int y = cells.y; y < cells.YMax; y++)
                for (int x = cells.x; x < cells.XMax; x++)
                    if (!r.Contains(x / 2, y / 2)) return false;
            return ItemInFront(r, cells) == null;
        }

        /// <summary>
        /// Standing furniture of a hall room on these hall cells (null: none). Wall-mounted items and door mats don't
        /// count, as for any door (KI-120: a wall TV used to block a plot door opening into an in-hall gym).
        /// </summary>
        static PlacedItem ItemInFront(Room r, GridRect cells)
        {
            foreach (var it in r.Furniture.Items)
            {
                if (it.Definition.onWall || it.Definition.roomRole == RoomRole.DoorMat) continue;
                var ir = it.Rect;
                if (new GridRect(ir.x + r.Rect.x * 2, ir.y + r.Rect.y * 2, ir.w, ir.h).Overlaps(cells)) return it;
            }
            return null;
        }

        /// <summary>
        /// KI-120: what stops a door front on the hall floor, in words ("the weight bench in the Gym"); null when free.
        /// Follows <see cref="HallFloorFree"/> with <c>doorFront</c> on.
        /// </summary>
        string HallFloorBlocker(GridRect cells, RoomOpening door = null)
        {
            if (cells.IsEmpty) return null;
            if (Layout.OverlapsFixedBlock(cells)) return "a fixed part of the hall";
            foreach (var i in Layout.Items) // KI-226: what really stands there first, then the space a table needs
                if (cells.Overlaps(i.Rect)) return $"the {i.Definition.displayName.ToLowerInvariant()} in the hall";
            foreach (var i in Layout.Items)
                if (cells.Overlaps(i.MinZone)) return $"the playing space of the {i.Definition.displayName.ToLowerInvariant()} in the hall";
            if (HallRooms == null) return null;
            Room into = null;
            foreach (var r in HallRooms.Rooms)
                foreach (var c in HallCells(r))
                {
                    if (!c.Overlaps(cells)) continue;
                    string title = HallRooms.Title(r);
                    if (door != null) return $"the {title} built in front of it";
                    var item = ItemInFront(r, cells);
                    if (item != null) return $"the {item.Definition.displayName.ToLowerInvariant()} in the {title}";
                    if (!PassesThrough(r, cells)) return $"the {title}'s wall";
                    into = r;
                }
            if (into != null && !HallRoomOpen(into)) return $"the {HallRooms.Title(into)}: it has no open door onto the hall";
            foreach (var w in HallRooms.Walls)
            {
                if (door != null && w.Vertical == door.Vertical && (w.Vertical ? w.X == door.X : w.Y == door.Y)) continue;
                if (RoomLayout.LineCells(w.X, w.Y, w.Vertical).Overlaps(cells)) return "a wall built on the hall floor";
            }
            return null;
        }

        /// <summary>A hall room that is built and has an unblocked door onto the hall floor.</summary>
        bool HallRoomOpen(Room r)
        {
            if (!r.IsBuilt) return false;
            foreach (var o in HallRooms.Openings)
            {
                if (!o.IsDoor || !HallRooms.LeadsToHall(o) || HallRooms.IsBlocked(o)) continue;
                HallRooms.RoomsOf(o, out var a, out _);
                if (a == r) return true;
            }
            return false;
        }

        /// <summary>Hall equipment can't go in front of hall doors or on rooms built in the hall.</summary>
        void UpdateHallDoorBlocks()
        {
            var list = new List<GridRect>();
            foreach (var lay in RoomLayouts)
                foreach (var o in lay.Openings)
                    if (o.IsDoor && lay.LeadsToHall(o)) { var r = HallFrontOf(lay, o); if (!r.IsEmpty) list.Add(r); }
            if (HallRooms != null)
            {
                foreach (var r in HallRooms.Rooms) list.AddRange(HallCells(r));
                foreach (var w in HallRooms.Walls)
                {
                    var c = RoomLayout.LineCells(w.X, w.Y, w.Vertical);
                    int x0 = Math.Max(0, c.x), y0 = Math.Max(0, c.y), x1 = Math.Min(Layout.Width, c.XMax), y1 = Math.Min(Layout.Depth, c.YMax);
                    if (x1 > x0 && y1 > y0) list.Add(new GridRect(x0, y0, x1 - x0, y1 - y0));
                }
            }
            bool same = list.Count == Layout.ExtraBlocks.Count;
            for (int i = 0; same && i < list.Count; i++) same = list[i].Equals(Layout.ExtraBlocks[i]);
            if (!same) Layout.SetExtraBlocks(list);
        }

        /// <summary>Σ capacity (lockers, waiting places…) of the working rooms of a purpose, plot and hall.</summary>
        public int RoomCapacity(RoomType purpose)
        {
            int n = 0;
            foreach (var lay in RoomLayouts) n += lay.Capacity(purpose);
            return n;
        }

        // ---------------------------------------------------------------- ROOM-006: café, gym, physio, office, storage, showers

        /// <summary>Seats of the working cafés.</summary>
        public int CafeSeats => RoomCapacity(RoomType.Cafe);

        /// <summary>Café guests for a day with these members and visitors: a share of them, up to what the seats serve.</summary>
        public int CafeGuests(int members, int visitors)
        {
            if (Rooms == null || !HasWorkingRoom(RoomType.Cafe)) return 0;
            var r = RoomRules;
            int bySeats = (int)Math.Floor(CafeSeats * Math.Max(0f, r.cafeGuestsPerSeat) + 1e-4);
            float share = Math.Max(0f, r.cafeGuestShare) * (CafeTv ? 1f + Math.Max(0f, r.tvCafeBoost) : 1f); // ROOM-007: a TV keeps people
            int byPeople = (int)Math.Floor((Math.Max(0, members) + Math.Max(0, visitors)) * share + 1e-4);
            int guests = Math.Min(bySeats, byPeople);
            return Effects.staffCafeBonus > 0f ? (int)Math.Floor(guests * (1f + Effects.staffCafeBonus) + 1e-4) : guests; // SYS-002: café staff
        }

        /// <summary>Daily cost of the working cafés' seats.</summary>
        public int CafeUpkeep => Rooms == null || !HasWorkingRoom(RoomType.Cafe) ? 0 : (int)Math.Ceiling(CafeSeats * Math.Max(0f, RoomRules.cafeUpkeepPerSeat) - 1e-4);

        /// <summary>Training-quality bonus share from the gym machines.</summary>
        public float GymBonus => Rooms == null ? 0f : Math.Min(RoomRules.gymMaxBonus, RoomCapacity(RoomType.Gym) * RoomRules.gymBonusPerMachine) + ReactionWallBonus;

        // ---------------------------------------------------------------- ROOM-001 step 6: tournament hall

        /// <summary>A working tournament hall in this hall's rooms.</summary>
        public bool HasTournamentHall => Rooms != null && HasWorkingRoom(RoomType.TournamentHall);

        /// <summary>Spectator seats of the working tournament hall (its stands).</summary>
        public int VenueSeats => HasTournamentHall ? RoomCapacity(RoomType.TournamentHall) : 0;

        /// <summary>Home-match bonus: the venue's, plus officials with a scorer's table in it and an umpire chair on the hall floor.</summary>
        public float VenueHomeBonus
        {
            get
            {
                if (!HasTournamentHall) return 0f;
                float b = Math.Max(0f, RoomRules.venueHomeBonus);
                bool scorer = false;
                foreach (var lay in RoomLayouts) if (lay.UnitsIn(RoomType.TournamentHall, RoomRole.ScorerTable) > 0) scorer = true;
                if (scorer && WorkingItems(RoomRole.UmpireChair) > 0) b += Math.Max(0f, RoomRules.venueOfficialsBonus);
                return b;
            }
        }

        /// <summary>A trophy cabinet in the working tournament hall (happiness).</summary>
        public bool VenueTrophies
        {
            get
            {
                if (!HasTournamentHall) return false;
                foreach (var lay in RoomLayouts)
                    foreach (var r in lay.Rooms)
                        if (r.Purpose == RoomType.TournamentHall && lay.Status(r).Works && r.Has(RoomRole.TrophyCabinet)) return true;
                return false;
            }
        }

        /// <summary>League match bonus points from the physio beds.</summary>
        public float PhysioBonus => Rooms == null ? 0f : Math.Min(RoomRules.physioMaxBonus, RoomCapacity(RoomType.Physio) * RoomRules.physioBonusPerBed
                                                                               + WorkingItems(RoomRole.IceBath) * Math.Max(0f, RoomRules.iceBathMatchBonus));

        /// <summary>Equipment wear × this (a working storage room).</summary>
        public float StorageWearFactor => Rooms != null && HasWorkingRoom(RoomType.Storage) ? RoomRules.storageWearFactor : 1f;

        /// <summary>Shower stalls in working shower rooms and working changing rooms.</summary>
        public int Showers
        {
            get
            {
                int n = RoomCapacity(RoomType.Showers);
                foreach (var lay in RoomLayouts) n += lay.UnitsIn(RoomType.Changing, RoomRole.Shower);
                return n;
            }
        }

        // ---------------------------------------------------------------- ROOM-007: club items

        /// <summary>Club items of a role that have their effect: in the working rooms where they count, plus on the hall floor if allowed there.</summary>
        public int WorkingItems(RoomRole role)
        {
            if (!RoomSettings.ItemWorks(role, out _, out bool hallFloor)) return 0;
            int n = 0;
            foreach (var lay in RoomLayouts) n += lay.ItemsWorking(role);
            if (hallFloor) foreach (var i in Layout.Items) if (i.Definition.roomRole == role && !i.Broken) n++; // MAINT-002: broken ones don't
            return n;
        }

        static int Buyers(int items, float perItem, int members, int visitors, float share) =>
            Math.Min((int)Math.Floor(items * Math.Max(0f, perItem) + 1e-4),
                     (int)Math.Floor((Math.Max(0, members) + Math.Max(0, visitors)) * Math.Max(0f, share) + 1e-4));

        /// <summary>Vending machine buyers for a day: a share of the people, up to what the machines serve.</summary>
        public int VendingBuyers(int members, int visitors) =>
            Buyers(WorkingItems(RoomRole.VendingMachine), RoomRules.vendingBuyersPerMachine, members, visitors, RoomRules.vendingShare);

        /// <summary>Pro-shop buyers for a day.</summary>
        public int ShopBuyers(int members, int visitors) =>
            Buyers(WorkingItems(RoomRole.ProShop), RoomRules.shopBuyersPerRack, members, visitors, RoomRules.shopShare);

        /// <summary>Shop and vending takings for a day.</summary>
        public int ShopIncome(int members, int visitors) =>
            VendingBuyers(members, visitors) * Math.Max(0, RoomRules.vendingSpend) + ShopBuyers(members, visitors) * Math.Max(0, RoomRules.shopSpend)
            + RacketRentals(visitors) * Math.Max(0, RoomRules.rentalSpend) + FanShopBuyers(members, visitors) * Math.Max(0, RoomRules.fanShopSpend); // SHOP-001

        /// <summary>Daily cost of the working vending machines and pro-shop racks.</summary>
        public int ItemUpkeep => (int)Math.Ceiling(WorkingItems(RoomRole.VendingMachine) * Math.Max(0f, RoomRules.vendingUpkeep)
                                                 + WorkingItems(RoomRole.ProShop) * Math.Max(0f, RoomRules.shopUpkeep)
                                                 + WorkingItems(RoomRole.FanShop) * Math.Max(0f, RoomRules.fanShopUpkeep)
                                                 + WorkingItems(RoomRole.SmoothieBar) * Math.Max(0f, RoomRules.smoothieUpkeep) - 1e-4);

        /// <summary>Sponsor money a day from a scoreboard on the hall floor or in a tournament hall (one counts).</summary>
        public int ScoreboardSponsor => WorkingItems(RoomRole.Scoreboard) > 0 ? Math.Max(0, RoomRules.scoreboardSponsorPerDay) : 0;

        /// <summary>Visitors × this: info screen, scoreboard, umpire chairs (one per table).</summary>
        public float ItemVisitorFactor
        {
            get
            {
                var r = RoomRules;
                float f = 1f;
                if (WorkingItems(RoomRole.InfoScreen) > 0) f += Math.Max(0f, r.infoScreenVisitorBoost);
                if (WorkingItems(RoomRole.Scoreboard) > 0) f += Math.Max(0f, r.scoreboardVisitorBoost);
                if (WorkingItems(RoomRole.LedWall) > 0) f += Math.Max(0f, r.ledWallVisitorBoost);
                f += Math.Min(WorkingItems(RoomRole.UmpireChair), TableCount + WorkingItems(RoomRole.CompetitionTable)) * Math.Max(0f, r.umpireVisitorBoost); // KI-099: the match table has its umpire too
                return f;
            }
        }

        int TableCount => Tables;

        /// <summary>A TV in a working café.</summary>
        public bool CafeTv => WorkingItems(RoomRole.TvScreen) > 0;

        /// <summary>The office's coach bonus × this (computers in working offices, capped).</summary>
        public float OfficeComputerFactor =>
            1f + Math.Min(WorkingItems(RoomRole.Computer), Math.Max(0, RoomRules.computerMaxCounted)) * Math.Max(0f, RoomRules.computerOfficeBoost);

        /// <summary>Shop and vending takings yesterday.</summary>
        public int LastDayShopIncome { get; private set; }

        /// <summary>Café guests yesterday.</summary>
        public int LastDayCafeGuests { get; private set; }

        public bool HasWorkingRoom(RoomType purpose)
        {
            foreach (var lay in RoomLayouts) if (lay.HasWorking(purpose)) return true;
            return false;
        }

        public int RoomCount(RoomType purpose)
        {
            int n = 0;
            foreach (var lay in RoomLayouts) n += lay.Count(purpose);
            return n;
        }

        /// <summary>What the club's rooms are missing (no hall door, no entrance), over every plot (DR-048).</summary>
        public List<string> RoomProblems()
        {
            var list = new List<string>();
            if (Rooms == null) return list;
            int doors = 0;
            foreach (var p in PlotLayouts) doors += p.HallDoorCount;
            if (doors == 0) list.Add(RoomLayout.NoHallDoorProblem);
            if (Entrance == null) list.Add(RoomLayout.NoEntranceProblem);
            return list;
        }

        /// <summary>
        /// KI-218: a blocked door shuts rooms (DR-043: allowed): the finished rooms nobody can get into, the one with the
        /// blocked door first, and what is wrong with it. False: no door is blocked that matters.
        /// </summary>
        public bool ShutRooms(List<Room> into, out string problem)
        {
            into.Clear(); problem = null;
            foreach (var l in RoomLayouts)
                foreach (var r in l.Rooms)
                {
                    if (!r.IsBuilt || !r.InUse) continue; // KI-226: a training room has no purpose
                    var s = l.Status(r);
                    if (s.Reached || !s.HasDoor) continue;
                    if (problem == null && s.Blocker != null) { problem = s.Problems[0]; into.Insert(0, r); }
                    else into.Add(r);
                }
            if (problem == null) into.Clear();
            return problem != null;
        }

        /// <summary>"Closed: Reception · Café" and why, on the next line (null: no blocked door shuts a room).</summary>
        public string ShutText()
        {
            var shut = new List<Room>();
            return ShutRooms(shut, out string problem) ? $"{ShutTitle(shut)}\n{problem}" : null;
        }

        public string ShutTitle(List<Room> shut) => "Closed: " + string.Join(" · ", shut.ConvertAll(r => LayoutOf(r.Id).Title(r)));

        /// <summary>The working reception people come in through (first one, west plot first; null if none).</summary>
        public Room Entrance
        {
            get
            {
                foreach (var p in PlotLayouts) { var e = p.Entrance; if (e != null) return e; }
                return null;
            }
        }

        /// <summary>Visitors × this: few come while there is no finished reception.</summary>
        public float ReceptionFactor => Rooms == null || HasWorkingRoom(RoomType.Reception) ? 1f : RoomRules.noReceptionVisitorFactor;
        /// <summary>SYS-002: receptionists at a working reception bring more visitors and new members.</summary>
        bool StaffedReception => Rooms != null && HasWorkingRoom(RoomType.Reception);
        public float ReceptionStaffVisitorFactor => StaffedReception ? 1f + Effects.staffVisitorBonus : 1f;
        public float ReceptionStaffJoinFactor => StaffedReception ? 1f + Effects.staffJoinBonus : 1f;

        /// <summary>Visitors a day the reception can receive (unlimited without a plot).</summary>
        public int ReceptionVisitorCap => Rooms == null ? int.MaxValue
            : (int)Math.Floor(RoomCapacity(RoomType.Reception) * Math.Max(0f, RoomRules.visitorsPerWaitingPlace) + 1e-4);

        int OpeningsRefund(List<RoomOpening> removed)
        {
            int sum = 0;
            if (removed != null) foreach (var o in removed) sum += (int)Math.Floor(o.Paid * RoomRules.refund);
            return sum;
        }

        static int ItemsRefund(List<PlacedItem> removed)
        {
            int sum = 0;
            if (removed != null) foreach (var i in removed) sum += i.Definition.SellValueFor(i.ColorIndex);
            return sum;
        }

        // ---------------------------------------------------------------- Walls (ROOM-004)

        /// <summary>What building (or removing) a straight run of walls from grid point (x0, y0) to (x1, y1) does (null
        /// without that zone).</summary>
        public WallPlan PlanWalls(int x0, int y0, int x1, int y1, bool remove, bool inHall = false) => Zone(inHall)?.PlanWalls(x0, y0, x1, y1, remove);

        /// <summary>DR-048: the same on a given layout (any plot or the hall floor).</summary>
        public WallPlan PlanWalls(RoomLayout zone, int x0, int y0, int x1, int y1, bool remove) => zone?.PlanWalls(x0, y0, x1, y1, remove);

        /// <summary>Taking a room down: its own walls (null without that room).</summary>
        public WallPlan PlanDemolishRoom(int roomId)
        {
            var zone = LayoutOf(roomId);
            var room = zone?.Find(roomId);
            return room == null ? null : zone.PlanDemolish(room);
        }

        /// <summary>Can this plan be carried out (rules, money)?</summary>
        public bool CanApplyWalls(WallPlan plan, Ledger ledger, out string reason)
        {
            if (plan == null) { reason = "This hall has no building plot"; return false; }
            if (!plan.Ok) { reason = RoomLayout.Describe(plan.Error); return false; }
            int need = plan.Net;
            if (need > 0 && (ledger == null || !ledger.CanAfford(need))) { reason = $"Need ${need - (ledger?.Money ?? 0):N0} more"; return false; }
            reason = null;
            return true;
        }

        /// <summary>Builds or removes the walls of a plan (made just now on this hall) and settles the money.</summary>
        public bool TryApplyWalls(WallPlan plan, bool inHall, Ledger ledger, out string reason) => TryApplyWalls(plan, Zone(inHall), ledger, out reason);

        public bool TryApplyWalls(WallPlan plan, RoomLayout zone, Ledger ledger, out string reason)
        {
            if (!CanApplyWalls(plan, ledger, out reason)) return false;
            if (zone == null || !zone.ApplyWalls(plan)) { reason = "The layout changed; try again"; return false; }
            int metres = plan.Segments.Count;
            if (plan.Cost > 0) ledger.TrySpend(plan.Cost, $"Built {metres} m of wall ({DisplayName})", FinanceCategory.Construction, Id);
            if (plan.Refund > 0) ledger.Add(plan.Refund, plan.Remove ? $"Took down {metres} m of wall ({DisplayName})" : $"Furniture / doors removed ({DisplayName})", FinanceCategory.Sales, Id);
            return true;
        }

        /// <summary>Builds (or removes) a straight run of walls.</summary>
        public bool TryWalls(int x0, int y0, int x1, int y1, bool remove, Ledger ledger, out WallPlan plan, out string reason, bool inHall = false)
        {
            plan = PlanWalls(x0, y0, x1, y1, remove, inHall);
            return TryApplyWalls(plan, inHall, ledger, out reason);
        }

        public bool CanDemolishRoom(int roomId, out string reason)
        {
            var plan = PlanDemolishRoom(roomId);
            if (plan == null) { reason = "No such room"; return false; }
            reason = plan.Ok ? null : plan.Error == WallError.NoWall ? "Its walls are shared with other rooms: take single walls down instead" : RoomLayout.Describe(plan.Error);
            return plan.Ok;
        }

        /// <summary>Takes down a room's own walls. <paramref name="refund"/>: money back.</summary>
        public bool TryDemolishRoom(int roomId, Ledger ledger, out int refund, out string reason)
        {
            refund = 0;
            if (!CanDemolishRoom(roomId, out reason)) return false;
            var plan = PlanDemolishRoom(roomId);
            if (!TryApplyWalls(plan, LayoutOf(roomId), ledger, out reason)) return false;
            refund = plan.Refund;
            return true;
        }

        // ---------------------------------------------------------------- Room design (ROOM-002)

        /// <summary>Can a door, street door, window or hall door go on this wall line of the plot (or the hall floor)?</summary>
        public bool CanPlaceOpening(OpeningKind kind, int x, int y, bool vertical, Ledger ledger, out int price, out string reason, bool inHall = false) =>
            CanPlaceOpening(Zone(inHall), kind, x, y, vertical, ledger, out price, out reason);

        public bool CanPlaceOpening(RoomLayout zone, OpeningKind kind, int x, int y, bool vertical, Ledger ledger, out int price, out string reason)
        {
            price = RoomRules.OpeningPrice(kind);
            if (zone == null) { reason = "This hall has no building plot"; return false; }
            var e = zone.CheckOpening(kind, x, y, vertical, out _, out _);
            if (e != OpeningError.None) { reason = RoomLayout.Describe(e); return false; }
            if (ledger == null || !ledger.CanAfford(price)) { reason = $"Need ${price - (ledger?.Money ?? 0):N0} more"; return false; }
            reason = null;
            return true;
        }

        public bool TryPlaceOpening(OpeningKind kind, int x, int y, bool vertical, Ledger ledger, out RoomOpening opening, out string reason, bool inHall = false) =>
            TryPlaceOpening(Zone(inHall), kind, x, y, vertical, ledger, out opening, out reason);

        public bool TryPlaceOpening(RoomLayout zone, OpeningKind kind, int x, int y, bool vertical, Ledger ledger, out RoomOpening opening, out string reason)
        {
            opening = null;
            if (!CanPlaceOpening(zone, kind, x, y, vertical, ledger, out int price, out reason)) return false;
            string what = RoomLayout.OpeningName(kind);
            if (price > 0 && !ledger.TrySpend(price, $"Fitted a {what} ({DisplayName})", FinanceCategory.Construction, Id)) { reason = "Not enough money"; return false; }
            opening = zone.AddOpening(kind, x, y, vertical, price);
            return true;
        }

        public int OpeningRefund(RoomOpening o) => o == null ? 0 : (int)Math.Floor(o.Paid * RoomRules.refund);

        public bool TryRemoveOpening(int openingId, Ledger ledger, out int refund)
        {
            refund = 0;
            var zone = LayoutOf(openingId);
            var o = zone?.FindOpening(openingId);
            if (o == null) return false;
            refund = OpeningRefund(o);
            zone.RemoveOpening(openingId);
            if (refund > 0) ledger.Add(refund, $"Removed a {RoomLayout.OpeningName(o.Kind)} ({DisplayName})", FinanceCategory.Sales, Id);
            return true;
        }

        /// <summary>Name plate: purpose (a non-shell room type, or Room = none) and an optional own name (2–24 characters).</summary>
        public bool CanSetRoomPlate(int roomId, RoomType purpose, string name, out string reason)
        {
            var room = FindRoom(roomId);
            if (room == null) { reason = "No such room"; return false; }
            var def = RoomRules.Find(purpose);
            if (def == null || (def.shell && purpose != RoomType.Room && purpose != RoomType.Corridor)) { reason = "Unknown purpose"; return false; }
            if (purpose == RoomType.Reception && LayoutOf(roomId).Plot.inHall) { reason = "The reception needs a street door: build it on the plot"; return false; }
            if (!Sells(def.unlockStep, def.crownOnly, out reason)) return false; // SHOP-001, REGION-001
            if (def.maxCount > 0 && room.Purpose != purpose && RoomCount(purpose) >= def.maxCount)
            { reason = def.maxCount == 1 ? $"The club has a {def.displayName.ToLowerInvariant()} already" : $"At most {def.maxCount} of these"; return false; }
            if (!string.IsNullOrWhiteSpace(name) && ClubNames.Clean(name) == null) { reason = $"Names need {ClubNames.MinLength}–{ClubNames.MaxLength} characters"; return false; }
            reason = null;
            return true;
        }

        public bool TrySetRoomPlate(int roomId, RoomType purpose, string name, out string reason)
        {
            if (!CanSetRoomPlate(roomId, purpose, name, out reason)) return false;
            LayoutOf(roomId).SetPurpose(FindRoom(roomId), purpose, string.IsNullOrWhiteSpace(name) ? null : ClubNames.Clean(name));
            return true;
        }

        /// <summary>Laying a new floor costs its price per m² (taking it up is free); wall colours are free.</summary>
        public int FloorPrice(Room room, int floor) => room == null || room.Floor == floor ? 0 : RoomRules.Floor(floor).pricePerM2 * room.Area;

        public bool TrySetRoomFinish(int roomId, int floor, int wall, Ledger ledger, out string reason)
        {
            var room = FindRoom(roomId);
            if (room == null) { reason = "No such room"; return false; }
            int floors = Math.Max(1, RoomRules.floors?.Count ?? 1);
            floor = Math.Max(0, Math.Min(floor, floors - 1));
            wall = Math.Max(0, Math.Min(wall, Math.Max(1, RoomRules.wallColours) - 1));
            int price = FloorPrice(room, floor);
            if (floor != room.Floor && !Sells(RoomRules.Floor(floor).unlockStep, RoomRules.Floor(floor).crownOnly, out reason)) return false; // SHOP-001, REGION-001
            if (price > 0 && (ledger == null || !ledger.CanAfford(price))) { reason = $"Need ${price - (ledger?.Money ?? 0):N0} more"; return false; }
            if (price > 0) ledger.TrySpend(price, $"New floor: {RoomRules.Floor(floor).name.ToLowerInvariant()} ({DisplayName})", FinanceCategory.Construction, Id);
            LayoutOf(roomId).SetFinish(room, floor, wall);
            reason = null;
            return true;
        }

        /// <summary>Can this room item go at (x, y, rotation) in the room's 0.5 m grid (rules, money)?</summary>
        public bool CanPlaceRoomItem(int roomId, EquipmentDefinition def, int x, int y, int rotation, Ledger ledger, out string reason, int colour = 0)
        {
            var room = FindRoom(roomId);
            if (room == null) { reason = "No such room"; return false; }
            if (def == null || def.IsAddon) { reason = "Not an item for a room"; return false; } // BUILD-010: any other item
            if (!Sells(def.unlockStep, def.crownOnly, out reason)) return false; // SHOP-001, REGION-001
            reason = LayoutOf(roomId).WhyNot(room, def, x, y, rotation); // KI-087: names what is in the way
            if (reason != null) return false;
            int price = def.PriceFor(colour);
            if (ledger == null || !ledger.CanAfford(price)) { reason = $"Need ${price - (ledger?.Money ?? 0):N0} more"; return false; }
            reason = null;
            return true;
        }

        public bool TryPlaceRoomItem(int roomId, EquipmentDefinition def, int x, int y, int rotation, Ledger ledger, out PlacedItem item, out string reason, int colour = 0)
        {
            item = null;
            if (!CanPlaceRoomItem(roomId, def, x, y, rotation, ledger, out reason, colour)) return false;
            if (!ledger.TrySpend(def.PriceFor(colour), $"Bought {def.displayName.ToLowerInvariant()} ({DisplayName})", FinanceCategory.Equipment, Id)) { reason = "Not enough money"; return false; }
            item = LayoutOf(roomId).PlaceItem(FindRoom(roomId), def, x, y, rotation, colour);
            return true;
        }

        public bool TryMoveRoomItem(int roomId, int itemId, int x, int y, int rotation, out string reason)
        {
            var zone = LayoutOf(roomId);
            var room = zone?.Find(roomId);
            var item = room?.Furniture.Find(itemId);
            if (item == null) { reason = "No such item"; return false; }
            reason = zone.WhyNot(room, item.Definition, x, y, rotation, itemId);
            if (reason != null) return false;
            reason = null;
            return zone.MoveItem(room, itemId, x, y, rotation);
        }

        public bool TrySellRoomItem(int roomId, int itemId, Ledger ledger, out int refund)
        {
            refund = 0;
            var zone = LayoutOf(roomId);
            var room = zone?.Find(roomId);
            if (room == null || !zone.RemoveItem(room, itemId, out var item)) return false;
            refund = item.Definition.SellValueFor(item.ColorIndex) + item.AddonSellValue; // BUILD-010: a table's add-ons go with it
            if (refund > 0) ledger.Add(refund, $"Sold {item.Definition.displayName.ToLowerInvariant()} ({DisplayName})", FinanceCategory.Sales, Id);
            if (item.Definition.isTable && Members > AdmissionLimit) Members = AdmissionLimit; // fewer tables: members above the limit leave
            return true;
        }

        // ---------------------------------------------------------------- Daily tick

        /// <summary>
        /// One in-game day: construction, happiness drift, members leaving / joining, visitors (some sign up),
        /// fees, visit income and upkeep.
        /// </summary>
        internal void AdvanceDay(Ledger ledger, int day = 0)
        {
            if (IsUpgrading)
            {
                UpgradeDaysLeft--;
                if (UpgradeDaysLeft <= 0) CompleteUpgrade();
            }
            foreach (var lay in RoomLayouts)
            {
                var finished = lay.AdvanceDay();
                if (finished != null) foreach (var r in finished) RoomFinished?.Invoke(r);
            }

            FollowFairPrices(); // ECO-002
            var rules = Rules;
            var b = EvaluateHappiness();
            MemberHappiness = Happiness.Drift(MemberHappiness, b.memberTarget, rules);
            VisitorHappiness = Happiness.Drift(VisitorHappiness, b.visitorTarget, rules);
            ManagerBoost = Happiness.DecayManagerBoost(ManagerBoost, rules); // CAM-003 / CAM-004: fades a little each day
            ManagerRepairToday = 0f;
            Interruptions = Happiness.DecayInterruptions(Interruptions, rules);

            int cap = Capacity;
            int rated = ClubRating.MemberLimit(AdmissionLimit, RatingFrom(b), RatingRules); // HAP-007
            int limit = Math.Min(JoinLimit, rated); // LOC-001: a saturated locality stops joins before the admission limit
            DriftTypes(b); // SYS-001
            int left = TypeLeaves(); // SYS-001: each type leaves by its own happiness
            left += Math.Max(RatingLeaves(rated), ShutOutLeaves()); // MAINT-011: no table to play on. HAP-007: a club short of facilities can't keep more than its rating draws
            // HAP-004: even happy members compare prices; a fee well above fair loses a few every day.
            float churnShare = Happiness.PriceChurnShare(MemberFee, FairMemberFee, rules);
            _priceChurnCarry += WeightedPriceChurn(churnShare);
            int priceLeft = Math.Min(Members, (int)Math.Floor(_priceChurnCarry));
            _priceChurnCarry -= priceLeft;
            if (churnShare <= 0f) _priceChurnCarry = 0f;
            RemovePriceChurn(priceLeft);
            left += priceLeft;
            int most = (int)Math.Floor(AllPlaces * Crowd.maxLimitFactor + 1e-4); // MAINT-011: closed tables lose members by and by, not all in one night
            if (Members > most) { left += Members - most; Members = most; } // structural maximum only

            // Joins fill up to the admission limit (may be above optimal); visitors only use places below optimal.
            float priceJoin = Happiness.PriceJoinFactor(MemberFee, FairMemberFee, rules);
            int joined;
            if (priceJoin >= 1f)
            {
                joined = Happiness.Joins(limit - Members, Definition.memberJoinRate * Effects.joinMultiplier * ReceptionStaffJoinFactor, MemberHappiness, rules);
                _priceJoinCarry = 0f;
            }
            else
            {
                // HAP-004: overpriced: few newcomers, counted with a carry (no "at least one a day" refilling the hall).
                _priceJoinCarry += Happiness.JoinsExpected(limit - Members, Definition.memberJoinRate * Effects.joinMultiplier * ReceptionStaffJoinFactor * priceJoin, MemberHappiness, rules);
                joined = Math.Max(0, Math.Min(limit - Members, (int)Math.Floor(_priceJoinCarry)));
                _priceJoinCarry -= joined;
            }
            AddJoins(joined); // SYS-001: split over the types by share and appeal

            // LOC-001: drop-ins come from the locality's interested people who aren't members yet (a full locality sends none).
            int visitorRoom = PotentialMembers == int.MaxValue ? cap - Members : Math.Min(cap - Members, Math.Max(0, PotentialMembers - Members));
            int visitors = Happiness.Visitors(visitorRoom, Current.visitorDemand * Effects.visitorMultiplier * rules.visitorFill * ReceptionFactor * ReceptionStaffVisitorFactor * ItemVisitorFactor, VisitorHappiness, VisitPrice, FairVisitPrice);
            visitors = Math.Min(visitors, Happiness.VisitorCap(Members, rules)); // HAP-004: drop-ins come where people play
            visitors = Math.Min(visitors, ReceptionVisitorCap);
            int converted = Happiness.Conversions(visitors, VisitorHappiness, limit - Members, rules);
            int memberIncome = MemberIncomePerDay;   // new sign-ups pay from tomorrow; today they paid a visit
            _mix[(int)MembershipType.Casual] += converted; // SYS-001: a visitor who signs up starts casual
            LastDayUpgrades = Upgrade(b); // SYS-001
            int visitIncome = visitors * VisitPrice;
            int cafeGuests = CafeGuests(Members, visitors); // ROOM-006
            int cafeIncome = CafeIncome(Members, visitors);
            LastDayCafeGuests = cafeGuests;
            int shopIncome = ShopIncome(Members, visitors); // ROOM-007
            int scoreboard = ScoreboardSponsor;
            LastDayShopIncome = shopIncome;
            UpdateVips(); // REGION-001: Crown Bay
            int vipIncome = VipIncomePerDay, studioPay = StudioPayPerDay;

            LastDayJoined = joined + converted;
            LastDayLeft = left;
            LastDayVisitors = visitors;
            LastDayIncome = memberIncome + visitIncome + cafeIncome + shopIncome + scoreboard + vipIncome + studioPay;
            int roomUpkeep = RoomUpkeep;
            LastDayUpkeep = UpkeepPerDay + roomUpkeep;
            ledger.Add(memberIncome, $"{DisplayName} membership fees", FinanceCategory.MemberFees, Id);
            if (vipIncome != 0) ledger.Add(vipIncome, $"{DisplayName} VIP members", FinanceCategory.Vip, Id);
            if (studioPay != 0) ledger.Add(studioPay, $"{DisplayName} TV show", FinanceCategory.Television, Id);
            if (visitIncome != 0) ledger.Add(visitIncome, $"{DisplayName} visitors", FinanceCategory.Visitors, Id);
            if (cafeIncome != 0) ledger.Add(cafeIncome, $"{DisplayName} café", FinanceCategory.Cafe, Id);
            if (shopIncome != 0) ledger.Add(shopIncome, $"{DisplayName} shop & vending", FinanceCategory.Shop, Id);
            if (scoreboard != 0) ledger.Add(scoreboard, $"{DisplayName} scoreboard advertising", FinanceCategory.Sponsors, Id);
            ledger.Add(-UpkeepPerDay, $"{DisplayName} upkeep", FinanceCategory.Upkeep, Id);
            if (roomUpkeep != 0) ledger.Add(-roomUpkeep, $"{DisplayName} rooms upkeep", FinanceCategory.Upkeep, Id);
            if (Tenure == HallTenure.Rented && RentPerDay > 0) ledger.Add(-RentPerDay, $"{DisplayName} rent", FinanceCategory.Rent, Id);
            ReplaceWaiting(ledger); // MAINT-009
            int closedBefore = BrokenTables;
            LastDayMaintenance = WearAndRepair();
            UseSupplies(ledger); // SYS-003
            LastDayTablesClosed = Math.Max(0, BrokenTables - closedBefore); // MAINT-011
            RollBreakdown(day); // MAINT-003: after the repairs, so it waits for someone to fix it
            if (LastDayMaintenance != 0) ledger.Add(-LastDayMaintenance, $"{DisplayName} maintenance staff", FinanceCategory.Maintenance, Id);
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
                casualMembers = _mix[0],
                competitiveMembers = _mix[2],
                vipMembers = VipMembers,
                casualHappiness = _typeHappiness[0],
                competitiveHappiness = _typeHappiness[2],
                upgradeDaysLeft = UpgradeDaysLeft,
                upgradeStagesPaid = _stagesPaid,
                lastDayIncome = LastDayIncome,
                lastDayUpkeep = LastDayUpkeep,
                lastDayVisitors = LastDayVisitors,
                lastDayJoined = LastDayJoined,
                lastDayLeft = LastDayLeft,
                lastDayMaintenance = LastDayMaintenance,
                maintenanceStaff = MaintenanceStaff,
                shutOutDays = ShutOutDays,
                balls = Balls,
                nets = Nets,
                manualRestock = !AutoRestock,
                admissionLimit = _admissionLimit,
                memberFee = MemberFee,
                visitPrice = VisitPrice,
                manualPrices = !AutoPrices,
                memberHappiness = MemberHappiness,
                visitorHappiness = VisitorHappiness,
                interruptions = Interruptions,
                hasLayout = true,
                nextItemId = Layout.NextId,
                localityId = LocalityId,
                size = Size == HallSize.Medium ? null : Size.ToString(),
                hallName = HallName,
                rented = Tenure == HallTenure.Rented,
                rentPerDay = RentPerDay,
                value = Value,
                boughtLevel = BoughtLevel,
                noticeEndDay = NoticeEndDay,
                priceChurnCarry = _priceChurnCarry, priceJoinCarry = _priceJoinCarry, // KI-168
                casualUpCarry = _casualUpCarry, regularUpCarry = _regularUpCarry,
                vipCarry = _vipCarry, ballCarry = _ballCarry,
            };
            data.floorColour = FloorColour; data.extras = _extras; // DECOR-001
            if (Rooms != null) { data.hasRooms = true; data.rooms = Rooms.ToSaveData(); }
            if (HallRooms != null) data.hallRooms = HallRooms.ToSaveData();
            foreach (var p in _sidePlots) data.sidePlots.Add(new SidePlotSaveData { side = (int)p.Plot.side, rooms = p.ToSaveData() });
            foreach (var i in Layout.Items)
            {
                var s = new PlacedItemSaveData { id = i.Id, equipmentId = i.Definition.id, x = i.X, y = i.Y, rotation = i.Rotation, colorIndex = i.ColorIndex, condition = i.Condition, age = i.Age, net = i.Net, aisle = i.Definition.staffAisle.y > 0f };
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
            UpgradeDaysLeft = IsMaxLevel ? 0 : Clamp(data.upgradeDaysLeft, 0, Math.Max(1, Next.constructionDays)); // KI-163: never longer than the work takes
            _stagesPaid = IsUpgrading ? 0 : Clamp(data.upgradeStagesPaid, 0, Math.Max(0, UpgradeStageCount - 1));
            RestoreLook(data); // DECOR-001
            LastDayIncome = data.lastDayIncome;
            LastDayUpkeep = data.lastDayUpkeep;

            if (data.hasLayout)
            {
                Layout.Clear();
                if (data.items != null)
                {
                    foreach (var s in data.items)
                    {
                        var def = equipmentLookup?.Invoke(s.equipmentId) ?? RoomRules.FindItem(s.equipmentId); // ROOM-003: room items on the hall floor
                        def = RoomLayout.SavedSize(def, s);
                        if (def == null) { warnings.Add($"{Id}: unknown equipment '{s.equipmentId}' skipped."); continue; }
                        if (!Layout.TryRestore(s.id, def, s.x, s.y, s.rotation, s.colorIndex, out var error))
                            warnings.Add($"{Id}: {def.displayName} #{s.id} could not be placed ({error}); skipped.");
                        else if (Layout.Find(s.id) is PlacedItem restored)
                        {
                            restored.Condition = s.condition >= 0f ? Math.Min(100f, s.condition) : 100f; // pre-v6: new
                            restored.Age = Math.Max(0f, s.age); restored.Net = s.net >= 0f ? Math.Min(100f, s.net) : 100f; // SYS-003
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

            // KI-162: before the members: tables in training rooms give places too.
            if (Rooms != null && data.hasRooms && data.rooms != null) Rooms.Restore(data.rooms, warnings, Id); // older saves keep the starter rooms
            if (HallRooms != null && data.hallRooms != null && data.hallRooms.designed) HallRooms.Restore(data.hallRooms, warnings, Id); // ROOM-003
            if (data.sidePlots != null) // DR-048 (empty in older saves)
                foreach (var s in data.sidePlots)
                {
                    var p = s == null ? null : PlotOn((PlotSide)s.side);
                    if (p != null && p != Rooms && s.rooms != null) p.Restore(s.rooms, warnings, Id);
                }

            VipMembers = Math.Max(0, data.vipMembers); // REGION-001; the next day trims it to the places
            _priceChurnCarry = Carry(data.priceChurnCarry); _priceJoinCarry = Carry(data.priceJoinCarry); // KI-168
            _casualUpCarry = Carry(data.casualUpCarry); _regularUpCarry = Carry(data.regularUpCarry);
            _vipCarry = Carry(data.vipCarry); _ballCarry = Carry(data.ballCarry);
            _admissionLimit = data.admissionLimit < 0 ? -1 : data.admissionLimit;
            Balls = data.balls >= 0 ? data.balls : Math.Max(0, Upkeep.startBalls); // SYS-003: older saves: the starting stock
            Nets = data.nets >= 0 ? data.nets : Math.Max(0, Upkeep.startNets);
            AutoRestock = !data.manualRestock;
            // KI-162: only an impossible number is cut. Broken tables, no balls or a lowered admission limit don't send members away,
            // so loading doesn't either (the day tick does what the rules say).
            int places = 0;
            foreach (var i in AllItems()) if (i.Definition.isTable) places += CapacityOf(i);
            Members = Clamp(data.members, 0, (int)Math.Floor(places * Crowd.maxLimitFactor + 1e-4));
            // Pre-v4 saves have no prices / happiness (-1): start at fair prices and the default happiness.
            MemberFee = data.memberFee >= 0 ? Clamp(data.memberFee, 0, MaxPrice) : FairMemberFee;
            VisitPrice = data.visitPrice >= 0 ? Clamp(data.visitPrice, 0, MaxPrice) : FairVisitPrice;
            AutoPrices = !data.manualPrices; // ECO-002: older saves follow the fair price from the next day
            MemberHappiness = data.memberHappiness >= 0f ? Math.Min(100f, data.memberHappiness) : Rules.startHappiness;
            RestoreMix(data); // SYS-001: older saves: everyone regular
            VisitorHappiness = data.visitorHappiness >= 0f ? Math.Min(100f, data.visitorHappiness) : Rules.startHappiness;
            Interruptions = Math.Max(0f, data.interruptions);
            LastDayVisitors = Math.Max(0, data.lastDayVisitors);
            LastDayJoined = Math.Max(0, data.lastDayJoined);
            LastDayLeft = Math.Max(0, data.lastDayLeft);
            LastDayMaintenance = Math.Max(0, data.lastDayMaintenance);
            ShutOutDays = Math.Max(0, data.shutOutDays);
            MaintenanceStaff = Clamp(data.maintenanceStaff, 0, MaxMaintenanceStaff); // MAINT-001: old saves have none (the old paid-maintenance switch is ignored)
            _called.Clear();
            LocalityId = string.IsNullOrEmpty(data.localityId) ? "home" : data.localityId; // pre-v9: the home hall
            HallName = string.IsNullOrEmpty(data.hallName) ? null : data.hallName;
            Tenure = data.rented ? HallTenure.Rented : HallTenure.Owned;
            RentPerDay = Math.Max(0, data.rentPerDay);
            Value = Math.Max(0, data.value);
            BoughtLevel = Math.Max(1, data.boughtLevel); // REGION-001: older saves: from level 1
            NoticeEndDay = data.noticeEndDay;
            Changed?.Invoke();
        }

        // ---------------------------------------------------------------- Build undo (KI-084)

        /// <summary>What the player built in this hall (equipment, rooms, walls, doors, furniture), for undo / redo.</summary>
        public LayoutSnapshot CaptureLayout()
        {
            var data = ToSaveData();
            return new LayoutSnapshot(data.items, data.nextItemId, Rooms != null ? data.rooms : null, data.hallRooms, data.sidePlots);
        }

        /// <summary>
        /// Puts the hall back as <paramref name="s"/> recorded it. Only what differs is touched: unchanged hall items
        /// keep their view, people and wear; a plot is rebuilt only if its rooms differ. Money is the caller's job.
        /// </summary>
        public void RestoreLayout(LayoutSnapshot s, Func<string, EquipmentDefinition> equipmentLookup)
        {
            if (s == null) return;
            var now = CaptureLayout();
            var warnings = new List<string>();
            // KI-153: a rebuilt room gets the old wear from the snapshot: items that are still there keep today's (a paid replacement too).
            var wear = new Dictionary<(RoomLayout, int, int), PlacedItem>();
            foreach (var lay in RoomLayouts) foreach (var r in lay.Rooms) foreach (var i in r.Furniture.Items) wear[(lay, r.Id, i.Id)] = i;
            // KI-168: the same for the building days: what still stands keeps today's progress.
            var progress = new Dictionary<RoomLayout, Dictionary<int, int>>();
            foreach (var lay in RoomLayouts) progress[lay] = lay.WallDays();
            if (Rooms != null && s.Rooms != null && now.RoomsKey != s.RoomsKey) Rooms.Restore(s.Rooms, warnings, Id);
            if (HallRooms != null && s.HallRooms != null && now.HallRoomsKey != s.HallRoomsKey) HallRooms.Restore(s.HallRooms, warnings, Id);
            if (s.SidePlots != null && now.SidePlotsKey != s.SidePlotsKey)
                foreach (var p in s.SidePlots)
                {
                    var plot = p == null ? null : PlotOn((PlotSide)p.side);
                    if (plot != null && plot != Rooms && p.rooms != null) plot.Restore(p.rooms, warnings, Id);
                }
            foreach (var lay in RoomLayouts) lay.KeepWallDays(progress[lay]);
            foreach (var lay in RoomLayouts)
                foreach (var r in lay.Rooms)
                    foreach (var i in r.Furniture.Items)
                        if (wear.TryGetValue((lay, r.Id, i.Id), out var old) && old != i && old.Definition == i.Definition)
                        { i.Condition = old.Condition; i.Age = old.Age; i.Net = old.Net; }
            if (now.ItemsKey != s.ItemsKey)
            {
                var want = new Dictionary<int, PlacedItemSaveData>();
                foreach (var d in s.Items) want[d.id] = d;
                var current = new List<PlacedItem>(Layout.Items);
                foreach (var item in current)
                    if (!want.TryGetValue(item.Id, out var d) || LayoutSnapshot.ItemKey(d) != LayoutSnapshot.ItemKey(item))
                        Layout.Remove(item.Id, out _);
                foreach (var d in s.Items)
                {
                    if (Layout.Find(d.id) != null) continue;
                    var def = equipmentLookup?.Invoke(d.equipmentId) ?? RoomRules.FindItem(d.equipmentId);
                    def = RoomLayout.SavedSize(def, d);
                    if (def == null || !Layout.TryRestore(d.id, def, d.x, d.y, d.rotation, d.colorIndex, out _)) continue;
                    var restored = Layout.Find(d.id);
                    restored.Condition = d.condition >= 0f ? Math.Min(100f, d.condition) : 100f;
                    restored.Age = Math.Max(0f, d.age); restored.Net = d.net >= 0f ? Math.Min(100f, d.net) : 100f;
                    if (d.addons != null)
                        foreach (var addonId in d.addons)
                        {
                            var a = equipmentLookup?.Invoke(addonId);
                            if (a != null) Layout.TrySetAddon(d.id, a);
                        }
                }
                Layout.EnsureNextId(s.NextItemId);
            }
            Changed?.Invoke();
        }

        /// <summary>KI-168: a saved running total is less than one whole member or ball; a damaged one starts again at 0.</summary>
        static float Carry(float v) => float.IsNaN(v) || float.IsInfinity(v) ? 0f : Math.Max(-1f, Math.Min(1f, v));

        static int RoundPrice(float v) => (int)Math.Round(v, MidpointRounding.AwayFromZero);
        static int Clamp(int v, int min, int max) => v < min ? min : v > max ? max : v;
    }
}
