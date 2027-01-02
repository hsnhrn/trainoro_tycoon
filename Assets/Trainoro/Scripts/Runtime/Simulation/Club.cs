using System;
using System.Collections.Generic;
using UnityEngine;

namespace Trainoro.Simulation
{
    public sealed class Coach
    {
        public int Id { get; internal set; }
        public string Name { get; internal set; }
        public CoachRole Role { get; internal set; }
        /// <summary>1–5.</summary>
        public int Stars { get; internal set; }
        public int Wage { get; internal set; }
        public int HiredDay { get; internal set; }
        /// <summary>Day the wage is renegotiated to the market rate.</summary>
        public int ContractEndDay { get; internal set; }
        /// <summary>STAFF-006: the hall this coach works in, like the hall staff (null = goes with the squad: the main hall).</summary>
        public string HallId { get; internal set; }
        /// <summary>CHAR-012: the place of their look in <see cref="CoachFaces.All"/> + 1 (0: none yet).</summary>
        public int Face { get; internal set; }
    }

    public sealed class ClubPlayer
    {
        public int Id { get; internal set; }
        public string Name { get; internal set; }
        public int Age { get; internal set; }
        /// <summary>0–100.</summary>
        public float Skill { get; internal set; }
        /// <summary>Highest skill this player can reach.</summary>
        public int Potential { get; internal set; }
        /// <summary>Fixed until <see cref="ContractEndDay"/>, then renegotiated from current skill.</summary>
        public int Wage { get; internal set; }
        public int SignedDay { get; internal set; }
        /// <summary>Day the wage is renegotiated to the market rate.</summary>
        public int ContractEndDay { get; internal set; }
        /// <summary>Performance coach currently training this player (0 = trains alone).</summary>
        public int CoachId { get; internal set; }
        /// <summary>Skill gained on the last day.</summary>
        public float LastGain { get; internal set; }
        /// <summary>TECH-003: technique faults (saved). They slow training until a coach or the manager fixes them.</summary>
        public PlayerFaults Faults { get; internal set; } = new PlayerFaults();
        /// <summary>TECH-002: drills done lately, newest last (saved), so the next sessions vary.</summary>
        public List<string> RecentDrills { get; } = new List<string>();

        // PLAYER-002 (DR-073)
        /// <summary>0–100. Low morale slows training and play, very low morale makes the player leave.</summary>
        public float Morale { get; internal set; } = 60f;
        /// <summary>Day of the year (0 … daysPerYear − 1) the player gets a year older.</summary>
        public int BirthDay { get; internal set; }
        /// <summary>Day the unhappy player leaves (−1: not leaving).</summary>
        public int QuitDay { get; internal set; } = -1;
        /// <summary>Day the player retires (−1: not retiring).</summary>
        public int RetireDay { get; internal set; } = -1;
        public int LastTalkDay { get; internal set; } = -9999;
        /// <summary>PLAY-002: the last day the manager trained with this player.</summary>
        public int LastSessionDay { get; internal set; } = -9999;
        /// <summary>MATCH-007: the last day they learned from watching a match.</summary>
        public int LastWatchDay { get; internal set; } = -9999;
        /// <summary>League matches benched in a row; the last league match day played (−1 none).</summary>
        public int BenchRun { get; internal set; }
        public int LastPlayedDay { get; internal set; } = -1;

        // REGION-001: training programs and transfers
        /// <summary>The player's own program (null: the squad's).</summary>
        public TrainingProgram? OwnProgram { get; internal set; }
        /// <summary>0–100: tired players play and learn worse.</summary>
        public float Freshness { get; internal set; } = TrainingPrograms.StartFreshness;
        /// <summary>Points of potential won in talent camps.</summary>
        public int CampGain { get; internal set; }
        /// <summary>On the transfer list at this price (0: not for sale).</summary>
        public int AskPrice { get; internal set; }
        /// <summary>Came from one of our own clubs: can't be sold before this day.</summary>
        public int LockedUntilDay { get; internal set; }
        /// <summary>REGION-001: found by Crown Bay's star academy.</summary>
        public bool FromAcademy { get; internal set; }
        /// <summary>YOUTH-001: grew up in our youth group.</summary>
        public bool HomeGrown { get; internal set; }

        /// <summary>TRAIN-001: whose natural strengths they have (their own id, or the one they came with), and what was trained (null: nothing).</summary>
        public int ProfileId { get => _profileId != 0 ? _profileId : Id; internal set => _profileId = value; }
        int _profileId;
        /// <summary>CHAR-011: how they look, a place in <see cref="PlayerFaces.All"/> + 1 (0: not chosen yet).</summary>
        public int Face { get; internal set; }
        /// <summary>The last singles in the league, the newest last: '1' won, '0' lost.</summary>
        public string Singles { get; internal set; } = "";
        public float[] Trained { get; internal set; }
        /// <summary>TRAIN-001: the lesson they are having (null: none), and their training history.</summary>
        public TrainingLesson Lesson { get; internal set; }
        public TrainingLog Log { get; internal set; } = new TrainingLog();
    }

    /// <summary>How the club (reputation, coaches) changes a facility's numbers. All neutral by default.</summary>
    public struct ClubEffects
    {
        public float joinMultiplier, visitorMultiplier, priceMultiplier;
        /// <summary>Points added to the member happiness target by club coaches.</summary>
        public float coachingBonus;
        /// <summary>SYS-002: hall staff in this hall: reception (visitors / joins, with a working reception), café guests
        /// (with a working café), and the visits a day the cleaners keep clean with the points a clean hall gives.</summary>
        public float staffVisitorBonus, staffJoinBonus, staffCafeBonus, cleanCapacity, cleanHappiness;
        /// <summary>HAP-007: share 0–1 of the coaching a full house (the admission limit) would get from the hall's club coaches.</summary>
        public float coachCover;
        /// <summary>HAP-008: members the hall's club coaches can look after, the fewest stars among those a full house
        /// needs, the best stars the reputation allows, and the best club coach on offer today (KI-216: only that one can be
        /// hired): they tell "hire more" from "hire better" and "wait".</summary>
        public int coachPlaces, coachLowStars, coachMarketStars, coachOfferStars;

        public static ClubEffects Neutral => new ClubEffects { joinMultiplier = 1f, visitorMultiplier = 1f, priceMultiplier = 1f };

        public bool SameAs(ClubEffects o) =>
            Mathf.Approximately(joinMultiplier, o.joinMultiplier) && Mathf.Approximately(visitorMultiplier, o.visitorMultiplier) &&
            Mathf.Approximately(priceMultiplier, o.priceMultiplier) && Mathf.Approximately(coachingBonus, o.coachingBonus)
            && Mathf.Approximately(staffVisitorBonus, o.staffVisitorBonus) && Mathf.Approximately(staffJoinBonus, o.staffJoinBonus)
            && Mathf.Approximately(staffCafeBonus, o.staffCafeBonus) && Mathf.Approximately(cleanCapacity, o.cleanCapacity)
            && Mathf.Approximately(cleanHappiness, o.cleanHappiness) && Mathf.Approximately(coachCover, o.coachCover)
            && coachPlaces == o.coachPlaces && coachLowStars == o.coachLowStars && coachMarketStars == o.coachMarketStars && coachOfferStars == o.coachOfferStars;
    }

    /// <summary>Points behind the reputation target, for the UI and tests.</summary>
    public struct ReputationBreakdown
    {
        public float hallLevel, size, mood, squad, coaches;
        /// <summary>SYS-004: league division and recent form (0 without a league).</summary>
        public float competition;
        /// <summary>Negative: an always-full club gets a bad name (HAP-006).</summary>
        public float crowding;
        public float target;
    }

    /// <summary>
    /// The people side of the club (M4): reputation, coaches, squad players, candidate pools and tutorial goal progress.
    /// Plain C#, deterministic for a given seed. Owned by <see cref="ClubSimulation"/>.
    /// </summary>
    public sealed class Club
    {
        public ClubSettings Settings { get; }
        public SimRandom Rng { get; }
        /// <summary>The player's club name (sign, league table); <see cref="ClubNames.Default"/> until renamed.</summary>
        public string Name { get; private set; } = ClubNames.Default;
        public float Reputation { get; private set; }
        /// <summary>ROOM-006: league match bonus from the best physio room.</summary>
        public float RoomMatchBonus { get; private set; }
        /// <summary>ROOM-006: a working office in any hall.</summary>
        public bool HasOffice { get; private set; }

        internal void SetRoomEffects(float matchBonus, bool office)
        {
            RoomMatchBonus = Math.Max(0f, matchBonus);
            HasOffice = office;
        }
        /// <summary>ROOM-001 step 6: spectator seats of the club's best tournament hall (0 = none).</summary>
        public int VenueSeats { get; private set; }
        /// <summary>ROOM-001 step 6: home-match bonus of that tournament hall.</summary>
        public float VenueHomeBonus { get; private set; }
        /// <summary>DECOR-001: skill points at home from the fans on the main club's gallery.</summary>
        public float FanBonus { get; internal set; }
        /// <summary>ROOM-001 step 6: the club has a working tournament hall.</summary>
        public bool HasVenue { get; private set; }

        internal void SetVenue(bool has, int seats, float homeBonus)
        {
            HasVenue = has;
            VenueSeats = has ? Math.Max(0, seats) : 0;
            VenueHomeBonus = has ? Math.Max(0f, homeBonus) : 0f;
        }
        public ReputationBreakdown LastReputation { get; private set; }
        /// <summary>SYS-002: receptionists, cleaners, café staff and physios, and the candidates on the market.</summary>
        public HallStaff Staff { get; } = new HallStaff();
        StaffSettings StaffRules => Settings.staff ?? (Settings.staff = new StaffSettings());
        /// <summary>SYS-002: squad training gain × (1 + this) from physios in a working physio room (set by ClubSimulation).</summary>
        public float PhysioGainBonus { get; private set; }
        // REGION-001 (Crown Bay): set by the simulation from the halls the club owns right now.
        /// <summary>Extra training speed from the star academy (while its hall is the main club).</summary>
        public float AcademyGain { get; private set; }
        /// <summary>The club plays at home at Crown Bay: it holds the Grand Masters.</summary>
        public bool HostsGrandMasters { get; private set; }
        RoomSettings _academy; // rules of the hall with the working academy; null without one
        internal void SetCrown(RoomSettings academy, bool academyIsMain, float sponsorFactor, bool grandMasters)
        {
            _academy = academy;
            AcademyGain = academy != null && academyIsMain ? Mathf.Max(0f, academy.academyTrainingBonus) : 0f;
            Sponsors.PayFactor = Mathf.Max(0f, sponsorFactor);
            HostsGrandMasters = grandMasters;
            if (academy == null && _partnerTalents <= 0) _playerCandidates.RemoveAll(p => p.FromAcademy); // its trials end with it
        }

