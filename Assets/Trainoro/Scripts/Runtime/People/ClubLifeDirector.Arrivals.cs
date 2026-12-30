using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// LIFE-001: people come from outside: some park their car, get out and walk to the entrance, some come on foot. Going
    /// home they walk back to a car, get in and drive off, or leave on foot. Only looks: the club's figures don't change. A
    /// pair takes a table, a seat or a locker when it comes through the door, not before.
    /// </summary>
    public partial class ClubLifeDirector
    {
        /// <summary>Extra figures for those who are outside, so the hall isn't emptier.</summary>
        const int MaxOutside = 8;
        const float CarSpeed = 6.5f, BackingSpeed = 1.8f, OutsideY = -0.09f, BoardingWait = 25f;

        enum RidePhase { Coming, Parked, Boarding, Going }

        sealed class Ride
        {
            public GameObject go;
            public Renderer paint;
            public int template = -1, bay;
            public RidePhase phase;
            public List<Vector3> path;
            public int next, backUntil; // path points up to backUntil are driven in reverse
            public object party;
            public readonly List<Person> aboard = new List<Person>();
            public int seats; // taken or promised
            public float since;
        }

        readonly List<Ride> _rides = new List<Ride>();
        readonly List<Ride> _ridePool = new List<Ride>();
        readonly object _outTag = new object();
        CarParkLife _carPark;
        GraphicsQuality _arrivalQuality;
        ArrivalRoutes _routes;
        WayToDoor _wayToDoor;
        Vector2 _doorOut;      // outside, in front of the street door's canopy
        Vector3 _doorStep;     // in the doorway
        string _routesKey;
        Transform _rideRoot;

        QualityTier ArrivalTier
        {
            get
            {
                if (_arrivalQuality == null) _arrivalQuality = FindFirstObjectByType<GraphicsQuality>();
                return _arrivalQuality != null ? _arrivalQuality.Tier : QualityTier.High;
            }
        }

        /// <summary>Figures on the way in, and on the way home, at most.</summary>
        int OutsideEachWay => ArrivalTier == QualityTier.High ? 6 : ArrivalTier == QualityTier.Medium ? 4 : 2;
        int MaxRides => ArrivalTier == QualityTier.High ? 4 : ArrivalTier == QualityTier.Medium ? 2 : 0;

        /// <summary>People on the way in / on the way home outside (for checks).</summary>
        public int ComingOutside { get { int n = 0; foreach (var pr in _pairs) if (pr.outside) n += 2; return n; } }
        public int GoingOutside { get { int n = 0; foreach (var p in _pool) if (p.Current != Person.State.Pooled && p.Owner == _outTag) n++; return n; } }
        public int CarsShown => _rides.Count;

        // ---------------------------------------------------------------- Set-up

        /// <summary>With the entrance (every hall shown, every change of rooms): the way from the street to it.</summary>
        void SetupArrivals()
        {
            var f = _hall.State;
            var site = _hall.GetComponentInParent<SiteInfo>();
            string key = site != null ? site.localityId + "_" + site.size : "home";
            if (_carPark == null) _carPark = FindFirstObjectByType<CarParkLife>(FindObjectsInactive.Include);
            if (_carPark != null) _carPark.Guests = true; // its own cars stay away: the club's people drive now
            foreach (var r in _rides) { r.aboard.Clear(); r.party = null; r.seats = 0; } // the people were cleared with the hall
            if (key != _routesKey) while (_rides.Count > 0) StoreRide(_rides[0]);
            for (int i = _rides.Count - 1; i >= 0; i--)
                if (_rides[i].phase == RidePhase.Going) StoreRide(_rides[i]); else if (_rides[i].phase == RidePhase.Boarding) _rides[i].phase = RidePhase.Parked;
            _routes = site != null ? ArrivalRoutes.Of(site.localityId, site.size) : ArrivalRoutes.Of("home", HallSize.Medium);
            _wayToDoor = null;
            var point = _hall.transform.Find(AnnexEntrancePath);
            if (_routes == null || point == null || (_entrance - _door).sqrMagnitude < 0.01f || f == null || f.Rooms == null) { _routesKey = key; return; }

            var outward = -point.forward; outward.y = 0f; outward.Normalize();
            _doorStep = point.position + outward * 0.6f;
            var before = _doorStep + outward * 3f;
            _doorOut = new Vector2(before.x, before.z);
            var o = _hall.transform.position;
            const float C = HallLayout.CellSize;
            var hall = new Rect(o.x + _hall.gridOrigin.x - 0.35f, o.z + _hall.gridOrigin.z - 0.35f, _hall.gridSize.x * C + 0.7f, _hall.gridSize.y * C + 0.7f);
            var solid = new List<Rect> { hall };
            Rect area = hall;
            foreach (var plot in f.PlotLayouts)
            {
                var at = _hall.PlotOriginOf(plot.Plot.side);
                area = Around(area, new Rect(o.x + at.x, o.z + at.y, plot.Plot.width, plot.Plot.depth));
                foreach (var r in plot.Rooms) solid.Add(new Rect(o.x + at.x + r.Rect.x, o.z + at.y + r.Rect.y, r.Rect.w, r.Rect.h));
            }
            area = Around(area, new Rect(_doorOut.x - 1f, _doorOut.y - 1f, 2f, 2f));
            area = Rect.MinMaxRect(area.xMin - 2f, area.yMin - 2f, area.xMax + 2f, area.yMax + 2f);
            _wayToDoor = new WayToDoor(area, solid, _doorOut);
            if (key != _routesKey)
                for (int i = 0; i < MaxRides / 2; i++) // somebody is here already
                    if (NewRide() is Ride r) { r.phase = RidePhase.Parked; PutInBay(r); }
            _routesKey = key;
        }

        static Rect Around(Rect a, Rect b) => Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));

        /// <summary>Points on the ground, then the last metres up to the doorway and just inside.</summary>
        List<Vector3> WayIn(List<Vector2> outside, float side)
        {
            var last = outside[outside.Count - 1];
            var rest = _wayToDoor.From(last);
            if (rest == null) return null;
            var p = new List<Vector3>();
            for (int i = 0; i < outside.Count; i++) p.Add(new Vector3(outside[i].x, OutsideY, outside[i].y));
            for (int i = 1; i < rest.Count; i++) p.Add(new Vector3(rest[i].x, OutsideY, rest[i].y));
            // Two people side by side, not inside each other.
            var across = Vector3.Cross(Vector3.up, (_entrance - _doorStep).normalized) * (0.35f * side);
            p[p.Count - 1] += across;
            p.Add(_doorStep + across); p.Add(_entrance + across * 0.6f);
            p[p.Count - 2] = new Vector3(p[p.Count - 2].x, _entrance.y, p[p.Count - 2].z);
            return ArrivalRoutes.Rounded(p, 1f);
        }

        // ---------------------------------------------------------------- Coming

        /// <summary>
        /// Lets a new pair come from outside; <paramref name="inside"/> runs once both are through the door. False: they
        /// can't just now (<paramref name="wait"/>: others are on the way, try again later; else: straight in).
        /// </summary>
        bool ComeFromOutside(Pair pair, System.Action<Pair> inside)
        {
            if (_wayToDoor == null || _routes == null) return false;
            var a = pair.a; var b = pair.b;
            Ride ride = null;
            if (Random.value < 0.6f && _rides.Count < MaxRides && !CarMoving) ride = NewRide();
            List<Vector3> pa, pb;
            float delay = 0f;
            if (ride != null)
            {
                pa = KeepLeft(FromCar(ride, 1f), true, 1f, 5f); pb = KeepLeft(FromCar(ride, -1f), true, -1f, 5f);
                if (pa == null || pb == null) { StoreRide(ride); return false; }
            }
            else
            {
                var foot = _routes.Foot[Random.Range(0, _routes.Foot.Count)];
                pa = KeepLeft(WayIn(new List<Vector2>(foot), 1f), true, 1f, 0f); pb = KeepLeft(WayIn(new List<Vector2>(foot), -1f), true, -1f, 0f);
                if (pa == null || pb == null) return false;
                delay = 0.3f;
            }
            pair.outside = true;
            pair.enter = inside;
            foreach (var p in new[] { a, b }) { p.Wear(Outfit.Street); p.SetBatVisible(false); }
            a.GoOutside(pa, p => ThroughTheDoor(pair, p));
            b.GoOutside(pb, p => ThroughTheDoor(pair, p), delay);
            if (ride == null) return true;
            a.HideOutside(true); b.HideOutside(true);
            ride.party = pair; ride.aboard.Add(a); ride.aboard.Add(b);
            ride.phase = RidePhase.Coming;
            Drive(ride, WayTo(_routes.Bays[ride.bay]), 0);
            ride.go.SetActive(true);
            return true;
        }

        void ThroughTheDoor(Pair pair, Person p)
        {
            if (Gone(p, pair)) return;
            if (p == pair.a) pair.arrivedA = true; else pair.arrivedB = true;
            if (!pair.arrivedA || !pair.arrivedB) return;
            pair.arrivedA = pair.arrivedB = false;
            pair.outside = false;
            pair.since = Time.time;
            foreach (var q in new[] { pair.a, pair.b }) { q.ComeInside(_entrance); q.Wear(Outfit.Sport); q.SetBatVisible(true); }
            var enter = pair.enter; pair.enter = null;
            enter?.Invoke(pair);
        }

        /// <summary>They are sent home before they got here (the hall closes, a match day): they turn round.</summary>
        void TurnRound(Pair pair)
        {
            pair.outside = false; pair.enter = null;
            pair.leaving = true;
            foreach (var p in new[] { pair.a, pair.b })
            {
                if (Gone(p, pair)) continue;
                if (p.HiddenOutside) p.Despawn(); // still in the car, which parks all the same
                else { p.Owner = _outTag; p.TurnBackOutside(q => q.Despawn()); }
            }
        }

        List<Vector3> FromCar(Ride ride, float side)
        {
            return FromCar(_routes.Bays[ride.bay], side);
        }

        List<Vector3> FromCar(ArrivalRoutes.Bay bay, float side)
        {
            var way = new List<Vector2>();
            ArrivalRoutes.RoundTheCar(way, bay.at, bay.yaw, side, bay.walk[0]);
            way.AddRange(bay.walk);
            return WayIn(way, side);
        }

        // ---------------------------------------------------------------- Going home

        /// <summary>Off home: to the entrance, and from there outside.</summary>
        void GoHome(Person p) => p.WalkTo(_entrance, StepOutside, leaving: true);

        void StepOutside(Person p)
        {
            if (_wayToDoor == null || _routes == null || GoingOutside >= OutsideEachWay) { p.Despawn(); return; }
            var party = p.Owner;
            Ride ride = null;
            foreach (var r in _rides) if (r.phase == RidePhase.Boarding && r.party == party && party != null && r.seats < 2) ride = r; // with the partner
            if (ride == null && Random.value < 0.7f)
                foreach (var r in _rides) if (r.phase == RidePhase.Parked) { ride = r; r.phase = RidePhase.Boarding; r.party = party; r.seats = 0; r.aboard.Clear(); break; }
            var two = party as Pair;
            float side = ride != null ? (ride.seats == 1 ? -1f : 1f) : two != null && p == two.b ? -1f : 1f;
            List<Vector3> way;
            if (ride != null) way = KeepLeft(FromCar(ride, side), false, side, 5f);
            else
            {
                int foot = two != null ? (two.GetHashCode() & 0x7fffffff) % _routes.Foot.Count : Random.Range(0, _routes.Foot.Count); // both the same way
                way = KeepLeft(WayIn(new List<Vector2>(_routes.Foot[foot]), side), false, side, 0f);
            }
            if (way == null) { if (ride != null && ride.seats == 0) ride.phase = RidePhase.Parked; p.Despawn(); return; }
            way.Reverse();
            way[0] = new Vector3(p.transform.position.x, _entrance.y, p.transform.position.z);
            p.Owner = _outTag; // the hall is done with them
            p.SetBatVisible(false);
            if (ride == null) { p.GoOutside(way, q => q.Despawn()); return; }
            ride.seats++; ride.since = Time.time;
            p.GoOutside(way, q =>
            {
                q.HideOutside(true);
                if (ride.phase == RidePhase.Boarding) { ride.aboard.Add(q); ride.since = Time.time; } else q.Despawn();
            });
        }

        // ---------------------------------------------------------------- Cars

        bool CarMoving { get { foreach (var r in _rides) if (r.phase == RidePhase.Coming || r.phase == RidePhase.Going) return true; return false; } }

        /// <summary>A car for a free bay (not shown yet). Null: no bay, or no car to copy.</summary>
        Ride NewRide()
        {
            if (_carPark == null || _carPark.carTemplate == null || _routes.Bays.Count == 0) return null;
            int free = -1, seen = 0;
            for (int i = 0; i < _routes.Bays.Count; i++)
            {
                bool taken = false;
                foreach (var r in _rides) if (r.bay == i) taken = true;
                if (!taken && Random.Range(0, ++seen) == 0) free = i;
            }
            if (free < 0) return null;
            var f = _hall.State;
            float share = LuxuryCars.Share(f != null ? f.Rating : 0f, f?.LocalityId, _carPark.luxuryBase, _carPark.luxuryPerRating, _carPark.luxuryUrbanBonus);
            int template = _carPark.luxuryTemplates.Count > 0 && Random.value < share ? Random.Range(0, _carPark.luxuryTemplates.Count) : -1;
            if (template >= 0 && _carPark.luxuryTemplates[template] == null) template = -1;
            int pooled = _ridePool.FindIndex(r => r.template == template);
            Ride ride;
            if (pooled >= 0) { ride = _ridePool[pooled]; _ridePool.RemoveAt(pooled); }
            else
            {
                if (_rideRoot == null) { _rideRoot = new GameObject("Rides").transform; _rideRoot.SetParent(transform, false); }
                ride = new Ride { template = template, go = Instantiate(template >= 0 ? _carPark.luxuryTemplates[template] : _carPark.carTemplate, _rideRoot, false) };
                ride.go.name = "Ride";
                foreach (var r in ride.go.GetComponentsInChildren<Renderer>(true))
                    if (_carPark.paints.Contains(r.sharedMaterial) || _carPark.luxuryPaints.Contains(r.sharedMaterial)) ride.paint = r;
            }
            var paints = template >= 0 && _carPark.luxuryPaints.Count > 0 ? _carPark.luxuryPaints : _carPark.paints;
            if (paints.Count > 0 && ride.paint != null) ride.paint.sharedMaterial = paints[Random.Range(0, paints.Count)];
            ride.bay = free; ride.party = null; ride.seats = 0; ride.aboard.Clear(); ride.path = null;
            _rides.Add(ride);
            return ride;
        }

        void PutInBay(Ride ride)
        {
            var bay = _routes.Bays[ride.bay];
            ride.go.transform.SetPositionAndRotation(Ground(bay.at), Quaternion.Euler(0f, bay.yaw, 0f));
            ride.go.SetActive(true);
        }

        void StoreRide(Ride ride)
        {
            ride.go.SetActive(false);
            _rides.Remove(ride);
            _ridePool.Add(ride);
        }

        static Vector3 Ground(Vector2 p) => new Vector3(p.x, OutsideY, p.y);
        static List<Vector3> Ground(Vector2[] p) { var l = new List<Vector3>(p.Length + 1); foreach (var v in p) l.Add(Ground(v)); return l; }

        static void Drive(Ride ride, List<Vector3> path, int backUntil)
        {
            ride.path = path; ride.next = 1; ride.backUntil = backUntil;
            var to = path[1] - path[0];
            ride.go.transform.SetPositionAndRotation(path[0], Quaternion.LookRotation(backUntil > 0 ? -to : to, Vector3.up));
        }

        /// <summary>Everybody aboard (or nobody else coming): off home.</summary>
        void DriveOff(Ride ride)
        {
            foreach (var p in ride.aboard) if (p.Owner == _outTag && p.HiddenOutside) p.Despawn();
            ride.aboard.Clear();
            ride.phase = RidePhase.Going;
            var path = WayOut(_routes.Bays[ride.bay], out int back);
            Drive(ride, path, back);
        }

        static List<Vector3> WayTo(ArrivalRoutes.Bay bay)
        {
            var way = Ground(bay.come);
            way.Add(Ground(bay.at));
            return ArrivalRoutes.Rounded(way, 3.5f);
        }

        /// <summary>From the bay to the road's end; points up to <paramref name="back"/> are driven in reverse.</summary>
        static List<Vector3> WayOut(ArrivalRoutes.Bay bay, out int back)
        {
            var path = new List<Vector3>();
            back = 0;
            var go = Ground(bay.go);
            if (bay.backsOut)
            {
                // Backwards out of the bay, tail away from the exit, then forwards.
                float a = bay.yaw * Mathf.Deg2Rad;
                var fwd = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                var aisle = Ground(bay.come[bay.come.Length - 1]);
                var at = Ground(bay.at);
                aisle = at - fwd * Mathf.Max(4f, Vector3.Dot(at - aisle, fwd));
                var exit = go[0] - aisle; exit -= fwd * Vector3.Dot(exit, fwd);
                var tail = exit.sqrMagnitude > 1f ? aisle - exit.normalized * 3f : aisle;
                var reverse = ArrivalRoutes.Rounded(new List<Vector3> { at, aisle, tail }, 3.8f);
                path.AddRange(reverse);
                back = reverse.Count - 1;
                go.Insert(0, tail);
            }
            else go.Insert(0, Ground(bay.at));
            var forwards = ArrivalRoutes.Rounded(go, 3.5f);
            if (path.Count > 0) forwards.RemoveAt(0);
            path.AddRange(forwards);
            return path;
        }

        void UpdateArrivals(float speed)
        {
            for (int i = _rides.Count - 1; i >= 0; i--)
            {
                var r = _rides[i];
                if (r.phase == RidePhase.Parked) continue;
                if (r.phase == RidePhase.Boarding)
                {
                    int sitting = 0;
                    foreach (var p in r.aboard) if (p.Owner == _outTag && p.HiddenOutside) sitting++;
                    bool everyone = sitting >= 2, waited = Time.time - r.since > BoardingWait / Mathf.Max(0.25f, speed);
                    if (sitting == 0 && waited && Time.time - r.since > 90f) { r.phase = RidePhase.Parked; r.seats = 0; r.party = null; } // nobody came after all
                    else if (sitting > 0 && (everyone || waited && sitting >= r.seats) && !CarMoving) DriveOff(r);
                    continue;
                }
                if (Rolls(r, Time.deltaTime * speed)) continue;
                if (r.phase == RidePhase.Going) { StoreRide(r); continue; }
                r.phase = RidePhase.Parked; // here: they get out
                PutInBay(r);
                foreach (var p in r.aboard) if (p.HiddenOutside) p.HideOutside(false);
                r.aboard.Clear(); r.party = null; r.seats = 0;
            }
        }

        /// <summary>Along the path; false at its end. Stops for people in front.</summary>
        bool Rolls(Ride r, float dt)
        {
            if (r.next >= r.path.Count) return false;
            var t = r.go.transform;
            bool back = r.next <= r.backUntil;
            float left = 0f; // slower into the bay
            for (int i = r.next, n = 0; i < r.path.Count && n < 8 && left < 8f; i++, n++) left += Vector3.Distance(i == r.next ? t.position : r.path[i - 1], r.path[i]);
            float v = back ? BackingSpeed : r.phase == RidePhase.Coming ? Mathf.Clamp(left * 1.1f, 1.2f, CarSpeed) : r.next <= r.backUntil + 8 ? CarSpeed * 0.6f : CarSpeed;
            if (SomeoneInFront(t, back ? -1f : 1f)) return true;
            float step = v * dt;
            while (step > 0f && r.next < r.path.Count)
            {
                var to = r.path[r.next] - t.position;
                float d = to.magnitude;
                if (d > 0.01f)
                {
                    var look = Quaternion.LookRotation(r.next <= r.backUntil ? -to : to, Vector3.up);
                    t.rotation = Quaternion.RotateTowards(t.rotation, look, 95f * dt * Mathf.Max(1f, v / 3f));
                }
                if (d > step) { t.position += to / d * step; return true; }
                t.position = r.path[r.next++]; step -= d;
            }
            return r.next < r.path.Count;
        }

        bool SomeoneInFront(Transform car, float dir)
        {
            foreach (var p in _pool)
            {
                if (!p.Outside || p.HiddenOutside || !p.gameObject.activeInHierarchy) continue;
                var d = car.InverseTransformPoint(p.transform.position);
                if (Mathf.Abs(d.x) < 1.3f && d.z * dir > 1.5f && d.z * dir < 4.6f) return true;
            }
            return false;
        }

        /// <summary>
        /// People keep left, two of them side by side, so that those coming and those going don't walk through each other.
        /// <paramref name="path"/> leads to the door; <paramref name="side"/>: +1 the right one of the two. At the car
        /// (<paramref name="free"/> metres from the start) and at the door they are on the path itself.
        /// </summary>
        List<Vector3> KeepLeft(List<Vector3> path, bool coming, float side, float free)
        {
            if (path == null) return null;
            float metres = (coming ? -0.48f : 0.48f) + 0.27f * side;
            var o = new List<Vector3> { path[0] };
            for (int i = 1; i < path.Count; i++) // in steps, so that the change is gradual
            {
                int n = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(path[i - 1], path[i]) / 0.75f));
                for (int k = 1; k <= n; k++) o.Add(Vector3.Lerp(path[i - 1], path[i], k / (float)n));
            }
            float length = 0f, at = 0f;
            for (int i = 1; i < o.Count; i++) length += Vector3.Distance(o[i - 1], o[i]);
            var line = o.ToArray();
            for (int i = 0; i < o.Count - 1; i++)
            {
                if (i > 0) at += Vector3.Distance(line[i - 1], line[i]);
                float w = Mathf.Min(free > 0f ? Mathf.Clamp01((at - free) / 3f) : 1f, Mathf.Clamp01((length - at - 4.5f) / 3f));
                var d = line[i + 1] - line[Mathf.Max(0, i - 1)]; d.y = 0f;
                if (d.sqrMagnitude < 0.0001f || i == 0) continue;
                d.Normalize();
                var right = Vector3.Cross(Vector3.up, d);
                var to = line[i] + right * (metres * w);
                if (w > 0f && _wayToDoor.Blocked(new Vector2(to.x, to.z))) to = line[i] + right * (metres * w * 0.3f); // along a wall: closer together
                foreach (var post in _routes.Posts) // in a gentle curve round it
                {
                    var from = to - new Vector3(post.x, to.y, post.y);
                    float along = Vector3.Dot(from, d), beside = Vector3.Dot(from, right);
                    if (Mathf.Abs(along) > 2f) continue;
                    float keep = 0.25f * (1f + Mathf.Cos(Mathf.PI * along / 2f));
                    if (Mathf.Abs(beside) < keep) to += right * ((beside < 0f ? -keep : keep) - beside);
                }
                o[i] = to;
            }
            // On the inside of a corner the shifted points fold back: leave those out.
            var smooth = new List<Vector3> { o[0] };
            for (int i = 1; i < o.Count - 1; i++)
            {
                var step = o[i] - smooth[smooth.Count - 1];
                var d = line[i + 1] - line[i - 1];
                if (step.sqrMagnitude > 0.04f && Vector3.Dot(step, d) > 0.5f * step.magnitude * d.magnitude) smooth.Add(o[i]);
            }
            smooth.Add(o[o.Count - 1]);
            for (int pass = 0; pass < 3; pass++) // no sudden turns; not at the car and in the doorway
            {
                var before = smooth[0];
                float gone = 0f;
                for (int i = 1; i < smooth.Count - 3; i++)
                {
                    var here = smooth[i];
                    gone += Vector3.Distance(before, here);
                    if (gone > free * 0.6f) smooth[i] = (before + 2f * here + smooth[i + 1]) * 0.25f;
                    before = here;
                }
            }
            return smooth;
        }
    }
}
