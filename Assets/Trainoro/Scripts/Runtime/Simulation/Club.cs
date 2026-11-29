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
    }

    /// <summary>How the club (reputation, coaches) changes a facility's numbers. All neutral by default.</summary>
    public struct ClubEffects
    {
        public float joinMultiplier, visitorMultiplier, priceMultiplier;
        /// <summary>Points added to the member happiness target by club coaches.</summary>
        public float coachingBonus;

        public static ClubEffects Neutral => new ClubEffects { joinMultiplier = 1f, visitorMultiplier = 1f, priceMultiplier = 1f };

        public bool SameAs(ClubEffects o) =>
            Mathf.Approximately(joinMultiplier, o.joinMultiplier) && Mathf.Approximately(visitorMultiplier, o.visitorMultiplier) &&
            Mathf.Approximately(priceMultiplier, o.priceMultiplier) && Mathf.Approximately(coachingBonus, o.coachingBonus);
    }

    /// <summary>Points behind the reputation target, for the UI and tests.</summary>
    public struct ReputationBreakdown
    {
        public float hallLevel, size, mood, squad, coaches;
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
        public float Reputation { get; private set; }
        public ReputationBreakdown LastReputation { get; private set; }
        public IReadOnlyList<Coach> Coaches => _coaches;
        public IReadOnlyList<ClubPlayer> Players => _players;
        public IReadOnlyList<Coach> CoachCandidates => _coachCandidates;
        public IReadOnlyList<ClubPlayer> PlayerCandidates => _playerCandidates;
        /// <summary>Day on which the candidate pools are next replaced.</summary>
        public int NextRefreshDay { get; private set; }
        /// <summary>Index of the current tutorial goal (= number of goals completed).</summary>
        public int GoalIndex { get; internal set; }

        /// <summary>Raised on hire, dismissal, signing, release, candidate refresh and after each day.</summary>
        public event Action Changed;
        /// <summary>A contract was renegotiated: (name, old wage, new wage).</summary>
        public event Action<string, int, int> ContractRenewed;

        readonly List<Coach> _coaches = new List<Coach>();
        readonly List<ClubPlayer> _players = new List<ClubPlayer>();
        readonly List<Coach> _coachCandidates = new List<Coach>();
        readonly List<ClubPlayer> _playerCandidates = new List<ClubPlayer>();
        int _nextId = 1;

        public Club(ClubSettings settings, uint seed)
        {
            Settings = settings ?? new ClubSettings();
            Rng = new SimRandom(seed);
        }

        public CoachRoleSettings Role(CoachRole role) => role == CoachRole.Performance ? Settings.performanceCoach : Settings.clubCoach;

        // ---------------------------------------------------------------- Reputation

        public static string ReputationTitle(float r) =>
            r < 10f ? "Unknown" : r < 25f ? "Local" : r < 45f ? "Regional" : r < 70f ? "National" : "International";

        public ReputationBreakdown EvaluateReputation(FacilityState hall)
        {
            var s = Settings;
            var b = new ReputationBreakdown();
            if (hall != null)
            {
                b.hallLevel = s.pointsPerHallLevel * hall.Level;
                float size = Mathf.Clamp01(hall.Members / (float)Math.Max(1, s.membersForFullSize));
                b.size = s.maxSizePoints * size;
                b.mood = s.maxMoodPoints * size * Mathf.Clamp((hall.MemberHappiness - 50f) / 50f, -1f, 1f);
                float overflowPct = hall.Capacity > 0 ? hall.Overflow * 100f / hall.Capacity : 0f;
                b.crowding = -s.reputationPerOverflowPct * Mathf.Max(0f, overflowPct - s.reputationFreeOverflow * 100f);
            }
            b.squad = s.pointsPerSquadSkill * BestSquadAverage();
            int stars = 0;
            foreach (var c in _coaches) stars += c.Stars;
            b.coaches = Mathf.Min(s.maxCoachPoints, stars * s.pointsPerCoachStar);
            b.target = Mathf.Clamp(b.hallLevel + b.size + b.mood + b.squad + b.coaches + b.crowding, 0f, 100f);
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
        public float CoachingBonus(int members)
        {
            var clubCoaches = new List<Coach>();
            foreach (var c in _coaches) if (c.Role == CoachRole.Club) clubCoaches.Add(c);
            if (clubCoaches.Count == 0) return 0f;
            clubCoaches.Sort((a, b) => b.Stars.CompareTo(a.Stars));
            float max = Settings.maxCoachingBonus;
            if (members <= 0) return clubCoaches[0].Stars / 5f * max;
            int remaining = members;
            float covered = 0f;
            foreach (var c in clubCoaches)
            {
                int n = Math.Min(remaining, Math.Max(1, Settings.clubCoach.capacity));
                covered += n * c.Stars / 5f;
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
                if (day >= c.ContractEndDay) Renew(c.Name, c.Wage, MarketWage(c), w => c.Wage = w, () => c.ContractEndDay = day + Math.Max(1, Settings.contractDays));
            foreach (var p in _players)
                if (day >= p.ContractEndDay) Renew(p.Name, p.Wage, MarketWage(p), w => p.Wage = w, () => p.ContractEndDay = day + Math.Max(1, Settings.contractDays));
        }

        void Renew(string name, int oldWage, int newWage, Action<int> setWage, Action extend)
        {
            setWage(newWage);
            extend();
            if (newWage != oldWage) ContractRenewed?.Invoke(name, oldWage, newWage);
        }

        // ---------------------------------------------------------------- Coaches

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
                return w;
            }
        }

        public bool CanHire(Coach candidate, int hallLevel, Ledger ledger, out string reason)
        {
            if (candidate == null || !_coachCandidates.Contains(candidate)) { reason = "No longer available"; return false; }
            var role = Role(candidate.Role);
            if (hallLevel < role.minHallLevel) { reason = $"Requires hall level {role.minHallLevel}"; return false; }
            if (_coaches.Count >= CoachSlots(hallLevel)) { reason = $"All {CoachSlots(hallLevel)} coach slots used (upgrade the hall)"; return false; }
            int fee = CoachSigningFee(candidate);
            if (ledger == null || !ledger.CanAfford(fee)) { reason = $"Need ${fee - (ledger?.Money ?? 0):N0} more"; return false; }
            reason = null;
            return true;
        }

        public bool TryHire(int candidateId, int hallLevel, int day, Ledger ledger, out string reason)
        {
            var c = _coachCandidates.Find(x => x.Id == candidateId);
            if (!CanHire(c, hallLevel, ledger, out reason)) return false;
            if (!ledger.TrySpend(CoachSigningFee(c), $"Signed coach {c.Name}", FinanceCategory.Signings)) { reason = "Not enough money"; return false; }
            _coachCandidates.Remove(c);
            c.HiredDay = day;
            c.ContractEndDay = day + Math.Max(1, Settings.contractDays);
            _coaches.Add(c);
            AssignTraining();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Lets a coach go for the severance pay. Refused if the club can't pay it.</summary>
        public bool TryDismiss(int coachId, Ledger ledger, out string reason)
        {
            var c = _coaches.Find(x => x.Id == coachId);
            if (c == null) { reason = "Unknown coach"; return false; }
            int pay = CoachSeverance(c);
            if (!ledger.TrySpend(pay, $"Severance for {c.Name}", FinanceCategory.Signings)) { reason = $"Severance ${pay:N0}: need ${pay - ledger.Money:N0} more"; return false; }
            _coaches.Remove(c);
            AssignTraining();
            reason = null;
            Changed?.Invoke();
            return true;
        }

        // ---------------------------------------------------------------- Squad

        public int PlayerSigningFee(ClubPlayer p) => p.Wage * Settings.playerSigningDays;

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

        /// <summary>Releases a squad player (free; contracts are day to day).</summary>
        public bool TryRelease(int playerId)
        {
            var p = _players.Find(x => x.Id == playerId);
            if (p == null) return false;
            _players.Remove(p);
            AssignTraining();
            Changed?.Invoke();
            return true;
        }

        /// <summary>Performance coaches (best first) take squad players in signing order up to their capacity.</summary>
        void AssignTraining()
        {
            var perf = new List<Coach>();
            foreach (var c in _coaches) if (c.Role == CoachRole.Performance) perf.Add(c);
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
            return c != null ? Settings.coachFactorBase + Settings.coachFactorPerStar * c.Stars : Settings.selfTrainingFactor;
        }

        /// <summary>Expected skill gain for one day of training in a hall of <paramref name="hallQuality"/>.</summary>
        public float DailyGain(ClubPlayer p, float hallQuality)
        {
            var s = Settings;
            float gap = Mathf.Clamp01((p.Potential - p.Skill) / Mathf.Max(1f, s.potentialSlowdown));
            float age = p.Age <= 17 ? 1.3f : p.Age <= 23 ? 1f : p.Age <= 28 ? 0.8f : 0.6f;
            return s.baseSkillGain * Mathf.Max(0f, hallQuality) * TrainingFactor(p) * gap * age;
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
            for (int i = 0; i < s.playerCandidates; i++) _playerCandidates.Add(NewPlayer());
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
            return p;
        }

        // ---------------------------------------------------------------- Daily tick

        /// <summary>Wages, training, reputation drift and (weekly) new candidates.</summary>
        internal void AdvanceDay(int day, Ledger ledger, FacilityState hall)
        {
            RenewContracts(day);
            int coachWages = 0, playerWages = 0;
            foreach (var c in _coaches) coachWages += c.Wage;
            foreach (var p in _players) playerWages += p.Wage;
            if (coachWages != 0) ledger.Add(-coachWages, "Coach wages", FinanceCategory.Wages);
            if (playerWages != 0) ledger.Add(-playerWages, "Player wages", FinanceCategory.Wages);

            AssignTraining();
            float quality = hall != null ? hall.TrainingQuality : 1f;
            foreach (var p in _players)
            {
                float before = p.Skill;
                p.Skill = Mathf.Min(p.Potential, p.Skill + DailyGain(p, quality));
                p.LastGain = p.Skill - before;
            }

            var b = EvaluateReputation(hall);
            Reputation = Mathf.Clamp(Reputation + (b.target - Reputation) * Settings.reputationDrift, 0f, 100f);
            LastReputation = b;

            if (day >= NextRefreshDay) RefreshCandidates(day);
            Changed?.Invoke();
        }

        // ---------------------------------------------------------------- Save / load

        internal ClubSaveData ToSaveData()
        {
            var d = new ClubSaveData
            {
                reputation = Reputation,
                rngState = Rng.State,
                nextId = _nextId,
                nextRefreshDay = NextRefreshDay,
                goalIndex = GoalIndex,
            };
            foreach (var c in _coaches) d.coaches.Add(Save(c));
            foreach (var c in _coachCandidates) d.coachCandidates.Add(Save(c));
            foreach (var p in _players) d.players.Add(Save(p));
            foreach (var p in _playerCandidates) d.playerCandidates.Add(Save(p));
            return d;
        }

        internal void Restore(ClubSaveData d, int day, FacilityState hall)
        {
            _coaches.Clear(); _coachCandidates.Clear(); _players.Clear(); _playerCandidates.Clear();
            Reputation = Mathf.Clamp(d.reputation, 0f, 100f);
            Rng.Restore(d.rngState);
            GoalIndex = Math.Max(0, d.goalIndex);
            int maxId = 0;
            void Track(int id) { if (id > maxId) maxId = id; }
            if (d.coaches != null) foreach (var c in d.coaches) if (c != null) { _coaches.Add(Load(c)); Track(c.id); }
            if (d.coachCandidates != null) foreach (var c in d.coachCandidates) if (c != null) { _coachCandidates.Add(Load(c)); Track(c.id); }
            if (d.players != null) foreach (var p in d.players) if (p != null) { _players.Add(Load(p)); Track(p.id); }
            if (d.playerCandidates != null) foreach (var p in d.playerCandidates) if (p != null) { _playerCandidates.Add(Load(p)); Track(p.id); }
            _nextId = Math.Max(d.nextId, maxId + 1);
            NextRefreshDay = d.nextRefreshDay;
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
            LastReputation = EvaluateReputation(hall);
            RefreshCandidates(day);
        }

        static CoachSaveData Save(Coach c) => new CoachSaveData { id = c.Id, name = c.Name, role = (int)c.Role, stars = c.Stars, wage = c.Wage, hiredDay = c.HiredDay, contractEndDay = c.ContractEndDay };
        static Coach Load(CoachSaveData c) => new Coach
        {
            Id = c.id, Name = c.name ?? "Coach", Role = c.role == 1 ? CoachRole.Performance : CoachRole.Club,
            Stars = Mathf.Clamp(c.stars, 1, 5), Wage = Math.Max(0, c.wage), HiredDay = c.hiredDay, ContractEndDay = c.contractEndDay,
        };
        static PlayerSaveData Save(ClubPlayer p) => new PlayerSaveData { id = p.Id, name = p.Name, age = p.Age, skill = p.Skill, potential = p.Potential, wage = p.Wage, signedDay = p.SignedDay, lastGain = p.LastGain, contractEndDay = p.ContractEndDay };
        static ClubPlayer Load(PlayerSaveData p) => new ClubPlayer
        {
            Id = p.id, Name = p.name ?? "Player", Age = Mathf.Clamp(p.age, 8, 60), Potential = Mathf.Clamp(p.potential, 1, 100),
            Skill = Mathf.Clamp(p.skill, 0f, Mathf.Clamp(p.potential, 1, 100)), Wage = Math.Max(0, p.wage), SignedDay = p.signedDay, LastGain = p.lastGain, ContractEndDay = p.contractEndDay,
        };
    }
}
