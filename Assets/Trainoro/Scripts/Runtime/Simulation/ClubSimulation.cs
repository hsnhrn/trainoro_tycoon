using System;
using System.Collections.Generic;

namespace Trainoro.Simulation
{
    /// <summary>
    /// Root of the club simulation: day counter, ledger, facilities and the club (staff, squad, reputation, goals).
    /// Advanced one day at a time by whoever owns time (the bootstrap at runtime, tests directly).
    /// </summary>
    public sealed class ClubSimulation
    {
        public int Day { get; private set; } = 1;
        public Ledger Ledger { get; }
        public Club Club { get; }
        /// <summary>Last 30 days of members, happiness and reputation (HAP-003).</summary>
        public ClubHistory History { get; } = new ClubHistory();
        public IReadOnlyList<FacilityState> Facilities => _facilities;
        /// <summary>The hall the club trains in (first facility); drives reputation and training.</summary>
        /// <summary>ROOM-001 step 6 / MATCH-001: the hall whose tournament hall the club plays its home matches in (null = none).</summary>
        public FacilityState Venue { get; private set; }
        public FacilityState MainFacility => _facilities.Count > 0 ? _facilities[0] : null;

        /// <summary>Raised after all facilities have processed a new day (argument: new day).</summary>
        public event Action<int> DayAdvanced;
        /// <summary>Raised after a save has been applied.</summary>
        public event Action Restored;
        /// <summary>Raised when a tutorial goal is completed (goal, reward paid).</summary>
        public event Action<Goal> GoalCompleted;
        /// <summary>A hall was bought, rented, sold or closed (LOC-001).</summary>
        public event Action HallsChanged;
        /// <summary>A rented hall closed at the end of its notice (hall name).</summary>
        public event Action<string> HallClosed;

        /// <summary>
        /// Creates a new, empty hall (LOC-001): id, size and locality. Set by the bootstrap from the site catalog (phase B:
        /// each locality and size has its own site); tests set their own. Without it, no halls can be bought.
        /// </summary>
        public Func<string, HallSize, string, FacilityState> HallFactory { get; set; }
        public RegionSettings Region => Club.Settings.region ?? (Club.Settings.region = new RegionSettings());
        /// <summary>SYS-004: the club's league, rivals and tournaments.</summary>
        public League League { get; }
        /// <summary>League matches, prizes and their reputation effect. Off by default (tests); the game turns it on.</summary>
        public bool LeagueEnabled
        {
            get => _leagueEnabled;
            set
            {
                _leagueEnabled = value;
                Club.CompetitionPoints = value ? (Func<float>)League.ReputationPoints : null;
                Club.LeagueRef = value ? League : null;
            }
        }
        bool _leagueEnabled;
        public IReadOnlyList<PropertyListing> Listings => _listings;
        readonly List<PropertyListing> _listings = new List<PropertyListing>();
        int _nextHallNumber = 2, _nextListingId = 1, _nextListingDay;

        readonly List<FacilityState> _facilities = new List<FacilityState>();
        readonly Dictionary<string, FacilityState> _byId = new Dictionary<string, FacilityState>();

        readonly Func<string, EquipmentDefinition> _equipmentLookup;
        /// <summary>Finds equipment by id (the catalogue), for restoring layouts (ROOM-008 ready-made rooms).</summary>
        public Func<string, EquipmentDefinition> EquipmentLookup => _equipmentLookup;
        bool _started, _checkingGoals;

        /// <summary>Tutorial goals and their rewards. Off by default (tests); the game turns them on.</summary>
        public bool GoalsEnabled { get; set; }

        /// <param name="equipmentLookup">Resolves saved equipment ids (usually <c>EquipmentCatalog.Find</c>).</param>
        /// <param name="clubSettings">Staff / squad / reputation rules (defaults if null).</param>
        /// <param name="seed">RNG seed for candidates (fixed in tests; time-based for new games).</param>
        public ClubSimulation(int startingMoney, Func<string, EquipmentDefinition> equipmentLookup = null,
                              ClubSettings clubSettings = null, uint seed = 12345u)
        {
            Ledger = new Ledger(startingMoney);
            _equipmentLookup = equipmentLookup;
            Club = new Club(clubSettings, seed);
            Club.BindHalls(_facilities);
            League = new League(Club.Settings.league ?? (Club.Settings.league = new LeagueSettings()), seed ^ 0x5EA5u);
            Club.Changed += OnClubChanged;
            Ledger.MoneyChanged += (_, __, ___) => CheckGoals();
        }

