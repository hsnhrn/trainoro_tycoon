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
            new DivisionSettings { title = "National", minReputation = 55, entryFee = 3000, winBonus = 500, prizes = new[] { 15000, 8000, 4000 }, tournamentPrize = 9000,
                                   rivalSkillMin = 45, rivalSkillMax = 66, rivalBudgetMin = 260, rivalBudgetMax = 550, reputationPoints = 6f },
            new DivisionSettings { title = "International", minReputation = 85, entryFee = 10000, winBonus = 1500, prizes = new[] { 50000, 25000, 12000 }, tournamentPrize = 30000,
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

        [Header("Watching other leagues (MATCH-007)")]
        [Tooltip("A seat at the court costs this many times a seat in the stand (ticketPrice).")]
        public int courtSeatFactor = 4;
        [Tooltip("A squad player who saw this many games of a higher league learns: days of normal training, and mood; once in so many days.")]
        public int watchGames = 2;
        public float watchDays = 1f, watchMorale = 3f;
        public int watchPauseDays = 7;
        [Tooltip("MATCH-008: a free pass for a match of the highest other league comes every so many match weeks.")]
        public int passWeeksMin = 3, passWeeksMax = 5;

        [Header("Grand Masters (REGION-001): once a season at Crown Bay")]
        [Tooltip("Days after the season start: a league match day, so its show never cuts one of ours in half (moved by weeks when the monthly tournament is close).")]
        public int grandMastersDay = 49;
        public int grandMastersPlayers = 16;
        [Tooltip("At most this many players from one club.")]
        public int grandMastersPerClub = 2;
        public int grandMastersPrize = 150000;
        [Tooltip("Broadcast and hosting fee, ticket price, days of tickets, crowd × this.")]
        public int grandMastersFee = 100000;
        public int grandMastersTicket = 60;
        public int grandMastersDays = 3;
        public float grandMastersCrowd = 4f;
        public float grandMastersReputation = 4f;

        [Header("Computer clubs (REGION-001), per division")]
        [Tooltip("Players in a computer club's team.")]
        public int rivalSquad = 6;
        [Tooltip("Money a computer club starts with and earns a week (sponsors, members); spent on players.")]
        public int[] clubStartMoney = { 3000, 15000, 50000, 200000 };
        public int[] clubWeeklyIncome = { 150, 500, 1800, 7000 };
        [Tooltip("A computer club saves at most this many weeks of income.")]
        public int clubMoneyWeeks = 30;
        [Tooltip("Computer clubs' players stop at this age; a youngster takes the place.")]
        public int rivalRetireAge = 35;
    }

    public sealed class RivalPlayer
    {
        public int Id { get; internal set; }
        public string Name { get; internal set; }
        public float Skill { get; internal set; }
        public int Potential { get; internal set; }
        /// <summary>REGION-001: players of computer clubs age, decline and stop, so the league keeps renewing itself.</summary>
        public int Age { get; internal set; } = 20;
        /// <summary>Day of the year they get older (−1: from the id). A transfer keeps it.</summary>
        public int BirthDay { get; internal set; } = -1;
        /// <summary>MATCH-009: the day the manager last trained with them (in a bought club's team).</summary>
        public int LastSessionDay { get; internal set; } = -1;
        /// <summary>TRAIN-001: whose natural strengths they have (their own id, or the one they came with), and what was trained (null: nothing).</summary>
        public int ProfileId { get => _profileId != 0 ? _profileId : Id; internal set => _profileId = value; }
        int _profileId;
        public float[] Trained { get; internal set; }
        /// <summary>CHAR-011: how they look, a place in <see cref="PlayerFaces.All"/> + 1 (0: not chosen yet).</summary>
        public int Face { get; internal set; }
        /// <summary>TRAIN-001: the last singles in the league, the newest last: '1' won, '0' lost.</summary>
        public string Singles { get; internal set; } = "";
        /// <summary>The same person in a computer club's or a bought club's team.</summary>
        internal static RivalPlayer From(ClubPlayer p, int id) => new RivalPlayer { Id = id, ProfileId = p.ProfileId, Face = p.Face, Trained = p.Trained, Singles = p.Singles, Name = p.Name, Skill = p.Skill, Potential = p.Potential, Age = p.Age, BirthDay = p.BirthDay };
        public int BirthDayOrDefault => BirthDay >= 0 ? BirthDay : Club.BirthDayOf(Id, 365);
    }

    /// <summary>A computer club's team in the league: squad, coach budget, form. It exists for good, in one of the four divisions.</summary>
    public sealed class RivalClub
    {
        public int Id { get; internal set; }
        public string Name { get; internal set; }
        public int Division { get; internal set; }
        public int CoachBudget { get; internal set; }
        /// <summary>REGION-001: the club on the map this team belongs to.</summary>
        public string MapId { get; internal set; }
        /// <summary>REGION-001: the player owns this club: it plays on under its own name, its prize money is the player's.</summary>
        public bool OwnedByUs { get; internal set; }
        /// <summary>FIN-001: the player's hall this team belongs to (null: not ours): its prizes and fees are booked there.</summary>
        public string HallId { get; internal set; }
        /// <summary>REGION-001: what the club can spend on players.</summary>
        public int Money { get; internal set; }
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
        /// <summary>MATCH-005: the manager was at the table, so the result is already known (not saved).</summary>
        public bool Live;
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
        /// <summary>Days of tickets (0: a normal tournament's).</summary>
        public int Days;
        /// <summary>REGION-001: Crown Bay's Grand Masters.</summary>
        public bool Grand;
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
    /// SYS-004 / REGION-001: four divisions with the region's clubs and the player's team, a double round robin of 14 weekly matches, promotion / relegation and
    /// monthly tournaments. Matches are statistical (9 singles, first to 5). Plain C#, deterministic with its own RNG.
    /// Owned by <see cref="ClubSimulation"/>; off unless <see cref="ClubSimulation.LeagueEnabled"/>.
    /// </summary>
    public sealed partial class League
    {
        public const int Us = 0;
        public LeagueSettings Settings { get; }
        public SimRandom Rng { get; }
        public int Division { get; private set; }
        public int Season { get; private set; }
        /// <summary>Day the current season started (round r is played on start + (r + 1) × matchEveryDays).</summary>
        public int SeasonStartDay { get; private set; }
        /// <summary>The other clubs in our division (table order).</summary>
        public IReadOnlyList<RivalClub> Rivals => _rivals;
        /// <summary>REGION-001: every computer club, in all divisions.</summary>
        public IReadOnlyList<RivalClub> Clubs => _clubs;
        public IReadOnlyList<Standing> Table => _table;
        /// <summary>REGION-001: the clubs on the map whose teams play here (set by ClubSimulation).</summary>
        internal IReadOnlyList<MapClubDefinition> Definitions = Array.Empty<MapClubDefinition>();
        public IReadOnlyList<MatchResult> Results => _results;
        public TournamentResult LastTournament { get; private set; }
        /// <summary>REGION-001: the last Grand Masters held at Crown Bay.</summary>
        public TournamentResult LastGrandMasters { get; private set; }

        /// <summary>This season's Grand Masters day, at least a week away from the monthly tournaments.</summary>
        public int GrandMastersDay
        {
            get
            {
                int d = SeasonStartDay + Settings.grandMastersDay;
                for (int week = 0; week < 3; week++, d += 7)
                {
                    int next = NextTournamentDay(d);
                    if (next < 0 || (next - d >= 7 && d - (next - Settings.tournamentEveryDays) >= 7)) return d;
                }
                return d;
            }
        }
        /// <summary>ROOM-001 step 6: reputation-target points this season from the tournament hall (home wins, hosting).</summary>
        public float SeasonVenuePoints { get; private set; }
        /// <summary>Our last results, newest last: +1 win, −1 loss.</summary>
        public List<int> OurForm { get; } = new List<int>();
        /// <summary>Tournament finals / wins by our players this season (exposure for sponsors).</summary>
        public int SeasonTournamentPoints { get; private set; }
        public bool Started => Season > 0;
        /// <summary>REGION-001: league matches won and the highest division played in, for the club's record.</summary>
        public int TotalWins { get; private set; }
        public int BestDivision { get; private set; }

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
        readonly List<RivalClub> _clubs = new List<RivalClub>();
        readonly List<List<Standing>> _tables = new List<List<Standing>>();
        List<Standing> _table => _tables[Division];
        readonly List<MatchResult> _results = new List<MatchResult>();
        int _nextId = 1;
        readonly List<int> _lineup = new List<int>(); // our chosen player ids (empty = best 3)

        public League(LeagueSettings settings, uint seed)
        {
            Settings = settings ?? new LeagueSettings();
            Rng = new SimRandom(seed);
            foreach (var _ in Settings.divisions) _tables.Add(new List<Standing>());
        }

        // ---------------------------------------------------------------- Strength

        /// <summary>P(A wins one game) from the skill difference.</summary>
        public static float WinChance(float a, float b, float k) => 1f / (1f + Mathf.Pow(10f, -(a - b) / Mathf.Max(1f, k)));

        public float RivalBonus(RivalClub r) => Settings.coachBonusPerStar * Mathf.Min(5f, r.CoachBudget / Mathf.Max(1f, Settings.budgetPerStar));

        /// <summary>Our match bonus: the main club's best performance coach (stars).</summary>
        public float OurBonus(Club club)
        {
            float best = 0f;
            foreach (var c in club.Coaches)
                if (c.Role == CoachRole.Performance && club.TrainsSquad(c)) best = Mathf.Max(best, c.Stars);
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

        // ---------------------------------------------------------------- Live match (MATCH-005, DR-096)

        /// <summary>How the team plays the matches the manager doesn't watch.</summary>
        public MatchTactic Tactic { get; set; }
        string _liveGames = ""; // the coming match, already played with the manager
        int _liveRound, _liveSeason;
        /// <summary>Days before the match day on which it can be played live.</summary>
        public const int LiveDays = 2;

        public bool LiveDone => _liveGames.Length > 0 && _liveSeason == Season && _liveRound == RoundsPlayed;

        /// <summary>STORY-001: the club our people love to beat (0: none yet).</summary>
        public int ArchRivalId { get; internal set; }
        /// <summary>STORY-001: against the arch-rival, or one of the last two rounds.</summary>
        public bool IsBigMatch(int opponentId) => (ArchRivalId > 0 && opponentId == ArchRivalId) || RoundsPlayed >= Rounds - 2;

        /// <summary>The next match is close enough, not played yet, and we have somebody to send.</summary>
        public bool CanPlayLive(int day, Club club)
        {
            if (!Started || LiveDone || club.Players.Count == 0 || NextOpponentPairing() == null) return false;
            int left = RoundDay(RoundsPlayed) - day;
            return left > 0 && left <= LiveDays;
        }

        public LiveMatch PlayLive(Club club)
        {
            var pairing = NextOpponentPairing();
            if (pairing == null) return null;
            bool home = pairing.Value.home == Us;
            var r = Rival(home ? pairing.Value.away : pairing.Value.home);
            if (r == null) return null;
            var ours = OurLineup(club).ConvertAll(p => new LiveMatch.Fighter { Id = p.Id, Name = p.Name, Skill = club.MatchSkill(p, IsBigMatch(r.Id)), Style = MatchTactics.StyleOf(p.ProfileId), Profile = Profile(Athlete.Of(p)) });
            var theirs = LineupOf(r).ConvertAll(p => new LiveMatch.Fighter { Id = p.Id, Name = p.Name, Skill = p.Skill, Style = MatchTactics.StyleOf(p.ProfileId), Profile = Profile(Athlete.Of(p)) });
            float bonus = OurBonus(club) + (home ? club.VenueHomeBonus + club.FanBonus : 0f) - RivalBonus(r);
            // Its own luck, fixed for this round: closing the app and trying again deals the same cards.
            return new LiveMatch(this, home, r.Name, ours, theirs, bonus, Tactic, Rng.State ^ (uint)(Season * 7919 + RoundsPlayed * 104729 + 1));
        }

        /// <summary>The finished live match counts on the match day.</summary>
        public void KeepLive(LiveMatch m)
        {
            if (m == null || !m.Over) return;
            _liveGames = m.Games; _liveRound = RoundsPlayed; _liveSeason = Season;
            _running = null;
        }

        // KI-179: the live match that was begun and isn't over; saved with the club.
        LiveMatch _running;
        int _runningRound, _runningSeason;
        /// <summary>The coming match, begun live and left in the middle (null: none).</summary>
        public LiveMatch RunningMatch => _running != null && !_running.Over && _runningSeason == Season && _runningRound == RoundsPlayed ? _running : null;

        /// <summary>The coming match for the manager: goes on where it was left, or starts.</summary>
        public LiveMatch BeginLive(Club club)
        {
            if (RunningMatch != null) return _running;
            _running = PlayLive(club); _runningRound = RoundsPlayed; _runningSeason = Season;
            return _running;
        }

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
            var l = LineupOf(r);
            float sum = 0f; foreach (var p in l) sum += p.Skill;
            return sum / Mathf.Max(1, Settings.teamSize) + RivalBonus(r);
        }

        // ---------------------------------------------------------------- Season

        /// <summary>Starts a season in <paramref name="division"/> on <paramref name="day"/>: rivals for that level, fresh table.</summary>
        public void StartSeason(int day, int division, Ledger ledger)
        {
            Division = Mathf.Clamp(division, 0, Settings.divisions.Length - 1);
            BestDivision = Math.Max(BestDivision, Division);
            Season++;
            SeasonStartDay = day;
            RoundsPlayed = 0; // KI-059: was kept at 14, so no match was ever played after the first season
            SeasonTournamentPoints = 0;
            SeasonVenuePoints = 0f;
            EnsureClubs();
            Seat(null);
            for (int d = 0; d < _tables.Count; d++)
            {
                _tables[d].Clear();
                if (d == Division) _tables[d].Add(new Standing { ClubId = Us });
                foreach (var r in _clubs) if (r.Division == d) _tables[d].Add(new Standing { ClubId = r.Id });
            }
            ListRivals();
            foreach (var r in _clubs)
            {
                // The coaching budget follows the club to its new division within a season or two.
                var ds = Settings.divisions[r.Division];
                int goal = Mathf.Clamp(r.CoachBudget, ds.rivalBudgetMin, ds.rivalBudgetMax);
                if (Season > 1) r.CoachBudget = Mathf.RoundToInt((r.CoachBudget + goal) * 0.5f);
                if (r.OwnedByUs && ds.entryFee > 0 && ledger != null) ledger.Add(-ds.entryFee, $"{ds.title} league entry ({r.Name})", FinanceCategory.League, r.HallId);
            }
            _results.Clear();
            _tickets.Clear();
            if (Current.entryFee > 0 && ledger != null) ledger.Add(-Current.entryFee, $"{Current.title} league entry", FinanceCategory.League);
        }

        // ---------------------------------------------------------------- The clubs of the region (REGION-001)

        /// <summary>Makes a team for every club on the map that has none yet (a new game, or an older save).</summary>
        internal void EnsureClubs()
        {
            for (int i = 0; i < Definitions.Count; i++)
            {
                var d = Definitions[i];
                if (d.home || _clubs.Exists(c => c.MapId == d.id)) continue;
                _clubs.Add(NewClub(d));
            }
        }

        /// <summary>0 (weakest) … 1 (strongest) of the clubs of this tier.</summary>
        float Rank(MapClubDefinition d)
        {
            int n = 0, at = 0;
            foreach (var x in Definitions)
            {
                if (x.home || x.tier != d.tier) continue;
                if (x == d) at = n;
                n++;
            }
            return n > 1 ? at / (float)(n - 1) : 1f;
        }

        RivalClub NewClub(MapClubDefinition d)
        {
            int div = Mathf.Clamp(d.StartDivision, 0, Settings.divisions.Length - 1);
            var ds = Settings.divisions[div];
            float rank = d.tier == ClubTier.Crown ? 1.3f : Rank(d);
            var r = new RivalClub
            {
                Id = _nextId++, Name = d.name, MapId = d.id, Division = div,
                CoachBudget = Mathf.RoundToInt(Mathf.LerpUnclamped(ds.rivalBudgetMin, ds.rivalBudgetMax, rank)),
                Money = Mathf.RoundToInt(PerDivision(Settings.clubStartMoney, div) * (0.6f + 0.8f * rank)),
            };
            for (int i = 0; i < Math.Max(Settings.teamSize, Settings.rivalSquad); i++)
            {
                float q = 0.15f + 0.5f * rank + Rng.Range(-0.25f, 0.25f);
                int skill = Mathf.Clamp(Mathf.RoundToInt(Mathf.LerpUnclamped(ds.rivalSkillMin, ds.rivalSkillMax, q)), Math.Max(3, ds.rivalSkillMin - 5), 95);
                r.Players.Add(NewPlayer(skill, Rng.Range(YoungestFor(skill), 31)));
            }
            return r;
        }

        /// <summary>Nobody is world class at 15.</summary>
        static int YoungestFor(int skill) => Mathf.Clamp(15 + (skill - 40) / 6, 15, 22);

        RivalPlayer NewPlayer(int skill, int age)
        {
            int room = age <= 18 ? Rng.Range(12, 24) : age <= 23 ? Rng.Range(6, 15) : Rng.Range(1, 6);
            return new RivalPlayer { Id = _nextId++, Name = NameGenerator.Next(Rng), Skill = skill, Potential = Math.Min(98, skill + room), Age = age };
        }

        /// <summary>A youngster for a club of this division: starts low, can grow to the division's good players.</summary>
        internal RivalPlayer Youngster(int division)
        {
            var ds = Settings.divisions[Mathf.Clamp(division, 0, Settings.divisions.Length - 1)];
            int skill = Mathf.RoundToInt(Mathf.Lerp(ds.rivalSkillMin, ds.rivalSkillMax, Rng.Range(0f, 0.45f)));
            return NewPlayer(skill, Rng.Range(Math.Min(19, YoungestFor(skill)), 20));
        }

        /// <summary>REGION-001: a grown player without a club, of our level or the one below.</summary>
        internal RivalPlayer NewFreeAgent()
        {
            var ds = Settings.divisions[Mathf.Clamp(Division + Rng.Range(-1, 1), 0, Settings.divisions.Length - 1)];
            return NewPlayer(Mathf.RoundToInt(Mathf.Lerp(ds.rivalSkillMin, ds.rivalSkillMax, Rng.Range(0f, 0.8f))), Rng.Range(18, 31));
        }

        internal int NewId() => _nextId++;
        internal void SeenId(int id) => _nextId = Math.Max(_nextId, id + 1);
        internal static RivalPlayer Load(RivalPlayerSaveData p) => new RivalPlayer
        {
            Id = p.id, ProfileId = p.profileId, Face = PlayerFaces.Checked(p.face), Trained = Attributes.Checked(p.trained), Singles = MatchProfile.Checked(p.singles), Name = p.name, Skill = Mathf.Clamp(p.skill, 0f, 100f), Potential = Mathf.Clamp(p.potential, 0, 100), BirthDay = p.birthDay, LastSessionDay = p.lastSessionDay,
            Age = p.age > 0 ? p.age : 17 + (int)((uint)p.id * 7u % 13u), // older saves: an age from the id
        };
        internal static RivalPlayerSaveData Save(RivalPlayer p) => new RivalPlayerSaveData { id = p.Id, profileId = p.ProfileId, face = p.Face, trained = p.Trained, singles = p.Singles, name = p.Name, skill = p.Skill, potential = p.Potential, age = p.Age, birthDay = p.BirthDay, lastSessionDay = p.LastSessionDay };

        /// <summary>
        /// Fills every division to its size (ours has one place less for the others). Clubs in <paramref name="keep"/>
        /// stay where they are; the rest are seated weakest first, so a full division passes its best club up.
        /// Does nothing when the divisions are already right.
        /// </summary>
        void Seat(HashSet<int> keep)
        {
            int n = _tables.Count;
            var free = new int[n];
            for (int d = 0; d < n; d++) free[d] = Settings.clubsPerDivision - (d == Division ? 1 : 0);
            var count = new int[n];
            foreach (var c in _clubs) count[c.Division = Mathf.Clamp(c.Division, 0, n - 1)]++;
            bool ok = true;
            for (int d = 0; d < n; d++) if (count[d] != free[d]) ok = false;
            if (ok) return;
            var rest = new List<RivalClub>();
            foreach (var c in _clubs) if (keep != null && keep.Contains(c.Id)) free[c.Division]--; else rest.Add(c);
            rest.Sort((a, b) =>
            {
                if (a.Division != b.Division) return a.Division.CompareTo(b.Division);
                int k = RivalStrength(a).CompareTo(RivalStrength(b));
                return k != 0 ? k : a.Id.CompareTo(b.Id);
            });
            int at = 0;
            foreach (var c in rest)
            {
                while (at < n - 1 && free[at] <= 0) at++;
                c.Division = at; free[at]--;
            }
        }

        void ListRivals()
        {
            _rivals.Clear();
            foreach (var s in _table) { var r = s.ClubId == Us ? null : Rival(s.ClubId); if (r != null) _rivals.Add(r); }
        }

        /// <summary>An older save's league (only our division): its rivals become clubs of the map, the other divisions
        /// are filled, and their matches of this season so far are played.</summary>
        void JoinRegion(Func<string, bool> held)
        {
            var known = new HashSet<int>();
            TotalWins = Math.Max(TotalWins, Row(Us)?.Won ?? 0); // not counted before v11: at least this season's
            var taken = new HashSet<string>();
            foreach (var c in _clubs) if (c.MapId != null) taken.Add(c.MapId);
            foreach (var c in _clubs)
            {
                if (c.MapId != null) continue;
                // A club of the same level on the map that isn't at a site the player already has; else the nearest level.
                MapClubDefinition best = null; int bestScore = int.MaxValue;
                foreach (var d in Definitions)
                {
                    if (d.home || taken.Contains(d.id)) continue;
                    int score = Math.Abs(d.StartDivision - c.Division) * 10 + (d.tier == ClubTier.Crown ? 5 : 0) + (held != null && held(d.id) ? 100 : 0);
                    if (score < bestScore) { bestScore = score; best = d; }
                }
                if (best == null) continue;
                c.MapId = best.id;
                taken.Add(best.id);
                known.Add(c.Id);
                c.Money = Mathf.RoundToInt(PerDivision(Settings.clubStartMoney, c.Division));
                // The four players it had stay its best; two reserves join.
                float weakest = 99f;
                foreach (var p in c.Players) weakest = Mathf.Min(weakest, p.Skill);
                while (c.Players.Count > 0 && c.Players.Count < Settings.rivalSquad)
                    c.Players.Add(NewPlayer(Math.Max(3, Mathf.RoundToInt(weakest) - Rng.Range(1, 6)), Rng.Range(16, 24)));
            }
            _clubs.RemoveAll(c => c.MapId == null);
            EnsureClubs();
            Seat(known);
            for (int d = 0; d < _tables.Count; d++)
            {
                if (d == Division && _tables[d].Count > 0) continue;
                _tables[d].Clear();
                foreach (var r in _clubs) if (r.Division == d) _tables[d].Add(new Standing { ClubId = r.Id });
                for (int round = 0; round < RoundsPlayed; round++) PlayOthers(d, round, SeasonStartDay, null);
            }
        }

        static int PerDivision(int[] values, int division) => values == null || values.Length == 0 ? 0 : values[Mathf.Clamp(division, 0, values.Length - 1)];

        public int Rounds => 2 * (Settings.clubsPerDivision - 1);
        public int RoundDay(int round) => SeasonStartDay + (round + 1) * Math.Max(1, Settings.matchEveryDays);
        public int SeasonEndDay => RoundDay(Rounds - 1) + Math.Max(0, Settings.breakDays);
        public int RoundsPlayed { get; private set; }

        /// <summary>Circle-method pairing for a double round robin; teams in table order (ours first in our division).</summary>
        static List<(int home, int away)> Pairings(List<Standing> _table, int round)
        {
            if (_table.Count < 2) return new List<(int, int)>();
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
            foreach (var p in Pairings(_table, RoundsPlayed)) if (p.home == Us || p.away == Us) return p;
            return null;
        }

        /// <summary>Any club's match in the coming round, in its own division (null: season finished).</summary>
        public (int home, int away)? NextPairing(int id)
        {
            if (!Started || RoundsPlayed >= Rounds) return null;
            foreach (var t in _tables)
            {
                if (!t.Exists(x => x.ClubId == id)) continue;
                foreach (var p in Pairings(t, RoundsPlayed)) if (p.home == id || p.away == id) return p;
            }
            return null;
        }

        /// <summary>A computer club by its league id, in any division.</summary>
        public RivalClub Rival(int id) => _clubs.Find(r => r.Id == id);
        public RivalClub TeamOf(string mapId) => _clubs.Find(r => r.MapId == mapId);
        /// <summary>A club's table row, in any division.</summary>
        public Standing Row(int id)
        {
            foreach (var t in _tables) foreach (var s in t) if (s.ClubId == id) return s;
            return null;
        }
        public bool InOurDivision(int id) => id == Us || (Rival(id)?.Division ?? -1) == Division;
        public int DivisionOf(int id) => id == Us ? Division : Rival(id)?.Division ?? Division;

        /// <summary>Our table sorted: points, then game difference, then games won.</summary>
        public List<Standing> Sorted() => Sorted(Division);

        public List<Standing> Sorted(int division)
        {
            var l = new List<Standing>(_tables[Mathf.Clamp(division, 0, _tables.Count - 1)]);
            l.Sort((a, b) => a.Points != b.Points ? b.Points.CompareTo(a.Points) : a.Difference != b.Difference ? b.Difference.CompareTo(a.Difference) : b.GamesFor.CompareTo(a.GamesFor));
            return l;
        }

        /// <summary>1-based position in the club's own division.</summary>
        public int Position(int id) { var s = Sorted(DivisionOf(id)); for (int i = 0; i < s.Count; i++) if (s[i].ClubId == id) return i + 1; return s.Count; }

        // ---------------------------------------------------------------- Daily

        /// <summary>Weekly rival training, match days, tournaments, season end.</summary>
        public void AdvanceDay(int day, Club club, Ledger ledger, float hallQuality)
        {
            if (!Started) { StartSeason(day, EntryDivision(club), ledger); return; }
            if (day % 7 == 0) TrainRivals(day);
            if (RoundsPlayed < Rounds && day >= RoundDay(RoundsPlayed)) PlayRound(day, club, ledger, hallQuality);
            if (Settings.tournamentEveryDays > 0 && day >= Settings.tournamentOffsetDays && (day - Settings.tournamentOffsetDays) % Settings.tournamentEveryDays == 0)
                PlayTournament(day, club, ledger);
            if (club.HostsGrandMasters && day == GrandMastersDay) PlayGrandMasters(day, club, ledger);
            if (RoundsPlayed >= Rounds && day >= SeasonEndDay) EndSeason(day, club, ledger);
        }

        /// <summary>Computer clubs' week: players improve with the coach budget, age, decline and stop; the club earns its money.</summary>
        void TrainRivals(int day)
        {
            foreach (var r in _clubs)
            {
                float factor = TeamFactor(r);
                for (int i = 0; i < r.Players.Count; i++)
                {
                    var p = r.Players[i];
                    if (((day - p.BirthDayOrDefault) % 365 + 365) % 365 < 7) p.Age++;
                    if (p.Age >= Settings.rivalRetireAge) { r.Players[i] = Youngster(r.Division); continue; }
                    if (p.Age > 30) { p.Skill = Mathf.Max(1f, p.Skill - 1.5f * (p.Age - 30) * 7f / 365f); continue; }
                    float gap = Mathf.Clamp01((p.Potential - p.Skill) / 25f);
                    p.Skill = Mathf.Min(p.Potential, p.Skill + 0.3f * 7f * (r.OwnedByUs && TeamCoaching != null ? factor + TeamCoaching(r, p) : factor) * gap);
                }
                while (r.Players.Count < Settings.teamSize + 1) r.Players.Add(Youngster(r.Division));
                if (r.OwnedByUs) continue;
                int income = PerDivision(Settings.clubWeeklyIncome, r.Division);
                r.Money = Math.Max(r.Money, Math.Min(r.Money + income, income * Math.Max(1, Settings.clubMoneyWeeks)));
            }
        }

        /// <summary>One round of a division we don't play in. Clubs the player owns bring their win bonus.</summary>
        void PlayOthers(int division, int round, int day, Ledger ledger)
        {
            foreach (var (home, away) in Pairings(_tables[division], round))
            {
                var res = Watched(Coached(Play(home, away, null, day)));
                Book(res);
                NoteSingles(res, null);
                AfterRivals(res, division, ledger);
            }
        }

        void AfterRivals(MatchResult res, int division, Ledger ledger)
        {
            foreach (int id in new[] { res.HomeId, res.AwayId })
            {
                var r = id == Us ? null : Rival(id);
                if (r == null) continue;
                bool won = res.Won(id);
                AddForm(r.Form, won ? 1 : -1);
                if (won) Pay(r, Settings.divisions[division].winBonus, "League win bonus", ledger);
            }
        }

        /// <summary>Prize money of a computer club: into its own purse, or ours when the player owns it.</summary>
        void Pay(RivalClub r, int amount, string what, Ledger ledger)
        {
            if (amount <= 0) return;
            if (!r.OwnedByUs) r.Money += amount;
            else ledger?.Add(amount, $"{what} ({r.Name})", FinanceCategory.Prizes, r.HallId);
        }

        void PlayRound(int day, Club club, Ledger ledger, float hallQuality)
        {
            foreach (var (home, away) in Pairings(_table, RoundsPlayed))
            {
                var res = Play(home, away, club, day);
                if (!res.Involves(Us)) res = Coached(res); // MATCH-009
                res.Round = RoundsPlayed;
                _results.Add(res);
                Book(res);
                NoteSingles(res, club);
                if (res.Involves(Us))
                {
                    bool won = res.Won(Us);
                    AddForm(OurForm, won ? 1 : -1);
                    if (won) TotalWins++;
                    int money = 0;
                    if (won && Current.winBonus > 0) { ledger.Add(Current.winBonus, "League win bonus", FinanceCategory.Prizes); money += Current.winBonus; }
                    if (res.HomeId == Us && club.HasVenue)
                    {
                        // ROOM-001 step 6: played in the tournament hall in front of paying spectators.
                        res.Spectators = Spectators(club, 1f);
                        res.Tickets = res.Spectators * At(Settings.ticketPrice);
                        if (res.Tickets > 0) { ledger.Add(res.Tickets, "Match tickets", FinanceCategory.Tickets); money += res.Tickets; }
                        int fans = club.FanShopMatchSales(res.Spectators); // SHOP-001
                        if (fans > 0) { ledger.Add(fans, "Fan shop on match day", FinanceCategory.Shop); money += fans; }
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
                AfterRivals(res, Division, ledger);
            }
            for (int d = 0; d < _tables.Count; d++) if (d != Division) PlayOthers(d, RoundsPlayed, day, ledger);
            EndTickets(); // MATCH-007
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
            bool big = home == Us ? IsBigMatch(away) : away == Us && IsBigMatch(home);
            var hs = Skills(home, club, big, out float hb);
            var aw = Skills(away, club, big, out float ab);
            if (home == Us) hb += club.VenueHomeBonus + club.FanBonus; // ROOM-001 step 6: home advantage in the tournament hall
            var hp = Profiles(home, club); var ap = Profiles(away, club); // TRAIN-001
            int hg = 0, ag = 0, need = (Settings.teamSize * Settings.teamSize) / 2 + 1;
            if ((home == Us || away == Us) && !LiveDone && RunningMatch != null) // KI-179: the team finished it alone
            {
                _running.Finish();
                KeepLive(_running);
            }
            if ((home == Us || away == Us) && LiveDone)
            {
                foreach (char c in _liveGames) if (c == 'H') hg++; else ag++;
                string played = _liveGames; _liveGames = "";
                return new MatchResult { Day = day, HomeId = home, AwayId = away, HomeGames = hg, AwayGames = ag, Games = played, Live = true };
            }
            int ours = CoachedTeam(home, away); // MATCH-009: the main squad's or a bought team's tactic
            var tactic = ours < 0 ? MatchTactic.Balanced : TacticOf(ours);
            var styles = tactic == MatchTactic.Balanced ? null : LineupOf(Rival(home == ours ? away : home));
            float Plan(int i) => styles == null || i >= styles.Count ? 0f : MatchTactics.Bonus(tactic, MatchTactics.StyleOf(styles[i].ProfileId));
            var games = new System.Text.StringBuilder(9);
            for (int i = 0; i < Settings.teamSize && hg < need && ag < need; i++)
                for (int j = 0; j < Settings.teamSize && hg < need && ag < need; j++)
                {
                    float a = (i < hs.Count ? hs[i] + hb : -999f) + Noise();
                    float b = (j < aw.Count ? aw[j] + ab : -999f) + Noise();
                    if (home == ours) a += Plan(j); else if (away == ours) b += Plan(i);
                    if (hp != null && i < hp.Count && j < ap.Count) // TRAIN-001: serve against return, nerves, legs, and how the tactic suits
                    {
                        if (away == ours) b += MatchProfile.Game(ap[j], hp[i], tactic, hg + ag); else a += MatchProfile.Game(hp[i], ap[j], home == ours ? tactic : MatchTactic.Balanced, hg + ag);
                    }
                    if (Rng.NextFloat() < WinChance(a, b, Settings.gameK)) { hg++; games.Append('H'); } else { ag++; games.Append('A'); }
                }
            return new MatchResult { Day = day, HomeId = home, AwayId = away, HomeGames = hg, AwayGames = ag, Games = games.ToString() };
        }

        /// <summary>TRAIN-001: do attributes count in matches? (The club's switch.)</summary>
        internal Func<bool> AttributesOn;
        bool WithAttributes => AttributesOn != null && AttributesOn();
        float[] Profile(Athlete a) => WithAttributes ? MatchProfile.Of(a) : null;

        /// <summary>The line-up's strengths and weaknesses (null: they don't count).</summary>
        List<float[]> Profiles(int id, Club club)
        {
            if (!WithAttributes) return null;
            return id == Us ? OurLineup(club).ConvertAll(p => MatchProfile.Of(Athlete.Of(p))) : LineupOf(Rival(id)).ConvertAll(p => MatchProfile.Of(Athlete.Of(p)));
        }

        /// <summary>Everybody who played remembers their singles: they count in the market value.</summary>
        void NoteSingles(MatchResult res, Club club)
        {
            if (!WithAttributes || string.IsNullOrEmpty(res.Games)) return;
            int size = Settings.teamSize;
            void Note(int id, int i, bool won)
            {
                if (id == Us) { var l = OurLineup(club); if (i < l.Count) l[i].Singles = MatchProfile.Add(l[i].Singles, won); }
                else { var l = LineupOf(Rival(id)); if (i < l.Count) l[i].Singles = MatchProfile.Add(l[i].Singles, won); }
            }
            for (int k = 0; k < res.Games.Length && k < size * size; k++)
            {
                var (h, a) = res.Live || TicketFor(res.HomeId, res.AwayId) != null ? MatchDayModel.Pairing(k, size) : (k / size, k % size);
                bool home = res.Games[k] == 'H';
                Note(res.HomeId, h, home); Note(res.AwayId, a, !home);
            }
        }

        float Noise() => Settings.formNoise <= 0f ? 0f : Rng.Range(-Settings.formNoise, Settings.formNoise);

        List<float> Skills(int id, Club club, bool big, out float bonus)
        {
            var l = new List<float>();
            if (id == Us) { foreach (var p in OurLineup(club)) l.Add(club.MatchSkill(p, big)); bonus = OurBonus(club); } // PLAYER-002: morale
            else { var r = Rival(id); foreach (var p in LineupOf(r)) l.Add(p.Skill); bonus = RivalBonus(r); }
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
            var entries = new List<(string name, int clubId, float skill, float[] at)>();
            var ours = OurLineup(club);
            float ourBonus = OurBonus(club);
            for (int i = 0; i < Math.Min(Settings.tournamentEntriesPerClub, ours.Count); i++) entries.Add((ours[i].Name, Us, club.MatchSkill(ours[i]) + ourBonus, Profile(Athlete.Of(ours[i]))));
            foreach (var r in _rivals)
            {
                var best = Best(r, Settings.tournamentEntriesPerClub);
                foreach (var p in best) entries.Add((p.Name, r.Id, p.Skill + RivalBonus(r), Profile(Athlete.Of(p))));
            }
            if (entries.Count < 2) return;
            // Shuffle, trim to a power of two.
            for (int i = entries.Count - 1; i > 0; i--) { int j = Rng.Range(0, i + 1); var t = entries[i]; entries[i] = entries[j]; entries[j] = t; }
            int size = 1; while (size * 2 <= entries.Count) size *= 2;
            entries.RemoveRange(size, entries.Count - size);
            var rounds = Knockout(entries, out var winner, out var runnerUp, out int ourBest);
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

        /// <summary>Plays the entries (a power of two) down to the winner.</summary>
        List<List<TournamentMatch>> Knockout(List<(string name, int clubId, float skill, float[] at)> entries, out (string name, int clubId, float skill, float[] at) winner,
                                             out (string name, int clubId, float skill, float[] at) runnerUp, out int ourBest)
        {
            ourBest = -1; int round = 0;
            runnerUp = default;
            var rounds = new List<List<TournamentMatch>>();
            while (entries.Count > 1)
            {
                var next = new List<(string, int, float, float[])>();
                var games = new List<TournamentMatch>();
                rounds.Add(games);
                for (int i = 0; i + 1 < entries.Count; i += 2)
                {
                    var a = entries[i]; var b = entries[i + 1];
                    bool aWins = Rng.NextFloat() < WinChance(a.skill + MatchProfile.Game(a.at, b.at, MatchTactic.Balanced, 0) + Noise(), b.skill + Noise(), Settings.gameK);
                    if (a.clubId == Us || b.clubId == Us) ourBest = Math.Max(ourBest, round);
                    if (entries.Count == 2) runnerUp = aWins ? b : a;
                    next.Add(aWins ? a : b);
                    games.Add(new TournamentMatch { NameA = a.name, NameB = b.name, ClubA = a.clubId, ClubB = b.clubId, AWon = aWins });
                }
                entries = next; round++;
            }
            winner = entries[0];
            if (winner.clubId == Us) ourBest = round; // won it
            return rounds;
        }

        /// <summary>REGION-001: the world's best 16 (our 2 best always play), three days of tickets, big prizes. Only at Crown Bay.</summary>
        void PlayGrandMasters(int day, Club club, Ledger ledger)
        {
            var k = Settings;
            int perClub = Math.Max(1, k.grandMastersPerClub);
            var entries = new List<(string name, int clubId, float skill, float[] at)>();
            var ours = OurLineup(club);
            for (int i = 0; i < Math.Min(perClub, ours.Count); i++) entries.Add((ours[i].Name, Us, club.MatchSkill(ours[i]) + OurBonus(club), Profile(Athlete.Of(ours[i]))));
            var field = new List<(string name, int clubId, float skill, float[] at)>();
            foreach (var r in _clubs) foreach (var p in Best(r, perClub)) field.Add((p.Name, r.Id, p.Skill + RivalBonus(r), Profile(Athlete.Of(p))));
            field.Sort((x, y) => y.skill.CompareTo(x.skill));
            for (int i = 0; i < field.Count && entries.Count < k.grandMastersPlayers; i++) entries.Add(field[i]);
            int size = 1; while (size * 2 <= entries.Count) size *= 2;
            if (size < 2) return;
            entries.RemoveRange(size, entries.Count - size);
            for (int i = entries.Count - 1; i > 0; i--) { int j = Rng.Range(0, i + 1); (entries[i], entries[j]) = (entries[j], entries[i]); }
            var rounds = Knockout(entries, out var winner, out var runnerUp, out int ourBest);

            int prize = (winner.clubId == Us ? k.grandMastersPrize : 0) + (runnerUp.clubId == Us ? k.grandMastersPrize / 2 : 0);
            if (prize > 0) ledger.Add(prize, "Grand Masters prize money", FinanceCategory.Prizes);
            foreach (var (who, share) in new[] { (winner, 1f), (runnerUp, 0.5f) })
                if (who.clubId != Us && Rival(who.clubId) is RivalClub r) Pay(r, Mathf.RoundToInt(k.grandMastersPrize * share), "Grand Masters prize", ledger);
            int spectators = Spectators(club, k.grandMastersCrowd) * Math.Max(1, k.grandMastersDays), tickets = spectators * Math.Max(0, k.grandMastersTicket);
            if (k.grandMastersFee > 0) ledger.Add(k.grandMastersFee, "Grand Masters broadcast fee", FinanceCategory.Tickets, TeamOf("crown")?.HallId);
            if (tickets > 0) ledger.Add(tickets, "Grand Masters tickets", FinanceCategory.Tickets, TeamOf("crown")?.HallId);
            SeasonVenuePoints += Math.Max(0f, k.grandMastersReputation);
            SeasonTournamentPoints += winner.clubId == Us ? 4 : runnerUp.clubId == Us ? 2 : 0;
            LastGrandMasters = new TournamentResult
            {
                Day = day, Grand = true, Hosted = true, Days = Math.Max(1, k.grandMastersDays), WinnerName = winner.name, WinnerClubId = winner.clubId,
                RunnerUpName = runnerUp.name, RunnerUpClubId = runnerUp.clubId, OurBestRound = ourBest,
                Spectators = spectators, HostingIncome = Math.Max(0, k.grandMastersFee) + tickets, Rounds = rounds,
            };
            TournamentPlayed?.Invoke(LastGrandMasters, prize);
        }

        // ---------------------------------------------------------------- Season end

        void EndSeason(int day, Club club, Ledger ledger)
        {
            int pos = Position(Us);
            if (pos <= Current.prizes.Length && Current.prizes[pos - 1] > 0)
                ledger.Add(Current.prizes[pos - 1], $"{Current.title} league prize ({Ordinal(pos)})", FinanceCategory.Prizes);
            for (int d = 0; d < _tables.Count; d++)
            {
                var ds = Settings.divisions[d];
                var sorted = Sorted(d);
                for (int i = 0; i < Math.Min(ds.prizes.Length, sorted.Count); i++)
                {
                    var r = sorted[i].ClubId == Us ? null : Rival(sorted[i].ClubId);
                    if (r != null) Pay(r, ds.prizes[i], $"{ds.title} league prize ({Ordinal(i + 1)})", ledger);
                }
            }
            // REGION-001: everywhere the best two go up and the last two go down. We need the next division's reputation;
            // without it the next club of the table goes up instead.
            int change = 0;
            var moves = new List<(RivalClub club, int to)>();
            for (int d = 0; d + 1 < _tables.Count; d++)
            {
                int up = 0;
                foreach (var row in Sorted(d))
                {
                    if (up == 2) break;
                    if (row.ClubId == Us)
                    {
                        if (club.Reputation < Settings.divisions[d + 1].minReputation) continue;
                        change = 1;
                    }
                    else moves.Add((Rival(row.ClubId), d + 1));
                    up++;
                }
                var above = Sorted(d + 1);
                for (int i = Math.Max(0, above.Count - 2); i < above.Count; i++)
                    if (above[i].ClubId == Us) change = -1; else moves.Add((Rival(above[i].ClubId), d));
            }
            foreach (var (r, to) in moves) if (r != null) r.Division = to;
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
                nextId = _nextId, totalWins = TotalWins, bestDivision = BestDivision, tournamentPoints = SeasonTournamentPoints, venuePoints = SeasonVenuePoints, ourForm = new List<int>(OurForm), lineup = new List<int>(_lineup),
            };
            foreach (var r in _clubs)
            {
                var rd = new RivalSaveData { id = r.Id, name = r.Name, division = r.Division, budget = r.CoachBudget, form = new List<int>(r.Form), mapId = r.MapId, money = r.Money };
                foreach (var p in r.Players) rd.players.Add(Save(p));
                d.rivals.Add(rd);
            }
            foreach (var t in _tables) foreach (var s in t) d.table.Add(new StandingSaveData { clubId = s.ClubId, played = s.Played, won = s.Won, lost = s.Lost, gamesFor = s.GamesFor, gamesAgainst = s.GamesAgainst });
            foreach (var r in _results) d.results.Add(new MatchSaveData { round = r.Round, day = r.Day, home = r.HomeId, away = r.AwayId, homeGames = r.HomeGames, awayGames = r.AwayGames });
            d.tactic = (int)Tactic;
            if (LiveDone) { d.liveGames = _liveGames; d.liveRound = _liveRound; d.liveSeason = _liveSeason; }
            if (RunningMatch != null) { d.liveMatch = _running.Save(); d.liveMatch.season = _runningSeason; d.liveMatch.round = _runningRound; }
            d.lastTournament = Save(LastTournament);
            d.lastGrandMasters = Save(LastGrandMasters);
            SaveTeams(d); // MATCH-009
            SaveWatch(d);
            return d;
        }

        static TournamentSaveData Save(TournamentResult t) => t == null ? null : new TournamentSaveData
            { day = t.Day, winner = t.WinnerName, winnerClub = t.WinnerClubId, runnerUp = t.RunnerUpName, runnerUpClub = t.RunnerUpClubId, ourBest = t.OurBestRound };

        static TournamentResult Load(TournamentSaveData t, bool grand) => t == null || string.IsNullOrEmpty(t.winner) ? null : new TournamentResult
            { Day = t.day, WinnerName = t.winner, WinnerClubId = t.winnerClub, RunnerUpName = t.runnerUp, RunnerUpClubId = t.runnerUpClub, OurBestRound = t.ourBest, Grand = grand };

        /// <summary>Every division full, each club once and in its own division: otherwise no round can be drawn.</summary>
        bool TablesValid()
        {
            var seen = new HashSet<int>();
            for (int d = 0; d < _tables.Count; d++)
            {
                if (_tables[d].Count != Settings.clubsPerDivision) return false;
                foreach (var s in _tables[d])
                    if (!seen.Add(s.ClubId) || (s.ClubId == Us ? d != Division : Rival(s.ClubId)?.Division != d)) return false;
            }
            return true;
        }

        /// <summary>A finished match: only H and A, and exactly one side with the games to win.</summary>
        bool ValidGames(string g)
        {
            if (string.IsNullOrEmpty(g)) return false;
            int need = Settings.teamSize * Settings.teamSize / 2 + 1, h = 0, a = 0;
            foreach (char c in g) { if (h >= need || a >= need) return false; if (c == 'H') h++; else if (c == 'A') a++; else return false; }
            return h == need || a == need;
        }

        /// <summary>KI-163: a damaged save: this season's tables start again; clubs, players and titles stay.</summary>
        void RebuildTables()
        {
            var ids = new HashSet<int>();
            _clubs.RemoveAll(c => c.MapId == null || !ids.Add(c.Id));
            EnsureClubs();
            Seat(null);
            RoundsPlayed = 0;
            for (int d = 0; d < _tables.Count; d++)
            {
                _tables[d].Clear();
                if (d == Division) _tables[d].Add(new Standing { ClubId = Us });
                foreach (var r in _clubs) if (r.Division == d) _tables[d].Add(new Standing { ClubId = r.Id });
            }
        }

        /// <param name="held">REGION-001: is the player's own hall at this map club's site? (older saves: no rival moves in there)</param>
        internal void Restore(LeagueSaveData d, Func<string, bool> held = null)
        {
            _rivals.Clear(); _clubs.Clear(); foreach (var t in _tables) t.Clear(); _results.Clear(); OurForm.Clear(); _lineup.Clear();
            Season = 0; LastTournament = null; LastGrandMasters = null; SeasonVenuePoints = 0f;
            TotalWins = Math.Max(0, d?.totalWins ?? 0); BestDivision = Math.Max(d?.bestDivision ?? 0, d?.division ?? 0);
            Tactic = MatchTactic.Balanced; _liveGames = ""; _running = null; _books.Clear();
            _tickets.Clear(); Guesses = GuessesRight = 0; ForgetPass();
            if (d == null) return; // not started: starts on the next day
            if (Enum.IsDefined(typeof(MatchTactic), d.tactic)) Tactic = (MatchTactic)d.tactic;
            if (ValidGames(d.liveGames)) { _liveGames = d.liveGames; _liveRound = d.liveRound; _liveSeason = d.liveSeason; }
            if (d.liveMatch != null && d.liveMatch.season > 0) { _running = LiveMatch.From(this, d.liveMatch); _runningRound = d.liveMatch.round; _runningSeason = d.liveMatch.season; }
            if (d.rngState != 0) Rng.Restore(d.rngState);
            Division = Mathf.Clamp(d.division, 0, Settings.divisions.Length - 1);
            Season = d.season; SeasonStartDay = d.seasonStartDay; RoundsPlayed = Mathf.Clamp(d.roundsPlayed, 0, Rounds); _nextId = Math.Max(1, d.nextId);
            SeasonTournamentPoints = d.tournamentPoints;
            SeasonVenuePoints = Math.Max(0f, d.venuePoints);
            if (d.ourForm != null) OurForm.AddRange(d.ourForm);
            if (d.lineup != null) _lineup.AddRange(d.lineup);
            if (d.rivals != null)
                foreach (var rd in d.rivals)
                {
                    var r = new RivalClub { Id = rd.id, Name = rd.name, Division = Mathf.Clamp(rd.division, 0, _tables.Count - 1), CoachBudget = rd.budget,
                                            MapId = string.IsNullOrEmpty(rd.mapId) ? null : rd.mapId, Money = Math.Max(0, rd.money) };
                    if (rd.players != null) foreach (var p in rd.players) r.Players.Add(Load(p));
                    if (rd.form != null) r.Form.AddRange(rd.form);
                    _clubs.Add(r);
                    _nextId = Math.Max(_nextId, r.Id + 1);
                    foreach (var p in r.Players) _nextId = Math.Max(_nextId, p.Id + 1);
                }
            if (Season <= 0) { Season = 0; return; }
            if (d.table != null) foreach (var s in d.table) _tables[DivisionOf(s.clubId)].Add(new Standing { ClubId = s.clubId, Played = s.played, Won = s.won, Lost = s.lost, GamesFor = s.gamesFor, GamesAgainst = s.gamesAgainst });
            // KI-059 repair: saves from the bug have a new season's empty table with every round marked as played.
            if (RoundsPlayed > 0 && _table.Count > 0 && _table.TrueForAll(s => s.Played == 0)) RoundsPlayed = 0;
            if (_clubs.Exists(c => c.MapId == null) || _clubs.Count < Definitions.Count - 1) JoinRegion(held); // an older save
            if (!TablesValid()) RebuildTables(); // KI-163
            ListRivals();
            if (d.results != null) foreach (var m in d.results) _results.Add(new MatchResult { Round = m.round, Day = m.day, HomeId = m.home, AwayId = m.away, HomeGames = m.homeGames, AwayGames = m.awayGames });
            LastTournament = Load(d.lastTournament, false);
            LastGrandMasters = Load(d.lastGrandMasters, true);
            RestoreTeams(d); // MATCH-009
            RestoreWatch(d);
        }
    }
}
