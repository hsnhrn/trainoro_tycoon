using System;
using System.Collections.Generic;
using UnityEngine;

namespace Trainoro.Simulation
{
    /// <summary>
    /// ROOM-001/002: what is built on a hall's plot. <see cref="Room"/> and <see cref="Corridor"/> are the shells the player
    /// builds; the others are purposes a room gets on its name plate (Corridor is both). Saved by name; append only.
    /// </summary>
    public enum RoomType { Corridor = 0, Reception = 1, Changing = 2, Gym = 3, Cafe = 4, Physio = 5, Office = 6, Storage = 7, TournamentHall = 8, Room = 9, Showers = 10, StaffRoom = 11,
                           Academy = 12, Spa = 13, TvStudio = 14, RobotLab = 15 } // REGION-001: Crown Bay only

    /// <summary>ROOM-002: kinds of opening in a room wall.</summary>
    public enum OpeningKind { Door = 0, StreetDoor = 1, Window = 2, HallDoor = 3 }

    /// <summary>ROOM-002: a floor the player can lay in a room.</summary>
    [Serializable]
    public class FloorFinish
    {
        public string name = "Concrete";
        public int pricePerM2;
        [Tooltip("REGION-001: only Crown Bay can lay it.")]
        public bool crownOnly;
        [Tooltip("SHOP-001: the club's step that unlocks it.")]
        public int unlockStep = 1;
    }

    /// <summary>Price, size limits, upkeep and capacity of one room type.</summary>
    [Serializable]
    public class RoomTypeDef
    {
        public RoomType type;
        public string displayName = "Room";
        [TextArea] public string description;
        [Tooltip("Shortest side in metres (1 m plot cells).")]
        public int minSide = 3;
        public int minArea = 9;
        [Tooltip("0 = as many as fit.")]
        public int maxCount;
        [UnityEngine.Serialization.FormerlySerializedAs("minHallLevel"), Tooltip("SHOP-001: the club's step that unlocks it.")]
        public int unlockStep = 1;
        public int basePrice = 500;
        public int pricePerM2 = 40;
        [Tooltip("Daily upkeep per m² once built.")]
        public float upkeepPerM2 = 0.2f;
        [Tooltip("m² built per day (a new room is ready after ceil(area / this) days; 0 = at once).")]
        public float m2PerBuildDay = 25f;
        [Tooltip("m² per capacity unit (locker, waiting place, machine, seat…); 0 = no capacity.")]
        public float m2PerUnit;
        public string unitName = "";
        [Tooltip("Wall height in metres (the tournament hall is taller).")]
        public float height = 3.2f;

        [Header("Purpose (ROOM-002)")]
        [Tooltip("A shell the player builds (Room, Corridor); the others are purposes on a name plate.")]
        public bool shell;
        [Tooltip("Furniture the room needs before it works (None = nothing).")]
        public RoomRole requiredRole;
        [Tooltip("Furniture whose places are this purpose's capacity (None = none).")]
        public RoomRole capacityRole;
        [Tooltip("REGION-001: only Crown Bay (the Grand hall) can have it.")]
        public bool crownOnly;

        public int Capacity(int area) => m2PerUnit > 0f ? (int)Math.Floor(area / m2PerUnit + 1e-4) : 0;
        public int Price(int area) => basePrice + pricePerM2 * Math.Max(0, area);
        public int BuildDays(int area) => m2PerBuildDay > 0f ? (int)Math.Ceiling(area / m2PerBuildDay - 1e-4) : 0;
    }

    /// <summary>ROOM-001: the room catalogue and how rooms act on the hall (lives on <see cref="FacilityDefinition"/>).</summary>
    [Serializable]
    public class RoomSettings
    {
        public List<RoomTypeDef> types = Defaults();

        [Header("Refunds and changes")]
        [Range(0f, 1f), Tooltip("Share of the paid price returned when a room is demolished or made smaller.")]
        public float refund = 0.5f;
        [Range(0f, 1f), Tooltip("Share of the room's price paid to move it (rebuilding the walls).")]
        public float moveCost = 0.25f;

        [Header("Changing room")]
        [Tooltip("Share of members changing at the busiest time: lockers needed = members × this.")]
        public float changingPeakShare = 0.25f;
        [Tooltip("Member-target points lost without any changing room (less when it is only too small).")]
        public float changingPenalty = 20f;
        [Tooltip("ROOM-003: locker banks on the hall floor with no working changing room: at least this share of the penalty stays.")]
        public float hallLockerPenaltyFloor = 0.5f;

