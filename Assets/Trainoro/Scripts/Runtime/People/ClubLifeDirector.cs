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
    public partial class ClubLifeDirector : MonoBehaviour
    {
        [Header("Materials (set by the builder)")]
        public Material skinMaterial;
        public Material memberShirt;
        public Material visitorShirt;
        public Material batMaterial;
        [Tooltip("ART-009: the table tennis bat held in the right hand (grip centre at the root). Empty: the grey box bat.")]
        public GameObject batModel;
        [Tooltip("ART-011: repair props (set by Trainoro → People → Build Repair Props); empty = code-built placeholders.")]
        public GameObject toolboxModel, spannerModel, coneModel;
        public Material ballMaterial;

        /// <summary>One character body with its four role materials (set by the builder).</summary>
        [System.Serializable]
        public class CharacterBodyAsset
        {
            public GameObject prefab;
            [Tooltip("Coach look: preferred for coach figures, not used for members/visitors/squad.")]
            public bool coachBody;
            [Tooltip("Coach bodies only: the coach type it dresses (performance = tracksuit, club = polo).")]
            public CoachRole coachRole;
            public Material member, visitor, squad, coach;
            [Tooltip("CHAR-007: maintenance staff body (work clothes), only used for the maintenance crew.")]
            public bool staffBody;
            [Tooltip("CHAR-008 / SYS-002: a hall-staff body (receptionist, cleaner, café, physio), only used for that job.")]
            public bool hallStaff;
            public StaffJob hallJob;
            [Tooltip("A woman's body (names that fit).")]
            public bool female;
            [Tooltip("CHAR-007: the body's staff-orange material (any body; the crew falls back to member bodies).")]
            public Material staff;
            [Tooltip("DR-026: sportswear colours; members and visitors each get one of these.")]
            public Material[] kits = new Material[0];
        }

        [Header("Characters (M6, set by the builder; empty = capsules)")]
        public CharacterBodyAsset[] characters = new CharacterBodyAsset[0];
        public RuntimeAnimatorController characterController;
        [Tooltip("Off = capsule placeholders (e.g. for a performance comparison).")]
        public bool useCharacters = true;

        [Header("Personal moods (HAP-005)")]
        public MoodSettings moods = new MoodSettings();

        /// <summary>A person was tapped (null = tap on the hall away from people).</summary>
        public event System.Action<Person> PersonTapped;

        /// <summary>The club's life director in the scene (DR-029: people ask it whether their sounds are heard).</summary>
        public static ClubLifeDirector Instance { get; private set; }

        [Header("Changing room (M6 step 8)")]
        public ChangingRoomSettings changing = new ChangingRoomSettings();

        [Header("Room visits (ROOM-006)")]
        public RoomVisitSettings visits = new RoomVisitSettings();

        [Header("Pacing (real seconds)")]
        public Vector2 playSeconds = new Vector2(25f, 45f);
        public float spawnInterval = 2.5f;
        public Vector2 moodInterval = new Vector2(9f, 18f);
        public float rallyHalfSeconds = 0.8f;
        [Tooltip("ANIM-004: seconds the players of an interrupted game show it on their faces.")]
        public float interruptedMoodSeconds = 25f;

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
            /// <summary>TRAIN-001: a player's lesson with a coach (not one of the squad's own sessions).</summary>
            public bool lesson;
            public Person coach;
            /// <summary>Squad session with a performance coach who comes in once both players are at the table (KI-051).</summary>
            public bool coachDue;
            /// <summary>Real seconds when they started waiting (bench or standing); −1 = not waiting.</summary>
            public float waitStart = -1f;
            public List<StandSpot> standing = new List<StandSpot>();
            public bool turnedAway;
            /// <summary>LIFE-002: their time is up and they pick up their balls round this table.</summary>
            public TableSlot tidying;
            public float tidyUntil;
            /// <summary>REGION-001: one or both are Crown Bay robots.</summary>
            public bool robots;
            /// <summary>BUILD-004: drilling against the table's ball robot: one hits, the other collects balls; they swap once.</summary>
            public bool robotDrill;
            public bool bHits, swapped;
            public float swapAt = -1f, resume = -1f;
            public Person Hitter => bHits ? b : a;
            /// <summary>ANIM-004: real time their game was last interrupted by someone in the ball's way.</summary>
            public float interruptedAt = -999f;
            /// <summary>LIFE-001: still on the way to the entrance; <see cref="enter"/> runs once both are inside.</summary>
            public bool outside;
            public System.Action<Pair> enter;
        }

        class StandSpot
        {
            public Vector3 pos;
            public Pair taken;
        }

        /// <summary>A club coach moving between member tables.</summary>
        class CoachWalker
        {
            public Person p;
            public TableSlot at;
            public float until;
            public bool leaving;
            // KI-051: what the coach does while no table has players to coach.
            public bool idle;
            public Seat restSeat;   // sitting on a hall bench seat
            public Seat talkSeat;   // talking to the person waiting on this seat
            public TableSlot helping; // STAFF-007: second coach at a table
            public bool round;        // STAFF-007: on a round of the hall
        }

        enum RallyPhase { None, Serve, Rally, Missed, Blocked, Error }

        class TableSlot
        {
            /// <summary>KI-117: a missed ball stops at the first separator / wall it rolls into (last floor point on the NavMesh, where it stopped).</summary>
            public Vector3 courtLast, courtStop;
            /// <summary>KI-118: carves the gap between the table ends and the players' spots out of the walking map.</summary>
            public NavMeshObstacle lane;
            /// <summary>KI-118: two blocks beside each player's spot (4 in all): the spot is a pocket entered from behind.</summary>
            public NavMeshObstacle[] laneSides;
            public bool courtLastValid, courtStopped;
            public RallyPhase phase;
            public float phaseT;
            public Vector3 hitFrom, missFrom; // the last hit; the ball as it was tossed or missed
            public Vector3 blockedWay; // ANIM-004: where the ball goes after hitting someone in its way
            public float clearFor;    // ANIM-004: seconds the way between the players has been clear again
            public bool serve, aServed = true;
            public int hitsLeft;
            public int itemId;          // BUILD-010: the slot key (a room's table: RoomTableKey)
            public PlacedItem item;     // the table (hall floor or a training room)
            public Room room;           // its training room (null: the hall floor)
            public Vector3 spotA, spotB, centre;
            public SpaceTier tier;
            public bool reachable;
            public float cutOffAt = -1f; // KI-030: since when nobody can walk there; < 0: it can be reached
            public bool cutOffTold;
            public Pair pair;
            public GameObject ball;
            public float rallyT;
            public bool towardsB = true;
            public Vector3 coachSpot;
            public float coverage = 1f;
            /// <summary>Coach standing beside this table (squad coach or club coach), at most one.</summary>
            public Person coachAt;
            /// <summary>STAFF-007: someone across the table from the coach's place (a second coach, or staff on a round).</summary>
            public Person helper;
            public float coachCallAt, helperCallAt;
            /// <summary>BUILD-004: a ball robot is clamped on this table: where it shoots from, where the player stands
            /// (the far end), the robot's end, and where the partner waits (behind the robot end, out of the line).</summary>
            public bool robot;
            public Vector3 nozzle, hitSpot, robotEnd, asideSpot;
            /// <summary>MAINT-004: broken or being repaired: nobody plays here until it is fixed.</summary>
            public bool outOfOrder;
            /// <summary>TECH-002: the pair's session and the planned balls (null: the old random rally).</summary>
            public RallyPlanner planner;
            public Pair plannedFor;
            public Person plannedA, plannedB;
            public List<SessionBlock> plan;
            public float sessionStart;
            public int block = -1, robotStroke;
            /// <summary>The ball in flight (its hitter's shot), the receiver's planned answer, and where the ball lands.</summary>
            public Shot shot, next;
            public Vector3 land;
            /// <summary>TECH-010: the receiver's bat as it was when the ball was hit (the straight line the ball flies on), the
            /// planned ball's bounce time (0–1), and whether the next frame starts a new flight.</summary>
            public Vector3 lineTo;
            public float bounceU = RallyModel.BounceAt;
            public bool newFlight;
            /// <summary>A ball that went wrong, flown by the app's physics in its hitter's table frame.</summary>
            public BallPhysics phys;
            public TableFrame physFrame;
            /// <summary>TECH-003: a coach's lesson at this table, and play stopped for it (explaining, swapping places).</summary>
            public CoachSession coaching;
            public bool paused;
        }

        /// <summary>A changing-room bench seat or locker spot (markers under Annex/ChangingRoom).</summary>
        internal class ChangeSpot
        {
            public Vector3 approach, spot, facing;
            public bool bench;
            public Person taken;
        }

        /// <summary>ROOM-006: a place in a café, gym, physio room, office or shower room (markers under Annex/RoomSpots).</summary>
        internal class VisitSpot
        {
            public string kind;
            public Vector3 approach, spot, facing;
            public bool sit, standOn;
            public float lift;
            public Person taken;
            /// <summary>ROOM-007: in front of a club item on the hall floor (rebuilt with the hall's layout).</summary>
            public bool hall;
            /// <summary>ANIM-003: what is done there (clip, exact place, machine, prop, sounds); null = sit / stand.</summary>
            public Person.Activity activity;
            /// <summary>CAM-006: what you can do here yourself.</summary>
            public ClubService service;
            /// <summary>HR-001: a computer you can work at.</summary>
            public bool computer;
        }

        /// <summary>A place to wait in the foyer for a free changing spot (markers under Annex/Foyer, DR-027).</summary>
        class FoyerSpot
        {
            public Vector3 approach, spot, facing;
            public bool seat;
            public Person taken;
        }

        class Seat
        {
            public Vector3 sit, approach, facing;
            public Pair taken;
            /// <summary>A club coach resting here (KI-051); the seat isn't free for pairs meanwhile.</summary>
            public Person coach;
        }

        ClubSimulation _sim;
        SimulationClock _clock;
        TrainingHallView _hall;
        NavMeshSurface _surface;
        readonly List<Person> _pool = new List<Person>();
        readonly List<Pair> _pairs = new List<Pair>();
        readonly Dictionary<int, TableSlot> _tables = new Dictionary<int, TableSlot>();
        readonly List<Seat> _seats = new List<Seat>();
        Sprite[] _moodSprites;
        Vector3 _door;      // just inside the hall door (reachability checks)
        /// <summary>A NavMesh point just inside the hall door: the floor everyone can reach.</summary>
        public Vector3 HallDoorPoint => _door;
        Vector3 _entrance;  // where people appear and leave: the annex entrance (M6 ART-003), else the hall door
        float _nextSpawn, _nextRefresh, _nextSquadSpawn;
        readonly List<CoachWalker> _walkers = new List<CoachWalker>();
        readonly List<StandSpot> _standSpots = new List<StandSpot>();
        Vector3 _insideDoor;
        readonly List<ChangeSpot> _changeSpots = new List<ChangeSpot>();
        readonly List<VisitSpot> _visitSpots = new List<VisitSpot>();
        readonly List<FoyerSpot> _foyerSpots = new List<FoyerSpot>();
        readonly List<Person> _changeQueue = new List<Person>(); // first come, first served
        readonly List<bool> _spotIsBench = new List<bool>(), _spotIsFree = new List<bool>();
        float _nextTurnAway;
        int _pendingQuits, _pendingJoins, _nameSeed, _womanSeed;
        BuildModeController _build;
        Vector2 _pressPos;
        bool _pressValid;
        HappinessBreakdown _breakdown;
        string _quitAdvice;
        float _nextBreakdown;
        Material _squadShirt, _coachShirt;
        bool _layoutDirty = true;
        Transform _peopleRoot;
        // DR-029: what the player is listening to (the tapped person or table) and its marker.
        Person _focusPerson;
        int _focusTable = -1;
        FootprintMarker _focusMarker;

        /// <summary>Pace of the live picture (0 = paused); decoration elsewhere (SITE-001) follows it.</summary>
        public float LifeSpeed { get; private set; } = 1f;

        CharacterKit _kit;

        /// <summary>
        /// SITE-001: a figure for decoration outside the club's own pool (the neighbour hall's players), built like the
        /// club's people (same bodies and materials). Not ticked, tapped or heard by this director.
        /// </summary>
        public Person CreateExtraPerson(Transform parent, int index) =>
            Person.Create(parent, skinMaterial, memberShirt, batMaterial, 1000 + index, _kit, batModel);

        /// <summary>
        /// CAM-002: the manager's figure for walk mode: the first member body (street clothes, see
        /// <see cref="Person.BeginDriven"/>). Not in the pool, so it is never ticked, tapped or sent anywhere.
        /// </summary>
        public Person CreateManager(Transform parent)
        {
            // CHAR-009: the body the player chose (ManagerLook), else the first member body as before.
            var body = ManagerBody(ManagerLook.BodyIndex(CurrentLook.Body, ManagerBodyNames));
            int index = 0;
            if (_kit != null && body == null)
                for (int i = 0; i < 40; i++)
                {
                    var b = _kit.BodyFor(i);
                    if (b != null && !b.coach) { index = i; break; }
                }
            var p = Person.Create(parent, skinMaterial, memberShirt, batMaterial, index, _kit, batModel, body);
            p.name = "Manager";
            var agent = p.GetComponent<NavMeshAgent>();
            if (agent != null) agent.avoidancePriority = 10; // people step round the manager
            return p;
        }


        // ---------------------------------------------------------------- MAINT-001: the maintenance staff

        MaintenanceCrew _crew;
        Material _staffShirt;

        /// <summary>MAINT-001: a maintenance worker's figure (a member body in a hi-vis shirt, no bat); not in the pool.</summary>
        internal Person CreateWorker(Transform parent, int n)
        {
            int index = 1 + n, found = 0;
            if (_kit != null)
                for (int i = 1; i < 60; i++)
                {
                    var b = _kit.BodyFor(i);
                    if (b == null || b.coach) continue;
                    if (found++ == n + 1) { index = i; break; } // skip the manager's body (the first member body)
                }
            // CHAR-007: the work-clothes bodies when there are any (alternating), else a member body.
            var staffBody = _kit != null && _kit.staff.Count > 0 ? _kit.staff[n % _kit.staff.Count] : null;
            var p = Person.Create(parent, skinMaterial, memberShirt, batMaterial, index, _kit, batModel, staffBody);
            p.name = $"MaintenanceWorker_{n}";
            return p;
        }

        /// <summary>CHAR-007: maintenance worker <paramref name="n"/> has a woman's body (the work-clothes bodies alternate).</summary>
        internal bool WorkerFemale(int n) => _kit != null && _kit.staff.Count > 0 && _kit.staff[n % _kit.staff.Count].female;

        internal Material StaffShirt => _staffShirt != null ? _staffShirt : (_staffShirt = Tinted(memberShirt, new Color(1f, 0.55f, 0.05f), "StaffShirt"));
        internal Vector3 Door => _door;
        internal TrainingHallView HallView => _hall;

        /// <summary>MAINT-001: the item's centre, and a walkable spot beside it nearest to <paramref name="from"/>.</summary>
        /// <summary>
        /// MAINT-002: world centre (floor level) of any item of the shown hall: on the hall floor or room furniture
        /// (in the room's own grid). False if it isn't in this hall.
        /// </summary>
        internal bool ItemCentre(PlacedItem item, out Vector3 centre)
        {
            centre = default;
            if (_hall == null || _hall.State == null || item == null) return false;
            var fp = item.Definition.FootprintFor(item.Rotation);
            var room = _hall.State.RoomOfItem(item);
            if (room == null) { centre = _hall.CellToWorld(item.X, item.Y, fp); return true; }
            if (_roomsView == null) return false;
            centre = _roomsView.transform.TransformPoint(_roomsView.RoomItemCentre(room, item.X, item.Y, fp));
            return true;
        }

        internal bool ItemSpot(PlacedItem item, Vector3 from, out Vector3 spot, out Vector3 centre)
        {
            spot = default;
            if (!ItemCentre(item, out centre)) return false;
            var fp = item.Definition.FootprintFor(item.Rotation);
            var right = _hall.transform.right;
            var fwd = _hall.transform.forward;
            float hx = fp.x * HallLayout.CellSize * 0.5f + 0.45f, hz = fp.y * HallLayout.CellSize * 0.5f + 0.45f;
            // MAINT-002: room furniture is worked on from inside its room (a wall screen has the street behind it).
            var room = _hall.State != null ? _hall.State.RoomOfItem(item) : null;
            Vector3 towardRoom = Vector3.zero;
            if (room != null && _roomsView != null)
            {
                towardRoom = _roomsView.transform.TransformPoint(_roomsView.CentreOf(room)) - centre;
                towardRoom.y = 0f;
                towardRoom = towardRoom.sqrMagnitude > 1e-4f ? towardRoom.normalized : Vector3.zero;
            }
            float best = float.MaxValue;
            bool ok = false;
            foreach (var c in new[] { centre + right * hx, centre - right * hx, centre + fwd * hz, centre - fwd * hz, centre + towardRoom * 0.75f })
            {
                if (!NavMesh.SamplePosition(c, out var hit, 0.4f, NavMesh.AllAreas)) continue;
                if (room != null && !InRoom(room, hit.position)) continue;
                float d = (hit.position - from).sqrMagnitude;
                if (d < best) { best = d; spot = hit.position; ok = true; }
            }
            if (!ok && NavMesh.SamplePosition(centre + towardRoom * 0.75f, out var near, 1.6f, NavMesh.AllAreas)
                && (room == null || InRoom(room, near.position))) { spot = near.position; ok = true; }
            return ok;
        }

        /// <summary>MAINT-005: half the table's width (1.525 m) and how far a kneeling repairer stays from its edge.</summary>
        const float TableHalfWidth = 0.7625f, KneelGap = 0.42f, LegFromCentre = 0.85f;

        /// <summary>
        /// MAINT-005: where a repairer kneels at a table: right beside its long side, by the leg on the side they came
        /// from (the NavMesh spot is outside the whole play area, metres away). <paramref name="lookAt"/> is straight
        /// across at the table. False for anything that is not a table.
        /// </summary>
        internal bool TableWorkPoint(PlacedItem item, Vector3 from, out Vector3 point, out Vector3 lookAt)
        {
            point = lookAt = default;
            if (item == null || !_tables.TryGetValue(TableKey(item), out var slot)) return false;
            var along = slot.spotB - slot.spotA;
            along.y = 0f;
            if (along.sqrMagnitude < 0.01f) return false;
            along.Normalize();
            var side = Vector3.Cross(Vector3.up, along);
            var rel = from - slot.centre;
            float s = Vector3.Dot(rel, side) >= 0f ? 1f : -1f;
            float a = Vector3.Dot(rel, along) >= 0f ? 1f : -1f;
            var edge = slot.centre + along * (a * LegFromCentre) + side * (s * TableHalfWidth);
            point = edge + side * (s * KneelGap);
            point.y = from.y;
            lookAt = edge - side * (s * 0.3f);
            lookAt.y = from.y;
            return true;
        }

        /// <summary>MAINT-005: the hall floor item's 3D object (null for room furniture).</summary>
        internal Transform ItemView(PlacedItem item)
        {
            if (_hall == null || item == null || _hall.State == null || _hall.State.RoomOfItem(item) != null) return null;
            var go = _hall.GetItemView(item.Id);
            return go != null ? go.transform : null;
        }

        /// <summary>MAINT-002: a world point lies inside the room's floor (with a little margin from its walls).</summary>
        bool InRoom(Simulation.Room room, Vector3 world)
        {
            if (_roomsView == null) return true;
            var g = _roomsView.RoomGridAt(room, _roomsView.transform.InverseTransformPoint(world)); // 0.5 m cells
            float w = room.Rect.w / HallLayout.CellSize, h = room.Rect.h / HallLayout.CellSize;
            return g.x > 0.3f && g.y > 0.3f && g.x < w - 0.3f && g.y < h - 0.3f;
        }

        /// <summary>Everyone the manager can talk to: the club's people and (MAINT-002) the maintenance staff.</summary>
        IEnumerable<Person> TalkCandidates()
        {
            foreach (var p in _pool) yield return p;
            foreach (var p in _robots) yield return p; // REGION-001
            if (_crew != null) foreach (var p in _crew.People) yield return p;
            foreach (var p in HallStaffPeople()) yield return p; // SYS-002
        }

        /// <summary>MAINT-002: this figure is one of the maintenance staff.</summary>
        public bool IsStaff(Person p) => _crew != null && _crew.IsWorker(p) || FigureOf(p) != null; // + SYS-002 hall staff

        /// <summary>MAINT-002: the manager talks to a maintenance worker: what they say (their job, the workload).</summary>
        public string TalkToStaff(Person p, Vector3 manager)
        {
            var h = FigureOf(p); // SYS-002: hall staff
            if (h != null) return TalkToHallStaff(h, manager);
            return _crew != null && _hall != null ? _crew.TalkTo(p, manager, _hall.State) : null;
        }

        /// <summary>MAINT-001: somewhere walkable in the hall to wander to.</summary>
        internal bool RandomHallPoint(out Vector3 point)
        {
            point = default;
            if (_hall == null) return false;
            for (int i = 0; i < 12; i++)
            {
                var local = _hall.gridOrigin + new Vector3(Random.Range(1f, _hall.gridSize.x * HallLayout.CellSize - 1f), 0f,
                                                           Random.Range(1f, _hall.gridSize.y * HallLayout.CellSize - 1f));
                if (NavMesh.SamplePosition(_hall.transform.TransformPoint(local), out var hit, 1f, NavMesh.AllAreas) && !OnPlayLine(hit.position))
                { point = hit.position; return true; }
            }
            return false;
        }

        /// <summary>Within a metre of the line between a table's two playing spots (where someone standing stops the game).</summary>
        bool OnPlayLine(Vector3 at)
        {
            foreach (var t in _tables.Values)
            {
                var from = new Vector2(t.spotA.x, t.spotA.z);
                var line = new Vector2(t.spotB.x, t.spotB.z) - from;
                float length = line.magnitude;
                if (length < 0.01f) continue;
                line /= length;
                var d = new Vector2(at.x, at.z) - from;
                float along = Vector2.Dot(d, line);
                if (along < -1f || along > length + 1f) continue;
                if (Mathf.Abs(d.x * line.y - d.y * line.x) < 1f) return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- CAM-003: the manager talks to people

        /// <summary>The nearest person in front of <paramref name="from"/> within <paramref name="range"/> metres (null: none).</summary>
        public Person NearestTalkable(Vector3 from, Vector3 forward, float range)
        {
            Person best = null;
            float bestD = range * range;
            forward.y = 0f;
            forward = forward.sqrMagnitude > 1e-6f ? forward.normalized : Vector3.forward;
            foreach (var p in TalkCandidates())
            {
                if (p.Current == Person.State.Pooled || p.Current == Person.State.Leaving || !p.gameObject.activeInHierarchy) continue;
                var d = p.transform.position - from;
                d.y = 0f;
                float sq = d.sqrMagnitude;
                if (sq > bestD) continue;
                if (sq > 0.01f && Vector3.Dot(d.normalized, forward) < 0.2f) continue; // behind or beside: not a chat
                if (Blocked(from, p.transform.position, false)) continue; // KI-236: in the next room
                bestD = sq;
                best = p;
            }
            return best;
        }

        /// <summary>
        /// The manager talks to <paramref name="p"/>: shows their card (mood, reason, fix) and, for a member or visitor not
        /// talked to this visit, adds to the shown hall's manager boost. Returns the boost after it, or −1 if the chat didn't count.
        /// </summary>
        public float Chat(Person p)
        {
            if (p == null || p.Current == Person.State.Pooled) return -1f;
            _focusPerson = p;
            _focusTable = -1;
            PersonTapped?.Invoke(p);
            bool counts = (p.Role == MoodRole.Member || p.Role == MoodRole.Visitor) && !p.Chatted;
            p.Chatted = true;
            if (!counts || _hall == null || _hall.State == null) return -1f;
            return _hall.State.RegisterManagerChat();
        }

        /// <summary>SYS-003: buys a new one of a worn-out item in its place (walk mode); the message to show.</summary>
        public string ReplaceItem(PlacedItem item)
        {
            if (_hall == null || _hall.State == null || item == null || _sim == null) return null;
            int cost = _hall.State.ReplaceCost(item);
            if (!_hall.State.TryReplace(item, _sim.Ledger, out string reason)) return reason;
            ClubAudio.Ui(Sfx.UiClick);
            return $"New {item.Definition.displayName.ToLowerInvariant()} in place (−${cost:N0}).";
        }

        /// <summary>MAINT-009: a worker finished replacing an item the manager asked for; what to say.</summary>
        internal string StaffReplace(PlacedItem item, string worker)
        {
            if (_hall == null || _hall.State == null || item == null || _sim == null) return null;
            string name = item.Definition.displayName;
            int cost = _hall.State.ReplaceCost(item);
            if (_hall.State.TryStaffReplace(item, _sim.Ledger, out string reason)) return $"{worker} put in a new {name.ToLowerInvariant()} (−${cost:N0}).";
            return reason != null ? $"{worker} couldn't replace the {name}: {reason}" : null;
        }

        /// <summary>MAINT-009: why the item can't be replaced now (null: it can).</summary>
        public string CantReplace(PlacedItem item)
        {
            if (_hall == null || _hall.State == null || item == null || _sim == null) return "Nothing to replace here.";
            int cost = _hall.State.ReplaceCost(item);
            return _sim.Ledger.Money >= cost ? null : $"A new {item.Definition.displayName.ToLowerInvariant()} costs ${cost:N0}.";
        }

        /// <summary>
        /// CAM-004 / MAINT-009: the nearest worn item within <paramref name="range"/> metres of its edge (null: none), to
        /// fix, replace or call the staff to; <paramref name="at"/> is its centre on the floor.
        /// </summary>
        public PlacedItem NearestWorn(Vector3 from, float range, out Vector3 at)
        {
            at = default;
            if (_hall == null || _hall.State == null) return null;
            PlacedItem best = null;
            float bestD = float.MaxValue;
            foreach (var item in _hall.State.AllItems()) // MAINT-002: room furniture and machines too
            {
                if (!_hall.State.NeedsWork(item)) continue;
                var fp = item.Definition.FootprintFor(item.Rotation);
                if (!ItemCentre(item, out var c)) continue;
                var inRoom = _hall.State.RoomOfItem(item);
                if (inRoom != null && !InRoom(inRoom, from)) continue; // MAINT-002: not through the wall
                var d = c - from;
                d.y = 0f;
                float reach = range + 0.5f * Mathf.Max(fp.x, fp.y) * HallLayout.CellSize;
                float dist = d.magnitude;
                if (dist > reach || dist - reach >= bestD) continue;
                bestD = dist - reach;
                best = item;
                at = c;
            }
            return best;
        }

        /// <summary>CAM-004: the nearest table with a game on within <paramref name="range"/> metres of its centre (−1: none).</summary>
        public int NearestPlayingTable(Vector3 from, float range, out Vector3 centre)
        {
            centre = default;
            int best = -1;
            float bestD = range * range;
            foreach (var t in _tables.Values)
            {
                if (t.pair == null || t.pair.leaving || t.pair.playUntil <= 0f) continue;
                var d = t.centre - from;
                d.y = 0f;
                if (d.sqrMagnitude > bestD) continue;
                bestD = d.sqrMagnitude;
                best = t.itemId;
                centre = t.centre;
            }
            return best;
        }

        /// <summary>CAM-004: a game is still on at this table.</summary>
        public bool TableIsPlaying(int itemId) =>
            _tables.TryGetValue(itemId, out var t) && t.pair != null && !t.pair.leaving && t.pair.playUntil > 0f;

        /// <summary>The hall shown (where the manager walks), for chat messages.</summary>
        public FacilityState ShownHall => _hall != null ? _hall.State : null;

        public int PeopleInHall { get { int n = 0; foreach (var p in _pool) if (p.Current != Person.State.Pooled) n++; return n; } }
        public int PlayingTables { get { int n = 0; foreach (var t in _tables.Values) if (t.pair != null && t.pair.playUntil > 0) n++; return n; } }
        public int WaitingPeople { get { int n = 0; foreach (var s in _seats) if (s.taken != null) n++; return n; } }

        public void Bind(ClubSimulation simulation, SimulationClock clock, TrainingHallView hall)
        {
            _sim = simulation;
            _sim.League.MatchPlayed += FansSawMatch; // DECOR-001
            _clock = clock;
            _hall = hall;
        }

        void Start()
        {
            if (_sim == null || _hall == null || _hall.State == null) { enabled = false; return; }
            Instance = this;
            _path = new NavMeshPath();
            WatchRooms(_hall);
            SetupView(); // the NavMesh first: pooled people get their agents on it
            _peopleRoot = new GameObject("People").transform;
            _peopleRoot.SetParent(transform, false);
            _squadShirt = Tinted(memberShirt, new Color(0.2f, 0.45f, 0.95f), "SquadShirt");
            _coachShirt = Tinted(memberShirt, new Color(0.78f, 0.12f, 0.16f), "CoachShirt");
            var kit = BuildCharacterKit();
            _kit = kit;
            for (int i = 0; i < ClubLifeModel.MaxPeople + ClubLifeModel.MaxStaffShown + MaxOutside; i++)
                _pool.Add(Person.Create(_peopleRoot, skinMaterial, memberShirt, batMaterial, i, kit, batModel));
            _moodSprites = new[] { MoodSprite(Mood.Happy), MoodSprite(Mood.Neutral), MoodSprite(Mood.Unhappy) };
            _crew = new MaintenanceCrew(this, _peopleRoot); // MAINT-001
            _build = FindFirstObjectByType<BuildModeController>();
            _nameSeed = Random.Range(0, 1000); _womanSeed = Random.Range(0, 1000);
            _sim.DayAdvanced += OnDayAdvanced;

            SubscribeLayout(_hall.State.Layout);
            _sim.Restored += MarkDirty;
            WatchKits(); // CHAR-010
        }

        HallLayout _layout;

        void SubscribeLayout(HallLayout layout)
        {
            if (_layout != null)
            {
                _layout.ItemAdded -= OnLayoutChanged;
                _layout.ItemMoved -= OnLayoutChanged;
                _layout.ItemRemoved -= OnLayoutChanged;
                _layout.ItemAddonsChanged -= OnLayoutChanged;
                _layout.SpaceChanged -= MarkDirty;
            }
            _layout = layout;
            if (_layout == null) return;
            _layout.ItemAdded += OnLayoutChanged;
            _layout.ItemMoved += OnLayoutChanged;
            _layout.ItemRemoved += OnLayoutChanged;
            _layout.ItemAddonsChanged += OnLayoutChanged; // BUILD-004: a robot changes how the table is used
            _layout.SpaceChanged += MarkDirty;            // a wall across a table's space takes it out of play
        }

        // ---------------------------------------------------------------- Hall switch (LOC-001)

        /// <summary>Per-hall setup: walkable area, door, entrance and the spots people use (again for every site).</summary>
        void SetupView()
        {
            var shell = _hall.transform.Find("Shell");
            var existing = shell != null ? shell.Find("HallNavMesh") : null;
            if (existing != null && existing.TryGetComponent<NavMeshSurface>(out var surface)) _surface = surface; // back at a hall baked before
            else BakeNavMesh();
            _door = _hall.transform.TransformPoint(_hall.gridOrigin + new Vector3(0.6f, 0f, _hall.gridSize.y * HallLayout.CellSize * 0.5f));
            if (NavMesh.SamplePosition(_door, out var hit, 2f, NavMesh.AllAreas)) _door = hit.position;
            _entrance = FindEntrance();
            SetupArrivals(); // LIFE-001
            BuildStandSpots();
            BuildChangingSpots();
            BuildVisitSpots();
            BuildMatchSpots(); // MATCH-001
        }

        RoomsView _roomsView;
        bool _forceSetup;

        /// <summary>ROOM-001: follow the shown hall's rooms; a rebuild changes walls, doors and spots.</summary>
        void WatchRooms(TrainingHallView view)
        {
            var rv = view != null ? view.GetComponent<RoomsView>() : null;
            if (rv == _roomsView) return;
            if (_roomsView != null) _roomsView.Rebuilt -= OnRoomsRebuilt;
            _roomsView = rv;
            if (_roomsView != null) _roomsView.Rebuilt += OnRoomsRebuilt;
        }

        /// <summary>ROOM-001: the rooms were rebuilt: everyone leaves, the NavMesh is baked again and the spots re-read.</summary>
        void OnRoomsRebuilt(RoomsView rv)
        {
            if (_sim == null || _path == null || rv.View != _hall) return;
            var shell = _hall.transform.Find("Shell");
            var existing = shell != null ? shell.Find("HallNavMesh") : null;
            if (existing != null) { existing.name = "HallNavMesh_Old"; Destroy(existing.gameObject); }
            if (_surface != null) _surface.RemoveData();
            _surface = null;
            _forceSetup = true; // same view, new walls: set it up again
            OnHallShown(_hall, _hall.State);
        }

        /// <summary>LOC-001: the stage shows another hall (maybe another site): everyone leaves and that hall's life starts fresh.</summary>
        public void OnHallShown(TrainingHallView view, FacilityState f)
        {
            if (_sim == null || _path == null) { _hall = view; return; } // not started yet: Start sets up this view
            WatchRooms(view);
            foreach (var p in _pool) if (p.Current != Person.State.Pooled) { p.Owner = null; p.Despawn(); }
            ResetRobots(); // REGION-001
            _crew?.Reset(); // MAINT-001
            ResetHallStaff(); // SYS-002
            ResetRounds(); // STAFF-007
            ResetMatchDay(); // MATCH-001
            _pairs.Clear();
            _walkers.Clear();
            _changeQueue.Clear();
            foreach (var t in _tables.Values)
            {
                if (t.ball != null) Destroy(t.ball);
                // REGION-001: the old hall's play lanes would go on blocking the way in the next one.
                if (t.lane != null) Destroy(t.lane.gameObject);
                if (t.laneSides != null) foreach (var o in t.laneSides) if (o != null) Destroy(o.gameObject);
            }
            _tables.Clear();
            _seats.Clear();
            foreach (var s in _standSpots) s.taken = null;
            EndService();
            LeaveComputer(); FreeLeftDesk(true);
            foreach (var s in _changeSpots) s.taken = null;
            foreach (var s in _foyerSpots) s.taken = null;
            _pendingQuits = _pendingJoins = 0;
            _nextSpawn = _nextSquadSpawn = 0f;
            _hallFilled = false;
            _nextBreakdown = 0f;
            ClearFocus();
            _focusMarker?.Hide();
            SubscribeLayout(f != null ? f.Layout : null);
            if (view != _hall || _forceSetup)
            {
                _forceSetup = false;
                _hall = view;
                SetupView();
            }
            _layoutDirty = true;
        }

        /// <summary>The squad trains in the club's first hall only.</summary>
        bool AtHome => _guests != null || _hall.State == _sim.MainFacility;

        /// <summary>MATCH-009: the bought club's own team that trains in the shown hall (null: the main squad's hall, a visit, or no team).</summary>
        RivalClub TeamHere { get; set; }

        /// <summary>The hall, the main club or the owner may have changed.</summary>
        void LookForTeam()
        {
            var t = _guests == null && _hall != null ? _sim.TeamIn(_hall.State) : null;
            if (t == TeamHere) return;
            TeamHere = t;
            if (_path != null) ApplyKits(); // the team's own shirts
        }

        ClubPeople _guests;
        /// <summary>The people of the club being visited (null: at home).</summary>
        public ClubPeople Guests => _guests;

        /// <summary>REGION-001: the people of a visited club (null: our own again).</summary>
        public void SetGuests(ClubPeople people)
        {
            if (_guests == people) return;
            _guests = people;
            LookForTeam();
            if (_path != null) WatchKits();
        }

        IReadOnlyList<Coach> CoachesHere => _guests != null ? _guests.Coaches : _sim.Club.Coaches;
        IReadOnlyList<StaffMember> StaffHere => _guests != null ? _guests.Staff : _sim.Club.Staff.All;

        /// <summary>LOC-001 Q3: a coach is drawn in the hall they work in.</summary>
        bool WorksHere(Coach c) => _guests != null || _sim.Club.HallOf(c) == _hall.State.Id;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_sim != null) _sim.League.MatchPlayed -= FansSawMatch;
            _focusMarker?.Destroy();
            SubscribeLayout(null);
            WatchRooms(null);
            if (_sim != null) { _sim.Restored -= MarkDirty; _sim.DayAdvanced -= OnDayAdvanced; }
            if (_squadShirt != null) Destroy(_squadShirt);
            if (_coachShirt != null) Destroy(_coachShirt);
            if (_boardMaterial != null) Destroy(_boardMaterial); // MATCH-001 scoreboard
            ReleaseKits(); // CHAR-010
        }

        /// <summary>Character kit when the art is assigned (null → capsules). Each role keeps one shared material.</summary>
        CharacterKit BuildCharacterKit()
        {
            if (!useCharacters || characterController == null || characters == null) return null;
            var kit = new CharacterKit { controller = characterController, squadShirt = _squadShirt };
            foreach (var c in characters)
            {
                if (c == null || c.prefab == null) continue;
                var body = new CharacterBody { prefab = c.prefab, coach = c.coachBody, coachRole = c.coachRole, female = c.female };
                void Map(Material shirt, Material mat) { if (shirt != null && mat != null) body.materialFor[shirt] = mat; }
                Map(memberShirt, c.member);
                Map(visitorShirt, c.visitor);
                Map(_squadShirt, OwnKit(c.squad, KitRole.Squad, c.prefab.name)); // CHAR-010: runtime copies the club's kits tint
                Map(_coachShirt, OwnKit(c.coach, KitRole.Coach));
                if (!c.staffBody && !c.hallStaff && !c.coachBody) { Map(_rivalShirt, RivalKit(c.squad, _rivalMats)); Map(_hostShirt, RivalKit(c.squad, _hostMats)); } // CLUB-LOGO, MATCH-007
                Map(StaffShirt, OwnKit(c.staff, c.hallStaff ? ClubKits.RoleOf(c.hallJob) : KitRole.Maintenance)); // MAINT-001 / CHAR-007
                if (c.kits != null) foreach (var k in c.kits) if (k != null) body.kits.Add(k);
                if (memberShirt != null) body.kitShirts.Add(memberShirt);
                if (visitorShirt != null) body.kitShirts.Add(visitorShirt);
                if (c.hallStaff) { kit.HallStaffBodies(c.hallJob).Add(body); continue; } // CHAR-008 / SYS-002
                (c.staffBody ? kit.staff : c.coachBody ? kit.coaches : kit.members).Add(body);
            }
            return kit.Valid ? kit : null;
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

        const string AnnexEntrancePath = "Annex/EntrancePoint";
        const float AnnexWestX = -17f; // annex west wall (hall-local), see AnnexBuilder

        /// <summary>
        /// The annex entrance if it's built and connected to the hall door on the NavMesh; otherwise the hall door
        /// (scenes without the annex, or a blocked route).
        /// </summary>
        Vector3 FindEntrance()
        {
            var point = _hall.transform.Find(AnnexEntrancePath);
            if (point == null || !NavMesh.SamplePosition(point.position, out var hit, 1f, NavMesh.AllAreas)) return _door;
            if (NavMesh.CalculatePath(hit.position, _door, NavMesh.AllAreas, _path) && _path.status == NavMeshPathStatus.PathComplete)
                return hit.position;
            Debug.LogWarning("[Trainoro] Annex entrance isn't connected to the hall door on the NavMesh: people use the hall door.");
            return _door;
        }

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
            // ROOM-001: the building plot beside the hall is walkable too: stretch the volume over it.
            var rooms = _hall.GetComponent<RoomsView>();
            if (rooms != null && rooms.Rooms != null)
            {
                // DR-048: over every plot (west, and any on the other sides).
                float minX = _surface.center.x - _surface.size.x / 2f, maxX = _surface.center.x + _surface.size.x / 2f;
                float minZ = _surface.center.z - _surface.size.z / 2f, maxZ = _surface.center.z + _surface.size.z / 2f;
                foreach (var layout in _hall.State.PlotLayouts)
                {
                    var plot = layout.Plot;
                    var o = _hall.PlotOriginOf(plot.side);
                    minX = Mathf.Min(minX, o.x - 0.5f); maxX = Mathf.Max(maxX, o.x + plot.width + 0.5f);
                    minZ = Mathf.Min(minZ, o.y - 0.5f); maxZ = Mathf.Max(maxZ, o.y + plot.depth + 0.5f);
                }
                _surface.center = new Vector3((minX + maxX) / 2f, _surface.center.y, (minZ + maxZ) / 2f);
                _surface.size = new Vector3(maxX - minX, _surface.size.y, maxZ - minZ);
            }
            // The entrance annex (west of the hall) is walkable too: stretch the volume over it.
            else if (_hall.transform.Find(AnnexEntrancePath) != null)
            {
                var site = _hall.GetComponentInParent<SiteInfo>();
                float west = site != null ? site.entranceWestX : AnnexWestX; // LOC-001 phase B: each site's entrance block
                float maxX = _surface.center.x + _surface.size.x / 2f, minX = west - 0.3f;
                _surface.center = new Vector3((minX + maxX) / 2f, _surface.center.y, _surface.center.z);
                _surface.size = new Vector3(maxX - minX, _surface.size.y, _surface.size.z);
            }
            // Only the shell: temporarily hide placed equipment so it isn't baked in (it carves at runtime instead).
            var equipment = _hall.transform.Find("Equipment");
            bool was = equipment != null && equipment.gameObject.activeSelf;
            if (equipment != null) equipment.gameObject.SetActive(false);
            _surface.BuildNavMesh();
            if (equipment != null) equipment.gameObject.SetActive(was);
        }

        // ---------------------------------------------------------------- Frame

        // KI-141: Unity shares 100 route-finding steps per frame between all walkers. In a big, furnished hall with 50 people
        // that never catches up and most stand waiting for a route. The budget is per second, so a slow frame gets more
        // steps and a fast phone spends less per frame. Unused steps cost nothing.
        const float RouteStepsPerSecond = 30000f;
        const int MinRouteSteps = 250, MaxRouteSteps = 2000;

        /// <summary>Route-finding steps for a frame of this length (s).</summary>
        public static int RouteSteps(float frameSeconds) =>
            Mathf.Clamp(Mathf.RoundToInt(frameSeconds * RouteStepsPerSecond), MinRouteSteps, MaxRouteSteps);

        void Update()
        {
            if (_sim == null) return; // KI-064: scripts reloaded during Play Mode
            NavMesh.pathfindingIterationsPerFrame = RouteSteps(Time.unscaledDeltaTime);
            if (_arena == null) HandleTap(); // works while paused
            UpdateFocus();
            float speed = _arena != null ? 0f : _clock == null ? 1f : _clock.IsPaused ? 0f : 1f + 0.3f * (_clock.Speed - 1f);
            LifeSpeed = speed;
            foreach (var p in _pool) if (p.Current != Person.State.Pooled) p.SetSpeedFactor(speed);
            foreach (var p in _robots) if (p.Current != Person.State.Pooled) p.SetSpeedFactor(speed); // REGION-001
            _crew?.Update(_hall.State, speed); // MAINT-001
            UpdateHallStaff();                 // SYS-002
            UpdateOutOfOrder();                // MAINT-004
            WatchShirtPrints();                // BRAND-001

            if (_layoutDirty || Time.time >= _nextRefresh) { RefreshSlots(); _nextRefresh = Time.time + 2f; }
            UpdateFans(); // DECOR-001
            UpdateMatchDay(speed); // MATCH-001 (sets the crowd's pace, also while paused)
            if (_arena != null) UpdateArena(); // MATCH-006
            if (speed <= 0f) return; // paused: everyone freezes

            UpdateArrivals(speed); // LIFE-001
            ServeChangingQueue();
            UpdatePairs();
            UpdateSquad(speed);
            UpdateClubCoaches();
            var f = _hall.State;
            int desired = ClubLifeModel.DesiredPairs(f.Tables, f.Members, f.Capacity, f.LastDayVisitors, f.MemberHappiness);
            int active = 0;
            foreach (var pr in _pairs) if (!pr.leaving && !pr.robots) active++;
            UpdateRobots(f); // REGION-001
            if (active < desired && Time.time >= _nextSpawn)
            {
                SpawnPair(f, desired);
                _nextSpawn = Time.time + spawnInterval / speed * (_guests != null ? 0.25f : 1f); // REGION-001: a visitor sees a busy club soon
            }
            AnimateRallies(speed);
            UpdateCoaching(); // TECH-003
            UpdateLesson(); // TRAIN-001
            UpdateCoachCalls(); UpdateRounds(); // STAFF-007
            UpdateQuestions(); // TECH-005
            UpdateChallenges(); // TECH-014
            UpdateManagerPlay(); // TECH-006
            ApplyDayEvents();
            UpdateMoods(f);
        }

        // ---------------------------------------------------------------- Tables & seats

        /// <summary>Width of the blocked lane behind each table end (the carve adds the agent radius each side).</summary>
        const float LaneWidth = 1.2f;
        /// <summary>Clear floor left in front of a player's spot (carve edge to spot).</summary>
        const float LaneSpotMargin = 0.15f;

        /// <summary>
        /// KI-118: people walking past cut through the gap between a table end and the player behind it, and got stuck
        /// against the player. A carving obstacle over the table and both gaps (stopping just short of the spots) makes
        /// them walk round behind the players instead.
        /// </summary>
        void UpdateLane(TableSlot slot)
        {
            var axis = slot.spotA - slot.spotB; axis.y = 0f;
            float half = axis.magnitude * 0.5f - LaneSpotMargin - 0.25f; // 0.25: the carve grows by the agent radius
            if (half < 0.3f)
            {
                if (slot.lane != null) slot.lane.enabled = false;
                if (slot.laneSides != null) foreach (var o in slot.laneSides) if (o != null) o.enabled = false;
                return;
            }
            if (slot.lane == null)
            {
                var go = new GameObject($"PlayLane_{slot.itemId}");
                go.transform.SetParent(transform, false);
                slot.lane = go.AddComponent<NavMeshObstacle>();
                slot.lane.shape = NavMeshObstacleShape.Box;
                slot.lane.carving = true;
                slot.lane.carveOnlyStationary = true;
            }
            PlaceBlock(slot.lane, slot.centre + Vector3.up * 0.5f, Quaternion.LookRotation(axis.normalized, Vector3.up), new Vector3(LaneWidth, 1f, half * 2f));

            // Beside each spot: blocks from the lane's end to 0.5 m behind the player, leaving a 0.2 m pocket for the
            // player's own position (the carve grows 0.25 m each way). Walkers have to go round behind the player.
            if (slot.laneSides == null) slot.laneSides = new NavMeshObstacle[4];
            float spotDist = axis.magnitude * 0.5f;
            float from = half - 0.1f;
            float toA = spotDist + BlockedBehind(slot, slot.spotA, axis.normalized), toB = spotDist + BlockedBehind(slot, slot.spotB, -axis.normalized);
            for (int k = 0; k < 4; k++)
            {
                var o = slot.laneSides[k];
                if (o == null)
                {
                    var go = new GameObject($"PlayLaneSide_{slot.itemId}_{k}");
                    go.transform.SetParent(transform, false);
                    o = slot.laneSides[k] = go.AddComponent<NavMeshObstacle>();
                    o.shape = NavMeshObstacleShape.Box;
                    o.carving = true;
                    o.carveOnlyStationary = true;
                }
                var dir = (k < 2 ? axis : -axis).normalized;
                float to = k < 2 ? toA : toB;
                var side = Vector3.Cross(Vector3.up, dir) * ((k & 1) == 0 ? 1f : -1f);
                float lat = SpotPocketHalf + 0.25f + SideBlockWidth * 0.5f;
                PlaceBlock(o, slot.centre + dir * ((from + to) * 0.5f) + side * lat + Vector3.up * 0.5f,
                           Quaternion.LookRotation(dir, Vector3.up), new Vector3(SideBlockWidth, 1f, Mathf.Max(0.1f, to - from)));
            }
        }

        /// <summary>
        /// KI-176: puts a blocker in its place, but leaves one that is already there (within 2 cm) alone. Every write cuts the
        /// walking map anew, and everyone whose route crosses that part stands still until it has been searched again.
        /// </summary>
        /// <returns>True when something was changed.</returns>
        public static bool PlaceBlock(NavMeshObstacle o, Vector3 at, Quaternion turn, Vector3 size)
        {
            const float near = 0.02f * 0.02f;
            var t = o.transform;
            if (o.enabled && (t.position - at).sqrMagnitude < near && (o.size - size).sqrMagnitude < near && Quaternion.Angle(t.rotation, turn) < 0.5f) return false;
            t.SetPositionAndRotation(at, turn);
            o.center = Vector3.zero;
            o.size = size;
            o.enabled = true;
            return true;
        }

        /// <summary>KI-157: how far the side blocks reach behind this spot: less when another table's player or something solid stands close behind.</summary>
        float BlockedBehind(TableSlot slot, Vector3 spot, Vector3 outward)
        {
            float behind = SpotPocketBehind;
            if (Physics.BoxCast(spot + Vector3.up * 0.5f, new Vector3(0.35f, 0.3f, 0.02f), outward, out var hit, Quaternion.LookRotation(outward, Vector3.up),
                                1.5f, ~0, QueryTriggerInteraction.Ignore)) // people have no colliders
                behind = ClubLifeModel.BlockedBeforeWall(hit.distance + 0.02f, SpotPocketBehind, 0.25f);
            foreach (var other in _tables.Values)
            {
                if (other == slot) continue;
                var axis = other.spotA - other.spotB; axis.y = 0f; axis.Normalize();
                for (int end = 0; end < 2; end++)
                {
                    var at = end == 0 ? other.spotA : other.spotB; var away = end == 0 ? axis : -axis;
                    behind = Mathf.Min(behind, ClubLifeModel.BlockedBehind(new Vector2(spot.x, spot.z), new Vector2(outward.x, outward.z),
                        new Vector2(at.x, at.z), new Vector2(away.x, away.z), SpotPocketBehind, 0.25f, SpotPocketHalf + SideBlockWidth + 0.5f));
                }
            }
            return behind;
        }

        const float CrossRadius = 0.15f;

        /// <summary>
        /// CAM-005: the manager may walk here although it is kept free of everyone else: the play area round a table (lane,
        /// side blocks and what they add), where nothing solid stands.
        /// </summary>
        internal bool ManagerMayCross(Vector3 at)
        {
            bool inside = false;
            foreach (var slot in _tables.Values)
            {
                var axis = slot.spotA - slot.spotB; axis.y = 0f;
                float length = axis.magnitude;
                if (length < 0.01f) continue;
                axis /= length;
                var d = at - slot.centre;
                float along = Mathf.Abs(d.x * axis.x + d.z * axis.z), across = Mathf.Abs(d.x * axis.z - d.z * axis.x);
                if (along < length * 0.5f + SpotPocketBehind + 0.45f && across < SpotPocketHalf + SideBlockWidth + 0.7f) { inside = true; break; }
            }
            // People have no colliders; the table, separators, furniture and walls do.
            return inside && !Physics.CheckCapsule(at + Vector3.up * 0.35f, at + Vector3.up * 1.5f, CrossRadius, ~0, QueryTriggerInteraction.Ignore);
        }

        /// <summary>Half the width of the free pocket a player stands in (after the carve's own growth).</summary>
        const float SpotPocketHalf = 0.1f;
        /// <summary>How far behind the player's spot the side blocks reach.</summary>
        const float SpotPocketBehind = 0.5f;
        const float SideBlockWidth = 0.5f;

        /// <summary>
        /// KI-030: says once when a table has room to play but no way in, e.g. fenced in all round. Waits a few seconds: the
        /// walkable floor follows a layout change with a delay.
        /// </summary>
        void TellCutOff(TableSlot slot)
        {
            bool noSpace = slot.item.Definition.HasPlayZone && slot.item.Space == SpaceTier.None; // has its own warning
            if (slot.reachable || noSpace) { slot.cutOffAt = -1f; slot.cutOffTold = false; return; }
            if (slot.cutOffAt < 0f || LifeSpeed <= 0f) slot.cutOffAt = Time.time; // counts while the game runs, not on the start screen
            if (slot.cutOffTold || Time.time - slot.cutOffAt < 5f || GameBootstrap.Visiting) return;
            slot.cutOffTold = true;
            if (Debug.isDebugBuild)
                Debug.Log($"[Trainoro] Cut off: {slot.item.Definition.id} at {slot.item.X},{slot.item.Y} rot {slot.item.Rotation} room {slot.room?.Id}: end A {Reachable(slot.spotA)} {slot.spotA}, end B {Reachable(slot.spotB)} {slot.spotB}, door {_door}");
            Toast($"Nobody can walk to a {slot.item.Definition.displayName.ToLowerInvariant()}: check the separators round it and the doors.");
        }

        void RefreshSlots() // (every 2 s and after layout changes)
        {
            _layoutDirty = false;
            LookForTeam();
            var layout = _hall.State.Layout;
            var seen = new HashSet<int>();
            foreach (var (room, item) in TrainingTableItems())
            {
                int key = TableKey(room, item);
                seen.Add(key);
                ClubLifeModel.PlaySpots(item.Rect, out var a, out var b);
                var spotA = Snap(GridToWorld(room, a)); var spotB = Snap(GridToWorld(room, b));
                if (!_tables.TryGetValue(key, out var slot))
                {
                    slot = new TableSlot { itemId = key };
                    _tables[key] = slot;
                }
                slot.item = item;
                slot.room = room;
                bool moved = (slot.spotA - spotA).sqrMagnitude > 0.01f;
                slot.spotA = spotA; slot.spotB = spotB;
                slot.coachSpot = Snap(GridToWorld(room, ClubLifeModel.CoachSpot(item.Rect)));
                if (moved) ClearStrays(slot); // LIFE-002
                if (moved) foreach (var w in _walkers) if (w.at == slot) w.until = 0f; // walk to the new spot
                slot.centre = (spotA + spotB) * 0.5f;
                slot.tier = item.Space;
                slot.coverage = Happiness.Coverage(room != null ? room.Furniture : _hall.State.Layout, item, _hall.State.Definition.happiness ?? new HappinessSettings());
                // A table with no play space left (a wall or room built across it) earns nothing: nobody plays there.
                slot.reachable = !(item.Definition.HasPlayZone && item.Space == SpaceTier.None) && Reachable(spotA) && Reachable(spotB);
                TellCutOff(slot);
                bool hadRobot = slot.robot;
                UpdateRobot(slot, item);
                if (moved && slot.pair != null) SendHome(slot.pair); // table moved under them: game over
                else if (hadRobot != slot.robot && slot.pair != null && !slot.pair.leaving) GoToTable(slot.pair, slot); // robot fitted / sold: take the new places
            }
            var gone = new List<int>();
            foreach (var kv in _tables) if (!seen.Contains(kv.Key)) gone.Add(kv.Key);
            foreach (var id in gone)
            {
                var slot = _tables[id];
                if (slot.pair != null) SendHome(slot.pair);
                if (slot.ball != null) Destroy(slot.ball);
                ClearStrays(slot);
                if (slot.lane != null) Destroy(slot.lane.gameObject);
                if (slot.laneSides != null) foreach (var o in slot.laneSides) if (o != null) Destroy(o.gameObject);
                foreach (var w in _walkers) if (w.at == slot) { w.at = null; w.until = 0f; }
                _tables.Remove(id);
            }
            foreach (var slot in _tables.Values) UpdateLane(slot); // when all spots are known: back-to-back players share the gap

            // Seats: rebuild when benches change (people sitting keep their seat object).
            var keep = new List<Seat>();
            foreach (var s in _seats) if (s.taken != null || s.coach != null) keep.Add(s);
            _seats.Clear();
            _seats.AddRange(keep);
            var lost = new List<Seat>(keep); // KI-184: people on a seat that isn't there any more
            foreach (var (room, item) in TrainingGridItems())
            {
                if (item.Definition.waitingPlaces <= 0) continue; // benches, lounge (HAP-006); BUILD-010: also in training rooms
                var d = item.Definition;
                var list = ClubLifeModel.SeatsOf(d, item.Rect, item.Rotation, out var facing2);
                var facing = _hall.transform.TransformDirection(new Vector3(facing2.x, 0, facing2.y));
                bool anySeat = list.Count == 0; // WARN-001
                foreach (var p in list)
                {
                    var sit = GridToWorld(room, p);
                    bool occupied = false;
                    foreach (var k in keep)
                        if ((k.sit - sit).sqrMagnitude < 0.05f && Vector3.Dot(k.facing, facing) > 0.9f) { occupied = true; lost.Remove(k); }
                    if (occupied) { anySeat = true; continue; }
                    var approach = Snap(sit + facing * 0.45f);
                    if (Reachable(approach)) { anySeat = true; _seats.Add(new Seat { sit = sit, approach = approach, facing = facing }); }
                }
                NoteWay(item, anySeat); // WARN-001
            }
            foreach (var s in lost) _seats.Remove(s);
            foreach (var s in lost) LeaveLostSeat(s);
            RefreshHallVisitSpots(layout);
        }

        /// <summary>
        /// KI-184: the bench was sold, moved or turned with someone on it (or on the way to it): they get up and look for
        /// another seat, else wait standing, else go home. A resting coach finds something else to do.
        /// </summary>
        void LeaveLostSeat(Seat seat)
        {
            if (seat.coach != null)
            {
                foreach (var w in _walkers) if (w.restSeat == seat) { EndIdle(w); w.until = 0f; }
                seat.coach = null;
            }
            var pair = seat.taken;
            if (pair == null || pair.leaving) return; // (both seats of a pair are often lost together: done with the first)
            ReleaseSeats(pair);
            if (pair == _mpInvite) { _mpInvitee?.StandUp(); return; } // TECH-011b: waits beside you for the next table
            if (!Gone(pair.a, pair)) pair.a.StandUp();
            if (!Gone(pair.b, pair)) pair.b.StandUp();
            if (Gone(pair.a, pair) || Gone(pair.b, pair) || (!GoToSeats(pair) && !GoToStanding(pair))) SendHome(pair);
        }

        /// <summary>
        /// BUILD-004: where the robot on this table shoots from and where the two people go. The robot sits on the
        /// table's local +X end (<see cref="TrainingHallView.AddonPose"/>); the player takes the play spot at the other end.
        /// </summary>
        void UpdateRobot(TableSlot slot, PlacedItem item)
        {
            var view = item.AddonIn(AddonSlot.Robot) != null && slot.room == null ? _hall.GetItemView(item.Id) : null;
            slot.robot = item.AddonIn(AddonSlot.Robot) != null && (view != null || slot.room != null);
            if (!slot.robot) return;
            // BUILD-010: a table in a room has no hall view: its pose from the grid (centre, turned like the room's items).
            var t = view != null ? view.transform : RoomTablePose(slot.room, item);
            var (pose, _) = TrainingHallView.AddonPose(item.Definition, AddonSlot.Robot);
            slot.nozzle = t.TransformPoint(pose + new Vector3(-0.28f, 0.25f, 0f)); // ART-004 nozzle tip (model +X, turned 180°)
            bool robotAtB = (slot.spotB - slot.nozzle).sqrMagnitude < (slot.spotA - slot.nozzle).sqrMagnitude;
            slot.hitSpot = robotAtB ? slot.spotA : slot.spotB;
            slot.robotEnd = robotAtB ? slot.spotB : slot.spotA;
            float halfFootprint = item.Definition.footprint.x * HallLayout.CellSize / 2f;
            var aside = Snap(t.TransformPoint(new Vector3(halfFootprint + 0.3f, 0f, 1.0f)));
            slot.asideSpot = Reachable(aside) ? aside : slot.robotEnd;
        }

        Vector3 ToWorld(Vector2 hallMetres) =>
            _hall.transform.TransformPoint(_hall.gridOrigin + new Vector3(hallMetres.x, 0f, hallMetres.y));

        /// <summary>BUILD-010: world point of metres on a grid: the hall floor (room null) or a room's furniture grid.</summary>
        Vector3 GridToWorld(Room room, Vector2 metres) =>
            room == null || _roomsView == null ? ToWorld(metres) : _roomsView.transform.TransformPoint(_roomsView.RoomPoint(room, metres));

        /// <summary>BUILD-010: slot key of a table: its id on the hall floor, a room-unique key in a training room.</summary>
        static int TableKey(Room room, PlacedItem item) => room == null ? item.Id : RoomTableBase + room.Id * 1000 + item.Id;
        int TableKey(PlacedItem item) => TableKey(_hall.State.RoomOfItem(item), item);
        const int RoomTableBase = 1000000;

        /// <summary>BUILD-010: the tables members train at, with their training room (null: the hall floor).</summary>
        IEnumerable<(Room, PlacedItem)> TrainingTableItems()
        {
            foreach (var (room, item) in TrainingGridItems()) if (item.Definition.isTable) yield return (room, item);
        }

        /// <summary>BUILD-010: everything on the hall floor and in the training rooms, with its room.</summary>
        IEnumerable<(Room, PlacedItem)> TrainingGridItems()
        {
            var f = _hall.State;
            foreach (var i in f.Layout.Items) yield return (null, i);
            if (_roomsView == null) yield break; // rooms are only placed with their view
            foreach (var lay in f.RoomLayouts)
                foreach (var r in lay.TrainingRooms())
                    foreach (var i in r.Furniture.Items) yield return (r, i);
        }

        Transform _poseHelper;

        /// <summary>BUILD-010: a transform at a room table's centre, turned like it (for add-on poses).</summary>
        Transform RoomTablePose(Room room, PlacedItem item)
        {
            if (_poseHelper == null) { _poseHelper = new GameObject("RoomTablePose").transform; _poseHelper.SetParent(transform, false); }
            ItemCentre(item, out var c);
            _poseHelper.SetPositionAndRotation(c, _hall.transform.rotation * Quaternion.Euler(0f, item.Rotation * 90f, 0f));
            return _poseHelper;
        }

        static Vector3 Snap(Vector3 p) => NavMesh.SamplePosition(p, out var hit, 0.6f, NavMesh.AllAreas) ? hit.position : p;

        NavMeshPath _path; // created in Start (Unity forbids it in field initializers)
        bool Reachable(Vector3 p) => NavMesh.CalculatePath(_door, p, NavMesh.AllAreas, _path) && _path.status == NavMeshPathStatus.PathComplete;

        TableSlot FreeTable()
        {
            if (_mpInvite != null && _mpInvite.table == null) return null; // TECH-011b: the next free table is yours
            TableSlot best = null;
            foreach (var t in _tables.Values)
                if (t.pair == null && t != _mpTable && t.reachable && !t.outOfOrder && !Reserved(t) && (best == null || Random.value < 0.5f)) best = t;
            return best;
        }

        /// <summary>KI-101: a maintenance worker is on the way to this table or waiting for its game to end: no new game.</summary>
        /// <summary>KI-237: a maintenance worker is at work on this item.</summary>
        public bool StaffRepairing(PlacedItem item) => _crew != null && _crew.Repairing(item);

        bool Reserved(TableSlot t) => _crew != null && t.item != null && _crew.Reserved(t.item);

        /// <summary>
        /// KI-101: someone is playing at this table (or is on the way to it), or it is the match table during a home match:
        /// maintenance waits until the game is over.
        /// </summary>
        public bool TableBusy(PlacedItem item)
        {
            if (item == null || !item.Definition.isTable) return false;
            foreach (var t in _tables.Values)
                if (t.item == item && (t == _mpTable || t.pair != null && !t.pair.leaving)) return true;
            return MatchTableBusy(item);
        }

        /// <summary>KI-101: the competition table of the tournament hall while a home match or tournament is shown.</summary>
        public bool MatchTableBusy(PlacedItem item)
        {
            if (item == null || _showDay == int.MinValue || item.Definition.roomRole != RoomRole.CompetitionTable) return false;
            var room = _hall != null && _hall.State != null ? _hall.State.RoomOfItem(item) : null;
            return room != null && room.Purpose == RoomType.TournamentHall;
        }

        // ---------------------------------------------------------------- Pairs

        bool _hallFilled;

        void SpawnPair(FacilityState f, int desired)
        {
            if (!ChangingRoomAdmits(2)) return; // street clothes: wait outside until both can change or queue (DR-027)
            // LIFE-001: a hall that just opened fills at once; after that people come from outside, a few at a time.
            int here = 0;
            foreach (var pr in _pairs) if (!pr.leaving && !pr.robots && !pr.outside) here++;
            bool fromOutside = _wayToDoor != null && (_hallFilled |= here >= desired * 0.6f);
            if (fromOutside && ComingOutside + 2 > OutsideEachWay) return;
            var a = FreePerson(); if (a == null) return;
            a.Spawn(_entrance, false, memberShirt); // reserve before picking the second
            var b = FreePerson();
            if (b == null) { a.Despawn(); return; }

            var pair = new Pair { a = a, b = b, since = Time.time };
            a.Owner = b.Owner = pair;
            float visitorShare = ClubLifeModel.VisitorShare(f.Members, f.LastDayVisitors);
            bool visitors = Random.value < visitorShare;
            a.Spawn(_entrance, visitors, visitors ? visitorShirt : memberShirt);
            b.Spawn(_entrance, visitors, visitors ? visitorShirt : memberShirt);
            a.Owner = b.Owner = pair;
            if (!visitors) { a.Membership = f.PickMembership(Random.value); b.Membership = f.PickMembership(Random.value); a.HasMembership = b.HasMembership = true; } // SYS-001

            Name(a); Name(b);
            if (!visitors) MaybeChildren(pair, f); // YOUTH-001
            if (fromOutside && ComeFromOutside(pair, EnterPair)) { _pairs.Add(pair); return; } // LIFE-001
            if (EnterPair(pair, visitors, mayStay: false)) _pairs.Add(pair);
        }

        /// <summary>LIFE-001: through the door after coming from outside: whoever finds no place looks round and goes.</summary>
        void EnterPair(Pair pair) => EnterPair(pair, pair.a.IsVisitor, mayStay: true);

        /// <summary>Changing stop, then a table, a seat or standing room. False: no place, and gone again.</summary>
        bool EnterPair(Pair pair, bool visitors, bool mayStay)
        {
            var a = pair.a; var b = pair.b;
            TryChangingStop(a, arriving: true); TryChangingStop(b, arriving: true); // before the first walk
            var table = FreeTable();
            if (table != null) GoToTable(pair, table);
            else if (!GoToSeats(pair) && !GoToStanding(pair))
            {
                // No table, no seat, no standing room: a visitor pair looks in and turns away (W4); members don't come.
                if (!mayStay && (!visitors || Time.time < _nextTurnAway)) { a.Despawn(); b.Despawn(); return false; }
                _nextTurnAway = Time.time + 20f;
                a.CancelErrand(); b.CancelErrand(); // they don't stay
                TurnAway(pair);
            }
            return true;
        }

        /// <summary>YOUTH-001: now and then two children of the youth group come to play: their names, and smaller the younger they are.</summary>
        void MaybeChildren(Pair pair, FacilityState f)
        {
            var y = _sim.Youth;
            if (!y.IsOpen || y.Children.Count < 2 || f != _sim.MainFacility || Random.value > 0.5f) return;
            foreach (var q in _pairs) if (q.a.transform.localScale.x < 0.97f) return; // one pair at a time
            // KI-181: a girl's name on a girl's figure; no two children who fit these two figures: another time.
            var one = ChildFor(pair.a, null); var two = one != null ? ChildFor(pair.b, one) : null;
            if (two == null) return;
            Child(pair.a, one); Child(pair.b, two);
        }

        YouthChild ChildFor(Person p, YouthChild not)
        {
            var all = _sim.Youth.Children;
            for (int n = 0, from = Random.Range(0, all.Count); n < all.Count; n++)
            {
                var c = all[(from + n) % all.Count];
                if (c != not && Fits(p, NameGenerator.IsFemale(c.name))) return c;
            }
            return null;
        }

        /// <summary>KI-181: this figure can go by a name of that kind (null: any name, or a figure without a body).</summary>
        static bool Fits(Person p, bool? female) => female == null || p.Female == null || p.Female == female;

        static void Child(Person p, YouthChild c)
        {
            p.DisplayName = c.name.Split(' ')[0];
            p.transform.localScale = Vector3.one * Mathf.Lerp(0.80f, 0.96f, Mathf.InverseLerp(9f, 16f, c.age));
        }

        /// <summary>A first name that fits the figure (KI-181).</summary>
        void Name(Person p) => p.DisplayName = p.Female is bool w ? NameGenerator.FirstName(w ? _womanSeed++ : _nameSeed++, w) : NameGenerator.FirstName(_nameSeed++);

        void TurnAway(Pair pair)
        {
            pair.turnedAway = true;
            pair.leaving = true;
            foreach (var p in new[] { pair.a, pair.b })
                p.WalkTo(_insideDoor, q =>
                {
                    q.NextReasonTime = q.NextBubbleTime = 0f; // say why, then go
                    GoHome(q);
                });
        }

        // ---------------------------------------------------------------- Changing room (M6 step 8)

        const string ChangingSpotsPath = "Annex/ChangingRoom";
        const string FoyerSpotsPath = "Annex/Foyer";

        /// <summary>
        /// Bench seats ("Seat_*": marker at the sitting point, forward = the way the person faces) and locker spots
        /// ("Locker_*": marker where the person stands, forward = towards the locker), placed by the annex builder.
        /// No annex → no stops.
        /// </summary>
        void BuildChangingSpots()
        {
            _changeSpots.Clear();
            _foyerSpots.Clear();
            var foyer = _hall.transform.Find(FoyerSpotsPath);
            if (foyer != null)
                foreach (Transform t in foyer)
                {
                    bool seat = t.name.StartsWith("Wait_Seat");
                    var facing = t.forward; facing.y = 0f;
                    if (facing.sqrMagnitude < 0.001f) continue;
                    facing.Normalize();
                    var approach = Snap(seat ? t.position + facing * 0.45f : t.position);
                    if (!Reachable(approach)) continue;
                    _foyerSpots.Add(new FoyerSpot { approach = approach, spot = seat ? t.position : approach, facing = facing, seat = seat });
                }
            var root = _hall.transform.Find(ChangingSpotsPath);
            if (root == null) return;
            foreach (Transform t in root)
            {
                bool bench = t.name.StartsWith("Seat");
                var facing = t.forward; facing.y = 0f;
                if (facing.sqrMagnitude < 0.001f) continue;
                facing.Normalize();
                var approach = Snap(bench ? t.position + facing * 0.45f : t.position);
                if (!Reachable(approach)) continue;
                _changeSpots.Add(new ChangeSpot { approach = approach, spot = bench ? t.position : approach, facing = facing, bench = bench });
            }
        }

        /// <summary>
        /// Maybe sends <paramref name="p"/> to a free changing-room spot before their next walk (see
        /// <see cref="ChangingRoomModel"/>). Call before the walk is given. Purely visual.
        /// </summary>
        void TryChangingStop(Person p, bool arriving)
        {
            if (_changeSpots.Count == 0 || p.OnErrand) return;
            if (!ChangingRoomModel.WantsToChange(p.Role, arriving, Random.value, changing)) return;
            if (!arriving)
            {
                // Going home: change back only if a spot is free right now (nobody queues to leave).
                if (_changeQueue.Count > 0) return;
                var back = ReserveChangingSpot(p, Outfit.Street);
                if (back != null && !p.PlanErrand(back)) back.release();
                return;
            }
            switch (ChangingRoomModel.PlanArrival(FreeChangingSpots(), FreeFoyerSpots(), _changeQueue.Count))
            {
                case ArrivalPlan.Change:
                    var e = ReserveChangingSpot(p, Outfit.Sport);
                    if (e == null) break;
                    if (p.PlanErrand(e)) p.Wear(Outfit.Street); else e.release(); // CHAR-005: in street clothes until changed
                    break;
                case ArrivalPlan.Queue:
                    var w = ReserveFoyerSpot(p);
                    if (w == null) break;
                    if (p.PlanErrand(w)) { _changeQueue.Add(p); p.Wear(Outfit.Street); } else w.release();
                    break;
                // NoRoom: admission (ChangingRoomAdmits) normally prevents it; they go on as they are.
            }
        }

        /// <summary>Reserves a free changing spot for <paramref name="p"/> and returns the errand to go there (null if full).</summary>
        Person.Errand ReserveChangingSpot(Person p, Outfit changeTo)
        {
            _spotIsBench.Clear(); _spotIsFree.Clear();
            foreach (var s in _changeSpots) { _spotIsBench.Add(s.bench); _spotIsFree.Add(s.taken == null); }
            int i = ChangingRoomModel.PickSpot(_spotIsBench, _spotIsFree, Random.value, Random.value, changing);
            if (i < 0) return null;
            var spot = _changeSpots[i];
            spot.taken = p;
            var errand = new Person.Errand
            {
                approach = spot.approach, spot = spot.spot, facing = spot.facing, sit = spot.bench,
                seconds = ChangingRoomModel.Seconds(spot.bench, Random.value, changing),
                changeTo = changeTo,
            };
            errand.release = () => { if (spot.taken == p) spot.taken = null; };
            return errand;
        }

        /// <summary>Reserves a foyer place (chairs first) to wait for a changing spot; null if the foyer is full.</summary>
        Person.Errand ReserveFoyerSpot(Person p)
        {
            FoyerSpot spot = null;
            foreach (var s in _foyerSpots) if (s.taken == null && (spot == null || (s.seat && !spot.seat))) spot = s;
            if (spot == null) return null;
            spot.taken = p;
            var errand = new Person.Errand
            {
                approach = spot.approach, spot = spot.spot, facing = spot.facing, sit = spot.seat,
                changing = false, seconds = float.PositiveInfinity, // until a changing spot frees up
            };
            errand.release = () => { if (spot.taken == p) spot.taken = null; };
            return errand;
        }

        /// <summary>Moves the people waiting in the foyer into changing spots as they free up, in arrival order.</summary>
        void ServeChangingQueue()
        {
            for (int i = 0; i < _changeQueue.Count;)
            {
                var p = _changeQueue[i];
                if (p.Current == Person.State.Pooled || !p.InQueue) { _changeQueue.RemoveAt(i); continue; } // left / cancelled
                var e = ReserveChangingSpot(p, Outfit.Sport);
                if (e == null) return; // still full
                if (!p.ReplaceErrand(e)) e.release();
                _changeQueue.RemoveAt(i);
            }
        }

        int FreeChangingSpots() { int n = 0; foreach (var s in _changeSpots) if (s.taken == null) n++; return n; }
        int FreeFoyerSpots() { int n = 0; foreach (var s in _foyerSpots) if (s.taken == null) n++; return n; }

        /// <summary>Room to change or queue for <paramref name="people"/> arrivals (always true without a changing room).</summary>
        bool ChangingRoomAdmits(int people) =>
            _changeSpots.Count == 0 || changing.arriveChance <= 0f || ChangingRoomModel.CanAdmit(people, FreeChangingSpots(), FreeFoyerSpots());

        /// <summary>People waiting in the foyer for a changing spot.</summary>
        public int PeopleQueueing => _changeQueue.Count;

        /// <summary>Changing-room spots in use or reserved by someone on the way (for checks).</summary>
        public int PeopleChanging { get { int n = 0; foreach (var s in _changeSpots) if (s.taken != null) n++; return n; } }

        // ---------------------------------------------------------------- Room visits (ROOM-006)

        const string VisitSpotsPath = "Annex/RoomSpots";

        void BuildVisitSpots()
        {
            EndService(); // CAM-006: your place is being built anew
            LeaveComputer(); FreeLeftDesk(true); // HR-001
            _visitSpots.Clear();
            ClearStaffSpots(); // SYS-002
            var root = _hall.transform.Find(VisitSpotsPath);
            if (root == null) return;
            Physics.SyncTransforms(); // the rooms' wall / furniture colliders may be new this frame (line-of-sight test)
            foreach (Transform t in root)
            {
                if (IsMatchMarker(t.name)) continue; // MATCH-001: match-day places (MatchDay.cs)
                if (IsStaffMarker(t.name)) { AddStaffSpot(root, t); continue; } // SYS-002: hall staff places (HallStaff.cs)
                var facing = t.forward; facing.y = 0f;
                if (facing.sqrMagnitude < 0.001f) continue;
                facing.Normalize();
                if (!FirstReachableApproach(t, out var approach)) continue;
                int cut = t.name.IndexOf('_');
                string kind = cut > 0 ? t.name.Substring(0, cut) : t.name;
                var lp = t.localPosition; // marker height above the floor = seat lift (bike saddle)
                var spot = root.TransformPoint(new Vector3(lp.x, 0f, lp.z));
                var act = t.GetComponent<ActivitySpot>();
                Person.Activity activity = null;
                if (act != null)
                    activity = new Person.Activity
                    {
                        state = act.state, pos = root.TransformPoint(act.rootPos), rot = root.rotation * act.rootRot, machine = act.machine,
                        prop = act.prop, loop = act.loop, cycle = act.cycle, cycleAt = act.cycleAt, arrive = act.arrive,
                    };
                _visitSpots.Add(new VisitSpot { kind = kind, approach = approach, spot = spot, facing = facing, sit = t.name.Contains("_Seat"), standOn = t.name.Contains("_On"), lift = Mathf.Max(0f, lp.y), activity = activity,
                    service = t.TryGetComponent(out ServiceSpot sv) ? sv.service : ClubService.None, computer = sv != null && sv.computer });
            }
        }

        /// <summary>
        /// ROOM-007: people stop at vending machines, water coolers and pro-shop racks standing on the hall floor
        /// ("Snack" spots, 0.5 m in front of the item, facing it). Spots someone is using stay until they leave.
        /// </summary>
        void RefreshHallVisitSpots(HallLayout layout)
        {
            _visitSpots.RemoveAll(s => s.hall && s.taken == null);
            const float cell = HallLayout.CellSize;
            foreach (var item in layout.Items)
            {
                var role = item.Definition.roomRole;
                if (role != RoomRole.VendingMachine && role != RoomRole.WaterCooler && role != RoomRole.ProShop
                    && role != RoomRole.RentalRack && role != RoomRole.FanShop && role != RoomRole.SmoothieBar) continue; // SHOP-001
                var r = item.Rect;
                var centre = new Vector2((r.x + r.w / 2f) * cell, (r.y + r.h / 2f) * cell);
                var front3 = Quaternion.Euler(0f, item.Rotation * 90f, 0f) * Vector3.forward;
                var front = new Vector2(front3.x, front3.z);
                float half = (item.Rotation % 2 == 0 ? r.h : r.w) * cell / 2f;
                var spot = Snap(ToWorld(centre + front * (half + 0.45f)));
                bool used = false;
                foreach (var s in _visitSpots) if (s.hall && (s.spot - spot).sqrMagnitude < 0.05f) used = true;
                if (used || !Reachable(spot)) continue;
                var facing = _hall.transform.TransformDirection(new Vector3(-front.x, 0f, -front.y));
                var activity = role == RoomRole.VendingMachine ? new Person.Activity { arrive = Sfx.VendingDrop } : null; // AUD-005
                _visitSpots.Add(new VisitSpot { kind = "Snack", approach = spot, spot = spot, facing = facing, hall = true, activity = activity, service = ClubServices.For("Snack", role, item.Definition.id) });
            }
        }

        /// <summary>The first walk-up point ("Approach", "Approach_1"…; none = the spot itself) that is on the floor right
        /// there (not snapped through a wall) and reachable from the door.</summary>
        bool FirstReachableApproach(Transform marker, out Vector3 approach)
        {
            bool any = false;
            foreach (Transform a in marker)
            {
                if (!a.name.StartsWith("Approach")) continue;
                any = true;
                if (InSight(marker.position, a.position) && TryApproach(a.position, out approach)) return true;
            }
            approach = default;
            return !any && TryApproach(marker.position, out approach);
        }

        /// <summary>On the floor right there (not moved round a counter) and reachable from the door.</summary>
        bool TryApproach(Vector3 at, out Vector3 approach)
        {
            approach = Snap(at);
            var off = approach - at; off.y = 0f;
            return off.sqrMagnitude < 0.35f * 0.35f && Reachable(approach);
        }

        static readonly RaycastHit[] _sightHits = new RaycastHit[8];

        /// <summary>Nothing solid (a wall, other furniture) between the spot and its walk-up point, at chest height: a
        /// point behind a wall can be reachable the long way round, and the person would then sit down through the wall.
        /// The item's own collider doesn't count (the ray starts inside it); people are ignored.</summary>
        static bool InSight(Vector3 spot, Vector3 approach)
        {
            var from = new Vector3(spot.x, approach.y + 0.9f, spot.z);
            var d = new Vector3(approach.x - spot.x, 0f, approach.z - spot.z);
            float len = d.magnitude;
            if (len < 0.01f) return true;
            int n = Physics.RaycastNonAlloc(from, d / len, _sightHits, len, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (_sightHits[i].collider.GetComponentInParent<Person>() == null) return false;
            return true;
        }

        /// <summary>
        /// Maybe sends <paramref name="p"/> (on the way out) to a free place in one of the club's rooms: members to the
        /// showers, café, gym or physio; visitors to the café or physio; the squad to the gym, physio or showers; coaches to the
        /// office or physio. Purely visual: the money and effects come from the simulation.
        /// </summary>
        void TryRoomVisit(Person p)
        {
            if (_visitSpots.Count == 0 || p.OnErrand) return;
            foreach (var (kind, chance) in visits.For(p.Role))
            {
                if (Random.value >= chance) continue;
                var e = ReserveVisitSpot(p, kind);
                if (e == null) continue;
                if (p.PlanErrand(e)) return;
                e.release();
            }
        }

        Person.Errand ReserveVisitSpot(Person p, string kind)
        {
            VisitSpot spot = null; int free = 0;
            foreach (var s in _visitSpots)
                if (s.kind == kind && s.taken == null && Random.Range(0, ++free) == 0) spot = s; // a random free one
            if (spot == null) return null;
            spot.taken = p;
            var e = new Person.Errand
            {
                approach = spot.approach, spot = spot.spot, facing = spot.facing, sit = spot.sit, standOn = spot.standOn, lift = spot.lift,
                activity = spot.activity, changing = false, changeTo = null, seconds = Random.Range(visits.seconds.x, visits.seconds.y),
            };
            e.release = () => { if (spot.taken == p) spot.taken = null; };
            return e;
        }

        /// <summary>Room places in use or reserved (for checks).</summary>
        public int PeopleVisiting(string kind) { int n = 0; foreach (var s in _visitSpots) if (s.kind == kind && s.taken != null) n++; return n; }
        public int VisitSpots(string kind) { int n = 0; foreach (var s in _visitSpots) if (s.kind == kind) n++; return n; }

        // ---------------------------------------------------------------- Standing (W3)

        void BuildStandSpots()
        {
            _standSpots.Clear();
            var entrance = _hall.blockedAreas != null && _hall.blockedAreas.Count > 0
                ? _hall.blockedAreas[0]
                : new GridRect(0, _hall.gridSize.y / 2 - 2, 4, 4);
            var spots = ClubLifeModel.StandingSpots(entrance);
            for (int i = 0; i < spots.Count && i < moods.maxStanding; i++)
            {
                var p = Snap(ToWorld(spots[i]));
                if (Reachable(p)) _standSpots.Add(new StandSpot { pos = p });
            }
            float cs = HallLayout.CellSize;
            _insideDoor = Snap(ToWorld(new Vector2(entrance.XMax * cs + 0.3f, (entrance.y + entrance.h * 0.5f) * cs)));
        }

        bool GoToStanding(Pair pair)
        {
            StandSpot s1 = null, s2 = null;
            foreach (var s in _standSpots)
            {
                if (s.taken != null) continue;
                if (s1 == null) s1 = s; else { s2 = s; break; }
            }
            if (s1 == null || s2 == null) return false;
            s1.taken = s2.taken = pair;
            pair.standing.Add(s1); pair.standing.Add(s2);
            if (pair.waitStart < 0f) pair.waitStart = Time.time;
            var look = _hall.transform.position;
            pair.a.WalkTo(s1.pos, p => p.StandFacing(look)); // waiting, not playing (KI-052)
            pair.b.WalkTo(s2.pos, p => p.StandFacing(look));
            return true;
        }

        void ReleaseStanding(Pair pair)
        {
            foreach (var s in pair.standing) if (s.taken == pair) s.taken = null;
            pair.standing.Clear();
        }

        /// <summary>
        /// A pooled figure. Coaches prefer a body dressed for their coach type, then any coach body; everyone else a member
        /// body; any free body as the last resort.
        /// </summary>
        Person FreePerson(bool coach = false, CoachRole role = CoachRole.Club, bool? female = null)
        {
            // KI-181: a body that fits the person's name matters more than the coach type's own clothes.
            Person best = null; int bestScore = -1;
            foreach (var p in _pool)
            {
                if (p.Current != Person.State.Pooled) continue;
                int score = (p.IsCoachBody == coach ? 4 : 0) + (Fits(p, female) ? 2 : 0) + (!coach || p.CoachBodyRole == role ? 1 : 0);
                if (score == 7) return p;
                if (score > bestScore) { best = p; bestScore = score; }
            }
            return best;
        }

        const int MostExtraCoaches = 10, MostExtraPlayers = 12;
        int _extraCoaches, _extraPlayers;

        /// <summary>A free figure with exactly this body; when all of them are out, one more is made, up to <paramref name="most"/>.</summary>
        Person WithBody(CharacterBody body, ref int extra, int most)
        {
            foreach (var p in _pool) if (p.Current == Person.State.Pooled && p.Body == body) return p;
            if (extra >= most) return null;
            extra++;
            var made = Person.Create(_peopleRoot, skinMaterial, memberShirt, batMaterial, _pool.Count, _kit, batModel, body);
            _pool.Add(made);
            return made;
        }

        /// <summary>The body on this player's portrait (null: no character art, or nobody in particular).</summary>
        CharacterBody PlayerBody(int? id, string name)
        {
            int i = id.HasValue && _kit != null ? PlayerBodyIndex(id.Value, name) : -1;
            return i >= 0 ? _kit.members[i] : null;
        }

        /// <summary>The player of that name in our squad or a league club (null: nobody we know).</summary>
        int? PlayerId(string name, int clubId)
        {
            if (clubId == League.Us) { foreach (var p in _sim.Club.Players) if (p.Name == name) return p.Id; return null; }
            var club = _sim.League.Rival(clubId);
            if (club != null) foreach (var p in club.Players) if (p.Name == name) return p.Id;
            return null;
        }

        /// <summary>KI-230: a free figure that looks like this player's portrait.</summary>
        Person PlayerPerson(int? id, string name)
        {
            var body = PlayerBody(id, name);
            return (body != null ? WithBody(body, ref _extraPlayers, MostExtraPlayers) : null) ?? FreePerson(female: NameGenerator.IsFemale(name));
        }

        /// <summary>The figure for the squad player who comes next.</summary>
        Person NextSquadPerson()
        {
            var name = NextSquad(out var player);
            return PlayerPerson(player?.Id ?? (name != null && _guests != null && _guests.PlayerIds.TryGetValue(name, out int id) ? id : (int?)null), name);
        }

        /// <summary>KI-228: a free figure with this coach's own body, the one on their portrait. When all of them are out, one more is made.</summary>
        Person CoachPerson(Coach c, CoachRole role)
        {
            int i = c != null && _kit != null ? _kit.CoachBodyOf(c.Name, role, c.Face) : -1;
            return (i >= 0 ? WithBody(_kit.coaches[i], ref _extraCoaches, MostExtraCoaches) : null) ?? FreePerson(true, role, NameGenerator.IsFemale(c?.Name));
        }

        void GoToTable(Pair pair, TableSlot table)
        {
            ReleaseSeats(pair);
            ReleaseStanding(pair);
            pair.waitStart = -1f;
            pair.table = table;
            pair.since = Time.time;
            table.pair = pair;
            pair.arrivedA = pair.arrivedB = false;
            pair.playUntil = -1f;
            pair.a.StandUp(); pair.b.StandUp();
            pair.robotDrill = table.robot;
            pair.bHits = pair.swapped = false;
            pair.swapAt = pair.resume = -1f;
            table.rallyT = 0f; table.towardsB = true;
            // KI-052: whoever gets there first waits at the table (partner may still be changing); the rally starts
            // only when both are in place.
            if (pair.robotDrill) { WalkToDrill(pair, table); return; }
            pair.a.WalkTo(table.spotA, p => ArrivedAtTable(pair, table, p, table.spotA));
            pair.b.WalkTo(table.spotB, p => ArrivedAtTable(pair, table, p, table.spotB));
        }

        /// <summary>BUILD-004: the hitter goes to the far end, facing the robot; the partner waits behind the robot end.</summary>
        void WalkToDrill(Pair pair, TableSlot table)
        {
            pair.arrivedA = pair.arrivedB = false;
            var aSpot = pair.bHits ? table.asideSpot : table.hitSpot;
            var bSpot = pair.bHits ? table.hitSpot : table.asideSpot;
            pair.a.WalkTo(aSpot, p => ArrivedAtTable(pair, table, p, aSpot));
            pair.b.WalkTo(bSpot, p => ArrivedAtTable(pair, table, p, bSpot));
        }

        /// <summary>Halfway through a robot drill the two swap: the partner gets their turn (BUILD-004).</summary>
        void SwapDrill(Pair pair)
        {
            pair.swapped = true;
            pair.resume = Mathf.Max(5f, pair.playUntil - Time.time);
            pair.playUntil = -1f;
            pair.since = Time.time;
            pair.bHits = true;
            pair.a.StandUp(); pair.b.StandUp();
            WalkToDrill(pair, pair.table);
        }

        /// <summary>KI-141: only someone standing at their place plays; a pair whose way ends elsewhere gives the table back.</summary>
        void ArrivedAtTable(Pair pair, TableSlot table, Person p, Vector3 spot)
        {
            if (pair.table != table || pair.leaving) return;
            if (!AtSpot(p, spot)) { SendHome(pair); return; }
            if (p == pair.a) pair.arrivedA = true; else pair.arrivedB = true;
            StartRallyWhenBoth(pair, table);
        }

        static bool AtSpot(Person p, Vector3 spot) => Person.IsAt(p.transform.position, spot, 1f);

        void StartRallyWhenBoth(Pair pair, TableSlot table)
        {
            if (pair.table != table || pair.leaving) return;
            if (pair.robotDrill && pair.arrivedA && pair.arrivedB)
            {
                var hitter = pair.Hitter;
                hitter.PlayFacing(table.robotEnd);
                (hitter == pair.a ? pair.b : pair.a).StandFacing(table.hitSpot); // watching, collecting balls
                return;
            }
            if (pair.arrivedA && pair.arrivedB) { pair.a.PlayFacing(table.centre); pair.b.PlayFacing(table.centre); return; }
            if (pair.arrivedA) pair.a.StandFacing(table.centre);
            if (pair.arrivedB) pair.b.StandFacing(table.centre);
        }

        bool GoToSeats(Pair pair)
        {
            Seat s1 = null, s2 = null;
            foreach (var s in _seats)
            {
                if (s.taken != null || s.coach != null) continue;
                if (s1 == null) s1 = s; else { s2 = s; break; }
            }
            if (s1 == null || s2 == null) return false;
            s1.taken = s2.taken = pair;
            pair.seats.Add(s1); pair.seats.Add(s2);
            ReleaseStanding(pair);
            if (pair.waitStart < 0f) pair.waitStart = Time.time;
            pair.a.WalkTo(s1.approach, p => p.Sit(s1.sit, s1.facing));
            pair.b.WalkTo(s2.approach, p => p.Sit(s2.sit, s2.facing));
            return true;
        }

        void ReleaseSeats(Pair pair)
        {
            foreach (var s in pair.seats) if (s.taken == pair) s.taken = null;
            pair.seats.Clear();
        }

        float _nextOutOfOrder;

        /// <summary>
        /// MAINT-004: a table that breaks or gets a repairer stops its game: the players move to a free table, or go home
        /// if there is none (a squad session with its coach goes home). Nobody is sent there until it is fixed.
        /// </summary>
        void UpdateOutOfOrder()
        {
            if (_crew == null || _hall == null || _hall.State == null || Time.unscaledTime < _nextOutOfOrder) return;
            _nextOutOfOrder = Time.unscaledTime + 0.25f;
            foreach (var t in _tables.Values)
            {
                var item = t.item;
                bool off = item != null && (_crew.OutOfOrder(item) || (item.Definition.isTable && !_hall.State.TablePlayable(item))); // SYS-003: no net / no balls
                if (off == t.outOfOrder) continue;
                t.outOfOrder = off;
                if (!off || t.pair == null || t.pair.leaving) continue;
                if (t.pair == _mpInvite) continue; // TECH-011b: your invite is called off (UpdateInvite)
                var pair = t.pair;
                var other = pair.coach == null && !pair.squad ? FreeTable() : null;
                if (other == null) { SendHome(pair); continue; }
                EndManagerPlay(pair); // TECH-006: you step out first
                EndCoaching(pair);
                EndCheck(pair);
                EndTidy(pair);
                if (t.coachAt != null && t.coachAt == pair.coach) t.coachAt = null;
                t.pair = null;
                if (t.ball != null) t.ball.SetActive(false);
                GoToTable(pair, other);
            }
        }

        void SendHome(Pair pair)
        {
            if (pair.leaving) return;
            if (pair.outside) { TurnRound(pair); return; } // LIFE-001: never got here
            EndManagerPlay(pair); // TECH-006: you hand the place back first
            if (pair.leaving) return; // TECH-011: your invited game ended, which already sent them home
            EndTidy(pair); // LIFE-002
            EndCoaching(pair); // TECH-003: the coach may be standing in for a player
            EndCheck(pair); // TECH-005: a check of this pair ends with them
            pair.leaving = true;
            ReleaseSeats(pair);
            ReleaseStanding(pair);
            if (pair.coach != null && !Gone(pair.coach, pair))
            {
                if (pair.table != null && pair.table.coachAt == pair.coach) pair.table.coachAt = null;
                pair.coach.StandUp();
                TryRoomVisit(pair.coach); // ROOM-006: the office
                GoHome(pair.coach);
            }
            if (pair.table != null)
            {
                if (pair.table.pair == pair) pair.table.pair = null;
                if (pair.table.ball != null) pair.table.ball.SetActive(false);
                pair.table = null;
            }
            foreach (var p in new[] { pair.a, pair.b })
            {
                if (Gone(p, pair)) continue; // already despawned / reused by someone else
                p.StandUp();
                if (p.Role == MoodRole.Robot) { p.WalkTo(DockOf(p), q => q.Despawn(), leaving: true); continue; } // REGION-001
                if (!pair.turnedAway) TryRoomVisit(p); // ROOM-006: café, showers, gym, physio (else change back)
                if (!pair.turnedAway) TryChangingStop(p, arriving: false);
                GoHome(p);
            }
        }

        /// <summary>Despawned, or already reused by someone else (pooled figures are shared over time).</summary>
        static bool Gone(Person p, object owner) => p.Current == Person.State.Pooled || p.Owner != owner;

        void UpdatePairs()
        {
            for (int i = _pairs.Count - 1; i >= 0; i--)
            {
                var pair = _pairs[i];
                if (pair.leaving)
                {
                    if (Gone(pair.a, pair) && Gone(pair.b, pair) && (pair.coach == null || Gone(pair.coach, pair))) _pairs.RemoveAt(i);
                    else if (Time.time - pair.since > 180f) // stuck guard: only figures this pair still owns
                    {
                        if (!Gone(pair.a, pair)) pair.a.Despawn();
                        if (!Gone(pair.b, pair)) pair.b.Despawn();
                        if (pair.coach != null && !Gone(pair.coach, pair)) pair.coach.Despawn();
                        _pairs.RemoveAt(i);
                    }
                    continue;
                }
                if (Gone(pair.a, pair) || Gone(pair.b, pair)) { SendHome(pair); continue; } // KI-052: partner vanished: don't play alone
                if (pair.outside) { if (Time.time - pair.since > 240f) SendHome(pair); continue; } // LIFE-001: on the way here
                if (pair.a.OnErrand || pair.b.OnErrand)
                {
                    // Changing or queueing for the changing room: give-up timers wait (DR-027).
                    pair.since = Time.time;
                    if (pair.waitStart >= 0f) pair.waitStart = Time.time;
                }
                if (pair.table != null)
                {
                    if (pair.coachDue && pair.arrivedA && pair.arrivedB) BringSquadCoach(pair);
                    if (pair.playUntil < 0f && pair.arrivedA && pair.arrivedB)
                    {
                        pair.playUntil = Time.time + (pair.resume > 0f ? pair.resume
                            : Random.Range(playSeconds.x, playSeconds.y) * (pair.squad ? 1.6f : 1f));
                        // Robot drill: swap halfway (not with a coach as the partner: the coach only feeds and watches).
                        if (pair.robotDrill && !pair.swapped && pair.b.Role != MoodRole.PerformanceCoach)
                            pair.swapAt = (Time.time + pair.playUntil) * 0.5f;
                    }
                    else if (pair.robotDrill && !pair.swapped && pair.swapAt > 0f && pair.playUntil > 0f && Time.time >= pair.swapAt)
                        SwapDrill(pair);
                    else if (pair.playUntil > 0f && Time.time >= pair.playUntil)
                    {
                        if (TidyUp(pair)) continue; // LIFE-002: their balls first
                        // The last rally ends with the ball on the floor (heard only at the table being listened to).
                        if (IsHeard(pair.table.itemId)) ClubAudio.Play(Sfx.BallFloor, pair.table.centre + Vector3.up * 0.3f);
                        SendHome(pair);
                    }
                    else if (pair.playUntil < 0f && Time.time - pair.since > 120f)
                        SendHome(pair); // never got there (blocked): give up
                }
                else if (pair.seats.Count > 0 || pair.standing.Count > 0)
                {
                    var table = FreeTable();
                    if (table != null) GoToTable(pair, table); // a table freed up: stop waiting
                    else if (pair.standing.Count > 0) GoToSeats(pair); // a bench seat freed up: sit down
                    else if (pair.waitStart >= 0f && Time.time - pair.waitStart > 150f) SendHome(pair); // gave up
                }
            }
        }

        // ---------------------------------------------------------------- Staff (STAFF-002)

        void UpdateSquad(float speed)
        {
            var club = _sim.Club;
            int perf = 0;
            foreach (var c in CoachesHere) if (c.Role == CoachRole.Performance && WorksHere(c)) perf++;
            int squad = _guests != null ? _guests.Players.Count : (TeamHere != null ? TeamHere.Players.Count : club.Players.Count) - TraineesOut - LearnersOut; // PLAY-002: one trains with you
            int wanted = AtHome || TeamHere != null ? ClubLifeModel.SquadSessions(squad, perf > 0) : 0;
            for (int i = _pairs.Count - 1; i >= 0; i--) // KI-229: sold, sent away or let go: they leave the hall
                if (_pairs[i].squad && !_pairs[i].leaving && _pairs[i] != _mpPair && (LeftClub(_pairs[i].a) || LeftClub(_pairs[i].b) || LeftClub(_pairs[i].coach))) SendHome(_pairs[i]);
            int active = 0;
            foreach (var pr in _pairs) if (pr.squad && !pr.lesson && !pr.leaving) active++;
            for (int i = _pairs.Count - 1; i >= 0 && active > wanted; i--) // squad shrank: end sessions
                if (_pairs[i].squad && !_pairs[i].lesson && !_pairs[i].leaving && _pairs[i] != _mpPair) { SendHome(_pairs[i]); active--; } // KI-191: not your own game
            if (active >= wanted || Time.time < _nextSquadSpawn) return;
            _nextSquadSpawn = Time.time + spawnInterval * 2f / Mathf.Max(0.01f, speed);
            int coachesShown = 0;
            foreach (var pr in _pairs) if (pr.squad && !pr.leaving && (pr.coach != null || pr.coachDue)) coachesShown++;
            SpawnSquadSession(lone: squad == 1, coachAvailable: coachesShown < perf);
        }

        bool AnyWalkerLeft()
        {
            foreach (var w in _walkers) if (!w.leaving && LeftClub(w.p)) return true;
            return false;
        }

        /// <summary>A figure of a squad player or coach who isn't in the club any more.</summary>
        bool LeftClub(Person p)
        {
            if (p == null || _guests != null || p.Current == Person.State.Pooled) return false;
            if (p.Coach != null) return _sim.Club.FindCoach(p.Coach.Id) == null;
            if (p.Trainee?.Squad == null) return false;
            foreach (var q in _sim.Club.Players) if (q.Id == p.Trainee.Squad.Id) return false;
            return true;
        }

        /// <param name="coachAvailable">A performance coach is not yet shown at another session (one figure per real coach).</param>
        void SpawnSquadSession(bool lone, bool coachAvailable)
        {
            var table = FreeTable();
            if (table == null) return; // squad doesn't queue on benches
            if (!ChangingRoomAdmits(2)) return;
            var a = NextSquadPerson(); if (a == null) return;
            a.Spawn(_entrance, false, _squadShirt);
            AssignSquad(a); // before the partner is picked: the next name is somebody else's
            var b = lone ? CoachPerson(NextCoach(CoachRole.Performance), CoachRole.Performance)
                         : NextSquadPerson();
            if (b == null) { a.Despawn(); return; }
            b.Spawn(_entrance, false, lone ? _coachShirt : _squadShirt); // a lone player trains with the coach
            var pair = new Pair { a = a, b = b, since = Time.time, squad = true };
            a.Owner = b.Owner = pair;
            if (lone) AssignCoach(b, CoachRole.Performance); else AssignSquad(b);
            pair.coachDue = !lone && coachAvailable; // the coach comes once both players are at the table
            _pairs.Add(pair);
            if (_hallFilled && ComingOutside + 2 <= OutsideEachWay && ComeFromOutside(pair, EnterPair)) return; // LIFE-001
            TryChangingStop(a, arriving: true); TryChangingStop(b, arriving: true); // coaches skip it (settings)
            GoToTable(pair, table);
        }

        /// <summary>The squad's performance coach walks in once both players are at their table (KI-051).</summary>
        void BringSquadCoach(Pair pair)
        {
            pair.coachDue = false;
            var table = pair.table;
            if (table == null) return;
            var c = CoachPerson(NextCoach(CoachRole.Performance), CoachRole.Performance);
            if (c == null) return;
            ReleaseCoachSpot(table);
            c.Spawn(_entrance, false, _coachShirt);
            c.SetBatVisible(false);
            AssignCoach(c, CoachRole.Performance);
            pair.coach = c;
            c.Owner = pair;
            table.coachAt = c;
            c.WalkTo(table.coachSpot, p => p.PlayFacing(table.centre));
        }

        /// <summary>Gives a squad figure the identity of a squad player not already on show.</summary>
        void AssignSquad(Person p)
        {
            p.Role = MoodRole.Squad;
            var name = NextSquad(out var player);
            if (name == null) { Name(p); return; }
            p.Be(player);
            p.DisplayName = name;
        }

        /// <summary>The squad player who comes next (not on show yet): their name, and in the own club the player.</summary>
        string NextSquad(out Trainee player)
        {
            player = null;
            if (_guests != null)
            {
                foreach (var name in _guests.Players) if (!ShownName(name)) return name;
                return null;
            }
            if (TeamHere != null)
            {
                foreach (var pl in TeamHere.Players) if (FigureOf(null, pl) == null) { player = new Trainee(pl, TeamHere); return pl.Name; }
                return null;
            }
            foreach (var pl in _sim.Club.Players)
                if (!Shown(pl, null)) { player = new Trainee(pl); return pl.Name; }
            return null;
        }

        void AssignCoach(Person p, CoachRole role)
        {
            p.Role = role == CoachRole.Club ? MoodRole.ClubCoach : MoodRole.PerformanceCoach;
            var c = NextCoach(role);
            if (c == null) { Name(p); return; }
            p.Coach = c;
            p.DisplayName = c.Name;
        }

        /// <summary>The coach of that type who comes next (works here, not on show yet).</summary>
        Coach NextCoach(CoachRole role)
        {
            foreach (var c in CoachesHere) if (c.Role == role && WorksHere(c) && !Shown(null, c)) return c;
            return null;
        }

        bool ShownName(string name)
        {
            foreach (var q in _pool) if (q.Current != Person.State.Pooled && q.DisplayName == name) return true;
            return false;
        }

        bool Shown(ClubPlayer player, Coach coach)
        {
            foreach (var q in _pool)
            {
                if (q.Current == Person.State.Pooled) continue;
                if (player != null && q.Player == player) return true;
                if (coach != null && q.Coach == coach) return true;
            }
            return false;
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
            foreach (var c in CoachesHere) if (c.Role == CoachRole.Club && WorksHere(c)) clubCoaches++;
            int wanted = ClubLifeModel.VisibleClubCoaches(clubCoaches);

            int active = 0;
            for (int i = _walkers.Count - 1; i >= 0; i--)
            {
                var w = _walkers[i];
                if (w.leaving) { if (Gone(w.p, w)) _walkers.RemoveAt(i); continue; }
                active++;
            }
            for (int i = _walkers.Count - 1; i >= 0; i--) // a coach was let go (KI-229: that one leaves, not another)
            {
                var w = _walkers[i];
                if (w.leaving || !(LeftClub(w.p) || active > wanted && !AnyWalkerLeft())) continue;
                LeaveTable(w);
                EndIdle(w);
                w.leaving = true;
                w.p.StandUp();
                GoHome(w.p);
                active--;
            }
            if (active < wanted)
            {
                var p = CoachPerson(NextCoach(CoachRole.Club), CoachRole.Club);
                if (p != null)
                {
                    p.Spawn(_entrance, false, _coachShirt);
                    p.SetBatVisible(false);
                    AssignCoach(p, CoachRole.Club);
                    var walker = new CoachWalker { p = p };
                    p.Owner = walker;
                    _walkers.Add(walker);
                }
            }

            foreach (var w in _walkers)
            {
                if (w.leaving) continue;
                if (w.at != null && w.at.coaching != null && w.at.coaching.coach == w.p) continue; // TECH-003: mid-lesson
                bool coaching = w.at != null && w.at.coachAt == w.p && TableActive(w.at);
                if (coaching && Time.time >= w.until && NeedsLesson(w.at)) w.until = Time.time + 5f; // TECH-003: still watching a fault
                if (coaching && Time.time < w.until) continue;
                if (!coaching && w.at != null) LeaveTable(w); // players gone (or never arrived): don't stand there alone
                var next = MemberTableNeedingCoach(w.at);
                if (next == null)
                {
                    if (coaching) { w.until = Time.time + 8f; continue; } // nobody else to visit: stay a bit longer
                    bool talkOver = w.talkSeat != null && w.talkSeat.taken == null; // the person got a table
                    bool taskOver = (w.round && !OnRound(w.p)) || (w.helping != null && !GameOn(w.helping)); // STAFF-007
                    if (!w.idle || Time.time >= w.until || talkOver || taskOver) StartIdle(w);
                    continue;
                }
                LeaveTable(w);
                EndIdle(w);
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

        /// <summary>Both members of a (non-squad) pair are at this table: worth coaching (KI-051).</summary>
        static bool TableActive(TableSlot t) =>
            t.pair != null && CoachIdleModel.TableNeedsCoaching(true, t.pair.squad, t.pair.leaving, t.pair.arrivedA, t.pair.arrivedB);

        /// <summary>A reachable table where members are playing and no coach stands yet (prefers a different table).</summary>
        TableSlot MemberTableNeedingCoach(TableSlot current)
        {
            TableSlot best = null;
            bool bestFault = false;
            foreach (var t in _tables.Values)
            {
                if (t == current || !t.reachable || t.coachAt != null || !TableActive(t)) continue;
                // TECH-003: a coach goes where someone shows a habit worth fixing.
                bool fault = NeedsLesson(t);
                if (best == null || (fault && !bestFault) || (fault == bestFault && Random.value < 0.5f)) { best = t; bestFault = fault; }
            }
            return best;
        }

        /// <summary>
        /// No table to coach (KI-051, STAFF-007): help at a table that has a coach, talk to someone waiting on a bench, rest
        /// on a free seat, or go round the hall. A table with players always takes priority (checked every frame).
        /// </summary>
        void StartIdle(CoachWalker w)
        {
            EndIdle(w);
            w.idle = true;
            w.until = Time.time + Random.Range(15f, 25f);
            int waiting = 0, free = 0;
            foreach (var s in _seats)
            {
                if (s.taken != null && !s.taken.leaving) waiting++;
                else if (s.taken == null && s.coach == null) free++;
            }
            var p = w.p;
            var help = TableToHelp(out var helpSpot);
            switch (CoachIdleModel.Choose(waiting, free, help != null, Random.value))
            {
                case CoachIdle.Help:
                    w.helping = help;
                    help.helper = p; help.helperCallAt = 0f;
                    w.until = Time.time + Random.Range(25f, 40f);
                    p.WalkTo(helpSpot, q => q.PlayFacing(help.centre)); // no bat: talks them through it
                    return;
                case CoachIdle.Talk:
                {
                    Seat target = null;
                    int k = 0;
                    foreach (var s in _seats)
                        if (s.taken != null && !s.taken.leaving && Random.Range(0, ++k) == 0) target = s; // random waiting person
                    if (target == null) break;
                    w.talkSeat = target;
                    var stand = Snap(target.sit + target.facing * 1.0f); // in front of them
                    var face = target.sit;
                    p.WalkTo(stand, q => q.PlayFacing(face)); // no bat: the Talk animation
                    return;
                }
                case CoachIdle.Rest:
                {
                    Seat target = null;
                    int k = 0;
                    foreach (var s in _seats)
                        if (s.taken == null && s.coach == null && Random.Range(0, ++k) == 0) target = s;
                    if (target == null) break;
                    w.restSeat = target;
                    target.coach = p;
                    p.WalkTo(target.approach, q => q.Sit(target.sit, target.facing));
                    return;
                }
            }
            if (StartRound(p)) { w.round = true; w.until = Time.time + RoundLimit; return; }
            // No room to walk: just inside the door, out of the way, looking into the hall.
            var aside = Snap(_insideDoor + new Vector3(Random.Range(0.5f, 1.5f), 0f, Random.Range(-2.5f, 2.5f)));
            var look = _hall.transform.position;
            p.WalkTo(aside, q => q.StandFacing(look));
        }

        /// <summary>Ends an idle spell: frees the seat it rested on and stands up.</summary>
        void EndIdle(CoachWalker w)
        {
            if (!w.idle) return;
            if (w.restSeat != null && w.restSeat.coach == w.p) w.restSeat.coach = null;
            w.restSeat = null;
            w.talkSeat = null;
            if (w.helping != null && w.helping.helper == w.p) w.helping.helper = null;
            w.helping = null;
            w.round = false;
            EndRound(w.p);
            w.idle = false;
            w.p.StandUp();
        }

        // ---------------------------------------------------------------- Rallies

        void AnimateRallies(float speed)
        {
            foreach (var t in _tables.Values) AnimateTable(t, speed);
            if (_matchSlot != null) AnimateTable(_matchSlot, speed); // MATCH-001
        }

        void AnimateTable(TableSlot t, float speed)
        {
            if (t == _mpTable && _bmOn) { AnimateMachine(t, speed); return; } // PLAY-003
            if (t == _mpTable && speed > 0f) speed = 1f; // PLAY-001: your game runs at real pace
            bool playing = t.pair != null && t.pair.playUntil > 0f && t.pair.arrivedA && t.pair.arrivedB;
            if (!playing || t.paused) { t.phase = RallyPhase.None; if (!playing) t.aServed = true; if (t.ball != null && t.ball.activeSelf) t.ball.SetActive(false); return; }
            if (t.ball == null) t.ball = MakeBall();
            if (!t.ball.activeSelf) t.ball.SetActive(true);

            bool drill = t.pair.robotDrill;
            // Someone passing pushed a player off their spot: the ball drops, and play starts again once they are back.
            bool outOfPlace = t.pair.a.OutOfPlace || t.pair.b.OutOfPlace;
            if (outOfPlace && (t.phase == RallyPhase.Rally || t.phase == RallyPhase.Serve))
            {
                if (t == _mpTable) MpLet();
                t.phase = RallyPhase.Missed; t.phaseT = 0f;
                t.missFrom = t.ball.transform.position;
            }
            if (t.phase == RallyPhase.None && outOfPlace) return;
            // ANIM-002: a rally starts with a serve and ends with a missed ball; then the other player serves.
            if (t.phase == RallyPhase.None && t == _mpTable && !MpReadyToServe(t.aServed)) return; // PLAY-001: your serve waits for the swipe
            if (t.phase == RallyPhase.None)
            {
                if (!drill && t.pair.a.HasStrokes && t.pair.b.HasStrokes) StartServe(t, t.aServed);
                else
                {
                    t.phase = RallyPhase.Rally; t.serve = false;
                    t.hitFrom = drill ? t.nozzle : t.pair.a.StrokeContact;
                    if (drill) QueueRobotStroke(t); // TECH-002: the drill's strokes
                }
            }
            if (t.phase == RallyPhase.Serve) { AnimateServe(t); return; }
            if (t.phase == RallyPhase.Missed) { AnimateMiss(t); return; }
            if (t.phase == RallyPhase.Blocked) { AnimateBlocked(t); return; }
            if (t.phase == RallyPhase.Error) { AnimateError(t, speed); return; }
            if (t == _mpTable) { MpFly(t, speed); return; } // PLAY-001: your own game
            if (t == _arenaSlot) { ArenaFly(t, speed); return; } // MATCH-006
            bool planned = !drill && t.planner != null && t.plannedFor == t.pair;
            // The robot feeds no lobs; partners swap during a drill.
            if (drill && !t.pair.Hitter.VariesStrokes && t.pair.Hitter.HasStrokes) t.pair.Hitter.BeginStrokes(false);

            float before = t.rallyT;
            t.rallyT += Time.deltaTime * speed / rallyHalfSeconds;
            bool hit = false;
            if (t.rallyT >= 1f)
            {
                if (!drill && !planned && t.pair.a.HasStrokes && --t.hitsLeft < 0)
                {
                    // The receiver misses this one.
                    t.phase = RallyPhase.Missed; t.phaseT = 0f;
                    t.missFrom = t.ball.transform.position;
                    return;
                }
                t.rallyT -= 1f;
                before = 0f;
                t.towardsB = !t.towardsB;
                t.serve = false;
                // Robot drill: towardsB = the ball flies to the hitter; only the hitter swings (the robot feeds silently).
                var striker = !drill ? (t.towardsB ? t.pair.a : t.pair.b) : t.towardsB ? null : t.pair.Hitter;
                if (striker != null) { t.hitFrom = striker.StrokeContact; striker.Swing(); hit = true; t.newFlight = true; } // the player who just hit
                else
                {
                    t.hitFrom = t.nozzle; // fed by the robot
                    QueueRobotStroke(t);
                }
                if (planned && PlayPlanned(t, striker)) return;
            }
            Vector3 hitTo;
            if (planned) hitTo = (t.towardsB ? t.pair.b : t.pair.a).NextContact;
            else if (!drill) hitTo = (t.towardsB ? t.pair.b : t.pair.a).StrokeContact;
            else if (t.towardsB) hitTo = t.pair.Hitter.StrokeContact;
            else hitTo = Vector3.Lerp(t.hitSpot, t.robotEnd, 0.87f) + Vector3.up * 0.95f;
            if (t.newFlight || t.lineTo == Vector3.zero) { t.lineTo = hitTo; t.newFlight = false; } // TECH-010
            float u = t.rallyT, floor = t.centre.y;
            // AUD-001: bat on the hit, table when the ball crosses a bounce point this frame.
            // DR-029: only the table the player is listening to.
            if (IsHeard(t.itemId))
            {
                // AUD-006: a planned shot sounds like its stroke, and lands on the table or its edge.
                if (hit) ClubAudio.Play(planned ? StrokeSounds.Contact(t.shot.kind) : Sfx.BallBat, t.hitFrom);
                else if (before < (planned ? t.bounceU : RallyModel.BounceAt) && u >= (planned ? t.bounceU : RallyModel.BounceAt))
                    ClubAudio.Play(planned ? PlannedBounce(t) : Sfx.BallTable, t.ball.transform.position);
                else if (t.serve && before < RallyModel.ServeBounceAt && u >= RallyModel.ServeBounceAt)
                    ClubAudio.Play(Sfx.BallTable, t.ball.transform.position);
            }
            var pos = planned ? PlannedFlight(t, t.shot, t.hitFrom, hitTo, u) : RallyModel.Flight(t.hitFrom, hitTo, floor, u, t.serve);
            var was = t.ball.transform.position;
            t.ball.transform.position = pos;
            // The ball hits someone, or reaches someone standing between the players (as a real player would stop).
            var blocker = Blocker(t);
            if (InTheWay(t, pos, floor) != null
                || blocker != null && new Vector2(blocker.transform.position.x - pos.x, blocker.transform.position.z - pos.z).sqrMagnitude < 0.36f)
                Block(t, pos, pos - was);
        }

        // ---------------------------------------------------------------- Interrupted games (ANIM-004)

        const float BodyRadius = 0.24f, BodyHeight = 1.75f;

        /// <summary>Someone who isn't playing at this table and whose body the ball is in; null when none.</summary>
        Person InTheWay(TableSlot t, Vector3 ball, float floor)
        {
            float up = ball.y - floor;
            if (up < 0.05f || up > BodyHeight) return null;
            foreach (var p in Person.All)
            {
                if (p.Current == Person.State.Pooled || p.PlayerDriven || p == t.pair.a || p == t.pair.b) continue; // CAM-005: the manager never stops a game
                var d = p.transform.position - ball;
                if (d.x * d.x + d.z * d.z < BodyRadius * BodyRadius) return p;
            }
            return null;
        }

        bool WayBlocked(TableSlot t) => Blocker(t) != null;

        /// <summary>Someone standing on the line between the two players (or the hitter and the robot); null when nobody.</summary>
        Person Blocker(TableSlot t)
        {
            Vector3 from = t.pair.robotDrill ? t.hitSpot : t.spotA, to = t.pair.robotDrill ? t.robotEnd : t.spotB;
            var line = new Vector2(to.x - from.x, to.z - from.z);
            float length = line.magnitude;
            if (length < 0.01f) return null;
            line /= length;
            foreach (var p in Person.All)
            {
                if (p.Current == Person.State.Pooled || p.PlayerDriven || p == t.pair.a || p == t.pair.b) continue; // CAM-005: the manager never stops a game
                var d = new Vector2(p.transform.position.x - from.x, p.transform.position.z - from.z);
                float along = Vector2.Dot(d, line);
                if (along < 0f || along > length) continue;
                if (Mathf.Abs(d.x * line.y - d.y * line.x) < BodyRadius + 0.25f) return p;
            }
            return null;
        }

        /// <summary>The ball hit someone in its way: it drops off them, the game stops, and the players are not pleased.</summary>
        const float BlockPatience = 4f;

        void Block(TableSlot t, Vector3 at, Vector3 travel)
        {
            if (t == _mpTable) MpLet(); // your game: the point is played again
            t.phase = RallyPhase.Blocked; t.phaseT = 0f; t.clearFor = 0f;
            t.missFrom = at;
            var back = new Vector3(-travel.x, 0f, -travel.z).normalized;
            t.blockedWay = back * 0.35f + new Vector3(back.z, 0f, -back.x) * Random.Range(-0.2f, 0.2f);
            if (IsHeard(t.itemId)) ClubAudio.Play(Sfx.BallBat, at);
            t.pair.a.BeginReady(); t.pair.b.BeginReady();
            t.pair.interruptedAt = Time.time;
            foreach (var p in new[] { t.pair.a, t.pair.b }) { p.NextReasonTime = 0f; p.NextBubbleTime = 0f; } // say so now
            _hall.State.RegisterInterruption();
        }

        /// <summary>The ball drops and rolls off; play starts again once nobody stands between the players.</summary>
        void AnimateBlocked(TableSlot t)
        {
            float before = t.phaseT;
            t.phaseT += Time.deltaTime;
            var pos = RallyModel.Missed(t.missFrom, t.blockedWay, t.centre.y, t.phaseT * 0.5f); // a dead ball: slow
            pos = KeepInCourt(t, pos, before);
            t.ball.transform.position = pos;
            if (before < 0.6f && t.phaseT >= 0.6f && IsHeard(t.itemId)) ClubAudio.Play(Sfx.BallFloor, pos);
            if (t.phaseT < RallyModel.MissSeconds) return;
            // Someone who just stands in the way is played round after a while: the game never hangs on them.
            bool waitedLong = t.phaseT > RallyModel.MissSeconds + BlockPatience;
            t.clearFor = (WayBlocked(t) && !waitedLong) || t.pair.a.OutOfPlace || t.pair.b.OutOfPlace ? 0f : t.clearFor + Time.deltaTime;
            if (t.clearFor < 0.6f) return;
            if (t.pair.robotDrill || !t.pair.a.HasStrokes || !t.pair.b.HasStrokes) t.phase = RallyPhase.None; // the feed / rally starts again
            else StartServe(t, t.aServed);
        }

        void StartServe(TableSlot t, bool aServes)
        {
            if (t == _mpTable && !MpReadyToServe(aServes)) // PLAY-001: your serve waits for the swipe
            {
                t.aServed = aServes; t.phase = RallyPhase.None;
                t.pair.a.BeginReady(); t.pair.b.BeginReady();
                return;
            }
            bool arena = t == _arenaSlot; // MATCH-006: its length is set with the point
            if (!arena) t.hitsLeft = t == _matchSlot ? RallyModel.MatchLength(UnityEngine.Random.value) : RallyModel.Length(UnityEngine.Random.value); // KI-102
            bool planned = EnsureSession(t);
            bool yours = t == _mpTable;
            if (yours) MpPlanServe(t, aServes); // PLAY-001
            else if (arena) ArenaPlanServe(t, aServes);
            else if (planned) aServes = PlanServe(t, aServes); // TECH-002
            t.towardsB = aServes;
            t.phase = RallyPhase.Serve; t.phaseT = yours ? (aServes == _mpIsA ? MpServeFrom : MpTheirServeFrom) : 0f;
            (aServes ? t.pair.a : t.pair.b).BeginServe(planned || yours ? t.shot.serveId : null, t.phaseT); // TECH-004: the serve's own clip
            (aServes ? t.pair.b : t.pair.a).BeginReady();
        }

        /// <summary>The ball rests in the server's palm, is tossed, and the bat meets it (real time, like the clip).</summary>
        void AnimateServe(TableSlot t)
        {
            var server = t.towardsB ? t.pair.a : t.pair.b;
            var receiver = t.towardsB ? t.pair.b : t.pair.a;
            float before = t.phaseT;
            t.phaseT += Time.deltaTime;
            float lead = RallyModel.ServeHitAt - RallyModel.ReceiverLead;
            if (before < lead && t.phaseT >= lead) receiver.BeginStrokes(true);
            var hit = server.ServeContact;
            if (t.phaseT < RallyModel.ReleaseAt) { t.missFrom = server.LeftPalm; t.ball.transform.position = t.missFrom; return; }
            if (t.phaseT < RallyModel.ServeHitAt)
            {
                var toss = RallyModel.Toss(t.missFrom, hit, t.phaseT - RallyModel.ReleaseAt);
                // TECH-003: serve faults show on the toss: barely thrown up, or thrown back behind the body.
                if (server.ShownFault == FaultLook.Toss || server.ShownFault == FaultLook.HiddenBall || server.HighToss)
                {
                    var line = Vector3.Lerp(t.missFrom, hit, Mathf.Clamp01((t.phaseT - RallyModel.ReleaseAt) / (RallyModel.ServeHitAt - RallyModel.ReleaseAt)));
                    float arc = Mathf.Sin(Mathf.PI * Mathf.Clamp01((t.phaseT - RallyModel.ReleaseAt) / (RallyModel.ServeHitAt - RallyModel.ReleaseAt)));
                    if (server.HighToss) toss = line + (toss - line) * 2.2f; // TECH-004: the high-toss serve (same release and contact times)
                    if (server.ShownFault == FaultLook.Toss) toss = line + (toss - line) * (1f - 0.7f * server.ShownStrength);
                    else if (server.ShownFault == FaultLook.HiddenBall) toss -= server.transform.forward * (0.25f * server.ShownStrength * arc);
                }
                t.ball.transform.position = toss;
                return;
            }
            server.BeginStrokes(true); // after the serve's follow-through
            t.phase = RallyPhase.Rally; t.serve = true;
            t.rallyT = 0f; t.hitFrom = hit; t.newFlight = true;
            t.ball.transform.position = hit;
            if (IsHeard(t.itemId)) ClubAudio.Play(Sfx.BallBat, hit);
            if (t == _mpTable) { MpServeHit(t); return; } // PLAY-001
            if (t == _arenaSlot) { ArenaServed(t); return; } // MATCH-006
            if (t.planner != null && t.plannedFor == t.pair && t.shot.outcome != ShotOutcome.In) StartError(t, t.shot, hit); // TECH-002
        }

        /// <summary>Height up to which a court separator stops a ball (they are about 0.7 m tall).</summary>
        const float SeparatorTop = 0.75f;

        /// <summary>
        /// KI-117: a missed ball low enough to hit a separator stops where it would cross one (separators and walls cut
        /// the NavMesh, so a NavMesh ray along the floor finds them). <paramref name="before"/> ≤ 0 starts a new ball.
        /// </summary>
        Vector3 KeepInCourt(TableSlot t, Vector3 pos, float before)
        {
            if (before <= 0f) { t.courtStopped = false; t.courtLastValid = false; }
            if (t.courtStopped) return t.courtStop;
            float floor = t.centre.y;
            if (pos.y > floor + SeparatorTop) return pos;
            var flat = new Vector3(pos.x, floor, pos.z);
            if (t.courtLastValid && NavMesh.Raycast(t.courtLast, flat, out var hit, NavMesh.AllAreas))
            {
                var back = t.courtLast - hit.position; back.y = 0f;
                var stop = hit.position + (back.sqrMagnitude > 1e-4f ? back.normalized * 0.06f : Vector3.zero);
                stop.y = floor + 0.035f; // ball radius: lying on the floor at the separator
                t.courtStop = stop; t.courtStopped = true;
                return stop;
            }
            // Remember only points well inside the walking map: a ray that starts on an edge (round the table) counts as a hit.
            if (NavMesh.SamplePosition(flat, out var on, 0.12f, NavMesh.AllAreas)
                && NavMesh.FindClosestEdge(on.position, out var edge, NavMesh.AllAreas) && edge.distance > 0.08f)
            { t.courtLast = on.position; t.courtLastValid = true; }
            return pos;
        }

        void AnimateMiss(TableSlot t)
        {
            float before = t.phaseT;
            t.phaseT += Time.deltaTime;
            var way = t == _mpTable ? MpWay(t) : t == _arenaSlot ? t.lineTo - t.land : t.towardsB ? t.spotB - t.spotA : t.spotA - t.spotB;
            var pos = RallyModel.Missed(t.missFrom, way, t.centre.y, t.phaseT, t == _mpTable ? _mpPassSpeed : t == _arenaSlot ? 4f : 1.6f);
            pos = KeepInCourt(t, pos, before);
            t.ball.transform.position = pos;
            if (before < 0.45f && t.phaseT >= 0.45f)
            {
                if (IsHeard(t.itemId)) ClubAudio.Play(Sfx.BallFloor, pos);
                t.pair.a.BeginReady(); t.pair.b.BeginReady();
                if (t == _matchSlot) OnMatchPoint(); // MATCH-001: the crowd claps
                if (t == _arenaSlot) ArenaPointOver(t);
            }
            if (t.phaseT < RallyModel.MissSeconds) return;
            if (t == _arenaSlot) { ArenaRest(t); return; }
            LeaveBall(t); // LIFE-002
            NextServe(t); // TECH-012
            if (t.pair.a.OutOfPlace || t.pair.b.OutOfPlace) t.phase = RallyPhase.None; // serve once they are back
            else StartServe(t, t.aServed);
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

        // ---------------------------------------------------------------- Personal moods (HAP-005)

        public Sprite SpriteFor(Mood mood) => _moodSprites != null ? _moodSprites[(int)mood] : null;

        /// <summary>Each person re-evaluates their own reason on a slow staggered tick; bubbles respect a cap, red first.</summary>
        void UpdateMoods(FacilityState f)
        {
            float now = Time.time;
            if (now >= _nextBreakdown)
            {
                _breakdown = f.EvaluateHappiness();
                var problem = f.DiagnoseMembers();
                _quitAdvice = problem.cause == HappinessCause.None ? null : QuitText(problem.cause);
                _nextBreakdown = now + 1f;
            }
            int visible = 0;
            foreach (var p in _pool) if (p.Current != Person.State.Pooled && p.BubbleVisible) visible++;

            foreach (var pair in _pairs)
            {
                Tick(pair.a, pair, null, f, now, ref visible);
                Tick(pair.b, pair, null, f, now, ref visible);
                if (pair.coach != null) Tick(pair.coach, pair, null, f, now, ref visible);
            }
            foreach (var w in _walkers) Tick(w.p, null, w, f, now, ref visible);
        }

        void Tick(Person p, Pair pair, CoachWalker walker, FacilityState f, float now, ref int visible)
        {
            if (p == null || p.Current == Person.State.Pooled || p.Owner != ((object)pair ?? walker)) return;
            if (now >= p.NextReasonTime)
            {
                var before = p.Reason.mood;
                bool hadReason = p.Reason.text != null;
                p.Reason = Evaluate(p, pair, walker, f);
                p.NextReasonTime = now + moods.tick * Random.Range(0.8f, 1.2f); // staggered
                if (hadReason && p.Reason.mood == Mood.Unhappy && before != Mood.Unhappy) p.NextBubbleTime = now; // just got worse: say so
            }
            if (p.Reason.silent || now < p.NextBubbleTime) return;
            if (!ClubLifeModel.MayShowBubble(p.Reason.mood, visible, moods.maxBubbles)) return;
            p.ShowMood(_moodSprites[(int)p.Reason.mood], p.Reason.mood == Mood.Unhappy ? 3f : 2.2f); // red stays a little longer
            visible++;
            var range = ClubLifeModel.BubbleInterval(p.Reason.mood, moods);
            p.NextBubbleTime = now + Random.Range(range.x, range.y);
        }

        /// <summary>Current reason for one person (also used by the card when it opens).</summary>
        public MoodReason ReasonFor(Person p)
        {
            if (p.Owner is Pair pair) return Evaluate(p, pair, null, _hall.State);
            if (p.Owner is CoachWalker w) return Evaluate(p, null, w, _hall.State);
            return p.Reason;
        }

        MoodReason Evaluate(Person p, Pair pair, CoachWalker walker, FacilityState f)
        {
            var club = _sim.Club;
            var c = new MoodContext
            {
                role = p.Role,
                condition = 100f, coverage = 1f, tableQuality = 1f, tier = SpaceTier.None,
                hallHasComfort = _breakdown.comfort > (f.Definition.happiness?.comfortBase ?? 40f) + 0.01f,
                memberPriceRatio = _breakdown.fairMemberFee > 0 ? f.MemberFee / (float)_breakdown.fairMemberFee : 1f,
                visitPriceRatio = _breakdown.fairVisitPrice > 0 ? f.VisitPrice / (float)_breakdown.fairVisitPrice : 1f,
                overflowShare = _breakdown.overflowShare,
                brokenTables = _breakdown.brokenTables, brokenItems = _breakdown.brokenItems,
                quitting = p.Quitting, joining = p.Joining, quitAdvice = _quitAdvice,
                renewInDays = -1,
            };
            if (p.Role == MoodRole.Member && p.HasMembership) // SYS-001: the member's own type and its wish
            {
                c.membership = (int)p.Membership;
                c.wish = Membership.Wish(_breakdown, p.Membership, f.Definition.happiness ?? new HappinessSettings());
            }

            // Where are they?
            if (walker != null)
                c.spot = walker.leaving ? MoodSpot.Leaving : p.Current == Person.State.Playing ? MoodSpot.Beside : MoodSpot.Walking;
            else if (pair == null || pair.turnedAway) c.spot = pair != null && pair.turnedAway && p.Current != Person.State.Leaving ? MoodSpot.TurnedAway : MoodSpot.Leaving;
            else if (pair.leaving) c.spot = MoodSpot.Leaving;
            else if (p == pair.coach) c.spot = p.Current == Person.State.Playing ? MoodSpot.Beside : MoodSpot.Walking;
            else if (pair.table != null) c.spot = (p == pair.a ? pair.arrivedA : pair.arrivedB) ? MoodSpot.Table : MoodSpot.Walking;
            else if (pair.standing.Count > 0) c.spot = MoodSpot.Standing;
            else if (pair.seats.Count > 0) c.spot = p.Current == Person.State.Sitting ? MoodSpot.Bench : MoodSpot.Walking;
            else c.spot = MoodSpot.Walking;
            if (p.OnErrand && c.spot != MoodSpot.Leaving) // changing: on the way; queueing for it: waiting
                c.spot = p.InQueue ? (p.Current == Person.State.Sitting ? MoodSpot.Bench : MoodSpot.Standing) : MoodSpot.Walking;
            if (pair != null && pair.turnedAway) c.spot = MoodSpot.TurnedAway;
            if (pair != null && pair.waitStart >= 0f) c.waitSeconds = Time.time - pair.waitStart;

            // Their table.
            if (pair != null && pair.table != null)
            {
                var slot = pair.table;
                c.tier = slot.tier;
                c.coverage = slot.coverage;
                var item = slot.item;
                if (item != null) { c.condition = item.Condition; c.tableQuality = item.Definition.quality; }
                c.coachAtTable = !pair.squad && slot.coachAt != null;
                c.interrupted = Time.time - pair.interruptedAt < interruptedMoodSeconds;
            }

            // Squad / staff.
            if (p.Player != null)
            {
                var pl = p.Player;
                var coach = pl.CoachId != 0 ? club.FindCoach(pl.CoachId) : null;
                c.coached = coach != null;
                c.coachName = coach?.Name;
                c.gainPerDay = club.DailyGain(pl, f.TrainingQuality);
                c.atPotential = pl.Skill >= pl.Potential - 0.01f;
                c.renewInDays = pl.ContractEndDay - _sim.Day;
                c.wage = pl.Wage; c.marketWage = club.MarketWage(pl);
            }
            else if (p.Trainee?.Player != null) // MATCH-009: no contract, no wage
            {
                var t = p.Trainee;
                var coach = club.TeamCoach(t.Club.HallId, t.Club.Players.IndexOf(t.Player));
                c.coached = coach != null;
                c.coachName = coach?.Name;
                c.gainPerDay = _sim.League.TeamDailyGain(t.Club, t.Player);
                c.atPotential = t.Skill >= t.Potential - 0.01f;
            }
            else if (p.Coach != null)
            {
                c.renewInDays = p.Coach.ContractEndDay - _sim.Day;
                c.wage = p.Coach.Wage; c.marketWage = club.MarketWage(p.Coach);
            }
            if (p.Role == MoodRole.ClubCoach)
            {
                int coaches = 0;
                foreach (var k in club.Coaches) if (k.Role == CoachRole.Club) coaches++;
                c.members = f.Members;
                c.coachCapacity = coaches * club.Settings.clubCoach.capacity;
            }
            return PersonMoodModel.Evaluate(c, _breakdown, f.Definition.happiness ?? new HappinessSettings(), moods);
        }

        static string QuitText(HappinessCause cause)
        {
            switch (cause)
            {
                case HappinessCause.Price: return "the fee is too high";
                case HappinessCause.Space: return "the tables are too cramped";
                case HappinessCause.Separators: return "balls fly everywhere, no separators";
                case HappinessCause.Comfort: return "nowhere to sit, no ball baskets";
                case HappinessCause.Condition: return "the tables are worn out";
                case HappinessCause.Broken: return "half the equipment is broken";
                case HappinessCause.Interrupted: return "people keep walking into our games";
                case HappinessCause.CourtTime: return "I can never get a table";
                case HappinessCause.Changing: return "there's never a free locker";
                default: return null;
            }
        }

        // ---------------------------------------------------------------- Quits & sign-ups (L1, L2)

        void OnDayAdvanced(int day)
        {
            var f = _hall.State;
            _pendingQuits = Mathf.Min(3, f.LastDayLeft);
            var hs = f.Definition.happiness ?? new HappinessSettings();
            _pendingJoins = f.LastDayJoined > 0 && f.LastDayVisitors > 0 && f.VisitorHappiness >= hs.conversionHappiness ? 1 : 0;
        }

        void ApplyDayEvents()
        {
            while (_pendingQuits > 0)
            {
                var pair = FindPair(visitors: false);
                if (pair == null) { _pendingQuits = 0; break; } // nobody of them in the hall right now
                pair.a.Quitting = true;
                pair.a.NextReasonTime = pair.a.NextBubbleTime = 0f;
                SendHome(pair);
                _pendingQuits--;
            }
            if (_pendingJoins > 0)
            {
                var pair = FindPair(visitors: true);
                if (pair != null)
                {
                    pair.a.Joining = true;
                    pair.a.Membership = MembershipType.Casual; pair.a.HasMembership = true; // SYS-001: sign-ups start casual
                    pair.a.SetShirt(memberShirt);
                    pair.a.NextReasonTime = pair.a.NextBubbleTime = 0f;
                }
                _pendingJoins = 0;
            }
        }

        /// <summary>Who shows the day's quits and sign-ups; never the pair in your own game, which would end it (KI-191).</summary>
        Pair FindPair(bool visitors)
        {
            foreach (var pair in _pairs)
                if (!pair.leaving && !pair.squad && pair != _mpPair && pair.a.IsVisitor == visitors && !pair.a.Quitting && !pair.a.Joining) return pair;
            return null;
        }

        // ---------------------------------------------------------------- Tap a person

        void HandleTap()
        {
            var ptr = PointerInput.Current;
            if (!ptr.active) return;
            if (ptr.pressedThisFrame)
            {
                _pressPos = ptr.position;
                _pressValid = ptr.touchCount <= 1 && !PointerInput.IsOverUI(ptr.position) && (_build == null || !_build.IsActive)
                    && !WalkModeController.TouchWalking; // CAM-002: fingers on the phone walk and look
            }
            if (_pressValid && (ptr.touchCount > 1 || (ptr.position - _pressPos).sqrMagnitude > PointerInput.DragThreshold * PointerInput.DragThreshold))
                _pressValid = false; // a drag or pinch moves the camera instead
            if (ptr.releasedThisFrame && _pressValid)
            {
                _pressValid = false;
                var tapped = PersonAt(_pressPos);
                _focusPerson = tapped;
                _focusTable = tapped == null ? TableAt(_pressPos) : -1;
                PersonTapped?.Invoke(tapped);
            }
        }

        // ---------------------------------------------------------------- Listening focus (DR-029)

        /// <summary>The table in focus: the tapped table, or the table of the tapped person; −1 if none.</summary>
        public int FocusTable => _focusTable >= 0 ? _focusTable : TableOf(_focusPerson);

        /// <summary>The tapped person being listened to (null if none).</summary>
        public Person FocusedPerson => _focusPerson;

        /// <summary>Are <paramref name="p"/>'s sounds (steps, locker, door) heard?</summary>
        public bool IsHeard(Person p) => p != null && AudioModel.Heard(p == _focusPerson, TableOf(p), FocusTable);

        /// <summary>Is the rally at table <paramref name="tableId"/> heard?</summary>
        public bool IsHeard(int tableId) => tableId == ArenaTableId || AudioModel.Heard(false, tableId, FocusTable);

        public void ClearFocus()
        {
            _focusPerson = null;
            _focusTable = -1;
        }

        /// <summary>Table a person belongs to right now: their pair's table, or the table a club coach stands at.</summary>
        static int TableOf(Person p)
        {
            if (p == null || p.Current == Person.State.Pooled) return -1;
            if (p.Owner is Pair pair && pair.table != null) return pair.table.itemId;
            if (p.Owner is CoachWalker w && w.at != null) return w.at.itemId;
            if (p.Owner is MatchCrowd) return MatchTableId; // MATCH-001: spectators belong to the match table
            return -1;
        }

        readonly RaycastHit[] _tapHits = new RaycastHit[32];

        /// <summary>Table under the screen point (nearest hit that belongs to a table; the see-through shell is skipped).</summary>
        int TableAt(Vector2 screen)
        {
            var cam = Camera.main;
            if (cam == null) return -1;
            int count = Physics.RaycastNonAlloc(cam.ScreenPointToRay(screen), _tapHits, 500f, ~0, QueryTriggerInteraction.Ignore);
            int best = -1;
            float bestD = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                if (_tapHits[i].distance >= bestD) continue;
                var view = _tapHits[i].collider.GetComponentInParent<PlacedItemView>();
                if (view == null || !_tables.ContainsKey(view.ItemId)) continue;
                bestD = _tapHits[i].distance;
                best = view.ItemId;
            }
            return best;
        }

        /// <summary>Drops a focus that is gone (person left, table removed, build mode) and keeps the marker on the table.</summary>
        void UpdateFocus()
        {
            if (_build != null && _build.IsActive) ClearFocus();
            if (_focusPerson != null && _focusPerson.Current == Person.State.Pooled) _focusPerson = null;
            if (_focusTable >= 0 && !_tables.ContainsKey(_focusTable)) _focusTable = -1;

            int table = FocusTable;
            var item = table >= 0 && _tables.TryGetValue(table, out var focusSlot) ? focusSlot.item : null;
            if (item == null) { _focusMarker?.Hide(); return; }
            if (_focusMarker == null)
            {
                var mat = _build != null ? (_build.selectionMaterial != null ? _build.selectionMaterial : _build.ghostValid) : ballMaterial;
                _focusMarker = new FootprintMarker(mat, "ListeningMarker");
            }
            _focusMarker.Show(_hall, item.Rect);
        }

        /// <summary>Nearest visible person within the tap radius (screen space, chest height), or null.</summary>
        public Person PersonAt(Vector2 screen)
        {
            var cam = Camera.main;
            if (cam == null) return null;
            float radius = moods.tapRadiusDp * Mathf.Max(1f, Screen.dpi > 0 ? Screen.dpi / 160f : 1f);
            Person best = null;
            float bestD = radius * radius;
            foreach (var p in _pool)
            {
                if (p.Current == Person.State.Pooled) continue;
                var sp = cam.WorldToScreenPoint(p.PickPoint);
                if (sp.z <= 0f) continue;
                float d = ((Vector2)sp - screen).sqrMagnitude;
                if (d < bestD) { bestD = d; best = p; }
            }
            foreach (var p in _robots) // REGION-001
            {
                if (p.Current == Person.State.Pooled) continue;
                var sp = cam.WorldToScreenPoint(p.PickPoint);
                if (sp.z <= 0f) continue;
                float d = ((Vector2)sp - screen).sqrMagnitude;
                if (d < bestD) { bestD = d; best = p; }
            }
            foreach (var p in MatchPeople()) // MATCH-001
            {
                var sp = cam.WorldToScreenPoint(p.PickPoint);
                if (sp.z <= 0f) continue;
                float d = ((Vector2)sp - screen).sqrMagnitude;
                if (d < bestD) { bestD = d; best = p; }
            }
            return best;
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
