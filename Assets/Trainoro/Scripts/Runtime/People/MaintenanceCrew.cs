using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// MAINT-001 / MAINT-002: the shown hall's maintenance staff as figures in orange shirts. They walk to worn equipment
    /// (tables, room furniture, machines) in the simulation's repair order, items the manager called them to first. At
    /// the item they put a toolbox down, work with a spanner in hand (ratchet sounds, a progress bar over the item) and
    /// then move on; with nothing to do they wander. Worn items get a spanner marker. The manager can talk to them.
    /// Pure presentation: the repair itself happens in <see cref="FacilityState"/> at the day change. Driven by
    /// <see cref="ClubLifeDirector"/>.
    /// </summary>
    public sealed class MaintenanceCrew
    {
        /// <summary>At most this many workers are drawn (more can be hired; they all repair).</summary>
        public const int MaxShown = 3;
        /// <summary>Items below this condition (or called) get a visit; tiny wear is left for later.</summary>
        public const float VisitBelow = 97f;
        /// <summary>Items below this condition (or called) show a spanner.</summary>
        const float MarkBelow = 85f;

        enum Phase { Idle, Going, Waiting, Working } // KI-101: Waiting = at a table whose game isn't over yet

        sealed class Worker
        {
            public Person person;
            public string name;
            public Phase phase;
            public PlacedItem item;
            public Vector3 centre, spot;
            public float timer, workSeconds, goneSince, nextClick, startCondition;
            /// <summary>Sent by the manager's call: keeps the job until the work is done.</summary>
            public bool called;
            public GameObject toolbox, bar;
            public Transform fill;
            /// <summary>MAINT-005: at the item and set up (after stepping in to a table).</summary>
            public bool settled;
            public Vector3 lookAt;
            /// <summary>MAINT-005: the item's 3D object, jolted a little by each tool turn (restored after).</summary>
            public Transform view;
            public Quaternion viewRotation;
            public float joltAt;
            public Vector3 joltAxis;
        }

        readonly ClubLifeDirector _director;
        readonly Transform _root;
        readonly List<Worker> _workers = new List<Worker>();
        readonly List<Person> _bodies = new List<Person>();
        readonly List<string> _names = new List<string>();
        readonly List<GameObject> _markers = new List<GameObject>();
        readonly List<PlacedItem> _todo = new List<PlacedItem>();
        readonly List<PlacedItem> _marked = new List<PlacedItem>();
        /// <summary>Calls not yet given to a worker.</summary>
        readonly List<PlacedItem> _calls = new List<PlacedItem>();
        FacilityState _watched;
        float _nextPlan;
        Material _metal, _boxRed, _dark;
        GameObject _spanner;
        static Sprite _square, _squareLeft;

        /// <summary>MAINT-003: something to tell the player (a breakdown in the shown hall).</summary>
        public static event System.Action<string> Notice;

        public MaintenanceCrew(ClubLifeDirector director, Transform parent)
        {
            _director = director;
            _root = new GameObject("MaintenanceCrew").transform;
            _root.SetParent(parent, false);
        }

        /// <summary>Workers drawn now (for tests / checks).</summary>
        public int Shown => _workers.Count;

        /// <summary>The workers' figures in the hall (the manager can talk to them).</summary>
        public IEnumerable<Person> People { get { foreach (var w in _workers) yield return w.person; } }

        public bool IsWorker(Person p) => Find(p) != null;

        Worker Find(Person p)
        {
            foreach (var w in _workers) if (w.person == p) return w;
            return null;
        }

        /// <summary>The hall changed (or its NavMesh): everyone goes and comes back fresh.</summary>
        public void Reset()
        {
            foreach (var w in _workers) { Free(w); w.person.Despawn(); }
            _workers.Clear();
            foreach (var m in _markers) m.SetActive(false);
            _marked.Clear();
            _calls.Clear();
            _nextPlan = 0f;
        }

        void Watch(FacilityState f)
        {
            if (f == _watched) return;
            if (_watched != null) { _watched.StaffCalled -= OnCalled; _watched.Breakdown -= OnBreakdown; }
            _watched = f;
            _calls.Clear();
            if (_watched != null) { _watched.StaffCalled += OnCalled; _watched.Breakdown += OnBreakdown; }
        }

        void OnBreakdown(PlacedItem item)
        {
            if (_watched == null || item == null) return;
            var room = _watched.RoomOfItem(item);
            string where = room != null && !string.IsNullOrEmpty(room.Name) ? $" in the {room.Name}" : "";
            Notice?.Invoke(BreakdownMessage(item.Definition.displayName, where, item.Condition, _watched.MaintenanceStaff,
                                            WalkModeController.Instance != null && WalkModeController.Instance.Active));
        }

        /// <summary>What the toast says when something breaks (public for tests).</summary>
        public static string BreakdownMessage(string item, string where, float condition, int staff, bool walking)
        {
            string head = $"Breakdown: the {item}{where} is down to {condition:0}%" + (condition < PlacedItem.BrokenBelow ? " and out of use." : ".");
            if (staff <= 0) return head + (walking ? (PointerInput.TouchMode ? " Fix it yourself, or hire maintenance staff." : " Fix it yourself (F), or hire maintenance staff.") : " Fix it yourself in walk mode, or hire maintenance staff.");
            return head + (walking ? (PointerInput.TouchMode ? " The staff will get to it, or fix it yourself / call them over (STAFF)." : " The staff will get to it, or fix it yourself (F) / call them over (G).") : " The staff will get to it.");
        }

        void OnCalled(PlacedItem item)
        {
            foreach (var w in _workers) if (w.item == item && w.phase != Phase.Idle) { w.called = true; return; } // MAINT-009: someone is on it already
            if (!_calls.Contains(item)) _calls.Add(item);
            _nextPlan = 0f; // react now
        }

        /// <summary>A worker is on (or was sent to) this item because of a call.</summary>
        bool CalledJob(PlacedItem item)
        {
            if (_calls.Contains(item)) return true;
            foreach (var w in _workers) if (w.called && w.item == item) return true;
            return false;
        }

        public void Update(FacilityState f, float speed)
        {
            if (f == null) return;
            Watch(f);
            foreach (var w in _workers) w.person.SetSpeedFactor(speed);
            Billboard();
            if (speed <= 0f)
            {
                // Paused: hiring still shows the workers (frozen) and the markers still follow the equipment.
                if (Time.unscaledTime < _nextPlan) return;
                _nextPlan = Time.unscaledTime + 0.5f;
                Staff(f);
                Mark(f);
                return;
            }

            float dt = Time.deltaTime * speed;
            foreach (var w in _workers)
            {
                if (w.timer > 0f) w.timer -= dt;
                if (w.phase == Phase.Working)
                {
                    Work(w, f);
                    continue;
                }
                // KI-101: beside a table in play: start once the game is over (a routine visit gives up after a while).
                if (w.phase == Phase.Waiting)
                {
                    if (!_director.TableBusy(w.item)) Arrive(w);
                    else if (!w.called && Time.time - w.goneSince > MaxWait) Free(w);
                    continue;
                }
                // Couldn't get there (blocked): give up and plan again.
                if (w.phase == Phase.Going && Time.time - w.goneSince > 25f) Free(w);
                // Close enough: someone (often the manager who called) may stand on the exact spot.
                if (w.phase == Phase.Going)
                {
                    var gap = w.person.transform.position - w.spot;
                    gap.y = 0f;
                    if (gap.sqrMagnitude < 1f) Arrive(w);
                }
            }

            if (Time.unscaledTime < _nextPlan) return;
            _nextPlan = Time.unscaledTime + 0.5f;
            Staff(f);
            Plan(f);
            Mark(f);
            PlaceCones(f);
        }

        // ---------------------------------------------------------------- Staff on show

        void Staff(FacilityState f)
        {
            int want = Mathf.Min(f.MaintenanceStaff, MaxShown);
            while (_workers.Count > want)
            {
                var w = _workers[_workers.Count - 1];
                Free(w);
                w.person.Despawn();
                _workers.RemoveAt(_workers.Count - 1);
            }
            while (_workers.Count < want)
            {
                int n = _workers.Count;
                while (_bodies.Count <= n)
                {
                    var body = _director.CreateWorker(_root, _bodies.Count);
                    body.UseRacket(true, Spanner()); // the hand holds a spanner instead of a bat (shown while working)
                    _bodies.Add(body);
                    _names.Add(NameGenerator.FirstName(Random.Range(0, 10000), _director.WorkerFemale(_bodies.Count - 1))); // CHAR-007
                }
                var p = _bodies[n];
                p.Spawn(_director.Door, false, _director.StaffShirt);
                p.SetBatVisible(false);
                p.DisplayName = $"{_names[n]} · maintenance";
                var w = new Worker { person = p, name = _names[n], phase = Phase.Idle, timer = Random.Range(0f, 2f) };
                w.toolbox = Toolbox();
                w.bar = Bar(out w.fill);
                _workers.Add(w);
            }
        }

        // ---------------------------------------------------------------- Jobs

        void Plan(FacilityState f)
        {
            _todo.Clear();
            foreach (var i in f.RepairOrder()) if (f.IsCalled(i) || i.Condition < VisitBelow) _todo.Add(i);

            // A worker whose item was sold or moved stops. One repaired meanwhile (days are short) still gets the visit
            // and the work: that is the repair the day change just booked.
            foreach (var w in _workers)
                if (w.phase != Phase.Idle && !Holds(f, w.item)) Free(w);

            // The manager's calls first: the nearest worker not already answering a call drops what they're doing.
            for (int c = _calls.Count - 1; c >= 0; c--)
            {
                var item = _calls[c];
                if (!Holds(f, item) || !_director.ItemCentre(item, out var at)) { _calls.RemoveAt(c); continue; }
                Worker best = null;
                float bestD = float.MaxValue;
                foreach (var w in _workers)
                {
                    if (w.called) continue;
                    float d = (w.person.transform.position - at).sqrMagnitude + (w.phase == Phase.Idle ? 0f : 400f); // idle ones first
                    if (d < bestD) { bestD = d; best = w; }
                }
                if (best == null) break; // everyone is answering a call: the rest wait
                _calls.RemoveAt(c);
                if (best.phase != Phase.Idle) Free(best);
                Send(best, item, true);
            }

            foreach (var w in _workers)
            {
                if (w.phase != Phase.Idle || w.person.Stepping) continue; // still stepping back out from a table
                var item = NextJob(w);
                if (item != null && Send(w, item, false)) continue;
                if (w.timer <= 0f && _director.RandomHallPoint(out var wander))
                {
                    w.person.WalkTo(wander, null);
                    w.timer = Random.Range(6f, 12f); // stroll, then stand a while
                }
            }
        }

        bool Send(Worker w, PlacedItem item, bool called)
        {
            if (!_director.ItemSpot(item, w.person.transform.position, out var spot, out var centre)) return false;
            w.phase = Phase.Going;
            w.item = item;
            w.centre = centre;
            w.spot = spot;
            w.called = called;
            w.startCondition = item.Condition;
            w.goneSince = Time.time;
            var worker = w;
            w.person.WalkTo(spot, _ =>
            {
                if (worker.phase != Phase.Going || worker.item != item) return;
                Arrive(worker);
            });
            return true;
        }

        void Arrive(Worker w)
        {
            w.person.StandFacing(w.centre); // stops walking (also when stopped short of a blocked spot)
            if (_director.TableBusy(w.item))
            {
                // KI-101: never into a game: wait beside the table until it is over (no new game starts there meanwhile).
                if (w.phase != Phase.Waiting) w.goneSince = Time.time;
                w.phase = Phase.Waiting;
                return;
            }
            w.phase = Phase.Working;
            w.settled = false;
            w.lookAt = w.centre;
            // The more worn, the longer the job (4–9 s at 1×); the clock starts once set up.
            w.workSeconds = Mathf.Clamp(3f + (100f - w.startCondition) * 0.1f, 4f, 9f);
            w.timer = w.workSeconds;
            // MAINT-005: the NavMesh ends at the table's play area; step in and kneel right beside the table, by a leg.
            if (_director.TableWorkPoint(w.item, w.person.transform.position, out var at, out var look))
            {
                w.lookAt = look;
                w.person.StepTo(at, look);
            }
        }

        /// <summary>At the item: kneel or stand to it, toolbox down, spanner out, progress bar on.</summary>
        void Settle(Worker w)
        {
            w.settled = true;
            w.timer = w.workSeconds;
            w.nextClick = Time.time + 0.4f;
            w.person.TalkTowards(w.lookAt, 1000f, true, KneelFor(w.item.Definition)); // MAINT-004: kneel at low items, hands busy at high ones
            w.person.SetBatVisible(true);              // spanner in hand
            var t = w.person.transform;
            var face = w.lookAt - t.position;
            face.y = 0f;
            var rot = face.sqrMagnitude > 0.001f ? Quaternion.LookRotation(face, Vector3.up) : t.rotation;
            w.toolbox.transform.SetPositionAndRotation(t.position + rot * new Vector3(-0.55f, 0f, 0.2f), rot); // left: the kneeling leg goes back on the right
            w.toolbox.SetActive(true);
            if (Audible(w)) ClubAudio.Play(Sfx.ToolboxDown, w.toolbox.transform.position); // AUD-003
            w.bar.SetActive(true);
            // MAINT-005: low hall equipment (a table) visibly takes the work: a small jolt with each turn of the spanner.
            w.view = KneelFor(w.item.Definition) ? _director.ItemView(w.item) : null;
            if (w.view != null) w.viewRotation = w.view.localRotation;
            w.joltAt = -10f;
        }

        void Work(Worker w, FacilityState f)
        {
            if (!w.settled)
            {
                if (w.person.Stepping) { w.timer = w.workSeconds; return; }
                Settle(w);
            }
            Jolt(w);
            float progress = 1f - Mathf.Clamp01(w.timer / Mathf.Max(0.1f, w.workSeconds));
            w.bar.transform.position = w.centre + Vector3.up * (MarkerHeight(w.item) - 0.38f);
            w.fill.localScale = new Vector3(Mathf.Max(0.001f, progress), 1f, 1f);
            if (Time.time >= w.nextClick)
            {
                if (Audible(w)) ClubAudio.Play(Random.value < 0.25f ? Sfx.ToolKnock : Sfx.Tool, w.centre + Vector3.up * 0.8f); // AUD-003
                w.joltAt = Time.time;
                w.joltAxis = new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)).normalized;
                w.nextClick = Time.time + Random.Range(0.55f, 1.1f);
            }
            if (w.timer > 0f) return;
            if (w.called && w.item != null)
                WalkModeController.Instance?.Say(FinishCalled(w, f));
            Free(w);
        }

        /// <summary>MAINT-009: the job the manager asked for is done: a new item, or the repair counts now; what to say.</summary>
        string FinishCalled(Worker w, FacilityState f)
        {
            if (f.IsReplaceCalled(w.item)) return _director.StaffReplace(w.item, w.name);
            f.StaffRepairNow(w.item);
            return RepairedMessage(w.name, w.item.Definition.displayName, w.startCondition, w.item.Condition);
        }

        /// <summary>What a called worker says at the end (public for tests).</summary>
        public static string RepairedMessage(string worker, string item, float before, float after) =>
            after > before + 0.4f ? $"{worker} repaired the {item}: {before:0}% → {after:0}%."
                                  : $"The staff have no repair time left today: the {item} is first in line tomorrow.";

        /// <summary>Tool sounds near the manager in walk mode, or when the camera is close (DR-029: no hall-wide noise).</summary>
        bool Audible(Worker w)
        {
            var pos = w.person.transform.position;
            var walk = WalkModeController.Instance;
            if (walk != null && walk.Active && walk.Manager != null) return (walk.Manager.transform.position - pos).sqrMagnitude < 12f * 12f;
            var cam = Camera.main;
            return cam != null && (cam.transform.position - pos).sqrMagnitude < 14f * 14f;
        }

        /// <summary>MAINT-005: the item rocks by up to 1.2° right after a tool click, settling within 0.3 s.</summary>
        static void Jolt(Worker w)
        {
            if (w.view == null) return;
            float k = (Time.time - w.joltAt) / 0.3f;
            float deg = k < 1f ? Mathf.Sin(k * Mathf.PI * 3f) * (1f - k) * 1.2f : 0f;
            w.view.localRotation = w.viewRotation * Quaternion.AngleAxis(deg, w.joltAxis);
        }

        void Free(Worker w)
        {
            if (w.settled && w.toolbox != null && w.toolbox.activeSelf && Audible(w))
                ClubAudio.Play(Sfx.ToolboxUp, w.toolbox.transform.position); // AUD-003
            if (w.view != null) w.view.localRotation = w.viewRotation;
            w.view = null;
            w.settled = false;
            w.person.StopActing();
            w.person.StepBack(w.spot); // MAINT-005: out from beside the table onto the NavMesh
            w.person.SetBatVisible(false);
            if (w.toolbox != null) w.toolbox.SetActive(false);
            if (w.bar != null) w.bar.SetActive(false);
            w.phase = Phase.Idle;
            w.item = null;
            w.called = false;
            w.timer = 0f;
        }

        static bool Holds(FacilityState f, PlacedItem item)
        {
            if (item == null) return false;
            foreach (var i in f.AllItems()) if (i == item) return true;
            return false;
        }

        /// <summary>The first item in the repair order no other worker is on; KI-101: one nobody is playing at first.</summary>
        PlacedItem NextJob(Worker me)
        {
            PlacedItem busy = null;
            foreach (var i in _todo)
            {
                if (_calls.Contains(i)) continue; // waits for the next free worker as a call
                if (_director.MatchTableBusy(i)) continue; // KI-101: not during a home match
                bool taken = false;
                foreach (var w in _workers) if (w != me && w.item == i) { taken = true; break; }
                if (taken) continue;
                if (!_director.TableBusy(i)) return i;
                if (busy == null) busy = i; // in play: only if there is nothing else to do (then wait for the game to end)
            }
            return busy;
        }

        // ---------------------------------------------------------------- Out of order (MAINT-004)

        /// <summary>Low items (tables, benches, floor machines' bases…) are repaired kneeling; wall and tall ones standing.</summary>
        public static bool KneelFor(EquipmentDefinition def) => def != null && !def.onWall && def.heightRange.y < 1.3f;

        /// <summary>A worker is at work on this item, or arriving at it.</summary>
        public bool Repairing(PlacedItem item)
        {
            if (item == null) return false;
            foreach (var w in _workers)
            {
                if (w.item != item) continue;
                if (w.phase == Phase.Working) return true;
                if (w.phase == Phase.Going && !_director.TableBusy(item) // KI-101: a game in play is never stopped
                    && (w.person.transform.position - w.spot).sqrMagnitude < 2.5f * 2.5f) return true;
            }
            return false;
        }

        /// <summary>KI-101: a worker is on the way to this item or waiting beside it for its game to end.</summary>
        public bool Reserved(PlacedItem item)
        {
            if (item == null) return false;
            foreach (var w in _workers) if (w.item == item && (w.phase == Phase.Going || w.phase == Phase.Waiting)) return true;
            return false;
        }

        /// <summary>KI-101: how long a routine visit waits beside a table in play before trying another job (s).</summary>
        const float MaxWait = 90f; // a squad game lasts up to 72 s

        /// <summary>
        /// MAINT-004: a table nobody may play on: broken (below <see cref="PlacedItem.BrokenBelow"/>), or being repaired by
        /// a worker or the manager.
        /// </summary>
        public bool OutOfOrder(PlacedItem item)
        {
            if (item == null || !item.Definition.isTable) return false;
            if (item.Broken || Repairing(item)) return true;
            var walk = WalkModeController.Instance;
            return walk != null && walk.FixingItem == item;
        }

        readonly List<GameObject> _cones = new List<GameObject>();
        Mesh _coneMesh;
        Material _orange;

        /// <summary>Two warning cones at opposite corners of every out-of-order table.</summary>
        void PlaceCones(FacilityState f)
        {
            int n = 0;
            var view = _director.HallView;
            if (view != null)
                foreach (var i in f.Layout.Items)
                {
                    if (!OutOfOrder(i) || !_director.ItemCentre(i, out var c)) continue;
                    var fp = i.Definition.FootprintFor(i.Rotation);
                    var r = view.transform.right * (fp.x * HallLayout.CellSize * 0.5f + 0.2f);
                    var z = view.transform.forward * (fp.y * HallLayout.CellSize * 0.5f + 0.2f);
                    foreach (var at in new[] { c + r + z, c - r - z })
                    {
                        while (_cones.Count <= n) _cones.Add(Cone());
                        _cones[n].transform.position = at;
                        _cones[n].SetActive(true);
                        n++;
                    }
                }
            for (int k = n; k < _cones.Count; k++) _cones[k].SetActive(false);
        }

        GameObject Cone()
        {
            if (_director.coneModel != null) return Model(_director.coneModel, "WarningCone"); // ART-011
            if (_coneMesh == null) _coneMesh = ConeMesh(0.13f, 0.46f, 16);
            var orange = Mat(ref _orange, new Color(1f, 0.42f, 0.05f), "ConeOrange");
            var go = new GameObject("WarningCone");
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = _coneMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = orange;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Cube("Base", go.transform, new Vector3(0f, 0.012f, 0f), new Vector3(0.32f, 0.024f, 0.32f), orange);
            go.SetActive(false);
            return go;
        }

        /// <summary>A simple cone (side only; the base plate covers the bottom).</summary>
        static Mesh ConeMesh(float radius, float height, int sides)
        {
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int s = 0; s < sides; s++)
            {
                float a0 = s * Mathf.PI * 2f / sides, a1 = (s + 1) * Mathf.PI * 2f / sides;
                int b = v.Count;
                v.Add(new Vector3(Mathf.Cos(a0) * radius, 0.02f, Mathf.Sin(a0) * radius));
                v.Add(new Vector3(0f, height, 0f));
                v.Add(new Vector3(Mathf.Cos(a1) * radius, 0.02f, Mathf.Sin(a1) * radius));
                t.Add(b); t.Add(b + 1); t.Add(b + 2);
            }
            var m = new Mesh { name = "WarningCone" };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        // ---------------------------------------------------------------- Talking (MAINT-002)

        /// <summary>The manager talks to a worker: they say what they're on and how the work is going.</summary>
        public string TalkTo(Person p, Vector3 manager, FacilityState f)
        {
            var w = Find(p);
            if (w == null || f == null) return null;
            if (w.phase == Phase.Idle)
            {
                p.TurnToFace(manager);
                p.TalkTowards(manager, 2.5f);
            }
            int waiting = 0;
            foreach (var i in f.RepairOrder()) if ((f.IsCalled(i) || i.Condition < VisitBelow) && i != w.item) waiting++;
            return StaffLine(w.name, w.phase == Phase.Working ? 2 : w.phase == Phase.Waiting ? 3 : w.phase == Phase.Going ? 1 : 0,
                             w.item != null ? w.item.Definition.displayName : null, w.item != null ? w.item.Condition : 100f,
                             waiting, f.MaintenanceStaff, f.StaffRepairPerDay < f.DailyWearPoints - 0.01f, f.BrokenItems);
        }

        /// <summary>
        /// What a worker says (public for tests). <paramref name="doing"/>: 0 idle, 1 on the way, 2 working, 3 waiting for a game to end.
        /// </summary>
        public static string StaffLine(string name, int doing, string item, float condition, int waiting, int staff, bool behind, int broken)
        {
            string job = doing == 2 && item != null ? $"\"Fixing the {item}, nearly done.\""
                       : doing == 3 && item != null ? $"\"Waiting for the game on the {item} to finish ({condition:0}%).\""
                       : doing == 1 && item != null ? $"\"On my way to the {item} ({condition:0}%).\""
                       : waiting > 0 ? "\"Just finished a job.\""
                       : $"\"All quiet: everything is above {VisitBelow:0}%.\"";
            string list = waiting > 0 ? $" \"{waiting} more {(waiting == 1 ? "job" : "jobs")} on the list.\"" : "";
            string help = behind ? $" \"Things wear out faster than {(staff == 1 ? "I" : $"the {staff} of us")} can fix them. We could use another pair of hands.\"" : "";
            string down = broken > 0 ? $" \"{broken} {(broken == 1 ? "machine is" : "machines are")} broken and won't work until we fix {(broken == 1 ? "it" : "them")}.\"" : "";
            return $"{name} (maintenance): {job}{list}{help}{down}";
        }

        // ---------------------------------------------------------------- Markers

        static float MarkerHeight(PlacedItem i) => i == null ? 1.55f : Mathf.Max(1.55f, i.Definition.heightRange.y + 0.55f);

        void Mark(FacilityState f)
        {
            _marked.Clear();
            foreach (var i in f.AllItems()) if (i.Condition < MarkBelow || f.IsCalled(i) || CalledJob(i)) _marked.Add(i);
            for (int n = 0; n < _marked.Count; n++)
            {
                while (_markers.Count <= n) _markers.Add(MakeMarker());
                var m = _markers[n];
                var i = _marked[n];
                if (!_director.ItemCentre(i, out var centre)) { m.SetActive(false); continue; }
                m.transform.position = centre + Vector3.up * MarkerHeight(i);
                var disc = m.GetComponent<SpriteRenderer>();
                disc.color = f.IsCalled(i) || CalledJob(i) ? new Color(1f, 0.55f, 0.05f, 0.95f)    // called: staff on the way
                           : i.Broken || i.Condition < 50f ? new Color(0.85f, 0.15f, 0.12f, 0.95f) // broken / badly worn
                           : new Color(0.95f, 0.75f, 0.1f, 0.95f);                                 // worn
                m.SetActive(true);
            }
            for (int n = _marked.Count; n < _markers.Count; n++) _markers[n].SetActive(false);
        }

        GameObject MakeMarker()
        {
            var go = new GameObject("WornMarker");
            go.transform.SetParent(_root, false);
            go.transform.localScale = Vector3.one * 0.5f;
            var disc = go.AddComponent<SpriteRenderer>();
            disc.sprite = CameraIcons.Disc();
            var icon = new GameObject("Spanner");
            icon.transform.SetParent(go.transform, false);
            icon.transform.localScale = Vector3.one * 0.7f;
            icon.transform.localPosition = new Vector3(0f, 0f, -0.01f);
            var sr = icon.AddComponent<SpriteRenderer>();
            sr.sprite = CameraIcons.Spanner();
            sr.sortingOrder = 1;
            go.SetActive(false);
            return go;
        }

        void Billboard()
        {
            var cam = Camera.main;
            if (cam == null) return;
            var rot = cam.transform.rotation;
            foreach (var m in _markers) if (m.activeSelf) m.transform.rotation = rot;
            foreach (var w in _workers) if (w.bar != null && w.bar.activeSelf) w.bar.transform.rotation = rot;
        }

        // ---------------------------------------------------------------- Props (made once, shared materials)

        Material Mat(ref Material m, Color c, string name)
        {
            if (m != null) return m;
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            m = lit != null ? new Material(lit) : new Material(_director.StaffShirt);
            m.name = name;
            m.color = c;
            return m;
        }

        GameObject Cube(string name, Transform parent, Vector3 pos, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        /// <summary>A spanner for the hand: held at the grip end, along the bat's axis.</summary>
        GameObject Spanner()
        {
            if (_spanner != null) return _spanner;
            if (_director.spannerModel != null) return _spanner = _director.spannerModel; // ART-011: a prefab, the person instantiates their own
            var metal = Mat(ref _metal, new Color(0.62f, 0.64f, 0.68f), "SpannerMetal");
            _spanner = new GameObject("SpannerModel");
            _spanner.transform.SetParent(_root, false);
            Cube("Handle", _spanner.transform, new Vector3(0f, 0.1f, 0f), new Vector3(0.018f, 0.2f, 0.008f), metal);
            Cube("JawL", _spanner.transform, new Vector3(-0.018f, 0.215f, 0f), new Vector3(0.012f, 0.04f, 0.01f), metal);
            Cube("JawR", _spanner.transform, new Vector3(0.018f, 0.215f, 0f), new Vector3(0.012f, 0.04f, 0.01f), metal);
            Cube("Bridge", _spanner.transform, new Vector3(0f, 0.2f, 0f), new Vector3(0.048f, 0.014f, 0.01f), metal);
            _spanner.SetActive(false); // a template: the person instantiates their own
            return _spanner;
        }

        /// <summary>ART-011: an instance of a repair prop model under the crew, hidden until used.</summary>
        GameObject Model(GameObject prefab, string name)
        {
            var go = Object.Instantiate(prefab, _root, false);
            go.name = name;
            go.SetActive(false);
            return go;
        }

        GameObject Toolbox()
        {
            if (_director.toolboxModel != null) return Model(_director.toolboxModel, "Toolbox"); // ART-011
            var red = Mat(ref _boxRed, new Color(0.75f, 0.1f, 0.08f), "ToolboxRed");
            var dark = Mat(ref _dark, new Color(0.12f, 0.12f, 0.13f), "ToolboxDark");
            var box = new GameObject("Toolbox");
            box.transform.SetParent(_root, false);
            Cube("Body", box.transform, new Vector3(0f, 0.09f, 0f), new Vector3(0.42f, 0.18f, 0.2f), red);
            Cube("Lid", box.transform, new Vector3(0f, 0.185f, 0f), new Vector3(0.43f, 0.015f, 0.21f), dark);
            Cube("HandleL", box.transform, new Vector3(-0.08f, 0.22f, 0f), new Vector3(0.015f, 0.06f, 0.015f), dark);
            Cube("HandleR", box.transform, new Vector3(0.08f, 0.22f, 0f), new Vector3(0.015f, 0.06f, 0.015f), dark);
            Cube("HandleTop", box.transform, new Vector3(0f, 0.25f, 0f), new Vector3(0.175f, 0.015f, 0.015f), dark);
            box.SetActive(false);
            return box;
        }

        /// <summary>A progress bar over the item being repaired (billboard).</summary>
        GameObject Bar(out Transform fill)
        {
            if (_square == null) _square = Square(new Vector2(0.5f, 0.5f));
            if (_squareLeft == null) _squareLeft = Square(new Vector2(0f, 0.5f));
            var bar = new GameObject("RepairBar");
            bar.transform.SetParent(_root, false);
            var bg = bar.AddComponent<SpriteRenderer>();
            bg.sprite = _square;
            bg.color = new Color(0f, 0f, 0f, 0.65f);
            bar.transform.localScale = new Vector3(0.62f, 0.09f, 1f);
            var f = new GameObject("Fill");
            f.transform.SetParent(bar.transform, false);
            f.transform.localPosition = new Vector3(-0.47f, 0f, -0.01f);
            var holder = new GameObject("Scale").transform; // scales from the left end
            holder.SetParent(f.transform, false);
            var fr = new GameObject("Bar").AddComponent<SpriteRenderer>();
            fr.transform.SetParent(holder, false);
            fr.transform.localScale = new Vector3(0.94f, 0.7f, 1f);
            fr.sprite = _squareLeft;
            fr.color = new Color(0.3f, 0.85f, 0.35f, 1f);
            fr.sortingOrder = 1;
            fill = holder;
            bar.SetActive(false);
            return bar;
        }

        static Sprite Square(Vector2 pivot)
        {
            var tex = new Texture2D(4, 4) { name = "CrewSquare", filterMode = FilterMode.Point };
            var px = new Color32[16];
            for (int i = 0; i < 16; i++) px[i] = new Color32(255, 255, 255, 255);
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, 4, 4), pivot, 4f); // 1 × 1 unit
        }
    }
}
