using System;
using System.Collections.Generic;
using UnityEngine;

namespace Trainoro.Simulation
{
    /// <summary>One league division (SYS-004, Feature_Competitions.md). Money in dollars, budgets per day.</summary>
    [Serializable]
    public class DivisionSettings
    {
        public string title = "Local";
        [Tooltip("Reputation needed to be promoted into this division.")]
        public int minReputation = 0;
        public int entryFee = 200;
        public int winBonus = 50;
        public int[] prizes = { 1000, 500, 250 };
        public int tournamentPrize = 600;
        [Tooltip("Rival squad skill range when a club is created for this division.")]
        public int rivalSkillMin = 15, rivalSkillMax = 35;
        [Tooltip("Rival coach budget per day: drives how fast their squads improve.")]
        public int rivalBudgetMin = 25, rivalBudgetMax = 60;
        [Tooltip("Reputation-target points for playing in this division.")]
        public float reputationPoints = 0f;
    }

    /// <summary>League, rival clubs, matches and tournaments (SYS-004). Lives on <see cref="ClubSettings"/>.</summary>
    [Serializable]
    public class LeagueSettings
    {
        public DivisionSettings[] divisions =
        {
            new DivisionSettings { title = "Local", minReputation = 0, entryFee = 200, winBonus = 50, prizes = new[] { 1000, 500, 250 }, tournamentPrize = 600,
                                   rivalSkillMin = 12, rivalSkillMax = 32, rivalBudgetMin = 25, rivalBudgetMax = 60, reputationPoints = 0f },
            new DivisionSettings { title = "Regional", minReputation = 25, entryFee = 800, winBonus = 150, prizes = new[] { 4000, 2000, 1000 }, tournamentPrize = 2400,
                                   rivalSkillMin = 28, rivalSkillMax = 48, rivalBudgetMin = 80, rivalBudgetMax = 170, reputationPoints = 3f },
            new DivisionSettings { title = "National", minReputation = 45, entryFee = 3000, winBonus = 500, prizes = new[] { 15000, 8000, 4000 }, tournamentPrize = 9000,
                                   rivalSkillMin = 45, rivalSkillMax = 66, rivalBudgetMin = 260, rivalBudgetMax = 550, reputationPoints = 6f },
            new DivisionSettings { title = "International", minReputation = 70, entryFee = 10000, winBonus = 1500, prizes = new[] { 50000, 25000, 12000 }, tournamentPrize = 30000,
                                   rivalSkillMin = 62, rivalSkillMax = 84, rivalBudgetMin = 800, rivalBudgetMax = 1600, reputationPoints = 9f },
        };
        public int teamSize = 3;
        public int clubsPerDivision = 8;
        public int matchEveryDays = 7;
        public int breakDays = 7;
        [Tooltip("Skill difference for 10:1 odds in one game: P(win) = 1 / (1 + 10^(−Δ / k)).")]
        public float gameK = 25f;
        [Tooltip("± random form added to both sides' skill per game.")]
        public float formNoise = 4f;
        [Tooltip("Match bonus per star of the best performance coach working at home.")]
        public float coachBonusPerStar = 2f;
        [Tooltip("Rival coach budget per day that counts as one coach star.")]
        public float budgetPerStar = 60f;
        [Tooltip("Reputation-target points per net result over the last 5 matches (+3 wins → +4.5).")]
        public float formReputation = 1.5f;
        public float promotionReputation = 5f;
        [Tooltip("Travel cost of an away match as a share of the win bonus.")]
        public float travelShare = 0.1f;
        [Tooltip("Match experience: skill gain = this many days of normal training.")]
        public float experienceDays = 2f;
        public int tournamentEveryDays = 28;
        public int tournamentOffsetDays = 14;
        public int tournamentEntriesPerClub = 2;

        [Header("Tournament hall (ROOM-001 step 6), per division: Local, Regional, National, International")]
        [Tooltip("Ticket price at a home match or a hosted tournament.")]
        public int[] ticketPrice = { 4, 6, 10, 15 };
        [Tooltip("Spectators who would come to a home match at reputation 50 (× 0.5 at 0 up to × 1.5 at 100), up to the seats.")]
        public int[] spectatorDemand = { 10, 30, 70, 120 };
        [Tooltip("Fee for hosting the club tournament.")]
        public int[] hostingFee = { 500, 2000, 4000, 8000 };
        [Tooltip("Days of tickets a hosted tournament sells, and its crowd × this.")]
        public int hostedTournamentDays = 2;
        public float hostedTournamentCrowd = 1.5f;
        [Tooltip("Reputation-target points this season per home win in the tournament hall, and per hosted tournament.")]
        public float venueWinReputation = 0.2f;
        public float hostReputation = 1f;

