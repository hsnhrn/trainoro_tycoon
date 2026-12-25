using System;
using System.Collections.Generic;
using UnityEngine;

namespace Trainoro.Simulation
{
    /// <summary>LOC-001 phase B: hall size classes (Small 14 × 10 m, Medium 22 × 14 m like the first hall, Large 30 × 18 m).</summary>
    public enum HallSize { Medium = 0, Small = 1, Large = 2, Grand = 3 } // REGION-001: Grand 36 × 22 m (Crown Bay)

    /// <summary>Size, price and upkeep of one hall size class.</summary>
    [Serializable]
    public class HallSizeDefinition
    {
        public HallSize size = HallSize.Medium;
        public string label = "Medium";
        [Tooltip("Floor in metres (x = length, y = width).")]
        public Vector2 floor = new Vector2(22f, 14f);
        public string tablesHint = "4–6 tables";
        public float upkeepFactor = 1f;
    }

    /// <summary>One place the club can open a hall (LOC-001, Feature_ClubLocations.md). Fictional names only.</summary>
    [Serializable]
    public class LocalityDefinition
    {
        [Tooltip("Stable save id. Never change it once players have saves.")]
        public string id = "home";
        public string displayName = "Home town";
        public int population = 150000;
        [Tooltip("Share of the population that plays table tennis (0.004 = 0.4 %).")]
        public float interest = 0.004f;
        [Tooltip("Multiplies the fair member fee and visit price of halls here (rich suburb > 1).")]
        public float incomeLevel = 1f;
        [Tooltip("Rival clubs beside one hall of the player: each takes part of the market. Every further club owned here is one rival less.")]
        public int rivals = 1;
        [Tooltip("REGION-001: the town whose buildings its clubs use (empty = its own). Only one hall is ever loaded.")]
        public string siteId;
        [Tooltip("The club's first hall stands here.")]
        public bool home;
        public string SiteId => string.IsNullOrEmpty(siteId) ? id : siteId;
    }

    /// <summary>Region, demand and property rules (LOC-001). Lives on <see cref="ClubSettings"/>.</summary>
    [Serializable]
    public class RegionSettings
    {
        public LocalityDefinition[] localities =
        {
            // Home is big enough that existing saves are never capped (≥ 160 potential at reputation 0).
            new LocalityDefinition { id = "home", displayName = "Home town", population = 150000, interest = 0.004f, incomeLevel = 1f, rivals = 1, home = true },
            new LocalityDefinition { id = "village", displayName = "Willow Green", population = 8000, interest = 0.005f, incomeLevel = 0.8f, rivals = 0 },
            new LocalityDefinition { id = "smalltown", displayName = "Millbrook", population = 20000, interest = 0.0035f, incomeLevel = 1f, rivals = 0 },
            new LocalityDefinition { id = "suburb", displayName = "Kingsmead", population = 35000, interest = 0.004f, incomeLevel = 1.3f, rivals = 1 },
            new LocalityDefinition { id = "unitown", displayName = "Ashford", population = 45000, interest = 0.006f, incomeLevel = 0.85f, rivals = 2 },
            new LocalityDefinition { id = "city", displayName = "Central District", population = 120000, interest = 0.003f, incomeLevel = 1.1f, rivals = 3 },
            new LocalityDefinition { id = "fernhollow", displayName = "Fernhollow", population = 16000, interest = 0.005f, incomeLevel = 0.85f, rivals = 1, siteId = "village" },
            new LocalityDefinition { id = "hazelmoor", displayName = "Hazelmoor", population = 15000, interest = 0.005f, incomeLevel = 0.85f, rivals = 1, siteId = "village" },
            new LocalityDefinition { id = "brackenford", displayName = "Brackenford", population = 26000, interest = 0.0042f, incomeLevel = 0.95f, rivals = 1, siteId = "smalltown" },
            new LocalityDefinition { id = "tidewell", displayName = "Tidewell", population = 28000, interest = 0.0042f, incomeLevel = 1f, rivals = 1, siteId = "smalltown" },
            new LocalityDefinition { id = "larkspur", displayName = "Larkspur Heights", population = 48000, interest = 0.005f, incomeLevel = 1.35f, rivals = 1, siteId = "suburb" },
            new LocalityDefinition { id = "silverbrook", displayName = "Silverbrook", population = 60000, interest = 0.005f, incomeLevel = 1.4f, rivals = 1, siteId = "suburb" },
            new LocalityDefinition { id = "eastmere", displayName = "Eastmere", population = 50000, interest = 0.006f, incomeLevel = 0.9f, rivals = 1, siteId = "unitown" },
            new LocalityDefinition { id = "caldermouth", displayName = "Caldermouth", population = 70000, interest = 0.005f, incomeLevel = 1.1f, rivals = 1, siteId = "unitown" },
            new LocalityDefinition { id = "ironvale", displayName = "Ironvale", population = 90000, interest = 0.004f, incomeLevel = 1.05f, rivals = 1, siteId = "city" },
            new LocalityDefinition { id = "vesper", displayName = "Port Vesper", population = 110000, interest = 0.004f, incomeLevel = 1.25f, rivals = 1, siteId = "city" },
            new LocalityDefinition { id = "crownbay", displayName = "Crown Bay", population = 160000, interest = 0.006f, incomeLevel = 1.6f, rivals = 0 },
        };

