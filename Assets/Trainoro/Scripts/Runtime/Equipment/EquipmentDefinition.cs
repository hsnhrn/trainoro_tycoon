using System;
using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEngine;
using UnityEngine.Serialization;

namespace Trainoro
{
    /// <summary>Shop grouping and rule set of an equipment item. Order matters for existing assets (0 = Furniture).</summary>
    public enum EquipmentCategory { Furniture = 0, Table = 1, Separator = 2, Addon = 3, Room = 4 }

    /// <summary>ROOM-002: what a room item does in a room (its purpose needs some of them; capacity counts one).</summary>
    public enum RoomRole { None = 0, Locker = 1, Bench = 2, CoatRail = 3, ReceptionDesk = 4, WaitingChairs = 5, TrophyCabinet = 6, NoticeBoard = 7, Plant = 8, DoorMat = 9,
                           // ROOM-006
                           CafeCounter = 10, CafeTable = 11, GymMachine = 12, TreatmentBed = 13, OfficeDesk = 14, StorageShelf = 15, Shower = 16,
                           // ROOM-007: club items with their own effects (RoomSettings "Club items")
                           VendingMachine = 17, LoungeSeat = 18, TvScreen = 19, Computer = 20, InfoScreen = 21, ProShop = 22,
                           WaterCooler = 23, Scoreboard = 24, UmpireChair = 25,
                           // ROOM-001 step 6: tournament hall furniture (ART-012)
                           SpectatorStand = 26, CourtBarrier = 27, ScorerTable = 28, TeamBench = 29, WinnersPodium = 30, CompetitionTable = 31,
                           // STAFF-003: a chair staff sit on in their rooms (anyone elsewhere); an office table with equipment
                           StaffChair = 32, WorkDesk = 33, Kitchenette = 34, StaffTable = 35,
                           // REGION-001: Crown Bay's own furniture
                           VipSeat = 36, CrownDecor = 37, SpaPool = 38, StudioDesk = 39, StudioCamera = 40, LedWall = 41, RobotDock = 42, AcademyDesk = 43,
                           // SHOP-001: the club items the steps unlock
                           RentalRack = 44, MassageChair = 45, SpeedDisplay = 46, ChampionsWall = 47, FanShop = 48, SmoothieBar = 49, IceBath = 50, ReactionWall = 51, PressWall = 52 }

    /// <summary>BUILD-004: the slot a court add-on takes on a table (one of each per table).</summary>
    public enum AddonSlot { None = 0, Robot = 1, Basket = 2, Camera = 3 }

    /// <summary>A placeable item the player can buy for a hall (table, separator, bench, ...).</summary>
    [CreateAssetMenu(menuName = "Trainoro/Equipment Definition", fileName = "Equipment")]
    public class EquipmentDefinition : ScriptableObject
    {
        [Tooltip("Stable save id. Never change it once players have saves.")]
        public string id;
        public string displayName = "Item";
        [TextArea] public string description;
        public EquipmentCategory category;

        [Header("Economy")]
        [Min(0)] public int price = 100;
        [Range(0f, 1f), Tooltip("Share of the price returned when sold.")]
        public float sellRefund = 0.5f;

        [Header("Placement")]
        [Tooltip("Physical footprint in 0.5 m grid cells at rotation 0: x along world X, y along world Z.")]
        public Vector2Int footprint = new Vector2Int(2, 2);
        [FormerlySerializedAs("playZone")]
        [Tooltip("Tables only: optimal (green) play area in cells at rotation 0, centred on the footprint.")]
        public Vector2Int zoneOptimal;
        [Tooltip("Tables only: medium (yellow) play area. Members are a bit less happy.")]
        public Vector2Int zoneMedium;
        [Tooltip("Tables only: smallest (orange) play area. Less is too cramped (red) and cannot be placed. " +
                 "Nothing physical may be inside it and small zones may not overlap.")]
        public Vector2Int zoneSmall;
        [FormerlySerializedAs("minHallLevel")]
        [Range(1, ShopSteps.Count), Tooltip("SHOP-001: the club's step that unlocks it (1–5 hall levels, 6 second club, 7 National, 8 International, 9 Crown Bay).")]
        public int unlockStep = 1;
        [Tooltip("REGION-001: only Crown Bay (the Grand hall) can have it.")]
        public bool crownOnly;