        public void AddFacility(FacilityState facility)
        {
            if (facility == null) throw new ArgumentNullException(nameof(facility));
            if (_byId.ContainsKey(facility.Id))
                throw new InvalidOperationException($"Duplicate facility id '{facility.Id}'.");
            _byId.Add(facility.Id, facility);
            _facilities.Add(facility);
            if (facility.RoomRules.catalogLookup == null) facility.RoomRules.catalogLookup = _equipmentLookup; // BUILD-010: hall items in rooms
            facility.Changed += CheckGoals;
            facility.SetEffects(Club.EffectsFor(facility.Members));
        }

        public bool TryGetFacility(string id, out FacilityState facility) => _byId.TryGetValue(id, out facility);

        /// <summary>Creates the first candidate pool. Called automatically on the first day or by the bootstrap when no save loads.</summary>
        public void EnsureStarted()
        {
            if (_started) return;
            _started = true;
            Club.StartNew(Day, MainFacility);
        }

        public void AdvanceDay()
        {
            EnsureStarted();
            Day++;
            RefreshEffects();
            foreach (var f in _facilities) f.AdvanceDay(Ledger, Day);
            Club.AdvanceDay(Day, Ledger, MainFacility); // wages, training, reputation, candidates
            CloseHallsAtNotice();
            if (LeagueEnabled)
            {
                League.AdvanceDay(Day, Club, Ledger, MainFacility?.TrainingQuality ?? 1f); // SYS-004
                if (Day % 7 == 0) Club.Sponsors.MarketStep(Day, League, Club.Reputation); // DR-035: offers and moves follow results
            }
            if (Day >= _nextListingDay) RefreshListings();
            RefreshEffects();
            History.Record(Day, MainFacility, Club.Reputation);
            Ledger.Finance.CloseDay(Day);
            CheckGoals();
            DayAdvanced?.Invoke(Day);
        }

        // ---------------------------------------------------------------- Club actions (main hall rules)

        public int HallLevel => MainFacility?.Level ?? 1;

        public bool TryHireCoach(int candidateId, out string reason) => Club.TryHire(candidateId, HallLevel, Day, Ledger, out reason);
        public bool TryDismissCoach(int coachId, out string reason) => Club.TryDismiss(coachId, Ledger, out reason);
        /// <summary>SYS-002: hires a staff candidate into <paramref name="hall"/> / lets a staff member go.</summary>
        public bool TryHireStaff(int candidateId, FacilityState hall, out string reason)
        {
            bool ok = Club.TryHireStaff(candidateId, hall, Day, Ledger, out reason);
            if (ok) foreach (var f in _facilities) Club.SyncMaintenance(f); // MAINT-007
            return ok;
        }

        public bool TryDismissStaff(int staffId, out string reason)
        {
            bool ok = Club.TryDismissStaff(staffId, Ledger, out reason);
            if (ok) foreach (var f in _facilities) Club.SyncMaintenance(f); // MAINT-007
            return ok;
        }
        public bool TrySignPlayer(int candidateId, out string reason) => Club.TrySign(candidateId, Day, Ledger, out reason);
        public bool TryReleasePlayer(int playerId) => Club.TryRelease(playerId);
        /// <summary>PLAYER-002: talk to a squad player (+morale, once in 14 days).</summary>
        public bool TryTalkToPlayer(int playerId, out string reason) => Club.TryTalk(playerId, Day, out reason);
        public bool TrySignSponsor(int offerId, out string reason) => Club.TrySignSponsor(offerId, Day, Ledger, out reason);
        public void DeclineSponsor(int offerId) => Club.DeclineSponsor(offerId);
        /// <summary>Lends a coach to another hall or sends them home (LOC-001 Q3: costs morale and, when lent out, the home hall's happiness).</summary>
        public bool TryMoveCoach(int coachId, string toHallId, out string reason)
        {
            if (!Club.TryMoveCoach(coachId, toHallId, Day, out reason)) return false;
            RefreshEffects();
            return true;
        }

