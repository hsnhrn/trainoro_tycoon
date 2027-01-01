namespace Trainoro.Simulation
{
    /// <summary>UI-022: the pages of the CLUB window.</summary>
    public enum ClubPage { Home, Squad, Youth, Transfers, League, Clubs, Coaches, HallStaff, Finance, Sponsors, Goals, Trophies, Reputation, Trends }

    /// <summary>UI-022: the large buttons of the CLUB window.</summary>
    public enum ClubGroup { Home, Team, Matches, Staff, Money, Fame }

    /// <summary>UI-022 (DR-140): which page belongs to which group, and which ones wait for the player. Plain data, no UI.</summary>
    public static class ClubPages
    {
        public static readonly string[] GroupNames = { "HOME", "TEAM", "MATCHES", "STAFF", "MONEY", "FAME" };
        public static readonly string[] GroupIcons = { "home_view", "members", "play_tt", "staff", "money", "trophy" };
        public static readonly string[] Names = { "Home", "Squad", "Youth", "Transfers", "League", "Clubs", "Coaches", "Hall staff", "Finance", "Sponsors", "Goals", "Trophies", "Reputation", "Trends" };
        public static readonly string[] Icons = { "home_view", "members", "youth", "transfer", "calendar", "club", "coach", "staff", "money", "sponsor", "goal", "trophy", "reputation", "chart" };

        static readonly ClubPage[][] _pages =
        {
            new[] { ClubPage.Home },
            new[] { ClubPage.Squad, ClubPage.Youth, ClubPage.Transfers },
            new[] { ClubPage.League, ClubPage.Clubs },
            new[] { ClubPage.Coaches, ClubPage.HallStaff },
            new[] { ClubPage.Finance, ClubPage.Sponsors },
            new[] { ClubPage.Goals, ClubPage.Trophies, ClubPage.Reputation, ClubPage.Trends },
        };

        public static ClubPage[] Of(ClubGroup g) => _pages[(int)g];

        public static ClubGroup GroupOf(ClubPage p)
        {
            for (int g = 0; g < _pages.Length; g++) foreach (var q in _pages[g]) if (q == p) return (ClubGroup)g;
            return ClubGroup.Home;
        }

        /// <summary>A player who needs the manager: about to leave, unhappy, or very tired.</summary>
        public static bool NeedsCare(ClubPlayer p, Club club) => p.QuitDay >= 0 || p.Morale < club.Settings.career.low || p.Freshness < TiredBelow;
        public const float TiredBelow = 40f;

        /// <summary>A job of this hall that nobody does although its room is there and somebody can be hired (null: none).</summary>
        public static StaffJob? OpenJob(ClubSimulation sim, FacilityState hall)
        {
            if (hall == null || hall.Level < 2) return null; // a new club has other worries
            foreach (var c in sim.Club.Staff.Candidates)
                if (sim.Club.Staff.Count(hall.Id, c.Job) == 0 && sim.Club.CanHireStaff(c, hall, sim.Ledger, out _)) return c.Job;
            return null;
        }

        /// <summary>The page waits for the player (a red dot). <paramref name="hall"/>: the club the window is about.</summary>
        public static bool Waits(ClubPage page, ClubSimulation sim, FacilityState hall, RivalClub team)
        {
            bool main = hall != null && hall == sim.MainFacility;
            var club = sim.Club;
            switch (page)
            {
                case ClubPage.Squad:
                    if (main) foreach (var p in club.Players) if (NeedsCare(p, club)) return true;
                    return false;
                case ClubPage.Transfers: return main && sim.LeagueEnabled && sim.Transfers.Offers.Count > 0;
                case ClubPage.League: return sim.LeagueEnabled && (main || team != null) && sim.League.CanPlayLive(sim.Day, club, main ? League.Us : team.Id);
                case ClubPage.HallStaff: return OpenJob(sim, hall) != null;
                case ClubPage.Sponsors:
                    if (!main) return false;
                    foreach (var s in club.Sponsors.Active) if (s.Warned) return true;
                    foreach (var o in club.Sponsors.Offers) if (!o.Quiet && club.Sponsors.CanSign(o, sim.Day, club.Reputation, out _)) return true;
                    return false;
                default: return false;
            }
        }
    }
}
