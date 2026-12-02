using System;
using System.Collections.Generic;
using UnityEngine;

namespace Trainoro.Simulation
{
    /// <summary>One sponsor tier (SPON-001): who offers, what they pay and for how long.</summary>
    [Serializable]
    public class SponsorTier
    {
        public string title = "Local";
        [Tooltip("Reputation needed for offers from this tier; contracts keep it as their minimum.")]
        public int minReputation = 10;
        public int minPay = 30, maxPay = 60;
        [Tooltip("Signing bonus = this many days of pay.")]
        public int signingBonusDays = 5;
        public int contractDays = 60;
        [Tooltip("Sponsor slots the club has once its reputation reaches this tier.")]
        public int slots = 1;
    }

    /// <summary>Tunable sponsor rules (SPON-001, Feature_Sponsors.md). Lives on <see cref="ClubSettings"/>.</summary>
    [Serializable]
    public class SponsorSettings
    {
        public SponsorTier[] tiers =
        {
            new SponsorTier { title = "Local", minReputation = 10, minPay = 30, maxPay = 60, signingBonusDays = 5, contractDays = 60, slots = 1 },
            new SponsorTier { title = "Regional", minReputation = 25, minPay = 80, maxPay = 140, signingBonusDays = 5, contractDays = 90, slots = 2 },
            new SponsorTier { title = "National", minReputation = 45, minPay = 200, maxPay = 320, signingBonusDays = 7, contractDays = 120, slots = 3 },
            new SponsorTier { title = "International", minReputation = 70, minPay = 400, maxPay = 600, signingBonusDays = 10, contractDays = 120, slots = 3 },
        };
        [Tooltip("New offers at each weekly candidate refresh.")]
        public int offersPerRefresh = 2;
        [Tooltip("Chance an offer comes from the best tier the reputation reaches (else a lower one).")]
        [Range(0f, 1f)] public float topTierChance = 0.6f;
        [Tooltip("Days of warning before a sponsor leaves when reputation is below its minimum.")]
        public int warningDays = 14;
        [Tooltip("A met bonus target pays this many days of pay once.")]
        public int targetBonusDays = 10;
        [Tooltip("Days a renewal offer stays open after a contract ends.")]
        public int renewalOfferDays = 7;

        [Header("Fictional names (never real companies)")]
        public string[] nameFirst =
        {
            "Riverside", "Harbor", "Northgate", "Maple", "Silverline", "Bluewater", "Oakridge", "Crestview", "Redwood",
            "Lakeside", "Sunfield", "Ironbridge", "Westbrook", "Greenhill", "Starling", "Brightwater",
        };
        public string[] nameSecond =
        {
            "Sports Shop", "Savings Bank", "Energy Drinks", "Table Tennis Gear", "Bakery", "Motors", "Insurance",
            "Fitness", "Pharmacy", "Electronics", "Logistics", "Coffee Roasters", "Dental Care", "Print Shop",
        };
    }

    public enum SponsorTargetKind { None = 0, Members = 1, SquadSkill = 2, Reputation = 3 }

    /// <summary>A sponsor contract, or an offer for one.</summary>
    public sealed class Sponsor
    {
        public int Id { get; internal set; }
        public string Name { get; internal set; }
        /// <summary>Index into <see cref="SponsorSettings.tiers"/>.</summary>
        public int Tier { get; internal set; }
        public int Pay { get; internal set; }
        public int ContractDays { get; internal set; }
        public int MinReputation { get; internal set; }
        /// <summary>Paid once on signing (0 for a renewal).</summary>
        public int SigningBonus { get; internal set; }
        public SponsorTargetKind TargetKind { get; internal set; }
        public int TargetValue { get; internal set; }
        public bool TargetDone { get; internal set; }
        /// <summary>Offer: an existing sponsor offering to renew.</summary>
        public bool Renewal { get; internal set; }
        /// <summary>Offer: last day it can be accepted.</summary>
        public int ExpiresDay { get; internal set; }
        /// <summary>Contract: day it was signed and day it ends.</summary>
        public int SignedDay { get; internal set; }
        public int EndDay { get; internal set; }
        /// <summary>Contract: day the sponsor leaves if reputation hasn't recovered (−1 = no warning).</summary>
        public int LeaveDay { get; internal set; } = -1;

