using System;
using System.Collections.Generic;
using UnityEngine;

namespace Trainoro.Simulation
{
    /// <summary>MATCH-007: the kinds of seat a spectator can buy.</summary>
    public enum WatchSeat { Stand, Court }

    /// <summary>MATCH-007 (DR-134): a ticket for a match of another league. The match is fixed when the ticket is bought.</summary>
    public sealed class WatchTicket
    {
        public int Season, Round, Division, HomeId, AwayId, Price;
        public WatchSeat Seat;
        /// <summary>The team we cheer for: the home team?</summary>
        public bool ForHome = true;
        /// <summary>Our guess who wins: 0 none, 1 the home team, 2 the guests.</summary>
        public int Guess;
        /// <summary>Squad players who come along (their ids).</summary>
        public List<int> Squad = new List<int>();
        /// <summary>The winner of each game in order ('H' / 'A'), known from the start and shown only when seen.</summary>
        public string Games = "";
        /// <summary>We saw how it ended.</summary>
        public bool Seen;
        /// <summary>The squad has learned from it.</summary>
        public bool Learned;
        internal LiveMatchSaveData Start;
        /// <summary>MATCH-008: where we left the match (null: not begun).</summary>
        internal LiveMatchSaveData Left;
        /// <summary>MATCH-008: we have seen a part of it; the games until then.</summary>
        public bool Begun => Left != null;
        public int HomeSoFar => Left == null ? 0 : Left.games.FindAll(g => g.pointsUs > g.pointsThem).Count;
        public int AwaySoFar => Left == null ? 0 : Left.games.Count - HomeSoFar;

        public int HomeGames { get { int n = 0; foreach (char c in Games) if (c == 'H') n++; return n; } }
        public int AwayGames => Games.Length - HomeGames;
        public bool HomeWon => HomeGames > AwayGames;
        public bool GuessRight => Guess != 0 && Guess == (HomeWon ? 1 : 2);
    }

    /// <summary>MATCH-007: what a visit brought.</summary>
    public sealed class WatchReport
    {
        public WatchTicket Ticket;
        public bool GuessCounted;
        /// <summary>Players who learned something, and their skill points.</summary>
        public readonly List<(string name, float skill)> Learned = new List<(string, float)>();
    }

    /// <summary>
    /// MATCH-007 (DR-134): matches of the other leagues watched as a spectator. Two computer clubs of the coming round play a
    /// <see cref="LiveMatch"/> without a manager, so each game is won exactly as often as in the calculated match. Its result is
    /// kept and counts in that league's table on the match day.
    /// </summary>
    public sealed partial class League
    {
        readonly List<WatchTicket> _tickets = new List<WatchTicket>();
        /// <summary>The tickets for the coming round.</summary>
        public IReadOnlyList<WatchTicket> Tickets => _tickets;
        /// <summary>Guesses so far, for fun only (no money).</summary>
        public int Guesses { get; private set; }
        public int GuessesRight { get; private set; }

        /// <summary>The coming round's matches of a division (empty: the season is over).</summary>
        public List<(int home, int away)> NextMatches(int division) =>
            !Started || RoundsPlayed >= Rounds || division < 0 || division >= _tables.Count ? new List<(int, int)>() : Pairings(_tables[division], RoundsPlayed);

        public int SeatPrice(int division, WatchSeat seat) =>
            Math.Max(0, PerDivision(Settings.ticketPrice, division)) * (seat == WatchSeat.Court ? Math.Max(1, Settings.courtSeatFactor) : 1);

        public WatchTicket TicketFor(int home, int away) =>
            _tickets.Find(t => t.HomeId == home && t.AwayId == away && t.Season == Season && t.Round == RoundsPlayed);

        /// <summary>Can this match be visited? Only other leagues, before the match day.</summary>
        public bool CanWatch(int division, int home, int away, out string reason)
        {
            reason = division == Division ? "Your own league: you play there yourself"
                   : !NextMatches(division).Contains((home, away)) ? "This match is over" : null;
            return reason == null;
        }

