using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEngine;
using UnityEngine.AI;

namespace Trainoro
{
    /// <summary>
    /// SYS-002 part 3 / CHAR-008: the shown hall's hired hall staff, seen at work. The receptionist works at the reception
    /// desk, the café staff behind the café counter and the physio beside a treatment bed (CHAR-008 work loops, at the
    /// furniture's "StaffWork_" markers); without a working room of their own they stroll the hall. Cleaners walk the
    /// hall floor and mop, with a mop in hand and their wheeled bucket beside them. Pure presentation: the jobs' effects
    /// are in <see cref="Club"/> / <see cref="FacilityState"/>.
    /// </summary>
    public partial class ClubLifeDirector
    {
        /// <summary>At most this many cleaners are drawn (more can be hired; they all clean).</summary>
        const int MaxCleanersShown = 2;

        internal sealed class StaffWorkSpot
        {
            public StaffJob job;
            public Vector3 approach;
            public Person.Activity activity;
            public HallStaffFigure taken;
            /// <summary>KI-122: a physio's treatment bed (the patient's place), found once.</summary>
            public VisitSpot bed;
            public bool bedFound;
            /// <summary>HR-001: a computer you can work at; you are there: nobody else.</summary>
            public bool computer, yours;
        }

        internal sealed class HallStaffFigure
        {
            public int id;
            public StaffJob job;
            public Person person;
            public StaffWorkSpot spot;
            public int version;
            public float nextJob;
            public GameObject bucket;
            /// <summary>KI-122: playing the work loop (a physio only treats while a patient lies on the bed).</summary>
            public bool working;
            /// <summary>LIFE-002: the same work loop with nobody to serve (paperwork, the coffee machine).</summary>
            public bool ownWork;
            /// <summary>STAFF-003: the staff chair / office table they are using between customers (null: none).</summary>
            public StaffIdleSpot idle;
            public float nextIdle, nextBreak, nextWish;
            public bool onBreak;
            /// <summary>STAFF-004: coffee made in the staff kitchen: now sit down for the rest of the break.</summary>
            public bool toSeat;
        }

        /// <summary>STAFF-003: a staff chair ("Seat") or office table / computer ("Desk") in a room, for the staff only.</summary>
        internal sealed class StaffIdleSpot
        {
            public string kind;
            public RoomType purpose;
            public Vector3 approach;
            public Person.Activity activity;
            public HallStaffFigure taken;
            /// <summary>HR-001: as <see cref="StaffWorkSpot.computer"/>.</summary>
            public bool computer, yours;
        }

        readonly List<StaffIdleSpot> _staffIdle = new List<StaffIdleSpot>();

        readonly List<StaffWorkSpot> _staffSpots = new List<StaffWorkSpot>();
        readonly List<HallStaffFigure> _hallStaffShown = new List<HallStaffFigure>();
        int _staffSpotsVersion;
        float _nextStaffPlan;
        GameObject _bucketPrefab;

        static bool IsStaffMarker(string name) => name.StartsWith("StaffWork_") || name.StartsWith("StaffIdle_");

        /// <summary>The room markers are being rebuilt: the staff go back to their (new) places.</summary>
        void ClearStaffSpots()
        {
            _staffSpots.Clear();
            _staffIdle.Clear();
            _staffSpotsVersion++;
        }

