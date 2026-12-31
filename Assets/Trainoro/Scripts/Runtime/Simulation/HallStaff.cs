using System;
using System.Collections.Generic;
using UnityEngine;

namespace Trainoro.Simulation
{
    /// <summary>SYS-002: the hall staff jobs.</summary>
    public enum StaffJob { Reception = 0, Cleaner = 1, Cafe = 2, Physio = 3, Maintenance = 4 } // MAINT-007: maintenance hired like the others

    /// <summary>SYS-002: one hired (or candidate) staff member: a named person with 1–5 stars, working in one hall.</summary>
    public sealed class StaffMember
    {
        public int Id { get; internal set; }
        public string Name { get; internal set; }
        public StaffJob Job { get; internal set; }
        /// <summary>1–5.</summary>
        public int Stars { get; internal set; }
        public int Wage { get; internal set; }
        public int HiredDay { get; internal set; }
        /// <summary>The hall they work in (null for a candidate).</summary>
        public string HallId { get; internal set; }
    }

    /// <summary>Wage, limit and room of one staff job.</summary>
    [Serializable]
    public class StaffJobSettings
    {
        public string title;
        [TextArea] public string description;
        public int baseWage = 10, wagePerStar = 5;
        [Tooltip("Most of this job in one hall.")]
        public int maxPerHall = 2;
        public int WageFor(int stars) => baseWage + wagePerStar * stars;
    }

    /// <summary>SYS-002: hall staff rules. With nobody hired every effect is neutral (the game plays as before).</summary>
    [Serializable]
    public class StaffSettings
    {
        public StaffJobSettings reception = new StaffJobSettings
        {
            title = "Receptionist", description = "Works the reception desk: more visitors come, and more of them join.",
            baseWage = 14, wagePerStar = 6, maxPerHall = 2,
        };
        public StaffJobSettings cleaner = new StaffJobSettings
        {
            title = "Cleaner", description = "Keeps the hall clean: happier members (a busy hall needs more cleaning).",
            baseWage = 10, wagePerStar = 5, maxPerHall = 4,
        };
        public StaffJobSettings cafe = new StaffJobSettings
        {
            title = "Café staff", description = "Serves at the café counter: more café guests and income.",
            baseWage = 12, wagePerStar = 5, maxPerHall = 2,
        };
        public StaffJobSettings physio = new StaffJobSettings
        {
            title = "Physio", description = "Treats squad players in the physio room: faster training and a bigger league-match bonus.",
            baseWage = 20, wagePerStar = 10, maxPerHall = 2,
        };
        public StaffJobSettings maintenance = new StaffJobSettings
        {
            title = "Maintenance", description = "Repairs worn and broken tables and furniture anywhere in the hall; time left over goes into overhauls that keep old items in working order.",
            baseWage = 21, wagePerStar = 8, maxPerHall = 5,
        };
        [Tooltip("MAINT-011: condition points every maintenance worker repairs a day, whatever their stars…")]
        public float repairPerWorker = 8f;
        [Tooltip("MAINT-007: …and this many more per star (1 star: 12, 5 stars: 28).")]
        public float repairPerStar = 4f;
        [Tooltip("Candidates on the market per job (new ones with the coaches, every candidateRefreshDays).")]
        public int candidatesPerJob = 2;
        [Tooltip("Signing fee / severance in days of wage.")]
        public int signingDays = 3, severanceDays = 2;

        [Header("Effects per star (summed over the job's staff in the hall), each capped")]
        [Tooltip("Visitors × (1 + this per star) with a working reception…")]
        public float receptionVisitorsPerStar = 0.04f;
        public float receptionVisitorsMax = 0.30f;
        [Tooltip("New members × (1 + this per star) with a working reception…")]
        public float receptionJoinPerStar = 0.03f;
        public float receptionJoinMax = 0.25f;
        [Tooltip("Café guests × (1 + this per star) with a working café…")]
        public float cafeGuestsPerStar = 0.08f;
        public float cafeGuestsMax = 0.60f;
        [Tooltip("Hall visits (members + visitors) a day one cleaner star keeps clean.")]
        public float visitsCleanedPerStar = 12f;
        [Tooltip("Member-target points when the cleaning covers every visit (less when it covers fewer).")]
        public float cleanHallHappiness = 6f;
        [Tooltip("Squad training gain × (1 + this per star) with a physio in a working physio room…")]
        public float physioGainPerStar = 0.03f;
        public float physioGainMax = 0.20f;
        [Tooltip("The physio room's league-match bonus × (1 + this per star)…")]
        public float physioMatchPerStar = 0.15f;
        public float physioMatchMax = 0.75f;
        [Tooltip("STAFF-003: every staff effect of a hall × (1 + this) while the hall has a working staff room.")]
        public float staffRoomBoost = 0.10f;