        void OnClubChanged()
        {
            RefreshEffects();
            CheckGoals(); // e.g. a signed player: the fee is paid before the player joins the squad
        }

        void RefreshEffects()
        {
            foreach (var f in _facilities) Club.SyncMaintenance(f); // MAINT-007: market-hired maintenance staff
            foreach (var f in _facilities)
            {
                var e = Club.EffectsFor(f, Day); // LOC-001: coaches working in this hall, minus a recent lend-out
                var l = Locality(f.LocalityId);
                if (l != null) e.priceMultiplier *= Math.Max(0.1f, l.incomeLevel); // LOC-001: richer localities pay more
                f.SetEffects(e);
            }
            // ROOM-006: club-wide effects of rooms in any hall (best physio, any office).
            float physio = 0f, computers = 1f, physioGain = 0f; RoomSettings office = null;
            var staffRules = Club.StaffSettings;
            foreach (var f in _facilities)
            {
                // SYS-002: physios in a hall with a working physio room raise its match bonus and the squad's training.
                int physioStars = f.Rooms != null && f.HasWorkingRoom(RoomType.Physio) ? Club.Staff.Stars(f.Id, StaffJob.Physio) : 0;
                float boost = staffRules.RoomBoost(f); // STAFF-003 / STAFF-004
                physio = Math.Max(physio, f.PhysioBonus * (1f + staffRules.PhysioMatchBonus(physioStars) * boost));
                physioGain = Math.Max(physioGain, staffRules.PhysioGainBonus(physioStars) * boost);
                if (f.Rooms == null || !f.HasWorkingRoom(RoomType.Office)) continue;
                if (office == null) office = f.RoomRules;
                computers = Math.Max(computers, f.OfficeComputerFactor); // ROOM-007: the best-equipped office
            }
            Club.SetPhysioGain(physioGain);
            Club.SetRoomEffects(physio, office != null, (office?.officeMoraleRecover ?? 0f) * computers, office?.officeAwayFactor ?? 1f);
            // ROOM-001 step 6: the club plays at home in its best tournament hall (most seats).
            FacilityState venue = null;
            foreach (var f in _facilities)
                if (f.HasTournamentHall && (venue == null || f.VenueSeats > venue.VenueSeats)) venue = f;
            Club.SetVenue(venue != null, venue?.VenueSeats ?? 0, venue?.VenueHomeBonus ?? 0f);
            Venue = venue;
            RefreshMarkets();
        }

        // ---------------------------------------------------------------- Localities and halls (LOC-001)

        public LocalityDefinition Locality(string id)
        {
            if (Region.localities == null) return null;
            foreach (var l in Region.localities) if (l != null && l.id == id) return l;
            return null;
        }

        public IEnumerable<FacilityState> HallsIn(string localityId)
        {
            foreach (var f in _facilities) if (f.LocalityId == localityId) yield return f;
        }

        /// <summary>People in a locality who would join the club, at today's reputation.</summary>
        public int LocalityPotential(string localityId) => LocalityDemand.Potential(Locality(localityId), Club.Reputation, Region);

        /// <summary>Members the club has in a locality (all its halls there).</summary>
        public int LocalityMembers(string localityId)
        {
            int n = 0;
            foreach (var f in HallsIn(localityId)) n += f.Members;
            return n;
        }

        /// <summary>Each hall may grow up to the locality's potential minus the members of the club's other halls there.</summary>
        void RefreshMarkets()
        {
            foreach (var f in _facilities)
            {
                var l = Locality(f.LocalityId);
                if (l == null) { f.SetMarket(int.MaxValue); continue; }
                int others = LocalityMembers(f.LocalityId) - f.Members;
                f.SetMarket(Math.Max(0, LocalityPotential(f.LocalityId) - others));
            }
        }

        /// <summary>
        /// New prices for every hall on the market (each listing period). DR-047: each site (locality + size) is one
        /// unique hall: it is listed once, and only while the club doesn't own or rent a hall there.
        /// </summary>
        public void RefreshListings()
        {
            var r = Region;
            _listings.Clear();
            _nextListingDay = Day + Math.Max(1, r.listingDays);
            if (r.localities == null) return;
            foreach (var l in r.localities)
            {
                if (l == null || l.home) continue;
                foreach (var size in SitesOf(l)) if (!HasHallAt(l.id, size)) AddListing(l, size);
            }
            HallsChanged?.Invoke();
        }

