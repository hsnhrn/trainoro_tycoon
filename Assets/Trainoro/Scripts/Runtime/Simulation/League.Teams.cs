using System;
using System.Collections.Generic;
using UnityEngine;

namespace Trainoro.Simulation
{
    /// <summary>
    /// MATCH-009 (DR-138): the teams of the clubs the player has bought are coached like the main squad: each has its own
    /// line-up, tactic and live match (<see cref="LiveMatch"/>). A match played live counts on the match day in place of the
    /// calculated one, which still takes its random numbers, so all other matches stay the same. Team 0 is the main squad.
    /// </summary>
    public sealed partial class League
    {
        sealed class TeamBook
        {
            public MatchTactic tactic;
            public readonly List<int> lineup = new List<int>();
            public string games = "";
            public int round, season, runningRound, runningSeason;
            public LiveMatch running;
        }

        readonly Dictionary<int, TeamBook> _books = new Dictionary<int, TeamBook>();
        TeamBook BookOf(int team) { if (!_books.TryGetValue(team, out var b)) _books[team] = b = new TeamBook(); return b; }

        /// <summary>A bought club's team by its league id (null: not ours).</summary>
        public RivalClub OwnTeam(int team) { var r = team == Us ? null : Rival(team); return r != null && r.OwnedByUs ? r : null; }

        /// <summary>The team we coach in this match: the main squad, else a bought club's (the home one of two); −1: none of ours.</summary>
        public int CoachedTeam(int home, int away) =>
            home == Us || away == Us ? Us : OwnTeam(home) != null ? home : OwnTeam(away) != null ? away : -1;

        // ---------------------------------------------------------------- Line-up and tactic

        /// <summary>Who plays for a computer club: its best, or in a bought club those we chose, filled up with the best others.</summary>
        public List<RivalPlayer> LineupOf(RivalClub r)
        {
            if (r == null) return new List<RivalPlayer>();
            if (!r.OwnedByUs || !_books.TryGetValue(r.Id, out var b) || b.lineup.Count == 0) return Best(r, Settings.teamSize);
            var l = new List<RivalPlayer>();
            foreach (int id in b.lineup) { var p = r.Players.Find(x => x.Id == id); if (p != null && l.Count < Settings.teamSize && !l.Contains(p)) l.Add(p); }
            foreach (var p in Best(r, r.Players.Count)) if (l.Count < Settings.teamSize && !l.Contains(p)) l.Add(p);
            return l;
        }

        public void SetTeamLineup(int team, IEnumerable<int> playerIds)
        {
            if (OwnTeam(team) == null) return;
            var l = BookOf(team).lineup;
            l.Clear();
            if (playerIds != null) l.AddRange(playerIds);
        }

        public MatchTactic TacticOf(int team) => team == Us ? Tactic : OwnTeam(team) != null && _books.TryGetValue(team, out var b) ? b.tactic : MatchTactic.Balanced;

        public void SetTactic(int team, MatchTactic t)
        {
            if (team == Us) Tactic = t;
            else if (OwnTeam(team) != null) BookOf(team).tactic = t;
        }

        // ---------------------------------------------------------------- Live

        /// <summary>The team's coming match has been played live.</summary>
        public bool LiveDoneBy(int team) =>
            team == Us ? LiveDone : _books.TryGetValue(team, out var b) && b.games.Length > 0 && b.season == Season && b.round == RoundsPlayed;

        /// <summary>The team's coming match, begun live and left in the middle (null: none).</summary>
        public LiveMatch RunningMatchOf(int team) =>
            team == Us ? RunningMatch : _books.TryGetValue(team, out var b) && b.running != null && !b.running.Over && b.runningSeason == Season && b.runningRound == RoundsPlayed ? b.running : null;

        public bool CanPlayLive(int day, Club club, int team)
        {
            if (team == Us) return CanPlayLive(day, club);
            var r = OwnTeam(team);
            if (r == null || !Started || r.Players.Count == 0 || LiveDoneBy(team)) return false;
            int left = RoundDay(RoundsPlayed) - day;
            if (left <= 0 || left > LiveDays) return false;
            var p = NextPairing(team);
            // A ticket from before the club was ours has fixed the result already.
            return p != null && CoachedTeam(p.Value.home, p.Value.away) == team && TicketFor(p.Value.home, p.Value.away) == null;
        }

