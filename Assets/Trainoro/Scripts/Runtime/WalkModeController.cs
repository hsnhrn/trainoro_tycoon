using System;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace Trainoro
{
    /// <summary>
    /// CAM-002 (DR-051): walk round the club as the manager, seen from behind (third person). Sits on the main camera
    /// beside <see cref="OrbitCameraController"/>, which is switched off while walking.
    /// PC: WASD / arrows walk (camera-relative) · Shift runs · hold the right (or middle) mouse button and move to look ·
    /// scroll moves the camera nearer / further · V switches between the views.
    /// Touch: a stick appears where the left thumb lands · a finger dragged elsewhere looks round · RUN toggles running.
    /// The manager walks on the people's NavMesh (walls, rooms and equipment stop it) and, unlike others, also across the
    /// play area round a table (CAM-005). Opening the shop, EDIT HALL,
    /// ROOMS or another hall goes back to the tycoon camera. Nothing here is saved.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WalkModeController : MonoBehaviour
    {
        [Header("Walking (m/s; the walk clip fits up to about 2.6 m/s without sliding)")]
        public float walkSpeed = 1.4f;
        public float runSpeed = 2.6f;

        [Header("Follow camera")]
        public float distance = 3.2f;
        public float minDistance = 1.5f, maxDistance = 6f;
        public float pivotHeight = 1.55f;
        [Tooltip("Sideways offset of the look-at point (over the right shoulder).")]
        public float shoulder = 0.35f;
        public float startPitch = 8f;
        public float minPitch = -15f, maxPitch = 55f;
        [Tooltip("Degrees per pixel of mouse movement while looking.")]
        public float mouseLookSpeed = 0.2f;
        [Tooltip("Degrees for a finger dragged across the whole screen width.")]
        public float touchLookDegrees = 200f;
        public float zoomSpeed = 0.004f;
        [Tooltip("How quickly the camera catches up with the manager.")]
        public float followSharpness = 14f;
        [Tooltip("Radius of the camera's own collision sphere (keeps it off walls).")]
        public float cameraRadius = 0.2f;

        [Header("Camera while you play (PLAY-001): still, behind and above your end of the table)")]
        public float playPitch = 36f;
        public float playDistance = 3.6f, playPivotHeight = 1.3f;
        [Tooltip("The view turns round a point this far (m) in front of you, over the table.")]
        public float playAhead = 0.9f;

        [Header("Touch stick")]
        [Tooltip("Share of the screen width (from the left) where a thumb starts the stick.")]
        public float stickArea = 0.45f;
        [Tooltip("Stick radius in reference pixels (1080 p high).")]
        public float stickRadius = 110f;

        [Header("Talking (CAM-003)")]
        [Tooltip("How near (metres) a person must be, in front of the manager, to talk to them.")]
        public float talkRange = 2.2f;
        public float talkSeconds = 2.5f;

        public static WalkModeController Instance { get; private set; }
        /// <summary>CAM-003: the person a TALK would go to (null: nobody near enough in front).</summary>
        public Person TalkTarget { get; private set; }
        /// <summary>CAM-003 / CAM-004: something happened (a chat, a repair, coaching); the message to show.</summary>
        public event Action<string> Message;

        [Header("Repair and coach (CAM-004)")]
        [Tooltip("How near (metres from its edge) worn equipment must be to repair it.")]
        public float fixRange = 1.2f;
        [Tooltip("How near (metres from the table's centre) the manager must stand to coach a game.")]
        public float coachRange = 3.2f;

        /// <summary>CAM-004: worn equipment within reach (null: none).</summary>
        public Simulation.PlacedItem FixTarget { get; private set; }
        /// <summary>MAINT-009: worn equipment within reach to replace with a new one (null: none).</summary>
        public Simulation.PlacedItem ReplaceTarget { get; private set; }
        /// <summary>MAINT-009: CALL STAFF would ask for a new one (worn out, or already called to repair it).</summary>
        public bool CallReplaces { get; private set; }
        /// <summary>MAINT-009: the manager's repair points for today are used up.</summary>
        public bool FixSpent { get; private set; }
        /// <summary>MAINT-001: worn equipment within reach the maintenance staff can be called to (null: none or no staff).</summary>
        public Simulation.PlacedItem CallTarget { get; private set; }
        /// <summary>CAM-004: a table with a game on within reach (−1: none).</summary>
        public int CoachTable { get; private set; } = -1;
        [Header("Using the club (CAM-006)")]
        [Tooltip("How near (metres) a free seat, machine or shower must be.")]
        public float useRange = 1.3f;
        /// <summary>CAM-006: a free place in reach that you can use (service None: nothing).</summary>
        public ClubLifeDirector.ServicePlace UseTarget { get; private set; }
        /// <summary>CAM-006: what you are using now, and whether it has done you good already.</summary>
        public Simulation.ClubService Using { get; private set; }
        public bool UseDone { get; private set; }
        /// <summary>HR-001: a computer in reach that you can work at.</summary>
        public ClubLifeDirector.ComputerPlace WorkTarget { get; private set; }

        /// <summary>TECH-005: a player near the manager showing a fault ("!"): CHECK (X) asks what is wrong.</summary>
        public Person CheckTarget { get; private set; }
        /// <summary>TECH-006: a game near enough to join with PLAY (P).</summary>
        public bool CanPlay { get; private set; }
        /// <summary>TECH-006: the manager is playing at a table (walking and the other actions wait).</summary>
        /// <summary>A question (TECH-005) or the wardrobe (CHAR-009) is open: the manager stands still.</summary>
        static bool UiOpen => CoachingUI.IsOpen || WardrobeUI.IsOpen || ComputerUI.IsOpen;

        public bool Playing => Active && ClubLifeDirector.Instance != null && ClubLifeDirector.Instance.ManagerPlaying;
        public enum Job { None, Fixing, Coaching, Replacing, Using, Working }
        /// <summary>CAM-004: what the manager is busy with (walking off stops it).</summary>
        public Job Busy { get; private set; }
        /// <summary>CAM-004: how far the current job is (0–1).</summary>
        public float JobProgress => Busy == Job.None || _jobSeconds <= 0f ? 0f : Mathf.Clamp01((Time.unscaledTime - _jobStart) / _jobSeconds);
        public bool Active { get; private set; }
        /// <summary>Walk mode switched on (true) or off (false).</summary>
        public event Action<bool> Changed;
        /// <summary>UI-015: the manager talked to someone.</summary>
        public event Action Talked;
        /// <summary>Touch walking is on: one-finger taps on the world belong to the stick / look, not to picking.</summary>
        public static bool TouchWalking => Instance != null && Instance.Active && PointerInput.TouchMode;

        /// <summary>RUN button (touch). Shift runs on PC.</summary>
        public bool RunToggle { get; set; }
        public bool StickHeld => _stickId >= 0;
        public Vector2 StickCentre { get; private set; }
        public Vector2 StickThumb { get; private set; }
        public float StickRadiusPixels => stickRadius * Screen.height / 1080f;
        public Person Manager => _manager;
        /// <summary>For script checks: walk input (x right, y forward) used instead of keys / stick while set.</summary>
        public Vector2? ScriptedInput { get; set; }
        public float Yaw => _yaw;

        OrbitCameraController _orbit;
        Person _manager;
        string _managerBody; // CHAR-009: the look body the figure was built with
        float _yaw, _pitch, _distance;
        Vector3 _pivot;
        bool _looking;
        float _nextTalkScan;
        float _jobStart, _jobSeconds;
        Simulation.PlacedItem _jobItem;
        int _jobTable = -1;
        Vector3 _jobAt;
        int _stickId = -1, _lookId = -1;
        BuildModeController _build;
        BuildUI _buildUi;
        HallStage _stage;
        static readonly RaycastHit[] Hits = new RaycastHit[8];

        void Awake()
        {
            Instance = this;
            _orbit = GetComponent<OrbitCameraController>();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ---------------------------------------------------------------- Switching

        /// <summary>Switches walk mode on or off; returns a reason when it can't start (null = done).</summary>
        /// <summary>Leaving walk mode waits until you STOP your game (it used to call the match off).</summary>
        public string Toggle() => Active ? (Playing ? "You're playing: press STOP to leave the game first." : Exit()) : Enter();

        public string Enter()
        {
            if (Active) return null;
            if (Blocked()) return "Finish building first";
            var director = ClubLifeDirector.Instance;
            if (director == null) return "Nobody can walk here yet";
            var from = _orbit != null ? _orbit.focusPoint : transform.position + transform.forward * 10f;
            if (!NavMesh.SamplePosition(from, out var hit, 10f, NavMesh.AllAreas)
                && !NavMesh.SamplePosition(director.transform.position, out hit, 30f, NavMesh.AllAreas))
                return "There's no floor to walk on here";
            // KI-096: never start on a patch cut off from the hall (it put the manager on a table top): the reachable
            // point nearest to it instead.
            var path = new NavMeshPath();
            if (NavMesh.CalculatePath(director.HallDoorPoint, hit.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathPartial && path.corners.Length > 0)
                hit.position = path.corners[path.corners.Length - 1];
            else if (path.status == NavMeshPathStatus.PathInvalid && NavMesh.SamplePosition(director.HallDoorPoint, out var door, 2f, NavMesh.AllAreas))
                hit = door;
            // CHAR-009: a figure built for another look (a different save was loaded) is made again.
            if (_manager != null && _managerBody != director.CurrentLook.Body) { Destroy(_manager.gameObject); _manager = null; }
            if (_manager == null) { _manager = director.CreateManager(director.transform); _managerBody = director.CurrentLook.Body; }
            if (_manager == null) return "Nobody can walk here yet";
            _yaw = _orbit != null ? _orbit.yaw : transform.eulerAngles.y;
            _pitch = startPitch;
            _distance = distance;
            _manager.BeginDriven(hit.position, _yaw);
            director.DressManager(_manager); // CHAR-009: the clothes you chose
            _pivot = ThirdPersonMath.Pivot(hit.position, _yaw, pivotHeight, shoulder);
            if (_orbit != null) _orbit.enabled = false;
            Active = true;
            _stickId = _lookId = -1;
            _looking = false;
            RunToggle = false;
            Place(1f);
            Changed?.Invoke(true);
            return null;
        }

        public string Exit()
        {
            if (!Active) return null;
            if (Playing) ClubLifeDirector.Instance.StopManagerPlay(); // TECH-006
            Active = false;
            TalkTarget = null;
            FixTarget = ReplaceTarget = CallTarget = null;
            CoachTable = -1;
            CheckTarget = null;
            UseTarget = default;
            WorkTarget = default;
            if (Busy == Job.Using || Busy == Job.Working) StopJob(null);
            Busy = Job.None;
            Vector3 at = _manager != null ? _manager.transform.position : _pivot;
            if (_manager != null) _manager.EndDriven();
            _stickId = _lookId = -1;
            if (_orbit != null)
            {
                _orbit.ResumeFrom(at + Vector3.up * 0.8f, _yaw); // glides out from where the camera is now
                _orbit.enabled = true;
            }
            Changed?.Invoke(false);
            return null;
        }

        // ---------------------------------------------------------------- CHAR-009: your own look

        /// <summary>The wardrobe can open: walking, not at a table, no job running.</summary>
        public bool CanChangeLook => Active && !Playing && Busy == Job.None;

        /// <summary>
        /// Saves <paramref name="look"/> and shows it on the manager: new clothes in place, a new body rebuilds the
        /// figure where it stands (bodies have different skeletons).
        /// </summary>
        public void ApplyLook(Simulation.ManagerLook look)
        {
            var d = ClubLifeDirector.Instance;
            if (d == null || look == null) return;
            bool rebuild = d.SetManagerLook(look);
            if (_manager == null) return;
            if (rebuild)
            {
                var at = _manager.transform.position;
                float heading = _manager.transform.eulerAngles.y;
                bool driven = Active && _manager.PlayerDriven;
                Destroy(_manager.gameObject);
                _manager = null;
                if (!driven) return; // made again on the next walk
                _manager = d.CreateManager(d.transform);
                _managerBody = d.CurrentLook.Body;
                if (_manager == null) { Exit(); return; }
                // CAM-005: beside a table is off the walkable floor; a new figure has to start on it.
                if (NavMesh.SamplePosition(at, out var floor, 2f, NavMesh.AllAreas)) at = floor.position;
                _manager.BeginDriven(at, heading);
            }
            d.DressManager(_manager);
        }

        /// <summary>Turns the manager to face the camera (the wardrobe shows you from the front).</summary>
        public void FaceCamera()
        {
            if (_manager == null || Camera.main == null) return;
            var to = Camera.main.transform.position - _manager.transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 1e-4f) _manager.transform.rotation = Quaternion.LookRotation(to);
        }

        /// <summary>Building, rooms, the shop or a hall change own the screen: no walking then.</summary>
        bool Blocked()
        {
            if (_build == null) _build = FindFirstObjectByType<BuildModeController>();
            if (_buildUi == null) _buildUi = FindFirstObjectByType<BuildUI>();
            if (_stage == null) _stage = FindFirstObjectByType<HallStage>();
            return RoomsUI.AnyOpen || (_build != null && _build.IsActive) || (_buildUi != null && (_buildUi.ShopOpen || _buildUi.Editing))
                || (_stage != null && _stage.Busy);
        }

        // ---------------------------------------------------------------- MATCH-006: coaching at the barrier

        [Header("Coaching in the arena (MATCH-006)")]
        public float coachPitch = 14f;
        public float coachDistance = 3.2f, coachShoulder = 1.1f;

        Person _coach;
        /// <summary>You stand at the barrier of an arena: the stick walks you along it, a drag looks round.</summary>
        public bool Coaching => _coach != null;
        /// <summary>MATCH-007: you sit in an arena and watch: no stick, a drag looks round.</summary>
        public bool Watching { get; private set; }
        /// <summary>While false the camera is somebody else's (the opening shot).</summary>
        public bool CoachCamera { get; set; }

        Vector3 _coachWatch;
        float _coachLooked = -10f;
        /// <summary>After a look round the camera turns back to the table this long (s) after the finger has gone.</summary>
        const float CoachLookBack = 2.5f;

        float CoachYaw()
        {
            // The table stands beside your figure, not behind it: the camera's line passes the shoulder.
            var to = _coachWatch - _coach.transform.position;
            float dist = Mathf.Max(1f, new Vector2(to.x, to.z).magnitude);
            return Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg - Mathf.Asin(Mathf.Clamp(coachShoulder / dist, -0.6f, 0.6f)) * Mathf.Rad2Deg;
        }

        /// <summary><paramref name="watch"/>: the middle of the table; the camera keeps it in view.</summary>
        public void BeginCoaching(Person coach, Vector3 watch)
        {
            Exit();
            _coach = coach;
            _coachWatch = watch;
            _coachLooked = -10f;
            _yaw = CoachYaw();
            _pitch = coachPitch; _distance = coachDistance;
            _stickId = _lookId = -1; _looking = false; _coachPlaced = false;
            if (_orbit != null) _orbit.enabled = false;
        }

        /// <summary>MATCH-007: the camera stands at <paramref name="from"/> and looks at <paramref name="at"/>; called again for another view.</summary>
        public void BeginWatching(Vector3 from, Vector3 at)
        {
            if (!Watching) Exit();
            Watching = true;
            _watchFrom = from;
            var e = Quaternion.LookRotation(at - from).eulerAngles;
            _yaw = _watchYaw = e.y;
            _pitch = _watchPitch = Mathf.DeltaAngle(0f, e.x);
            _coachLooked = -10f;
            _stickId = _lookId = -1; _looking = false;
            if (_orbit != null) _orbit.enabled = false;
        }
        Vector3 _watchFrom;
        float _watchYaw, _watchPitch;

        void WatchFrame()
        {
            float dt = Time.unscaledDeltaTime;
            var none = Vector2.zero;
            if (PointerInput.TouchMode) HandleTouch(ref none); else HandleMouse();
            _yaw = _watchYaw + Mathf.Clamp(Mathf.DeltaAngle(_watchYaw, _yaw), -80f, 80f); // nobody turns right round on a chair
            if (_looking || _lookId >= 0) _coachLooked = Time.unscaledTime;
            else if (Time.unscaledTime - _coachLooked > CoachLookBack)
            {
                float k = 1f - Mathf.Exp(-3f * dt);
                _yaw = Mathf.Lerp(_yaw, _watchYaw, k);
                _pitch = Mathf.Lerp(_pitch, _watchPitch, k);
            }
            if (CoachCamera) transform.SetPositionAndRotation(_watchFrom, Quaternion.Euler(_pitch, _yaw, 0f));
        }

        public void EndCoaching()
        {
            if (Watching)
            {
                Watching = false;
                _stickId = _lookId = -1;
                if (_orbit != null) _orbit.enabled = true;
            }
            if (_coach == null) return;
            _coach = null;
            _stickId = _lookId = -1;
            if (_orbit != null) _orbit.enabled = true;
        }

        void CoachFrame()
        {
            float dt = Time.unscaledDeltaTime;
            Vector2 move = Vector2.zero;
            bool run = false;
            if (PointerInput.TouchMode) HandleTouch(ref move); else HandleMouse();
            HandleKeyboard(ref move, ref run);
            if (ScriptedInput.HasValue) move = ScriptedInput.Value;
            if (_looking || _lookId >= 0) _coachLooked = Time.unscaledTime;
            else if (Time.unscaledTime - _coachLooked > CoachLookBack)
            {
                _yaw = Mathf.LerpAngle(_yaw, CoachYaw(), 1f - Mathf.Exp(-3f * dt));
                _pitch = Mathf.Lerp(_pitch, coachPitch, 1f - Mathf.Exp(-3f * dt));
            }
            var dir = ThirdPersonMath.MoveDirection(move, _yaw);
            float strength = Mathf.Clamp01(move.magnitude);
            if (strength > 0.2f) { _coach.Gesture(0, 0f); _coach.StopActing(); }
            float speed = ThirdPersonMath.Speed(strength, run, walkSpeed, runSpeed);
            _coach.Drive(dir.sqrMagnitude > 1e-6f ? dir.normalized * speed : Vector3.zero, dt);
            if (!CoachCamera) return;
            var want = ThirdPersonMath.Pivot(_coach.transform.position, _yaw, pivotHeight, coachShoulder);
            float t = _coachPlaced ? 1f - Mathf.Exp(-followSharpness * dt) : 1f;
            _coachPlaced = true;
            _pivot = Vector3.Lerp(_pivot, want, t);
            float dist = ThirdPersonMath.Unblocked(_distance, Blocker(_pivot, _yaw, _pitch, _distance), 0.1f, 0.5f);
            var pose = ThirdPersonMath.Follow(_pivot, _yaw, _pitch, dist);
            transform.SetPositionAndRotation(pose.position, pose.rotation);
        }
        bool _coachPlaced;

        // ---------------------------------------------------------------- Frame

        void Update()
        {
            if (Coaching || Watching) return;
            var kb = Keyboard.current;
            if (kb != null && kb.vKey.wasPressedThisFrame && !UIKit.IsTyping())
            {
                var why = Toggle();
                if (why != null) FindFirstObjectByType<TrainingHallUI>()?.Toast(why);
            }
        }

        void LateUpdate()
        {
            if (Watching) { WatchFrame(); return; }
            if (Coaching) { if (_coach.isActiveAndEnabled) CoachFrame(); return; }
            if (!Active) return;
            if (Blocked() || _manager == null || !_manager.PlayerDriven || !_manager.isActiveAndEnabled) { Exit(); return; }

            float dt = Time.unscaledDeltaTime;
            var kb = Keyboard.current;
            Vector2 move = Vector2.zero;
            bool run = RunToggle;
            if (Playing) { _stickId = _lookId = -1; _looking = false; PointerInput.ClaimWorldPointer(); } // PLAY-001: the finger swipes at the ball
            else if (PointerInput.TouchMode) HandleTouch(ref move);
            else HandleMouse();
            HandleKeyboard(ref move, ref run);
            if (ScriptedInput.HasValue) move = ScriptedInput.Value;
            if (UiOpen) { move = Vector2.zero; run = false; } // TECH-005: answering stands still
            bool playing = Playing;
            if (playing) { move = Vector2.zero; run = false; } // TECH-006: at the table

            float strength = Mathf.Clamp01(move.magnitude);
            if (strength > 0.2f) WalkingAlong = false; // PLAY-002: you take over
            if (Busy != Job.None && strength > 0.2f) StopJob(Busy == Job.Using || Busy == Job.Working ? null : "Stopped: walked away."); // CAM-004
            var dir = ThirdPersonMath.MoveDirection(move, _yaw);
            float speed = ThirdPersonMath.Speed(strength, run, walkSpeed, runSpeed);
            if (WalkingAlong && !playing && !UiOpen) { dir = AlongStep(dt); speed = Mathf.Min(RunToggle ? runSpeed : walkSpeed, _alongReach / dt); }
            else if (!playing && ClearStep(strength, out var away)) { dir = away; speed = Mathf.Min(walkSpeed, away.magnitude / dt); }
            // Real time (the manager walks even when the club is paused), at the game's frame time.
            if (!playing) _manager.Drive(dir.sqrMagnitude > 1e-6f ? dir.normalized * speed : Vector3.zero, dt, WalkingAlong && !_manager.OffPath ? null : _mayCross ??= at => ClubLifeDirector.Instance != null && ClubLifeDirector.Instance.ManagerMayCross(at));

            ScanTalkTarget();
            UpdateJob();
            if (kb != null && !UIKit.IsTyping() && kb.pKey.wasPressedThisFrame && !UiOpen) TogglePlay();
            if (kb != null && !UIKit.IsTyping() && kb.lKey.wasPressedThisFrame && !CoachingUI.IsOpen && !playing) WardrobeUI.Toggle(); // CHAR-009
            if (kb != null && !UIKit.IsTyping() && !UiOpen && !playing)
            {
                if (kb.xKey.wasPressedThisFrame) Check();
                if (kb.uKey.wasPressedThisFrame) Use(); // CAM-006
                if (kb.oKey.wasPressedThisFrame) Work(); // HR-001
                if (kb.eKey.wasPressedThisFrame) Talk();
                if (kb.tKey.wasPressedThisFrame && TrainTarget != null) Train(TrainTarget); // PLAY-002
                if (kb.fKey.wasPressedThisFrame) Fix();
                if (kb.rKey.wasPressedThisFrame) Replace(); // MAINT-009
                if (kb.cKey.wasPressedThisFrame) Coach();
                if (kb.gKey.wasPressedThisFrame) CallStaff();
                if (kb.nKey.wasPressedThisFrame) Decline(); // TECH-015
            }

            Place(1f - Mathf.Exp(-followSharpness * dt));
            // The façade cut-away and the hall's sounds follow the tycoon camera's focus: keep it on the manager.
            if (_orbit != null) _orbit.focusPoint = _manager.transform.position + Vector3.up * 0.8f;
        }

        // ---------------------------------------------------------------- Talking (CAM-003)

        void ScanTalkTarget()
        {
            if (Time.unscaledTime < _nextTalkScan) return;
            _nextTalkScan = Time.unscaledTime + 0.15f;
            var director = GameBootstrap.Visiting ? null : ClubLifeDirector.Instance; // REGION-001: visitors only look
            TalkTarget = director != null && _manager != null
                ? director.NearestTalkable(_manager.transform.position, _manager.transform.forward, talkRange) : null;
            ScanWorn(director);
            CoachTable = director != null && _manager != null ? director.NearestPlayingTable(_manager.transform.position, coachRange, out _) : -1;
            CheckTarget = director != null && _manager != null ? director.NearestFaultyPlayer(_manager.transform.position, coachRange) : null;
            CanPlay = director != null && _manager != null && director.CanPlayNear(_manager.transform.position, coachRange);
            ClubLifeDirector.ServicePlace place = default;
            if (director != null && _manager != null && Busy == Job.None && !_manager.OffPath && !director.MpInvitePending)
                director.NearestService(_manager.transform.position, _manager.transform.forward, useRange, out place);
            UseTarget = place;
            ClubLifeDirector.ComputerPlace computer = default;
            if (director != null && _manager != null && Busy == Job.None && !_manager.OffPath && !director.MpInvitePending)
                director.NearestComputer(_manager.transform.position, _manager.transform.forward, useRange, out computer);
            WorkTarget = computer;
        }

        /// <summary>TECH-006: PLAY takes the nearer player's place at the table in reach; again (or STOP) hands it back.</summary>
        public void TogglePlay()
        {
            var director = ClubLifeDirector.Instance;
            if (!Active || director == null || _manager == null || GameBootstrap.Visiting) return;
            if (director.ManagerPlaying) { director.StopManagerPlay(); Message?.Invoke("You handed the bat back."); return; }
            if (director.MpInvitePending) { bool drill = director.MpTrainingPending; director.CancelInvite(); Message?.Invoke(drill ? "You called the training off." : "You called the game off."); return; } // TECH-011b
            if (Busy != Job.None || UiOpen) return;
            var why = director.StartManagerPlay(_manager, _manager.transform.position, coachRange);
            if (why != null) { Message?.Invoke(why); return; }
            if (director.MpInvitePending) { WalkAlong(); Message?.Invoke(director.MpInviteStatus + "."); return; } // TECH-011b: not yet at a table
            FaceTable();
        }

        /// <summary>TECH-015: someone asked you for a game and waits for an answer.</summary>
        public Person Asking
        {
            get { var d = ClubLifeDirector.Instance; return !Active || Playing || d == null || d.MpInvitePending ? null : d.Challenger; }
        }

        /// <summary>UI-020: YES to the member who asked for a game, wherever they wait.</summary>
        public void Accept()
        {
            var p = Asking;
            if (p == null || _manager == null || Busy != Job.None || UiOpen) return;
            if (p == TalkTarget && !ClubLifeDirector.Instance.HasQuestion(p)) { Talk(); return; }
            var said = ClubLifeDirector.Instance.AcceptChallenge(_manager, p);
            WalkAlong();
            if (said != null) Message?.Invoke(said);
        }

        /// <summary>TECH-015: NOT NOW to the member who asked for a game.</summary>
        public void Decline()
        {
            if (Asking == null) return;
            var said = ClubLifeDirector.Instance.DeclineChallenge();
            if (said != null) Message?.Invoke(said);
        }

        // ---------------------------------------------------------------- Going to the table together (PLAY-002)

        /// <summary>The squad player in reach whom you can train with (null: nobody, or a game is agreed already).</summary>
        public Simulation.Trainee TrainTarget
        {
            get
            {
                var d = ClubLifeDirector.Instance;
                return !Active || Playing || TalkTarget == null || TalkTarget.Trainee == null || d == null || d.MpInvitePending || GameBootstrap.Visiting ? null : TalkTarget.Trainee;
            }
        }

        /// <summary>TRAIN: the player and you go to a table for a session.</summary>
        public void Train(Simulation.Trainee p, Simulation.PlayerAttribute? focus = null)
        {
            var d = ClubLifeDirector.Instance;
            if (!Active || d == null || _manager == null || p == null || Busy != Job.None || UiOpen) return;
            var why = d.StartTraining(p, _manager, focus);
            if (why != null) { ClubAudio.Ui(Sfx.UiError); Message?.Invoke(why); return; }
            WalkAlong();
            Message?.Invoke(d.MpInviteStatus + ".");
        }


        /// <summary>You said yes to a game: the manager walks to the table alone, until you move the stick.</summary>
        public bool WalkingAlong { get; private set; }
        /// <summary>The automatic walk has arrived.</summary>
        public bool AtGoal { get; private set; }
        /// <summary>A game is agreed, a table is known and you walk yourself: WALK THERE is offered.</summary>
        public bool CanWalkAlong => Active && !WalkingAlong && !Playing && ClubLifeDirector.Instance != null && ClubLifeDirector.Instance.MpWalkGoal(out _, out _);

        const float ArriveNear = 0.3f, BlockedAfter = 5f;
        /// <summary>Every corner is walked to exactly: cutting one short presses against the edge it leads round.</summary>
        const float CornerReached = 0.005f;
        NavMeshPath _alongPath;
        Vector3 _alongGoal, _alongFrom;
        float _alongNextPath, _alongMovedAt;
        float _alongReach; // how far this frame's step may go: to the corner, not past it

        public void WalkAlong()
        {
            var d = ClubLifeDirector.Instance;
            if (!Active || d == null || !d.MpInvitePending) return;
            WalkingAlong = true; AtGoal = false;
            _alongNextPath = 0f; _alongMovedAt = Time.unscaledTime;
            _alongGoal = Vector3.positiveInfinity;
        }

        Vector3 _clearTo;
        float _clearUntil;

        /// <summary>KI-194: after a game in someone's place, a few steps back for them, until there or you move.</summary>
        bool ClearStep(float stick, out Vector3 way)
        {
            way = Vector3.zero;
            if (ClubLifeDirector.Instance != null && ClubLifeDirector.Instance.TakeMpClear(out var to)) { _clearTo = to; _clearUntil = Time.unscaledTime + 3f; }
            if (Time.unscaledTime >= _clearUntil) return false;
            way = _clearTo - _manager.transform.position; way.y = 0f;
            if (stick <= 0.2f && way.sqrMagnitude > 0.01f) return true;
            var look = Quaternion.Euler(0f, _yaw, 0f); // there: back to where the camera looks, the table
            if (stick <= 0.2f && Quaternion.Angle(_manager.transform.rotation, look) > 1f)
            {
                _manager.transform.rotation = Quaternion.RotateTowards(_manager.transform.rotation, look, 360f * Time.unscaledDeltaTime);
                way = Vector3.zero;
                return true;
            }
            _clearUntil = 0f;
            return false;
        }

        /// <summary>This frame's direction on the way to the table (zero: standing).</summary>
        Vector3 AlongStep(float dt)
        {
            _alongReach = float.MaxValue;
            var d = ClubLifeDirector.Instance;
            if (d == null || !d.MpInvitePending) { WalkingAlong = AtGoal = false; return Vector3.zero; }
            float now = Time.unscaledTime;
            if (!d.MpWalkGoal(out var goal, out var look)) { AtGoal = false; _alongMovedAt = now; return Vector3.zero; } // no table yet
            var at = _manager.transform.position;
            if ((goal - _alongGoal).sqrMagnitude > 0.01f || float.IsInfinity(_alongGoal.x))
            {
                _alongGoal = goal; AtGoal = false;
                _alongNextPath = 0f; _alongMovedAt = now;
            }
            var to = goal - at; to.y = 0f;
            if (AtGoal || to.magnitude < ArriveNear)
            {
                AtGoal = true;
                var face = look - at; face.y = 0f;
                if (face.sqrMagnitude > 0.01f)
                    _manager.transform.rotation = Quaternion.RotateTowards(_manager.transform.rotation, Quaternion.LookRotation(face), 360f * dt);
                return Vector3.zero;
            }
            // Getting on? (Not "nearer": when a lane between the tables closes, the way round is longer.)
            if ((at - _alongFrom).sqrMagnitude > 0.6f * 0.6f) { _alongFrom = at; _alongMovedAt = now; }
            // Inside a table's play area (you walked in there): first out of it, to the nearest floor nothing stands in front of.
            if (_manager.OffPath)
            {
                _alongNextPath = 0f;
                if (!WayOut(at, out var exit)) return Blocked(now);
                to = exit - at; to.y = 0f;
                return now - _alongMovedAt > BlockedAfter ? Blocked(now) : to.normalized;
            }
            if (now >= _alongNextPath) // again now and then: tables' lanes open and close
            {
                _alongNextPath = now + 0.5f;
                _alongPath ??= new NavMeshPath();
                var from = NavMesh.SamplePosition(at, out var on, 2f, NavMesh.AllAreas) ? on.position : at;
                if (!NavMesh.CalculatePath(from, goal, NavMesh.AllAreas, _alongPath)) _alongPath.ClearCorners();
            }
            var corners = _alongPath.corners;
            var next = goal;
            bool found = false;
            for (int i = 1; i < corners.Length; i++)
            {
                var c = corners[i] - at; c.y = 0f;
                if (!found && c.sqrMagnitude > CornerReached * CornerReached && !Passed(corners[i - 1], corners[i], at)) { next = corners[i]; found = true; }
            }
            if (now - _alongMovedAt > BlockedAfter) return Blocked(now);
            var dir = next - at; dir.y = 0f;
            if (dir.sqrMagnitude < 1e-6f) return Vector3.zero;
            _alongReach = dir.magnitude;
            if (!_looking && _lookId < 0 && _alongReach > 0.2f) _yaw = Mathf.MoveTowardsAngle(_yaw, Quaternion.LookRotation(dir).eulerAngles.y, 70f * dt);
            return dir.normalized;
        }

        /// <summary>No way on: after a while the automatic walk gives up.</summary>
        Vector3 Blocked(float now)
        {
            if (now - _alongMovedAt <= BlockedAfter) return Vector3.zero;
            WalkingAlong = false;
            Message?.Invoke("Something is in the way: walk to the table yourself.");
            return Vector3.zero;
        }

        static bool WayOut(Vector3 at, out Vector3 exit)
        {
            exit = at;
            for (float far = 0.4f; far <= 3f; far += 0.4f)
                for (int i = 0; i < 16; i++)
                {
                    var dir = Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward;
                    if (!NavMesh.SamplePosition(at + dir * far, out var hit, 0.15f, NavMesh.AllAreas)) continue;
                    if (Physics.CapsuleCast(at + Vector3.up * 0.35f, at + Vector3.up * 1.5f, 0.15f, dir, far, ~0, QueryTriggerInteraction.Ignore)) continue;
                    exit = hit.position;
                    return true;
                }
            return false;
        }

        /// <summary>Beyond the end of this piece of the path.</summary>
        static bool Passed(Vector3 a, Vector3 b, Vector3 p) { var d = b - a; d.y = 0f; p -= b; p.y = 0f; return Vector3.Dot(d, p) > 0f; }

        /// <summary>TECH-011b: the game with the member you invited starts (you came to their table).</summary>
        public void PlayStarted() => FaceTable();

        /// <summary>TECH-006: "show by playing": take <paramref name="p"/>'s place to show them the fix.</summary>
        public string ShowByPlaying(Person p, FaultId fault)
        {
            var director = ClubLifeDirector.Instance;
            if (!Active || director == null || _manager == null) return "Walk over to the table first.";
            var why = director.StartDemoPlay(_manager, p, fault);
            if (why == null) FaceTable();
            return why;
        }

        /// <summary>The camera goes behind the manager, looking down the table.</summary>
        void FaceTable()
        {
            ManagerPlayUI.Ensure();
            _yaw = _manager.transform.eulerAngles.y;
            Busy = Job.None;
        }

        /// <summary>TECH-005: checks <see cref="CheckTarget"/>: the game stops and you say what's wrong, then how to fix it.</summary>
        public void Check()
        {
            var director = ClubLifeDirector.Instance;
            var p = CheckTarget;
            if (!Active || director == null || p == null || _manager == null || Busy != Job.None || UiOpen) return;
            _manager.TalkTowards(p.transform.position, talkSeconds);
            director.CheckPlayer(p);
        }

        // ---------------------------------------------------------------- Repair and coach (CAM-004)

        /// <summary>MAINT-009: the nearest worn item, and what can be done with it: fix, replace, call the staff.</summary>
        void ScanWorn(ClubLifeDirector director)
        {
            var hall = director != null ? director.ShownHall : null;
            var worn = hall != null && _manager != null ? director.NearestWorn(_manager.transform.position, fixRange, out _wornAt) : null;
            ReplaceTarget = worn;
            FixTarget = worn != null && hall.CanRestore(worn) ? worn : null;
            FixSpent = hall != null && hall.ManagerRepairToday >= Upkeep(director).managerFixMaxPerDay;
            CallTarget = worn != null && hall.MaintenanceStaff > 0 && !hall.IsReplaceCalled(worn) ? worn : null;
            CallReplaces = CallTarget != null && (hall.WornOut(worn) || hall.IsCalled(worn));
            if (CallTarget != null && !CallReplaces && director.StaffRepairing(worn)) CallTarget = null; // KI-237: they are at it already
        }
        Vector3 _wornAt;
        float _nextCall;
        Func<Vector3, bool> _mayCross; // CAM-005 (kept: no garbage each frame)

        /// <summary>Starts repairing <see cref="FixTarget"/> (done after a few seconds standing there).</summary>
        public void Fix()
        {
            var director = ClubLifeDirector.Instance;
            if (!Active || director == null || _manager == null || Busy != Job.None || FixTarget == null) return;
            if (FixSpent) { Message?.Invoke("That's all the repairing you have time for today. Replace it, or call the staff."); return; }
            _jobItem = FixTarget;
            _jobAt = _wornAt;
            StartJob(Job.Fixing, Upkeep(director).managerFixSeconds, _jobAt, true, MaintenanceCrew.KneelFor(_jobItem.Definition));
        }

        /// <summary>MAINT-009: starts replacing <see cref="ReplaceTarget"/>; paid when done (walking off stops it for free).</summary>
        public void Replace()
        {
            var director = ClubLifeDirector.Instance;
            if (!Active || director == null || _manager == null || Busy != Job.None || ReplaceTarget == null) return;
            var why = director.CantReplace(ReplaceTarget);
            if (why != null) { Message?.Invoke(why); return; }
            _jobItem = ReplaceTarget;
            _jobAt = _wornAt;
            StartJob(Job.Replacing, Upkeep(director).managerFixSeconds, _jobAt, true, MaintenanceCrew.KneelFor(_jobItem.Definition));
        }

        /// <summary>MAINT-001 / MAINT-009: sends the maintenance staff to <see cref="CallTarget"/>: first to repair it; again
        /// (or when it is worn out) to put in a new one.</summary>
        public void CallStaff()
        {
            var director = ClubLifeDirector.Instance;
            var hall = director != null ? director.ShownHall : null;
            if (!Active || hall == null || _manager == null || GameBootstrap.Visiting || Time.unscaledTime < _nextCall) return;
            _nextCall = Time.unscaledTime + 0.8f; // a double tap must not turn a repair into a purchase
            if (hall.MaintenanceStaff <= 0)
            {
                Message?.Invoke("This hall has no maintenance staff: hire some in CLUB → Staff (Available staff: Maintenance).");
                return;
            }
            var item = CallTarget;
            if (item == null)
            {
                Message?.Invoke(ReplaceTarget != null ? "The staff are already on their way to replace this." : "Nothing worn here to call the staff to.");
                return;
            }
            string name = item.Definition.displayName;
            if (CallReplaces)
            {
                var why = director.CantReplace(item);
                if (why != null) Message?.Invoke(why);
                else if (hall.CallStaffToReplace(item)) Message?.Invoke(CallReplaceMessage(name, hall.ReplaceCost(item)));
            }
            else if (hall.CallStaff(item)) Message?.Invoke(CallMessage(name));
            _nextTalkScan = 0f;
        }

        /// <summary>MAINT-009: what the toast says after asking the staff for a new one (public for tests).</summary>
        public static string CallReplaceMessage(string item, int cost) => $"Maintenance staff are on their way to replace the {item} (${cost:N0}).";

        /// <summary>MAINT-002: shows a message in the walk-mode toast (a worker finished a job the manager asked for).</summary>
        public void Say(string message) { if (Active && message != null) Message?.Invoke(message); }

        /// <summary>What the toast says after calling the staff (public for tests).</summary>
        public static string CallMessage(string item) => $"Maintenance staff are on their way to repair the {item}.";

        /// <summary>Starts coaching the game at <see cref="CoachTable"/> (counts once the manager stayed long enough).</summary>
        public void Coach()
        {
            var director = ClubLifeDirector.Instance;
            if (!Active || director == null || _manager == null || Busy != Job.None) return;
            int table = director.NearestPlayingTable(_manager.transform.position, coachRange, out var centre);
            if (table < 0) return;
            _jobTable = table;
            _jobAt = centre;
            StartJob(Job.Coaching, Rules(director).managerCoachSeconds, centre, false);
        }

        /// <summary>CAM-006: USE sits down, gets on the machine, takes the shower…; again: STOP.</summary>
        public void Use()
        {
            var director = ClubLifeDirector.Instance;
            if (!Active || director == null || _manager == null || GameBootstrap.Visiting) return;
            if (Busy == Job.Using) { StopJob(null); return; }
            var place = UseTarget;
            if (Busy != Job.None || Playing || UiOpen || place.service == Simulation.ClubService.None) return;
            UseTarget = default;
            if (!director.BeginService(_manager, place)) { Message?.Invoke("Somebody was quicker."); return; }
            Busy = Job.Using;
            Using = place.service;
            UseDone = false;
            _jobStart = Time.unscaledTime;
            _jobSeconds = Simulation.ClubServices.Seconds(Using);
        }

        void UpdateUse(ClubLifeDirector director)
        {
            if (director == null || !_manager.OnErrand) { StopJob(null); return; } // the rooms were built anew
            if (UseDone || JobProgress < 1f) return;
            UseDone = true;
            var said = director.ServiceDone(Using);
            if (!Simulation.ClubServices.Stays(Using)) StopJob(said);
            else if (said != null) Message?.Invoke(said);
        }

        // ---------------------------------------------------------------- Work at the computer (HR-001)

        enum WorkStep { Waiting, SittingDown, List }
        WorkStep _workStep;
        /// <summary>Real seconds between sitting down and the list on the screen.</summary>
        const float SitDownSeconds = 1.1f;

        /// <summary>WORK: to the computer in reach (whoever is there makes room), then its list; again: STOP.</summary>
        public void Work()
        {
            var director = ClubLifeDirector.Instance;
            if (!Active || director == null || _manager == null || GameBootstrap.Visiting) return;
            if (Busy == Job.Working) { StopJob(null); return; }
            var place = WorkTarget;
            if (Busy != Job.None || Playing || UiOpen || !place.found) return;
            WorkTarget = default;
            UseTarget = default;
            director.AskForComputer(_manager, place);
            Busy = Job.Working;
            _workStep = WorkStep.Waiting;
        }

        void UpdateWork(ClubLifeDirector director)
        {
            if (!director.AtComputer) { StopJob(null); return; } // the rooms were built anew
            switch (_workStep)
            {
                case WorkStep.Waiting:
                    if (!director.ComputerFree) return;
                    if (!director.SitAtComputer()) { StopJob(null); return; }
                    _jobStart = Time.unscaledTime;
                    _workStep = WorkStep.SittingDown;
                    return;
                case WorkStep.SittingDown:
                    if (Time.unscaledTime < _jobStart + SitDownSeconds) return;
                    _workStep = WorkStep.List;
                    ComputerUI.Show(FindFirstObjectByType<GameBootstrap>());
                    return;
                default:
                    if (!ComputerUI.IsOpen) StopJob(null);
                    return;
            }
        }

        void StartJob(Job job, float seconds, Vector3 at, bool work, bool kneel = false)
        {
            Busy = job;
            _jobStart = Time.unscaledTime;
            _jobSeconds = Mathf.Max(0.1f, seconds);
            _manager.TalkTowards(at, _jobSeconds + 1f, work, kneel);
        }

        /// <summary>MAINT-004: the item the manager is repairing right now (null: none); a table is out of play meanwhile.</summary>
        public Simulation.PlacedItem FixingItem => Busy == Job.Fixing || Busy == Job.Replacing ? _jobItem : null;

        void StopJob(string message)
        {
            if (Busy == Job.Using)
            {
                Using = Simulation.ClubService.None;
                _nextTalkScan = Time.unscaledTime + 0.4f;
                if (ClubLifeDirector.Instance != null) ClubLifeDirector.Instance.EndService();
            }
            else if (Busy == Job.Working)
            {
                _nextTalkScan = Time.unscaledTime + 0.4f;
                ComputerUI.Hide();
                if (ClubLifeDirector.Instance != null) ClubLifeDirector.Instance.LeaveComputer();
            }
            Busy = Job.None;
            _jobItem = null;
            _jobTable = -1;
            if (_manager != null) _manager.StopActing();
            if (message != null) Message?.Invoke(message);
        }

        void UpdateJob()
        {
            if (Busy == Job.None) return;
            var director = ClubLifeDirector.Instance;
            var hall = director != null ? director.ShownHall : null;
            if (hall == null) { StopJob(null); return; }
            if (Busy == Job.Using) { UpdateUse(director); return; }
            if (Busy == Job.Working) { UpdateWork(director); return; }
            if (Busy == Job.Coaching && !director.TableIsPlaying(_jobTable)) { StopJob("The game ended before the coaching was done."); return; }
            if (JobProgress < 1f) return;

            if (Busy == Job.Fixing)
            {
                var item = _jobItem;
                float before = item != null ? item.Condition : 0f;
                float points = hall.ManagerRepair(item);
                StopJob(points > 0f
                    ? FixMessage(item.Definition.displayName, before, item.Condition, hall.ManagerRepairToday, Upkeep(director).managerFixMaxPerDay)
                    : "Nothing left to repair here today.");
                _nextTalkScan = 0f;
            }
            else if (Busy == Job.Replacing) // MAINT-009
            {
                StopJob(director.ReplaceItem(_jobItem));
                _nextTalkScan = 0f;
            }
            else
            {
                float boost = hall.RegisterManagerCoaching();
                var r = Rules(director);
                StopJob(CoachMessage(boost, r.managerBoostMax, r.managerCoachHappiness));
            }
        }

        static Simulation.MaintenanceSettings Upkeep(ClubLifeDirector d)
        {
            var h = d.ShownHall;
            return h != null && h.Definition.maintenance != null ? h.Definition.maintenance : new Simulation.MaintenanceSettings();
        }

        static Simulation.HappinessSettings Rules(ClubLifeDirector d)
        {
            var h = d.ShownHall;
            return h != null && h.Definition.happiness != null ? h.Definition.happiness : new Simulation.HappinessSettings();
        }

        /// <summary>What the toast says after a repair (public for tests).</summary>
        public static string FixMessage(string item, float before, float after, float doneToday, float maxToday)
        {
            string left = doneToday >= maxToday ? " That's all the repairing you have time for today." : "";
            return $"You repaired the {item}: {before:0}% → {after:0}%.{left}";
        }

        /// <summary>What the toast says after coaching a game (public for tests).</summary>
        public static string CoachMessage(float boost, float max, float perSession) =>
            $"You coached a game: +{perSession:0.#} happiness. {BoostText(boost, max)}";

        /// <summary>Talks to <see cref="TalkTarget"/>: they turn to the manager, their card opens, and a chat may count.</summary>
        public string Talk()
        {
            var p = TalkTarget;
            var director = ClubLifeDirector.Instance;
            if (!Active || p == null || director == null || _manager == null || Busy != Job.None) return null;
            _manager.TalkTowards(p.transform.position, talkSeconds);
            Talked?.Invoke();
            if (director.IsStaff(p)) // MAINT-002: the maintenance staff tell you what they're doing
            {
                string said = director.TalkToStaff(p, _manager.transform.position);
                if (said != null) Message?.Invoke(said);
                return said;
            }
            p.TurnToFace(_manager.transform.position);
            if (director.HasQuestion(p)) { director.AnswerQuestion(p); return null; } // TECH-005: their question first
            if (director.HasChallenge(p)) // TECH-014: they asked you for a game: yes
            {
                string said = director.AcceptChallenge(_manager, p);
                WalkAlong();
                if (said != null) Message?.Invoke(said);
                return said;
            }
            bool before = p.Chatted;
            float boost = director.Chat(p);
            var s = Rules(director);
            string msg = ChatMessage(p.DisplayName, p.Role, before, boost, s.managerBoostMax, s.managerChatHappiness);
            if (p.Role == MoodRole.Member && p.HasMembership) msg += MemberLine(p.Membership, director.ReasonFor(p).text); // SYS-001
            Message?.Invoke(msg);
            return msg;
        }

        /// <summary>What the toast says after a chat (public for tests).</summary>
        public static string ChatMessage(string name, MoodRole role, bool talkedBefore, float boost, float max, float perChat)
        {
            string who = string.IsNullOrEmpty(name) ? "them" : name;
            if (role != MoodRole.Member && role != MoodRole.Visitor) return $"You had a word with {who}.";
            if (talkedBefore) return $"{who}: \"Good to see you again!\"";
            if (boost < 0f) return $"You chatted with {who}.";
            return $"You chatted with {who}: +{perChat:0.#} happiness. {BoostText(boost, max)}";
        }

        /// <summary>SYS-001: " Casual member: "A café would be nice after a game"" after the chat toast.</summary>
        public static string MemberLine(Trainoro.Simulation.MembershipType type, string said) =>
            string.IsNullOrEmpty(said) ? $" ({Trainoro.Simulation.Membership.Name(type)} member)"
                                       : $" {Trainoro.Simulation.Membership.Name(type)} member: \"{said}\"";

        /// <summary>"Manager boost +2.5 of 4 (fades if you stop coming round)."</summary>
        public static string BoostText(float boost, float max) =>
            boost >= max - 0.001f ? $"Manager boost at its most, +{max:0.#}." : $"Manager boost +{boost:0.#} of {max:0.#} (it fades if you stop coming round).";

        void HandleKeyboard(ref Vector2 move, ref bool run)
        {
            var kb = Keyboard.current;
            if (kb == null || UIKit.IsTyping()) return;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move.y += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move.y -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move.x += 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move.x -= 1f;
            if (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed) run = true;
        }

        void HandleMouse()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            var pos = mouse.position.ReadValue();
            if (Watching && mouse.leftButton.wasPressedThisFrame && !PointerInput.IsOverUI(pos)) _looking = true;
            bool pressed = mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame;
            if (pressed && !PointerInput.IsOverUI(pos)) _looking = true;
            if (!mouse.rightButton.isPressed && !mouse.middleButton.isPressed && !(Watching && mouse.leftButton.isPressed)) _looking = false;
            if (_looking)
            {
                var d = mouse.delta.ReadValue();
                Look(d.x * mouseLookSpeed, d.y * mouseLookSpeed);
            }
            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f && !PointerInput.IsOverUI(pos))
                _distance = Mathf.Clamp(_distance * Mathf.Clamp(1f - scroll * zoomSpeed, 0.5f, 2f), minDistance, maxDistance);
        }

        void HandleTouch(ref Vector2 move)
        {
            var ts = Touchscreen.current;
            if (ts == null) { _stickId = _lookId = -1; return; }
            bool stickSeen = false, lookSeen = false;
            foreach (var t in ts.touches)
            {
                int id = t.touchId.ReadValue();
                var pos = t.position.ReadValue();
                if (t.press.wasPressedThisFrame)
                {
                    if (PointerInput.IsOverUI(pos)) continue; // buttons keep their fingers
                    if (_stickId < 0 && !Watching && pos.x < Screen.width * stickArea)
                    {
                        _stickId = id;
                        StickCentre = StickThumb = pos;
                    }
                    else if (_lookId < 0) _lookId = id;
                }
                if (!t.isInProgress) continue;
                if (id == _stickId)
                {
                    stickSeen = true;
                    StickThumb = pos;
                    move = ThirdPersonMath.Stick(StickCentre, pos, StickRadiusPixels);
                }
                else if (id == _lookId)
                {
                    lookSeen = true;
                    var d = t.delta.ReadValue();
                    float perPixel = touchLookDegrees / Mathf.Max(1, Screen.width);
                    Look(d.x * perPixel, d.y * perPixel);
                }
            }
            if (!stickSeen) _stickId = -1;
            if (!lookSeen) _lookId = -1;
            if (_stickId >= 0 || _lookId >= 0) PointerInput.ClaimWorldPointer();
        }

        float _playView; // 0: walking, 1: playing

        void Look(float yawDegrees, float pitchDegrees)
        {
            _yaw += yawDegrees;
            _pitch = ThirdPersonMath.ClampPitch(_pitch - pitchDegrees, minPitch, maxPitch);
        }

        /// <summary>Puts the camera behind the manager (<paramref name="t"/>: how far the pivot catches up, 1 = at once).</summary>
        void Place(float t)
        {
            if (_manager == null) return;
            bool playing = Playing;
            _playView = t >= 1f ? (playing ? 1f : 0f) : Mathf.MoveTowards(_playView, playing ? 1f : 0f, 1.5f * Time.unscaledDeltaTime);
            float k = Mathf.SmoothStep(0f, 1f, _playView); // PLAY-001: glides between the walking and the playing view
            float pitch = Mathf.Lerp(_pitch, playPitch, k), far = Mathf.Lerp(_distance, playDistance, k);
            var want = ThirdPersonMath.Pivot(_manager.transform.position, _yaw, Mathf.Lerp(pivotHeight, playPivotHeight, k), Mathf.Lerp(shoulder, 0f, k))
                       + ThirdPersonMath.MoveDirection(Vector2.up, _yaw) * (playAhead * k);
            _pivot = Vector3.Lerp(_pivot, want, t);
            float dist = ThirdPersonMath.Unblocked(far, Blocker(_pivot, _yaw, pitch, far), 0.1f, 0.5f);
            var pose = ThirdPersonMath.Follow(_pivot, _yaw, pitch, dist);
            transform.SetPositionAndRotation(pose.position, pose.rotation);
        }

        /// <summary>Distance to the nearest solid thing between the pivot and the camera (null: nothing).</summary>
        float? Blocker(Vector3 pivot, float yaw, float pitch, float dist)
        {
            var back = Quaternion.Euler(pitch, yaw, 0f) * Vector3.back;
            int n = Physics.SphereCastNonAlloc(pivot, cameraRadius, back, Hits, dist, ~0, QueryTriggerInteraction.Ignore);
            float? nearest = null;
            for (int i = 0; i < n; i++)
            {
                var h = Hits[i];
                if (h.distance <= 0f) continue; // started inside it (the manager's own spot): ignore
                if (!h.collider.enabled) continue;
                if (!nearest.HasValue || h.distance < nearest.Value) nearest = h.distance;
            }
            return nearest;
        }
    }
}