        static HallSize[] SitesOf(LocalityDefinition l) => l.sizes != null && l.sizes.Length > 0 ? l.sizes : new[] { HallSize.Medium };

        /// <summary>True if the club owns or rents a hall on this site (locality + size).</summary>
        public bool HasHallAt(string localityId, HallSize size)
        {
            foreach (var f in _facilities) if (f.LocalityId == localityId && f.Size == size) return true;
            return false;
        }

        /// <summary>The site's fixed name (DR-047); a generated street name if the region data has none.</summary>
        string SiteName(LocalityDefinition l, HallSize size) => l.HallName(size) ?? HallNames.Next(Club.Rng);

        void AddListing(LocalityDefinition l, HallSize size)
        {
            var r = Region;
            float sizePrice = Math.Max(0.1f, r.Size(size).priceFactor);
            int price = (int)Math.Round(r.mediumHallPrice * sizePrice * Math.Max(0.1f, l.priceLevel) * Club.Rng.Range(0.9f, 1.1f) / 500f) * 500;
            _listings.Add(new PropertyListing
            {
                Id = _nextListingId++, LocalityId = l.id, Name = SiteName(l, size), Price = price, Size = size,
                RentPerDay = LocalityDemand.RentPerDay(price, r), ExpiresDay = _nextListingDay,
            });
        }

        /// <summary>A site the club just left goes back on the market at once (DR-047).</summary>
        void RelistSite(string localityId, HallSize size)
        {
            var l = Locality(localityId);
            if (l == null || l.home || HasHallAt(localityId, size) || Array.IndexOf(SitesOf(l), size) < 0) return;
            if (_listings.Exists(x => x.LocalityId == localityId && x.Size == size)) return;
            AddListing(l, size);
        }

        /// <summary>
        /// Keeps the market to unique, unowned sites with their fixed names (older saves listed random names, two per
        /// locality, and lost the listing size).
        /// </summary>
        void TidyListings()
        {
            var seen = new HashSet<string>();
            _listings.RemoveAll(x =>
            {
                var l = Locality(x.LocalityId);
                if (l == null || l.home || Array.IndexOf(SitesOf(l), x.Size) < 0 || HasHallAt(x.LocalityId, x.Size)) return true;
                if (!seen.Add(x.LocalityId + "/" + x.Size)) return true;
                var name = l.HallName(x.Size);
                if (name != null) x.Name = name;
                return false;
            });
            // Sites the old market never listed (lost sizes) come back now rather than at the next period.
            if (_listings.Count == 0 || Region.localities == null) return;
            foreach (var l in Region.localities)
            {
                if (l == null || l.home) continue;
                foreach (var size in SitesOf(l))
                    if (!HasHallAt(l.id, size) && !_listings.Exists(x => x.LocalityId == l.id && x.Size == size)) AddListing(l, size);
            }
        }

        public bool CanTakeHall(PropertyListing listing, bool rent, out string reason)
        {
            if (listing == null || !_listings.Contains(listing)) { reason = "No longer available"; return false; }
            if (HallFactory == null) { reason = "Not available in this scene"; return false; }
            var l = Locality(listing.LocalityId);
            if (l == null) { reason = "Unknown locality"; return false; }
            if (Club.Reputation < l.minReputation) { reason = $"Needs reputation {l.minReputation}"; return false; }
            int cost = rent ? listing.RentPerDay * Math.Max(0, Region.rentDepositDays) : listing.Price;
            if (!Ledger.CanAfford(cost)) { reason = $"Need ${cost - Ledger.Money:N0} more"; return false; }
            reason = null;
            return true;
        }