        [Header("Reception")]
        [Tooltip("Visitors × this while the hall has no finished reception.")]
        public float noReceptionVisitorFactor = 0.4f;
        [Tooltip("Drop-in visitors a day per waiting place at the reception (a small foyer limits a busy club).")]
        public float visitorsPerWaitingPlace = 10f;

        [Header("Café (ROOM-006)")]
        [Tooltip("Guests a café seat serves in a day.")]
        public float cafeGuestsPerSeat = 6f;
        [Range(0f, 1f), Tooltip("Share of the day's members + visitors who stop at the café.")]
        public float cafeGuestShare = 0.3f;
        [Tooltip("What a guest spends.")]
        public int cafeSpendPerGuest = 4;
        [Tooltip("Daily cost per café seat (staff, stock).")]
        public float cafeUpkeepPerSeat = 1f;
        [Tooltip("Member-target points while a café works.")]
        public float cafeHappiness = 5f;

        [Header("Gym, physio, office, storage (ROOM-006)")]
        [Tooltip("Training quality + this share per gym machine…")]
        public float gymBonusPerMachine = 0.02f;
        [Tooltip("…up to this share.")]
        public float gymMaxBonus = 0.1f;
        [Tooltip("League match bonus per treatment bed…")]
        public float physioBonusPerBed = 1f;
        [Tooltip("…up to this many points.")]
        public float physioMaxBonus = 2f;
        [Tooltip("STAFF-006: with a working office, the coaches of that hall do this much more (happiness bonus, squad training).")]
        public float officeCoachBonus = 0.1f;
        [Range(0f, 1f), Tooltip("Equipment wear × this with a working storage room.")]
        public float storageWearFactor = 0.9f;

        [Header("Showers (ROOM-006)")]
        [Tooltip("Share of members showering at the busiest time: showers wanted = members × this.")]
        public float showerPeakShare = 0.15f;
        [Tooltip("Member-target points when the showers cover everyone (less when too few).")]
        public float showerHappiness = 8f;

        [Header("Club items (ROOM-007)")]
        [Tooltip("Buyers a vending machine serves in a day…")]
        public float vendingBuyersPerMachine = 15f;
        [Range(0f, 1f), Tooltip("…of this share of the day's members + visitors.")]
        public float vendingShare = 0.15f;
        public int vendingSpend = 2;
        [Tooltip("Daily cost per vending machine (stock, power).")]
        public float vendingUpkeep = 1f;
        [Tooltip("Buyers a pro-shop rack serves in a day…")]
        public float shopBuyersPerRack = 8f;
        [Range(0f, 1f), Tooltip("…of this share of the day's members + visitors.")]
        public float shopShare = 0.05f;
        public int shopSpend = 6;
        [Tooltip("Daily cost per pro-shop rack (stock).")]
        public float shopUpkeep = 2f;
        [Tooltip("Member-target points per lounge sofa…")]
        public float loungeHappiness = 1.5f;
        [Tooltip("…counting at most this many sofas.")]
        public int loungeMaxCounted = 3;
        [Tooltip("Member-target points per water cooler…")]
        public float waterHappiness = 1f;
        [Tooltip("…counting at most this many coolers.")]
        public int waterMaxCounted = 2;
        [Tooltip("Café guests × (1 + this) with a TV in a working café.")]
        public float tvCafeBoost = 0.1f;
        [Tooltip("Member-target points with a TV in a working café.")]
        public float tvHappiness = 1f;
        [Tooltip("Office bonus × (1 + this per computer in a working office)…")]
        public float computerOfficeBoost = 0.25f;
        [Tooltip("…counting at most this many computers.")]
        public int computerMaxCounted = 2;
        [Tooltip("Visitors × (1 + this) with an info screen in a working reception.")]
        public float infoScreenVisitorBoost = 0.05f;
        [Tooltip("Daily sponsor money from a scoreboard on the hall floor (one counts).")]
        public int scoreboardSponsorPerDay = 8;
        [Tooltip("Visitors × (1 + this) with a scoreboard on the hall floor.")]
        public float scoreboardVisitorBoost = 0.03f;
        [Tooltip("Visitors × (1 + this per umpire chair on the hall floor, at most one per table).")]
        public float umpireVisitorBoost = 0.02f;