        [Header("Fictional club names")]
        public string[] clubFirst = { "Riverside", "Harbour", "Northgate", "Millbrook", "Kingsmead", "Ashford", "Westbrook", "Lakeside", "Oakridge", "Crestview", "Sunfield", "Ironbridge", "Greenhill", "Bluewater", "Redwood", "Starling" };
        public string[] clubSecond = { "TTC", "Spin", "Table Tennis Club", "Smash", "Topspin", "Paddlers", "Racket Club", "Blades" };
    }

    public sealed class RivalPlayer
    {
        public int Id { get; internal set; }
        public string Name { get; internal set; }
        public float Skill { get; internal set; }
        public int Potential { get; internal set; }
    }

    /// <summary>A rival club in the league: squad, coach budget, form.</summary>
    public sealed class RivalClub
    {
        public int Id { get; internal set; }
        public string Name { get; internal set; }
        public int Division { get; internal set; }
        public int CoachBudget { get; internal set; }
        public List<RivalPlayer> Players { get; } = new List<RivalPlayer>();
        /// <summary>Last results, newest last: +1 win, −1 loss.</summary>
        public List<int> Form { get; } = new List<int>();
    }

    /// <summary>One team's row in the table. ClubId 0 = the player's club.</summary>
    public sealed class Standing
    {
        public int ClubId;
        public int Played, Won, Lost, GamesFor, GamesAgainst;
        public int Points => Won * 2;
        public int Difference => GamesFor - GamesAgainst;
    }

    public sealed class MatchResult
    {
        public int Round, Day, HomeId, AwayId, HomeGames, AwayGames;
        /// <summary>ROOM-001 step 6: our home match in the tournament hall: spectators and ticket money (not saved).</summary>
        public int Spectators, Tickets;
        /// <summary>MATCH-001: who won each game in order ('H' / 'A'; game k = home player k / 3 against away player k % 3). Not saved: empty after a load.</summary>
        public string Games = "";
        public bool Involves(int id) => HomeId == id || AwayId == id;
        public bool Won(int id) => (HomeId == id && HomeGames > AwayGames) || (AwayId == id && AwayGames > HomeGames);
    }

    public sealed class TournamentResult
    {
        public int Day;
        public string WinnerName, RunnerUpName;
        public int WinnerClubId, RunnerUpClubId;
        /// <summary>Best round our players reached: 0 = first round … 3 = final, 4 = won.</summary>
        public int OurBestRound;
        /// <summary>ROOM-001 step 6: hosted in our tournament hall: spectators over its days, tickets + hosting fee (not saved).</summary>
        public bool Hosted;
        public int Spectators, HostingIncome;
        /// <summary>MATCH-003: the bracket, round by round (first round … final), for the show in the hall. Not saved.</summary>
        public List<List<TournamentMatch>> Rounds = new List<List<TournamentMatch>>();
    }

    /// <summary>MATCH-003: one knockout game of a tournament.</summary>
    public sealed class TournamentMatch
    {
        public string NameA, NameB;
        public int ClubA, ClubB;
        public bool AWon;
        public bool Involves(int clubId) => ClubA == clubId || ClubB == clubId;
        public string Winner => AWon ? NameA : NameB;
        public int WinnerClub => AWon ? ClubA : ClubB;
    }

    /// <summary>
    /// SYS-004: the club's division, rival clubs, a double round robin of 14 weekly matches, promotion / relegation and
    /// monthly tournaments. Matches are statistical (9 singles, first to 5). Plain C#, deterministic with its own RNG.
    /// Owned by <see cref="ClubSimulation"/>; off unless <see cref="ClubSimulation.LeagueEnabled"/>.
    /// </summary>
    public sealed class League
    {
        public const int Us = 0;
        public LeagueSettings Settings { get; }
        public SimRandom Rng { get; }
        public int Division { get; private set; }
        public int Season { get; private set; }
        /// <summary>Day the current season started (round r is played on start + (r + 1) × matchEveryDays).</summary>
        public int SeasonStartDay { get; private set; }
        public IReadOnlyList<RivalClub> Rivals => _rivals;
        public IReadOnlyList<Standing> Table => _table;
        public IReadOnlyList<MatchResult> Results => _results;
        public TournamentResult LastTournament { get; private set; }
        /// <summary>ROOM-001 step 6: reputation-target points this season from the tournament hall (home wins, hosting).</summary>
        public float SeasonVenuePoints { get; private set; }
        /// <summary>Our last results, newest last: +1 win, −1 loss.</summary>
        public List<int> OurForm { get; } = new List<int>();
        /// <summary>Tournament finals / wins by our players this season (exposure for sponsors).</summary>
        public int SeasonTournamentPoints { get; private set; }
        public bool Started => Season > 0;

