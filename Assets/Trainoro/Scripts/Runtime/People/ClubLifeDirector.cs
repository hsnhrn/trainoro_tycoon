using System.Collections.Generic;
using Trainoro.Simulation;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace Trainoro
{
    /// <summary>
    /// "Live picture" of the club (M3b, DR-014): placeholder people come in at the door in pairs, walk to a free table,
    /// play a rally, wait on benches when every table is busy, show mood bubbles and leave. How many pairs are in the
    /// hall follows the simulation (members, visitors, happiness) via <see cref="ClubLifeModel"/>; walking runs at a
    /// natural pace independent of the 5-second game day. Purely visual — nothing is simulated or saved here.
    /// STAFF-002: squad players (blue) train in pairs with their performance coach (red, no bat) beside the table;
    /// club coaches (red) walk from one member table to the next and stand beside it for a while.
    /// </summary>
    public class ClubLifeDirector : MonoBehaviour
    {
        [Header("Materials (set by the builder)")]
        public Material skinMaterial;
        public Material memberShirt;
        public Material visitorShirt;
        public Material batMaterial;
        public Material ballMaterial;

        [Header("Pacing (real seconds)")]
        public Vector2 playSeconds = new Vector2(25f, 45f);
        public float spawnInterval = 2.5f;
        public Vector2 moodInterval = new Vector2(9f, 18f);
        public float rallyHalfSeconds = 0.8f;

        class Pair
        {
            public Person a, b;
            public TableSlot table;
            public List<Seat> seats = new List<Seat>();
            public bool arrivedA, arrivedB;
            public float playUntil = -1f;
            public float since;
            public bool leaving;
            /// <summary>Squad training session (no moods, longer play, optional coach beside the table).</summary>
            public bool squad;
            public Person coach;
        }

        /// <summary>A club coach moving between member tables.</summary>
        class CoachWalker
        {
            public Person p;
            public TableSlot at;
            public float until;
            public bool leaving;
        }

        class TableSlot
        {
            public int itemId;
            public Vector3 spotA, spotB, centre;
            public SpaceTier tier;
            public bool reachable;
            public Pair pair;
            public GameObject ball;
            public float rallyT;
            public bool towardsB = true;
            public Vector3 coachSpot;
            /// <summary>Coach standing beside this table (squad coach or club coach), at most one.</summary>
            public Person coachAt;
        }

        class Seat
        {
            public Vector3 sit, approach, facing;
            public Pair taken;
        }

        ClubSimulation _sim;
        SimulationClock _clock;
        TrainingHallView _hall;
        NavMeshSurface _surface;
        readonly List<Person> _pool = new List<Person>();
        readonly List<Pair> _pairs = new List<Pair>();
        readonly Dictionary<int, TableSlot> _tables = new Dictionary<int, TableSlot>();
        readonly List<Seat> _seats = new List<Seat>();
        readonly Dictionary<Person, float> _nextMood = new Dictionary<Person, float>();
        Sprite[] _moodSprites;
        Vector3 _door;
        float _nextSpawn, _nextRefresh, _nextSquadSpawn;
        readonly List<CoachWalker> _walkers = new List<CoachWalker>();
        Material _squadShirt, _coachShirt;
        bool _layoutDirty = true;
        Transform _peopleRoot;

        public int PeopleInHall { get { int n = 0; foreach (var p in _pool) if (p.Current != Person.State.Pooled) n++; return n; } }
        public int PlayingTables { get { int n = 0; foreach (var t in _tables.Values) if (t.pair != null && t.pair.playUntil > 0) n++; return n; } }
        public int WaitingPeople { get { int n = 0; foreach (var s in _seats) if (s.taken != null) n++; return n; } }

        public void Bind(ClubSimulation simulation, SimulationClock clock, TrainingHallView hall)
        {
            _sim = simulation;
            _clock = clock;
            _hall = hall;
        }

        void Start()
        {
            if (_sim == null || _hall == null || _hall.State == null) { enabled = false; return; }
            _path = new NavMeshPath();
            BakeNavMesh();
            _door = _hall.transform.TransformPoint(_hall.gridOrigin + new Vector3(0.6f, 0f, _hall.gridSize.y * HallLayout.CellSize * 0.5f));
            if (NavMesh.SamplePosition(_door, out var hit, 2f, NavMesh.AllAreas)) _door = hit.position;
            _peopleRoot = new GameObject("People").transform;
            _peopleRoot.SetParent(transform, false);
            for (int i = 0; i < ClubLifeModel.MaxPeople + ClubLifeModel.MaxStaffShown; i++)
                _pool.Add(Person.Create(_peopleRoot, skinMaterial, memberShirt, batMaterial, i));
            _squadShirt = Tinted(memberShirt, new Color(0.2f, 0.45f, 0.95f), "SquadShirt");
            _coachShirt = Tinted(memberShirt, new Color(0.78f, 0.12f, 0.16f), "CoachShirt");
            _moodSprites = new[] { MoodSprite(Mood.Happy), MoodSprite(Mood.Neutral), MoodSprite(Mood.Unhappy) };

            var layout = _hall.State.Layout;
            layout.ItemAdded += OnLayoutChanged;
            layout.ItemMoved += OnLayoutChanged;
            layout.ItemRemoved += OnLayoutChanged;
            _sim.Restored += MarkDirty;
        }

        void OnDestroy()
        {
            if (_hall != null && _hall.State != null)
            {
                var layout = _hall.State.Layout;
                layout.ItemAdded -= OnLayoutChanged;
                layout.ItemMoved -= OnLayoutChanged;
                layout.ItemRemoved -= OnLayoutChanged;
            }
            if (_sim != null) _sim.Restored -= MarkDirty;
            if (_squadShirt != null) Destroy(_squadShirt);
            if (_coachShirt != null) Destroy(_coachShirt);
        }

        /// <summary>One shared runtime copy per role (2 extra materials in total), so batching stays as before.</summary>
        static Material Tinted(Material template, Color color, string name)
        {
            var m = template != null ? new Material(template) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.name = name;
            m.color = color;
            return m;
        }

        void OnLayoutChanged(PlacedItem _) => _layoutDirty = true;
        void MarkDirty() => _layoutDirty = true;

        /// <summary>Walkable area from the hall shell only (equipment carves itself out with NavMeshObstacles).</summary>
        void BakeNavMesh()
        {
            var shell = _hall.transform.Find("Shell");
            var go = new GameObject("HallNavMesh");
            go.transform.SetParent(shell != null ? shell : _hall.transform, false);
            _surface = go.AddComponent<NavMeshSurface>();
            _surface.collectObjects = CollectObjects.Volume;
            _surface.center = new Vector3(0f, 1f, 0f);
            _surface.size = new Vector3(_hall.gridSize.x * HallLayout.CellSize + 0.6f, 3f, _hall.gridSize.y * HallLayout.CellSize + 0.6f);
            _surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            _surface.layerMask = ~0;
            // Only the shell: temporarily hide placed equipment so it isn't baked in (it carves at runtime instead).
            var equipment = _hall.transform.Find("Equipment");
            bool was = equipment != null && equipment.gameObject.activeSelf;
            if (equipment != null) equipment.gameObject.SetActive(false);
            _surface.BuildNavMesh();
            if (equipment != null) equipment.gameObject.SetActive(was);
        }

        // ---------------------------------------------------------------- Frame

        void Update()
        {
            float speed = _clock == null ? 1f : _clock.IsPaused ? 0f : 1f + 0.3f * (_clock.Speed - 1f);
            foreach (var p in _pool) if (p.Current != Person.State.Pooled) p.SetSpeedFactor(speed);

            if (_layoutDirty || Time.time >= _nextRefresh) { RefreshSlots(); _nextRefresh = Time.time + 2f; }
            if (speed <= 0f) return; // paused: everyone freezes

            UpdatePairs();
            UpdateSquad(speed);
            UpdateClubCoaches();
            var f = _hall.State;
            int desired = ClubLifeModel.DesiredPairs(f.Tables, f.Members, f.Capacity, f.LastDayVisitors, f.MemberHappiness);
            int active = 0;
            foreach (var pr in _pairs) if (!pr.leaving) active++;
            if (active < desired && Time.time >= _nextSpawn)
            {
                SpawnPair(f);
                _nextSpawn = Time.time + spawnInterval / speed;
            }
            AnimateRallies(speed);
            UpdateMoods(f);
        }

        // ---------------------------------------------------------------- Tables & seats

        void RefreshSlots()
        {
            _layoutDirty = false;
            var layout = _hall.State.Layout;
            var seen = new HashSet<int>();
            foreach (var item in layout.Items)
            {
                if (!item.Definition.isTable) continue;
                seen.Add(item.Id);
                ClubLifeModel.PlaySpots(item.Rect, out var a, out var b);
                var spotA = Snap(ToWorld(a)); var spotB = Snap(ToWorld(b));
                if (!_tables.TryGetValue(item.Id, out var slot))
                {
                    slot = new TableSlot { itemId = item.Id };
                    _tables[item.Id] = slot;
                }
                bool moved = (slot.spotA - spotA).sqrMagnitude > 0.01f;
                slot.spotA = spotA; slot.spotB = spotB;
                slot.coachSpot = Snap(ToWorld(ClubLifeModel.CoachSpot(item.Rect)));
                if (moved) foreach (var w in _walkers) if (w.at == slot) w.until = 0f; // walk to the new spot
                slot.centre = (spotA + spotB) * 0.5f;
                slot.tier = item.Space;
                slot.reachable = Reachable(spotA) && Reachable(spotB);
                if (moved && slot.pair != null) SendHome(slot.pair); // table moved under them: game over
            }
            var gone = new List<int>();
            foreach (var kv in _tables) if (!seen.Contains(kv.Key)) gone.Add(kv.Key);
            foreach (var id in gone)
            {
                var slot = _tables[id];
                if (slot.pair != null) SendHome(slot.pair);
                if (slot.ball != null) Destroy(slot.ball);
                foreach (var w in _walkers) if (w.at == slot) { w.at = null; w.until = 0f; }
                _tables.Remove(id);
            }

            // Seats: rebuild when benches change (people sitting keep their seat object).
            var keep = new List<Seat>();
            foreach (var s in _seats) if (s.taken != null) keep.Add(s);
            _seats.Clear();
            _seats.AddRange(keep);
            foreach (var item in layout.Items)
            {
                if (item.Definition.id != "bench") continue;
                var list = ClubLifeModel.BenchSeats(item.Rect, out var facing2);
                var facing = _hall.transform.TransformDirection(new Vector3(facing2.x, 0, facing2.y));
                foreach (var p in list)
                {
                    var sit = ToWorld(p);
                    bool occupied = false;
                    foreach (var k in keep) if ((k.sit - sit).sqrMagnitude < 0.05f) occupied = true;
                    if (occupied) continue;
                    var approach = Snap(sit + facing * 0.45f);
                    if (Reachable(approach)) _seats.Add(new Seat { sit = sit, approach = approach, facing = facing });
                }
            }
        }

        Vector3 ToWorld(Vector2 hallMetres) =>
            _hall.transform.TransformPoint(_hall.gridOrigin + new Vector3(hallMetres.x, 0f, hallMetres.y));

        static Vector3 Snap(Vector3 p) => NavMesh.SamplePosition(p, out var hit, 0.6f, NavMesh.AllAreas) ? hit.position : p;

        NavMeshPath _path; // created in Start (Unity forbids it in field initializers)
        bool Reachable(Vector3 p) => NavMesh.CalculatePath(_door, p, NavMesh.AllAreas, _path) && _path.status == NavMeshPathStatus.PathComplete;

        TableSlot FreeTable()
        {
            TableSlot best = null;
            foreach (var t in _tables.Values)
                if (t.pair == null && t.reachable && (best == null || Random.value < 0.5f)) best = t;
            return best;
        }

        // ---------------------------------------------------------------- Pairs

        void SpawnPair(FacilityState f)
        {
            var a = FreePerson(); if (a == null) return;
            a.Spawn(_door, false, memberShirt); // reserve before picking the second
            var b = FreePerson();
            if (b == null) { a.Despawn(); return; }

            var pair = new Pair { a = a, b = b, since = Time.time };
            float visitorShare = ClubLifeModel.VisitorShare(f.Members, f.LastDayVisitors);
            bool visitors = Random.value < visitorShare;
            a.Spawn(_door, visitors, visitors ? visitorShirt : memberShirt);
            b.Spawn(_door, visitors, visitors ? visitorShirt : memberShirt);
            _nextMood[a] = Time.time + Random.Range(moodInterval.x, moodInterval.y);
            _nextMood[b] = Time.time + Random.Range(moodInterval.x, moodInterval.y);

            var table = FreeTable();
            if (table != null) GoToTable(pair, table);
            else if (!GoToSeats(pair)) { a.Despawn(); b.Despawn(); return; } // hall full and no bench space: nobody comes
            _pairs.Add(pair);
        }

        Person FreePerson()
        {
            foreach (var p in _pool) if (p.Current == Person.State.Pooled) return p;
            return null;
        }

        void GoToTable(Pair pair, TableSlot table)
        {
            ReleaseSeats(pair);
            pair.table = table;
            pair.since = Time.time;
            table.pair = pair;
            pair.arrivedA = pair.arrivedB = false;
            pair.playUntil = -1f;
            pair.a.StandUp(); pair.b.StandUp();
            pair.a.WalkTo(table.spotA, _ => { pair.arrivedA = true; pair.a.PlayFacing(table.centre); });
            pair.b.WalkTo(table.spotB, _ => { pair.arrivedB = true; pair.b.PlayFacing(table.centre); });
        }

        bool GoToSeats(Pair pair)
        {
            Seat s1 = null, s2 = null;
            foreach (var s in _seats)
            {
                if (s.taken != null) continue;
                if (s1 == null) s1 = s; else { s2 = s; break; }
            }
            if (s1 == null || s2 == null) return false;
            s1.taken = s2.taken = pair;
            pair.seats.Add(s1); pair.seats.Add(s2);
            pair.a.WalkTo(s1.approach, p => p.Sit(s1.sit, s1.facing));
            pair.b.WalkTo(s2.approach, p => p.Sit(s2.sit, s2.facing));
            return true;
        }

        void ReleaseSeats(Pair pair)
        {
            foreach (var s in pair.seats) if (s.taken == pair) s.taken = null;
            pair.seats.Clear();
        }

        void SendHome(Pair pair)
        {
            if (pair.leaving) return;
            pair.leaving = true;
            ReleaseSeats(pair);
            if (pair.coach != null)
            {
                if (pair.table != null && pair.table.coachAt == pair.coach) pair.table.coachAt = null;
                pair.coach.StandUp();
                pair.coach.WalkTo(_door, q => q.Despawn(), leaving: true);
            }
            if (pair.table != null)
            {
                if (pair.table.pair == pair) pair.table.pair = null;
                if (pair.table.ball != null) pair.table.ball.SetActive(false);
                pair.table = null;
            }
            foreach (var p in new[] { pair.a, pair.b })
            {
                p.StandUp();
                p.WalkTo(_door, q => q.Despawn(), leaving: true);
            }
        }

        void UpdatePairs()
        {
            for (int i = _pairs.Count - 1; i >= 0; i--)
            {
                var pair = _pairs[i];
                if (pair.leaving)
                {
                    bool coachGone = pair.coach == null || pair.coach.Current == Person.State.Pooled;
                    if (pair.a.Current == Person.State.Pooled && pair.b.Current == Person.State.Pooled && coachGone) _pairs.RemoveAt(i);
                    else if (Time.time - pair.since > 180f) // stuck guard
                    {
                        pair.a.Despawn(); pair.b.Despawn(); if (pair.coach != null) pair.coach.Despawn();
                        _pairs.RemoveAt(i);
                    }
                    continue;
                }
                if (pair.table != null)
                {
                    if (pair.playUntil < 0f && pair.arrivedA && pair.arrivedB)
                        pair.playUntil = Time.time + Random.Range(playSeconds.x, playSeconds.y) * (pair.squad ? 1.6f : 1f);
                    else if (pair.playUntil > 0f && Time.time >= pair.playUntil)
                        SendHome(pair);
                    else if (pair.playUntil < 0f && Time.time - pair.since > 120f)
                        SendHome(pair); // never got there (blocked): give up
                }
                else if (pair.seats.Count > 0)
                {
                    var table = FreeTable();
                    if (table != null) GoToTable(pair, table); // a table freed up: stop waiting
                }
            }
        }

        // ---------------------------------------------------------------- Staff (STAFF-002)

        void UpdateSquad(float speed)
        {
            var club = _sim.Club;
            int perf = 0;
            foreach (var c in club.Coaches) if (c.Role == CoachRole.Performance) perf++;
            int wanted = ClubLifeModel.SquadSessions(club.Players.Count, perf > 0);
            int active = 0;
            foreach (var pr in _pairs) if (pr.squad && !pr.leaving) active++;
            for (int i = _pairs.Count - 1; i >= 0 && active > wanted; i--) // squad shrank: end sessions
                if (_pairs[i].squad && !_pairs[i].leaving) { SendHome(_pairs[i]); active--; }
            if (active >= wanted || Time.time < _nextSquadSpawn) return;
            _nextSquadSpawn = Time.time + spawnInterval * 2f / Mathf.Max(0.01f, speed);
            int coachesShown = 0;
            foreach (var pr in _pairs) if (pr.squad && !pr.leaving && pr.coach != null) coachesShown++;
            SpawnSquadSession(lone: club.Players.Count == 1, coachAvailable: coachesShown < perf);
        }

        /// <param name="coachAvailable">A performance coach is not yet shown at another session (one figure per real coach).</param>
        void SpawnSquadSession(bool lone, bool coachAvailable)
        {
            var table = FreeTable();
            if (table == null) return; // squad doesn't queue on benches
            var a = FreePerson(); if (a == null) return;
            a.Spawn(_door, false, _squadShirt);
            var b = FreePerson();
            if (b == null) { a.Despawn(); return; }
            b.Spawn(_door, false, lone ? _coachShirt : _squadShirt); // a lone player trains with the coach
            var pair = new Pair { a = a, b = b, since = Time.time, squad = true };

            if (!lone && coachAvailable)
            {
                ReleaseCoachSpot(table);
                var c = FreePerson();
                if (c != null)
                {
                    c.Spawn(_door, false, _coachShirt);
                    c.SetBatVisible(false);
                    pair.coach = c;
                    table.coachAt = c;
                }
            }
            GoToTable(pair, table);
            if (pair.coach != null) pair.coach.WalkTo(table.coachSpot, p => p.PlayFacing(table.centre));
            _pairs.Add(pair);
        }

        /// <summary>A club coach standing at <paramref name="table"/> moves on (the squad's own coach takes the spot).</summary>
        void ReleaseCoachSpot(TableSlot table)
        {
            foreach (var w in _walkers)
                if (w.at == table) { w.at = null; w.until = 0f; }
            table.coachAt = null;
        }

        void UpdateClubCoaches()
        {
            int clubCoaches = 0;
            foreach (var c in _sim.Club.Coaches) if (c.Role == CoachRole.Club) clubCoaches++;
            int wanted = ClubLifeModel.VisibleClubCoaches(clubCoaches);

            int active = 0;
            for (int i = _walkers.Count - 1; i >= 0; i--)
            {
                var w = _walkers[i];
                if (w.leaving) { if (w.p.Current == Person.State.Pooled) _walkers.RemoveAt(i); continue; }
                active++;
            }
            for (int i = _walkers.Count - 1; i >= 0 && active > wanted; i--) // a coach was let go
            {
                var w = _walkers[i];
                if (w.leaving) continue;
                LeaveTable(w);
                w.leaving = true;
                w.p.StandUp();
                w.p.WalkTo(_door, q => q.Despawn(), leaving: true);
                active--;
            }
            if (active < wanted)
            {
                var p = FreePerson();
                if (p != null)
                {
                    p.Spawn(_door, false, _coachShirt);
                    p.SetBatVisible(false);
                    _walkers.Add(new CoachWalker { p = p });
                }
            }

            foreach (var w in _walkers)
            {
                if (w.leaving) continue;
                bool stale = w.at == null || w.at.pair == null || w.at.pair.squad || w.at.pair.leaving || w.at.coachAt != w.p;
                if (!stale && Time.time < w.until) continue;
                if (stale && w.at == null && Time.time < w.until) continue; // idle: look again shortly
                var next = MemberTableNeedingCoach(w.at);
                if (next == null)
                {
                    if (stale) { LeaveTable(w); w.until = Time.time + 4f; }
                    else w.until = Time.time + 8f; // nobody else to visit: stay a bit longer
                    continue;
                }
                LeaveTable(w);
                w.at = next;
                next.coachAt = w.p;
                w.until = Time.time + Random.Range(30f, 50f);
                var target = next;
                w.p.StandUp();
                w.p.WalkTo(target.coachSpot, q => q.PlayFacing(target.centre));
            }
        }

        static void LeaveTable(CoachWalker w)
        {
            if (w.at != null && w.at.coachAt == w.p) w.at.coachAt = null;
            w.at = null;
        }

        /// <summary>A reachable table where members are playing and no coach stands yet (prefers a different table).</summary>
        TableSlot MemberTableNeedingCoach(TableSlot current)
        {
            TableSlot best = null;
            foreach (var t in _tables.Values)
            {
                if (t == current || !t.reachable || t.coachAt != null) continue;
                if (t.pair == null || t.pair.squad || t.pair.leaving) continue;
                if (best == null || Random.value < 0.5f) best = t;
            }
            return best;
        }

        // ---------------------------------------------------------------- Rallies

        void AnimateRallies(float speed)
        {
            foreach (var t in _tables.Values)
            {
                bool playing = t.pair != null && t.pair.playUntil > 0f;
                if (!playing) { if (t.ball != null && t.ball.activeSelf) t.ball.SetActive(false); continue; }
                if (t.ball == null) t.ball = MakeBall();
                if (!t.ball.activeSelf) t.ball.SetActive(true);

                t.rallyT += Time.deltaTime * speed / rallyHalfSeconds;
                if (t.rallyT >= 1f)
                {
                    t.rallyT -= 1f;
                    t.towardsB = !t.towardsB;
                    (t.towardsB ? t.pair.a : t.pair.b).Swing(); // the player who just hit
                }
                var from = t.towardsB ? t.spotA : t.spotB;
                var to = t.towardsB ? t.spotB : t.spotA;
                var hitFrom = Vector3.Lerp(from, to, 0.13f) + Vector3.up * 0.95f;
                var hitTo = Vector3.Lerp(from, to, 0.87f) + Vector3.up * 0.95f;
                const float bounceAt = 0.72f;
                float u = t.rallyT;
                Vector3 pos;
                if (u < bounceAt)
                {
                    float k = u / bounceAt;
                    var bounce = Vector3.Lerp(hitFrom, hitTo, bounceAt);
                    bounce.y = from.y + 0.78f;
                    pos = Vector3.Lerp(hitFrom, bounce, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.28f);
                }
                else
                {
                    float k = (u - bounceAt) / (1f - bounceAt);
                    var bounce = Vector3.Lerp(hitFrom, hitTo, bounceAt);
                    bounce.y = from.y + 0.78f;
                    pos = Vector3.Lerp(bounce, hitTo, k) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 0.12f);
                }
                t.ball.transform.position = pos;
            }
        }

        GameObject MakeBall()
        {
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.name = "RallyBall";
            Destroy(ball.GetComponent<Collider>());
            ball.transform.SetParent(_peopleRoot, false);
            ball.transform.localScale = Vector3.one * 0.07f; // a little larger than real (4 cm) so it reads on a phone
            var r = ball.GetComponent<Renderer>();
            r.sharedMaterial = ballMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ball;
        }

        // ---------------------------------------------------------------- Moods

        void UpdateMoods(FacilityState f)
        {
            foreach (var pair in _pairs)
            {
                if (pair.leaving || pair.squad) continue; // moods are member / visitor happiness
                foreach (var p in new[] { pair.a, pair.b })
                {
                    if (!_nextMood.TryGetValue(p, out float next) || Time.time < next) continue;
                    _nextMood[p] = Time.time + Random.Range(moodInterval.x, moodInterval.y);
                    float happiness = p.IsVisitor ? f.VisitorHappiness : f.MemberHappiness;
                    var tier = pair.table != null ? pair.table.tier : SpaceTier.None;
                    var mood = ClubLifeModel.MoodFor(happiness, tier);
                    p.ShowMood(_moodSprites[(int)mood], 2.2f);
                }
            }
        }

        /// <summary>Round face icon drawn at runtime (no texture assets): green smile, yellow flat, red frown.</summary>
        static Sprite MoodSprite(Mood mood)
        {
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var face = mood == Mood.Happy ? new Color(0.35f, 0.85f, 0.4f) : mood == Mood.Neutral ? new Color(0.98f, 0.82f, 0.25f) : new Color(0.95f, 0.33f, 0.28f);
            var ink = new Color(0.12f, 0.12f, 0.14f);
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float dx = x - 31.5f, dy = y - 31.5f, r = Mathf.Sqrt(dx * dx + dy * dy);
                    Color c = Color.clear;
                    if (r < 30f) c = r > 27.5f ? Color.white : face;
                    // eyes
                    if ((new Vector2(x - 22, y - 40)).sqrMagnitude < 16f || (new Vector2(x - 42, y - 40)).sqrMagnitude < 16f) c = ink;
                    // mouth: smile / flat / frown between x 18..46
                    if (x >= 18 && x <= 46)
                    {
                        float m = (x - 32f) / 14f;
                        float my = mood == Mood.Happy ? 22f - (1f - m * m) * 7f : mood == Mood.Unhappy ? 15f + (1f - m * m) * 7f : 19f;
                        if (Mathf.Abs(y - my) < 2.2f) c = ink;
                    }
                    px[y * s + x] = c;
                }
            tex.SetPixels(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), s);
        }
    }
}
