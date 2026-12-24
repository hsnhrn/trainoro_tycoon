using System;
using System.Collections.Generic;

namespace Trainoro.Simulation
{
    /// <summary>Serializable snapshot of the club (JSON via JsonUtility). Bump <see cref="CurrentVersion"/> on breaking changes and add a migration in SaveService.</summary>
    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 10; // v10: league, rivals, sponsor market · v9: localities, several halls, coach morale · v8: sponsors · v7: admission limit · v6: equipment condition, maintenance switch, contract renewals · v2: facility layouts · v3: modular courts + colours · v4: prices, happiness, visitors · v5: club (staff, squad, reputation, goals) + finance history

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
        /// <summary>LOC-001 (v9): halls for sale and hall / listing counters (empty in older saves).</summary>
        public List<ListingSaveData> listings = new List<ListingSaveData>();
        public int nextHallNumber = 2, nextListingId = 1, nextListingDay;
        /// <summary>SYS-004 (v10): league, rival clubs, standings, results (null in older saves → starts next day).</summary>
        public LeagueSaveData league;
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
        /// <summary>The club's name (empty in saves before the club sign: the default name is used).</summary>
        public string name;
        public float reputation;
        public uint rngState;
        public int nextId = 1;
        public int nextRefreshDay;
        public int goalIndex;
        /// <summary>TECH-014: the manager's own match record (0 in older saves).</summary>
        public int managerWins, managerLosses;
        /// <summary>CHAR-009: the manager's look (body prefab name, outfit 0 street / 1–3 sport, kit colour); empty in older saves.</summary>
        public string managerBody;
        public int managerOutfit, managerKit;
        /// <summary>CHAR-010: club kits per role (empty in older saves: default colours).</summary>
        public List<KitSaveData> kits = new List<KitSaveData>();
        public List<CoachSaveData> coaches = new List<CoachSaveData>();
        public List<CoachSaveData> coachCandidates = new List<CoachSaveData>();
        public List<PlayerSaveData> players = new List<PlayerSaveData>();
        public List<PlayerSaveData> playerCandidates = new List<PlayerSaveData>();
        /// <summary>SPON-001 (v8): contracts and open offers (empty in older saves).</summary>
        public List<SponsorSaveData> sponsors = new List<SponsorSaveData>();
        public List<SponsorSaveData> sponsorOffers = new List<SponsorSaveData>();
        /// <summary>DR-035 (v10): the sponsor market's companies and which club each one sponsors.</summary>
        public List<CompanySaveData> sponsorCompanies = new List<CompanySaveData>();
        /// <summary>LOC-001 (v9): halls whose members miss a lent-out coach, and until which day.</summary>
        /// <summary>SYS-002: hall staff and the staff market (empty in older saves).</summary>
        public List<StaffSaveData> staff = new List<StaffSaveData>();
        public List<StaffSaveData> staffCandidates = new List<StaffSaveData>();
        public List<string> lendPenaltyHalls = new List<string>();
        public List<int> lendPenaltyUntil = new List<int>();
    }

    [Serializable]
    public class LeagueSaveData
    {
        public uint rngState;
        public int division, season, seasonStartDay, roundsPlayed, nextId = 1, tournamentPoints;
        /// <summary>ROOM-001 step 6: reputation points this season from the tournament hall.</summary>
        public float venuePoints;
        public List<int> ourForm = new List<int>();
        public List<int> lineup = new List<int>();
        public List<RivalSaveData> rivals = new List<RivalSaveData>();
        public List<StandingSaveData> table = new List<StandingSaveData>();
        public List<MatchSaveData> results = new List<MatchSaveData>();
        public TournamentSaveData lastTournament;
    }

    [Serializable]
    public class RivalSaveData
    {
        public int id, division, budget;
        public string name;
        public List<RivalPlayerSaveData> players = new List<RivalPlayerSaveData>();
        public List<int> form = new List<int>();
    }

    [Serializable] public class RivalPlayerSaveData { public int id, potential; public string name; public float skill; }
    [Serializable] public class StandingSaveData { public int clubId, played, won, lost, gamesFor, gamesAgainst; }
    [Serializable] public class MatchSaveData { public int round, day, home, away, homeGames, awayGames; }
    [Serializable] public class TournamentSaveData { public int day, winnerClub, runnerUpClub, ourBest; public string winner, runnerUp; }

    [Serializable]
    public class CompanySaveData { public int id, category, maxDivision, clubId = -1, color; public string name; }

    [Serializable]
    public class ListingSaveData
    {
        public int id;
        public string localityId, name;
        public int price, rentPerDay, expiresDay;
        /// <summary>KI-072: the listing's hall size (null = Medium; missing in older saves, which listed every size as Medium).</summary>
        public string size;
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
        public bool targetDone, renewal;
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
        /// <summary>LOC-001 (v9): home / lent-to hall ("" = first hall), morale (−1 = pre-v9 → start value).</summary>
        public string homeHallId, workHallId;
        public float morale = -1f;
        public int lastMoveDay = -999, quitDay = -1;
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
        public int birthDay, quitDay = -1, retireDay = -1, lastTalkDay = -9999, benchRun, lastPlayedDay = -1;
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
        public int noticeEndDay = -1;
        public int level = 1;
        public int members;
        public int upgradeDaysLeft;
        public int lastDayIncome;
        public int lastDayUpkeep;
        public int lastDayVisitors;
        public int lastDayJoined;
        public int lastDayLeft;
        /// <summary>-1 (pre-v4 saves) = use the fair price / default happiness on load.</summary>
        public int memberFee = -1;
        public int visitPrice = -1;
        public float memberHappiness = -1f;
        public float visitorHappiness = -1f;
        /// <summary>ANIM-004: happiness points lost to interrupted games, still fading (0 in older saves).</summary>
        public float interruptions;
        /// <summary>v6–v10 paid-maintenance switch; ignored since MAINT-001 (staff instead).</summary>
        public int maintenance = -1;
        /// <summary>MAINT-001: maintenance staff hired (0 in older saves).</summary>
        public int maintenanceStaff;
        /// <summary>SYS-003: balls and spare nets in stock (-1: older save, the starting stock), and auto-restock.</summary>
        public int balls = -1;
        public int nets = -1;
        public bool manualRestock;
        /// <summary>SYS-001: casual and competitive members (-1: older save, all regular) and their happiness (-1: the member happiness).</summary>
        public int casualMembers = -1;
        public int competitiveMembers = -1;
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
        /// <summary>BUILD-004: equipment ids of the court add-ons on a table (null / missing = none).</summary>
        public List<string> addons;
    }
}