        /// <summary>MATCH-003: the first tournament day on or after <paramref name="day"/> (−1 when tournaments are off).</summary>
        public int NextTournamentDay(int day)
        {
            int every = Settings.tournamentEveryDays, offset = Settings.tournamentOffsetDays;
            if (every <= 0) return -1;
            if (day <= offset) return offset;
            int k = (day - offset + every - 1) / every;
            return offset + k * every;
        }
        public DivisionSettings Current => Settings.divisions[Mathf.Clamp(Division, 0, Settings.divisions.Length - 1)];

        public event Action<MatchResult, int> MatchPlayed;        // our match, money booked
        public event Action<int, int> SeasonEnded;                // our position (1-based), division change (−1/0/+1)
        public event Action<TournamentResult, int> TournamentPlayed; // result, our prize

        readonly List<RivalClub> _rivals = new List<RivalClub>();
        readonly List<Standing> _table = new List<Standing>();
        readonly List<MatchResult> _results = new List<MatchResult>();
        int _nextId = 1;
        readonly List<int> _lineup = new List<int>(); // our chosen player ids (empty = best 3)

        public League(LeagueSettings settings, uint seed)
        {
            Settings = settings ?? new LeagueSettings();
            Rng = new SimRandom(seed);
        }

        // ---------------------------------------------------------------- Strength

        /// <summary>P(A wins one game) from the skill difference.</summary>
        public static float WinChance(float a, float b, float k) => 1f / (1f + Mathf.Pow(10f, -(a - b) / Mathf.Max(1f, k)));

        public float RivalBonus(RivalClub r) => Settings.coachBonusPerStar * Mathf.Min(5f, r.CoachBudget / Mathf.Max(1f, Settings.budgetPerStar));

        /// <summary>Our match bonus: best performance coach working at home (stars × morale factor).</summary>
        public float OurBonus(Club club)
        {
            float best = 0f;
            foreach (var c in club.Coaches)
                if (c.Role == CoachRole.Performance && !c.Lent) best = Mathf.Max(best, c.Stars * club.MoraleFactor(c));
            return Settings.coachBonusPerStar * best + club.RoomMatchBonus; // ROOM-006: physio
        }

        /// <summary>Our lineup: the chosen players still in the squad, filled up with the best others (may be short).</summary>
        public List<ClubPlayer> OurLineup(Club club)
        {
            var list = new List<ClubPlayer>();
            foreach (int id in _lineup) { var p = Find(club, id); if (p != null && list.Count < Settings.teamSize) list.Add(p); }
            var rest = new List<ClubPlayer>(club.Players);
            rest.Sort((a, b) => b.Skill.CompareTo(a.Skill));
            foreach (var p in rest) if (list.Count < Settings.teamSize && !list.Contains(p)) list.Add(p);
            return list;
        }

        public void SetLineup(IEnumerable<int> playerIds) { _lineup.Clear(); if (playerIds != null) _lineup.AddRange(playerIds); }
        public IReadOnlyList<int> ChosenLineup => _lineup;

        static ClubPlayer Find(Club club, int id) { foreach (var p in club.Players) if (p.Id == id) return p; return null; }

        /// <summary>A rival's best <paramref name="n"/> players (their match lineup).</summary>
        public static List<RivalPlayer> Best(RivalClub r, int n)
        {
            var l = new List<RivalPlayer>(r.Players);
            l.Sort((a, b) => b.Skill.CompareTo(a.Skill));
            if (l.Count > n) l.RemoveRange(n, l.Count - n);
            return l;
        }

        /// <summary>Team strength for display: average lineup skill + match bonus.</summary>
        public float OurStrength(Club club)
        {
            var l = OurLineup(club);
            float sum = 0f; foreach (var p in l) sum += club.MatchSkill(p); // PLAYER-002: morale
            return sum / Mathf.Max(1, Settings.teamSize) + OurBonus(club);
        }

