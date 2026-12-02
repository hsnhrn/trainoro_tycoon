using System;
using System.Collections.Generic;
using UnityEngine;

namespace Trainoro.Simulation
{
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
    }

    /// <summary>Region, demand and property rules (LOC-001). Lives on <see cref="ClubSettings"/>.</summary>
    [Serializable]
    public class RegionSettings
    {
        public LocalityDefinition[] localities =
        {
            // Home is big enough that existing saves are never capped (≥ 160 potential at reputation 0).
            new LocalityDefinition { id = "home", displayName = "Home town", population = 150000, interest = 0.004f, incomeLevel = 1f, rivals = 1, priceLevel = 1f, minReputation = 0, home = true },
            new LocalityDefinition { id = "village", displayName = "Willow Green (village)", population = 8000, interest = 0.005f, incomeLevel = 0.8f, rivals = 0, priceLevel = 0.5f, minReputation = 25 },
            new LocalityDefinition { id = "smalltown", displayName = "Millbrook (small town)", population = 20000, interest = 0.0035f, incomeLevel = 1f, rivals = 0, priceLevel = 0.8f, minReputation = 25 },
            new LocalityDefinition { id = "suburb", displayName = "Kingsmead (suburb)", population = 35000, interest = 0.004f, incomeLevel = 1.3f, rivals = 1, priceLevel = 1.5f, minReputation = 40 },
            new LocalityDefinition { id = "unitown", displayName = "Ashford (university town)", population = 45000, interest = 0.006f, incomeLevel = 0.85f, rivals = 2, priceLevel = 1f, minReputation = 40 },
            new LocalityDefinition { id = "city", displayName = "Central District (city)", population = 120000, interest = 0.003f, incomeLevel = 1.1f, rivals = 3, priceLevel = 2f, minReputation = 60 },
        };

        [Header("Demand: potential members = population × interest × share")]
        [Tooltip("Share at reputation 0 with no rivals.")]
        public float baseShare = 0.4f;
        [Tooltip("Share added at reputation 100.")]
        public float shareFromReputation = 0.6f;
        [Tooltip("Each rival divides the share by (1 + this).")]
        public float rivalWeight = 0.5f;

        [Header("Halls for sale (phase A: Medium only)")]
        public int mediumHallPrice = 40000; // small town ≈ $32k: pays back in ~90 days at level 1 (balance test)
        [Tooltip("Rent per day = price × this (1/250: renting costs more than buying after ~8 months).")]
        public float rentPerDayOfPrice = 1f / 250f;
        public int rentDepositDays = 7;
        public int rentNoticeDays = 14;
        [Tooltip("An owned hall sells for this share of its price.")]
        [Range(0f, 1f)] public float sellValueShare = 0.6f;
        [Tooltip("Days until the listings of a locality change.")]
        public int listingDays = 30;
        public int listingsPerLocality = 2;
    }

    /// <summary>A hall for sale or rent in a locality.</summary>
    public sealed class PropertyListing
    {
        public int Id { get; internal set; }
        public string LocalityId { get; internal set; }
        public string Name { get; internal set; }
        public int Price { get; internal set; }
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
