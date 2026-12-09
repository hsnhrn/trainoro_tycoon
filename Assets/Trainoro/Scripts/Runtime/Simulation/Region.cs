using System;
using System.Collections.Generic;
using UnityEngine;

namespace Trainoro.Simulation
{
    /// <summary>LOC-001 phase B: hall size classes (Small 14 × 10 m, Medium 22 × 14 m like the first hall, Large 30 × 18 m).</summary>
    public enum HallSize { Medium = 0, Small = 1, Large = 2 }

    /// <summary>Size, price and upkeep of one hall size class.</summary>
    [Serializable]
    public class HallSizeDefinition
    {
        public HallSize size = HallSize.Medium;
        public string label = "Medium";
        [Tooltip("Floor in metres (x = length, y = width).")]
        public Vector2 floor = new Vector2(22f, 14f);
        public string tablesHint = "4–6 tables";
        public float priceFactor = 1f;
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
        [Tooltip("Rival clubs: each one takes part of the market.")]
        public int rivals = 1;
        [Tooltip("Multiplies hall prices and rents here.")]
        public float priceLevel = 1f;
        [Tooltip("Reputation needed before halls here are offered to the club.")]
        public int minReputation = 25;
        [Tooltip("The club's first hall stands here (no listings).")]
        public bool home;
        [Tooltip("Hall sizes offered here (phase B: each locality has its own site for each size).")]
        public HallSize[] sizes = { HallSize.Medium };
        [Tooltip("DR-047: the fixed name of each site, same order as sizes (each site is one unique hall).")]
        public string[] hallNames;

        /// <summary>The site's fixed hall name for this size (null if none is set).</summary>
        public string HallName(HallSize size)
        {
            if (sizes == null || hallNames == null) return null;
            int i = Array.IndexOf(sizes, size);
            return i >= 0 && i < hallNames.Length && !string.IsNullOrEmpty(hallNames[i]) ? hallNames[i] : null;
        }
    }

    /// <summary>Region, demand and property rules (LOC-001). Lives on <see cref="ClubSettings"/>.</summary>
    [Serializable]
    public class RegionSettings
    {
        public LocalityDefinition[] localities =
        {
            // Home is big enough that existing saves are never capped (≥ 160 potential at reputation 0).
            new LocalityDefinition { id = "home", displayName = "Home town", population = 150000, interest = 0.004f, incomeLevel = 1f, rivals = 1, priceLevel = 1f, minReputation = 0, home = true },
            new LocalityDefinition { id = "village", displayName = "Willow Green (village)", population = 8000, interest = 0.005f, incomeLevel = 0.8f, rivals = 0, priceLevel = 0.5f, minReputation = 25, sizes = new[] { HallSize.Small, HallSize.Medium }, hallNames = new[] { "Willow Green Chapel Hall", "Willow Green Village Hall" } },
            new LocalityDefinition { id = "smalltown", displayName = "Millbrook (small town)", population = 20000, interest = 0.0035f, incomeLevel = 1f, rivals = 0, priceLevel = 0.8f, minReputation = 25, sizes = new[] { HallSize.Small, HallSize.Medium }, hallNames = new[] { "Millbrook Drill Hall", "Millbrook Sports Hall" } },
            new LocalityDefinition { id = "suburb", displayName = "Kingsmead (suburb)", population = 35000, interest = 0.004f, incomeLevel = 1.3f, rivals = 1, priceLevel = 1.5f, minReputation = 40, sizes = new[] { HallSize.Medium, HallSize.Large }, hallNames = new[] { "Kingsmead Leisure Centre", "Kingsmead Sports Arena" } },
            new LocalityDefinition { id = "unitown", displayName = "Ashford (university town)", population = 45000, interest = 0.006f, incomeLevel = 0.85f, rivals = 2, priceLevel = 1f, minReputation = 40, sizes = new[] { HallSize.Medium, HallSize.Large }, hallNames = new[] { "Ashford Campus Gym", "Ashford University Sports Hall" } },
            new LocalityDefinition { id = "city", displayName = "Central District (city)", population = 120000, interest = 0.003f, incomeLevel = 1.1f, rivals = 3, priceLevel = 2f, minReputation = 60, sizes = new[] { HallSize.Medium, HallSize.Large }, hallNames = new[] { "Central Tram Shed", "Central Warehouse Arena" } },
        };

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
            new HallSizeDefinition { size = HallSize.Small, label = "Small", floor = new Vector2(14f, 10f), tablesHint = "about 2 tables", priceFactor = 0.55f, upkeepFactor = 0.6f },
            new HallSizeDefinition { size = HallSize.Medium, label = "Medium", floor = new Vector2(22f, 14f), tablesHint = "4–6 tables", priceFactor = 1f, upkeepFactor = 1f },
            new HallSizeDefinition { size = HallSize.Large, label = "Large", floor = new Vector2(30f, 18f), tablesHint = "8–10 tables", priceFactor = 1.8f, upkeepFactor = 1.6f },
        };

        public HallSizeDefinition Size(HallSize size)
        {
            if (hallSizes != null) foreach (var h in hallSizes) if (h != null && h.size == size) return h;
            return new HallSizeDefinition { size = size, label = size.ToString() };
        }

        [Header("Halls for sale")]
        public int mediumHallPrice = 40000; // small town ≈ $32k: pays back in ~90 days at level 1 (balance test)
        [Tooltip("Rent per day = price × this (1/250: renting costs more than buying after ~8 months).")]
        public float rentPerDayOfPrice = 1f / 250f;
        public int rentDepositDays = 7;
        public int rentNoticeDays = 14;
        [Tooltip("An owned hall sells for this share of its price.")]
        [Range(0f, 1f)] public float sellValueShare = 0.6f;
        [Tooltip("Days until the listings of a locality change.")]
        public int listingDays = 30;
        [Tooltip("Unused since DR-047: every site the club doesn't own is listed once.")]
        public int listingsPerLocality = 2;
    }

    /// <summary>A hall for sale or rent in a locality.</summary>
    public sealed class PropertyListing
    {
        public int Id { get; internal set; }
        public string LocalityId { get; internal set; }
        public string Name { get; internal set; }
        public int Price { get; internal set; }
        public HallSize Size { get; internal set; } = HallSize.Medium;
        public int RentPerDay { get; internal set; }
        public int ExpiresDay { get; internal set; }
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
        public static int Potential(LocalityDefinition l, float reputation, RegionSettings s) =>
            l == null ? int.MaxValue : (int)Math.Floor(l.population * l.interest * Share(reputation, l.rivals, s) + 1e-4);

        public static int RentPerDay(int price, RegionSettings s) => Mathf.Max(1, Mathf.RoundToInt(price * s.rentPerDayOfPrice));
    }

    /// <summary>Hall street names for listings ("Riverside Hall"). Fictional.</summary>
    static class HallNames
    {
        static readonly string[] First = { "Riverside", "Station Road", "Old Mill", "Park Lane", "Elm Street", "Market", "Harbour", "Chapel", "Victoria", "Orchard", "Canal", "High Street" };
        static readonly string[] Second = { "Hall", "Sports Hall", "Gym", "Centre", "Arena" };
        public static string Next(SimRandom rng) => $"{rng.Pick(First)} {rng.Pick(Second)}";
    }
}
