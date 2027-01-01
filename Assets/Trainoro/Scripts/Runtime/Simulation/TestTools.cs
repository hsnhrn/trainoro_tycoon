#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;

namespace Trainoro.Simulation
{
    /// <summary>
    /// TEST-001 (DR-132): what the TEST window of the test club can do. Development builds and the editor only: a release build
    /// doesn't contain any of it. Everything goes through the normal game rules where possible, so what is tested is the real game.
    /// </summary>
    public static class TestTools
    {
        public const float TeamStep = 15f;

        public static void Money(ClubSimulation sim, int amount) => sim.Ledger.Add(amount, "Test money");

        /// <summary>The whole shop, all own halls at full size, the best name in the region and new people on the market.</summary>
        public static void UnlockAll(ClubSimulation sim)
        {
            sim.TestOpenShop(); // first: no "new in the shop" window for every hall level
            foreach (var f in sim.Facilities) f.TestFullLevel();
            sim.Club.NudgeReputation(100f);
            sim.Club.RefreshCandidates(sim.Day);
        }

        /// <summary>Buys Crown Bay, the only place with its own rooms and furniture (the price is a gift).</summary>
        public static bool GetCrownBay(ClubSimulation sim, out FacilityState hall, out string reason)
        {
            hall = null; reason = "Unknown club";
            foreach (var c in sim.MapClubs)
            {
                if (c.Definition.tier != ClubTier.Crown) continue;
                if (c.Ours) { reason = "Your club"; return false; }
                Money(sim, c.LeftToPay + Math.Max(0, -sim.Ledger.Money));
                return sim.TryBuyClub(c.Id, out hall, out reason);
            }
            return false;
        }

        /// <summary>Every player gets better (the wage follows with the next contract).</summary>
        public static void BetterTeam(ClubSimulation sim, float by = TeamStep)
        {
            foreach (var p in sim.Club.Players)
            {
                p.Skill = Math.Max(1f, Math.Min(95f, p.Skill + by));
                p.Potential = Math.Max(p.Potential, (int)Math.Ceiling(p.Skill));
                p.Morale = 100f;
            }
        }

        public static void Days(ClubSimulation sim, int days)
        {
            for (int i = 0; i < days && !sim.GameOver; i++) sim.AdvanceDay();
        }

        /// <summary>Our team plays in <paramref name="division"/> (a new season, no entry fee) and its first match can be coached.</summary>
        public static bool MatchIn(ClubSimulation sim, int division)
        {
            if (!sim.LeagueEnabled || sim.Club.Players.Count == 0) return false;
            if (!sim.League.Started) sim.AdvanceDay();
            if (sim.League.Division != division || !sim.League.CanPlayLive(sim.Day, sim.Club)) sim.League.StartSeason(sim.Day, division, null);
            for (int i = 0; i < 30 && !sim.GameOver && !sim.League.CanPlayLive(sim.Day, sim.Club); i++) sim.AdvanceDay();
            return sim.League.Division == division && sim.League.CanPlayLive(sim.Day, sim.Club);
        }

        /// <summary>MATCH-009: to the next match of a bought club's team that can be coached (0: none).</summary>
        public static int TeamMatch(ClubSimulation sim)
        {
            if (!sim.LeagueEnabled) return 0;
            for (int i = 0; i < 60 && !sim.GameOver; i++)
            {
                foreach (int t in sim.League.TeamsToCoach(sim.Day, sim.Club)) if (t != League.Us) return t;
                sim.AdvanceDay();
            }
            return 0;
        }

        /// <summary>MATCH-008: a free pass now; the four kinds (court or stand, squad or alone) one after the other.</summary>
        public static bool FreePass(ClubSimulation sim)
        {
            if (!sim.LeagueEnabled) return false;
            int k = sim.League.PassesGiven;
            for (int i = 0; i < 30 && !sim.GameOver; i++)
            {
                if (sim.League.Started && sim.League.GivePass(k / 2 % 2 == 0 ? WatchSeat.Court : WatchSeat.Stand, k % 2 == 0, sim.Club)) return true;
                sim.AdvanceDay(); // the season break
            }
            return false;
        }

        /// <summary>To the day before the next tournament.</summary>
        public static void ToTournament(ClubSimulation sim)
        {
            if (sim.League.NextTournamentDay(sim.Day) < 0) return;
            do sim.AdvanceDay(); while (!sim.GameOver && sim.League.NextTournamentDay(sim.Day + 1) != sim.Day + 1);
        }
    }

    public sealed partial class ClubSimulation
    {
        internal void TestOpenShop()
        {
            ShopStep = ShopSteps.Count;
            foreach (var f in _facilities) f.ClubStep = ShopStep;
            RefreshEffects();
            HallsChanged?.Invoke();
        }
    }

    public sealed partial class FacilityState
    {
        internal void TestFullLevel()
        {
            while (!IsMaxLevel) CompleteUpgrade();
            _stagesPaid = 0;
            Changed?.Invoke();
        }
    }
}
#endif
