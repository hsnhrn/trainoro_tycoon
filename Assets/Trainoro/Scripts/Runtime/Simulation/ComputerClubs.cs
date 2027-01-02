using System;
using System.Collections.Generic;
using UnityEngine;

namespace Trainoro.Simulation
{
    /// <summary>REGION-001: how grand a computer-run club is (its start division, building, rooms, team and price).</summary>
    public enum ClubTier { Local = 0, Regional = 1, National = 2, International = 3, Crown = 4 }

    /// <summary>REGION-001: one club on the region map. Fixed data; what changes lives in <see cref="MapClub"/> and its team.</summary>
    [Serializable]
    public class MapClubDefinition
    {
        [Tooltip("Stable save id. Never change it once players have saves.")]
        public string id;
        public string name;
        [Tooltip("The town the club stands in (LocalityDefinition.id). A town has at most one club per hall size.")]
        public string localityId;
        public HallSize size = HallSize.Medium;
        public ClubTier tier = ClubTier.Local;
        [Tooltip("What the whole club costs: building, rooms, tables, members, staff, coaches and league team.")]
        public int price = 20000;
        [Tooltip("Kit and pin colour (index into the kit colours).")]
        public int colour;
        [Tooltip("Pin position on the map picture (0–1, from the bottom left).")]
        public Vector2 map = new Vector2(0.5f, 0.5f);
        [Tooltip("The player's first hall (no computer team, not for sale until the player sold it).")]
        public bool home;
        [Tooltip("ECO-006: paid in these stages, in order (empty: bought at once).")]
        public ClubStage[] stages = new ClubStage[0];

        /// <summary>The division a club of this tier plays in when the world starts.</summary>
        public int StartDivision => Mathf.Min((int)tier, 3);
    }

    /// <summary>REGION-001: a club on the map: who owns it, what it costs and how the player left it.</summary>
    public sealed class MapClub
    {
        public MapClubDefinition Definition { get; }
        public string Id => Definition.id;
        /// <summary>The club's name: its league team's (an old rival keeps the name the player knows) or the fixed one.</summary>
        public string Name => Team != null ? Team.Name : _name ?? Definition.name;
        /// <summary>The club's league team (null: none, the player's first hall or no league).</summary>
        public RivalClub Team { get; internal set; }
        /// <summary>The player's hall here (null: the computer runs the club).</summary>
        public string HallId { get; internal set; }
        public bool Ours => HallId != null;
        /// <summary>The hall as the player left it when selling (null: never owned, the blueprint applies).</summary>
        public FacilitySaveData Sold { get; internal set; }
        /// <summary>Asking price after the player sold it (0: the fixed price; never less than that).</summary>
        public int AskPrice { get; internal set; }
        public int Price => System.Math.Max(AskPrice, Definition.price);

        // ECO-006: a club paid in stages (Crown Bay).
        public int StageCount => Definition.stages != null ? Definition.stages.Length : 0;
        public bool HasStages => StageCount > 0;
        /// <summary>Stages paid so far: all of them while the club is ours, none after it was sold.</summary>
        public int StagesPaid { get; internal set; }
        /// <summary>The stage to pay next (null: the club is ours, or bought at once).</summary>
        public ClubStage NextStage => !Ours && StagesPaid < StageCount ? Definition.stages[StagesPaid] : null;
        /// <summary>What the next payment costs: the next stage, or the whole club.</summary>
        public int NextPrice => NextStage != null ? StagePrice(StagesPaid) : Price;
        /// <summary>What is left to pay for the whole club.</summary>
        public int LeftToPay
        {
            get
            {
                int left = Price;
                for (int i = 0; i < StagesPaid && i < StageCount; i++) left -= StagePrice(i);
                return left;
            }
        }

        /// <summary>A stage's part of today's price; the last one takes the rounding, so together they are exactly the price.</summary>
        public int StagePrice(int index)
        {
            long sum = 0;
            foreach (var s in Definition.stages) sum += System.Math.Max(0, s.price);
            int before = 0;
            for (int i = 0; i < StageCount; i++)
            {
                int p = i == StageCount - 1 || sum <= 0 ? Price - before
                      : sum == Price ? System.Math.Max(0, Definition.stages[i].price)
                      : (int)(System.Math.Max(0, Definition.stages[i].price) * (double)Price / sum / 500.0) * 500;
                if (i == index) return p;
                before += p;
            }
            return 0;
        }

        string _name;

        internal MapClub(MapClubDefinition d) { Definition = d; }
        internal void SetName(string name) => _name = string.IsNullOrEmpty(name) ? null : name;
        internal string OwnName => _name;
    }

    /// <summary>REGION-001: the people seen while visiting a computer club.</summary>
    public sealed class ClubPeople
    {
        public readonly List<StaffMember> Staff = new List<StaffMember>();
        public readonly List<Coach> Coaches = new List<Coach>();
        public readonly List<string> Players = new List<string>();
        /// <summary>KI-230: who they are, so the figures look like their portraits.</summary>
        public readonly Dictionary<string, int> PlayerIds = new Dictionary<string, int>();
        public readonly ClubKits Kits = new ClubKits();
    }

    /// <summary>REGION-001: the clubs of the region (31 run by the computer + the player's first hall). Fictional names only.</summary>
    public static class RegionClubs
    {
        public const string HomeId = "home";

        static MapClubDefinition C(string id, string name, string town, HallSize size, ClubTier tier, int price, int colour, float x, float y) =>
            new MapClubDefinition { id = id, name = name, localityId = town, size = size, tier = tier, price = price, colour = colour, map = new Vector2(x, y) };

