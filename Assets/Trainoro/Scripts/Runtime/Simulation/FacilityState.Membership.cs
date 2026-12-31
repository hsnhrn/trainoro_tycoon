using System;
using UnityEngine;

namespace Trainoro.Simulation
{
    /// <summary>
    /// SYS-001 (DR-068): members come in three types: casual (pays 70 % of the fee), regular (100 %) and competitive
    /// (150 %). Each type has its own happiness, leaves by it, gets a share of the new members and moves up a type when
    /// happy. Regulars use <see cref="MemberHappiness"/>, so a hall of regulars behaves exactly as before SYS-001.
    /// </summary>
    public sealed partial class FacilityState
    {
        /// <summary>Members of each type, indexed by <see cref="MembershipType"/>.</summary>
        readonly int[] _mix = new int[Membership.Types];
        /// <summary>Casual and competitive happiness (index 1, regulars, is <see cref="MemberHappiness"/>).</summary>
        readonly float[] _typeHappiness = new float[Membership.Types];
        float _casualUpCarry, _regularUpCarry;
        // Scratch arrays: AdvanceDay allocates nothing.
        readonly float[] _w = new float[Membership.Types];
        readonly int[] _caps = new int[Membership.Types];
        readonly int[] _split = new int[Membership.Types];

        MembershipSettings MemberRules => Rules.membership ?? (Rules.membership = new MembershipSettings());

        public int MembersOf(MembershipType t) => _mix[(int)t];

        /// <summary>STORY-001: a nice (or bad) day: at once for everybody; it drifts back to what the hall offers.</summary>
        internal void NudgeHappiness(float d)
        {
            MemberHappiness = Math.Max(0f, Math.Min(100f, MemberHappiness + d));
            for (int i = 0; i < _typeHappiness.Length; i++) _typeHappiness[i] = Math.Max(0f, Math.Min(100f, _typeHappiness[i] + d));
            Changed?.Invoke();
        }

        public float HappinessOf(MembershipType t) => t == MembershipType.Regular ? MemberHappiness : _typeHappiness[(int)t];

        /// <summary>Daily fee one member of this type pays at the current base fee.</summary>
        public int FeeOf(MembershipType t) => Membership.Fee(MemberFee, t, MemberRules);

        /// <summary>Where this type's happiness is heading.</summary>
        public float TargetOf(MembershipType t) => Membership.Target(EvaluateHappiness(), t, Rules, MemberRules);

        /// <summary>What members of this type would most like changed (empty for regulars).</summary>
        public MembershipWish WishOf(MembershipType t) => Membership.Wish(EvaluateHappiness(), t, Rules);

        /// <summary>Fees all members pay in a day (Σ type count × type fee); those with no table to play on pay nothing (MAINT-011).</summary>
        public int MemberIncomePerDay
        {
            get
            {
                int sum = 0;
                for (int t = 0; t < Membership.Types; t++) sum += _mix[t] * FeeOf((MembershipType)t);
                int members = Members, out_ = ShutOut;
                return out_ <= 0 ? sum : (int)Math.Floor(sum * (double)(members - out_) / members);
            }
        }

        /// <summary>Happiness of all members, weighted by type (the regulars' happiness when there are no members).</summary>
        public float AverageMemberHappiness
        {
            get
            {
                int total = Members;
                if (total <= 0) return MemberHappiness;
                float sum = 0f;
                for (int t = 0; t < Membership.Types; t++) sum += _mix[t] * HappinessOf((MembershipType)t);
                return sum / total;
            }
        }

        /// <summary>Where <see cref="AverageMemberHappiness"/> is heading, from a breakdown already evaluated.</summary>
        public float AverageMemberTarget(in HappinessBreakdown b)
        {
            int total = Members;
            if (total <= 0) return b.memberTarget;
            var m = MemberRules;
            float sum = 0f;
            for (int t = 0; t < Membership.Types; t++) sum += _mix[t] * Membership.Target(b, (MembershipType)t, Rules, m);
            return sum / total;
        }

        /// <summary>Members who moved up a type yesterday.</summary>
        public int LastDayUpgrades { get; private set; }

        /// <summary>A type for a member seen in the hall, drawn from the hall's mix (<paramref name="roll"/> in 0–1).</summary>
        public MembershipType PickMembership(float roll)
        {
            int total = Members;
            if (total <= 0) return MembershipType.Regular;
            float at = Mathf.Clamp01(roll) * total;
            if (at < _mix[0]) return MembershipType.Casual;
            if (at < _mix[0] + _mix[1]) return MembershipType.Regular;
            return _mix[2] > 0 ? MembershipType.Competitive : MembershipType.Regular;
        }

        void SetMemberTotal(int value)
        {
            value = Math.Max(0, value);
            int total = _mix[0] + _mix[1] + _mix[2];
            if (value >= total) { _mix[(int)MembershipType.Regular] += value - total; return; }
            RemoveEvenly(total - value);
        }

        /// <summary>Removes members spread over the types by their counts (a table sold, the limit lowered).</summary>
        void RemoveEvenly(int count)
        {
            for (int t = 0; t < Membership.Types; t++) { _w[t] = _mix[t]; _caps[t] = _mix[t]; }
            Membership.Split(count, _w, _caps, _split);
            for (int t = 0; t < Membership.Types; t++) _mix[t] -= _split[t];
        }

