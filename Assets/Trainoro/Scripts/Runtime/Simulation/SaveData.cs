using System;
using System.Collections.Generic;

namespace Trainoro.Simulation
{
    /// <summary>Serializable snapshot of the club (JSON via JsonUtility). Bump <see cref="CurrentVersion"/> on breaking changes and add a migration in SaveService.</summary>
    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 7; // v7: admission limit · v6: equipment condition, maintenance switch, contract renewals · v2: facility layouts · v3: modular courts + colours · v4: prices, happiness, visitors · v5: club (staff, squad, reputation, goals) + finance history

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
        public float reputation;
        public uint rngState;
        public int nextId = 1;
        public int nextRefreshDay;
        public int goalIndex;
        public List<CoachSaveData> coaches = new List<CoachSaveData>();
        public List<CoachSaveData> coachCandidates = new List<CoachSaveData>();
        public List<PlayerSaveData> players = new List<PlayerSaveData>();
        public List<PlayerSaveData> playerCandidates = new List<PlayerSaveData>();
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
        /// <summary>1 on, 0 off, -1 = pre-v6 (on).</summary>
        public int maintenance = -1;
        /// <summary>−1 = follows the optimal member count (default; pre-v7 saves).</summary>
        public int admissionLimit = -1;
        public int lastDayMaintenance;
        /// <summary>False in v1 saves (no layout stored): the starter layout is kept on load.</summary>
        public bool hasLayout;
        public int nextItemId = 1;
        public List<PlacedItemSaveData> items = new List<PlacedItemSaveData>();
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
    }
}