        [Header("Table stats")]
        [Tooltip("Share of the level's members-per-table this table supports (full 1.0, mini 0.5).")]
        public float capacityFactor = 1f;
        [Tooltip("Table quality: raises the fair membership fee and training quality.")]
        public float quality = 1f;
        [Tooltip("SYS-003: how well it stands up to use: wear per day ÷ this, and it lasts this × longer (cheap 0.8, pro 1.4).")]
        public float durability = 1f;
        [Tooltip("SYS-003: days it lasts at durability 1 before it is worn out (0: the hall's default for its kind).")]
        public float lifeDays;

        [Header("Comfort")]
        [Min(0), Tooltip("Furniture: comfort points for member happiness (bench 1, ball basket 1, ...).")]
        public float comfort;

        [Min(0), Tooltip("Members who can wait here for a free table (bench 4, lounge 8). Covers overflow above the optimal member count.")]
        public int waitingPlaces;

        [Header("Court add-on (BUILD-004)")]
        [Tooltip("Add-ons only: the slot it takes on a table (robot at the table end, basket beside the table).")]
        public AddonSlot addonSlot;
        [Min(0), Tooltip("Add-ons only: training quality bonus for its court (0.2 = +20 %).")]
        public float trainingBonus;

        [Range(0f, 1f), Tooltip("SHOP-001: sponsors pay this much more per standing item (LED court boards), up to RoomSettings.ledBoardMaxSponsorBonus.")]
        public float sponsorBonus;

        [Header("Room item (ROOM-002)")]
        [Tooltip("Room items only: what it does in a room.")]
        public RoomRole roomRole;
        [Min(0), Tooltip("Room items only: places it gives (lockers in a locker bank, seats on waiting chairs).")]
        public int roomUnits;
        [Tooltip("Room items only: hangs on a wall (notice board): people walk past it.")]
        public bool onWall;
        [Tooltip("STAFF-004 room items only: a staff aisle inside the item's own footprint, from / to this depth in metres " +
                 "from its back edge (café counter: 0.25–1.30 between the back bar and the counter). Zero: none. Staff " +
                 "always have room there, and the aisle is no obstacle.")]
        public Vector2 staffAisle;
        [Tooltip("STAFF-008: the same item in its older, smaller size (not sold): what a saved club keeps where this one, which " +
                 "grew, has no room (the reception desk before it brought its staff aisle).")]
        public EquipmentDefinition smaller;
        [Tooltip("Room items only: lowest and highest point above the floor in metres, measured from the model by the room kit " +
                 "builder (0, 0 = not measured). KI-086: a wall item may hang over a floor item that ends below it.")]
        public Vector2 heightRange;

        [Header("Seats (people in the hall)")]
        [Tooltip("How far in front of the footprint's centre line people sit, in metres (sofa 0.3: deep seat; bench 0).")]
        public float seatForward;
        [Tooltip("Centre of the seating stretch along the item's length, from the footprint centre, in metres (sofa: next to the TV).")]
        public float seatAlongOffset;
        [Min(0), Tooltip("Length of the seating stretch in metres (0 = the whole footprint).")]
        public float seatLength;

        [Header("Presentation")]
        [Tooltip("Shop picture (rendered from the prefab by the builder).")]
        public Sprite icon;
        [Tooltip("Pivot at the footprint centre, on the floor; long side along +X at rotation 0.")]
        public GameObject prefab;
        [Tooltip("Materials the player can choose for ColorableRenderer parts (empty = fixed look).")]
        public List<Material> colorOptions = new List<Material>();
        public List<string> colorNames = new List<string>();
        [Tooltip("Price multiplier per colour (same order as colorOptions; missing = 1). E.g. Blue 1.0, Green 1.1, Black 1.2.")]
        public List<float> colorPriceFactors = new List<float>();
        [Tooltip("Shop picture per colour (rendered by the builder); falls back to icon.")]
        public List<Sprite> colorIcons = new List<Sprite>();