        [Header("REGION-001: the clubs on the map")]
        public MapClubDefinition[] clubs = RegionClubs.Defaults();

        [Header("Demand: potential members = population × interest × share")]
        [Tooltip("Share at reputation 0 with no rivals.")]
        public float baseShare = 0.4f;
        [Tooltip("Share added at reputation 100.")]
        public float shareFromReputation = 0.6f;
        [Tooltip("Each rival divides the share by (1 + this).")]
        public float rivalWeight = 0.5f;

        [Header("Hall sizes (phase B)")]
        public HallSizeDefinition[] hallSizes =
        {
            new HallSizeDefinition { size = HallSize.Small, label = "Small", floor = new Vector2(14f, 10f), tablesHint = "about 2 tables", upkeepFactor = 0.6f },
            new HallSizeDefinition { size = HallSize.Medium, label = "Medium", floor = new Vector2(22f, 14f), tablesHint = "4–6 tables", upkeepFactor = 1f },
            new HallSizeDefinition { size = HallSize.Large, label = "Large", floor = new Vector2(30f, 18f), tablesHint = "8–10 tables", upkeepFactor = 1.6f },
            new HallSizeDefinition { size = HallSize.Grand, label = "Grand", floor = new Vector2(36f, 22f), tablesHint = "12 tables", upkeepFactor = 2.4f },
        };

        public HallSizeDefinition Size(HallSize size)
        {
            if (hallSizes != null) foreach (var h in hallSizes) if (h != null && h.size == size) return h;
            return new HallSizeDefinition { size = size, label = size.ToString() };
        }

        [Header("Head office (ECO-002): running many clubs costs more")]
        [Tooltip("ECO-003: clubs ranked by income: the best pays nothing, each next one this share more of its own running income.")]
        [Range(0f, 0.2f)] public float headOfficeShare = 0.1f;
        [Tooltip("At most this share of a club's income.")]
        [Range(0f, 1f)] public float headOfficeMax = 0.3f;
        /// <summary>Share of its own running income the club at this place pays (1: the club that earns most, pays nothing).</summary>
        public float HeadOfficeShare(int place) => Mathf.Clamp(headOfficeShare * (place - 1), 0f, Mathf.Max(0f, headOfficeMax));

        /// <summary>
        /// ECO-003: the head office cost of each club, from their running incomes. Clubs are ranked by income, so one more club never
        /// costs more than headOfficeMax of what it earns itself (before, a small club cost a share of every other club's income).
        /// </summary>
        public int[] HeadOfficeCosts(IReadOnlyList<int> incomes)
        {
            var order = new int[incomes.Count];
            for (int i = 0; i < order.Length; i++) order[i] = i;
            Array.Sort(order, (a, b) => incomes[a] != incomes[b] ? incomes[b].CompareTo(incomes[a]) : a.CompareTo(b));
            var costs = new int[order.Length];
            for (int k = 0; k < order.Length; k++)
                costs[order[k]] = (int)Math.Round(Math.Max(0, incomes[order[k]]) * (double)HeadOfficeShare(k + 1));
            return costs;
        }

        [Header("Selling clubs")]
        [Tooltip("Rented halls (older saves) close this many days after notice.")]
        public int rentNoticeDays = 14;
        [Tooltip("An owned hall sells for this share of its building value and paid upgrades, plus what its items sell for.")]
        [Range(0f, 1f)] public float sellValueShare = 0.6f;
        [Tooltip("The first hall also brings this per member above the starting members.")]
        public int homeMemberValue = 100;
        public int homeStartMembers = 3;
        [Tooltip("The computer asks this × what it paid for a club the player sold (never less than the fixed price).")]
        public float resaleMarkup = 1.25f;
    }

    /// <summary>Plain demand rules (testable): how many people a locality can give the club.</summary>
    public static class LocalityDemand
    {
        /// <summary>Market share 0–1: grows with reputation, divided by rivals.</summary>
        public static float Share(float reputation, int rivals, RegionSettings s)
        {
            float share = s.baseShare + s.shareFromReputation * Mathf.Clamp01(reputation / 100f);
            return Mathf.Clamp01(share / (1f + Mathf.Max(0, rivals) * Mathf.Max(0f, s.rivalWeight)));
        }

        /// <summary>People in the locality who would join the club (whole club, all its halls there).</summary>
        public static int Potential(LocalityDefinition l, float reputation, RegionSettings s) => Potential(l, reputation, s, l?.rivals ?? 0);

        /// <summary>REGION-001: with <paramref name="rivals"/> rivals left in the town (owned clubs aren't rivals).</summary>
        public static int Potential(LocalityDefinition l, float reputation, RegionSettings s, int rivals) =>
            l == null ? int.MaxValue : (int)Math.Floor(l.population * l.interest * Share(reputation, rivals, s) + 1e-4);
    }
}