        /// <summary>Weakest first inside each tier (their teams' strength follows the order).</summary>
        public static MapClubDefinition[] Defaults() => new[]
        {
            new MapClubDefinition { id = HomeId, name = "Home hall", localityId = "home", size = HallSize.Medium, tier = ClubTier.Local, price = 80000, map = new Vector2(0.47f, 0.47f), home = true },

            C("willow", "Willow Green Bats", "village", HallSize.Small, ClubTier.Local, 30000, 1, 0.30f, 0.62f),
            C("hazel", "Hazelmoor Hall TTC", "hazelmoor", HallSize.Small, ClubTier.Local, 40000, 2, 0.13f, 0.70f),
            C("fern", "Fernhollow Friends", "fernhollow", HallSize.Small, ClubTier.Local, 48000, 3, 0.16f, 0.20f),
            C("millbrook", "Drill Hall Spinners", "smalltown", HallSize.Small, ClubTier.Local, 64000, 4, 0.36f, 0.33f),
            C("bracken", "Brackenford Loopers", "brackenford", HallSize.Small, ClubTier.Local, 80000, 5, 0.24f, 0.42f),
            C("tidewell", "Tidewell Pier TTC", "tidewell", HallSize.Small, ClubTier.Local, 96000, 6, 0.63f, 0.13f),
            C("village", "Village Hall Choppers", "village", HallSize.Medium, ClubTier.Local, 124000, 7, 0.34f, 0.68f),
            C("sports", "Millbrook Counter-Hitters", "smalltown", HallSize.Medium, ClubTier.Local, 156000, 0, 0.40f, 0.27f),

            C("hazel2", "Hazelmoor Rangers", "hazelmoor", HallSize.Medium, ClubTier.Regional, 210000, 1, 0.09f, 0.63f),
            C("fern2", "Fernhollow Forest TTC", "fernhollow", HallSize.Medium, ClubTier.Regional, 250000, 2, 0.21f, 0.14f),
            C("bracken2", "Brackenford United", "brackenford", HallSize.Medium, ClubTier.Regional, 290000, 3, 0.19f, 0.47f),
            C("tidewell2", "Tidewell Harbour Kings", "tidewell", HallSize.Medium, ClubTier.Regional, 340000, 4, 0.69f, 0.18f),
            C("campus", "Ashford Scholars", "unitown", HallSize.Medium, ClubTier.Regional, 400000, 5, 0.52f, 0.74f),
            C("leisure", "Kingsmead Leisure Aces", "suburb", HallSize.Medium, ClubTier.Regional, 460000, 6, 0.57f, 0.37f),
            C("eastmere", "Eastmere Students", "eastmere", HallSize.Medium, ClubTier.Regional, 530000, 7, 0.30f, 0.86f),
            C("larkspur", "Larkspur Heights Club", "larkspur", HallSize.Medium, ClubTier.Regional, 600000, 0, 0.45f, 0.13f),

            C("silver", "Silverbrook Masters", "silverbrook", HallSize.Medium, ClubTier.National, 800000, 1, 0.68f, 0.50f),
            C("calder", "Caldermouth Academy", "caldermouth", HallSize.Medium, ClubTier.National, 900000, 2, 0.72f, 0.88f),
            C("tram", "Tram Shed Attack", "city", HallSize.Medium, ClubTier.National, 1020000, 3, 0.58f, 0.55f),
            C("ironvale", "Ironvale Forge TTC", "ironvale", HallSize.Medium, ClubTier.National, 1140000, 4, 0.43f, 0.90f),
            C("vesper", "Port Vesper Lights", "vesper", HallSize.Medium, ClubTier.National, 1260000, 5, 0.82f, 0.62f),
            C("eastmere2", "Eastmere Institute", "eastmere", HallSize.Large, ClubTier.National, 1380000, 6, 0.24f, 0.90f),
            C("larkspur2", "Larkspur Racket House", "larkspur", HallSize.Large, ClubTier.National, 1490000, 7, 0.51f, 0.09f),
            C("arena", "Kingsmead Arena Stars", "suburb", HallSize.Large, ClubTier.National, 1600000, 0, 0.62f, 0.32f),

            C("uni", "Ashford University Elite", "unitown", HallSize.Large, ClubTier.International, 2000000, 1, 0.57f, 0.80f),
            C("silver2", "Silverbrook Grand Hall", "silverbrook", HallSize.Large, ClubTier.International, 2200000, 2, 0.74f, 0.45f),
            C("calder2", "Caldermouth Titans", "caldermouth", HallSize.Large, ClubTier.International, 2400000, 3, 0.77f, 0.82f),
            C("ironvale2", "Ironvale Dynamo", "ironvale", HallSize.Large, ClubTier.International, 2600000, 4, 0.38f, 0.94f),
            C("warehouse", "Central Warehouse Pro", "city", HallSize.Large, ClubTier.International, 2800000, 5, 0.63f, 0.60f),
            C("vesper2", "Port Vesper World Club", "vesper", HallSize.Large, ClubTier.International, 3000000, 6, 0.87f, 0.68f),
            C("crown", "Crown Bay Table Tennis Palace", "crownbay", HallSize.Grand, ClubTier.Crown, 25000000, 7, 0.88f, 0.33f).InStages(ClubStage.CrownBay()), // ECO-006
        };

        static MapClubDefinition InStages(this MapClubDefinition d, ClubStage[] stages) { d.stages = stages; return d; }
    }
}