        public bool Warned => LeaveDay >= 0;
        public int TargetBonus(SponsorSettings s) => Pay * Math.Max(0, s.targetBonusDays);
    }

    /// <summary>What a sponsor can see of the club today.</summary>
    public struct SponsorContext
    {
        public float reputation;
        public int members;
        public float bestSkill;

        public float Value(SponsorTargetKind kind) =>
            kind == SponsorTargetKind.Members ? members : kind == SponsorTargetKind.SquadSkill ? bestSkill : kind == SponsorTargetKind.Reputation ? reputation : 0f;
    }

    /// <summary>
    /// Sponsor offers and contracts (SPON-001). Plain C#, deterministic with the club's RNG; owned by <see cref="Club"/>.
    /// Offers come weekly from the tiers the reputation reaches; contracts pay daily, warn and leave when reputation
    /// stays below their minimum, pay a one-off bonus when their target is met, and offer renewal when they end.
    /// </summary>
    public sealed class SponsorBook
    {
        public SponsorSettings Settings { get; }
        public IReadOnlyList<Sponsor> Active => _active;
        public IReadOnlyList<Sponsor> Offers => _offers;

        /// <summary>A contract was signed (sponsor, money paid on signing).</summary>
        public event Action<Sponsor, int> Signed;
        /// <summary>Reputation fell below a sponsor's minimum: it leaves on <see cref="Sponsor.LeaveDay"/>.</summary>
        public event Action<Sponsor> Warned;
        /// <summary>Reputation recovered in time: the warning is lifted.</summary>
        public event Action<Sponsor> Recovered;
        /// <summary>A warned sponsor left.</summary>
        public event Action<Sponsor> Left;
        /// <summary>A contract ran out (a renewal offer follows if the club still qualifies).</summary>
        public event Action<Sponsor, bool> Ended;
        /// <summary>A bonus target was met (sponsor, bonus paid).</summary>
        public event Action<Sponsor, int> TargetMet;

        readonly SimRandom _rng;
        readonly Func<int> _nextId;
        readonly List<Sponsor> _active = new List<Sponsor>();
        readonly List<Sponsor> _offers = new List<Sponsor>();

        public SponsorBook(SponsorSettings settings, SimRandom rng, Func<int> nextId)
        {
            Settings = settings ?? new SponsorSettings();
            _rng = rng;
            _nextId = nextId;
        }

        // ---------------------------------------------------------------- Tiers and slots

        /// <summary>Best tier index the reputation reaches (−1 = none).</summary>
        public int TopTier(float reputation)
        {
            int top = -1;
            for (int i = 0; i < Settings.tiers.Length; i++) if (reputation >= Settings.tiers[i].minReputation) top = i;
            return top;
        }

        public int Slots(float reputation)
        {
            int t = TopTier(reputation);
            return t < 0 ? 0 : Math.Max(0, Settings.tiers[t].slots);
        }

        public SponsorTier TierOf(Sponsor s) => Settings.tiers[Mathf.Clamp(s.Tier, 0, Settings.tiers.Length - 1)];

        public int DailyIncome { get { int sum = 0; foreach (var s in _active) sum += s.Pay; return sum; } }

        // ---------------------------------------------------------------- Offers

        /// <summary>Weekly: expired offers go, new ones arrive from the tiers the club's reputation reaches.</summary>
        public void RefreshOffers(int day, int expiresDay, SponsorContext club)
        {
            _offers.RemoveAll(o => !o.Renewal || o.ExpiresDay < day);
            int top = TopTier(club.reputation);
            if (top < 0) return;
            for (int i = 0; i < Math.Max(0, Settings.offersPerRefresh); i++)
            {
                int tier = top == 0 || _rng.NextFloat() < Settings.topTierChance ? top : _rng.Range(0, top);
                _offers.Add(NewOffer(tier, expiresDay, club));
            }
        }