        void DriftTypes(in HappinessBreakdown b)
        {
            var m = MemberRules;
            _typeHappiness[0] = Happiness.Drift(_typeHappiness[0], Membership.Target(b, MembershipType.Casual, Rules, m), Rules);
            _typeHappiness[2] = Happiness.Drift(_typeHappiness[2], Membership.Target(b, MembershipType.Competitive, Rules, m), Rules);
            _typeHappiness[1] = MemberHappiness;
        }

        /// <summary>Each type leaves by its own happiness (regulars exactly as the hall did before SYS-001).</summary>
        int TypeLeaves()
        {
            int left = 0;
            for (int t = 0; t < Membership.Types; t++)
            {
                if (_mix[t] <= 0) continue;
                int n = Math.Min(_mix[t], Happiness.Leaves(_mix[t], HappinessOf((MembershipType)t), Rules));
                _mix[t] -= n;
                left += n;
            }
            return left;
        }

        /// <summary>Expected members lost to an overpriced fee today: casual players compare prices most.</summary>
        float WeightedPriceChurn(float share)
        {
            if (share <= 0f) return 0f;
            var m = MemberRules;
            float sum = 0f;
            for (int t = 0; t < Membership.Types; t++) sum += _mix[t] * share * Membership.PriceChurnWeight((MembershipType)t, m);
            return sum;
        }

        void RemovePriceChurn(int count)
        {
            if (count <= 0) return;
            var m = MemberRules;
            for (int t = 0; t < Membership.Types; t++)
            {
                _w[t] = _mix[t] * Math.Max(0f, Membership.PriceChurnWeight((MembershipType)t, m));
                _caps[t] = _mix[t];
            }
            Membership.Split(count, _w, _caps, _split);
            for (int t = 0; t < Membership.Types; t++) _mix[t] -= _split[t];
        }

        /// <summary>New members split by the type shares, each scaled by how happy that type is here.</summary>
        void AddJoins(int count)
        {
            if (count <= 0) return;
            var m = MemberRules;
            for (int t = 0; t < Membership.Types; t++)
                _w[t] = Membership.JoinShare((MembershipType)t, m) * JoinAppeal(HappinessOf((MembershipType)t));
            Membership.Split(count, _w, null, _split);
            for (int t = 0; t < Membership.Types; t++) _mix[t] += _split[t];
        }

        /// <summary>0.1 (miserable) … 1 (70) … 1.6 (100): how strongly a type's happiness draws newcomers of that type.</summary>
        internal static float JoinAppeal(float happiness) => Mathf.Clamp((happiness - 20f) / 50f, 0.1f, 1.6f);

        /// <summary>Happy casual members become regulars; happy regulars turn competitive when there is a club coach.</summary>
        int Upgrade(in HappinessBreakdown b)
        {
            var m = MemberRules;
            int moved = 0;
            if (_mix[0] > 0 && _typeHappiness[0] >= m.upgradeHappiness)
            {
                _casualUpCarry += _mix[0] * Math.Max(0f, m.casualUpgradeRate);
                int n = Math.Min(_mix[0], (int)Math.Floor(_casualUpCarry));
                _casualUpCarry -= n;
                _mix[0] -= n; _mix[1] += n; moved += n;
            }
            else _casualUpCarry = 0f;
            if (_mix[1] > 0 && MemberHappiness >= m.upgradeHappiness && b.coaching > 0f)
            {
                _regularUpCarry += _mix[1] * Math.Max(0f, m.regularUpgradeRate);
                int n = Math.Min(_mix[1], (int)Math.Floor(_regularUpCarry));
                _regularUpCarry -= n;
                _mix[1] -= n; _mix[2] += n; moved += n;
            }
            else _regularUpCarry = 0f;
            return moved;
        }

        void RestoreMix(FacilitySaveData data)
        {
            int total = Members;
            int casual = Math.Min(total, Math.Max(0, data.casualMembers));
            int competitive = Math.Min(total - casual, Math.Max(0, data.competitiveMembers));
            _mix[0] = casual; _mix[2] = competitive; _mix[1] = total - casual - competitive;
            _typeHappiness[0] = data.casualHappiness >= 0f ? Math.Min(100f, data.casualHappiness) : MemberHappiness;
            _typeHappiness[2] = data.competitiveHappiness >= 0f ? Math.Min(100f, data.competitiveHappiness) : MemberHappiness;
            _typeHappiness[1] = MemberHappiness;
        }

        /// <summary>Test hook: sets the member mix directly.</summary>
        internal void SetMixForTest(int casual, int regular, int competitive)
        {
            _mix[0] = Math.Max(0, casual); _mix[1] = Math.Max(0, regular); _mix[2] = Math.Max(0, competitive);
        }

        /// <summary>Test hook: sets one type's happiness.</summary>
        internal void SetTypeHappinessForTest(MembershipType t, float happiness)
        {
            if (t == MembershipType.Regular) MemberHappiness = happiness;
            else _typeHappiness[(int)t] = happiness;
        }
    }
}