        public bool isTable => category == EquipmentCategory.Table;
        public bool IsRoomItem => category == EquipmentCategory.Room;
        public bool IsAddon => category == EquipmentCategory.Addon && addonSlot != AddonSlot.None;
        public bool HasPlayZone => isTable && ZoneSize(SpaceTier.Small).x > 0 && ZoneSize(SpaceTier.Small).y > 0;
        /// <summary>
        /// KI-086: may these two items share floor cells? Only a wall item over a floor item whose measured top is below the
        /// wall item's bottom (a notice board over a rower, a TV over a sofa; not over a locker).
        /// </summary>
        public static bool Stack(EquipmentDefinition a, EquipmentDefinition b)
        {
            if (a == null || b == null || a.onWall == b.onWall) return false;
            var wall = a.onWall ? a : b;
            var floor = a.onWall ? b : a;
            return floor.heightRange.y > 0f && wall.heightRange.x > 0f && floor.heightRange.y <= wall.heightRange.x + 0.02f;
        }

        public bool IsColorable =>colorOptions != null && colorOptions.Count > 1;
        public int SellValue => (int)Math.Floor(price * sellRefund);

        /// <summary>Purchase price in a colour (base price × that colour's factor, rounded).</summary>
        public int PriceFor(int colorIndex)
        {
            float f = colorPriceFactors != null && colorIndex >= 0 && colorIndex < colorPriceFactors.Count && colorPriceFactors[colorIndex] > 0f
                ? colorPriceFactors[colorIndex] : 1f;
            return (int)Math.Round(price * f, MidpointRounding.AwayFromZero);
        }

        /// <summary>Refund when selling an item of this colour.</summary>
        public int SellValueFor(int colorIndex) => (int)Math.Floor(PriceFor(colorIndex) * sellRefund);

        /// <summary>Shop picture for a colour.</summary>
        public Sprite IconFor(int colorIndex) =>
            colorIcons != null && colorIndex >= 0 && colorIndex < colorIcons.Count && colorIcons[colorIndex] != null ? colorIcons[colorIndex] : icon;

        /// <summary>Footprint size for a rotation step (0..3, multiples of 90°).</summary>
        public Vector2Int FootprintFor(int rotation) => Rotate(footprint, rotation);

        public GridRect RectAt(int x, int y, int rotation)
        {
            var size = FootprintFor(rotation);
            return new GridRect(x, y, size.x, size.y);
        }

        /// <summary>Zone size (rotation 0) for a tier. Missing medium/small sizes fall back to the next larger one.</summary>
        public Vector2Int ZoneSize(SpaceTier tier)
        {
            if (!isTable) return Vector2Int.zero;
            var opt = zoneOptimal;
            var med = zoneMedium.x > 0 && zoneMedium.y > 0 ? zoneMedium : opt;
            var small = zoneSmall.x > 0 && zoneSmall.y > 0 ? zoneSmall : med;
            switch (tier)
            {
                case SpaceTier.Optimal: return opt;
                case SpaceTier.Medium: return med;
                case SpaceTier.Small: return small;
                default: return Vector2Int.zero;
            }
        }

        /// <summary>Play zone of a tier for a footprint placed at (x, y); empty for items without one.</summary>
        public GridRect ZoneAt(int x, int y, int rotation, SpaceTier tier)
        {
            if (!HasPlayZone || tier == SpaceTier.None) return default;
            var f = FootprintFor(rotation);
            var z = Rotate(ZoneSize(tier), rotation);
            return new GridRect(x - (z.x - f.x) / 2, y - (z.y - f.y) / 2, z.x, z.y);
        }

        /// <summary>The reserved (small) zone: nothing physical may be inside it.</summary>
        public GridRect MinZoneAt(int x, int y, int rotation) => ZoneAt(x, y, rotation, SpaceTier.Small);

        /// <summary>"7×4 m" for a tier's zone.</summary>
        public string ZoneLabel(SpaceTier tier)
        {
            var z = ZoneSize(tier);
            return $"{z.x * HallLayout.CellSize:0.#}×{z.y * HallLayout.CellSize:0.#} m";
        }

        public string ColorName(int index) =>
            colorNames != null && index >= 0 && index < colorNames.Count ? colorNames[index] : $"Colour {index + 1}";

        static Vector2Int Rotate(Vector2Int size, int rotation) =>
            (rotation & 1) == 0 ? size : new Vector2Int(size.y, size.x);
    }
}