        /// <summary>A "StaffWork_&lt;Job&gt;_n" marker under Annex/RoomSpots (RoomsView.StaffSpot).</summary>
        void AddStaffSpot(Transform root, Transform t)
        {
            var act = t.GetComponent<ActivitySpot>();
            if (act == null) return;
            var parts = t.name.Split('_');
            bool computer = t.TryGetComponent(out ServiceSpot sv) && sv.computer;
            if (parts[0] == "StaffIdle") // STAFF-003: "StaffIdle_<Seat|Desk>_<RoomType>_n"
            {
                if (parts.Length < 3 || !System.Enum.TryParse(parts[2], out RoomType purpose) || !FirstReachableApproach(t, out var near)) return;
                _staffIdle.Add(new StaffIdleSpot
                {
                    kind = parts[1], purpose = purpose, approach = near, computer = computer,
                    activity = new Person.Activity { state = act.state, pos = root.TransformPoint(act.rootPos), rot = root.rotation * act.rootRot, prop = act.prop },
                });
                return;
            }
            if (parts.Length < 2 || !System.Enum.TryParse(parts[1], out StaffJob job)) return;
            var lp = t.localPosition;
            var stand = root.TransformPoint(new Vector3(lp.x, 0f, lp.z));
            // KI-178: a place cut off by the furniture round it: from the nearest point one can walk to.
            if (_path != null && !Reachable(stand) && _path.status == NavMeshPathStatus.PathPartial && _path.corners.Length > 0
                && Person.IsAt(_path.corners[_path.corners.Length - 1], stand, 3f)) stand = _path.corners[_path.corners.Length - 1];
            _staffSpots.Add(new StaffWorkSpot
            {
                job = job, computer = computer,
                approach = stand,
                activity = new Person.Activity { state = act.state, pos = root.TransformPoint(act.rootPos), rot = root.rotation * act.rootRot, prop = act.prop },
            });
        }

        /// <summary>Another hall is shown: its staff come fresh.</summary>
        void ResetHallStaff()
        {
            foreach (var h in _hallStaffShown) RemoveStaffFigure(h);
            _hallStaffShown.Clear();
            foreach (var s in _staffSpots) s.taken = null;
            foreach (var s in _staffIdle) s.taken = null;
        }

        void UpdateHallStaff()
        {
            foreach (var h in _hallStaffShown) UpdateBucket(h); // every frame: it follows the cleaner's spot
            if (Time.unscaledTime < _nextStaffPlan) return;
            _nextStaffPlan = Time.unscaledTime + 0.5f;
            FreeLeftDesk(false); // HR-001
            var f = _hall != null ? _hall.State : null;
            if (f == null || _sim == null) return;
            var staff = StaffHere;

            // Dismissed, moved or another hall: the figure goes.
            for (int i = _hallStaffShown.Count - 1; i >= 0; i--)
            {
                var h = _hallStaffShown[i];
                bool still = false;
                foreach (var m in staff) if (m.Id == h.id && m.HallId == f.Id) { still = true; break; }
                if (still) continue;
                RemoveStaffFigure(h);
                _hallStaffShown.RemoveAt(i);
            }

            // Newly hired: they come in through the door.
            int cleaners = 0;
            foreach (var h in _hallStaffShown) if (h.job == StaffJob.Cleaner) cleaners++;
            foreach (var m in staff)
            {
                if (m.HallId != f.Id || Shown(m.Id) || m.Job == StaffJob.Maintenance) continue; // MAINT-007: the maintenance crew shows them
                if (m.Job == StaffJob.Cleaner && cleaners >= MaxCleanersShown) continue;
                var p = CreateStaffFigure(m);
                if (p == null) continue;
                if (m.Job == StaffJob.Cleaner) cleaners++;
                _hallStaffShown.Add(new HallStaffFigure { id = m.Id, job = m.Job, person = p, version = _staffSpotsVersion, nextJob = Time.time + Random.Range(0f, 2f) });
            }

            foreach (var h in _hallStaffShown)
            {
                // The rooms were rebuilt: the old places are gone.
                if (h.version != _staffSpotsVersion)
                {
                    h.version = _staffSpotsVersion;
                    if (h.spot != null) { h.spot = null; h.person.CancelErrand(); }
                    h.idle = null; h.onBreak = false;
                }
                Wish(h);
                if (h.onBreak)
                {
                    // STAFF-003: customers came and nobody else of the job is at work: back from the break.
                    if (h.spot != null && Busy(h.job, h.spot) && !Covered(h))
                    {
                        AtSpot(h, h.spot, true);
                        h.onBreak = h.toSeat = false;
                    }
                    else if (h.toSeat && h.person.Current != Person.State.Walking) SitForBreak(h);
                    continue;
                }
                if (h.job == StaffJob.Cleaner)
                {
                    if (!Break(h)) Clean(h);
                    continue;
                }
                Attend(h);
                if (h.spot == null || h.person.Current == Person.State.Walking) continue;
                if (Busy(h.job, h.spot))
                {
                    if (h.ownWork) { h.working = true; h.ownWork = false; } // at it already
                    else if (!h.working) AtSpot(h, h.spot, true); // KI-122 / STAFF-003: a patient / guest / visitor: to work
                    continue;
                }
                if (Break(h)) continue;
                if (h.working || Time.time >= h.nextIdle) IdleTask(h); // nobody to serve: something else to do
            }
        }