        [Tooltip("STAFF-004: and × (1 + this) more while that staff room has a staff kitchen.")]
        public float staffKitchenBoost = 0.05f;

        /// <summary>STAFF-003: the multiplier on a hall's staff effects (with / without a working staff room, STAFF-004 its kitchen).</summary>
        public float RoomBoost(bool staffRoom, bool kitchen = false) =>
            staffRoom ? 1f + Mathf.Max(0f, staffRoomBoost) + (kitchen ? Mathf.Max(0f, staffKitchenBoost) : 0f) : 1f;

        /// <summary>STAFF-004: the multiplier for this hall (its best working staff room).</summary>
        public float RoomBoost(FacilityState hall) => RoomBoost(hall != null && hall.HasWorkingRoom(RoomType.StaffRoom), StaffKitchen(hall));

        /// <summary>STAFF-004: a working staff room of this hall has a staff kitchen.</summary>
        public static bool StaffKitchen(FacilityState hall)
        {
            if (hall == null) return false;
            foreach (var l in hall.RoomLayouts)
                foreach (var r in l.Rooms)
                    if (r.HasPurpose && r.Purpose == RoomType.StaffRoom && r.Has(RoomRole.Kitchenette) && l.Status(r).Works) return true;
            return false;
        }

        public StaffJobSettings Job(StaffJob j) =>
            j == StaffJob.Reception ? reception : j == StaffJob.Cleaner ? cleaner : j == StaffJob.Cafe ? cafe
            : j == StaffJob.Maintenance ? (maintenance ?? (maintenance = new StaffJobSettings { title = "Maintenance", baseWage = 21, wagePerStar = 8, maxPerHall = 5 })) : physio;

        /// <summary>MAINT-007 / MAINT-011: condition points this many maintenance workers (their stars summed) repair a day.</summary>
        public float RepairPerDay(int workers, int stars) =>
            workers <= 0 ? 0f : Mathf.Max(0f, repairPerWorker) * workers + Mathf.Max(0f, repairPerStar) * Mathf.Max(0, stars);

        /// <summary>The room a job needs in its hall (null: none, the cleaner works everywhere).</summary>
        public static RoomType? RoomFor(StaffJob j) =>
            j == StaffJob.Reception ? RoomType.Reception : j == StaffJob.Cafe ? RoomType.Cafe : j == StaffJob.Physio ? RoomType.Physio : (RoomType?)null;

        public static string RoomName(RoomType r) => r == RoomType.Reception ? "reception" : r == RoomType.Cafe ? "café" : r == RoomType.Physio ? "physio room" : r.ToString().ToLowerInvariant();

        public float ReceptionVisitorBonus(int stars) => Mathf.Min(receptionVisitorsMax, receptionVisitorsPerStar * stars);
        public float ReceptionJoinBonus(int stars) => Mathf.Min(receptionJoinMax, receptionJoinPerStar * stars);
        public float CafeGuestBonus(int stars) => Mathf.Min(cafeGuestsMax, cafeGuestsPerStar * stars);
        public float PhysioGainBonus(int stars) => Mathf.Min(physioGainMax, physioGainPerStar * stars);
        public float PhysioMatchBonus(int stars) => Mathf.Min(physioMatchMax, physioMatchPerStar * stars);

        /// <summary>Share of the day's visits the cleaners keep up with (0 with no cleaners, 1 when they keep up).</summary>
        public float CleanCover(int stars, int visits) =>
            stars <= 0 ? 0f : visits <= 0 ? 1f : Mathf.Clamp01(stars * visitsCleanedPerStar / visits);

        /// <summary>Member-target points for a clean hall.</summary>
        public float CleanHappiness(int stars, int visits) => cleanHallHappiness * CleanCover(stars, visits);
    }

    /// <summary>SYS-002: the club's hall staff and the candidates on the market. Owned by <see cref="Club"/>.</summary>
    public sealed class HallStaff
    {
        readonly List<StaffMember> _staff = new List<StaffMember>();
        readonly List<StaffMember> _candidates = new List<StaffMember>();
        public IReadOnlyList<StaffMember> All => _staff;
        public IReadOnlyList<StaffMember> Candidates => _candidates;