        [Header("Tournament hall (ROOM-001 step 6)")]
        [Tooltip("Court barrier panels a tournament hall needs before it works.")]
        public int tournamentMinBarriers = 4;
        [Tooltip("League match bonus at home matches with a working tournament hall…")]
        public float venueHomeBonus = 3f;
        [Tooltip("…plus this with a scorer's table in it and an umpire chair on the hall floor.")]
        public float venueOfficialsBonus = 1f;
        [Tooltip("Member and visitor happiness points with a trophy cabinet in a working tournament hall.")]
        public float trophyHappiness = 1f;

        [Header("LED wall (REGION-001)")]
        [Tooltip("Visitors × (1 + this) with a LED wall in the club.")]
        public float ledWallVisitorBoost = 0.05f;

        [Header("Crown Bay (REGION-001 phase 6)")]
        [Tooltip("VIP members one lounge or spa place serves; they pay the fair fee × vipFeeFactor.")]
        public int vipPerPlace = 4;
        public float vipFeeFactor = 3f;
        [Tooltip("Free VIP places filled on an average day; below vipHappiness VIPs leave instead.")]
        public float vipJoinRate = 0.06f;
        public float vipHappiness = 75f;
        [Tooltip("The TV studio's pay per day in each division (Local … International).")]
        public int[] tvPayByDivision = { 500, 1500, 4000, 10000 };
        [Tooltip("Sponsors pay this much more while the club has a working TV studio.")]
        public float tvSponsorBonus = 0.25f;
        [Tooltip("Young stars on trial every week, their potential, and how much better the squad trains (as the main club).")]
        public int academyTalents = 2;
        public Vector2Int academyPotential = new Vector2Int(85, 98);
        public float academyTrainingBonus = 0.25f;

        [Header("Items the shop's steps unlock (SHOP-001)")]
        [Tooltip("Racket rental: visitors a rack serves in a day, the share of the day's visitors who rent, what they pay.")]
        public float rentalPerRack = 12f;
        [Range(0f, 1f)] public float rentalShare = 0.5f;
        public int rentalSpend = 4;
        [Tooltip("Visitor-target points with a ball speed display (one counts).")]
        public float speedDisplayHappiness = 3f;
        [Tooltip("Member-target points with a champions wall (one counts), plus this per trophy the club has won, up to the maximum.")]
        public float championsHappiness = 1f;
        public float championsPerTrophy = 0.15f;
        public float championsMaxHappiness = 4f;
        [Tooltip("Fan shop: buyers a shop serves in a day, the share of the day's people who buy, what they spend, its daily cost.")]
        public float fanShopBuyers = 20f;
        [Range(0f, 1f)] public float fanShopShare = 0.12f;
        public int fanShopSpend = 12;
        public float fanShopUpkeep = 10f;
        [Range(0f, 1f), Tooltip("Share of the spectators of a home match who buy in the club's fan shop.")]
        public float fanShopMatchShare = 0.25f;
        [Tooltip("Smoothie bar: guests a bar serves in a day, the share of the day's people who drink one, what they spend, its daily cost.")]
        public float smoothieGuests = 35f;
        [Range(0f, 1f)] public float smoothieShare = 0.2f;
        public int smoothieSpend = 6;
        public float smoothieUpkeep = 8f;
        [Tooltip("Ice bath: league match bonus like a treatment bed (within physioMaxBonus), and the squad trains this much better (once per club).")]
        public float iceBathMatchBonus = 1f;
        public float iceBathTraining = 0.05f;
        [Tooltip("Training quality + this with a reaction light wall in a working gym, on top of gymMaxBonus (one counts).")]
        public float reactionWallBonus = 0.05f;
        [Tooltip("Sponsors pay this much more with a press wall (once per club).")]
        public float pressWallSponsorBonus = 0.2f;
        [Tooltip("The most the club's LED court boards together add to what sponsors pay.")]
        public float ledBoardMaxSponsorBonus = 0.2f;