        /// <summary>STAFF-003: someone to serve: a patient on the bed, a café guest, a visitor waiting in the reception.</summary>
        bool Busy(StaffJob job, StaffWorkSpot spot)
        {
            switch (job)
            {
                case StaffJob.Physio: return PatientOn(spot);
                case StaffJob.Cafe:
                    foreach (var v in _visitSpots) if (v.kind == "Cafe" && v.taken != null) return true;
                    return false;
                case StaffJob.Reception:
                    foreach (var v in _foyerSpots) if (v.taken != null) return true;
                    return false;
                default: return false;
            }
        }

        /// <summary>Another of the same job is at their work place (not on a break).</summary>
        bool Covered(HallStaffFigure h)
        {
            foreach (var o in _hallStaffShown) if (o != h && o.job == h.job && o.spot != null && !o.onBreak) return true;
            return false;
        }

        /// <summary>STAFF-003: the tidy loop at their own work place (the bed, the desk, STAFF-005: the café counter); 0 = none.</summary>
        static int TidyState(StaffJob job) =>
            job == StaffJob.Physio ? CharacterKit.StaffTidyBed : job == StaffJob.Reception ? CharacterKit.StaffTidyDesk
            : job == StaffJob.Cafe ? CharacterKit.StaffTidyCounter : 0;

        /// <summary>
        /// STAFF-003: nobody to serve. Tidy the bed / desk, work at an office table or computer in the room, sit and read the
        /// paper on a staff chair, or do their own work at the desk / counter (LIFE-002: they stay in their department; the
        /// hall floor is for coaches, cleaners and maintenance); a new choice every 20–40 s.
        /// </summary>
        void IdleTask(HallStaffFigure h)
        {
            h.nextIdle = Time.time + Random.Range(20f, 40f);
            var room = StaffSettings.RoomFor(h.job);
            StaffIdleSpot seat = null, desk = null;
            if (room.HasValue)
                foreach (var s in _staffIdle)
                {
                    if (s.taken != null || s.yours || s.purpose != room.Value) continue;
                    if (s.kind == "Seat" && seat == null) seat = s;
                    else if (s.kind == "Desk" && desk == null) desk = s;
                }
            int tidy = TidyState(h.job);
            // Tidying is a short job (one or two wipes), then something else: a physio no longer looks as if treating an empty bed.
            float wTidy = tidy != 0 ? 2f : 0f, wDesk = desk != null ? 3f : 0f, wSeat = seat != null ? 2f : 0f, wWork = h.job == StaffJob.Physio ? 1f : 4f;
            float r = Random.value * (wTidy + wDesk + wSeat + wWork);
            if ((r -= wTidy) < 0f)
            {
                float secs = Random.Range(8f, 12f);
                h.nextIdle = Time.time + secs + 0.5f;
                DoAt(h, h.spot.approach, new Person.Activity { state = tidy, pos = h.spot.activity.pos, rot = h.spot.activity.rot }, null, secs);
            }
            else if ((r -= wDesk) < 0f) DoAt(h, desk.approach, desk.activity, desk, float.PositiveInfinity);
            else if ((r -= wSeat) < 0f) DoAt(h, seat.approach, seat.activity, seat, float.PositiveInfinity);
            else if (h.job == StaffJob.Physio) AtSpot(h, h.spot, false); // no patient: stands by the bed
            else { AtSpot(h, h.spot, true); h.working = false; h.ownWork = true; }
        }

