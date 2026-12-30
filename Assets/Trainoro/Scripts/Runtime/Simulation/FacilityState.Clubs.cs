using System;

namespace Trainoro.Simulation
{
    /// <summary>REGION-001: what a hall is worth and how a computer club's hall is set up.</summary>
    public sealed partial class FacilityState
    {
        /// <summary>Hall level when the club got this hall (upgrades paid after it count when selling).</summary>
        public int BoughtLevel { get; internal set; } = 1;

        /// <summary>What the player paid for level upgrades here (one under construction and paid stages included).</summary>
        public int UpgradesPaid
        {
            get
            {
                int sum = 0, top = Math.Min(Definition.levels.Count, Level + (IsUpgrading ? 1 : 0));
                for (int l = Math.Max(1, BoughtLevel); l < top; l++) sum += Math.Max(0, Definition.levels[l].upgradeCost);
                return sum + StageMoneyPaid;
            }
        }

        /// <summary>What every item, wall and door in the hall and its rooms would bring if sold one by one.</summary>
        public int ResaleValue
        {
            get
            {
                int v = 0;
                foreach (var i in AllItems()) v += i.Definition.SellValueFor(i.ColorIndex) + i.AddonSellValue;
                foreach (var lay in RoomLayouts)
                {
                    foreach (var o in lay.Openings) v += OpeningRefund(o);
                    foreach (var w in lay.Walls) v += (int)Math.Floor(w.Paid * RoomRules.refund);
                    foreach (var r in lay.Rooms) v += (int)Math.Floor(r.Area * Math.Max(0, RoomRules.floorPricePerM2) * RoomRules.refund);
                }
                return v;
            }
        }

        /// <summary>Bought back after a sale: the stages start again (as Crown Bay's do), so nobody sells the same payment twice.</summary>
        internal void ForgetStages() => _stagesPaid = 0;

        /// <summary>A computer club's hall starts at its own level.</summary>
        internal void SetClubLevel(int level)
        {
            Level = Clamp(level, 1, Definition.MaxLevel);
            UpgradeDaysLeft = 0;
            _stagesPaid = 0;
        }

        /// <summary>Opens the furnished hall: rooms finished, members of all types, fair prices.</summary>
        internal void OpenAsClub(float full, float competitive, float happiness)
        {
            foreach (var lay in RoomLayouts)
                for (int d = 0; d < 200; d++)
                {
                    bool busy = false;
                    foreach (var r in lay.Rooms) if (!r.IsBuilt) busy = true;
                    foreach (var w in lay.Walls) if (!w.IsBuilt) busy = true;
                    if (!busy) break;
                    lay.AdvanceDay();
                }
            int members = Clamp((int)Math.Round(Capacity * full), 0, AdmissionLimit);
            int comp = (int)Math.Round(members * competitive), casual = (int)Math.Round(members * 0.25f);
            VipMembers = UnityEngine.Mathf.RoundToInt(VipLimit * UnityEngine.Mathf.Clamp01(full)); // Crown Bay
            _mix[0] = casual; _mix[2] = Math.Min(comp, members - casual); _mix[1] = members - _mix[0] - _mix[2];
            MemberHappiness = VisitorHappiness = _typeHappiness[0] = _typeHappiness[2] = happiness;
            MemberFee = FairMemberFee;
            VisitPrice = FairVisitPrice;
            Changed?.Invoke();
        }
    }
}