        /// <summary>
        /// Where a club joins the league the first time: the highest division whose reputation minimum it meets and
        /// whose average rival skill its team already reaches. A new game starts Local; an established save
        /// (v9 → v10) doesn't have to win its way up from the bottom against far weaker clubs.
        /// </summary>
        public int EntryDivision(Club club)
        {
            float strength = OurStrength(club);
            for (int i = Settings.divisions.Length - 1; i > 0; i--)
            {
                var d = Settings.divisions[i];
                // A typical rival: average skill plus the match bonus its average coach budget buys.
                float budget = (d.rivalBudgetMin + d.rivalBudgetMax) * 0.5f;
                float typical = (d.rivalSkillMin + d.rivalSkillMax) * 0.5f
                              + Settings.coachBonusPerStar * Mathf.Min(5f, budget / Mathf.Max(1f, Settings.budgetPerStar));
                if (club.Reputation >= d.minReputation && strength >= typical) return i;
            }
            return 0;
        }

        public float RivalStrength(RivalClub r)
        {
            var l = Best(r, Settings.teamSize);
            float sum = 0f; foreach (var p in l) sum += p.Skill;
            return sum / Mathf.Max(1, Settings.teamSize) + RivalBonus(r);
        }

        // ---------------------------------------------------------------- Season

        /// <summary>Starts a season in <paramref name="division"/> on <paramref name="day"/>: rivals for that level, fresh table.</summary>
        public void StartSeason(int day, int division, Ledger ledger)
        {
            Division = Mathf.Clamp(division, 0, Settings.divisions.Length - 1);
            Season++;
            SeasonStartDay = day;
            RoundsPlayed = 0; // KI-059: was kept at 14, so no match was ever played after the first season
            SeasonTournamentPoints = 0;
            SeasonVenuePoints = 0f;
            // Keep rivals that are still in this division; create the rest.
            _rivals.RemoveAll(r => r.Division != Division);
            while (_rivals.Count < Settings.clubsPerDivision - 1) _rivals.Add(NewRival(Division));
            _table.Clear();
            _table.Add(new Standing { ClubId = Us });
            foreach (var r in _rivals) _table.Add(new Standing { ClubId = r.Id });
            _results.Clear();
            if (Current.entryFee > 0 && ledger != null) ledger.Add(-Current.entryFee, $"{Current.title} league entry", FinanceCategory.League);
        }

        RivalClub NewRival(int division)
        {
            var d = Settings.divisions[division];
            var r = new RivalClub { Id = _nextId++, Name = UniqueClubName(), Division = division, CoachBudget = Rng.Range(d.rivalBudgetMin, d.rivalBudgetMax + 1) };
            for (int i = 0; i < 4; i++)
            {
                int skill = Rng.Range(d.rivalSkillMin, d.rivalSkillMax + 1);
                r.Players.Add(new RivalPlayer { Id = _nextId++, Name = NameGenerator.Next(Rng), Skill = skill, Potential = Math.Min(98, skill + Rng.Range(10, 30)) });
            }
            return r;
        }

        string UniqueClubName()
        {
            for (int i = 0; i < 30; i++)
            {
                string n = $"{Rng.Pick(Settings.clubFirst)} {Rng.Pick(Settings.clubSecond)}";
                if (_rivals.Find(x => x.Name == n) == null) return n;
            }
            return $"{Settings.clubFirst[0]} {Settings.clubSecond[0]} {_nextId}";
        }

        public int Rounds => 2 * (Settings.clubsPerDivision - 1);
        public int RoundDay(int round) => SeasonStartDay + (round + 1) * Math.Max(1, Settings.matchEveryDays);
        public int SeasonEndDay => RoundDay(Rounds - 1) + Math.Max(0, Settings.breakDays);
        public int RoundsPlayed { get; private set; }

        /// <summary>Circle-method pairing for a double round robin; team 0 = us, 1… = rivals in table order.</summary>
        List<(int home, int away)> Pairings(int round)
        {
            int n = _table.Count, half = n / 2, r = round % (n - 1);
            var ids = new List<int>(); foreach (var s in _table) ids.Add(s.ClubId);
            var rotated = new List<int> { ids[0] };
            for (int i = 0; i < n - 1; i++) rotated.Add(ids[1 + (i + r) % (n - 1)]);
            var list = new List<(int, int)>();
            bool second = round >= n - 1;
            for (int i = 0; i < half; i++)
            {
                int a = rotated[i], b = rotated[n - 1 - i];
                bool flip = (i == 0 ? r % 2 == 1 : i % 2 == 1) ^ second;
                list.Add(flip ? (b, a) : (a, b));
            }
            return list;
        }