        /// <summary>Our teams whose match can be coached today, the main squad first.</summary>
        public List<int> TeamsToCoach(int day, Club club)
        {
            var l = new List<int>();
            if (CanPlayLive(day, club)) l.Add(Us);
            foreach (var r in _clubs) if (r.OwnedByUs && CanPlayLive(day, club, r.Id)) l.Add(r.Id);
            return l;
        }

        LiveMatch PlayLive(int team)
        {
            var pairing = NextPairing(team);
            var us = OwnTeam(team);
            if (pairing == null || us == null) return null;
            bool home = pairing.Value.home == team;
            var r = Rival(home ? pairing.Value.away : pairing.Value.home);
            if (r == null) return null;
            uint seed = Rng.State ^ (uint)(Season * 7919 + RoundsPlayed * 104729 + 1) ^ (uint)team * 2654435761u;
            return new LiveMatch(this, home, r.Name, Fighters(us), Fighters(r), RivalBonus(us) - RivalBonus(r), TacticOf(team), seed == 0 ? 1u : seed);
        }

        /// <summary>The team's coming match for the manager: goes on where it was left, or starts.</summary>
        public LiveMatch BeginLive(Club club, int team)
        {
            if (team == Us) return BeginLive(club);
            if (OwnTeam(team) == null) return null;
            var b = BookOf(team);
            if (RunningMatchOf(team) != null) return b.running;
            b.running = PlayLive(team); b.runningRound = RoundsPlayed; b.runningSeason = Season;
            return b.running;
        }

        public void KeepLive(LiveMatch m, int team)
        {
            if (team == Us) { KeepLive(m); return; }
            if (m == null || !m.Over || OwnTeam(team) == null) return;
            var b = BookOf(team);
            b.games = m.Games; b.round = RoundsPlayed; b.season = Season;
            b.running = null;
        }

        /// <summary>A match of a bought club's team that was coached live counts today.</summary>
        public event Action<RivalClub, MatchResult> TeamCoached;

        /// <summary>The live result of a bought club's team in place of the calculated one.</summary>
        MatchResult Coached(MatchResult calculated)
        {
            int team = CoachedTeam(calculated.HomeId, calculated.AwayId);
            if (team <= Us || !_books.TryGetValue(team, out var b)) return calculated;
            if (!LiveDoneBy(team) && RunningMatchOf(team) != null) { var m = b.running; m.Finish(); KeepLive(m, team); } // the team finished it alone
            if (!LiveDoneBy(team)) return calculated;
            string games = b.games;
            b.games = "";
            int home = 0;
            foreach (char c in games) if (c == 'H') home++;
            var res = new MatchResult { Day = calculated.Day, HomeId = calculated.HomeId, AwayId = calculated.AwayId, HomeGames = home, AwayGames = games.Length - home, Games = games, Live = true };
            TeamCoached?.Invoke(OwnTeam(team), res);
            return res;
        }

        /// <summary>The club isn't ours any more: the computer runs the team again.</summary>
        internal void ForgetTeam(RivalClub r) { if (r != null) _books.Remove(r.Id); }

        // ---------------------------------------------------------------- Training

        /// <summary>Extra training speed from our performance coaches in a bought club's hall, per player (set by ClubSimulation).</summary>
        internal Func<RivalClub, RivalPlayer, float> TeamCoaching;

        /// <summary>A computer club's own training speed.</summary>
        float TeamFactor(RivalClub r) => 0.4f + 0.2f * Mathf.Min(5f, r.CoachBudget / Mathf.Max(1f, Settings.budgetPerStar)); // like Club.TrainingFactor

        /// <summary>A normal training day's skill points for a player of a bought club's team.</summary>
        public float TeamDailyGain(RivalClub r, RivalPlayer p) =>
            p.Age > 30 ? 0f : 0.3f * (TeamFactor(r) + (TeamCoaching?.Invoke(r, p) ?? 0f)) * Mathf.Clamp01((p.Potential - p.Skill) / 25f);

        /// <summary>How much faster the player trains with our coach (0: no coach).</summary>
        public float TeamCoachingShare(RivalClub r, RivalPlayer p) => (TeamCoaching?.Invoke(r, p) ?? 0f) / Mathf.Max(0.1f, TeamFactor(r));

        // ---------------------------------------------------------------- Save