        /// <summary>Makes the ticket and the match behind it. The caller has taken the money.</summary>
        internal WatchTicket AddTicket(int division, int home, int away, WatchSeat seat, bool forHome, int guess, IEnumerable<int> squad, int price)
        {
            RivalClub h = Rival(home), a = Rival(away);
            // Its own luck: the league's random numbers stay as they were.
            uint seed = Rng.State ^ (uint)(Season * 7919 + RoundsPlayed * 104729) ^ ((uint)(home * 1009 + away) * 2654435761u);
            var m = new LiveMatch(this, true, a.Name, Fighters(h), Fighters(a), RivalBonus(h) - RivalBonus(a), MatchTactic.Balanced, seed == 0 ? 1u : seed);
            var t = new WatchTicket
            {
                Season = Season, Round = RoundsPlayed, Division = division, HomeId = home, AwayId = away, Price = price, Seat = seat, ForHome = forHome,
                Guess = Mathf.Clamp(guess, 0, 2), Start = m.Save(),
            };
            if (squad != null) t.Squad.AddRange(squad);
            m.Finish();
            t.Games = m.Games;
            _tickets.Add(t);
            return t;
        }

        List<LiveMatch.Fighter> Fighters(RivalClub r) =>
            LineupOf(r).ConvertAll(p => new LiveMatch.Fighter { Id = p.Id, Name = p.Name, Skill = p.Skill, Style = MatchTactics.StyleOf(p.ProfileId), Profile = Profile(Athlete.Of(p)) });

        /// <summary>
        /// The match of a ticket, always the same one, from its first point or from where we left it (MATCH-008): the home team in the place of "ours", and no one
        /// changes their style, as in the kept result.
        /// </summary>
        public LiveMatch WatchMatch(WatchTicket t)
        {
            var m = t == null ? null : LiveMatch.From(this, t.Left ?? t.Start);
            m?.PlayAlone();
            return m;
        }

        /// <summary>MATCH-008: the next visit goes on here. All finished games up to here were seen.</summary>
        public void KeepPlace(WatchTicket t, LiveMatch m) { if (t != null && m != null && !m.Over && m.GameNumber + m.PointsUs + m.PointsThem > 0) t.Left = m.Save(); }

        /// <summary>We leave the hall after <paramref name="games"/> seen games; <paramref name="toTheEnd"/>: we know the result.</summary>
        internal WatchReport LeaveMatch(WatchTicket t, int games, bool toTheEnd, Club club, int day, float hallQuality)
        {
            var report = new WatchReport { Ticket = t };
            if (toTheEnd && !t.Seen) { t.Seen = true; report.GuessCounted = CountGuess(t); }
            if (games < Settings.watchGames || t.Learned || t.Division <= Division) return report;
            t.Learned = true;
            foreach (int id in t.Squad)
            {
                var p = Find(club, id);
                if (p == null || !CanLearn(p, day)) continue;
                float before = p.Skill;
                club.AddExperience(p, club.DailyGain(p, hallQuality) * Settings.watchDays);
                p.LastWatchDay = day;
                club.NudgeMorale(id, Settings.watchMorale);
                report.Learned.Add((p.Name, p.Skill - before));
            }
            return report;
        }

        /// <summary>Watching teaches a player something only once in a while.</summary>
        public bool CanLearn(ClubPlayer p, int day) => day - p.LastWatchDay >= Settings.watchPauseDays;

        bool CountGuess(WatchTicket t)
        {
            if (t.Guess == 0) return false;
            Guesses++;
            if (t.GuessRight) GuessesRight++;
            return true;
        }

        /// <summary>The kept result in place of the calculated one, which still took its random numbers: all other matches stay the same.</summary>
        MatchResult Watched(MatchResult calculated)
        {
            var t = TicketFor(calculated.HomeId, calculated.AwayId);
            if (t == null) return calculated;
            return new MatchResult { Day = calculated.Day, HomeId = t.HomeId, AwayId = t.AwayId, HomeGames = t.HomeGames, AwayGames = t.AwayGames, Games = t.Games };
        }

        /// <summary>The match day is over: tickets end; a guess counts even when nobody went.</summary>
        void EndTickets()
        {
            foreach (var t in _tickets) if (!t.Seen) CountGuess(t);
            _tickets.Clear();
        }

