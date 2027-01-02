using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// HR-001: you work at one of the club's computers: the reception desk's screen, an office computer, an office table with
    /// a screen. Whoever of the staff is there makes room, does something else in their room and comes back when you are done.
    /// </summary>
    public partial class ClubLifeDirector
    {
        /// <summary>A computer within reach.</summary>
        public struct ComputerPlace
        {
            public bool found;
            public Vector3 approach, spot, facing;
            internal VisitSpot visit;
            internal StaffWorkSpot work;
            internal StaffIdleSpot idle;
        }

        ComputerPlace _desk;
        Person _deskUser, _deskLeaver, _deskLeft;
        float _deskWait;

        /// <summary>You asked for a computer and it is still there (false: the rooms were built anew).</summary>
        public bool AtComputer => _deskUser != null;

        public bool NearestComputer(Vector3 from, Vector3 forward, float range, out ComputerPlace place)
        {
            place = default;
            float best = range + BehindYou;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 1e-6f ? forward.normalized : Vector3.forward;
            foreach (var s in _visitSpots)
                if (s.computer && Nearer(from, forward, s.approach, s.spot, range, ref best))
                    place = new ComputerPlace { found = true, visit = s, approach = s.approach, spot = s.spot, facing = s.facing };
            foreach (var s in _staffSpots)
                if (s.computer && Nearer(from, forward, s.approach, s.activity.pos, range, ref best))
                    place = new ComputerPlace { found = true, work = s, approach = s.approach, spot = s.approach, facing = s.activity.rot * Vector3.forward };
            foreach (var s in _staffIdle)
                if (s.computer && Nearer(from, forward, s.approach, s.activity.pos, range, ref best))
                    place = new ComputerPlace { found = true, idle = s, approach = s.approach, spot = s.approach, facing = s.activity.rot * Vector3.forward };
            return place.found;
        }

        /// <summary>The place is yours from now on; somebody working there gets up and steps aside.</summary>
        public void AskForComputer(Person manager, in ComputerPlace place)
        {
            LeaveComputer();
            FreeLeftDesk(true);
            if (manager == null || !place.found) return;
            _desk = place;
            _deskUser = manager;
            _deskLeaver = null;
            if (place.visit != null)
            {
                _deskLeaver = place.visit.taken;
                if (_deskLeaver != null) _deskLeaver.CancelErrand();
                place.visit.taken = manager;
            }
            else if (place.work != null)
            {
                place.work.yours = true;
                var h = place.work.taken;
                if (h != null)
                {
                    bool here = !h.onBreak && h.idle == null; // else they only keep the place for later
                    if (here) { _deskLeaver = h.person; h.person.CancelErrand(); h.nextJob = h.nextIdle = 0f; }
                    h.spot = null;
                    h.working = h.ownWork = false;
                }
                place.work.taken = null;
            }
            else
            {
                place.idle.yours = true;
                var h = place.idle.taken;
                if (h != null)
                {
                    _deskLeaver = h.person;
                    if (h.spot != null) AtSpot(h, h.spot, Busy(h.job, h.spot)); else h.person.CancelErrand();
                    h.nextIdle = Time.time + 20f;
                }
                place.idle.taken = null;
            }
            _nextStaffPlan = 0f;
            _deskWait = Time.unscaledTime + (_deskLeaver != null ? 4f : 0f);
        }

        /// <summary>Nobody is in the way any more.</summary>
        public bool ComputerFree => _deskUser != null && (Time.unscaledTime >= _deskWait || _deskLeaver == null || !_deskLeaver.isActiveAndEnabled
            || !Person.IsAt(_deskLeaver.transform.position, _desk.spot, 0.9f));

        /// <summary>You sit down (or stand) at the computer and type.</summary>
        public bool SitAtComputer()
        {
            if (_deskUser == null) return false;
            var e = new Person.Errand { approach = _desk.approach, spot = _desk.spot, facing = _desk.facing };
            if (_desk.visit != null) { e.sit = _desk.visit.sit; e.lift = _desk.visit.lift; e.activity = _desk.visit.activity; }
            else e.activity = _desk.work != null ? _desk.work.activity : _desk.idle.activity;
            return _deskUser.BeginDrivenUse(e);
        }

        /// <summary>You get up. The staff come back once you have walked off (<see cref="FreeLeftDesk"/>).</summary>
        public void LeaveComputer()
        {
            if (_deskUser == null) return;
            _deskLeft = _deskUser;
            _deskUser = _deskLeaver = null;
            _deskLeft.EndDrivenUse();
        }

        /// <summary>The place you left is free for the staff again as soon as you no longer stand there (<paramref name="now"/>: at once).</summary>
        void FreeLeftDesk(bool now)
        {
            if (_deskLeft == null) return;
            if (!now && _deskLeft.isActiveAndEnabled && _deskLeft.PlayerDriven && Person.IsAt(_deskLeft.transform.position, _desk.approach, 1.1f)) return;
            if (_desk.visit != null && _desk.visit.taken == _deskLeft) _desk.visit.taken = null;
            if (_desk.work != null) _desk.work.yours = false;
            if (_desk.idle != null) _desk.idle.yours = false;
            _deskLeft = null;
            _desk = default;
        }
    }
}
