using System;
using System.Collections.Generic;

namespace Trainoro.Simulation
{
    /// <summary>REVIEW-001: one finished season in numbers. The texts are made when it is shown.</summary>
    [Serializable]
    public class SeasonReview
    {
        public int season, division, position, change, won, lost, gamesFor, gamesAgainst;
        public string bestPlayer = ""; public int bestWon, bestLost;
        public string improved = ""; public float improvedBy;
        /// <summary>The best win: the opponent, the result and how much stronger they were (0: no win).</summary>
        public string matchOpponent = ""; public int matchUs, matchThem, matchDay; public float matchGap;
        public int membersFrom, membersTo, moneyFrom, moneyTo, trophies;
        /// <summary>Which club records it broke (see <see cref="SeasonBook.RecordNames"/>).</summary>
        public List<int> records = new List<int>();
    }

    /// <summary>
    /// REVIEW-001 (DR-101): keeps the running season's numbers (who won how many games, the best match, members and money at the
    /// start) and makes a review of them when it ends, with the club's records. It only watches.
    /// </summary>
    public sealed class SeasonBook
    {
        public const int KeepReviews = 10;
        public static readonly string[] RecordNames = { "Most wins in a season", "Best player's games won in a season", "Most members", "Strongest player", "Most money" };
        sealed class Tally { public string Name; public int Won, Lost; public float StartSkill; }

        readonly ClubSimulation _sim;
        readonly Dictionary<int, Tally> _tally = new Dictionary<int, Tally>();
        readonly List<SeasonReview> _reviews = new List<SeasonReview>();
        readonly int[] _records = new int[RecordNames.Length];
        SeasonReview _now = new SeasonReview();
        bool _running;

        public IReadOnlyList<SeasonReview> Reviews => _reviews;
        public SeasonReview Last => _reviews.Count > 0 ? _reviews[_reviews.Count - 1] : null;
        public int Record(int i) => _records[i];
        /// <summary>A season ended: its review is ready.</summary>
        public event Action<SeasonReview> Ready;

        internal SeasonBook(ClubSimulation sim)
        {
            _sim = sim;
            sim.League.MatchPlayed += OnMatch;
            sim.League.SeasonEnded += OnEnd;
            sim.League.TournamentPlayed += (t, _) => { if (t.WinnerClubId == League.Us) _now.trophies++; };
        }

        static int Members(ClubSimulation s) { int n = 0; foreach (var f in s.Facilities) n += f.Members; return n; }

        void Begin()
        {
            _running = true;
            _tally.Clear();
            _now = new SeasonReview { membersFrom = Members(_sim), moneyFrom = _sim.Ledger.Money };
            foreach (var p in _sim.Club.Players) Of(p);
        }

        Tally Of(ClubPlayer p)
        {
            if (!_tally.TryGetValue(p.Id, out var t)) _tally[p.Id] = t = new Tally { Name = p.Name, StartSkill = p.Skill };
            return t;
        }

        /// <summary>Once a day: starts the book of a new season and notes new players.</summary>
        internal void AdvanceDay()
        {
            if (!_sim.League.Started) return;
            if (!_running) Begin();
            foreach (var p in _sim.Club.Players) Of(p);
        }

        void OnMatch(MatchResult m, int money)
        {
            if (!_running) Begin();
            bool home = m.HomeId == League.Us;
            var lineup = _sim.League.OurLineup(_sim.Club);
            for (int k = 0; k < (m.Games?.Length ?? 0); k++)
            {
                var (h, a) = MatchDayModel.Pairing(k, _sim.League.Settings.teamSize);
                int i = home ? h : a;
                if (i >= lineup.Count) continue;
                var t = Of(lineup[i]);
                if (m.Games[k] == 'H' == home) t.Won++; else t.Lost++;
            }
            int us = home ? m.HomeGames : m.AwayGames, them = home ? m.AwayGames : m.HomeGames;
            if (us <= them) return;
            var opp = _sim.League.Rival(home ? m.AwayId : m.HomeId);
            if (opp == null) return;
            float gap = _sim.League.RivalStrength(opp) - _sim.League.OurStrength(_sim.Club);
            // The best win: against the strongest opponent, a clear result counts a little.
            if (_now.matchOpponent.Length > 0 && gap + (us - them) <= _now.matchGap + (_now.matchUs - _now.matchThem)) return;
            _now.matchOpponent = opp.Name; _now.matchUs = us; _now.matchThem = them; _now.matchDay = m.Day; _now.matchGap = gap;
        }

