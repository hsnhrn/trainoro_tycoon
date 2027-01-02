using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// CAM-006: you use the club's services yourself, at the same places and with the same clips as members and visitors. Your
    /// place counts as taken; a place somebody uses or is on the way to is not offered.
    /// </summary>
    public partial class ClubLifeDirector
    {
        /// <summary>A free place within reach that you can use.</summary>
        public struct ServicePlace
        {
            public ClubService service;
            public Vector3 approach, spot, facing;
            internal VisitSpot visit;
            internal ChangeSpot change;
            public bool Is(in ServicePlace o) => service == o.service && visit == o.visit && change == o.change;
        }

        Person _serviceUser;

        /// <summary>The nearest free place to use, at most <paramref name="range"/> m from <paramref name="from"/> and not behind you.</summary>
        public bool NearestService(Vector3 from, Vector3 forward, float range, out ServicePlace place)
        {
            place = default;
            float best = range + BehindYou;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 1e-6f ? forward.normalized : Vector3.forward;
            foreach (var s in _visitSpots)
            {
                if (s.service == ClubService.None || s.taken != null || !Nearer(from, forward, s.approach, s.spot, range, ref best)) continue;
                place = new ServicePlace { service = s.service, approach = s.approach, spot = s.spot, facing = s.facing, visit = s };
            }
            foreach (var s in _changeSpots)
            {
                if (s.taken != null || !Nearer(from, forward, s.approach, s.spot, range, ref best)) continue;
                place = new ServicePlace { service = s.bench ? ClubService.Shoes : ClubService.Locker, approach = s.approach, spot = s.spot, facing = s.facing, change = s };
            }
            return place.service != ClubService.None;
        }

        /// <summary>How much farther a place behind you counts (m).</summary>
        const float BehindYou = 0.6f;

        /// <summary>Within reach of the place (or of where one steps up to it), looking about there, no wall between.</summary>
        static bool Nearer(Vector3 from, Vector3 forward, Vector3 approach, Vector3 spot, float range, ref float best)
        {
            var a = approach - from; a.y = 0f;
            var b = spot - from; b.y = 0f;
            float d = Mathf.Min(a.magnitude, b.magnitude);
            if (d >= range) return false;
            if (b.sqrMagnitude > 0.25f && Vector3.Dot(b.normalized, forward) < 0f) d += BehindYou; // rather another one (KI-235: but not none)
            if (d >= best || Blocked(from, approach, true)) return false;
            best = d;
            return true;
        }

        /// <summary>KI-235, KI-236: the colliders' names: the rooms' walls, the hall's own walls (start) and the rooms' furniture (start).</summary>
        public const string WallName = "Col_Wall", HallWallName = "Wall_", FurnitureName = "Col_room.";

        /// <summary>KI-235, KI-236: what stands between you and a place in reach. Furniture doesn't count: the bike itself stood between
        /// the manager and its step-up side, and no button came. <paramref name="strict"/>: everything else does; else only
        /// walls (one talks across a counter or a barrier, not through a wall). Public for tests.</summary>
        public static bool Blocks(string collider, bool strict) =>
            strict ? !collider.StartsWith(FurnitureName, System.StringComparison.Ordinal)
                   : collider == WallName || collider.StartsWith(HallWallName, System.StringComparison.Ordinal);

        static bool Blocked(Vector3 from, Vector3 to, bool strict)
        {
            var d = to - from; d.y = 0f;
            float len = d.magnitude;
            if (len < 0.01f) return false;
            int n = Physics.RaycastNonAlloc(new Vector3(from.x, to.y + 0.9f, from.z), d / len, _sightHits, len, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (_sightHits[i].collider.GetComponentInParent<Person>() == null && Blocks(_sightHits[i].collider.name, strict)) return true;
            return false;
        }

        /// <summary>The manager uses <paramref name="place"/>. False when somebody was quicker.</summary>
        public bool BeginService(Person manager, in ServicePlace place)
        {
            var visit = place.visit; var change = place.change;
            if (manager == null || visit == null && change == null || (visit != null ? visit.taken : change.taken) != null) return false;
            var e = new Person.Errand { approach = place.approach, spot = place.spot, facing = place.facing, changing = change != null };
            if (visit != null)
            {
                e.sit = visit.sit; e.standOn = visit.standOn; e.lift = visit.lift; e.activity = visit.activity;
                visit.taken = manager;
                e.release = () => { if (visit.taken == manager) visit.taken = null; };
            }
            else
            {
                e.sit = change.bench;
                change.taken = manager;
                e.release = () => { if (change.taken == manager) change.taken = null; };
            }
            if (!manager.BeginDrivenUse(e)) { e.release(); return false; }
            // Nothing to show with a clip of its own: hands busy at the shelf, the machine, under the water.
            if (place.service == ClubService.Mat) manager.Gesture(CharacterKit.ShowKnees, 1e6f); // warming up: knees
            else if (visit != null && !visit.sit && (visit.activity == null || visit.activity.state == 0)) manager.TalkTowards(manager.transform.position + place.facing, 1e6f, true);
            _serviceUser = manager;
            return true;
        }

        /// <summary>You leave the place (also when the rooms are built anew).</summary>
        public void EndService()
        {
            if (_serviceUser == null) return;
            var m = _serviceUser;
            _serviceUser = null;
            m.StopActing();
            m.Gesture(0, 0f);
            m.EndDrivenUse();
        }

        /// <summary>It has done you good: what the toast says.</summary>
        public string ServiceDone(ClubService s)
        {
            if (_sim == null) return null;
            var e = ClubServices.Effect(s);
            bool helped = _sim.Club.Form.Use(e, _sim.Day);
            return ServiceMessage(s, e, helped, Play);
        }

        /// <summary>The toast after a service (public for tests).</summary>
        public static string ServiceMessage(ClubService s, FormEffect e, bool helped, PlaySettings p)
        {
            if (e == FormEffect.None)
                return s == ClubService.Locker ? "Your things are in the locker." : s == ClubService.Shoes ? "Shoes tied, ready to play." : "Nice things here. You bought nothing.";
            if (!helped) return "That was nice. It has already helped you today.";
            switch (e)
            {
                case FormEffect.Stronger: return $"That did you good: your shots are {p.formPower * 100f:0}% stronger in your own games today.";
                case FormEffect.MoreTime: return $"That woke you up: {p.formTime * 100f:0}% more time to react in your own games today.";
                case FormEffect.HeadStart: return "Refreshed: your power shot is ready a little sooner in your own games today.";
                default: return "Relaxed: what helped you today still helps you tomorrow.";
            }
        }

        /// <summary>Your own games and drills: with what you used in the club today.</summary>
        SwipeRally InForm(SwipeRally r)
        {
            if (_sim == null) return r;
            var f = _sim.Club.Form; int day = _sim.Day;
            r.SetForm(f.Active(FormEffect.Stronger, day), f.Active(FormEffect.MoreTime, day), f.Active(FormEffect.HeadStart, day));
            return r;
        }

        /// <summary>"Your games today: stronger shots · …" (null: nothing used).</summary>
        public string FormLine => _sim == null ? null : _sim.Club.Form.Line(_sim.Day);
    }
}
