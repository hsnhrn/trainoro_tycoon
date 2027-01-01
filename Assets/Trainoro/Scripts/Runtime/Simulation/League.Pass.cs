using System;
using System.Collections.Generic;
using UnityEngine;

namespace Trainoro.Simulation
{
    /// <summary>MATCH-008 (DR-135): free seats for one match of the coming round, for us alone or with the squad.</summary>
    public sealed class FreePass
    {
        public int Season, Round, Division, HomeId, AwayId;
        public WatchSeat Seat;
        public bool Squad;
    }

    /// <summary>
    /// MATCH-008 (DR-135): every few weeks a free pass for the best match of the highest league we don't play in, so that players
    /// see the big halls without paying. It comes on the day after a round and ends with the match day. Its luck is its own.
    /// </summary>
    public sealed partial class League
    {
        FreePass _pass;
        SimRandom _passRng;
        int _nextPassDay;

        /// <summary>Switched on by the game; plain simulations stay without passes.</summary>
        public bool PassesOn { get; set; }
        /// <summary>Passes given so far.</summary>
        public int PassesGiven { get; private set; }
        public event Action<FreePass> PassArrived;

        /// <summary>The pass that can be used now (null: none).</summary>
        public FreePass OpenPass => Usable(_pass) ? _pass : null;

        bool Usable(FreePass p) => p != null && p.Season == Season && p.Round == RoundsPlayed && TicketFor(p.HomeId, p.AwayId) == null && CanWatch(p.Division, p.HomeId, p.AwayId, out _);

        /// <summary>Once a day, after the day's matches.</summary>
        internal void PassDay(int day, Club club)
        {
            if (!PassesOn || !Started) return;
            int week = Math.Max(1, Settings.matchEveryDays), longest = Math.Max(1, Settings.passWeeksMax) * week;
            if (_nextPassDay <= 0) _nextPassDay = Season == 1 && RoundsPlayed == 0 ? SeasonStartDay + week : day;
            if (_nextPassDay > day + longest) _nextPassDay = day + longest; // a damaged save
            if (day < _nextPassDay || RoundsPlayed >= Rounds || RoundDay(RoundsPlayed) - day != week - 1) return;
            _passRng ??= new SimRandom(Rng.State ^ 0x6A09E667u);
            // Always the same number of draws; the first pass shows the hall at its best.
            bool court = _passRng.NextFloat() < 0.5f, squad = _passRng.NextFloat() < 0.5f;
            int weeks = _passRng.Range(Math.Max(1, Settings.passWeeksMin), Math.Max(Settings.passWeeksMin, Settings.passWeeksMax) + 1);
            if (PassesGiven == 0) court = squad = true;
            if (GivePass(court ? WatchSeat.Court : WatchSeat.Stand, squad, club)) _nextPassDay = day + weeks * week;
        }

        /// <summary>A pass for the match of the two strongest teams that we have no ticket for.</summary>
        internal bool GivePass(WatchSeat seat, bool squad, Club club)
        {
            int division = Settings.divisions.Length - 1;
            if (division == Division) division--;
            FreePass best = null; float strongest = float.MinValue;
            foreach (var (home, away) in NextMatches(division))
            {
                if (TicketFor(home, away) != null || CoachedTeam(home, away) >= 0) continue; // MATCH-009: our own teams are coached
                float s = RivalStrength(Rival(home)) + RivalStrength(Rival(away));
                if (s <= strongest) continue;
                strongest = s;
                best = new FreePass { Season = Season, Round = RoundsPlayed, Division = division, HomeId = home, AwayId = away, Seat = seat, Squad = squad && OurLineup(club).Count > 0 };
            }
            if (best == null) return false;
            _pass = best; PassesGiven++;
            PassArrived?.Invoke(best);
            return true;
        }

        void SavePass(LeagueSaveData d)
        {
            d.nextPassDay = _nextPassDay; d.passesGiven = PassesGiven; d.passRng = _passRng?.State ?? 0;
            var p = OpenPass;
            if (p != null) d.pass = new FreePassSaveData { season = p.Season, round = p.Round, division = p.Division, home = p.HomeId, away = p.AwayId, seat = (int)p.Seat, squad = p.Squad };
        }

        void ForgetPass() { _pass = null; _passRng = null; _nextPassDay = PassesGiven = 0; }

        /// <summary>After the tickets.</summary>
        void RestorePass(LeagueSaveData d)
        {
            _nextPassDay = Math.Max(0, d.nextPassDay); PassesGiven = Math.Max(0, d.passesGiven);
            if (d.passRng != 0) _passRng = new SimRandom(d.passRng);
            var s = d.pass;
            if (s == null || s.season <= 0 || !Enum.IsDefined(typeof(WatchSeat), s.seat)) return;
            _pass = new FreePass { Season = s.season, Round = s.round, Division = s.division, HomeId = s.home, AwayId = s.away, Seat = (WatchSeat)s.seat, Squad = s.squad };
            if (!Usable(_pass)) _pass = null;
        }
    }

    public sealed partial class ClubSimulation
    {
        /// <summary>MATCH-008: turns the free pass into a ticket.</summary>
        public bool TryUsePass(bool forHome, int guess, out WatchTicket ticket, out string reason)
        {
            ticket = null; reason = null;
            var p = LeagueEnabled ? League.OpenPass : null;
            if (p == null) { reason = "This pass is no longer valid"; return false; }
            ticket = League.AddTicket(p.Division, p.HomeId, p.AwayId, p.Seat, forHome, guess, p.Squad ? WatchSquad().ConvertAll(x => x.Id) : null, 0);
            return true;
        }
    }
}