        public (int home, int away)? NextOpponentPairing()
        {
            if (!Started || RoundsPlayed >= Rounds) return null;
            foreach (var p in Pairings(RoundsPlayed)) if (p.home == Us || p.away == Us) return p;
            return null;
        }

        public RivalClub Rival(int id) => _rivals.Find(r => r.Id == id);
        public Standing Row(int id) => _table.Find(s => s.ClubId == id);

        /// <summary>Table sorted: points, then game difference, then games won.</summary>
        public List<Standing> Sorted()
        {
            var l = new List<Standing>(_table);
            l.Sort((a, b) => a.Points != b.Points ? b.Points.CompareTo(a.Points) : a.Difference != b.Difference ? b.Difference.CompareTo(a.Difference) : b.GamesFor.CompareTo(a.GamesFor));
            return l;
        }

        public int Position(int id) { var s = Sorted(); for (int i = 0; i < s.Count; i++) if (s[i].ClubId == id) return i + 1; return s.Count; }

        // ---------------------------------------------------------------- Daily

        /// <summary>Weekly rival training, match days, tournaments, season end.</summary>
        public void AdvanceDay(int day, Club club, Ledger ledger, float hallQuality)
        {
            if (!Started) { StartSeason(day, EntryDivision(club), ledger); return; }
            if (day % 7 == 0) TrainRivals();
            if (RoundsPlayed < Rounds && day >= RoundDay(RoundsPlayed)) PlayRound(day, club, ledger, hallQuality);
            if (Settings.tournamentEveryDays > 0 && day >= Settings.tournamentOffsetDays && (day - Settings.tournamentOffsetDays) % Settings.tournamentEveryDays == 0)
                PlayTournament(day, club, ledger);
            if (RoundsPlayed >= Rounds && day >= SeasonEndDay) EndSeason(day, club, ledger);
        }

        /// <summary>Rivals improve every week from their coach budget (the user's "spending drives training").</summary>
        void TrainRivals()
        {
            foreach (var r in _rivals)
            {
                float factor = 0.4f + 0.2f * Mathf.Min(5f, r.CoachBudget / Mathf.Max(1f, Settings.budgetPerStar)); // like Club.TrainingFactor
                foreach (var p in r.Players)
                {
                    float gap = Mathf.Clamp01((p.Potential - p.Skill) / 25f);
                    p.Skill = Mathf.Min(p.Potential, p.Skill + 0.3f * 7f * factor * gap);
                }
            }
        }

        void PlayRound(int day, Club club, Ledger ledger, float hallQuality)
        {
            foreach (var (home, away) in Pairings(RoundsPlayed))
            {
                var res = Play(home, away, club, day);
                res.Round = RoundsPlayed;
                _results.Add(res);
                Book(res);
                if (res.Involves(Us))
                {
                    bool won = res.Won(Us);
                    AddForm(OurForm, won ? 1 : -1);
                    int money = 0;
                    if (won && Current.winBonus > 0) { ledger.Add(Current.winBonus, "League win bonus", FinanceCategory.Prizes); money += Current.winBonus; }
                    if (res.HomeId == Us && club.HasVenue)
                    {
                        // ROOM-001 step 6: played in the tournament hall in front of paying spectators.
                        res.Spectators = Spectators(club, 1f);
                        res.Tickets = res.Spectators * At(Settings.ticketPrice);
                        if (res.Tickets > 0) { ledger.Add(res.Tickets, "Match tickets", FinanceCategory.Tickets); money += res.Tickets; }
                        if (won) SeasonVenuePoints += Math.Max(0f, Settings.venueWinReputation);
                    }
                    if (res.AwayId == Us)
                    {
                        int travel = Mathf.RoundToInt(Current.winBonus * Settings.travelShare);
                        if (travel > 0) { ledger.Add(-travel, "League travel", FinanceCategory.League); money -= travel; }
                    }
                    GiveExperience(club, OurLineup(club), hallQuality);
                    club.AfterLeagueMatch(OurLineup(club), won, day); // PLAYER-002: playing time and result move morale
                    MatchPlayed?.Invoke(res, money);
                }
                else
                {
                    var h = Rival(res.HomeId); var a = Rival(res.AwayId);
                    if (h != null) AddForm(h.Form, res.HomeGames > res.AwayGames ? 1 : -1);
                    if (a != null) AddForm(a.Form, res.AwayGames > res.HomeGames ? 1 : -1);
                }
            }
            RoundsPlayed++;
        }

