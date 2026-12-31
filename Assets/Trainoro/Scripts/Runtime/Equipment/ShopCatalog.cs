using System.Collections.Generic;
using UnityEngine;

namespace Trainoro
{
    /// <summary>BUILD-010: shop tabs, by what an item is (not where it goes: every item goes anywhere).</summary>
    public enum ShopGroup { Tables = 0, Barriers = 1, Seating = 2, MatchDay = 3, Sport = 4, CafeShop = 5, ClubRooms = 6, Decor = 7, Addons = 8 }

    /// <summary>
    /// BUILD-010 / DR-063: one catalogue. Every item has one shop tab; items that were sold twice (a hall model and a
    /// tournament-hall model of the same thing) are one shop card with two looks, and both looks do the same job.
    /// </summary>
    public static class ShopCatalog
    {
        public static readonly (ShopGroup group, string title)[] Groups =
        {
            (ShopGroup.Tables, "Tables"), (ShopGroup.Barriers, "Barriers"), (ShopGroup.Seating, "Seating"),
            (ShopGroup.MatchDay, "Match day"), (ShopGroup.Sport, "Sport & gym"), (ShopGroup.CafeShop, "Café & shop"),
            (ShopGroup.ClubRooms, "Club rooms"), (ShopGroup.Decor, "Decor & screens"), (ShopGroup.Addons, "Court add-ons"),
        };

        public static string TitleOf(ShopGroup g) { foreach (var (group, title) in Groups) if (group == g) return title; return ""; }

        /// <summary>A family: one shop card, its looks in order (the first is shown first).</summary>
        public sealed class Family
        {
            public string key, title;
            public string[] ids, looks;
        }

        public static readonly Family[] Families =
        {
            new Family { key = "barrier", title = "Barrier", ids = new[] { "barrier", "room.barrier" }, looks = new[] { "Separator", "Court barrier" } },
            new Family { key = "comptable", title = "Competition table", ids = new[] { "table_competition", "room.comptable" }, looks = new[] { "Classic", "Tournament" } },
            new Family { key = "scorer", title = "Scorer's table", ids = new[] { "scorer_desk", "room.scorer" }, looks = new[] { "Desk", "Table" } },
            new Family { key = "bench", title = "Bench", ids = new[] { "bench", "room.teambench" }, looks = new[] { "Spectator bench", "Team bench" } },
            new Family { key = "lounge", title = "Lounge seating", ids = new[] { "lounge", "room.sofa" }, looks = new[] { "Waiting lounge", "Sofa" } },
        };

        /// <summary>The family of an item (null: a single item).</summary>
        public static Family FamilyOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var f in Families) foreach (var i in f.ids) if (i == id) return f;
            return null;
        }

        /// <summary>The look's name of an item in its family ("Court barrier"); null for a single item.</summary>
        public static string LookOf(string id)
        {
            var f = FamilyOf(id);
            if (f == null) return null;
            for (int i = 0; i < f.ids.Length; i++) if (f.ids[i] == id) return f.looks[i];
            return null;
        }

        /// <summary>The shop tab of an item.</summary>
        public static ShopGroup GroupOf(EquipmentDefinition d)
        {
            if (d == null) return ShopGroup.Decor;
            if (d.IsAddon) return ShopGroup.Addons;
            if (d.isTable || d.roomRole == RoomRole.CompetitionTable) return ShopGroup.Tables;
            if (d.category == EquipmentCategory.Separator || d.roomRole == RoomRole.CourtBarrier) return ShopGroup.Barriers;
            if (d.id == "ball_basket") return ShopGroup.Sport;
            switch (d.roomRole)
            {
                case RoomRole.Bench: case RoomRole.WaitingChairs: case RoomRole.LoungeSeat: case RoomRole.TeamBench:
                case RoomRole.VipSeat: case RoomRole.MassageChair: case RoomRole.StaffChair: case RoomRole.StaffTable: // KI-219: were under Decor
                    return ShopGroup.Seating;
                case RoomRole.SpectatorStand: case RoomRole.ScorerTable: case RoomRole.UmpireChair: case RoomRole.Scoreboard:
                case RoomRole.WinnersPodium: case RoomRole.SpeedDisplay: case RoomRole.PressWall:
                    return ShopGroup.MatchDay;
                case RoomRole.GymMachine: case RoomRole.TreatmentBed: case RoomRole.IceBath: case RoomRole.ReactionWall:
                    return ShopGroup.Sport;
                case RoomRole.CafeCounter: case RoomRole.CafeTable: case RoomRole.VendingMachine: case RoomRole.WaterCooler:
                case RoomRole.ProShop: case RoomRole.RentalRack: case RoomRole.FanShop: case RoomRole.SmoothieBar:
                    return ShopGroup.CafeShop;
                case RoomRole.ReceptionDesk: case RoomRole.Locker: case RoomRole.CoatRail: case RoomRole.Shower:
                case RoomRole.OfficeDesk: case RoomRole.WorkDesk: case RoomRole.Kitchenette: case RoomRole.Computer: case RoomRole.StorageShelf: case RoomRole.DoorMat:
                case RoomRole.SpaPool: case RoomRole.StudioDesk: case RoomRole.StudioCamera: case RoomRole.RobotDock: case RoomRole.AcademyDesk:
                    return ShopGroup.ClubRooms;
                case RoomRole.None:
                    return d.waitingPlaces > 0 ? ShopGroup.Seating : ShopGroup.Decor;
                default:
                    return ShopGroup.Decor;
            }
        }

        /// <summary>
        /// The data both looks of a family share, so either look does the same job anywhere (editor builders call it after
        /// building, the game never changes assets): both barriers are separators that count as court barriers, both
        /// competition tables are tables that host matches, both benches seat waiting members and teams…
        /// </summary>
        public static void ApplyShared(EquipmentDefinition d, IList<EquipmentDefinition> all)
        {
            if (d == null) return;
            switch (d.id)
            {
                case "barrier": d.roomRole = RoomRole.CourtBarrier; break;
                case "room.barrier": d.category = EquipmentCategory.Separator; break;
                case "table_competition": d.roomRole = RoomRole.CompetitionTable; break;
                case "room.comptable":
                {
                    d.category = EquipmentCategory.Table;
                    var classic = Find(all, "table_competition");
                    if (classic != null)
                    {
                        d.quality = classic.quality;
                        d.capacityFactor = classic.capacityFactor;
                        d.zoneOptimal = classic.zoneOptimal;
                        d.zoneMedium = classic.zoneMedium;
                        d.zoneSmall = classic.zoneSmall;
                    }
                    break;
                }
                case "scorer_desk": d.roomRole = RoomRole.ScorerTable; break;
                case "bench": d.roomRole = RoomRole.TeamBench; break;
                case "room.teambench":
                {
                    var spectator = Find(all, "bench");
                    if (d.waitingPlaces <= 0) d.waitingPlaces = 3;
                    if (spectator != null && d.comfort <= 0f) d.comfort = spectator.comfort;
                    break;
                }
                case "lounge": d.roomRole = RoomRole.LoungeSeat; break;
            }
        }

        static EquipmentDefinition Find(IList<EquipmentDefinition> all, string id)
        {
            if (all != null) foreach (var x in all) if (x != null && x.id == id) return x;
            return null;
        }
    }
}
