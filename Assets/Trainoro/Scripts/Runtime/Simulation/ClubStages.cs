using System;
using UnityEngine;

namespace Trainoro.Simulation
{
    /// <summary>ECO-006: what a paid stage of a club gives the player's club.</summary>
    public enum ClubStageBenefit
    {
        /// <summary>Nothing by itself (the last stage hands over the club).</summary>
        None,
        /// <summary>More visitors in every club (share).</summary>
        Visitors,
        /// <summary>New members join faster in every club (share).</summary>
        Joins,
        /// <summary>Sponsors pay more (share).</summary>
        Sponsors,
        /// <summary>The squad trains faster (share).</summary>
        Training,
        /// <summary>Star academy talents on trial at every scouting (number).</summary>
        Talents,
    }

    /// <summary>ECO-006 / DR-092: one payment on the way to a club too dear to buy at once.</summary>
    [Serializable]
    public class ClubStage
    {
        public string title;
        [Tooltip("All stages together cost the club's price; a dearer club (sold before) makes every stage dearer.")]
        public int price;
        public ClubStageBenefit benefit;
        [Tooltip("Share (0.05 = 5 %); talents: how many.")]
        public float amount;

        public string BenefitText
        {
            get
            {
                int pct = Mathf.RoundToInt(amount * 100f), n = Mathf.RoundToInt(amount);
                switch (benefit)
                {
                    case ClubStageBenefit.Visitors: return $"{pct}% more visitors";
                    case ClubStageBenefit.Joins: return $"members join {pct}% faster";
                    case ClubStageBenefit.Sponsors: return $"sponsors pay {pct}% more";
                    case ClubStageBenefit.Training: return $"the squad trains {pct}% faster";
                    case ClubStageBenefit.Talents: return $"{n} academy talent{(n == 1 ? "" : "s")} a week to sign";
                    default: return "the club is yours";
                }
            }
        }

        /// <summary>ECO-010: the $8,000 hall in three payments, with small benefits.</summary>
        public static ClubStage[] TrainingCenter() => new[]
        {
            new ClubStage { title = "Try-out evenings", price = 1500, benefit = ClubStageBenefit.Visitors, amount = 0.05f },
            new ClubStage { title = "Bring-a-friend weeks", price = 2500, benefit = ClubStageBenefit.Joins, amount = 0.05f },
            new ClubStage { title = "Building work", price = 4000 },
        };

        /// <summary>ECO-007: the $30,000 hall in five payments. The benefits bring about $20-55 a day (simulated).</summary>
        public static ClubStage[] PerformanceCenter() => new[]
        {
            new ClubStage { title = "Training plan", price = 3000, benefit = ClubStageBenefit.Training, amount = 0.1f },
            new ClubStage { title = "Open days", price = 4500, benefit = ClubStageBenefit.Visitors, amount = 0.15f },
            new ClubStage { title = "Sponsor evenings", price = 6000, benefit = ClubStageBenefit.Sponsors, amount = 0.15f },
            new ClubStage { title = "Member campaign", price = 7500, benefit = ClubStageBenefit.Joins, amount = 0.2f },
            new ClubStage { title = "Building work", price = 9000 },
        };

        /// <summary>ECO-007: the $100,000 hall, smaller benefits on top of the first ones.</summary>
        public static ClubStage[] EliteAcademy() => new[]
        {
            new ClubStage { title = "Video analysis", price = 10000, benefit = ClubStageBenefit.Training, amount = 0.1f },
            new ClubStage { title = "City festival", price = 15000, benefit = ClubStageBenefit.Visitors, amount = 0.1f },
            new ClubStage { title = "Business club", price = 20000, benefit = ClubStageBenefit.Sponsors, amount = 0.1f },
            new ClubStage { title = "School partnership", price = 25000, benefit = ClubStageBenefit.Joins, amount = 0.1f },
            new ClubStage { title = "Building work", price = 30000 },
        };

        /// <summary>
        /// Crown Bay: $25M in six payments, each dearer than the last. The benefits stay small: at the simulated $37,000 a day
        /// only the visitors and sponsors bring money, about 1 % together.
        /// </summary>
        public static ClubStage[] CrownBay() => new[]
        {
            new ClubStage { title = "Survey and plans", price = 1500000, benefit = ClubStageBenefit.Visitors, amount = 0.05f },
            new ClubStage { title = "Land deposit", price = 2500000, benefit = ClubStageBenefit.Joins, amount = 0.1f },
            new ClubStage { title = "Sponsor partnership", price = 3500000, benefit = ClubStageBenefit.Sponsors, amount = 0.2f },
            new ClubStage { title = "Training partnership", price = 4500000, benefit = ClubStageBenefit.Training, amount = 0.1f },
            new ClubStage { title = "Academy partnership", price = 5500000, benefit = ClubStageBenefit.Talents, amount = 1f },
            new ClubStage { title = "Final payment", price = 7500000 },
        };
    }
}