        /// <summary>ROOM-001 step 6: a per-division value (the last entry for divisions past the array).</summary>
        int At(int[] perDivision) => perDivision == null || perDivision.Length == 0 ? 0 : perDivision[Mathf.Clamp(Division, 0, perDivision.Length - 1)];

        /// <summary>ROOM-001 step 6: spectators at one event day: the division's demand × reputation (0.5 … 1.5) × <paramref name="crowd"/>, up to the seats.</summary>
        public int Spectators(Club club, float crowd)
        {
            if (club == null || !club.HasVenue) return 0;
            float rep = Mathf.Clamp(0.5f + club.Reputation / 100f, 0.5f, 1.5f);
            int demand = Mathf.FloorToInt(At(Settings.spectatorDemand) * rep * Mathf.Max(0f, crowd) + 1e-4f);
            return Math.Min(club.VenueSeats, Math.Max(0, demand));
        }

        static void AddForm(List<int> form, int r) { form.Add(r); while (form.Count > 5) form.RemoveAt(0); }

        void Book(MatchResult r)
        {
            var h = Row(r.HomeId); var a = Row(r.AwayId);
            h.Played++; a.Played++;
            h.GamesFor += r.HomeGames; h.GamesAgainst += r.AwayGames;
            a.GamesFor += r.AwayGames; a.GamesAgainst += r.HomeGames;
            if (r.HomeGames > r.AwayGames) { h.Won++; a.Lost++; } else { a.Won++; h.Lost++; }
        }

        /// <summary>9 singles (each player against each), first to 5 wins the match.</summary>
        MatchResult Play(int home, int away, Club club, int day)
        {
            var hs = Skills(home, club, out float hb);
            var aw = Skills(away, club, out float ab);
            if (home == Us) hb += club.VenueHomeBonus; // ROOM-001 step 6: home advantage in the tournament hall
            int hg = 0, ag = 0, need = (Settings.teamSize * Settings.teamSize) / 2 + 1;
            var games = new System.Text.StringBuilder(9);
            for (int i = 0; i < Settings.teamSize && hg < need && ag < need; i++)
                for (int j = 0; j < Settings.teamSize && hg < need && ag < need; j++)
                {
                    float a = (i < hs.Count ? hs[i] + hb : -999f) + Noise();
                    float b = (j < aw.Count ? aw[j] + ab : -999f) + Noise();
                    if (Rng.NextFloat() < WinChance(a, b, Settings.gameK)) { hg++; games.Append('H'); } else { ag++; games.Append('A'); }
                }
            return new MatchResult { Day = day, HomeId = home, AwayId = away, HomeGames = hg, AwayGames = ag, Games = games.ToString() };
        }

        float Noise() => Settings.formNoise <= 0f ? 0f : Rng.Range(-Settings.formNoise, Settings.formNoise);

        List<float> Skills(int id, Club club, out float bonus)
        {
            var l = new List<float>();
            if (id == Us) { foreach (var p in OurLineup(club)) l.Add(club.MatchSkill(p)); bonus = OurBonus(club); } // PLAYER-002: morale
            else { var r = Rival(id); foreach (var p in Best(r, Settings.teamSize)) l.Add(p.Skill); bonus = RivalBonus(r); }
            return l;
        }

        void GiveExperience(Club club, List<ClubPlayer> players, float hallQuality)
        {
            foreach (var p in players) club.AddExperience(p, club.DailyGain(p, hallQuality) * Settings.experienceDays);
        }

        // ---------------------------------------------------------------- Tournament

