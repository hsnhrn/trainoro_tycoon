using System;
using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Trainoro.Tests
{
    /// <summary>Creates in-memory definitions for tests and destroys them afterwards.</summary>
    public sealed class TestData : IDisposable
    {
        public const int GridWidth = 42, GridDepth = 26;

        readonly List<Object> _created = new List<Object>();

        public FacilityDefinition Hall { get; }
        /// <summary>Club table: 6×4 cells, zones 14×8 / 12×7 / 10×6, $400, quality 1.0, level 1, 3 colours.</summary>
        public EquipmentDefinition Table { get; }
        /// <summary>Competition table: like Table but $1,200, quality 1.25, level 3.</summary>
        public EquipmentDefinition ProTable { get; }
        /// <summary>Mini table: 4×2 cells, zones 10×6 / 9×5 / 8×4, $180, half capacity, quality 0.9.</summary>
        public EquipmentDefinition Mini { get; }
        /// <summary>Separator: 3×1 cells, $25.</summary>
        public EquipmentDefinition Barrier { get; }
        /// <summary>5×1 cell bench, $120, level 2, comfort 1.</summary>
        public EquipmentDefinition Bench { get; }
        public List<Material> Colours { get; } = new List<Material>();
        /// <summary>BUILD-004 ball robot add-on: $800, level 2, +20 % training, comfort 0.5.</summary>
        public EquipmentDefinition Robot { get; }
        /// <summary>BUILD-004 court basket add-on: $120, level 1, +5 % training, comfort 0.5.</summary>
        public EquipmentDefinition CourtBasket { get; }

        public TestData()
        {
            Hall = Track(ScriptableObject.CreateInstance<FacilityDefinition>());
            Hall.ApplyDefaults(); // L1: max 1 table × 10 members, $10 fee, $20 upkeep; join rate 0.25
            Hall.maintenance.faultChancePerDay = 0f; // MAINT-003: no random breakdowns unless a test asks for them
            (Hall.happiness ?? (Hall.happiness = new HappinessSettings())).rating.enabled = false; // HAP-007: older tests fill to the limit; ClubRatingTests turn it on
            for (int i = 0; i < 3; i++) Colours.Add(Track(new Material(Shader.Find("Hidden/InternalErrorShader"))));

            var full = new[] { new Vector2Int(14, 8), new Vector2Int(12, 7), new Vector2Int(10, 6) };
            Table = TableDef(CourtKitLayout.TableId, 400, 1, 1f, 1f, new Vector2Int(6, 4), full);
            ProTable = TableDef("table_competition", 1200, 3, 1.25f, 1f, new Vector2Int(6, 4), full);
            Mini = TableDef("table_mini", 180, 1, 0.9f, 0.5f, new Vector2Int(4, 2),
                            new[] { new Vector2Int(10, 6), new Vector2Int(9, 5), new Vector2Int(8, 4) });
            Barrier = Equipment(CourtKitLayout.SeparatorId, 25, new Vector2Int(3, 1), 1, EquipmentCategory.Separator);
            Bench = Equipment("bench", 120, new Vector2Int(5, 1), 2, EquipmentCategory.Furniture);
            Bench.comfort = 1f;
            Bench.waitingPlaces = 4;
            Robot = Addon("ball_robot", 800, 2, AddonSlot.Robot, 0.2f);
            CourtBasket = Addon("court_basket", 120, 1, AddonSlot.Basket, 0.05f);

            // ROOM-002 room items (footprints in 0.5 m cells, facing +Z).
            Locker = RoomItem("room.locker", 300, new Vector2Int(2, 1), RoomRole.Locker, 2);
            ChangingBench = RoomItem("room.bench", 150, new Vector2Int(3, 1), RoomRole.Bench, 3);
            Desk = RoomItem("room.desk", 800, new Vector2Int(4, 2), RoomRole.ReceptionDesk, 0);
            WaitingChairs = RoomItem("room.chairs", 250, new Vector2Int(4, 1), RoomRole.WaitingChairs, 3);
            Plant = RoomItem("room.plant", 60, new Vector2Int(1, 1), RoomRole.Plant, 0);
            CafeCounter = RoomItem("room.cafecounter", 900, new Vector2Int(4, 4), RoomRole.CafeCounter, 0);
            CafeCounter.staffAisle = new Vector2(0.25f, 1.30f); // STAFF-004: back bar, staff aisle, counter
            CafeTable = RoomItem("room.cafetable", 300, new Vector2Int(3, 3), RoomRole.CafeTable, 4);
            GymBike = RoomItem("room.bike", 700, new Vector2Int(2, 2), RoomRole.GymMachine, 1);
            TreatmentBed = RoomItem("room.physiobed", 800, new Vector2Int(4, 2), RoomRole.TreatmentBed, 1);
            OfficeDesk = RoomItem("room.officedesk", 400, new Vector2Int(3, 2), RoomRole.OfficeDesk, 1);
            Shelf = RoomItem("room.shelf", 250, new Vector2Int(2, 1), RoomRole.StorageShelf, 1);
            Shower = RoomItem("room.shower", 600, new Vector2Int(2, 2), RoomRole.Shower, 1);
            // ROOM-007 club items.
            Vending = RoomItem("room.vending.drinks", 1200, new Vector2Int(2, 2), RoomRole.VendingMachine, 0);
            Sofa = RoomItem("room.sofa", 600, new Vector2Int(4, 2), RoomRole.LoungeSeat, 3);
            Sofa.waitingPlaces = 3;
            Tv = RoomItem("room.tv", 800, new Vector2Int(3, 1), RoomRole.TvScreen, 0);
            Tv.onWall = true;
            Tv.heightRange = new Vector2(1.39f, 2.11f); // KI-086: measured like the real models
            Locker.heightRange = new Vector2(0f, 1.9f);
            GymBike.heightRange = new Vector2(0f, 1.15f);
            Computer = RoomItem("room.computer", 900, new Vector2Int(3, 3), RoomRole.Computer, 1);
            InfoScreen = RoomItem("room.infoscreen", 700, new Vector2Int(2, 1), RoomRole.InfoScreen, 0);
            InfoScreen.onWall = true;
            ProShop = RoomItem("room.proshop", 1100, new Vector2Int(3, 1), RoomRole.ProShop, 0);
            Cooler = RoomItem("room.water", 250, new Vector2Int(1, 1), RoomRole.WaterCooler, 0);
            Scoreboard = RoomItem("room.scoreboard", 2500, new Vector2Int(4, 1), RoomRole.Scoreboard, 0);
            Umpire = RoomItem("room.umpire", 350, new Vector2Int(2, 2), RoomRole.UmpireChair, 0);
            // ROOM-001 step 6: tournament hall furniture (small footprints so a small test room holds it all).
            CompTable = RoomItem("room.comptable", 1500, new Vector2Int(2, 2), RoomRole.CompetitionTable, 0);
            Stand = RoomItem("room.stand", 2400, new Vector2Int(2, 2), RoomRole.SpectatorStand, 15);
            CourtBarrier = RoomItem("room.barrier", 120, new Vector2Int(1, 1), RoomRole.CourtBarrier, 0);
            Scorer = RoomItem("room.scorer", 400, new Vector2Int(1, 1), RoomRole.ScorerTable, 0);
            Trophies = RoomItem("room.trophies", 600, new Vector2Int(2, 1), RoomRole.TrophyCabinet, 0);
            // STAFF-003: staff chair, office tables (1.4 × 1.25 m with their chair).
            StaffChair = RoomItem("room.staffchair", 120, new Vector2Int(1, 1), RoomRole.StaffChair, 1);
            ScreenTable = RoomItem(RoomSettings.ScreenTableId, 650, new Vector2Int(3, 3), RoomRole.WorkDesk, 1);
            PaperTable = RoomItem("room.worktable.paper", 450, new Vector2Int(3, 3), RoomRole.WorkDesk, 1);
            Kitchen = RoomItem("room.kitchenette", 1800, new Vector2Int(5, 3), RoomRole.Kitchenette, 0); // STAFF-004
            Kitchen.staffAisle = new Vector2(0.70f, 1.5f); // its own floor in front, open
            StaffTable = RoomItem("room.stafftable", 380, new Vector2Int(3, 3), RoomRole.StaffTable, 4);
            Hall.rooms.furniture = new List<EquipmentDefinition> { StaffChair, ScreenTable, PaperTable, Kitchen, StaffTable, Locker, ChangingBench, Desk, WaitingChairs, Plant,
                                                                    CafeCounter, CafeTable, GymBike, TreatmentBed, OfficeDesk, Shelf, Shower,
                                                                    Vending, Sofa, Tv, Computer, InfoScreen, ProShop, Cooler, Scoreboard, Umpire,
                                                                    CompTable, Stand, CourtBarrier, Scorer, Trophies };
        }

        /// <summary>ROOM-002: locker bank (2 lockers), changing bench, reception desk, waiting chairs (3 seats), plant.</summary>
        public EquipmentDefinition Locker { get; }
        public EquipmentDefinition ChangingBench { get; }
        public EquipmentDefinition Desk { get; }
        public EquipmentDefinition WaitingChairs { get; }
        public EquipmentDefinition Plant { get; }
        /// <summary>ROOM-006: café counter, café table (4 seats), exercise bike, treatment bed, office desk, shelf, shower stall.</summary>
        public EquipmentDefinition CafeCounter { get; }
        public EquipmentDefinition CafeTable { get; }
        public EquipmentDefinition GymBike { get; }
        public EquipmentDefinition TreatmentBed { get; }
        public EquipmentDefinition OfficeDesk { get; }
        public EquipmentDefinition Shelf { get; }
        public EquipmentDefinition Shower { get; }
        /// <summary>ROOM-007: vending machine, lounge sofa (3 seats), wall TV, computer, info screen, pro-shop rack, water cooler, scoreboard, umpire chair.</summary>
        public EquipmentDefinition Vending { get; }
        public EquipmentDefinition Sofa { get; }
        public EquipmentDefinition Tv { get; }
        public EquipmentDefinition Computer { get; }
        public EquipmentDefinition StaffChair { get; }
        public EquipmentDefinition ScreenTable { get; }
        public EquipmentDefinition PaperTable { get; }
        public EquipmentDefinition Kitchen { get; }
        public EquipmentDefinition StaffTable { get; }
        public EquipmentDefinition InfoScreen { get; }
        public EquipmentDefinition ProShop { get; }
        public EquipmentDefinition Cooler { get; }
        public EquipmentDefinition Scoreboard { get; }
        public EquipmentDefinition Umpire { get; }
        /// <summary>ROOM-001 step 6: competition table, spectator stand (15 seats), court barrier, scorer's table, trophy cabinet.</summary>
        public EquipmentDefinition CompTable { get; }
        public EquipmentDefinition Stand { get; }
        public EquipmentDefinition CourtBarrier { get; }
        public EquipmentDefinition Scorer { get; }
        public EquipmentDefinition Trophies { get; }

        EquipmentDefinition RoomItem(string id, int price, Vector2Int footprint, RoomRole role, int units)
        {
            var d = Equipment(id, price, footprint, 1, EquipmentCategory.Room);
            d.roomRole = role;
            d.roomUnits = units;
            return d;
        }

        EquipmentDefinition Addon(string id, int price, int minLevel, AddonSlot slot, float bonus)
        {
            var d = Equipment(id, price, new Vector2Int(1, 1), minLevel, EquipmentCategory.Addon);
            d.addonSlot = slot;
            d.trainingBonus = bonus;
            d.comfort = 0.5f;
            return d;
        }

        public EquipmentDefinition Equipment(string id, int price, Vector2Int footprint, int minLevel, EquipmentCategory category)
        {
            var d = Track(ScriptableObject.CreateInstance<EquipmentDefinition>());
            d.id = id;
            d.displayName = id;
            d.price = price;
            d.footprint = footprint;
            d.minHallLevel = minLevel;
            d.category = category;
            d.sellRefund = 0.5f;
            return d;
        }

        EquipmentDefinition TableDef(string id, int price, int minLevel, float quality, float capacity, Vector2Int footprint, Vector2Int[] zones)
        {
            var d = Equipment(id, price, footprint, minLevel, EquipmentCategory.Table);
            d.quality = quality;
            d.capacityFactor = capacity;
            d.zoneOptimal = zones[0];
            d.zoneMedium = zones[1];
            d.zoneSmall = zones[2];
            d.colorOptions = new List<Material>(Colours);
            d.colorNames = new List<string> { "Blue", "Green", "Black" };
            d.colorPriceFactors = new List<float> { 1f, 1.1f, 1.2f };
            return d;
        }

        public EquipmentDefinition Find(string id)
        {
            foreach (var d in new[] { Table, ProTable, Mini, Barrier, Bench, Robot, CourtBasket, Locker, ChangingBench, Desk, WaitingChairs, Plant,
                                     CafeCounter, CafeTable, GymBike, TreatmentBed, OfficeDesk, Shelf, Shower })
                if (d.id == id) return d;
            return null;
        }

        /// <summary>Cell for table <paramref name="i"/> so its zone tiles the grid: zones at x 0/14/28, y 0/8/16.</summary>
        public static Vector2Int TableCell(int i) => new Vector2Int((i % 3) * 14 + 4, (i / 3) * 8 + 2);

        /// <summary>Hall grid with <paramref name="tables"/> club tables whose zones tile from the bottom-left.</summary>
        public HallLayout Layout(int tables = 1)
        {
            var layout = new HallLayout(GridWidth, GridDepth);
            for (int i = 0; i < tables; i++)
            {
                var c = TableCell(i);
                if (!layout.TryPlace(Table, c.x, c.y, 0, out _, out var e))
                    throw new InvalidOperationException($"Test layout: {e}");
            }
            return layout;
        }

        public FacilityState Facility(int startLevel = 1, int startMembers = 3, int tables = 1, string id = "training_hall") =>
            new FacilityState(id, Hall, Layout(tables), startLevel, startMembers);

        T Track<T>(T obj) where T : Object
        {
            _created.Add(obj);
            return obj;
        }

        public void Dispose()
        {
            foreach (var o in _created) if (o != null) Object.DestroyImmediate(o);
            _created.Clear();
        }
    }
}