        [Header("Room items, floors, doors and windows (ROOM-002)")]
        [Tooltip("Furniture the player can put in rooms (EquipmentDefinitions of category Room).")]
        public List<EquipmentDefinition> furniture = new List<EquipmentDefinition>();
        [Tooltip("Floors a room can get; the first is what a new room has.")]
        public List<FloorFinish> floors = DefaultFloors();
        [Tooltip("Number of wall colours (the swatches live in the room kit).")]
        public int wallColours = 8;
        public int doorPrice = 300;
        public int streetDoorPrice = 900;
        public int windowPrice = 400;
        [UnityEngine.Tooltip("ROOM-003: a 2 m double door in the hall's wall, from a room into the hall.")]
        public int hallDoorPrice = 600;

        [Header("Walls (ROOM-004)")]
        [Tooltip("Price of 1 m of wall.")]
        public int wallPricePerM = 60;
        [Tooltip("Metres of wall built per day (a run takes at least a day).")]
        public float wallMetresPerDay = 8f;
        [Tooltip("Price per m² of floor when walls close a new room (removing gives back the refund share).")]
        public int floorPricePerM2 = 30;
        [Tooltip("Closed spaces smaller than this (m²) are not rooms.")]
        public int minRoomArea = 2;

        /// <summary>ROOM-008: the ready-made rooms (code defaults, not saved in the asset).</summary>
        public List<RoomTemplate> Templates => _templates ?? (_templates = RoomTemplate.Defaults());
        [NonSerialized] List<RoomTemplate> _templates;

        public RoomTemplate FindTemplate(string id)
        {
            foreach (var t in Templates) if (t.id == id) return t;
            return null;
        }

        public EquipmentDefinition FindItem(string id)
        {
            if (furniture != null) foreach (var d in furniture) if (d != null && d.id == id) return d;
            if (furniture != null) foreach (var d in furniture) if (d != null && d.smaller != null && d.smaller.id == id) return d.smaller; // STAFF-008
            return catalogLookup?.Invoke(id); // BUILD-010: every item goes in a room (a table, a separator…)
        }

        /// <summary>BUILD-010: the game's whole equipment catalogue (set by the simulation), for items saved in rooms that
        /// are not on <see cref="furniture"/>.</summary>
        [NonSerialized] public Func<string, EquipmentDefinition> catalogLookup;

        /// <summary>BUILD-010: can this item stand on the open hall floor? Everything but wall items (they need a room's wall)
        /// and court add-ons (they go on a table). Where an item has an effect is <see cref="ItemWorks"/>.</summary>
        public static bool FitsHallFloor(EquipmentDefinition d) => d != null && !d.onWall && !d.IsAddon;

        /// <summary>
        /// ROOM-007: where a club item has its effect. <paramref name="purposes"/> = the working rooms it counts in
        /// (null = any working room); <paramref name="hallFloor"/> = it also counts standing on the hall floor.
        /// False for roles without an item effect of their own.
        /// </summary>
        static readonly RoomType[] CafeReception = { RoomType.Cafe, RoomType.Reception }, ReceptionOnly = { RoomType.Reception },
            CafeOnly = { RoomType.Cafe }, SpaOnly = { RoomType.Spa }, StudioOnly = { RoomType.TvStudio }, LabOnly = { RoomType.RobotLab }, AcademyOnly = { RoomType.Academy },
            OfficeOnly = { RoomType.Office }, NoRoom = new RoomType[0], StaffRoomOnly = { RoomType.StaffRoom },
            TournamentOnly = { RoomType.TournamentHall },
            PhysioOnly = { RoomType.Physio }, GymOnly = { RoomType.Gym }, CafeGym = { RoomType.Cafe, RoomType.Gym }, ReceptionTournament = { RoomType.Reception, RoomType.TournamentHall };