        /// <summary>Hired staff of <paramref name="job"/> in a hall.</summary>
        public int Count(string hallId, StaffJob job)
        {
            int n = 0;
            foreach (var s in _staff) if (s.Job == job && s.HallId == hallId) n++;
            return n;
        }

        /// <summary>Stars of <paramref name="job"/>'s staff in a hall, summed.</summary>
        public int Stars(string hallId, StaffJob job)
        {
            int n = 0;
            foreach (var s in _staff) if (s.Job == job && s.HallId == hallId) n += s.Stars;
            return n;
        }

        public int DailyWages
        {
            get { int w = 0; foreach (var s in _staff) w += s.Wage; return w; }
        }

        /// <summary>KI-181: each hall-staff job has one figure (CHAR-008), so its people get names that fit it; older saves are
        /// put right when loaded. Null: the job has figures of both.</summary>
        public static bool? FigureFemale(StaffJob job)
        {
            switch (job)
            {
                case StaffJob.Reception: case StaffJob.Physio: return true;
                case StaffJob.Cleaner: case StaffJob.Cafe: return false;
                default: return null;
            }
        }

        internal void Refresh(StaffSettings s, SimRandom rng, int maxStars, Func<int> nextId)
        {
            _candidates.Clear();
            foreach (StaffJob job in Enum.GetValues(typeof(StaffJob)))
                for (int i = 0; i < Math.Max(0, s.candidatesPerJob); i++)
                {
                    int stars = rng.Range(Math.Max(1, maxStars - 2), maxStars + 1);
                    _candidates.Add(new StaffMember { Id = nextId(), Name = NameGenerator.Fit(NameGenerator.Next(rng), FigureFemale(job)), Job = job, Stars = stars, Wage = s.Job(job).WageFor(stars) });
                }
        }

        internal bool Hire(int candidateId, string hallId, int day, StaffMember c)
        {
            if (c == null || !_candidates.Remove(c)) return false;
            c.HallId = hallId; c.HiredDay = day;
            _staff.Add(c);
            return true;
        }

        /// <summary>MAINT-007: an older save's maintenance workers (a count per hall) become named staff, 3 stars each.</summary>
        internal void AddMigrated(StaffMember m) => _staff.Add(m);

        internal StaffMember Find(int id) => _staff.Find(x => x.Id == id);
        internal StaffMember FindCandidate(int id) => _candidates.Find(x => x.Id == id);
        internal bool Remove(StaffMember s) => _staff.Remove(s);

        /// <summary>A hall was sold or closed: its staff leave (no severance).</summary>
        internal void RemoveHall(string hallId) => _staff.RemoveAll(s => s.HallId == hallId);

        internal void Save(List<StaffSaveData> staff, List<StaffSaveData> candidates)
        {
            foreach (var s in _staff) staff.Add(SaveOne(s));
            foreach (var s in _candidates) candidates.Add(SaveOne(s));
        }

        internal void Restore(List<StaffSaveData> staff, List<StaffSaveData> candidates, Action<int> track)
        {
            _staff.Clear(); _candidates.Clear();
            if (staff != null) foreach (var d in staff) if (d != null) { _staff.Add(LoadOne(d)); track(d.id); }
            if (candidates != null) foreach (var d in candidates) if (d != null) { _candidates.Add(LoadOne(d)); track(d.id); }
        }

        static StaffSaveData SaveOne(StaffMember s) => new StaffSaveData
        { id = s.Id, name = s.Name, job = (int)s.Job, stars = s.Stars, wage = s.Wage, hiredDay = s.HiredDay, hallId = s.HallId ?? "" };

        static StaffMember LoadOne(StaffSaveData d) => new StaffMember
        {
            Id = d.id, Name = NameGenerator.Fit(d.name ?? "Staff", FigureFemale((StaffJob)Mathf.Clamp(d.job, 0, 4))), Job = (StaffJob)Mathf.Clamp(d.job, 0, 4), Stars = Mathf.Clamp(d.stars, 1, 5),
            Wage = Math.Max(0, d.wage), HiredDay = d.hiredDay, HallId = string.IsNullOrEmpty(d.hallId) ? null : d.hallId,
        };
    }

    [Serializable]
    public class StaffSaveData
    {
        public int id, job, stars, wage, hiredDay;
        public string name, hallId;
    }
}