        void SaveTeams(LeagueSaveData d)
        {
            foreach (var kv in _books)
            {
                var b = kv.Value;
                if (OwnTeam(kv.Key) == null) continue;
                var s = new TeamLiveSaveData { club = kv.Key, tactic = (int)b.tactic, lineup = new List<int>(b.lineup) };
                if (LiveDoneBy(kv.Key)) { s.liveGames = b.games; s.liveRound = b.round; s.liveSeason = b.season; }
                if (RunningMatchOf(kv.Key) != null) { s.liveMatch = b.running.Save(); s.liveMatch.season = b.runningSeason; s.liveMatch.round = b.runningRound; }
                d.teams.Add(s);
            }
        }

        /// <summary>After the clubs are there. Whose they are is known later; until then nobody asks.</summary>
        void RestoreTeams(LeagueSaveData d)
        {
            if (d.teams == null) return;
            foreach (var s in d.teams)
            {
                if (s == null || s.club == Us || Rival(s.club) == null || _books.ContainsKey(s.club)) continue;
                var b = BookOf(s.club);
                if (Enum.IsDefined(typeof(MatchTactic), s.tactic)) b.tactic = (MatchTactic)s.tactic;
                if (s.lineup != null) b.lineup.AddRange(s.lineup);
                if (ValidGames(s.liveGames)) { b.games = s.liveGames; b.round = s.liveRound; b.season = s.liveSeason; }
                if (s.liveMatch != null && s.liveMatch.season > 0) { b.running = LiveMatch.From(this, s.liveMatch); b.runningRound = s.liveMatch.round; b.runningSeason = s.liveMatch.season; }
            }
        }
    }

    /// <summary>MATCH-009: somebody the manager can train with: a player of the main squad or of a bought club's team.</summary>
    public sealed class Trainee
    {
        public readonly ClubPlayer Squad;
        public readonly RivalPlayer Player;
        public readonly RivalClub Club;
        public Trainee(ClubPlayer p) { Squad = p; }
        public Trainee(RivalPlayer p, RivalClub club) { Player = p; Club = club; }
        public int Id => Squad?.Id ?? Player.Id;
        public string Name => Squad?.Name ?? Player.Name;
        public float Skill => Squad?.Skill ?? Player.Skill;
        public int Potential => Squad?.Potential ?? Player.Potential;
        public bool Same(Trainee t) => t != null && t.Squad == Squad && t.Player == Player;
    }

    public sealed partial class ClubSimulation
    {
        /// <summary>MATCH-009: the bought team that trains in this hall (null: none, or the main squad trains there).</summary>
        public RivalClub TeamIn(FacilityState hall)
        {
            if (!LeagueEnabled || hall == null || hall == MainFacility) return null;
            var t = MapClubOf(hall)?.Team;
            return t != null && t.OwnedByUs ? t : null;
        }

        /// <summary>The hall where they train (null: nowhere we could).</summary>
        FacilityState HallOf(Trainee t)
        {
            if (t == null) return null;
            if (t.Squad != null) return MainFacility;
            return t.Club.OwnedByUs && t.Club.HallId != null && _byId.TryGetValue(t.Club.HallId, out var h) && TeamIn(h) == t.Club && t.Club.Players.Contains(t.Player) ? h : null;
        }

        public bool CanTrainWith(Trainee t, out string reason)
        {
            if (t?.Squad != null) return Club.CanTrainWith(t.Squad, Day, out reason);
            reason = HallOf(t) == null ? "Unknown player" : t.Player.LastSessionDay >= Day ? $"{t.Name} trained with you today: again tomorrow" : null;
            return reason == null;
        }

        /// <summary>The skill points <paramref name="stars"/> stars bring now (never past the potential).</summary>
        public float SessionGain(Trainee t, int stars)
        {
            float quality = HallOf(t)?.TrainingQuality ?? 1f;
            if (t.Squad != null) return Club.SessionGain(t.Squad, stars, quality);
            return Mathf.Clamp(League.TeamDailyGain(t.Club, t.Player) * Mathf.Max(0f, quality) * Club.Settings.managerTraining.daysPerStar * stars, 0f, Mathf.Max(0f, t.Potential - t.Skill));
        }

        /// <summary>A finished session with 0–3 stars.</summary>
        public bool TryTrainWith(Trainee t, int stars, out float gained, out string reason, PlayerAttribute? focus = null)
        {
            if (t?.Squad != null) return TryTrainWithPlayer(t.Id, stars, out gained, out reason, focus);
            gained = 0f;
            if (!CanTrainWith(t, out reason)) return false;
            gained = SessionGain(t, Mathf.Clamp(stars, 0, 3));
            t.Player.Skill += gained;
            t.Player.LastSessionDay = Day;
            return true;
        }
    }
}