        /// <summary>Buys (or rents) a listed hall: pays the price (or the deposit) and adds an empty, working hall.</summary>
        public bool TryTakeHall(int listingId, bool rent, out FacilityState hall, out string reason)
        {
            hall = null;
            var listing = _listings.Find(x => x.Id == listingId);
            if (!CanTakeHall(listing, rent, out reason)) return false;
            int cost = rent ? listing.RentPerDay * Math.Max(0, Region.rentDepositDays) : listing.Price;
            if (!Ledger.TrySpend(cost, rent ? $"Rent deposit {listing.Name}" : $"Bought {listing.Name}", FinanceCategory.Property))
            { reason = "Not enough money"; return false; }
            string id;
            do id = $"hall_{_nextHallNumber++}"; while (_byId.ContainsKey(id));
            hall = HallFactory(id, listing.Size, listing.LocalityId);
            hall.LocalityId = listing.LocalityId;
            hall.SetSize(listing.Size, Region.Size(listing.Size).upkeepFactor);
            hall.HallName = listing.Name;
            hall.Tenure = rent ? HallTenure.Rented : HallTenure.Owned;
            hall.RentPerDay = rent ? listing.RentPerDay : 0;
            hall.Value = rent ? 0 : listing.Price;
            hall.NoticeEndDay = -1;
            _listings.Remove(listing);
            AddFacility(hall);
            RefreshEffects();
            HallsChanged?.Invoke();
            CheckGoals();
            return true;
        }

        /// <summary>What selling an owned hall brings: its share of the price plus every item's sell value.</summary>
        public int SaleValue(FacilityState hall)
        {
            if (hall == null || hall == MainFacility || hall.Tenure != HallTenure.Owned) return 0;
            int v = (int)Math.Round(hall.Value * Region.sellValueShare);
            foreach (var i in hall.Layout.Items) v += i.Definition.SellValueFor(i.ColorIndex);
            return v;
        }

        /// <summary>Sells an owned hall now, or gives notice on a rented one (it closes after the notice days).</summary>
        public bool TryLeaveHall(string hallId, out string reason)
        {
            if (!_byId.TryGetValue(hallId, out var hall)) { reason = "Unknown hall"; return false; }
            if (hall == MainFacility) { reason = "The club's first hall can't be sold"; return false; }
            if (hall.Tenure == HallTenure.Rented)
            {
                if (hall.NoticeEndDay >= 0) { reason = $"Notice already given (closes on day {hall.NoticeEndDay})"; return false; }
                hall.NoticeEndDay = Day + Math.Max(0, Region.rentNoticeDays);
                reason = null;
                HallsChanged?.Invoke();
                return true;
            }
            int value = SaleValue(hall);
            Ledger.Add(value, $"Sold {hall.DisplayName}", FinanceCategory.Sales);
            RemoveHall(hall);
            RelistSite(hall.LocalityId, hall.Size);
            reason = null;
            return true;
        }

        void CloseHallsAtNotice()
        {
            for (int i = _facilities.Count - 1; i >= 1; i--)
            {
                var h = _facilities[i];
                if (h.Tenure != HallTenure.Rented || h.NoticeEndDay < 0 || Day < h.NoticeEndDay) continue;
                int refund = 0;
                foreach (var item in h.Layout.Items) refund += item.Definition.SellValueFor(item.ColorIndex);
                if (refund > 0) Ledger.Add(refund, $"Sold the equipment of {h.DisplayName}", FinanceCategory.Sales);
                string name = h.DisplayName;
                RemoveHall(h);
                RelistSite(h.LocalityId, h.Size);
                HallClosed?.Invoke(name);
            }
        }

        void RemoveHall(FacilityState hall)
        {
            _facilities.Remove(hall);
            _byId.Remove(hall.Id);
            hall.Changed -= CheckGoals;
            Club.HallRemoved(hall.Id, MainFacility?.Id);
            RefreshEffects();
            HallsChanged?.Invoke();
        }

        // ---------------------------------------------------------------- Goals

        public Goal CurrentGoal => Club.GoalIndex < Goals.All.Count ? Goals.All[Club.GoalIndex] : null;

        /// <summary>Completes goals in order while their target is met, paying each reward.</summary>
        public void CheckGoals()
        {
            if (!GoalsEnabled || _checkingGoals || MainFacility == null) return;
            _checkingGoals = true;
            try
            {
                Goal g;
                while ((g = CurrentGoal) != null && g.Progress(this) >= 1f)
                {
                    Club.GoalIndex++;
                    if (g.Reward != 0) Ledger.Add(g.Reward, $"Goal: {g.Title}", FinanceCategory.Rewards);
                    GoalCompleted?.Invoke(g);
                }
            }
            finally { _checkingGoals = false; }
        }