        /// <summary>ECO-006: extra training speed from the paid stages of Crown Bay (not on top of the academy's: the better one counts).</summary>
        public float PartnerGain { get; private set; }
        int _partnerTalents; // star academy talents a week before (or without) an own academy
        RoomSettings _partnerRules;
        /// <summary>ECO-006: set before <see cref="SetCrown"/>.</summary>
        internal void SetPartner(float training, int talents, RoomSettings rules)
        {
            PartnerGain = Mathf.Max(0f, training);
            _partnerTalents = rules != null ? Math.Max(0, talents) : 0;
            _partnerRules = rules;
        }

        /// <summary>SHOP-001: the numbers of the club's fan shop; null without one.</summary>
        internal RoomSettings FanShop { get; set; }
        /// <summary>SHOP-001: what the spectators of a home match spend in the fan shop.</summary>
        public int FanShopMatchSales(int spectators) =>
            FanShop == null ? 0 : (int)Math.Floor(Math.Max(0, spectators) * Math.Max(0f, FanShop.fanShopMatchShare) + 1e-4) * Math.Max(0, FanShop.fanShopSpend);

        internal void SetPhysioGain(float bonus) => PhysioGainBonus = Math.Max(0f, bonus);
        public IReadOnlyList<Coach> Coaches => _coaches;
        public IReadOnlyList<ClubPlayer> Players => _players;
        public IReadOnlyList<Coach> CoachCandidates => _coachCandidates;
        public IReadOnlyList<ClubPlayer> PlayerCandidates => _playerCandidates;
        /// <summary>Day on which the candidate pools are next replaced.</summary>
        public int NextRefreshDay { get; private set; }
        /// <summary>Index of the current tutorial goal (= number of goals completed).</summary>
        public int GoalIndex { get; internal set; }
        /// <summary>PACE-001: goals of the list that are done, in any order (from an older save also some without a reward).</summary>
        internal HashSet<string> SettledGoals { get; } = new HashSet<string>();
        /// <summary>How many goals are done, for "GOAL n/24".</summary>
        public int GoalsDone
        {
            get
            {
                int n = Math.Min(GoalIndex, Goals.All.Count);
                for (int i = n; i < Goals.All.Count; i++) if (SettledGoals.Contains(Goals.All[i].Id)) n++;
                return n;
            }
        }
        /// <summary>TECH-014: matches the manager played in walk mode (saved).</summary>
        public int ManagerWins { get; private set; }
        public int ManagerLosses { get; private set; }
        public void RecordManagerMatch(bool won) { if (won) ManagerWins++; else ManagerLosses++; }
        readonly int[] _managerStars = new int[Opponents.Count];
        /// <summary>PLAY-001: the most stars won against a kind of opponent (0 to 3; saved).</summary>
        public int ManagerStars(int kind) => kind >= 0 && kind < _managerStars.Length ? _managerStars[kind] : 0;
        public int ManagerStarsTotal { get { int n = 0; foreach (int s in _managerStars) n += s; return n; } }
        public void RecordManagerStars(int kind, int stars)
        {
            if (kind >= 0 && kind < _managerStars.Length) _managerStars[kind] = Math.Max(_managerStars[kind], Mathf.Clamp(stars, 0, Opponents.MaxStars));
        }

        /// <summary>CHAR-009: the manager's walk-mode look (body, outfit, kit colour).</summary>
        public ManagerLook Look { get; private set; } = ManagerLook.Default;
        /// <summary>CAM-006: what you used in the club today helps you in your own games.</summary>
        public ManagerForm Form { get; } = new ManagerForm();
        /// <summary>HR-001: today's finished work at the computer.</summary>
        public DeskWork Desk { get; } = new DeskWork();

        /// <summary>CHAR-009: changes the manager's look; raises <see cref="LookChanged"/> (not <see cref="Changed"/>: no club panel needs it).</summary>
        public void SetLook(ManagerLook look)
        {
            look ??= ManagerLook.Default;
            if (look.Equals(Look)) return;
            Look = look;
            LookChanged?.Invoke();
        }

        public event Action LookChanged;

        /// <summary>CHAR-010: the club's kits (squad, coaches, staff); cosmetic.</summary>
        public ClubKits Kits { get; } = new ClubKits();
        /// <summary>CLUB-LOGO: the club's logo and flag; cosmetic.</summary>
        public ClubEmblem Emblem => _emblem ??= new ClubEmblem(this);
        ClubEmblem _emblem;
        /// <summary>Sponsor offers and contracts (SPON-001).</summary>
        public SponsorBook Sponsors { get; }

        /// <summary>Raised on hire, dismissal, signing, release, candidate refresh and after each day.</summary>
        public event Action Changed;
        /// <summary>A contract was renegotiated: (name, old wage, new wage).</summary>
        public event Action<string, int, int> ContractRenewed;
        /// <summary>PLAYER-002: a squad player's morale fell so low that they leave on <see cref="ClubPlayer.QuitDay"/>.</summary>
        public event Action<ClubPlayer> PlayerUnhappy;
        public event Action<ClubPlayer> PlayerStays;
        /// <summary>REGION-001: released or left by themselves: free to join another club.</summary>
        internal event Action<ClubPlayer> PlayerReleased;
        public event Action<ClubPlayer> PlayerLeft;
        /// <summary>PLAYER-002: a player announced retirement (on <see cref="ClubPlayer.RetireDay"/>).</summary>
        public event Action<ClubPlayer> PlayerRetiring;
        /// <summary>PLAYER-002: a player retired: (player, reputation gained).</summary>
        public event Action<ClubPlayer, float> PlayerRetired;

        readonly List<Coach> _coaches = new List<Coach>();
        readonly List<ClubPlayer> _players = new List<ClubPlayer>();
        readonly List<Coach> _coachCandidates = new List<Coach>();
        readonly List<ClubPlayer> _playerCandidates = new List<ClubPlayer>();
        int _nextId = 1;
        FacilityState _hall; // last home hall seen
        IReadOnlyList<FacilityState> _halls; // every hall of the club (LOC-001), set by ClubSimulation

        string MainHallId => _halls != null && _halls.Count > 0 ? _halls[0].Id : _hall?.Id;

        // ---------------------------------------------------------------- Coaches of each hall (STAFF-006, replaces lending)

        /// <summary>The hall a coach works in.</summary>
        public string HallOf(Coach c) => c.HallId ?? MainHallId;
        bool WorksAt(Coach c, string hallId) => hallId == null || HallOf(c) == hallId;

        /// <summary>Works where the squad trains.</summary>
        public bool TrainsSquad(Coach c) => c.Role == CoachRole.Performance && HallOf(c) == MainHallId;

        /// <summary>MATCH-009: does a bought club's own team train in this hall? (set by ClubSimulation)</summary>
        internal Func<string, bool> HasTeam;

        /// <summary>MATCH-009: the performance coach of the <paramref name="index"/>-th player of the team in a bought club's hall (null: none left for them).</summary>
        public Coach TeamCoach(string hallId, int index)
        {
            if (hallId == null || hallId == MainHallId || index < 0) return null;
            var perf = _coaches.FindAll(c => c.Role == CoachRole.Performance && HallOf(c) == hallId);
            perf.Sort((a, b) => b.Stars != a.Stars ? b.Stars.CompareTo(a.Stars) : a.Id.CompareTo(b.Id));
            int at = index / Math.Max(1, Settings.performanceCoach.capacity);
            return at < perf.Count ? perf[at] : null;
        }

        public int CoachCount(string hallId)
        {
            int n = 0;
            foreach (var c in _coaches) if (HallOf(c) == hallId) n++;
            return n;
        }

        /// <summary>STAFF-006: coaches with a working office in their hall do more (computers in it add to that); 1 without.</summary>
        public float OfficeFactor(string hallId)
        {
            if (_halls != null)
                foreach (var h in _halls)
                    if (h.Id == hallId) return h.Rooms != null && h.HasWorkingRoom(RoomType.Office) ? 1f + Math.Max(0f, h.RoomRules.officeCoachBonus) * h.OfficeComputerFactor : 1f;
            return 1f;
        }

        /// <summary>A hall was sold or closed: its staff and its coaches stay with it.</summary>
        internal void HallRemoved(string hallId)
        {
            Staff.RemoveHall(hallId); // SYS-002: a hall's staff leave with it
            _coaches.RemoveAll(c => c.HallId == hallId && c.HallId != null);
            AssignTraining();
            Changed?.Invoke();
        }

        /// <summary>REGION-001: before the squad's hall changes: club coaches of the old main hall now belong to that hall;
        /// performance coaches go with the squad.</summary>
        internal void MainHallMoves(string from, string to)
        {
            foreach (var c in _coaches)
            {
                if (c.Role == CoachRole.Performance)
                {
                    if (c.HallId == from) c.HallId = null;
                }
                else if (c.HallId == null) c.HallId = from;
            }
        }

        internal void MainHallMoved()
        {
            // STAFF-006: every club coach belongs to one hall (older saves: none named = the main hall).
            foreach (var c in _coaches) if (c.Role == CoachRole.Club && c.HallId == null) c.HallId = MainHallId;
            CoachFaces.Share(_coaches, HallOf, true); CoachFaces.Share(_coachCandidates, HallOf, false, _coaches); // CHAR-012: older saves have none; only now it is known who works in the same hall
            AssignTraining();
            Changed?.Invoke();
        }

        /// <summary>REGION-001: a bought club's staff and coaches come with it (their wages too). The names depend only on the
        /// hall's club, so a visit shows the same people.</summary>
        internal void JoinStaff(FacilityState hall, ClubBlueprint b, bool home, int day)
        {
            if (hall == null || b == null || home) return;
            var staff = new List<StaffMember>();
            People(hall, b, () => _nextId++, day, staff, _coaches);
            foreach (var m in staff) Staff.AddMigrated(m);
            SyncMaintenance(hall);
            AssignTraining();
            Changed?.Invoke();
        }

        /// <summary>The staff and coaches of a computer club's hall (visits: ids that are nobody's in our club).</summary>
        internal void People(FacilityState hall, ClubBlueprint b, Func<int> nextId, int day, List<StaffMember> staff, List<Coach> coaches)
        {
            var rng = new SimRandom(NameSeed(hall));
            foreach (var (job, count, stars) in b.Staff)
            {
                var room = StaffSettings.RoomFor(job);
                if (room.HasValue && (hall.Rooms == null || !hall.HasWorkingRoom(room.Value))) continue;
                for (int i = 0; i < Math.Min(count, Math.Max(0, StaffRules.Job(job).maxPerHall)); i++)
                    staff.Add(new StaffMember { Id = nextId(), Name = NameGenerator.Fit(NameGenerator.Next(rng), HallStaff.FigureFemale(job)), Job = job, Stars = stars, Wage = StaffRules.Job(job).WageFor(stars), HiredDay = day, HallId = hall.Id });
            }
            var came = new List<Coach>(); // CHAR-012: faces shared out among themselves, so a visit and the bought club show the same
            foreach (var (role, stars) in b.Coaches)
                came.Add(new Coach { Id = nextId(), Name = NameGenerator.Next(rng), Role = role, Stars = stars, Wage = MarketWage(role, stars), HiredDay = day,
                                        ContractEndDay = day + Math.Max(1, Settings.contractDays), HallId = hall.Id });
            CoachFaces.Share(came, HallOf);
            coaches.AddRange(came);
        }

