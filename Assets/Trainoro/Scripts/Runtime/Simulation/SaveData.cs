using System;
using System.Collections.Generic;

namespace Trainoro.Simulation
{
    /// <summary>Serializable snapshot of the club (JSON via JsonUtility). Bump <see cref="CurrentVersion"/> on breaking changes and add a migration in SaveService.</summary>
    [Serializable]
    public class SaveData
    {
        public const int CurrentVersion = 4; // v2: facility layouts · v3: modular courts + colours · v4: prices, happiness, visitors

        public int version = CurrentVersion;
        public string savedAtUtc;
        public int day = 1;
        public int money;
        public List<FacilitySaveData> facilities = new List<FacilitySaveData>();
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
    }
}