        void OnEnd(int position, int change)
        {
            if (!_running) return;
            var r = _now; var lg = _sim.League; var row = lg.Row(League.Us);
            r.season = lg.Season; r.division = lg.Division; r.position = position; r.change = change;
            r.won = row.Won; r.lost = row.Lost; r.gamesFor = row.GamesFor; r.gamesAgainst = row.GamesAgainst;
            r.membersTo = Members(_sim); r.moneyTo = _sim.Ledger.Money;
            float skill = 0f;
            foreach (var t in _tally.Values)
                if (t.Won > r.bestWon || (t.Won == r.bestWon && t.Won > 0 && t.Lost < r.bestLost)) { r.bestPlayer = t.Name; r.bestWon = t.Won; r.bestLost = t.Lost; }
            foreach (var p in _sim.Club.Players)
            {
                skill = Math.Max(skill, p.Skill);
                float by = p.Skill - Of(p).StartSkill;
                if (by > r.improvedBy + 0.05f) { r.improved = p.Name; r.improvedBy = by; }
            }
            Note(r, 0, r.won); Note(r, 1, r.bestWon); Note(r, 2, r.membersTo); Note(r, 3, (int)skill); Note(r, 4, r.moneyTo);
            _reviews.Add(r);
            while (_reviews.Count > KeepReviews) _reviews.RemoveAt(0);
            _running = false; // the next day opens the next season's book
            Ready?.Invoke(r);
        }

        void Note(SeasonReview r, int i, int value)
        {
            if (value <= _records[i]) return;
            if (_records[i] > 0) r.records.Add(i); // the first season sets them
            _records[i] = value;
        }

        internal SeasonBookSaveData ToSaveData()
        {
            var d = new SeasonBookSaveData { running = _running, now = _now, reviews = new List<SeasonReview>(_reviews), records = new List<int>(_records) };
            foreach (var t in _tally) d.tally.Add(new TallySaveData { id = t.Key, name = t.Value.Name, won = t.Value.Won, lost = t.Value.Lost, skill = t.Value.StartSkill });
            return d;
        }

        internal void Restore(SeasonBookSaveData d)
        {
            _tally.Clear(); _reviews.Clear(); Array.Clear(_records, 0, _records.Length);
            d = d ?? new SeasonBookSaveData();
            _running = d.running && d.now != null;
            _now = Clean(d.now ?? new SeasonReview());
            if (d.reviews != null) foreach (var r in d.reviews) if (r != null) _reviews.Add(Clean(r));
            if (d.records != null) for (int i = 0; i < Math.Min(d.records.Count, _records.Length); i++) _records[i] = Math.Max(0, d.records[i]);
            if (d.tally != null) foreach (var t in d.tally) if (t != null) _tally[t.id] = new Tally { Name = t.name ?? "", Won = Math.Max(0, t.won), Lost = Math.Max(0, t.lost), StartSkill = t.skill };
        }

        static SeasonReview Clean(SeasonReview r)
        {
            r.bestPlayer = r.bestPlayer ?? ""; r.improved = r.improved ?? ""; r.matchOpponent = r.matchOpponent ?? "";
            r.records = r.records ?? new List<int>(); r.records.RemoveAll(i => i < 0 || i >= RecordNames.Length);
            r.division = Math.Max(0, Math.Min(3, r.division));
            return r;
        }
    }
}