        static uint NameSeed(FacilityState hall)
        {
            uint h = 2166136261u;
            foreach (char ch in $"{hall.LocalityId}/{hall.Size}") h = (h ^ ch) * 16777619u;
            return h | 1u;
        }

        /// <summary>SYS-004: reputation-target points from the league (set by ClubSimulation when the league is on).</summary>
        internal Func<float> CompetitionPoints;
        /// <summary>SYS-004 / DR-035: the league when it is on (sponsor targets look at results).</summary>
        internal League LeagueRef;

        /// <summary>SYS-004: match experience for a squad player (capped at the potential).</summary>
        internal void AddExperience(ClubPlayer p, float skill)
        {
            if (p == null || skill <= 0f) return;
            p.Skill = Mathf.Min(p.Potential, p.Skill + skill);
        }

        /// <summary>All halls of the club (LOC-001). Reputation and sponsors count all of them.</summary>
        internal void BindHalls(IReadOnlyList<FacilityState> halls) => _halls = halls;

        /// <summary>The halls reputation counts: all of the club's, or just <paramref name="fallback"/> when not bound (tests).</summary>
        IReadOnlyList<FacilityState> HallsOr(FacilityState fallback) =>
            _halls != null && _halls.Count > 0 ? _halls : (fallback != null ? new[] { fallback } : Array.Empty<FacilityState>());

        public Club(ClubSettings settings, uint seed)
        {
            Settings = settings ?? new ClubSettings();
            Rng = new SimRandom(seed);
            Sponsors = new SponsorBook(Settings.sponsors, Rng, () => _nextId++);
        }

        // ---------------------------------------------------------------- Sponsors (SPON-001)

        /// <summary>What sponsors see of the club today: reputation, members of the main hall, best squad skill.</summary>
        public SponsorContext SponsorContext(FacilityState hall)
        {
            float best = 0f;
            foreach (var p in _players) if (p.Skill > best) best = p.Skill;
            int members = 0;
            foreach (var h in HallsOr(hall)) members += h.Members; // LOC-001: the whole club
            var ctx = new SponsorContext { reputation = Reputation, members = members, bestSkill = best };
            if (LeagueRef != null && LeagueRef.Started)
            {
                ctx.leagueWins = LeagueRef.Row(League.Us)?.Won ?? 0;
                ctx.wonTournament = LeagueRef.LastTournament != null && LeagueRef.LastTournament.WinnerClubId == League.Us
                                    && LeagueRef.LastTournament.Day >= LeagueRef.SeasonStartDay;
            }
            return ctx;
        }

        public bool TrySignSponsor(int offerId, int day, Ledger ledger, out string reason)
        {
            if (!Sponsors.TrySign(offerId, day, Reputation, ledger, out reason)) return false;
            Changed?.Invoke();
            return true;
        }

        /// <summary>BRAND-003: ends a contract at once; the signing bonus is paid back.</summary>
        public bool TryLeaveSponsor(int id, Ledger ledger, out string reason)
        {
            if (!Sponsors.TryLeave(id, ledger, out reason)) return false;
            Changed?.Invoke();
            return true;
        }

        public void DeclineSponsor(int offerId)
        {
            if (Sponsors.Decline(offerId)) Changed?.Invoke();
        }

        public CoachRoleSettings Role(CoachRole role) => role == CoachRole.Performance ? Settings.performanceCoach : Settings.clubCoach;

        // ---------------------------------------------------------------- Reputation

        public static string ReputationTitle(float r) =>
            r < 10f ? "Unknown" : r < 25f ? "Local" : r < 45f ? "Regional" : r < 70f ? "National" : "International";

        /// <summary>Reputation target for the club: every hall counts when the club has several (LOC-001).</summary>
        public ReputationBreakdown EvaluateReputation(FacilityState hall) => EvaluateReputation(HallsOr(hall));

        /// <summary>
        /// Best hall level; size from all members; mood = member-weighted happiness; crowding from the club's total
        /// overflow against total capacity. With one hall this is exactly the single-hall rule.
        /// </summary>
        public ReputationBreakdown EvaluateReputation(IReadOnlyList<FacilityState> halls)
        {
            int stars = 0;
            foreach (var c in _coaches) stars += c.Stars;
            return Evaluate(halls, BestSquadAverage(), stars, CompetitionPoints != null ? CompetitionPoints() : 0f);
        }

        /// <summary>What one hall with its own league team and coaches would be known for by itself (a visited or bought club).</summary>
        public ReputationBreakdown ReputationAlone(FacilityState hall, RivalClub team, IEnumerable<Coach> coaches)
        {
            int n = Math.Max(1, Settings.squadPlayersCounted), stars = 0;
            float sum = 0f;
            if (team != null) foreach (var p in League.Best(team, n)) sum += p.Skill;
            if (coaches != null) foreach (var c in coaches) stars += c.Stars;
            return Evaluate(new[] { hall }, sum / n, stars, 0f);
        }

        ReputationBreakdown Evaluate(IReadOnlyList<FacilityState> halls, float squadAverage, int stars, float competition)
        {
            var s = Settings;
            var b = new ReputationBreakdown();
            if (halls != null && halls.Count > 0)
            {
                int level = 0, members = 0, capacity = 0, overflow = 0;
                float happinessSum = 0f;
                foreach (var h in halls)
                {
                    level = Math.Max(level, h.Level);
                    members += h.Members;
                    capacity += h.Capacity;
                    overflow += h.Overflow;
                    happinessSum += h.MemberHappiness * h.Members;
                }
                float happiness = members > 0 ? happinessSum / members : halls[0].MemberHappiness;
                b.hallLevel = s.pointsPerHallLevel * level;
                float size = Mathf.Clamp01(members / (float)Math.Max(1, s.membersForFullSize));
                b.size = s.maxSizePoints * size;
                b.mood = s.maxMoodPoints * size * Mathf.Clamp((happiness - 50f) / 50f, -1f, 1f);
                float overflowPct = capacity > 0 ? overflow * 100f / capacity : 0f;
                b.crowding = -s.reputationPerOverflowPct * Mathf.Max(0f, overflowPct - s.reputationFreeOverflow * 100f);
            }
            b.squad = s.pointsPerSquadSkill * squadAverage;
            b.coaches = Mathf.Min(s.maxCoachPoints, stars * s.pointsPerCoachStar);
            b.competition = competition;
            b.target = Mathf.Clamp(b.hallLevel + b.size + b.mood + b.squad + b.coaches + b.crowding + b.competition, 0f, 100f);
            return b;
        }

        /// <summary>Average skill of the best <see cref="ClubSettings.squadPlayersCounted"/> players (empty places count as 0).</summary>
        public float BestSquadAverage()
        {
            int n = Math.Max(1, Settings.squadPlayersCounted);
            var skills = new List<float>(_players.Count);
            foreach (var p in _players) skills.Add(p.Skill);
            skills.Sort((a, b) => b.CompareTo(a));
            float sum = 0f;
            for (int i = 0; i < Math.Min(n, skills.Count); i++) sum += skills[i];
            return sum / n;
        }

        /// <summary>LOC-001: effects for one hall: only coaches working there count, minus a recent lend-out penalty.</summary>
        public ClubEffects EffectsFor(FacilityState hall, int day)
        {
            var e = EffectsFor(hall.Members);
            e.coachingBonus = CoachingBonus(hall.Id, hall.Members);
            var st = StaffRules; // SYS-002: the hall's own staff
            int rec = Staff.Stars(hall.Id, StaffJob.Reception), cafe = Staff.Stars(hall.Id, StaffJob.Cafe), clean = Staff.Stars(hall.Id, StaffJob.Cleaner);
            float boost = st.RoomBoost(hall); // STAFF-003 / STAFF-004
            e.staffVisitorBonus = st.ReceptionVisitorBonus(rec) * boost;
            e.staffJoinBonus = st.ReceptionJoinBonus(rec) * boost;
            e.staffCafeBonus = st.CafeGuestBonus(cafe) * boost;
            e.cleanCapacity = clean * Math.Max(0f, st.visitsCleanedPerStar) * boost;
            e.cleanHappiness = clean > 0 ? Math.Max(0f, st.cleanHallHappiness) : 0f;
            float max = Settings.maxCoachingBonus;
            e.coachCover = max > 0f ? Mathf.Clamp01(CoachingBonus(hall.Id, Math.Max(1, hall.AdmissionLimit)) / max) : 0f; // HAP-007
            int each = Math.Max(1, Settings.clubCoach.capacity), full = Math.Max(1, hall.AdmissionLimit);
            var here = ClubCoachesAt(hall.Id);
            e.coachPlaces = here.Count * each;
            int needed = Math.Min(here.Count, (full + each - 1) / each);
            e.coachLowStars = needed > 0 ? here[needed - 1].Stars : 0;
            e.coachMarketStars = MaxCandidateStars;
            foreach (var c in _coachCandidates) if (c.Role == CoachRole.Club) e.coachOfferStars = Math.Max(e.coachOfferStars, c.Stars);
            return e;
        }

        /// <summary>The club coaches working at a hall (null = all), most stars first.</summary>
        List<Coach> ClubCoachesAt(string hallId)
        {
            var list = new List<Coach>();
            foreach (var c in _coaches) if (c.Role == CoachRole.Club && WorksAt(c, hallId)) list.Add(c);
            list.Sort((a, b) => a.Stars != b.Stars ? b.Stars.CompareTo(a.Stars) : a.Id.CompareTo(b.Id));
            return list;
        }

        /// <summary>HAP-008: hiring this club coach would change nothing: coaches at least as good already cover a full house.</summary>
        public bool AddsNothing(Coach candidate, FacilityState hall)
        {
            if (candidate == null || hall == null || candidate.Role != CoachRole.Club) return false;
            int asGood = 0;
            foreach (var c in ClubCoachesAt(hall.Id)) if (c.Stars >= candidate.Stars) asGood++;
            return asGood * Math.Max(1, Settings.clubCoach.capacity) >= Math.Max(1, Math.Max(hall.AdmissionLimit, hall.Members));
        }

        /// <summary>HAP-008: a club coach nobody needs: better (or earlier) ones already look after a full house.</summary>
        public bool IsSpare(Coach coach, FacilityState hall)
        {
            if (coach == null || hall == null || coach.Role != CoachRole.Club) return false;
            int rank = ClubCoachesAt(hall.Id).IndexOf(coach);
            return rank > 0 && rank * Math.Max(1, Settings.clubCoach.capacity) >= Math.Max(hall.AdmissionLimit, hall.Members);
        }