        /// <summary>STAFF-003: walk to <paramref name="approach"/> and do <paramref name="act"/> there, keeping their work place.</summary>
        void DoAt(HallStaffFigure h, Vector3 approach, Person.Activity act, StaffIdleSpot idle, float seconds, System.Action done = null, Vector3? facing = null)
        {
            var keep = h.spot;
            h.person.CancelErrand(); // frees what they were using (an AtSpot errand also drops the work place: kept below)
            h.spot = keep;
            if (keep != null) keep.taken = h;
            if (idle != null) idle.taken = h;
            h.idle = idle;
            h.working = h.ownWork = false;
            var fig = h;
            h.person.PlanErrand(new Person.Errand
            {
                approach = approach, spot = approach, facing = facing ?? (act != null ? act.rot * Vector3.forward : Vector3.forward), changing = false,
                seconds = seconds, activity = act,
                release = () =>
                {
                    if (idle != null && idle.taken == fig) idle.taken = null;
                    if (fig.idle == idle) fig.idle = null;
                    done?.Invoke();
                },
            });
            h.person.WalkTo(approach, null);
        }

        /// <summary>
        /// STAFF-003: with a working staff room in the hall, every 4–6 minutes one of each job who has nobody to serve sits
        /// down there for 40–60 s (its effect, +10 % staff work, is in the simulation).
        /// </summary>
        bool Break(HallStaffFigure h)
        {
            if (h.nextBreak <= 0f) h.nextBreak = Time.time + Random.Range(60f, 120f); // KI-136: the first one soon after loading
            if (Time.time < h.nextBreak || h.person.Current == Person.State.Walking) return false;
            foreach (var o in _hallStaffShown) if (o != h && o.job == h.job && o.onBreak) return false;
            var seat = FreeBreakSpot("Seat");
            var kitchen = FreeBreakSpot("Kitchen");
            if (seat == null && kitchen == null) { h.nextBreak = Time.time + 30f; return false; }
            h.nextBreak = Time.time + Random.Range(180f, 300f); // KI-136: then every 3–5 min
            var fig = h;
            var keep = h.spot; // a cleaner keeps no work place; the others keep theirs for when they come back
            if (kitchen != null) // STAFF-004: a coffee first (wiping the hob while the kettle boils), then sit down
                DoAt(h, kitchen.approach, kitchen.activity, kitchen, Random.Range(8f, 12f), () => fig.toSeat = true);
            else DoAt(h, seat.approach, seat.activity, seat, Random.Range(40f, 60f), () => EndBreak(fig));
            h.onBreak = true;
            if (keep == null) h.spot = null;
            return true;
        }

        StaffIdleSpot FreeBreakSpot(string kind)
        {
            StaffIdleSpot pick = null; int free = 0;
            foreach (var s in _staffIdle)
                if (s.kind == kind && s.purpose == RoomType.StaffRoom && s.taken == null && !s.yours && Random.Range(0, ++free) == 0) pick = s;
            return pick;
        }

        /// <summary>STAFF-004: after the coffee: sit at the staff table, on the sofa or a staff chair (else back to work).</summary>
        void SitForBreak(HallStaffFigure h)
        {
            h.toSeat = false;
            var seat = FreeBreakSpot("Seat");
            var fig = h;
            if (seat == null) { EndBreak(h); return; }
            var keep = h.spot;
            DoAt(h, seat.approach, seat.activity, seat, Random.Range(30f, 50f), () => EndBreak(fig));
            if (keep == null) h.spot = null;
        }

        static void EndBreak(HallStaffFigure h) { h.onBreak = false; h.toSeat = false; h.nextIdle = 0f; }

        /// <summary>STAFF-003: now and then an idle staff member says what their room is missing.</summary>
        void Wish(HallStaffFigure h)
        {
            if (h.nextWish <= 0f) { h.nextWish = Time.time + Random.Range(120f, 300f); return; }
            if (Time.time < h.nextWish || h.working || h.person.Current == Person.State.Walking) return;
            h.nextWish = Time.time + Random.Range(300f, 600f);
            var f = _hall != null ? _hall.State : null;
            var wish = f != null ? StaffWishes.First(f, h.job) : null;
            if (wish != null) Say(h.person, wish, 5f);
        }

