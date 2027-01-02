using System;
using System.Collections.Generic;

namespace Trainoro.Simulation
{
    /// <summary>Serializable snapshot of the club (JSON via JsonUtility). Bump <see cref="CurrentVersion"/> on breaking changes and add a migration in SaveService.</summary>
    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 11; // v11: the region's clubs (owned, sold), four league tables, the first hall can be sold · v10: league, rivals, sponsor market · v9: localities, several halls, coach morale · v8: sponsors · v7: admission limit · v6: equipment condition, maintenance switch, contract renewals · v2: facility layouts · v3: modular courts + colours · v4: prices, happiness, visitors · v5: club (staff, squad, reputation, goals) + finance history

        public int version = CurrentVersion;
        public string savedAtUtc;
        public int day = 1;
        public int money;
        public List<FacilitySaveData> facilities = new List<FacilitySaveData>();
        /// <summary>False in pre-v5 saves: the club starts fresh (reputation 0, new candidates).</summary>
        public bool hasClub;
        public ClubSaveData club = new ClubSaveData();
        public List<DayFinanceSaveData> finance = new List<DayFinanceSaveData>();
        /// <summary>Last 30 days for the Trends charts (optional; empty in older saves).</summary>
        public List<DayStatsSaveData> history = new List<DayStatsSaveData>();
        /// <summary>FIN-001: each hall's own last 30 days (empty in older saves: recorded from then on).</summary>
        public List<HallRecordSaveData> hallRecords = new List<HallRecordSaveData>();
        public int nextHallNumber = 2;
        /// <summary>ECO-004: counted days in debt and the debt on the last day (0 in older saves).</summary>
        public int debtDays, lastDebt;
        /// <summary>REGION-001 (v11): clubs on the map that changed (owned or sold by the player); empty in older saves.</summary>
        public List<MapClubSaveData> mapClubs = new List<MapClubSaveData>();
        /// <summary>REGION-001 (v11): the first hall was sold (the scene always creates it). <see cref="facilities"/> is in the
        /// club's order: the first one is the main club.</summary>
        public bool homeSold;
        /// <summary>SYS-004 (v10): league, rival clubs, standings, results (null in older saves → starts next day).</summary>
        public LeagueSaveData league;
        /// <summary>REGION-001 (v11).</summary>
        public TransferSaveData transfers = new TransferSaveData();
        /// <summary>UI-015: the guided tutorial (not saved before it existed: no first steps then).</summary>
        public TutorialSaveData tutorial = new TutorialSaveData();
        /// <summary>GOAL-002 (no version bump): the running goals, achievements and trophies.</summary>
        public HonoursSaveData honours = new HonoursSaveData();
        /// <summary>STORY-001 (no version bump): the open letter, the arch-rival and past matches.</summary>
        public StoriesSaveData stories = new StoriesSaveData();
        /// <summary>REVIEW-001 (no version bump): the running season's numbers, past reviews and club records.</summary>
        public SeasonBookSaveData seasonBook = new SeasonBookSaveData();
        /// <summary>YOUTH-001 (no version bump): the youth group; not open in older saves.</summary>
        public YouthSaveData youth = new YouthSaveData();
        /// <summary>SHOP-001 (no version bump): the shop's step; 0 in older saves (worked out from the halls).</summary>
        public ShopSaveData shop = new ShopSaveData();
        /// <summary>ECO-010 (no version bump): hall upgrades the player was told about; empty in older saves.</summary>
        public List<MoneyNews> moneyNews = new List<MoneyNews>();
    }

    /// <summary>SHOP-001: the highest step reached, the step before the last rise, and what of it was already looked at.</summary>
    [Serializable]
    public class ShopSaveData
    {
        public int step, newAbove;
        public List<string> seen = new List<string>();
    }

    [Serializable]
    public class YouthSaveData
    {
        public bool open;
        public uint rngState;
        public int nextArrival, nextCup, mentor, cupsWon, graduates, lastPlace;
        public List<YouthChild> children = new List<YouthChild>();
    }

    [Serializable]
    public class SeasonBookSaveData
    {
        public bool running;
        public SeasonReview now = new SeasonReview();
        public List<SeasonReview> reviews = new List<SeasonReview>();
        public List<int> records = new List<int>();
        public List<TallySaveData> tally = new List<TallySaveData>();
    }

    [Serializable] public class TallySaveData { public int id, won, lost; public float skill; public string name; }

    [Serializable]
    public class StoriesSaveData
    {
        public uint rngState;
        public int nextDay, apart, pickedSeason = -1, archRival;
        public bool promise;
        public List<string> recent = new List<string>();
        public List<RecordSaveData> record = new List<RecordSaveData>();
        /// <summary>The open letter (empty id: none).</summary>
        public StoryCaseSaveData open = new StoryCaseSaveData();
    }

    [Serializable] public class RecordSaveData { public int club, won, lost; }
    [Serializable] public class StoryCaseSaveData { public string id = ""; public int player, other, club, amount, expires; public string name = ""; }

    [Serializable]
    public class HonoursSaveData
    {
        public uint rngState;
        /// <summary>False in older saves: what the club has already achieved is noted without messages.</summary>
        public bool known;
        public int swapDay = -1, ambitionsDone, tournamentsWon, titles, topThree, promotions, livePlayed, liveWon, winStreak, bestStreak;
        public List<AmbitionSaveData> ambitions = new List<AmbitionSaveData>();
        public List<AchievementSaveData> achievements = new List<AchievementSaveData>();
        public List<TrophySaveData> trophies = new List<TrophySaveData>();
    }

    [Serializable] public class AmbitionSaveData { public string id; public int size, start, target, reward; }
    [Serializable] public class AchievementSaveData { public string id; public int day; }
    [Serializable] public class TrophySaveData { public int kind, division, season, day; public string text; }

    [Serializable]
    public class HallRecordSaveData
    {
        public string hallId;
        public List<DayFinanceSaveData> finance = new List<DayFinanceSaveData>();
        public List<DayStatsSaveData> history = new List<DayStatsSaveData>();
    }

    [Serializable]
    public class DayStatsSaveData
    {
        public int day, members, capacity, visitors, joined, left;
        public float memberHappiness, visitorHappiness, reputation;
    }

    [Serializable]
    public class ClubSaveData
    {
        /// <summary>REGION-001 (v11): the squad's training program.</summary>
        public int program;
        /// <summary>The club's name (empty in saves before the club sign: the default name is used).</summary>
        public string name;
        public float reputation;
        public uint rngState;
        public int nextId = 1;
        public int nextRefreshDay;
        public int goalIndex;
        /// <summary>PACE-001: which goal list <see cref="goalIndex"/> counts in (0: the first ten), and later goals this club had already reached.</summary>
        public int goalList;
        public List<string> goalsSettled = new List<string>();
        /// <summary>TECH-014: the manager's own match record (0 in older saves).</summary>
        public int managerWins, managerLosses;
        /// <summary>PLAY-001: the best stars per kind of opponent, in OpponentKind order (none in older saves).</summary>
        public int[] managerStars;
        /// <summary>CHAR-009: the manager's look (body prefab name, outfit 0 street / 1–3 sport, kit colour); empty in older saves.</summary>
        public string managerBody;
        public int managerOutfit, managerKit;
        /// <summary>CAM-006: the days you last used the club's services (<see cref="ManagerForm"/>; empty in older saves).</summary>
        public int[] managerForm;
        /// <summary>HR-001: the day and the tasks finished at the computer (<see cref="DeskWork"/>; empty in older saves).</summary>
        public int deskDay;
        public string[] deskDone;
        /// <summary>CHAR-010: club kits per role (empty in older saves: default colours).</summary>
        public List<KitSaveData> kits = new List<KitSaveData>();
        /// <summary>CLUB-LOGO: the designed logo and flag (own = false in older saves: the default one).</summary>
        public EmblemSaveData emblem = new EmblemSaveData();
        public List<CoachSaveData> coaches = new List<CoachSaveData>();
        public List<CoachSaveData> coachCandidates = new List<CoachSaveData>();
        public List<PlayerSaveData> players = new List<PlayerSaveData>();
        public List<PlayerSaveData> playerCandidates = new List<PlayerSaveData>();
        /// <summary>SPON-001 (v8): contracts and open offers (empty in older saves).</summary>
        public List<SponsorSaveData> sponsors = new List<SponsorSaveData>();
        public List<SponsorSaveData> sponsorOffers = new List<SponsorSaveData>();
        /// <summary>DR-035 (v10): the sponsor market's companies and which club each one sponsors.</summary>
        public List<CompanySaveData> sponsorCompanies = new List<CompanySaveData>();
        /// <summary>SYS-002: hall staff and the staff market (empty in older saves).</summary>
        public List<StaffSaveData> staff = new List<StaffSaveData>();
        public List<StaffSaveData> staffCandidates = new List<StaffSaveData>();
    }

    [Serializable]
    public class LeagueSaveData
    {
        public uint rngState;
        public int division, season, seasonStartDay, roundsPlayed, nextId = 1, tournamentPoints, totalWins, bestDivision;
        /// <summary>ROOM-001 step 6: reputation points this season from the tournament hall.</summary>
        public float venuePoints;
        public List<int> ourForm = new List<int>();
        public List<int> lineup = new List<int>();
        public List<RivalSaveData> rivals = new List<RivalSaveData>();
        public List<StandingSaveData> table = new List<StandingSaveData>();
        public List<MatchSaveData> results = new List<MatchSaveData>();
        public TournamentSaveData lastTournament;
        /// <summary>MATCH-005 (no version bump): the team's tactic, and the coming match when it was already played live.</summary>
        public int tactic, liveRound, liveSeason;
        public string liveGames;
        /// <summary>KI-179 (no version bump): the match being played live when the game was left (season 0: none).</summary>
        public LiveMatchSaveData liveMatch;
        /// <summary>MATCH-009 (no version bump): tactic, line-up and live match of the bought clubs' teams.</summary>
        public List<TeamLiveSaveData> teams = new List<TeamLiveSaveData>();
        /// <summary>REGION-001: Crown Bay's last Grand Masters.</summary>
        public TournamentSaveData lastGrandMasters;
        /// <summary>MATCH-007 (no version bump): tickets for matches of other leagues, and the guesses who wins.</summary>
        public List<WatchTicketSaveData> tickets = new List<WatchTicketSaveData>();
        public int guesses, guessesRight;
        /// <summary>MATCH-008 (no version bump): the free pass (season 0: none), and when the next one comes.</summary>
        public FreePassSaveData pass;
        public int nextPassDay, passesGiven;
        public uint passRng;
    }

    [Serializable] public class FreePassSaveData { public int season, round, division, home, away, seat; public bool squad; }

    /// <summary>MATCH-007: a ticket, the match from its first point, and its result.</summary>
    [Serializable]
    public class WatchTicketSaveData
    {
        public int season, round, division, home, away, price, seat, guess;
        public bool forHome, seen, learned;
        public List<int> squad = new List<int>();
        public string games;
        public LiveMatchSaveData start;
        /// <summary>MATCH-008: where we left it (empty: not begun).</summary>
        public LiveMatchSaveData left;
    }

    /// <summary>KI-179: a live match in the middle, so that Android closing the game doesn't start it again.</summary>
    [Serializable]
    public class LiveMatchSaveData
    {
        public int season, round, pointsUs, pointsThem, tactic;
        public bool home, timeoutUsed, keyDone;
        public string opponent;
        public float bonus, form, boost;
        /// <summary>MATCH-010: how much the time-out talk loses per point (0: none, or from before: stays for the game); points lost in a row.</summary>
        public float boostStep;
        public int lostRun;
        public uint rngState;
        /// <summary>MATCH-006: the opponent's style now (+1; 0 = their usual one, older saves), its luck, and the points since each change.</summary>
        public int styleNow, switches, stylePoints, tacticPoints;
        public uint moodState;
        public List<LiveFighterSaveData> ours = new List<LiveFighterSaveData>(), theirs = new List<LiveFighterSaveData>();
        public List<LiveGameSaveData> games = new List<LiveGameSaveData>();
    }

    /// <summary>MATCH-009: what the manager decided for a bought club's team.</summary>
    [Serializable]
    public class TeamLiveSaveData
    {
        public int club, tactic, liveRound, liveSeason;
        public List<int> lineup = new List<int>();
        public string liveGames;
        public LiveMatchSaveData liveMatch;
    }

    [Serializable] public class LiveFighterSaveData { public int id; public string name; public float skill; public int style; public float[] profile; }
    [Serializable] public class LiveGameSaveData { public string us, them; public int pointsUs, pointsThem; }

    [Serializable]
    public class RivalSaveData
    {
        public int id, division, budget;
        public string name;
        /// <summary>REGION-001 (v11): the club on the map (empty in older saves) and its money for players.</summary>
        public string mapId;
        public int money;
        public List<RivalPlayerSaveData> players = new List<RivalPlayerSaveData>();
        public List<int> form = new List<int>();
    }

    [Serializable] public class RivalPlayerSaveData { public int id, potential, age, birthDay = -1, lastSessionDay = -1, profileId, face; public string name, singles; public float skill; public float[] trained; }
    /// <summary>REGION-001 (v11): the transfer market.</summary>
    [Serializable]
    public class TransferSaveData
    {
        public uint rngState;
        public int nextOffer = 1;
        public bool wasOpen;
        public List<TransferOfferSaveData> offers = new List<TransferOfferSaveData>();
        public List<RivalPlayerSaveData> freeAgents = new List<RivalPlayerSaveData>();
        public List<int> newsDays = new List<int>(), refused = new List<int>(), dealClubs = new List<int>(), deals = new List<int>();
        public List<string> news = new List<string>();
    }

    [Serializable] public class TransferOfferSaveData { public int id, playerId, clubId, amount, expiresDay; public bool unasked, countered; }
    [Serializable] public class StandingSaveData { public int clubId, played, won, lost, gamesFor, gamesAgainst; }
    [Serializable] public class MatchSaveData { public int round, day, home, away, homeGames, awayGames; }
    [Serializable] public class TournamentSaveData { public int day, winnerClub, runnerUpClub, ourBest; public string winner, runnerUp; }

    [Serializable]
    public class CompanySaveData { public int id, category, maxDivision, clubId = -1, color; public string name; }

    /// <summary>REGION-001: a map club the player owns (<see cref="hallId"/>) or sold (<see cref="hasSold"/>: the hall as it was left).</summary>
    [Serializable]
    public class MapClubSaveData
    {
        public string id, hallId, name;
        public int askPrice;
        /// <summary>ECO-006 (no version bump): stages paid for a club not owned yet (0 in older saves).</summary>
        public int stagesPaid;
        public bool hasSold;
        public FacilitySaveData sold;
    }

    [Serializable]
    public class SponsorSaveData
    {
        public int id;
        /// <summary>v10 (DR-035): market company and category (−1 in older saves: mapped from the tier).</summary>
        public int companyId, category = -1, movingTo = -1, color;
        public string reason;
        public string name;
        public int tier, pay, contractDays, minReputation, signingBonus;
        public int targetKind, targetValue;
        public bool targetDone, renewal, quiet;
        public int expiresDay, signedDay, endDay;
        public int leaveDay = -1;
    }

    [Serializable]
    public class CoachSaveData
    {
        public int id;
        public string name;
        public int role;
        public int stars;
        public int wage;
        public int hiredDay;
        /// <summary>Day the contract is renegotiated (0 = pre-v6: set on load).</summary>
        public int contractEndDay;
        /// <summary>Hall the coach works in ("" = the main hall). workHallId: where older saves had lent them (read only, STAFF-006).</summary>
        public string homeHallId, workHallId;
        /// <summary>CHAR-012 (0 in older saves).</summary>
        public int face;
    }

    [Serializable]
    public class PlayerSaveData
    {
        public int id;
        public string name;
        public int age;
        public float skill;
        public int potential;
        public int wage;
        public int signedDay;
        public float lastGain;
        public int contractEndDay;
        /// <summary>TECH-003 (no version bump): false in older saves, so the player's habits are rolled once on load.</summary>
        public bool faultsRolled;
        public List<FaultState> faults = new List<FaultState>();
        public List<string> recentDrills = new List<string>();
        /// <summary>PLAYER-002 (no version bump): false in older saves, so morale and birthday get their defaults on load.</summary>
        public bool careerSet;
        public float morale;
        public int birthDay, quitDay = -1, retireDay = -1, lastTalkDay = -9999, lastSessionDay = -9999, benchRun, lastPlayedDay = -1;
        /// <summary>REGION-001 (v11): training program (−1: the squad's), freshness (0 in older saves: the start value), points of
        /// potential from talent camps, asking price (0: not for sale), first day the player may be sold again.</summary>
        public int program = -1, campGain, askPrice, lockedUntil;
        /// <summary>MATCH-007: day of the last match watched with a gain (0: never).</summary>
        public int watchDay;
        /// <summary>REGION-001: found by the star academy.</summary>
        public bool academy;
        /// <summary>YOUTH-001: grew up in our youth group.</summary>
        public bool homeGrown;
        public float freshness;
        /// <summary>TRAIN-001 (no version bump): whose natural strengths (0: the own id), and the trained distances (empty: none).</summary>
        public int profileId;
        /// <summary>CHAR-011 (no version bump): how they look (0: older save, chosen on load).</summary>
        public int face;
        public float[] trained;
        /// <summary>TRAIN-001: the last singles in the league ('1' won, '0' lost).</summary>
        public string singles;
        /// <summary>TRAIN-001: the training history and the running lesson (no exercise: none).</summary>
        public TrainingLog log = new TrainingLog();
        public TrainingLesson lesson = new TrainingLesson();
    }

    [Serializable]
    public class DayFinanceSaveData
    {
        public int day;
        /// <summary>Indexed by <see cref="FinanceCategory"/>.</summary>
        public int[] amounts;
    }

    [Serializable]
    public class FacilitySaveData
    {
        public string id;
        /// <summary>LOC-001 (v9): locality, name and tenure ("" / false in older saves = the home hall, owned).</summary>
        public string localityId;
        /// <summary>Phase B: "Small" / "Large" (empty = Medium, also in older saves).</summary>
        public string size;
        public string hallName;
        public bool rented;
        public int rentPerDay, value;
        /// <summary>REGION-001: hall level when the club got the hall (0 in older saves: level 1); later upgrades count when selling.</summary>
        public int boughtLevel;
        public int noticeEndDay = -1;
        public int level = 1;
        public int members;
        public int upgradeDaysLeft;
        /// <summary>ECO-007: paid stages of the next upgrade (0 in older saves).</summary>
        public int upgradeStagesPaid;
        public int lastDayIncome;
        public int lastDayUpkeep;
        public int lastDayVisitors;
        public int lastDayJoined;
        public int lastDayLeft;
        /// <summary>-1 (pre-v4 saves) = use the fair price / default happiness on load.</summary>
        public int memberFee = -1;
        public int visitPrice = -1;
        /// <summary>ECO-002: the manager set the prices by hand (false in older saves: they follow the fair price).</summary>
        public bool manualPrices;
        public float memberHappiness = -1f;
        public float visitorHappiness = -1f;
        /// <summary>ANIM-004: happiness points lost to interrupted games, still fading (0 in older saves).</summary>
        public float interruptions;
        /// <summary>v6–v10 paid-maintenance switch; ignored since MAINT-001 (staff instead).</summary>
        public int maintenance = -1;
        /// <summary>MAINT-001: maintenance staff hired (0 in older saves).</summary>
        public int maintenanceStaff;
        /// <summary>MAINT-011: days in a row on which members had no table.</summary>
        public int shutOutDays;
        /// <summary>SYS-003: balls and spare nets in stock (-1: older save, the starting stock), and auto-restock.</summary>
        public int balls = -1;
        public int nets = -1;
        public bool manualRestock;
        /// <summary>SYS-001: casual and competitive members (-1: older save, all regular) and their happiness (-1: the member happiness).</summary>
        public int casualMembers = -1;
        public int competitiveMembers = -1;
        /// <summary>REGION-001: Crown Bay's VIP members.</summary>
        public int vipMembers;
        public float casualHappiness = -1f;
        public float competitiveHappiness = -1f;
        /// <summary>−1 = follows the optimal member count (default; pre-v7 saves).</summary>
        public int admissionLimit = -1;
        public int lastDayMaintenance;
        /// <summary>False in v1 saves (no layout stored): the starter layout is kept on load.</summary>
        public bool hasLayout;
        public int nextItemId = 1;
        public List<PlacedItemSaveData> items = new List<PlacedItemSaveData>();
        /// <summary>ROOM-001: rooms on the hall's plot (false in older saves: the starter rooms are kept).</summary>
        public bool hasRooms;
        public RoomsSaveData rooms;
        /// <summary>ROOM-003: rooms built on the hall floor (null / not designed in older saves: none).</summary>
        public RoomsSaveData hallRooms;
        /// <summary>DR-048: rooms on the hall's other plots (east / south / north; empty in older saves).</summary>
        public List<SidePlotSaveData> sidePlots = new List<SidePlotSaveData>();
        /// <summary>DECOR-001: floor colour and extras (bits of HallExtra); 0 in older saves: as built.</summary>
        public int floorColour, extras;
        /// <summary>KI-168: the started part of the next member (or ball) that leaves, joins, moves up or is used; 0 in older saves.</summary>
        public float priceChurnCarry, priceJoinCarry, casualUpCarry, regularUpCarry, vipCarry, ballCarry;
    }

    [Serializable]
    public class SidePlotSaveData
    {
        /// <summary><see cref="Trainoro.Simulation.PlotSide"/> as an int.</summary>
        public int side;
        public RoomsSaveData rooms;
    }

    [Serializable]
    public class PlacedItemSaveData
    {
        public int id;
        public string equipmentId;
        public int x;
        public int y;
        public int rotation;
        public int colorIndex;
        /// <summary>-1 = pre-v6 save (full condition).</summary>
        public float condition = -1f;
        /// <summary>SYS-003: days old (older saves: 0, new).</summary>
        public float age;
        /// <summary>SYS-003: tables: net left, 0–100 (-1: older save, a new net).</summary>
        public float net = -1f;
        /// <summary>STAFF-008: saved with its own staff aisle (false for an item that grew since: it is put back in its old size).</summary>
        public bool aisle;
        /// <summary>STAFF-009: saved with cabinets at the back of its staff aisle (false for a reception desk from before: it is brought to a wall once).</summary>
        public bool backed;
        /// <summary>BUILD-004: equipment ids of the court add-ons on a table (null / missing = none).</summary>
        public List<string> addons;
    }

    /// <summary>REGION-001: what a sold-out club leaves for the next one, and its record for the GAME OVER screen.</summary>
    [Serializable]
    public class CarryData
    {
        public string clubName;
        public int money, day, wins, seasons, bestDivision, members;
        public float reputation;
        /// <summary>ECO-004: the bank sold the last club.</summary>
        public bool bankrupt;
    }
}