        Sponsor NewOffer(int tier, int expiresDay, SponsorContext club)
        {
            var t = Settings.tiers[tier];
            int pay = _rng.Range(t.minPay, t.maxPay + 1);
            var s = new Sponsor
            {
                Id = _nextId(), Name = UniqueName(), Tier = tier, Pay = pay, ContractDays = Math.Max(1, t.contractDays),
                MinReputation = t.minReputation, SigningBonus = pay * Math.Max(0, t.signingBonusDays), ExpiresDay = expiresDay,
            };
            PickTarget(s, club);
            return s;
        }

        /// <summary>A target a bit beyond where the club is today: more members, a better squad player or more reputation.</summary>
        void PickTarget(Sponsor s, SponsorContext club)
        {
            switch (_rng.Range(0, 3))
            {
                case 0:
                    s.TargetKind = SponsorTargetKind.Members;
                    s.TargetValue = RoundUp(club.members + Math.Max(8, Mathf.RoundToInt(club.members * 0.25f)), 5);
                    break;
                case 1:
                    s.TargetKind = SponsorTargetKind.SquadSkill;
                    s.TargetValue = Math.Min(95, RoundUp(Mathf.FloorToInt(club.bestSkill) + 10, 5));
                    break;
                default:
                    s.TargetKind = SponsorTargetKind.Reputation;
                    s.TargetValue = Math.Min(100, RoundUp(Mathf.FloorToInt(club.reputation) + 8, 5));
                    break;
            }
            if (club.Value(s.TargetKind) >= s.TargetValue) s.TargetKind = SponsorTargetKind.None; // nothing left to chase
        }

        static int RoundUp(int v, int step) => (v + step - 1) / step * step;

        string UniqueName()
        {
            var s = Settings;
            for (int attempt = 0; attempt < 20; attempt++)
            {
                string name = $"{s.nameFirst[_rng.Range(0, s.nameFirst.Length)]} {s.nameSecond[_rng.Range(0, s.nameSecond.Length)]}";
                if (_active.Find(x => x.Name == name) == null && _offers.Find(x => x.Name == name) == null) return name;
            }
            return $"{s.nameFirst[0]} {s.nameSecond[0]} {_nextId()}";
        }

        // ---------------------------------------------------------------- Signing

        public bool CanSign(Sponsor offer, int day, float reputation, out string reason)
        {
            if (offer == null || !_offers.Contains(offer)) { reason = "Offer no longer available"; return false; }
            if (day > offer.ExpiresDay) { reason = "Offer expired"; return false; }
            if (reputation < offer.MinReputation) { reason = $"Needs reputation {offer.MinReputation}"; return false; }
            int slots = Slots(reputation);
            if (_active.Count >= slots) { reason = slots == 0 ? "No sponsor slots yet" : $"All {slots} sponsor slot{(slots == 1 ? "" : "s")} used (more with reputation)"; return false; }
            reason = null;
            return true;
        }

        public bool TrySign(int offerId, int day, float reputation, Ledger ledger, out string reason)
        {
            var o = _offers.Find(x => x.Id == offerId);
            if (!CanSign(o, day, reputation, out reason)) return false;
            _offers.Remove(o);
            o.SignedDay = day;
            o.EndDay = day + o.ContractDays;
            o.LeaveDay = -1;
            o.TargetDone = o.TargetKind == SponsorTargetKind.None;
            _active.Add(o);
            if (o.SigningBonus > 0) ledger.Add(o.SigningBonus, $"Signed sponsor {o.Name}", FinanceCategory.Sponsors);
            Signed?.Invoke(o, o.SigningBonus);
            return true;
        }

        /// <summary>Drops an offer (the player isn't interested).</summary>
        public bool Decline(int offerId) => _offers.RemoveAll(x => x.Id == offerId) > 0;

        // ---------------------------------------------------------------- Daily