        public static bool ItemWorks(RoomRole role, out RoomType[] purposes, out bool hallFloor)
        {
            purposes = null; hallFloor = false;
            switch (role)
            {
                case RoomRole.VendingMachine:
                case RoomRole.WaterCooler: hallFloor = true; return true;
                case RoomRole.LoungeSeat: purposes = CafeReception; hallFloor = true; return true;
                case RoomRole.ProShop: purposes = ReceptionOnly; hallFloor = true; return true;
                // SHOP-001
                case RoomRole.RentalRack: purposes = ReceptionOnly; hallFloor = true; return true;
                case RoomRole.FanShop: purposes = ReceptionTournament; hallFloor = true; return true;
                case RoomRole.SmoothieBar: purposes = CafeGym; hallFloor = true; return true;
                case RoomRole.SpeedDisplay: case RoomRole.ChampionsWall: case RoomRole.PressWall: hallFloor = true; return true;
                case RoomRole.IceBath: purposes = PhysioOnly; return true;
                case RoomRole.ReactionWall: purposes = GymOnly; return true;
                case RoomRole.TvScreen: purposes = CafeOnly; return true;
                case RoomRole.Computer: purposes = OfficeOnly; return true;
                case RoomRole.Kitchenette: purposes = StaffRoomOnly; return true; // STAFF-004
                case RoomRole.InfoScreen: purposes = ReceptionOnly; return true;
                case RoomRole.VipSeat: case RoomRole.SpaPool: purposes = SpaOnly; return true; // REGION-001
                case RoomRole.StudioDesk: case RoomRole.StudioCamera: purposes = StudioOnly; return true;
                case RoomRole.RobotDock: purposes = LabOnly; return true;
                case RoomRole.AcademyDesk: purposes = AcademyOnly; return true;
                case RoomRole.LedWall: hallFloor = true; return true;
                case RoomRole.Scoreboard:   // KI-099: match-day items: on the hall floor or in a tournament hall
                case RoomRole.UmpireChair: purposes = TournamentOnly; hallFloor = true; return true;
                case RoomRole.SpectatorStand:
                case RoomRole.CourtBarrier:
                case RoomRole.ScorerTable:
                case RoomRole.TeamBench:
                case RoomRole.WinnersPodium:
                case RoomRole.CompetitionTable: purposes = TournamentOnly; return true;
                default: return false;
            }
        }

        /// <summary>STAFF-003: rooms whose staff chairs and office tables are for the staff only (their work rooms and the staff room).</summary>
        public static bool StaffOnlySeat(RoomType purpose) =>
            purpose == RoomType.Reception || purpose == RoomType.Cafe || purpose == RoomType.Physio
            || purpose == RoomType.Office || purpose == RoomType.StaffRoom;

        /// <summary>STAFF-003: the screen office table (a computer on an office table).</summary>
        public const string ScreenTableId = "room.worktable.screen";

        /// <summary>
        /// STAFF-003: does this item count as <paramref name="role"/>? Its own role, and an office table also counts as an
        /// office desk (in an office) and the screen one as a computer.
        /// </summary>
        public static bool CountsAs(EquipmentDefinition d, RoomRole role)
        {
            if (d == null) return false;
            if (d.roomRole == role) return true;
            if (d.roomRole == RoomRole.StaffTable) return role == RoomRole.StaffChair; // STAFF-004: its 4 chairs are rest places
            if (d.roomRole != RoomRole.WorkDesk) return false;
            return role == RoomRole.OfficeDesk || (role == RoomRole.Computer && d.id == ScreenTableId);
        }

        /// <summary>ROOM-007: does a club item work in this room (by its purpose)? True for items without a rule.</summary>
        public static bool ItemWorksIn(RoomRole role, RoomType purpose)
        {
            if (!ItemWorks(role, out var purposes, out _)) return true;
            if (purposes == null) return true;
            foreach (var p in purposes) if (p == purpose) return true;
            return false;
        }

        /// <summary>The room items the hall's shop sells.</summary>
        public IEnumerable<EquipmentDefinition> HallFloorItems()
        {
            if (furniture != null) foreach (var d in furniture) if (FitsHallFloor(d)) yield return d;
        }

        public EquipmentDefinition FirstItem(RoomRole role)
        {
            if (furniture != null) foreach (var d in furniture) if (d != null && d.roomRole == role) return d;
            return null;
        }

        public FloorFinish Floor(int index) =>
            floors != null && floors.Count > 0 ? floors[Math.Max(0, Math.Min(index, floors.Count - 1))] : new FloorFinish();

        public int OpeningPrice(OpeningKind kind) => kind == OpeningKind.StreetDoor ? streetDoorPrice : kind == OpeningKind.Window ? windowPrice
            : kind == OpeningKind.HallDoor ? hallDoorPrice : doorPrice;

        /// <summary>
        /// The purpose a typed name means ("Gym", "cafe", "Showers", "physio"…), or null. Lets a player who writes the
        /// purpose into the name box get that purpose, not just a plate with that name.
        /// </summary>
        public RoomTypeDef PurposeNamed(string name)
        {
            string n = Plain(name);
            if (n.Length < 3) return null;
            foreach (var d in Purposes())
            {
                string full = Plain(d.displayName), first = full.Split(' ')[0], type = Plain(d.type.ToString());
                if (n == full || n == first || n == type || n == first + "s" || n + "s" == first || n == type + "s" || n + "s" == type) return d;
            }
            return null;
        }