        bool Shown(int id)
        {
            foreach (var h in _hallStaffShown) if (h.id == id) return true;
            return false;
        }

        Person CreateStaffFigure(StaffMember m)
        {
            var bodies = _kit != null ? _kit.HallStaffBodies(m.Job) : null;
            var body = bodies != null && bodies.Count > 0 ? bodies[m.Id % bodies.Count] : null;
            var p = Person.Create(_peopleRoot, skinMaterial, memberShirt, batMaterial, 300 + m.Id, _kit, batModel, body);
            p.name = $"HallStaff_{m.Job}_{m.Id}";
            p.Spawn(_door, false, StaffShirt); // the body's "Staff" material is its job colour (CHAR-008)
            p.SetBatVisible(false);
            var job = _sim.Club.StaffSettings.Job(m.Job);
            p.DisplayName = $"{m.Name} · {(job != null ? job.title.ToLowerInvariant() : m.Job.ToString().ToLowerInvariant())}";
            return p;
        }

        void RemoveStaffFigure(HallStaffFigure h)
        {
            if (h.spot != null && h.spot.taken == h) h.spot.taken = null;
            h.spot = null;
            if (h.bucket != null) Destroy(h.bucket);
            if (h.person == null) return;
            h.person.DropErrand();
            h.person.Despawn();
            Destroy(h.person.gameObject);
        }

        /// <summary>Receptionist, café staff, physio: to a free place of their job and work there until sent elsewhere.</summary>
        void Attend(HallStaffFigure h)
        {
            if (h.spot != null) return;
            StaffWorkSpot free = null;
            foreach (var s in _staffSpots) if (s.job == h.job && s.taken == null && !s.yours) { free = s; break; }
            if (free == null)
            {
                Stroll(h); // no working room of theirs (or every place is taken)
                return;
            }
            AtSpot(h, free, Busy(h.job, free));
        }

        /// <summary>To their work place and work there (<paramref name="work"/>), or just stand by it (a physio with nobody on the bed).</summary>
        void AtSpot(HallStaffFigure h, StaffWorkSpot spot, bool work)
        {
            var fig = h;
            h.person.CancelErrand(); // frees the old place (release below)
            h.spot = spot;
            spot.taken = h;
            h.working = work; h.ownWork = false;
            h.person.PlanErrand(new Person.Errand
            {
                approach = spot.approach, spot = spot.approach, facing = spot.activity.rot * Vector3.forward, changing = false,
                seconds = float.PositiveInfinity, activity = work ? spot.activity : null,
                release = () =>
                {
                    if (spot.taken == fig) spot.taken = null;
                    if (fig.spot == spot) fig.spot = null;
                },
            });
            h.person.WalkTo(spot.approach, null);
        }

        /// <summary>KI-122: is a patient lying on this physio place's bed (the nearest physio visit place)?</summary>
        bool PatientOn(StaffWorkSpot s)
        {
            if (!s.bedFound)
            {
                s.bedFound = true;
                float best = 1.6f * 1.6f;
                foreach (var v in _visitSpots)
                {
                    if (v.kind != "Physio" || v.activity == null) continue;
                    var d = v.activity.pos - s.activity.pos; d.y = 0f;
                    if (d.sqrMagnitude < best) { best = d.sqrMagnitude; s.bed = v; }
                }
            }
            var p = s.bed != null ? s.bed.taken : null;
            return p != null && p.CurrentActivity != null;
        }

