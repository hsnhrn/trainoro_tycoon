using System;

namespace Trainoro.Simulation
{
    /// <summary>REGION-001: what only Crown Bay (the Grand hall) has: its rooms, their furniture, floors and effects.</summary>
    public sealed partial class FacilityState
    {
        public const string CrownOnly = "Only at Crown Bay";

        public bool IsCrown => Size == HallSize.Grand;

        /// <summary>A working star academy: talents every week, better squad training.</summary>
        public bool HasAcademy => IsCrown && HasWorkingRoom(RoomType.Academy);

        public bool HasStudio => IsCrown && HasWorkingRoom(RoomType.TvStudio);

        /// <summary>How much of its pay the TV studio earns: all with a camera, half without, 0 without a studio.</summary>
        public float StudioShare => !HasStudio ? 0f : RoomCapacity(RoomType.TvStudio) > 0 ? 1f : 0.5f;

        /// <summary>Humanoid robots of the robot lab.</summary>
        public int RobotPlayers => IsCrown ? RoomCapacity(RoomType.RobotLab) : 0;

        /// <summary>Places in the VIP lounge and spa (seats, hot tub, sauna).</summary>
        public int VipPlaces
        {
            get
            {
                if (!IsCrown) return 0;
                int n = RoomCapacity(RoomType.Spa);
                foreach (var lay in RoomLayouts) n += lay.UnitsIn(RoomType.Spa, RoomRole.SpaPool);
                return n;
            }
        }

        // ---------------------------------------------------------------- VIP members (on top of the normal members)

        public int VipMembers { get; private set; }
        public int VipLimit => VipPlaces * Math.Max(0, RoomRules.vipPerPlace);
        public int VipFee => UnityEngine.Mathf.RoundToInt(FairMemberFee * Math.Max(0f, RoomRules.vipFeeFactor));
        public int VipIncomePerDay => Math.Min(VipMembers, VipLimit) * VipFee;
        float _vipCarry;

        /// <summary>VIPs fill free places while the club is happy, leave when it isn't, and go when their places close.</summary>
        void UpdateVips()
        {
            int limit = VipLimit;
            if (VipMembers > limit) VipMembers = limit;
            float mood = (MemberHappiness - RoomRules.vipHappiness) / Math.Max(1f, 100f - RoomRules.vipHappiness); // 1 at 100
            _vipCarry += mood >= 0f ? (limit - VipMembers) * RoomRules.vipJoinRate * (0.5f + mood) : VipMembers * RoomRules.vipJoinRate * Math.Max(-1f, mood);
            int n = (int)_vipCarry;
            _vipCarry -= n;
            VipMembers = Math.Max(0, Math.Min(limit, VipMembers + n));
            if (limit == 0 || (VipMembers == limit && _vipCarry > 0f)) _vipCarry = 0f; // a full lounge still loses VIPs slowly when unhappy (KI-145)
        }

        // ---------------------------------------------------------------- TV studio

        /// <summary>The division the club plays in (set by the simulation): the show pays more in a higher one.</summary>
        internal int ShowDivision { get; set; }

        public int StudioPayPerDay
        {
            get
            {
                var pay = RoomRules.tvPayByDivision;
                if (pay == null || pay.Length == 0) return 0;
                float share = StudioShare;
                return share <= 0f ? 0 : UnityEngine.Mathf.RoundToInt(pay[Math.Max(0, Math.Min(pay.Length - 1, ShowDivision))] * share);
            }
        }
    }
}