        static string Plain(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "";
            var sb = new System.Text.StringBuilder();
            foreach (char c in s.Normalize(System.Text.NormalizationForm.FormD))
            {
                if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.NonSpacingMark) continue;
                sb.Append(char.ToLowerInvariant(c));
            }
            return string.Join(" ", sb.ToString().Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries));
        }

        /// <summary>Purposes a room can get on its name plate.</summary>
        public IEnumerable<RoomTypeDef> Purposes()
        {
            foreach (var d in All()) if (!d.shell) yield return d;
        }

        public static List<FloorFinish> DefaultFloors() => new List<FloorFinish>
        {
            new FloorFinish { name = "Concrete", pricePerM2 = 0 },
            new FloorFinish { name = "Tiles", pricePerM2 = 25 },
            new FloorFinish { name = "Sports vinyl", pricePerM2 = 30 },
            new FloorFinish { name = "Wood", pricePerM2 = 40 },
            new FloorFinish { name = "Carpet", pricePerM2 = 20 },
            new FloorFinish { name = "Marble", pricePerM2 = 150, crownOnly = true, unlockStep = ShopSteps.Crown }, // REGION-001
            new FloorFinish { name = "Black and gold", pricePerM2 = 260, crownOnly = true, unlockStep = ShopSteps.Crown },
            new FloorFinish { name = "LED court", pricePerM2 = 450, crownOnly = true, unlockStep = ShopSteps.Crown },
        };

        public RoomTypeDef Find(RoomType type)
        {
            if (types != null) foreach (var t in types) if (t != null && t.type == type) return t;
            // A type added after the asset was saved: use its code default.
            foreach (var t in _defaults ?? (_defaults = Defaults())) if (t.type == type) return t;
            return null;
        }

        /// <summary>Every type the player can build (asset entries first, then newer code defaults).</summary>
        public IEnumerable<RoomTypeDef> All()
        {
            foreach (RoomType type in Enum.GetValues(typeof(RoomType)))
            {
                var d = Find(type);
                if (d != null) yield return d;
            }
        }

        static List<RoomTypeDef> _defaults;

        public static List<RoomTypeDef> Defaults() => new List<RoomTypeDef>
        {
            new RoomTypeDef { type = RoomType.Corridor, displayName = "Corridor", description = "Joins rooms together. No effect of its own.",
                              shell = true, minSide = 2, minArea = 4, basePrice = 0, pricePerM2 = 20, upkeepPerM2 = 0.05f, m2PerBuildDay = 40f },
            new RoomTypeDef { type = RoomType.Room, displayName = "Room", description = "An empty room: add doors, windows, a floor and furniture, then give it a name plate.",
                              shell = true, minSide = 3, minArea = 9, basePrice = 600, pricePerM2 = 45, upkeepPerM2 = 0.2f, m2PerBuildDay = 25f },
            new RoomTypeDef { type = RoomType.Reception, displayName = "Reception", description = "The club's entrance: needs a reception desk and a street door. Waiting chairs give waiting places; without a working reception few visitors come.",
                              maxCount = 1, requiredRole = RoomRole.ReceptionDesk, capacityRole = RoomRole.WaitingChairs, unitName = "waiting places" },
            new RoomTypeDef { type = RoomType.Changing, displayName = "Changing room", description = "Needs lockers: members want one at busy times. Benches and coat rails make it nicer.",
                              requiredRole = RoomRole.Locker, capacityRole = RoomRole.Locker, unitName = "lockers" },
            // ROOM-006
            new RoomTypeDef { type = RoomType.Cafe, displayName = "Café", description = "Needs a café counter; café tables give seats. Members and visitors stop for a drink after playing: income per guest, and members like it.",
                              requiredRole = RoomRole.CafeCounter, capacityRole = RoomRole.CafeTable, unitName = "seats" },
            new RoomTypeDef { type = RoomType.Gym, displayName = "Gym", description = "Needs gym machines (exercise bike, weight bench, mat, treadmill, rowing machine, dumbbells). Players warm up here: training quality +2 % per machine, up to +10 %.",
                              requiredRole = RoomRole.GymMachine, capacityRole = RoomRole.GymMachine, unitName = "machines" },
            new RoomTypeDef { type = RoomType.Physio, displayName = "Physio room", description = "Needs a treatment bed. The squad recovers better: +1 league match bonus per bed, up to +2.",
                              requiredRole = RoomRole.TreatmentBed, capacityRole = RoomRole.TreatmentBed, unitName = "beds" },
            new RoomTypeDef { type = RoomType.Office, displayName = "Office", description = "Needs an office desk. The coaches of this club plan their sessions here and do more.",
                              requiredRole = RoomRole.OfficeDesk, capacityRole = RoomRole.OfficeDesk, unitName = "desks" },
            new RoomTypeDef { type = RoomType.Storage, displayName = "Storage", description = "Needs a storage shelf. Kit is stored properly: equipment wears 10 % slower.",
                              requiredRole = RoomRole.StorageShelf, capacityRole = RoomRole.StorageShelf, unitName = "shelves" },
            // ROOM-001 step 6
            new RoomTypeDef { type = RoomType.TournamentHall, displayName = "Tournament hall", description = "Needs a competition table, at least 4 court barriers and a spectator stand (stands give seats). Home league matches are played here in front of paying spectators with a home advantage, and the club hosts the tournaments.",
                              minSide = 8, minArea = 96, maxCount = 1, basePrice = 4000, pricePerM2 = 60, upkeepPerM2 = 0.3f, m2PerBuildDay = 20f, height = 5f,
                              requiredRole = RoomRole.CompetitionTable, capacityRole = RoomRole.SpectatorStand, unitName = "seats" },
            new RoomTypeDef { type = RoomType.Showers, displayName = "Shower room", description = "Needs shower stalls (they also count in a changing room). Members like a shower after playing: happier when there are enough.",
                              requiredRole = RoomRole.Shower, capacityRole = RoomRole.Shower, unitName = "showers" },
            // STAFF-003
            new RoomTypeDef { type = RoomType.StaffRoom, displayName = "Staff room", description = "Needs a staff chair or a staff table. The hall staff take their breaks here: reception, café, physio and cleaners all work 10 % better, 15 % with a staff kitchen. Sofas are rest places too.",
                              minSide = 3, minArea = 9, maxCount = 1, requiredRole = RoomRole.StaffChair, capacityRole = RoomRole.StaffChair, unitName = "rest places" },
            // REGION-001: only at Crown Bay
            new RoomTypeDef { type = RoomType.Academy, displayName = "Star academy", crownOnly = true, unlockStep = ShopSteps.Crown, maxCount = 1, basePrice = 0,
                              description = "Needs an academy desk. A young star with rare potential comes for a trial every week, and the squad trains 25 % better while this is your main club.",
                              requiredRole = RoomRole.AcademyDesk, capacityRole = RoomRole.AcademyDesk, unitName = "desks" },
            new RoomTypeDef { type = RoomType.Spa, displayName = "VIP lounge & spa", crownOnly = true, unlockStep = ShopSteps.Crown, maxCount = 1, basePrice = 0,
                              description = "Needs a hot tub or sauna; the table tennis bar and ball chairs add places. Every place serves VIP members, who pay three times the normal fee.",
                              requiredRole = RoomRole.SpaPool, capacityRole = RoomRole.VipSeat, unitName = "lounge places" },
            new RoomTypeDef { type = RoomType.TvStudio, displayName = "TV studio", crownOnly = true, unlockStep = ShopSteps.Crown, maxCount = 1, basePrice = 0,
                              description = "Needs a studio desk; without a TV camera it earns half. The club's own show pays every day, more in a higher division, and sponsors pay 25 % more.",
                              requiredRole = RoomRole.StudioDesk, capacityRole = RoomRole.StudioCamera, unitName = "cameras" },
            new RoomTypeDef { type = RoomType.RobotLab, displayName = "Robot lab", crownOnly = true, unlockStep = ShopSteps.Crown, maxCount = 1, basePrice = 0,
                              description = "Needs a robot dock. Every dock is home to a humanoid robot that plays table tennis in the hall, against another robot or your members.",
                              requiredRole = RoomRole.RobotDock, capacityRole = RoomRole.RobotDock, unitName = "robots" },
        };
    }
}
