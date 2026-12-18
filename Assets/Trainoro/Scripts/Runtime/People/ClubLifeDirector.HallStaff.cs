using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEngine;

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

        sealed class StaffWorkSpot
        {
            public StaffJob job;
            public Vector3 approach;
            public Person.Activity activity;
            public HallStaffFigure taken;
        }

        sealed class HallStaffFigure
        {
            public int id;
            public StaffJob job;
            public Person person;
            public StaffWorkSpot spot;
            public int version;
            public float nextJob;
            public GameObject bucket;
        }

        readonly List<StaffWorkSpot> _staffSpots = new List<StaffWorkSpot>();
        readonly List<HallStaffFigure> _hallStaffShown = new List<HallStaffFigure>();
        int _staffSpotsVersion;
        float _nextStaffPlan;
        GameObject _bucketPrefab;

        static bool IsStaffMarker(string name) => name.StartsWith("StaffWork_");

        /// <summary>The room markers are being rebuilt: the staff go back to their (new) places.</summary>
        void ClearStaffSpots()
        {
            _staffSpots.Clear();
            _staffSpotsVersion++;
        }

        /// <summary>A "StaffWork_&lt;Job&gt;_n" marker under Annex/RoomSpots (RoomsView.StaffSpot).</summary>
        void AddStaffSpot(Transform root, Transform t)
        {
            var act = t.GetComponent<ActivitySpot>();
            if (act == null) return;
            var parts = t.name.Split('_');
            if (parts.Length < 2 || !System.Enum.TryParse(parts[1], out StaffJob job)) return;
            var lp = t.localPosition;
            _staffSpots.Add(new StaffWorkSpot
            {
                job = job,
                approach = root.TransformPoint(new Vector3(lp.x, 0f, lp.z)),
                activity = new Person.Activity { state = act.state, pos = root.TransformPoint(act.rootPos), rot = root.rotation * act.rootRot },
            });
        }

        /// <summary>Another hall is shown: its staff come fresh.</summary>
        void ResetHallStaff()
        {
            foreach (var h in _hallStaffShown) RemoveStaffFigure(h);
            _hallStaffShown.Clear();
            foreach (var s in _staffSpots) s.taken = null;
        }

        void UpdateHallStaff()
        {
            foreach (var h in _hallStaffShown) UpdateBucket(h); // every frame: it follows the cleaner's spot
            if (Time.unscaledTime < _nextStaffPlan) return;
            _nextStaffPlan = Time.unscaledTime + 0.5f;
            var f = _hall != null ? _hall.State : null;
            if (f == null || _sim == null) return;
            var staff = _sim.Club.Staff.All;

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
                if (m.HallId != f.Id || Shown(m.Id)) continue;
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
                }
                if (h.job == StaffJob.Cleaner) Clean(h);
                else Attend(h);
            }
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
            h.person.CancelErrand();
            h.person.Despawn();
            Destroy(h.person.gameObject);
        }

        /// <summary>Receptionist, café staff, physio: to a free place of their job and work there until sent elsewhere.</summary>
        void Attend(HallStaffFigure h)
        {
            if (h.spot != null) return;
            StaffWorkSpot free = null;
            foreach (var s in _staffSpots) if (s.job == h.job && s.taken == null) { free = s; break; }
            if (free == null)
            {
                Stroll(h); // no working room of theirs (or every place is taken)
                return;
            }
            var fig = h;
            var spot = free;
            h.spot = free;
            free.taken = h;
            h.person.CancelErrand();
            h.person.PlanErrand(new Person.Errand
            {
                approach = free.approach, spot = free.approach, facing = free.activity.rot * Vector3.forward, changing = false,
                seconds = float.PositiveInfinity, activity = free.activity,
                release = () =>
                {
                    if (spot.taken == fig) spot.taken = null;
                    if (fig.spot == spot) fig.spot = null;
                },
            });
            h.person.WalkTo(free.approach, null);
        }

        /// <summary>Cleaner: walk to a spot on the hall floor, mop it for a while, then the next one.</summary>
        void Clean(HallStaffFigure h)
        {
            if (h.person.OnErrand || h.person.Stepping || Time.time < h.nextJob) return;
            if (!RandomHallPoint(out var at)) return;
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

        void Stroll(HallStaffFigure h)
        {
            if (h.person.OnErrand || Time.time < h.nextJob || !RandomHallPoint(out var at)) return;
            h.person.WalkTo(at, null);
            h.nextJob = Time.time + Random.Range(8f, 14f);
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
