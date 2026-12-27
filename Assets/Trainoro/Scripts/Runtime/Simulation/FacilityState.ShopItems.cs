using System;

namespace Trainoro.Simulation
{
    /// <summary>SHOP-001 part C: what the items unlocked by the shop's steps do in this hall (numbers: <see cref="RoomSettings"/>).</summary>
    public sealed partial class FacilityState
    {
        /// <summary>Trophies the club has won (set by the simulation), for the champions wall.</summary>
        public int ClubTrophies { get; internal set; }

        /// <summary>Visitors who rent a racket in a day.</summary>
        public int RacketRentals(int visitors) =>
            Buyers(WorkingItems(RoomRole.RentalRack), RoomRules.rentalPerRack, 0, visitors, RoomRules.rentalShare);

        /// <summary>Fan shop buyers on an ordinary day; home matches add theirs (<see cref="Club.FanShopMatchSales"/>).</summary>
        public int FanShopBuyers(int members, int visitors) =>
            Buyers(WorkingItems(RoomRole.FanShop), RoomRules.fanShopBuyers, members, visitors, RoomRules.fanShopShare);

        public int SmoothieGuests(int members, int visitors) =>
            Buyers(WorkingItems(RoomRole.SmoothieBar), RoomRules.smoothieGuests, members, visitors, RoomRules.smoothieShare);

        /// <summary>Café takings for a day: the cafés' guests and the smoothie bars.</summary>
        public int CafeIncome(int members, int visitors) =>
            CafeGuests(members, visitors) * Math.Max(0, RoomRules.cafeSpendPerGuest) + SmoothieGuests(members, visitors) * Math.Max(0, RoomRules.smoothieSpend);

        /// <summary>Visitor happiness from a ball speed display (one counts).</summary>
        public float SpeedDisplayPoints => WorkingItems(RoomRole.SpeedDisplay) > 0 ? Math.Max(0f, RoomRules.speedDisplayHappiness) : 0f;

        /// <summary>Member happiness from a champions wall (one counts): more with every trophy, up to the maximum.</summary>
        public float ChampionsPoints => WorkingItems(RoomRole.ChampionsWall) == 0 ? 0f
            : Math.Min(Math.Max(0f, RoomRules.championsMaxHappiness), Math.Max(0f, RoomRules.championsHappiness) + ClubTrophies * Math.Max(0f, RoomRules.championsPerTrophy));

        /// <summary>Training quality from a reaction light wall in a working gym (one counts), on top of the machines' limit.</summary>
        public float ReactionWallBonus => WorkingItems(RoomRole.ReactionWall) > 0 ? Math.Max(0f, RoomRules.reactionWallBonus) : 0f;

        /// <summary>What this hall's LED court boards add to the sponsors' pay, before the club's limit: on the hall floor and in working tournament halls.</summary>
        public float LedBoardBonus
        {
            get
            {
                float sum = 0f;
                foreach (var i in Layout.Items) if (!i.Broken) sum += Math.Max(0f, i.Definition.sponsorBonus);
                foreach (var lay in RoomLayouts)
                    foreach (var r in lay.Rooms)
                        if (r.Purpose == RoomType.TournamentHall && lay.Status(r).Works)
                            foreach (var i in r.Furniture.Items) if (!i.Broken) sum += Math.Max(0f, i.Definition.sponsorBonus);
                return sum;
            }
        }
    }
}