        /// <summary>Reputation and club-coach effects for a facility with <paramref name="members"/> members.</summary>
        public ClubEffects EffectsFor(int members)
        {
            var s = Settings;
            float r = Mathf.Clamp01(Reputation / 100f);
            return new ClubEffects
            {
                joinMultiplier = 1f + s.joinBonusAt100 * r,
                visitorMultiplier = 1f + s.visitorBonusAt100 * r,
                priceMultiplier = 1f + s.priceBonusAt100 * r,
                coachingBonus = CoachingBonus(members),
            };
        }

        /// <summary>Club coaches (best first) each cover <c>capacity</c> members; bonus = covered share × stars / 5 × max.</summary>
        public float CoachingBonus(int members) => CoachingBonus(null, members);

        /// <summary>Same, counting only club coaches working at <paramref name="hallId"/> (null = all), each × their hall's office.</summary>
        public float CoachingBonus(string hallId, int members)
        {
            var clubCoaches = ClubCoachesAt(hallId);
            if (clubCoaches.Count == 0) return 0f;
            float max = Settings.maxCoachingBonus;
            if (members <= 0) return Mathf.Min(max, clubCoaches[0].Stars / 5f * max * OfficeFactor(HallOf(clubCoaches[0])));
            int remaining = members;
            float covered = 0f;
            foreach (var c in clubCoaches)
            {
                int n = Math.Min(remaining, Math.Max(1, Settings.clubCoach.capacity));
                covered += n * c.Stars / 5f * OfficeFactor(HallOf(c));
                remaining -= n;
                if (remaining <= 0) break;
            }
            return Mathf.Min(max, covered / members * max);
        }

        // ---------------------------------------------------------------- Market wages (ECO-001)

        /// <summary>What a coach of this rating asks today: role wage × (1 + bonus × reputation / 100).</summary>
        public int MarketWage(CoachRole role, int stars) =>
            Mathf.RoundToInt(Role(role).WageFor(stars) * (1f + Settings.coachWageBonusAt100 * Mathf.Clamp01(Reputation / 100f)));

        /// <summary>What a player of this skill asks: base + linear + quadratic in skill.</summary>
        public int MarketWage(float skill)
        {
            var s = Settings;
            return Mathf.RoundToInt(s.playerBaseWage + s.playerWagePerSkill * skill + s.playerWagePerSkillSquared * skill * skill);
        }

        public int MarketWage(Coach c) => MarketWage(c.Role, c.Stars);
        public int MarketWage(ClubPlayer p) => MarketWage(p.Skill);

        void RenewContracts(int day)
        {
            foreach (var c in _coaches)
                if (day >= c.ContractEndDay)
                {
                    Renew(c.Name, c.Wage, MarketWage(c), w => c.Wage = w, () => c.ContractEndDay = day + Math.Max(1, Settings.contractDays));
                }
            foreach (var p in _players)
                if (day >= p.ContractEndDay) Renew(p.Name, p.Wage,
                    p.Morale < Career.low ? Mathf.RoundToInt(MarketWage(p) * (1f + Career.lowWageRaise)) : MarketWage(p), w => p.Wage = w, () => p.ContractEndDay = day + Math.Max(1, Settings.contractDays));
        }

        void Renew(string name, int oldWage, int newWage, Action<int> setWage, Action extend)
        {
            setWage(newWage);
            extend();
            if (newWage != oldWage) ContractRenewed?.Invoke(name, oldWage, newWage);
        }

        // ---------------------------------------------------------------- Coaches

        /// <summary>STAFF-006: coach places of one hall: base + its level.</summary>
        public int CoachSlots(int hallLevel) => Settings.coachSlotsBase + Math.Max(1, hallLevel);

        public int CoachSigningFee(Coach c) => c.Wage * Settings.coachSigningDays;
        public int CoachSeverance(Coach c) => c.Wage * Settings.coachSeveranceDays;

        public int DailyWages
        {
            get
            {
                int w = 0;
                foreach (var c in _coaches) w += c.Wage;
                foreach (var p in _players) w += p.Wage;
                return w + Staff.DailyWages; // SYS-002
            }
        }

        public bool CanHire(Coach candidate, FacilityState hall, Ledger ledger, out string reason)
        {
            if (candidate == null || !_coachCandidates.Contains(candidate)) { reason = "No longer available"; return false; }
            if (hall == null) { reason = "Unknown hall"; return false; }
            var role = Role(candidate.Role);
            int hallLevel = hall.Level;
            if (candidate.Role == CoachRole.Performance && MainHallId != null && hall.Id != MainHallId && !(HasTeam?.Invoke(hall.Id) ?? false)) { reason = "No team trains here: hire in your main club"; return false; } // MATCH-009
            if (hallLevel < role.minHallLevel) { reason = $"Requires hall level {role.minHallLevel}"; return false; }
            if (CoachCount(hall.Id) >= CoachSlots(hallLevel)) { reason = $"All {CoachSlots(hallLevel)} coach slots used here (upgrade the hall)"; return false; }
            int fee = CoachSigningFee(candidate);
            if (ledger == null || !ledger.CanAfford(fee)) { reason = $"Need ${fee - (ledger?.Money ?? 0):N0} more"; return false; }
            reason = null;
            return true;
        }