        // ---------------------------------------------------------------- Save / load

        public SaveData CreateSaveData()
        {
            var data = new SaveData
            {
                version = SaveData.CurrentVersion,
                savedAtUtc = DateTime.UtcNow.ToString("o"),
                day = Day,
                money = Ledger.Money,
                hasClub = true,
                club = Club.ToSaveData(),
                nextHallNumber = _nextHallNumber,
                nextListingId = _nextListingId,
                nextListingDay = _nextListingDay,
                league = League.ToSaveData(),
                finance = Ledger.Finance.ToSaveData(),
                history = History.ToSaveData(),
            };
            foreach (var f in _facilities) data.facilities.Add(f.ToSaveData());
            foreach (var l in _listings)
                data.listings.Add(new ListingSaveData { id = l.Id, localityId = l.LocalityId, name = l.Name, price = l.Price, rentPerDay = l.RentPerDay, expiresDay = l.ExpiresDay,
                                                       size = l.Size == HallSize.Medium ? null : l.Size.ToString() });
            return data;
        }

        /// <summary>
        /// Applies a save. Facilities not in the save keep their start values;
        /// saved ids with no matching facility are skipped and returned as warnings.
        /// Pre-v5 saves (no club) start the club fresh: reputation 0 and a new candidate pool.
        /// </summary>
        public List<string> Restore(SaveData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            var warnings = new List<string>();
            bool wasChecking = _checkingGoals;
            _checkingGoals = true; // no goal checks / rewards while half-loaded
            try { RestoreInner(data, warnings); }
            finally { _checkingGoals = wasChecking; }

            if (!data.hasClub)
            {
                // Pre-v5 saves: goals the club has already achieved are marked done without rewards.
                Goal g;
                while (MainFacility != null && (g = CurrentGoal) != null && g.Progress(this) >= 1f) Club.GoalIndex++;
            }
            Restored?.Invoke();
            return warnings;
        }

        void RestoreInner(SaveData data, List<string> warnings)
        {
            Day = Math.Max(1, data.day);
            Ledger.Restore(data.money);

            if (data.facilities != null)
            {
                foreach (var fd in data.facilities)
                {
                    if (fd == null || string.IsNullOrEmpty(fd.id)) { warnings.Add("Skipped facility entry without id."); continue; }
                    if (_byId.TryGetValue(fd.id, out var facility)) facility.Restore(fd, _equipmentLookup, warnings);
                    else if (HallFactory != null && !string.IsNullOrEmpty(fd.localityId))
                    {
                        // LOC-001: a hall the club bought or rented in another locality.
                        var size = FacilityState.ParseSize(fd.size);
                        var hall = HallFactory(fd.id, size, fd.localityId);
                        hall.SetSize(size, Region.Size(size).upkeepFactor);
                        AddFacility(hall);
                        hall.Restore(fd, _equipmentLookup, warnings);
                    }
                    else warnings.Add($"Saved facility '{fd.id}' does not exist in this scene; skipped.");
                }
            }

            _started = true;
            if (data.hasClub && data.club != null) Club.Restore(data.club, Day, MainFacility);
            else Club.StartNew(Day, MainFacility);
            foreach (var f in _facilities) Club.MigrateMaintenance(f, Day); // MAINT-007: older saves' worker counts
            Ledger.Finance.Restore(data.finance);
            History.Restore(data.history);
            _listings.Clear();
            if (data.listings != null)
                foreach (var l in data.listings)
                    if (l != null && Locality(l.localityId) != null)
                        _listings.Add(new PropertyListing { Id = l.id, LocalityId = l.localityId, Name = l.name, Price = l.price, RentPerDay = l.rentPerDay, ExpiresDay = l.expiresDay,
                                                          Size = FacilityState.ParseSize(l.size) });
            _nextHallNumber = Math.Max(2, data.nextHallNumber);
            _nextListingId = Math.Max(1, data.nextListingId);
            foreach (var l in _listings) _nextListingId = Math.Max(_nextListingId, l.Id + 1);
            _nextListingDay = data.nextListingDay; // 0 (pre-v9): new listings on the next day
            TidyListings();
            League.Restore(data.league);             // pre-v10: not started → the Local division starts tomorrow
            RefreshEffects();
        }
    }
}