        // ---------------------------------------------------------------- Save

        void SaveWatch(LeagueSaveData d)
        {
            d.guesses = Guesses; d.guessesRight = GuessesRight;
            SavePass(d);
            foreach (var t in _tickets)
                d.tickets.Add(new WatchTicketSaveData
                {
                    season = t.Season, round = t.Round, division = t.Division, home = t.HomeId, away = t.AwayId, price = t.Price, seat = (int)t.Seat, guess = t.Guess,
                    forHome = t.ForHome, seen = t.Seen, learned = t.Learned, squad = new List<int>(t.Squad), games = t.Games, start = t.Start, left = t.Left,
                });
        }

        /// <summary>After the tables are there. A ticket that can't be true is dropped; the match is then calculated as usual.</summary>
        void RestoreWatch(LeagueSaveData d)
        {
            Guesses = Math.Max(0, d.guesses); GuessesRight = Mathf.Clamp(d.guessesRight, 0, Guesses);
            if (d.tickets == null) d.tickets = new List<WatchTicketSaveData>();
            foreach (var s in d.tickets)
            {
                if (s == null || s.season != Season || s.round != RoundsPlayed || !Enum.IsDefined(typeof(WatchSeat), s.seat) || !ValidGames(s.games)) continue;
                if (!CanWatch(s.division, s.home, s.away, out _) || TicketFor(s.home, s.away) != null) continue;
                var t = new WatchTicket
                {
                    Season = s.season, Round = s.round, Division = s.division, HomeId = s.home, AwayId = s.away, Price = Math.Max(0, s.price), Seat = (WatchSeat)s.seat,
                    Guess = Mathf.Clamp(s.guess, 0, 2), ForHome = s.forHome, Seen = s.seen, Learned = s.learned, Games = s.games, Start = s.start,
                };
                if (s.squad != null) t.Squad.AddRange(s.squad);
                if (!TrueTo(t)) continue;
                t.Left = s.left;
                if (!TrueTo(t)) t.Left = null; // MATCH-008: none or damaged: from the start
                _tickets.Add(t);
            }
            RestorePass(d);
        }

        /// <summary>Does what would be shown end with the result that counts?</summary>
        bool TrueTo(WatchTicket t)
        {
            var m = WatchMatch(t);
            if (m == null) return false;
            m.Finish();
            return m.Games == t.Games;
        }
    }

    public sealed partial class ClubSimulation
    {
        /// <summary>MATCH-007: the squad players who would come along: the line-up.</summary>
        public List<ClubPlayer> WatchSquad() => League.OurLineup(Club);

        public int WatchPrice(int division, WatchSeat seat, bool squad) => League.SeatPrice(division, seat) * (1 + (squad ? WatchSquad().Count : 0));

        /// <summary>MATCH-007: buys the ticket(s) for a match of another league.</summary>
        public bool TryBuyTicket(int division, int home, int away, WatchSeat seat, bool forHome, int guess, bool squad, out WatchTicket ticket, out string reason)
        {
            ticket = null;
            if (!LeagueEnabled || !League.Started) { reason = "The league hasn't started"; return false; }
            if (!League.CanWatch(division, home, away, out reason)) return false;
            if (League.CoachedTeam(home, away) >= 0) { reason = "Your own team plays: coach it from the bench"; return false; } // MATCH-009
            if (League.TicketFor(home, away) != null) { reason = "You have a ticket for this match"; return false; }
            int price = WatchPrice(division, seat, squad);
            if (!Ledger.TrySpend(price, "Tickets for a league match", FinanceCategory.League)) { reason = $"Not enough money: ${price:N0}"; return false; }
            ticket = League.AddTicket(division, home, away, seat, forHome, guess, squad ? WatchSquad().ConvertAll(p => p.Id) : null, price);
            return true;
        }

        /// <summary>MATCH-007: we leave the hall.</summary>
        public WatchReport LeaveMatch(WatchTicket t, int gamesSeen, bool toTheEnd) =>
            League.LeaveMatch(t, gamesSeen, toTheEnd, Club, Day, MainFacility?.TrainingQuality ?? 1f);
    }
}