        /// <summary>STAFF-006: the coach works in <paramref name="hall"/> from today.</summary>
        public bool TryHire(int candidateId, FacilityState hall, int day, Ledger ledger, out string reason)
        {
            var c = _coachCandidates.Find(x => x.Id == candidateId);
            if (!CanHire(c, hall, ledger, out reason)) return false;
            if (!ledger.TrySpend(CoachSigningFee(c), $"Signed coach {c.Name}", FinanceCategory.Signings, hall.Id)) { reason = "Not enough money"; return false; }
            _coachCandidates.Remove(c);
            c.HiredDay = day;
            c.HallId = c.Role == CoachRole.Performance && hall.Id == MainHallId ? null : hall.Id; // the squad's coaches go where the squad goes
            c.ContractEndDay = day + Math.Max(1, Settings.contractDays);
            _coaches.Add(c);
            AssignTraining();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Lets a coach go for the severance pay. Without the money it goes into debt (KI-146): cutting wages is the way out of it.</summary>
        public bool TryDismiss(int coachId, Ledger ledger, out string reason)
        {
            var c = _coaches.Find(x => x.Id == coachId);
            if (c == null) { reason = "Unknown coach"; return false; }
            int pay = CoachSeverance(c);
            ledger.Add(-pay, $"Severance for {c.Name}", FinanceCategory.Signings, HallOf(c));
            _coaches.Remove(c);
            AssignTraining();
            Training.CheckCoaches(ledger); // TRAIN-001: a lesson they were giving is paid back
            reason = null;
            Changed?.Invoke();
            return true;
        }

        // ---------------------------------------------------------------- Hall staff (SYS-002)

        public int StaffSigningFee(StaffMember s) => s.Wage * Math.Max(0, StaffRules.signingDays);
        public int StaffSeverance(StaffMember s) => s.Wage * Math.Max(0, StaffRules.severanceDays);
        public StaffJobSettings StaffJobRules(StaffJob job) => StaffRules.Job(job);
        public StaffSettings StaffSettings => StaffRules;

        /// <summary>Whether <paramref name="candidate"/> can start in <paramref name="hall"/> now (its job's room, a free
        /// place, the signing fee).</summary>
        public bool CanHireStaff(StaffMember candidate, FacilityState hall, Ledger ledger, out string reason)
        {
            if (candidate == null || Staff.FindCandidate(candidate.Id) == null) { reason = "No longer available"; return false; }
            if (hall == null) { reason = "No hall"; return false; }
            var job = StaffRules.Job(candidate.Job);
            var room = StaffSettings.RoomFor(candidate.Job);
            if (room.HasValue && (hall.Rooms == null || !hall.HasWorkingRoom(room.Value)))
            { reason = $"Needs a working {StaffSettings.RoomName(room.Value)} in {hall.DisplayName}"; return false; }
            if (Staff.Count(hall.Id, candidate.Job) >= Math.Max(0, job.maxPerHall)) { reason = $"{hall.DisplayName} has {job.maxPerHall} already"; return false; }
            int fee = StaffSigningFee(candidate);
            if (ledger == null || !ledger.CanAfford(fee)) { reason = $"Need ${fee - (ledger?.Money ?? 0):N0} more"; return false; }
            reason = null;
            return true;
        }

        public bool TryHireStaff(int candidateId, FacilityState hall, int day, Ledger ledger, out string reason)
        {
            var c = Staff.FindCandidate(candidateId);
            if (!CanHireStaff(c, hall, ledger, out reason)) return false;
            if (!ledger.TrySpend(StaffSigningFee(c), $"Hired {StaffRules.Job(c.Job).title.ToLowerInvariant()} {c.Name}", FinanceCategory.Signings, hall.Id)) { reason = "Not enough money"; return false; }
            Staff.Hire(candidateId, hall.Id, day, c);
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// MAINT-007: hands a hall the maintenance staff hired for it from the market (how many, and the points their stars
        /// repair a day, with the staff-room boost). A hall that never had market staff keeps its own count (older tests).
        /// </summary>
        public void SyncMaintenance(FacilityState hall)
        {
            if (hall == null) return;
            int n = Staff.Count(hall.Id, StaffJob.Maintenance);
            if (n == 0 && !hall.MaintenanceCrewHired) return;
            var rules = StaffRules;
            hall.SetMaintenanceCrew(n, rules.RepairPerDay(n, Staff.Stars(hall.Id, StaffJob.Maintenance)) * rules.RoomBoost(hall));
        }

        /// <summary>MAINT-007: an older save's maintenance workers (a count on the hall) become named 3-star staff.</summary>
        public void MigrateMaintenance(FacilityState hall, int day)
        {
            if (hall == null || hall.MaintenanceCrewHired || hall.MaintenanceStaff <= 0) return;
            if (Staff.Count(hall.Id, StaffJob.Maintenance) > 0) return;
            var rules = StaffRules;
            uint seed = 0x4D41u;
            foreach (char ch in hall.Id ?? "") seed = seed * 31u + ch;
            var rng = new SimRandom(seed); // names only: the club's own random sequence stays untouched
            for (int i = 0; i < hall.MaintenanceStaff; i++)
                Staff.AddMigrated(new StaffMember
                {
                    Id = _nextId++, Name = NameGenerator.Next(rng), Job = StaffJob.Maintenance, Stars = 3,
                    Wage = rules.Job(StaffJob.Maintenance).WageFor(3), HiredDay = day, HallId = hall.Id,
                });
            SyncMaintenance(hall);
        }

        /// <summary>Lets a staff member go for the severance pay, into debt if need be (KI-146).</summary>
        public bool TryDismissStaff(int staffId, Ledger ledger, out string reason)
        {
            var s = Staff.Find(staffId);
            if (s == null) { reason = "Unknown staff member"; return false; }
            int pay = StaffSeverance(s);
            ledger.Add(-pay, $"Severance for {s.Name}", FinanceCategory.Signings, s.HallId);
            Staff.Remove(s);
            reason = null;
            Changed?.Invoke();
            return true;
        }

        // ---------------------------------------------------------------- Squad

        /// <summary>Some days' wages, and for a promising player half of what they're worth above a beginner (REGION-001: a scouted
        /// talent can't simply be sold on).</summary>
        public int PlayerSigningFee(ClubPlayer p) => p.Wage * Settings.playerSigningDays
            + Mathf.RoundToInt(Mathf.Max(0f, TransferMarket.Value(p.Skill, p.Potential, p.Age) - Settings.scoutFreeValue) * Settings.scoutValueShare / 10f) * 10;

        // REGION-001: transfers
        /// <summary>The player leaves for another club (the transfer market books the money).</summary>
        internal void RemovePlayer(ClubPlayer p)
        {
            if (!_players.Remove(p)) return;
            AssignTraining();
            Changed?.Invoke();
        }

        internal ClubPlayer AddPlayer(string name, int age, float skill, int potential, int wage, int birthDay, int day, int lockedUntil, int profileId = 0, float[] trained = null, int face = 0)
        {
            var p = new ClubPlayer
            {
                Id = _nextId++, Name = name, Age = age, Skill = skill, Potential = potential, Wage = wage, BirthDay = birthDay, SignedDay = day,
                ContractEndDay = day + Math.Max(1, Settings.contractDays), Morale = Career.start, LockedUntilDay = lockedUntil, ProfileId = profileId, Trained = trained, Face = face,
            };
            TechniqueFaults.Roll(p.Faults, p.Id, p.Skill);
            _players.Add(p);
            AssignTraining();
            Changed?.Invoke();
            return p;
        }

        // REGION-001: training programs
        /// <summary>The program of every player without their own.</summary>
        public TrainingProgram SquadProgram { get; private set; }
        public TrainingProgram ProgramOf(ClubPlayer p) => p.OwnProgram ?? SquadProgram;

        public void SetSquadProgram(TrainingProgram program) { SquadProgram = program; Changed?.Invoke(); }

        /// <summary>Gives a player their own program (null: the squad's again).</summary>
        public bool SetProgram(int playerId, TrainingProgram? program)
        {
            var p = _players.Find(x => x.Id == playerId);
            if (p == null) return false;
            p.OwnProgram = program;
            Changed?.Invoke();
            return true;
        }

        /// <summary>ECO-008: what the player really does today: a talent camp that can't help them (too old, all of it won, no
        /// 4-star coach) is balanced training, and costs nothing.</summary>
        public TrainingProgram WorkingProgram(ClubPlayer p) => Working(ProgramOf(p), p);
        TrainingProgram Working(TrainingProgram t, ClubPlayer p) => t == TrainingProgram.TalentCamp && !CampWorks(p, out _) ? TrainingProgram.Balanced : t;

        public int ProgramCost(ClubPlayer p) => CostOf(ProgramOf(p), p);
        /// <summary>What this program would cost for the player a day (0 for a camp that can't help them).</summary>
        public int CostOf(TrainingProgram program, ClubPlayer p) => TrainingPrograms.CostPerDay(Working(program, p), p.Skill);
        /// <summary>What the whole squad's training programs cost a day.</summary>
        public int ProgramCosts { get { int n = 0; foreach (var p in _players) n += ProgramCost(p); return n; } }

        /// <summary>Whether talent camp days can raise this player's potential, and why not.</summary>
        public bool CampWorks(ClubPlayer p, out string why)
        {
            var c = p.CoachId != 0 ? FindCoach(p.CoachId) : null;
            why = p.Age > TrainingPrograms.CampMaxAge ? $"Only up to age {TrainingPrograms.CampMaxAge}"
                : p.CampGain >= TrainingPrograms.CampMaxGain || p.Potential >= TrainingPrograms.MaxPotential ? "Has already got all a camp can give"
                : c == null || c.Stars < TrainingPrograms.CampCoachStars ? $"Needs a {TrainingPrograms.CampCoachStars}-star performance coach" : null;
            return why == null;
        }

        /// <summary>A day of the player's program: freshness and the talent camp. Rolled from the player and the day (see NewHabit).</summary>
        void ProgramDay(ClubPlayer p, int day)
        {
            var program = WorkingProgram(p);
            p.Freshness = TrainingPrograms.NextFreshness(p.Freshness, program);
            if (program != TrainingProgram.TalentCamp) return;
            var r = new SimRandom((uint)(p.Id * 73856 ^ day * 19349) | 1u);
            r.NextUInt();
            if (r.NextFloat() >= 1f / TrainingPrograms.CampDays) return;
            p.CampGain++;
            p.Potential++;
        }

        public bool CanSign(ClubPlayer candidate, Ledger ledger, out string reason)
        {
            if (candidate == null || !_playerCandidates.Contains(candidate)) { reason = "No longer available"; return false; }
            if (_players.Count >= Settings.maxPlayers) { reason = $"Squad full ({Settings.maxPlayers})"; return false; }
            int fee = PlayerSigningFee(candidate);
            if (ledger == null || !ledger.CanAfford(fee)) { reason = $"Need ${fee - (ledger?.Money ?? 0):N0} more"; return false; }
            reason = null;
            return true;
        }

        public bool TrySign(int candidateId, int day, Ledger ledger, out string reason)
        {
            var p = _playerCandidates.Find(x => x.Id == candidateId);
            if (!CanSign(p, ledger, out reason)) return false;
            if (!ledger.TrySpend(PlayerSigningFee(p), $"Signed player {p.Name}", FinanceCategory.Signings)) { reason = "Not enough money"; return false; }
            _playerCandidates.Remove(p);
            p.SignedDay = day;
            p.ContractEndDay = day + Math.Max(1, Settings.contractDays);
            _players.Add(p);
            AssignTraining();
            Changed?.Invoke();
            return true;
        }

        /// <summary>PACE-002: up to this many the scout's tip adds a player; from then on it names the one to replace.</summary>
        public const int TipSquadSize = 5;
        const float TipMargin = 3f;

        /// <summary>What a player is worth to the team: mostly what they can do now, partly what is still in them (less when it comes late).</summary>
        public static float Worth(ClubPlayer p) =>
            p.Skill + Mathf.Max(0f, p.Potential - p.Skill) * (p.Age <= 23 ? 0.3f : p.Age <= 28 ? 0.2f : 0.1f);

        /// <summary>
        /// PACE-002: the best scouted player who would clearly strengthen the squad, and who should go for them (null: there is room).
        /// Null when nobody would, or when the fee is more than half of the money. Own youth is never named.
        /// </summary>
        public ClubPlayer ScoutTip(int money, out ClubPlayer replaces)
        {
            replaces = null;
            ClubPlayer weakest = null, best = null;
            foreach (var p in _players) if (!p.HomeGrown && p.QuitDay < 0 && p.RetireDay < 0 && (weakest == null || Worth(p) < Worth(weakest))) weakest = p;
            foreach (var c in _playerCandidates) if (PlayerSigningFee(c) * 2 <= money && (best == null || Worth(c) > Worth(best))) best = c;
            if (best == null || weakest == null || Worth(best) < Worth(weakest) + TipMargin) return null;
            if (_players.Count >= Math.Min(TipSquadSize, Settings.maxPlayers)) replaces = weakest;
            return best;
        }

        public bool TryReplace(int candidateId, int releaseId, int day, Ledger ledger, out string reason)
        {
            var c = _playerCandidates.Find(x => x.Id == candidateId);
            var old = releaseId == 0 ? null : _players.Find(x => x.Id == releaseId);
            if (c == null || (releaseId != 0 && old == null)) { reason = "No longer available"; return false; }
            int fee = PlayerSigningFee(c);
            if (ledger == null || !ledger.CanAfford(fee)) { reason = $"Need ${fee - (ledger?.Money ?? 0):N0} more"; return false; }
            if (old != null) TryRelease(old.Id); // first: the squad may be full
            return TrySign(candidateId, day, ledger, out reason);
        }

        /// <summary>Releases a squad player (free; contracts are day to day).</summary>
        public bool TryRelease(int playerId)
        {
            var p = _players.Find(x => x.Id == playerId);
            if (p == null) return false;
            _players.Remove(p);
            AssignTraining();
            PlayerReleased?.Invoke(p);
            Changed?.Invoke();
            return true;
        }

        /// <summary>Performance coaches (best first) take squad players in signing order up to their capacity.</summary>
        void AssignTraining()
        {
            var perf = new List<Coach>();
            // The squad trains in the main hall: only its performance coaches train it.
            foreach (var c in _coaches) if (c.Role == CoachRole.Performance && HallOf(c) == MainHallId) perf.Add(c);
            perf.Sort((a, b) => b.Stars != a.Stars ? b.Stars.CompareTo(a.Stars) : a.Id.CompareTo(b.Id));
            int cap = Math.Max(1, Settings.performanceCoach.capacity);
            int ci = 0, used = 0;
            foreach (var p in _players)
            {
                if (ci < perf.Count && used >= cap) { ci++; used = 0; }
                if (ci < perf.Count) { p.CoachId = perf[ci].Id; used++; }
                else p.CoachId = 0;
            }
        }

        public Coach FindCoach(int id) => _coaches.Find(c => c.Id == id);

        /// <summary>Training factor for a player: own coach's stars, or self-training.</summary>
        public float TrainingFactor(ClubPlayer p)
        {
            var c = p.CoachId != 0 ? FindCoach(p.CoachId) : null;
            return c != null ? (Settings.coachFactorBase + Settings.coachFactorPerStar * c.Stars) * OfficeFactor(HallOf(c)) : Settings.selfTrainingFactor;
        }

        /// <summary>Expected skill gain for one day of training in a hall of <paramref name="hallQuality"/>.</summary>
        public float DailyGain(ClubPlayer p, float hallQuality)
        {
            var s = Settings;
            float gap = Mathf.Clamp01((p.Potential - p.Skill) / Mathf.Max(1f, s.potentialSlowdown));
            float age = p.Age <= 17 ? 1.3f : p.Age <= 23 ? 1f : p.Age <= 28 ? 0.8f : 0.6f;
            var t = s.technique;
            return s.baseSkillGain * Mathf.Max(0f, hallQuality) * TrainingFactor(p) * gap * age * p.Faults.GainFactor(t.gainLossPerFault, t.gainFloor)
                * (1f + PhysioGainBonus) // SYS-002
                * (1f + Mathf.Max(AcademyGain, PartnerGain)) // REGION-001, ECO-006
                * PlayerMoraleFactor(p) // PLAYER-002
                * TraitGain(p) // STORY-001
                * (YouthFactor != null ? YouthFactor(p) : 1f) // YOUTH-001: the children's mentor
                * TrainingPrograms.Rules(WorkingProgram(p)).gain * TrainingPrograms.TrainingFactor(p.Freshness); // REGION-001
        }

        // ---------------------------------------------------------------- Player careers (PLAYER-002, DR-073)

        PlayerCareerSettings Career => Settings.career ?? (Settings.career = new PlayerCareerSettings());

        /// <summary>A player's birthday (day of the year), fixed by their id.</summary>
        internal static int BirthDayOf(int id, int daysPerYear = 365) =>
            (int)((uint)(id * 2654435761u) % (uint)Math.Max(1, daysPerYear));
        int BirthDayOf(int id) => BirthDayOf(id, Career.daysPerYear);

        /// <summary>Training speed from morale: low ×0.85, high ×1.1, else 1.</summary>
        public float PlayerMoraleFactor(ClubPlayer p) =>
            p.Morale < Career.low ? Career.lowFactor : p.Morale > Career.high ? Career.highFactor : 1f;

        /// <summary>STORY-001: players' traits count. Off by default (tests); the game turns them on.</summary>
        public bool TraitsEnabled { get; set; }
        /// <summary>TRAIN-001: the 13 attributes are shown, trained and count in matches. Off by default (tests).</summary>
        public bool AttributesEnabled { get; set; }
        PlayerTraining _training;
        /// <summary>TRAIN-001: lessons with a coach.</summary>
        public PlayerTraining Training => _training ?? (_training = new PlayerTraining(this));
        internal bool Touch() { Changed?.Invoke(); return true; }
        internal bool InMainHall(Coach c) => HallOf(c) == MainHallId;
        internal bool Has(ClubPlayer p) => _players.Contains(p);
        public PlayerTrait TraitOf(ClubPlayer p) => TraitsEnabled ? PlayerTraits.Of(p.Id) : PlayerTrait.None;

        float TraitGain(ClubPlayer p) { var t = TraitOf(p); return t == PlayerTrait.TrainsHard ? PlayerTraits.HardGain : t == PlayerTrait.EasyGoing ? PlayerTraits.EasyGain : 1f; }

        float TraitMorale(ClubPlayer p)
        {
            if (!TraitsEnabled) return 0f;
            var t = TraitOf(p);
            float m = t == PlayerTrait.EasyGoing ? PlayerTraits.EasyMorale : t == PlayerTrait.Loyal ? PlayerTraits.LoyalMorale : 0f;
            foreach (var o in _players) if (o != p && TraitOf(o) == PlayerTrait.TeamSpirit) { m += PlayerTraits.SpiritMorale; break; } // one is enough
            return m;
        }

        // STORY-001: what the letters change.
        ClubPlayer InSquad(int id) => _players.Find(x => x.Id == id);
        internal void NudgeMorale(int id, float d) { var p = InSquad(id); if (p == null) return; p.Morale = Mathf.Clamp(p.Morale + d, 0f, 100f); Changed?.Invoke(); }
        /// <summary>MATCH-010: a talk in the time-out lifts a squad player's morale a little.</summary>
        public void TalkedInTimeout(int playerId, bool fits) => NudgeMorale(playerId, fits ? Career.timeoutTalk : Career.timeoutTalk * 0.5f);
        internal void NudgeFreshness(int id, float d) { var p = InSquad(id); if (p == null) return; p.Freshness = TrainingPrograms.Clamp(p.Freshness + d); Changed?.Invoke(); }
        internal void NudgeSkill(int id, float d) { var p = InSquad(id); if (p == null) return; p.Skill = Mathf.Clamp(p.Skill + d, 0f, p.Potential); Changed?.Invoke(); }
        internal void NudgeReputation(float d) { Reputation = Mathf.Clamp(Reputation + d, 0f, 100f); Changed?.Invoke(); }
        internal void RaiseWage(int id, int d) { var p = InSquad(id); if (p == null) return; p.Wage += Math.Max(0, d); Changed?.Invoke(); }

        /// <summary>A youngster joins the squad without a fee.</summary>
        internal Func<ClubPlayer, float> YouthFactor;
        internal int NewId() => _nextId++;

        /// <summary>YOUTH-001: a child of the youth group joins the squad: same person, a first wage below the market.</summary>
        internal ClubPlayer TakeHomeGrown(YouthChild c, int day)
        {
            var p = new ClubPlayer { Id = c.id, Name = c.name, Age = c.age, Skill = c.skill, Potential = c.potential, Trained = Attributes.Checked(c.trained), Face = PlayerFaces.Checked(c.face), SignedDay = day, ContractEndDay = day + Math.Max(1, Settings.contractDays), Morale = 90f, HomeGrown = true };
            p.Wage = Math.Max(1, Mathf.RoundToInt(MarketWage(c.skill) * 0.6f));
            TechniqueFaults.Roll(p.Faults, p.Id, p.Skill);
            p.BirthDay = BirthDayOf(p.Id);
            _players.Add(p);
            AssignTraining();
            Changed?.Invoke();
            return p;
        }

        internal ClubPlayer TakeIn(string name, int age, SimRandom rng, int day)
        {
            int skill = rng.Range(8, 15);
            var p = new ClubPlayer { Id = _nextId++, Name = name, Age = age, Skill = skill, Potential = rng.Range(60, 86), SignedDay = day, ContractEndDay = day + Math.Max(1, Settings.contractDays), Morale = 85f };
            p.Wage = MarketWage(skill);
            TechniqueFaults.Roll(p.Faults, p.Id, p.Skill);
            p.BirthDay = BirthDayOf(p.Id);
            _players.Add(p);
            AssignTraining();
            Changed?.Invoke();
            return p;
        }

        /// <summary>Skill a player brings to a league or tournament match: ±10 % with morale 30 points off the start.
        /// <paramref name="big"/>: against the arch-rival or at the end of the season (STORY-001).</summary>
        public float MatchSkill(ClubPlayer p, bool big = false) =>
            (big ? TraitOf(p) == PlayerTrait.Nervous ? -PlayerTraits.BigMatchPoints : TraitOf(p) == PlayerTrait.BigMatch ? PlayerTraits.BigMatchPoints : 0f : 0f) + p.Skill * Mathf.Clamp(1f + (p.Morale - Career.start) * Career.matchFormPerPoint, 0.8f, 1.2f)
                * TrainingPrograms.Rules(WorkingProgram(p)).match * TrainingPrograms.MatchFactor(p.Freshness); // REGION-001

        /// <summary>Where a player's morale is heading, and why (for the squad card).</summary>
        public float MoraleTarget(ClubPlayer p, int day, out float coach, out float playing)
        {
            var k = Career;
            coach = p.CoachId != 0 && FindCoach(p.CoachId) != null ? k.coached : k.alone;
            playing = p.LastPlayedDay >= 0 && day - p.LastPlayedDay <= k.playedDays ? k.played
                    : -Mathf.Min(k.benchedMax, p.BenchRun * k.benchedPerMatch);
            return Mathf.Clamp(k.baseTarget + coach + playing + TrainingPrograms.Rules(WorkingProgram(p)).morale + TraitMorale(p), 0f, 100f);
        }

        public bool CanTalk(ClubPlayer p, int day, out int waitDays)
        {
            waitDays = Math.Max(0, p.LastTalkDay + Career.talkCooldownDays - day);
            return waitDays == 0;
        }

        /// <summary>The manager talks to a squad player: +morale, once in <see cref="PlayerCareerSettings.talkCooldownDays"/> days.</summary>
        public bool TryTalk(int playerId, int day, out string reason)
        {
            var p = _players.Find(x => x.Id == playerId);
            if (p == null) { reason = "Unknown player"; return false; }
            if (!CanTalk(p, day, out int wait)) { reason = $"{p.Name} was talked to lately (again in {wait} day{(wait == 1 ? "" : "s")})"; return false; }
            p.LastTalkDay = day;
            p.Morale = Mathf.Clamp(p.Morale + Career.talkBoost, 0f, 100f);
            CheckPlayerQuit(p, day);
            reason = null;
            Changed?.Invoke();
            return true;
        }

        /// <summary>PLAY-002: whether the manager can train with this player today, and why not.</summary>
        public bool CanTrainWith(ClubPlayer p, int day, out string reason)
        {
            reason = p == null || !_players.Contains(p) ? "Unknown player"
                : p.LastSessionDay >= day ? $"{p.Name} trained with you today: again tomorrow"
                : p.Freshness < Settings.managerTraining.minFreshness ? $"{p.Name} is too tired to train with you: a rest helps" : null;
            return reason == null;
        }

        /// <summary>PLAY-002: the skill points <paramref name="stars"/> stars bring now (never past the potential).</summary>
        public float SessionGain(ClubPlayer p, int stars, float hallQuality) =>
            Mathf.Clamp(DailyGain(p, hallQuality) * Settings.managerTraining.daysPerStar * stars, 0f, Mathf.Max(0f, p.Potential - p.Skill));

        /// <summary>PLAY-002: a finished session with <paramref name="stars"/> 0–3. <paramref name="gained"/>: skill points.</summary>
        /// <remarks>TRAIN-001: with a <paramref name="focus"/> that attribute gets better instead, and <paramref name="gained"/> are its points.</remarks>
        internal bool TrainWith(int playerId, int day, int stars, float hallQuality, out float gained, out string reason, PlayerAttribute? focus = null)
        {
            gained = 0f;
            var p = InSquad(playerId);
            if (!CanTrainWith(p, day, out reason)) return false;
            var t = Settings.managerTraining;
            stars = Mathf.Clamp(stars, 0, 3);
            if (!AttributesEnabled) focus = null;
            float before = focus.HasValue ? Athlete.Of(p)[focus.Value] : p.Skill;
            if (focus.HasValue)
            {
                gained = PlayerTraining.Improve(p, focus.Value, Training.YouGain(p, focus.Value, stars, day, hallQuality));
                p.Log.Add(new TrainingEntry { day = day, method = TrainingMethod.You, attribute = (int)focus.Value, before = before, after = before + gained });
            }
            else
            {
                p.Skill += SessionGain(p, stars, hallQuality);
                gained = p.Skill - before;
            }
            if (AttributesEnabled && !focus.HasValue) p.Log.Add(new TrainingEntry { day = day, method = TrainingMethod.Together, before = before, after = p.Skill }); // TRAIN-001
            p.Morale = Mathf.Clamp(p.Morale + t.moralePerStar * stars, 0f, 100f);
            p.Freshness = TrainingPrograms.Clamp(p.Freshness - t.freshness);
            p.LastSessionDay = day;
            CheckPlayerQuit(p, day);
            Changed?.Invoke();
            return true;
        }

        /// <summary>After our league match: the lineup played (win / loss mood), the others sat on the bench.</summary>
        internal void AfterLeagueMatch(List<ClubPlayer> lineup, bool won, int day)
        {
            var k = Career;
            foreach (var p in _players)
            {
                if (lineup.Contains(p))
                {
                    p.LastPlayedDay = day; p.BenchRun = 0;
                    p.Freshness = TrainingPrograms.Clamp(p.Freshness - TrainingPrograms.MatchCost);
                    p.Morale = Mathf.Clamp(p.Morale + (won ? k.winBump : -k.lossBump) * (TraitOf(p) == PlayerTrait.HotHead ? PlayerTraits.HotHeadBumps : 1f), 0f, 100f);
                }
                else p.BenchRun++;
            }
        }

        /// <summary>Daily: birthdays (older, decline, maybe a retirement notice), retirements, morale drift, leaving.</summary>
        void UpdateCareers(int day)
        {
            var k = Career;
            int year = Math.Max(1, k.daysPerYear);
            for (int i = _players.Count - 1; i >= 0; i--)
            {
                var p = _players[i];
                if (day % year == ((p.BirthDay % year) + year) % year) Birthday(p, day);
                if (p.Age > k.declineFromAge)
                {
                    // A slow daily slide; the potential follows at the birthday so the skill bar shows the ceiling coming down.
                    float perDay = k.declinePerYear * (p.Age - k.declineFromAge) / year * TrainingPrograms.Rules(WorkingProgram(p)).decline;
                    p.Skill = Mathf.Max(0f, p.Skill - perDay);
                }
                if (p.RetireDay >= 0 && day >= p.RetireDay)
                {
                    _players.RemoveAt(i);
                    float rep = Mathf.Clamp((p.Skill - k.farewellSkill) * k.farewellPerSkill, 0f, k.farewellMax);
                    Reputation = Mathf.Clamp(Reputation + rep, 0f, 100f);
                    AssignTraining();
                    PlayerRetired?.Invoke(p, rep);
                    continue;
                }
                float target = MoraleTarget(p, day, out _, out _);
                p.Morale = Mathf.Clamp(p.Morale + (target - p.Morale) * k.drift, 0f, 100f);
                if (CheckPlayerQuit(p, day))
                {
                    _players.RemoveAt(i);
                    AssignTraining();
                    PlayerReleased?.Invoke(p);
                    PlayerLeft?.Invoke(p);
                }
            }
        }

        void Birthday(ClubPlayer p, int day)
        {
            var k = Career;
            p.Age++;
            if (p.Age > k.declineFromAge)
            {
                p.Potential = Math.Max(1, p.Potential - Mathf.RoundToInt(k.declinePerYear * (p.Age - k.declineFromAge) * TrainingPrograms.Rules(WorkingProgram(p)).decline));
                p.Skill = Mathf.Min(p.Skill, p.Potential);
            }
            if (p.RetireDay >= 0 || p.Age < k.retireFromAge) return;
            float t = k.retireAlwaysAge <= k.retireFromAge ? 1f : Mathf.Clamp01((p.Age - k.retireFromAge) / (float)(k.retireAlwaysAge - k.retireFromAge));
            float chance = Mathf.Lerp(k.retireChanceAtFrom, 1f, t);
            var r = new SimRandom((uint)(p.Id * 40503 ^ p.Age * 9973) | 1u); // own sequence: the club's random numbers stay untouched
            if (r.NextFloat() >= chance) return;
            p.RetireDay = day + Math.Max(0, k.retireNoticeDays);
            PlayerRetiring?.Invoke(p);
        }

        /// <summary>Starts / lifts the leaving warning; true when the player leaves today.</summary>
        bool CheckPlayerQuit(ClubPlayer p, int day)
        {
            var k = Career;
            if (p.QuitDay < 0 && p.Morale < k.quit) { p.QuitDay = day + Math.Max(0, k.quitDays); PlayerUnhappy?.Invoke(p); }
            else if (p.QuitDay >= 0 && p.Morale > k.recoverAbove) { p.QuitDay = -1; PlayerStays?.Invoke(p); }
            return p.QuitDay >= 0 && day >= p.QuitDay;
        }

        // ---------------------------------------------------------------- Candidates

        /// <summary>Best coach rating on the market at the current reputation.</summary>
        public int MaxCandidateStars => Mathf.Clamp(1 + Mathf.FloorToInt(Reputation / Mathf.Max(1f, Settings.reputationPerCoachStar)), 1, 5);

        public void RefreshCandidates(int day)
        {
            var s = Settings;
            _coachCandidates.Clear();
            _playerCandidates.Clear();
            for (int i = 0; i < s.clubCoachCandidates; i++) _coachCandidates.Add(NewCoach(CoachRole.Club));
            for (int i = 0; i < s.performanceCoachCandidates; i++) _coachCandidates.Add(NewCoach(CoachRole.Performance));
            CoachFaces.Share(_coachCandidates, HallOf, false, _coaches); // CHAR-012
            int talents = Math.Max(_academy != null ? _academy.academyTalents : 0, _partnerTalents); // REGION-001, ECO-006: listed first
            for (int i = 0; i < talents; i++) _playerCandidates.Add(NewTalent(_academy ?? _partnerRules));
            for (int i = 0; i < s.playerCandidates; i++) _playerCandidates.Add(NewPlayer());
            Staff.Refresh(StaffRules, Rng, MaxCandidateStars, () => _nextId++); // SYS-002
            NextRefreshDay = day + Math.Max(1, s.candidateRefreshDays);
            Changed?.Invoke();
        }

        Coach NewCoach(CoachRole role)
        {
            int max = MaxCandidateStars;
            int stars = Rng.Range(Math.Max(1, max - 2), max + 1);
            return new Coach { Id = _nextId++, Name = NameGenerator.Next(Rng), Role = role, Stars = stars, Wage = MarketWage(role, stars) };
        }

        ClubPlayer NewPlayer()
        {
            float rep = Reputation;
            int skill = Rng.Range(8, 21 + Mathf.RoundToInt(rep * 0.45f));
            int potential = Math.Min(98, skill + Rng.Range(10, 26 + Mathf.RoundToInt(rep * 0.3f)));
            var p = new ClubPlayer
            {
                Id = _nextId++, Name = NameGenerator.Next(Rng), Age = Rng.Range(11, 27), Skill = skill, Potential = potential,
            };
            p.Wage = MarketWage(skill);
            TechniqueFaults.Roll(p.Faults, p.Id, p.Skill); // TECH-003: habits they bring
            p.Morale = Career.start; // PLAYER-002
            p.BirthDay = BirthDayOf(p.Id);
            return p;
        }

        /// <summary>A young star on trial at the academy: 11–15 years old, already good, with rare potential.</summary>
        ClubPlayer NewTalent(RoomSettings rules)
        {
            var p = NewPlayer();
            p.FromAcademy = true;
            p.Age = Rng.Range(11, 16);
            p.Skill = Rng.Range(25, 46);
            p.Potential = Rng.Range(rules.academyPotential.x, rules.academyPotential.y + 1);
            p.Wage = MarketWage(p.Skill);
            return p;
        }

        // ---------------------------------------------------------------- Daily tick

        // FIN-001: wages are booked on the hall the people work in.
        readonly Dictionary<string, int> _owed = new Dictionary<string, int>();
        void Owe(string hallId, int wage)
        {
            _owed.TryGetValue(hallId ?? "", out int w);
            _owed[hallId ?? ""] = w + wage;
        }

        void PayWages(Ledger ledger, string what)
        {
            foreach (var kv in _owed) if (kv.Value != 0) ledger.Add(-kv.Value, what, FinanceCategory.Wages, kv.Key.Length > 0 ? kv.Key : null);
            _owed.Clear();
        }

        /// <summary>FIN-001: what the people of one hall earn a day (<paramref name="squad"/>: the players too, for the main club).</summary>
        public int WagesIn(string hallId, bool squad)
        {
            int w = 0;
            foreach (var c in _coaches) if (HallOf(c) == hallId) w += c.Wage;
            foreach (var x in Staff.All) if (x.HallId == hallId) w += x.Wage;
            if (squad) foreach (var p in _players) w += p.Wage;
            return w;
        }

        /// <summary>Wages, training, reputation drift and (weekly) new candidates.</summary>
        internal void AdvanceDay(int day, Ledger ledger, FacilityState hall)
        {
            _hall = hall;
            UpdateCareers(day); // PLAYER-002: birthdays, decline, retirement, morale, leaving
            RenewContracts(day);
            int playerWages = 0;
            foreach (var c in _coaches) Owe(HallOf(c), c.Wage);
            PayWages(ledger, "Coach wages");
            foreach (var p in _players) playerWages += p.Wage;
            if (playerWages != 0) ledger.Add(-playerWages, "Player wages", FinanceCategory.Wages);
            int programs = ProgramCosts;
            if (programs != 0) ledger.Add(-programs, "Training programs", FinanceCategory.Training); // REGION-001
            foreach (var w in Staff.All) Owe(w.HallId, w.Wage); // SYS-002
            PayWages(ledger, "Hall staff wages");

            AssignTraining();
            float quality = hall != null ? hall.TrainingQuality : 1f;
            foreach (var p in _players)
            {
                float before = p.Skill;
                p.Skill = Mathf.Min(p.Potential, p.Skill + DailyGain(p, quality));
                p.LastGain = p.Skill - before;
                CoachFaults(p);
                NewHabit(p, day);
                ProgramDay(p, day);
            }
            Training.AdvanceDay(day, ledger, quality); // TRAIN-001

            var b = EvaluateReputation(hall);
            Reputation = Mathf.Clamp(Reputation + (b.target - Reputation) * Settings.reputationDrift, 0f, 100f);
            LastReputation = b;

            Sponsors.AdvanceDay(day, ledger, SponsorContext(hall)); // pay, targets, warnings, contract ends
            if (day >= NextRefreshDay) RefreshCandidates(day);
            Changed?.Invoke();
        }

        /// <summary>Renames the club; false (nothing changes) when <see cref="ClubNames.Clean"/> rejects the name.</summary>
        public bool Rename(string raw)
        {
            string clean = ClubNames.Clean(raw);
            if (clean == null) return false;
            if (clean == Name) return true;
            Name = clean;
            Changed?.Invoke();
            return true;
        }

        // ---------------------------------------------------------------- Save / load

        internal ClubSaveData ToSaveData()
        {
            var d = new ClubSaveData
            {
                name = Name,
                reputation = Reputation,
                rngState = Rng.State,
                nextId = _nextId, program = (int)SquadProgram,
                nextRefreshDay = NextRefreshDay,
                goalIndex = GoalIndex, goalList = Goals.ListVersion, goalsSettled = new List<string>(SettledGoals),
                managerWins = ManagerWins,
                managerLosses = ManagerLosses,
                managerStars = (int[])_managerStars.Clone(),
                managerBody = Look.Body, managerOutfit = Look.Outfit, managerKit = Look.Kit, // CHAR-009
                managerForm = Form.ToSaveData(),
                deskDay = Desk.SavedDay, deskDone = Desk.SavedDone, // HR-001
            };
            foreach (var c in _coaches) d.coaches.Add(Save(c));
            foreach (var c in _coachCandidates) d.coachCandidates.Add(Save(c));
            foreach (var p in _players) d.players.Add(Save(p));
            foreach (var p in _playerCandidates) d.playerCandidates.Add(Save(p));
            Sponsors.Save(d.sponsors, d.sponsorOffers, d.sponsorCompanies);
            Staff.Save(d.staff, d.staffCandidates); // SYS-002
            Kits.Save(d.kits); // CHAR-010
            d.emblem = Emblem.Save(); // CLUB-LOGO
            return d;
        }

        internal void Restore(ClubSaveData d, int day, FacilityState hall)
        {
            _hall = hall;
            _coaches.Clear(); _coachCandidates.Clear(); _players.Clear(); _playerCandidates.Clear();
            SquadProgram = Enum.IsDefined(typeof(TrainingProgram), d.program) ? (TrainingProgram)d.program : TrainingProgram.Balanced;
            Name = ClubNames.Clean(d.name) ?? ClubNames.Default; // older saves have no name
            Reputation = Mathf.Clamp(d.reputation, 0f, 100f);
            Rng.Restore(d.rngState);
            GoalIndex = Math.Max(0, d.goalIndex);
            SettledGoals.Clear();
            if (d.goalsSettled != null) SettledGoals.UnionWith(d.goalsSettled);
            ManagerWins = Math.Max(0, d.managerWins); ManagerLosses = Math.Max(0, d.managerLosses); // TECH-014 (0 in older saves)
            Array.Clear(_managerStars, 0, _managerStars.Length);
            for (int i = 0; d.managerStars != null && i < d.managerStars.Length; i++) RecordManagerStars(i, d.managerStars[i]);
            Look = new ManagerLook(d.managerBody, d.managerOutfit, d.managerKit); // CHAR-009 (default in older saves)
            Form.Restore(d.managerForm);
            Desk.Restore(d.deskDay, d.deskDone);
            int maxId = 0;
            void Track(int id) { if (id > maxId) maxId = id; }
            if (d.coaches != null) foreach (var c in d.coaches) if (c != null) { _coaches.Add(Load(c)); Track(c.id); }
            if (d.coachCandidates != null) foreach (var c in d.coachCandidates) if (c != null) { _coachCandidates.Add(Load(c)); Track(c.id); }
            if (d.players != null) foreach (var p in d.players) if (p != null) { _players.Add(Load(p)); Track(p.id); }
            if (d.playerCandidates != null) foreach (var p in d.playerCandidates) if (p != null) { _playerCandidates.Add(Load(p)); Track(p.id); }
            Sponsors.Restore(d.sponsors, d.sponsorOffers, d.sponsorCompanies, Track); // pre-v10 contracts become market companies
            Staff.Restore(d.staff, d.staffCandidates, Track); // SYS-002 (empty in older saves)
            Kits.Restore(d.kits); // CHAR-010 (defaults in older saves)
            Emblem.Restore(d.emblem); // CLUB-LOGO (default in older saves)
            _nextId = Math.Max(d.nextId, maxId + 1);
            if (Staff.Candidates.Count == 0 && (d.staffCandidates == null || d.staffCandidates.Count == 0))
                Staff.Refresh(StaffRules, new SimRandom(d.rngState ^ 0x5A17u), MaxCandidateStars, () => _nextId++); // a save from before SYS-002: a market now, the club's own random sequence untouched
            NextRefreshDay = Math.Min(d.nextRefreshDay, day + Math.Max(1, Settings.candidateRefreshDays)); // KI-163: never later than a normal refresh
            int renew = day + Math.Max(1, Settings.contractDays); // pre-v6 saves: first renegotiation one contract from now
            foreach (var c in _coaches) if (c.ContractEndDay <= 0) c.ContractEndDay = renew;
            foreach (var p in _players) if (p.ContractEndDay <= 0) p.ContractEndDay = renew;
            AssignTraining();
            LastReputation = EvaluateReputation(hall);
            if (NextRefreshDay <= 0 || (_coachCandidates.Count == 0 && _playerCandidates.Count == 0 && NextRefreshDay <= day))
                RefreshCandidates(day);
            Changed?.Invoke();
        }

        /// <summary>Starts a new club (no save): neutral reputation and a first candidate pool.</summary>
        internal void StartNew(int day, FacilityState hall)
        {
            _hall = hall;
            LastReputation = EvaluateReputation(hall);
            RefreshCandidates(day);
        }

        static CoachSaveData Save(Coach c) => new CoachSaveData
        {
            id = c.Id, name = c.Name, role = (int)c.Role, stars = c.Stars, wage = c.Wage, hiredDay = c.HiredDay, contractEndDay = c.ContractEndDay,
            homeHallId = c.HallId, face = c.Face,
        };
        bool KnownHall(string id)
        {
            if (!string.IsNullOrEmpty(id) && _halls != null) foreach (var h in _halls) if (h.Id == id) return true;
            return false;
        }
        Coach Load(CoachSaveData c) => new Coach
        {
            Id = c.id, Name = c.name ?? "Coach", Role = c.role == 1 ? CoachRole.Performance : CoachRole.Club,
            Stars = Mathf.Clamp(c.stars, 1, 5), Wage = Math.Max(0, c.wage), HiredDay = c.hiredDay, ContractEndDay = c.contractEndDay,
            // STAFF-006: a club coach who was lent out belongs to the hall they were working in.
            HallId = c.role != 1 && KnownHall(c.workHallId) ? c.workHallId : string.IsNullOrEmpty(c.homeHallId) ? null : c.homeHallId,
            Face = CoachFaces.Checked(c.face),
        };
        static PlayerSaveData Save(ClubPlayer p) => new PlayerSaveData
        {
            id = p.Id, profileId = p.ProfileId, face = p.Face, trained = p.Trained, singles = p.Singles, log = p.Log, lesson = p.Lesson ?? new TrainingLesson(), name = p.Name, age = p.Age, skill = p.Skill, potential = p.Potential, wage = p.Wage, signedDay = p.SignedDay, lastGain = p.LastGain, contractEndDay = p.ContractEndDay,
            faults = new List<FaultState>(p.Faults.list), faultsRolled = true, recentDrills = new List<string>(p.RecentDrills),
            careerSet = true, morale = p.Morale, birthDay = p.BirthDay, quitDay = p.QuitDay, retireDay = p.RetireDay, // PLAYER-002
            lastTalkDay = p.LastTalkDay, lastSessionDay = p.LastSessionDay, watchDay = Math.Max(0, p.LastWatchDay), benchRun = p.BenchRun, lastPlayedDay = p.LastPlayedDay,
            program = p.OwnProgram.HasValue ? (int)p.OwnProgram.Value : -1, freshness = Mathf.Max(0.1f, p.Freshness), campGain = p.CampGain, askPrice = p.AskPrice, lockedUntil = p.LockedUntilDay, academy = p.FromAcademy, homeGrown = p.HomeGrown, // REGION-001
        };
        static ClubPlayer Load(PlayerSaveData p)
        {
            var c = new ClubPlayer
            {
                Id = p.id, ProfileId = p.profileId, Face = PlayerFaces.Checked(p.face), Trained = Attributes.Checked(p.trained), Singles = MatchProfile.Checked(p.singles), Log = TrainingLog.Checked(p.log), Lesson = TrainingLesson.Checked(p.lesson), Name = p.name ?? "Player", Age = Mathf.Clamp(p.age, 8, 60), Potential = Mathf.Clamp(p.potential, 1, 100),
                Skill = Mathf.Clamp(p.skill, 0f, Mathf.Clamp(p.potential, 1, 100)), Wage = Math.Max(0, p.wage), SignedDay = p.signedDay, LastGain = p.lastGain, ContractEndDay = p.contractEndDay,
            };
            // TECH-003: saves from before faults roll the player's habits once (seeded by id, so always the same).
            if (!p.faultsRolled) TechniqueFaults.Roll(c.Faults, c.Id, c.Skill);
            else if (p.faults != null)
                foreach (var f in p.faults)
                    if (Enum.IsDefined(typeof(FaultId), f.id)) c.Faults.Add(f.id, f.strength);
            if (p.recentDrills != null) c.RecentDrills.AddRange(p.recentDrills);
            // PLAYER-002 (no version bump): older saves start every player at the start morale with a birthday from their id.
            var k = new PlayerCareerSettings();
            if (p.careerSet)
            {
                c.Morale = Mathf.Clamp(p.morale, 0f, 100f); c.BirthDay = p.birthDay; c.QuitDay = p.quitDay; c.RetireDay = p.retireDay;
                c.LastTalkDay = p.lastTalkDay; c.LastSessionDay = p.lastSessionDay; c.BenchRun = Math.Max(0, p.benchRun); c.LastPlayedDay = p.lastPlayedDay;
            }
            else { c.Morale = k.start; c.BirthDay = BirthDayOf(c.Id, k.daysPerYear); }
            if (p.watchDay > 0) c.LastWatchDay = p.watchDay;
            // REGION-001: older saves have no freshness.
            if (p.freshness > 0f)
            {
                c.Freshness = Mathf.Clamp(p.freshness, 0f, 100f); c.CampGain = Math.Max(0, p.campGain); c.AskPrice = Math.Max(0, p.askPrice); c.LockedUntilDay = p.lockedUntil; c.FromAcademy = p.academy; c.HomeGrown = p.homeGrown;
                if (Enum.IsDefined(typeof(TrainingProgram), p.program)) c.OwnProgram = (TrainingProgram)p.program;
            }
            return c;
        }

        /// <summary>
        /// TECH-003: now and then a squad player picks up a new habit (about once in <see cref="TechniqueSettings.newHabitDays"/>
        /// days). Rolled from the player and the day, not from <see cref="Rng"/>, so nothing else in the day changes.
        /// </summary>
        void NewHabit(ClubPlayer p, int day)
        {
            var t = Settings.technique;
            if (t.newHabitDays <= 0f) return;
            var r = new SimRandom((uint)(p.Id * 92821 ^ day * 68917) | 1u);
            if (r.NextFloat() >= 1f / t.newHabitDays) return;
            p.Faults.Add((FaultId)r.Range(0, TechniqueFaults.All.Length), r.Range(0.3f, 0.6f));
        }

        /// <summary>TECH-003: a player's own performance coach works on their strongest fault every day.</summary>
        void CoachFaults(ClubPlayer p)
        {
            var c = p.CoachId != 0 ? FindCoach(p.CoachId) : null;
            if (c == null || !p.Faults.Strongest(out var worst, visibleOnly: false)) return;
            p.Faults.Reduce(worst.id, Settings.technique.coachFaultWorkPerStar * c.Stars * OfficeFactor(HallOf(c)) * TrainingPrograms.Rules(WorkingProgram(p)).faultWork);
        }

        /// <summary>TECH-003: a fault of a squad player was worked on (coach, manager). The fault's new strength.</summary>
        public float WorkOnFault(ClubPlayer p, FaultId id, float by)
        {
            float s = p.Faults.Reduce(id, by);
            Changed?.Invoke();
            return s;
        }
    }
}