        /// <summary>16 entries (our 2 best + the best of each rival), knockout, single games.</summary>
        void PlayTournament(int day, Club club, Ledger ledger)
        {
            var entries = new List<(string name, int clubId, float skill)>();
            var ours = OurLineup(club);
            float ourBonus = OurBonus(club);
            for (int i = 0; i < Math.Min(Settings.tournamentEntriesPerClub, ours.Count); i++) entries.Add((ours[i].Name, Us, club.MatchSkill(ours[i]) + ourBonus));
            foreach (var r in _rivals)
            {
                var best = Best(r, Settings.tournamentEntriesPerClub);
                foreach (var p in best) entries.Add((p.Name, r.Id, p.Skill + RivalBonus(r)));
            }
            if (entries.Count < 2) return;
            // Shuffle, trim to a power of two.
            for (int i = entries.Count - 1; i > 0; i--) { int j = Rng.Range(0, i + 1); var t = entries[i]; entries[i] = entries[j]; entries[j] = t; }
            int size = 1; while (size * 2 <= entries.Count) size *= 2;
            entries.RemoveRange(size, entries.Count - size);
            int ourBest = -1, round = 0;
            (string name, int clubId, float skill) runnerUp = default;
            var rounds = new List<List<TournamentMatch>>();
            while (entries.Count > 1)
            {
                var next = new List<(string, int, float)>();
                var games = new List<TournamentMatch>();
                rounds.Add(games);
                for (int i = 0; i + 1 < entries.Count; i += 2)
                {
                    var a = entries[i]; var b = entries[i + 1];
                    bool aWins = Rng.NextFloat() < WinChance(a.skill + Noise(), b.skill + Noise(), Settings.gameK);
                    if (a.clubId == Us || b.clubId == Us) ourBest = Math.Max(ourBest, round);
                    if (entries.Count == 2) runnerUp = aWins ? b : a;
                    next.Add(aWins ? a : b);
                    games.Add(new TournamentMatch { NameA = a.name, NameB = b.name, ClubA = a.clubId, ClubB = b.clubId, AWon = aWins });
                }
                entries = next; round++;
            }
            var winner = entries[0];
            if (winner.clubId == Us) ourBest = round; // won it
            int prize = 0;
            if (winner.clubId == Us) prize += Current.tournamentPrize;
            if (runnerUp.clubId == Us && runnerUp.name != null) prize += Current.tournamentPrize / 2;
            if (prize > 0) ledger.Add(prize, "Tournament prize money", FinanceCategory.Prizes);
            // ROOM-001 step 6: with a tournament hall the club hosts it: fee, tickets for its days, reputation.
            bool hosted = club.HasVenue;
            int spectators = 0, hosting = 0;
            if (hosted)
            {
                spectators = Spectators(club, Settings.hostedTournamentCrowd) * Math.Max(1, Settings.hostedTournamentDays);
                int fee = Math.Max(0, At(Settings.hostingFee)), tickets = spectators * At(Settings.ticketPrice);
                if (fee > 0) ledger.Add(fee, "Tournament hosting fee", FinanceCategory.Tickets);
                if (tickets > 0) ledger.Add(tickets, "Tournament tickets", FinanceCategory.Tickets);
                hosting = fee + tickets;
                SeasonVenuePoints += Math.Max(0f, Settings.hostReputation);
            }
            if (winner.clubId == Us) SeasonTournamentPoints += 2; else if (runnerUp.clubId == Us && runnerUp.name != null) SeasonTournamentPoints += 1;
            LastTournament = new TournamentResult
            {
                Day = day, WinnerName = winner.name, WinnerClubId = winner.clubId,
                RunnerUpName = runnerUp.name, RunnerUpClubId = runnerUp.clubId, OurBestRound = ourBest,
                Hosted = hosted, Spectators = spectators, HostingIncome = hosting, Rounds = rounds,
            };
            TournamentPlayed?.Invoke(LastTournament, prize);
        }

        // ---------------------------------------------------------------- Season end

        void EndSeason(int day, Club club, Ledger ledger)
        {
            int pos = Position(Us);
            if (pos <= Current.prizes.Length && Current.prizes[pos - 1] > 0)
                ledger.Add(Current.prizes[pos - 1], $"{Current.title} league prize ({Ordinal(pos)})", FinanceCategory.Prizes);
            int change = 0;
            int maxDiv = Settings.divisions.Length - 1;
            if (pos <= 2 && Division < maxDiv && club.Reputation >= Settings.divisions[Division + 1].minReputation) change = 1;
            else if (pos > _table.Count - 2 && Division > 0) change = -1;
            // Rivals: the best two go up a level in strength (their squads stay), the worst two drop out; the club's new
            // division gets new rivals where needed (StartSeason keeps rivals of the same division).
            int newDivision = Division + change;
            SeasonEnded?.Invoke(pos, change);
            StartSeason(day, newDivision, ledger);
        }

        public static string Ordinal(int n) => n + (n % 100 is >= 11 and <= 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });

        /// <summary>Reputation-target points: division plus recent form (DR-035).</summary>
        public float ReputationPoints()
        {
            if (!Started) return 0f;
            int sum = 0; foreach (int f in OurForm) sum += f;
            return Current.reputationPoints + Settings.formReputation * sum + SeasonVenuePoints;
        }