        /// <summary>Cleaner: walk to a spot on the hall floor, mop it for a while, then the next one.</summary>
        void Clean(HallStaffFigure h)
        {
            if (h.person.OnErrand || h.person.Stepping || Time.time < h.nextJob) return;
            if (CleanersBall(h)) return; // LIFE-002
            if (!FloorPoint(out var at)) return;
            float yaw = Random.Range(0f, 360f);
            var rot = Quaternion.Euler(0f, yaw, 0f);
            var fig = h;
            h.person.PlanErrand(new Person.Errand
            {
                approach = at, spot = at, facing = rot * Vector3.forward, changing = false, seconds = Random.Range(8f, 14f),
                activity = new Person.Activity { state = CharacterKit.StaffMop, pos = at, rot = rot, prop = HeldProp.Mop },
                release = () => { fig.nextJob = Time.time + Random.Range(0.5f, 2f); },
            });
            h.person.WalkTo(at, null);
        }

        /// <summary>A walkable point on the hall floor itself, not in a room built inside the hall (the office…).</summary>
        bool FloorPoint(out Vector3 at)
        {
            var rooms = _hall != null && _hall.State != null ? _hall.State.HallRooms : null;
            for (int i = 0; i < 6; i++)
            {
                if (!RandomHallPoint(out at)) return false;
                bool inside = false;
                if (rooms != null && _roomsView != null)
                    foreach (var r in rooms.Rooms) if (InRoom(r, at)) { inside = true; break; }
                if (!inside) return true;
            }
            at = default;
            return false;
        }

        // ---------------------------------------------------------------- Talking to them (walk mode)

        HallStaffFigure FigureOf(Person p)
        {
            if (p == null) return null;
            foreach (var h in _hallStaffShown) if (h.person == p) return h;
            return null;
        }

        IEnumerable<Person> HallStaffPeople()
        {
            foreach (var h in _hallStaffShown) if (h.person != null) yield return h.person;
        }

        /// <summary>The manager talks to one of the hall staff: what they're doing and what it does for the hall.</summary>
        string TalkToHallStaff(HallStaffFigure h, Vector3 manager)
        {
            var f = _hall != null ? _hall.State : null;
            if (f == null || _sim == null) return null;
            StaffMember m = null;
            foreach (var s in _sim.Club.Staff.All) if (s.Id == h.id) { m = s; break; }
            if (m == null) return null;
            if (h.person.CurrentActivity == null)
            {
                h.person.TurnToFace(manager);
                h.person.TalkTowards(manager, 2.5f);
            }
            var rules = _sim.Club.StaffSettings;
            int stars = _sim.Club.Staff.Stars(f.Id, m.Job);
            int visits = f.Members + f.LastDayVisitors;
            float value = m.Job == StaffJob.Reception ? rules.ReceptionVisitorBonus(stars)
                        : m.Job == StaffJob.Cafe ? rules.CafeGuestBonus(stars)
                        : m.Job == StaffJob.Physio ? rules.PhysioGainBonus(stars)
                        : rules.CleanCover(stars, visits);
            int count = m.Job == StaffJob.Reception ? f.LastDayVisitors : m.Job == StaffJob.Cafe ? f.LastDayCafeGuests : visits;
            var room = StaffSettings.RoomFor(m.Job);
            var line = HallStaffLine(m.Name, rules.Job(m.Job).title, m.Job, h.spot != null || m.Job == StaffJob.Cleaner,
                                     room.HasValue ? StaffSettings.RoomName(room.Value) : null, value, count);
            // STAFF-003: what they'd like (their room's own problem is already the line above).
            var wish = StaffWishes.First(f, m.Job);
            if (wish != null && !wish.StartsWith("I've")) line += $" \"{wish}\"";
            return line;
        }