        /// <summary>Daily pay, bonus targets, warnings / leaving below the minimum reputation, contract ends.</summary>
        public void AdvanceDay(int day, Ledger ledger, SponsorContext club)
        {
            _offers.RemoveAll(o => o.Renewal && o.ExpiresDay < day);
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var s = _active[i];
                ledger.Add(s.Pay, $"Sponsor {s.Name}", FinanceCategory.Sponsors);

                if (!s.TargetDone && s.TargetKind != SponsorTargetKind.None && club.Value(s.TargetKind) >= s.TargetValue)
                {
                    s.TargetDone = true;
                    int bonus = s.TargetBonus(Settings);
                    if (bonus > 0) ledger.Add(bonus, $"Sponsor bonus {s.Name}", FinanceCategory.Sponsors);
                    TargetMet?.Invoke(s, bonus);
                }

                if (club.reputation < s.MinReputation)
                {
                    if (!s.Warned) { s.LeaveDay = day + Math.Max(0, Settings.warningDays); Warned?.Invoke(s); }
                    if (day >= s.LeaveDay) { _active.RemoveAt(i); Left?.Invoke(s); continue; }
                }
                else if (s.Warned) { s.LeaveDay = -1; Recovered?.Invoke(s); }

                if (day >= s.EndDay)
                {
                    _active.RemoveAt(i);
                    bool renew = club.reputation >= s.MinReputation;
                    if (renew) _offers.Add(RenewalOffer(s, day, club));
                    Ended?.Invoke(s, renew);
                }
            }
        }

        Sponsor RenewalOffer(Sponsor old, int day, SponsorContext club)
        {
            var t = Settings.tiers[Mathf.Clamp(old.Tier, 0, Settings.tiers.Length - 1)];
            var s = new Sponsor
            {
                Id = _nextId(), Name = old.Name, Tier = old.Tier, Pay = _rng.Range(t.minPay, t.maxPay + 1), ContractDays = Math.Max(1, t.contractDays),
                MinReputation = t.minReputation, SigningBonus = 0, Renewal = true, ExpiresDay = day + Math.Max(1, Settings.renewalOfferDays),
            };
            PickTarget(s, club);
            return s;
        }

        // ---------------------------------------------------------------- Save

        internal void Save(List<SponsorSaveData> active, List<SponsorSaveData> offers)
        {
            foreach (var s in _active) active.Add(ToData(s));
            foreach (var s in _offers) offers.Add(ToData(s));
        }

        internal void Restore(List<SponsorSaveData> active, List<SponsorSaveData> offers, Action<int> trackId)
        {
            _active.Clear(); _offers.Clear();
            if (active != null) foreach (var d in active) if (d != null) { _active.Add(FromData(d)); trackId(d.id); }
            if (offers != null) foreach (var d in offers) if (d != null) { _offers.Add(FromData(d)); trackId(d.id); }
        }

        static SponsorSaveData ToData(Sponsor s) => new SponsorSaveData
        {
            id = s.Id, name = s.Name, tier = s.Tier, pay = s.Pay, contractDays = s.ContractDays, minReputation = s.MinReputation,
            signingBonus = s.SigningBonus, targetKind = (int)s.TargetKind, targetValue = s.TargetValue, targetDone = s.TargetDone,
            renewal = s.Renewal, expiresDay = s.ExpiresDay, signedDay = s.SignedDay, endDay = s.EndDay, leaveDay = s.LeaveDay,
        };

        static Sponsor FromData(SponsorSaveData d) => new Sponsor
        {
            Id = d.id, Name = string.IsNullOrEmpty(d.name) ? "Sponsor" : d.name, Tier = Math.Max(0, d.tier), Pay = Math.Max(0, d.pay),
            ContractDays = Math.Max(1, d.contractDays), MinReputation = d.minReputation, SigningBonus = Math.Max(0, d.signingBonus),
            TargetKind = (SponsorTargetKind)Mathf.Clamp(d.targetKind, 0, 3), TargetValue = d.targetValue, TargetDone = d.targetDone,
            Renewal = d.renewal, ExpiresDay = d.expiresDay, SignedDay = d.signedDay, EndDay = d.endDay, LeaveDay = d.leaveDay,
        };
    }
}