        // ---------------------------------------------------------------- Save

        internal LeagueSaveData ToSaveData()
        {
            var d = new LeagueSaveData
            {
                rngState = Rng.State, division = Division, season = Season, seasonStartDay = SeasonStartDay, roundsPlayed = RoundsPlayed,
                nextId = _nextId, tournamentPoints = SeasonTournamentPoints, venuePoints = SeasonVenuePoints, ourForm = new List<int>(OurForm), lineup = new List<int>(_lineup),
            };
            foreach (var r in _rivals)
            {
                var rd = new RivalSaveData { id = r.Id, name = r.Name, division = r.Division, budget = r.CoachBudget, form = new List<int>(r.Form) };
                foreach (var p in r.Players) rd.players.Add(new RivalPlayerSaveData { id = p.Id, name = p.Name, skill = p.Skill, potential = p.Potential });
                d.rivals.Add(rd);
            }
            foreach (var s in _table) d.table.Add(new StandingSaveData { clubId = s.ClubId, played = s.Played, won = s.Won, lost = s.Lost, gamesFor = s.GamesFor, gamesAgainst = s.GamesAgainst });
            foreach (var r in _results) d.results.Add(new MatchSaveData { round = r.Round, day = r.Day, home = r.HomeId, away = r.AwayId, homeGames = r.HomeGames, awayGames = r.AwayGames });
            if (LastTournament != null)
                d.lastTournament = new TournamentSaveData { day = LastTournament.Day, winner = LastTournament.WinnerName, winnerClub = LastTournament.WinnerClubId, runnerUp = LastTournament.RunnerUpName, runnerUpClub = LastTournament.RunnerUpClubId, ourBest = LastTournament.OurBestRound };
            return d;
        }

        internal void Restore(LeagueSaveData d)
        {
            _rivals.Clear(); _table.Clear(); _results.Clear(); OurForm.Clear(); _lineup.Clear();
            Season = 0; LastTournament = null; SeasonVenuePoints = 0f;
            if (d == null || d.season <= 0) return; // not started: starts on the next day
            Rng.Restore(d.rngState);
            Division = Mathf.Clamp(d.division, 0, Settings.divisions.Length - 1);
            Season = d.season; SeasonStartDay = d.seasonStartDay; RoundsPlayed = d.roundsPlayed; _nextId = Math.Max(1, d.nextId);
            SeasonTournamentPoints = d.tournamentPoints;
            SeasonVenuePoints = Math.Max(0f, d.venuePoints);
            if (d.ourForm != null) OurForm.AddRange(d.ourForm);
            if (d.lineup != null) _lineup.AddRange(d.lineup);
            if (d.rivals != null)
                foreach (var rd in d.rivals)
                {
                    var r = new RivalClub { Id = rd.id, Name = rd.name, Division = rd.division, CoachBudget = rd.budget };
                    if (rd.players != null) foreach (var p in rd.players) r.Players.Add(new RivalPlayer { Id = p.id, Name = p.name, Skill = p.skill, Potential = p.potential });
                    if (rd.form != null) r.Form.AddRange(rd.form);
                    _rivals.Add(r);
                    _nextId = Math.Max(_nextId, r.Id + 1);
                }
            if (d.table != null) foreach (var s in d.table) _table.Add(new Standing { ClubId = s.clubId, Played = s.played, Won = s.won, Lost = s.lost, GamesFor = s.gamesFor, GamesAgainst = s.gamesAgainst });
            // KI-059 repair: saves from the bug have a new season's empty table with every round marked as played.
            if (RoundsPlayed > 0 && _table.Count > 0 && _table.TrueForAll(s => s.Played == 0)) RoundsPlayed = 0;
            if (d.results != null) foreach (var m in d.results) _results.Add(new MatchResult { Round = m.round, Day = m.day, HomeId = m.home, AwayId = m.away, HomeGames = m.homeGames, AwayGames = m.awayGames });
            if (d.lastTournament != null && !string.IsNullOrEmpty(d.lastTournament.winner))
                LastTournament = new TournamentResult { Day = d.lastTournament.day, WinnerName = d.lastTournament.winner, WinnerClubId = d.lastTournament.winnerClub, RunnerUpName = d.lastTournament.runnerUp, RunnerUpClubId = d.lastTournament.runnerUpClub, OurBestRound = d.lastTournament.ourBest };
        }
    }
}