        /// <summary>
        /// What one of the hall staff says (public for tests). <paramref name="value"/>: the hall's bonus from that job
        /// (0–1; for cleaners the share of visits they keep up with); <paramref name="count"/>: yesterday's visitors /
        /// café guests, or the day's visits for cleaners.
        /// </summary>
        public static string HallStaffLine(string name, string title, StaffJob job, bool atWork, string room, float value, int count)
        {
            string who = $"{name} ({title.ToLowerInvariant()}): ";
            if (!atWork) return who + $"\"I've nowhere to work. I need a working {room ?? "room"} here.\"";
            int pct = Mathf.RoundToInt(value * 100f);
            switch (job)
            {
                case StaffJob.Reception:
                    return who + "\"" + (count > 0 ? $"{count} {(count == 1 ? "visitor" : "visitors")} came in yesterday. " : "")
                        + $"With us at the desk about {pct}% more come, and more of them join.\"";
                case StaffJob.Cafe:
                    return who + "\"" + (count > 0 ? $"{count} café {(count == 1 ? "guest" : "guests")} yesterday. " : "")
                        + $"Serving at the counter brings in about {pct}% more.\"";
                case StaffJob.Physio:
                    return who + $"\"The squad trains {pct}% faster with treatment, and they're fresher for league matches.\"";
                default:
                    return who + (pct >= 100
                        ? $"\"We keep up with all {count} visits a day: the hall stays clean.\""
                        : $"\"We keep up with {pct}% of the {count} visits a day. Another cleaner would help.\"");
            }
        }

        /// <summary>LIFE-002: every work place of their room is taken by a colleague: they stay in the room all the same, on a
        /// chair or at an office table there, or beside the colleague. False: the hall has no such room.</summary>
        bool StayInRoom(HallStaffFigure h)
        {
            StaffWorkSpot with = null;
            foreach (var s in _staffSpots) if (s.job == h.job) { with = s; break; }
            if (with == null) return false;
            var fig = h;
            System.Action done = () => fig.nextJob = Time.time + Random.Range(0.3f, 1.5f);
            h.nextJob = Time.time + RoundLimit;
            var room = StaffSettings.RoomFor(h.job);
            StaffIdleSpot pick = null; int n = 0;
            foreach (var s in _staffIdle) if (room.HasValue && s.purpose == room.Value && s.taken == null && !s.yours && Random.Range(0, ++n) == 0) pick = s;
            if (pick != null && Random.value < 0.7f) { DoAt(h, pick.approach, pick.activity, pick, Random.Range(20f, 40f), done); return true; }
            for (int i = 0; i < 12; i++)
            {
                var at = with.approach + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(1f, 1.8f);
                if (!Walkable(at) || NavMesh.Raycast(with.approach, at, out _, NavMesh.AllAreas) || !Reachable(at)) continue; // not behind a wall
                var face = with.activity.pos - at; face.y = 0f;
                if (face.sqrMagnitude < 0.04f) continue;
                var rot = Quaternion.LookRotation(face, Vector3.up);
                bool talk = Random.value < 0.5f;
                DoAt(h, at, talk ? new Person.Activity { state = CharacterKit.Talk, pos = at, rot = rot } : null, null, Random.Range(10f, 20f), done, rot * Vector3.forward);
                return true;
            }
            return false;
        }

        void Stroll(HallStaffFigure h)
        {
            if (h.person.OnErrand || Time.time < h.nextJob) return;
            if (!StayInRoom(h) && !StaffRound(h)) h.nextJob = Time.time + 5f;
        }

        /// <summary>The cleaner's wheeled bucket stands beside them (to their left) while they mop.</summary>
        void UpdateBucket(HallStaffFigure h)
        {
            if (h.job != StaffJob.Cleaner || h.person == null) return;
            var act = h.person.CurrentActivity;
            bool mopping = act != null && act.prop == HeldProp.Mop;
            if (mopping && h.bucket == null)
            {
                if (_bucketPrefab == null) _bucketPrefab = Resources.Load<GameObject>("RoomProps/MopBucket");
                if (_bucketPrefab == null) return;
                h.bucket = new GameObject("MopBucket"); // a holder: the model keeps its import rotation
                h.bucket.transform.SetParent(_peopleRoot, false);
                Instantiate(_bucketPrefab, h.bucket.transform, false);
            }
            if (h.bucket == null) return;
            if (h.bucket.activeSelf != mopping) h.bucket.SetActive(mopping);
            if (!mopping) return;
            h.bucket.transform.SetPositionAndRotation(act.pos - (act.rot * Vector3.right) * 0.65f - (act.rot * Vector3.forward) * 0.15f, act.rot);
        }
    }
}
