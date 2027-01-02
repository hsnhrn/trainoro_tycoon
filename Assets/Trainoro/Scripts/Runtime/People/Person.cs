using System.Collections.Generic;
using System;
using UnityEngine;
using UnityEngine.AI;

namespace Trainoro
{
    /// <summary>
    /// One placeholder person (M3b): walks with a NavMeshAgent, bobs while walking, sits on benches, faces the table
    /// and swings the bat when playing, shows a mood bubble now and then. Pure presentation — driven by
    /// <see cref="ClubLifeDirector"/>; nothing here is saved.
    /// </summary>
    public sealed class Person : MonoBehaviour
    {
        public enum State { Pooled, Walking, Waiting, Sitting, Playing, Leaving }

        public State Current { get; private set; } = State.Pooled;

        /// <summary>ANIM-004: every person in the scene (members, coaches, staff, the manager): a ball can hit any of them.</summary>
        internal static readonly List<Person> All = new List<Person>();
        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() => All.Remove(this);
        public bool IsVisitor { get; private set; }
        public Vector3 Destination { get; private set; }

        // ---- Mood (HAP-005): set by the director
        public MoodRole Role { get; set; }
        /// <summary>SYS-001: a member's type (drawn from the hall's mix when they arrive; regular otherwise).</summary>
        public Trainoro.Simulation.MembershipType Membership { get; set; } = Trainoro.Simulation.MembershipType.Regular;
        /// <summary>SYS-001: a club member with a type (not staff or match players, who also use the member role).</summary>
        public bool HasMembership { get; set; }
        public string DisplayName { get; set; }
        public MoodReason Reason { get; set; }
        public Trainoro.Simulation.ClubPlayer Player { get; set; }
        /// <summary>MATCH-009: the main squad's player or the bought team's one behind this figure, to train with (null: neither).</summary>
        public Trainoro.Simulation.Trainee Trainee { get; private set; }
        public void Be(Trainoro.Simulation.Trainee t) { Trainee = t; Player = t?.Squad; if (t != null) DisplayName = t.Name; }
        public Trainoro.Simulation.Coach Coach { get; set; }
        /// <summary>Member who really quit yesterday / visitor who signed up (L1 / L2).</summary>
        public bool Quitting { get; set; }
        /// <summary>Pair or coach walker currently using this pooled figure (cleared on Spawn); old pairs must ignore it.</summary>
        public object Owner { get; set; }
        public bool Joining { get; set; }
        internal float NextReasonTime, NextBubbleTime;
        public bool BubbleVisible => _bubble != null && _bubble.enabled;

        NavMeshAgent _agent;
        Transform _visual, _bat;
        SpriteRenderer _bubble;
        /// <summary>The mood icon's size (m) from <see cref="MoodFullAt"/> m away; closer it shrinks (KI-104).</summary>
        const float MoodSize = 0.45f, MoodFullAt = 12f;
        Action<Person> _onArrived;
        float _bubbleUntil, _swingUntil, _bobPhase, _baseSpeed = 1.3f;
        Quaternion _faceRotation;
        bool _face;

        // ---- Changing-room stop (M6 step 8): an errand done before the next walk the director asks for.
        /// <summary>A short stop on the way (changing room): sit on <see cref="spot"/> or stand there facing <see cref="facing"/>.</summary>
        public sealed class Errand
        {
            public Vector3 approach, spot, facing;
            public bool sit;
            /// <summary>Metres the seat is higher than a normal chair (~0.45 m), e.g. a bike saddle: the sitting figure is raised.</summary>
            public float lift;
            /// <summary>ROOM-007: stand on the spot itself, raised by <see cref="lift"/> (a treadmill belt), not at the walk-up point.</summary>
            public bool standOn;
            /// <summary>Changing (locker / shoes animation, bat away). False = just waiting, e.g. in the foyer queue.</summary>
            public bool changing = true;
            /// <summary>Clothes put on during the stop (halfway; at the latest when it ends). Null = no change (queue).</summary>
            public Outfit? changeTo;
            /// <summary>Real seconds at 1× speed; infinity = until <see cref="ReplaceErrand"/> (queue).</summary>
            public float seconds;
            /// <summary>Frees the spot (called once when the errand ends, is cancelled or the figure despawns).</summary>
            public Action release;
            /// <summary>ANIM-003: what is done at the spot (clip, place, machine, prop, sounds). Null = sit / stand.</summary>
            public Activity activity;
        }

        /// <summary>
        /// ANIM-003 / ART-014 / AUD-005: a room activity. With a <see cref="state"/> the person's root goes exactly to
        /// <see cref="pos"/> / <see cref="rot"/> (the clip carries the seat / bed / belt height) and plays it; without
        /// one they sit / stand as before and only the sounds apply.
        /// </summary>
        public sealed class Activity
        {
            public int state;
            public Vector3 pos;
            public Quaternion rot = Quaternion.identity;
            public RoomMachine machine;
            public HeldProp prop;
            public Sfx? loop, cycle, arrive;
            public float cycleAt;
        }

        Activity _act;
        bool _actClip, _batBeforeActivity, _actHeard;
        HandReach _reach, _reachL;
        Vector3 _cupGrip;
        float _actLastPhase = -1f;
        Transform _propR, _propL;
        AudioSource _actLoop;
        enum ErrandPhase { None, Pending, Going, Doing }
        Errand _errand;
        ErrandPhase _errandPhase;
        float _errandLeft, _errandSince, _speedFactor = 1f;
        Vector3 _nextTarget;
        Action<Person> _nextArrived;
        bool _nextLeaving, _hasNext, _batBeforeErrand;
        int _kitIndex, _design = 1;
        bool _errandDressed;
        Outfit _wearing = Outfit.Sport;
        /// <summary>CHAR-005 outfit renderers: [0] street, [1..3] sport designs. Null for bodies without outfits (coaches, capsule).</summary>
        Renderer[] _outfits;
        /// <summary>What the figure has on (bodies without outfits always count as sportswear).</summary>
        public Outfit Wearing => _wearing;
        /// <summary>Sport design 1–3 worn this visit (CHAR-005).</summary>
        public int Design => _design;
        const float ErrandGiveUpSeconds = 45f;
        float _stepAt; // AUD-001: next footstep (0 = standing)
        /// <summary>DR-029: this person's sounds play only when the player is listening to them (tapped them or their table).</summary>
        bool Heard => ClubLifeDirector.Instance != null && ClubLifeDirector.Instance.IsHeard(this);
        /// <summary>Planned, on the way to, or busy with a changing-room stop.</summary>
        public bool OnErrand => _errandPhase != ErrandPhase.None;
        /// <summary>Waiting in the foyer for a free changing spot (DR-027).</summary>
        public bool InQueue => _errand != null && !_errand.changing && float.IsPositiveInfinity(_errand.seconds); // ROOM-006: room visits are timed
        // M6 skinned character (null = capsule placeholder)
        CharacterKit _kit;
        CharacterBody _character;
        Animator _anim;
        Grip _grip;
        float _looseHand;
        Renderer _body;
        int _animState = -1; // -1 = none yet (state hashes can be negative too)
        bool IsCharacter => _anim != null;

        // ---- CAM-002: the manager in walk mode is moved by the player (NavMeshAgent.Move), not along paths.
        /// <summary>Moved by the player's stick / keys (<see cref="Drive"/>), not by the director.</summary>
        public bool PlayerDriven { get; private set; }
        Vector3 _drivenVelocity;
        float _talkUntil;
        // ANIM-006 / TECH-007: a gesture (then an optional second one) over standing, talking or a paused game.
        int _gesture, _gestureNext;
        float _gestureUntil, _gestureNextSeconds;
        bool _talkWork, _talkKneel;
        /// <summary>MAINT-005: a short step off the NavMesh, right up to a table (agent off), and back out again.</summary>
        bool _stepping, _stepRelease, _steppedIn;
        Vector3 _stepTarget, _stepLook;
        const float StepSpeed = 0.8f;
        /// <summary>CAM-003: the manager already talked to this person this visit (one counted chat each).</summary>
        public bool Chatted { get; set; }
        /// <summary>Metres per second the figure is walking right now (path or player).</summary>
        float WalkingSpeed => WalksOver ? GlideWalk : _outPath != null ? OutsideSpeed * _speedFactor : _awayPhase != 0 ? AwaySpeed : _stepping ? StepSpeed * _speedFactor : PlayerDriven ? _drivenVelocity.magnitude : _agent.velocity.magnitude;
        /// <summary>KI-181: the figure's body is a woman's / a man's; null for the capsule placeholder.</summary>
        public bool? Female => _character != null ? _character.female : (bool?)null;
        /// <summary>This figure wears the coach look (track jacket); the director prefers it for coaches.</summary>
        public bool IsCoachBody => _character != null && _character.coach;
        /// <summary>The body this figure keeps for its lifetime (null: capsule).</summary>
        internal CharacterBody Body => _character;
        /// <summary>Coach type this body is dressed for (meaningful only when <see cref="IsCoachBody"/>).</summary>
        public Trainoro.Simulation.CoachRole CoachBodyRole => _character != null ? _character.coachRole : default;

        /// <summary>
        /// Builds the figure: the skinned character from <paramref name="kit"/> when given (M6), otherwise the capsule
        /// placeholder from primitives. Shared materials, no colliders, no shadows.
        /// </summary>
        public static Person Create(Transform parent, Material skin, Material shirt, Material bat, int index, CharacterKit kit = null,
            GameObject batModel = null, CharacterBody bodyOverride = null)
        {
            var root = new GameObject($"Person_{index}");
            root.transform.SetParent(parent, false);
            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            var batPivot = new GameObject("BatPivot").transform;
            Animator anim = null;
            Grip grip = null;
            Renderer body = null;
            Renderer[] outfits = null;
            var character = kit != null && kit.Valid ? bodyOverride ?? kit.BodyFor(index) : null; // CHAR-007: the crew picks its own
            if (character != null && character.prefab != null)
            {
                var ch = Instantiate(character.prefab, visual, false);
                ch.name = "Body";
                foreach (var c in ch.GetComponentsInChildren<Collider>(true)) Destroy(c);
                anim = ch.GetComponent<Animator>();
                if (anim == null) anim = ch.AddComponent<Animator>();
                anim.runtimeAnimatorController = kit.controller;
                anim.applyRootMotion = false;
                anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms; // off-screen people skip the pose update
                foreach (var r in ch.GetComponentsInChildren<Renderer>(true))
                {
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    // Low-res (mobile) sun-shadow edges from walls / doorway made jagged patches on backs and shoulders
                    // that looked like torn clothes (KI-049): people are lit, not shadowed.
                    r.receiveShadows = false;
                    if (r is SkinnedMeshRenderer skinned) { body = r; skinned.skinnedMotionVectors = false; } // PERF-001: no motion blur, so no second copy of the moved body
                }
                outfits = FindOutfits(ch.transform, ref body);
                var hand = anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
                batPivot.SetParent(hand != null ? hand : visual, false);
                batPivot.localPosition = new Vector3(0.27f, 1.0f, 0.1f);
                batPivot.localRotation = Quaternion.identity;
                if (hand != null) grip = Grip.Make(anim, hand, batPivot); // KI-078: shakehand grip, fingers round the handle
                if (batModel != null)
                {
                    // ART-009 / KI-076: the real bat; its root is the grip centre, blade along +Y, faces along ±Z.
                    var model = Instantiate(batModel, batPivot, false);
                    model.name = "BatModel";
                }
                else
                {
                    Part(PrimitiveType.Cube, "Handle", batPivot, Vector3.zero, new Vector3(0.028f, 0.1f, 0.024f), bat);
                    Part(PrimitiveType.Cube, "Bat", batPivot, new Vector3(0, 0.13f, 0), new Vector3(0.15f, 0.16f, 0.012f), bat);
                }
            }
            else
            {
                Part(PrimitiveType.Capsule, "Body", visual, new Vector3(0, 0.78f, 0), new Vector3(0.42f, 0.74f, 0.3f), shirt);
                Part(PrimitiveType.Sphere, "Head", visual, new Vector3(0, 1.62f, 0), new Vector3(0.27f, 0.29f, 0.27f), skin);
                batPivot.SetParent(visual, false);
                batPivot.localPosition = new Vector3(0.27f, 1.0f, 0.1f);
                Part(PrimitiveType.Cube, "Bat", batPivot, new Vector3(0, 0, 0.14f), new Vector3(0.16f, 0.02f, 0.22f), bat);
                body = visual.Find("Body").GetComponent<Renderer>();
            }

            var bubbleGo = new GameObject("Mood");
            bubbleGo.transform.SetParent(root.transform, false);
            bubbleGo.transform.localPosition = new Vector3(0, 2.15f, 0);
            bubbleGo.transform.localScale = Vector3.one * MoodSize;
            var bubble = bubbleGo.AddComponent<SpriteRenderer>();
            bubble.enabled = false;

            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.25f;
            agent.height = 1.8f;
            agent.speed = 1.3f;
            agent.angularSpeed = 540f;
            agent.acceleration = 6f;
            agent.stoppingDistance = 0.05f;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
            agent.autoBraking = true;
            // KI-050: all agents had the default priority 50, so two people meeting in the 0.9 m changing-room door
            // each waited for the other. Distinct priorities break the tie: one goes first, the other yields.
            agent.avoidancePriority = 20 + (index * 7) % 60;

            var p = root.AddComponent<Person>();
            p._agent = agent;
            p._basePriority = agent.avoidancePriority;
            p._visual = visual;
            p._bat = batPivot;
            p._kit = anim != null ? kit : null;
            p._character = anim != null ? character : null;
            p._anim = anim;
            p._grip = grip;
            p._body = body;
            p._outfits = outfits;
            if (anim != null) p.FindFar(anim);
            if (anim != null) p.SetShirt(shirt);
            p._bubble = bubble;
            p._bobPhase = index * 0.7f;
            root.SetActive(false);
            return p;
        }

        /// <summary>
        /// CHAR-005 bodies: "&lt;Name&gt;_Body" plus "&lt;Name&gt;_Outfit_Street / Sport1..3" on one skeleton. Returns the outfit
        /// renderers (street first) and points <paramref name="body"/> at the body mesh; null for one-mesh bodies.
        /// </summary>
        static Renderer[] FindOutfits(Transform root, ref Renderer body)
        {
            var found = new Renderer[OutfitNames.Length];
            Renderer bodyMesh = null;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name.EndsWith("_Body")) { bodyMesh = r; continue; }
                for (int i = 0; i < OutfitNames.Length; i++) if (r.name.EndsWith(OutfitNames[i])) found[i] = r;
            }
            foreach (var r in found) if (r == null) return null;
            if (bodyMesh != null) body = bodyMesh;
            return found;
        }

        // PERF-003: the light meshes for people who are small on the screen.
        SkinnedMeshRenderer[] _skins;
        Mesh[] _full, _far;
        bool _isFar;
        static Camera _eye;
        static int _eyeFrame = -1;

        void FindFar(Animator anim)
        {
            var skins = new List<SkinnedMeshRenderer>(); var full = new List<Mesh>(); var far = new List<Mesh>();
            foreach (var r in anim.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var light = FarPeople.For(r.sharedMesh);
                if (light == null) continue;
                skins.Add(r); full.Add(r.sharedMesh); far.Add(light);
            }
            _skins = skins.ToArray(); _full = full.ToArray(); _far = far.ToArray();
        }

        void ChooseMesh()
        {
            if (_skins == null || _skins.Length == 0) return;
            if (_eyeFrame != Time.frameCount) { _eyeFrame = Time.frameCount; _eye = Camera.main; }
            if (_eye == null) return;
            bool far = FarPeople.Small(Vector3.Distance(_eye.transform.position, transform.position), _eye.fieldOfView, _isFar);
            if (far == _isFar) return;
            _isFar = far;
            for (int i = 0; i < _skins.Length; i++) if (_skins[i] != null) _skins[i].sharedMesh = far ? _far[i] : _full[i];
        }

        static readonly string[] OutfitNames = { "_Outfit_Street", "_Outfit_Sport1", "_Outfit_Sport2", "_Outfit_Sport3" };

        /// <summary>Puts on street clothes or this visit's sport design (no-op for bodies without outfits).</summary>
        public void Wear(Outfit outfit)
        {
            _wearing = outfit;
            if (_outfits == null) return;
            int on = outfit == Outfit.Street ? 0 : Mathf.Clamp(_design, 1, _outfits.Length - 1);
            for (int i = 0; i < _outfits.Length; i++) _outfits[i].enabled = i == on;
        }

        Material _shirt;

        /// <summary>CHAR-010: wears the squad kit (its role shirt).</summary>
        public bool InSquadKit => _kit != null && _shirt != null && _shirt == _kit.squadShirt;

        /// <summary>CHAR-010: a new squad cut while on court: the sport design changes in place.</summary>
        public void SetDesign(int design)
        {
            _design = Mathf.Clamp(design, 1, CharacterBody.Designs);
            if (_wearing == Outfit.Sport) Wear(Outfit.Sport);
        }

        /// <summary>CHAR-009: the manager's chosen clothes: <paramref name="design"/> 1–3, kit colour index, role shirt.</summary>
        public void Dress(Outfit outfit, int design, int kitIndex, Material shirt)
        {
            _design = Mathf.Clamp(design, 1, CharacterBody.Designs);
            _kitIndex = Mathf.Max(0, kitIndex);
            SetShirt(shirt);
            Wear(outfit);
        }

        static void Part(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // mobile budget: people cast no shadows
        }

        // ---------------------------------------------------------------- Commands (director)

        public void Spawn(Vector3 at, bool visitor, Material shirt)
        {
            EndOutside();
            CancelErrand();
            if (_reachL != null) _reachL.weight = 0f;
            _kitIndex = UnityEngine.Random.Range(0, 1 << 16); // own kit colour for this visit (DR-026)
            _design = _character != null ? _character.DesignFor(shirt, UnityEngine.Random.value) : 1;
            if (_kit != null && shirt != null && shirt == _kit.squadShirt) _design = _kit.squadDesign; // CHAR-010: the club's squad cut
            IsVisitor = visitor;
            SetShirt(shirt);
            Wear(Outfit.Sport); // the director dresses arrivals in street clothes when they will change (DR-027)
            Technique = null; // TECH-002: a new visit, a new session
            ShownFault = FaultLook.None; ShownStrength = 0f;
            FaultHintOn = false;
            FaultPoseStanding = false;
            _gesture = _gestureNext = 0;
            _queued = 0;
            transform.localScale = Vector3.one; // YOUTH-001: the last one here may have been a child
            gameObject.SetActive(true);
            _animState = -1;
            _bat.gameObject.SetActive(true);
            _stepping = _stepRelease = _steppedIn = false;
            _agent.enabled = true;
            _agent.Warp(at);
            EndGlide();
            _nearFor = 0f;
            if (Heard) ClubAudio.Play(Sfx.DoorOpen, at); // AUD-001 / DR-029 (rarely: nobody can tap them before they exist)
            PlaceFigure(Vector3.zero);
            _face = false;
            _bubble.enabled = false;
            Current = State.Waiting;
            Role = visitor ? MoodRole.Visitor : MoodRole.Member;
            Membership = Trainoro.Simulation.MembershipType.Regular;
            HasMembership = false;
            DisplayName = null; Player = null; Trainee = null; Coach = null; Quitting = Joining = false; Owner = null;
            Reason = default;
            NextReasonTime = NextBubbleTime = 0f;
            Chatted = false;
            _talkUntil = 0f;
            _reactUntil = 0f;
        }

        /// <summary>Changes shirt in place (a visitor who signs up becomes a member).</summary>
        public void SetShirt(Material shirt)
        {
            _shirt = shirt;
            if (_body == null) return;
            var m = _character != null ? _character.Resolve(shirt, _kitIndex) : shirt; // a visitor who joins keeps their kit
            if (m == null) return;
            if (_outfits == null) { _body.sharedMaterial = m; return; }
            foreach (var r in _outfits) r.sharedMaterial = m; // street ignores the tint (mask empty)
        }

        /// <summary>World point at chest height, for tap picking.</summary>
        Transform _footL, _footR;
        /// <summary>GFX-001: where the feet are (world). False for a figure without a skeleton.</summary>
        public bool Feet(out Vector3 left, out Vector3 right)
        {
            if (_footL == null && _anim != null && _anim.isHuman) { _footL = _anim.GetBoneTransform(HumanBodyBones.LeftFoot); _footR = _anim.GetBoneTransform(HumanBodyBones.RightFoot); }
            bool ok = _footL != null && _footR != null;
            left = ok ? _footL.position : default; right = ok ? _footR.position : default;
            return ok;
        }

        public Vector3 PickPoint => transform.position + Vector3.up * 1.1f;

        /// <summary>
        /// Walks to <paramref name="target"/>. With an errand planned, the person first does the errand and then walks on;
        /// a new target given meanwhile replaces the one after the errand.
        /// </summary>
        public void WalkTo(Vector3 target, Action<Person> onArrived, bool leaving = false)
        {
            if (OnErrand)
            {
                _nextTarget = target; _nextArrived = onArrived; _nextLeaving = leaving; _hasNext = true;
                if (_errandPhase == ErrandPhase.Pending)
                {
                    _errandPhase = ErrandPhase.Going;
                    _errandSince = Time.time;
                    Walk(_errand.approach, ArrivedAtErrand, false);
                }
                return;
            }
            Walk(target, onArrived, leaving);
        }

        /// <summary>Plans a stop before the next walk. False if one is already planned (or the figure isn't in use).</summary>
        public bool PlanErrand(Errand errand)
        {
            if (errand == null || OnErrand || Current == State.Pooled) return false;
            _errand = errand;
            _errandPhase = ErrandPhase.Pending;
            _hasNext = false;
            return true;
        }

        /// <summary>
        /// Swaps the current errand for <paramref name="errand"/> (queue → changing spot): frees the old spot, gets up and
        /// walks to the new one; the walk planned after it is kept.
        /// </summary>
        public bool ReplaceErrand(Errand errand)
        {
            if (errand == null || !OnErrand) return false;
            var release = _errand.release;
            bool busy = _errandPhase == ErrandPhase.Doing;
            bool pending = _errandPhase == ErrandPhase.Pending;
            if (busy && _errand.changing) _bat.gameObject.SetActive(_batBeforeErrand);
            EndActivity();
            _errand = errand;
            release?.Invoke();
            if (pending) return true; // not walking yet: the next WalkTo starts it
            if (busy) GetUp();
            _face = false;
            _errandPhase = ErrandPhase.Going;
            _errandSince = Time.time;
            Walk(_errand.approach, ArrivedAtErrand, false);
            return true;
        }

        /// <summary>
        /// KI-102: puts the person at <paramref name="spot"/> at once, dropping any walk or errand on the way (its arrival
        /// callback is not run: the caller handles the arrival). For a match player who could not walk to the table in time.
        /// </summary>
        public void ArriveAt(Vector3 spot)
        {
            if (Current == State.Pooled) return;
            EndOutside();
            DropErrand();
            _onArrived = null;
            _stepping = _stepRelease = _steppedIn = false;
            if (!_agent.enabled) _agent.enabled = true;
            _agent.Warp(spot);
            EndGlide();
            PlaceFigure(Vector3.zero);
            Destination = spot;
            Current = State.Waiting;
        }

        /// <summary>Drops the errand (spot freed). A person busy with it stands up; the walk after it is forgotten.</summary>
        public void CancelErrand()
        {
            if (!OnErrand) return;
            var release = _errand.release;
            bool busy = _errandPhase == ErrandPhase.Doing;
            if (busy && _errand.changing) _bat.gameObject.SetActive(_batBeforeErrand);
            EndActivity();
            _errand = null;
            _errandPhase = ErrandPhase.None;
            _hasNext = false;
            _nextArrived = null;
            release?.Invoke();
            if (busy) GetUp();
        }

        /// <summary><see cref="CancelErrand"/> for someone about to vanish: they stay off the NavMesh, which may be hidden
        /// with their hall already (Spawn turns the agent on again).</summary>
        public void DropErrand()
        {
            _despawning = true;
            CancelErrand();
            _despawning = false;
        }

        // ---------------------------------------------------------------- LIFE-001: outside, off the NavMesh

        const float OutsideSpeed = 1.6f;
        System.Collections.Generic.List<Vector3> _outPath;
        int _outNext;
        float _outWait;
        Action<Person> _outDone;
        /// <summary>Between the street and the entrance: walks along given points, not on the NavMesh.</summary>
        public bool Outside => _outPath != null || HiddenOutside;
        /// <summary>Sitting in a car (not drawn).</summary>
        public bool HiddenOutside { get; private set; }

        /// <summary>Walks along <paramref name="path"/> (from its first point) and then runs <paramref name="done"/>.</summary>
        public void GoOutside(System.Collections.Generic.List<Vector3> path, Action<Person> done, float wait = 0f)
        {
            if (Current == State.Pooled || path == null || path.Count < 2) return;
            DropErrand();
            _onArrived = null;
            _stepping = _stepRelease = _steppedIn = false;
            _face = false;
            if (_agent.enabled) { if (_agent.isOnNavMesh) _agent.isStopped = true; _agent.enabled = false; }
            EndGlide();
            PlaceFigure(Vector3.zero);
            _outPath = path; _outNext = 1; _outWait = wait; _outDone = done;
            transform.position = path[0];
            var to = path[1] - path[0]; to.y = 0f;
            if (to.sqrMagnitude > 0.0001f && Current != State.Leaving) transform.rotation = Quaternion.LookRotation(to, Vector3.up);
            if (Current != State.Leaving) Current = State.Walking;
        }

        /// <summary>In a car: there, but not drawn, and not walking either.</summary>
        public void HideOutside(bool hidden)
        {
            HiddenOutside = hidden;
            _visual.gameObject.SetActive(!hidden);
            if (hidden) _bubble.enabled = false;
            else _animState = -1; // its animator starts afresh
        }

        /// <summary>Back the way they came.</summary>
        public void TurnBackOutside(Action<Person> done)
        {
            if (_outPath == null) { done?.Invoke(this); return; }
            var back = new System.Collections.Generic.List<Vector3> { transform.position };
            for (int i = Mathf.Min(_outNext, _outPath.Count) - 1; i >= 0; i--) back.Add(_outPath[i]);
            Current = State.Leaving;
            _outPath = back; _outNext = 1; _outWait = 0f; _outDone = done;
        }

        /// <summary>Through the door: on the NavMesh again.</summary>
        public void ComeInside(Vector3 at)
        {
            var was = transform.position;
            EndOutside();
            _agent.enabled = true;
            _agent.Warp(NavMesh.SamplePosition(was, out var hit, 1f, NavMesh.AllAreas) ? hit.position : at);
            GlideFrom(was, transform.rotation, 0f);
            Current = State.Waiting;
        }

        void EndOutside()
        {
            _outPath = null; _outDone = null;
            if (HiddenOutside) HideOutside(false);
        }

        /// <summary>True while walking.</summary>
        bool OutsideUpdate()
        {
            float dt = Time.deltaTime * _speedFactor;
            if (HiddenOutside || dt <= 0f) return false;
            if (_outWait > 0f) { _outWait -= dt; return false; }
            if (_outNext >= _outPath.Count) return false; // waits for the other one
            float step = OutsideSpeed * dt;
            while (step > 0f && _outNext < _outPath.Count)
            {
                var to = _outPath[_outNext] - transform.position;
                float d = to.magnitude;
                var flat = new Vector3(to.x, 0f, to.z);
                if (flat.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat, Vector3.up), 1f - Mathf.Exp(-8f * dt));
                if (d > step) { transform.position += to / d * step; return true; }
                transform.position = _outPath[_outNext++]; step -= d;
            }
            if (_outNext < _outPath.Count) return true;
            var done = _outDone; _outDone = null;
            done?.Invoke(this);
            return false;
        }

        void ArrivedAtErrand(Person _)
        {
            // KI-178: gave up on the way (no way in): never put down there from the other end of the hall.
            if (!IsAt(transform.position, _errand.approach, GlideFarthest)) { FinishErrand(); return; }
            _errandPhase = ErrandPhase.Doing;
            _errandLeft = _errand.seconds;
            _errandDressed = false;
            if (_errand.changing)
            {
                _batBeforeErrand = _bat.gameObject.activeSelf; // hands are busy: bat away while changing
                _bat.gameObject.SetActive(false);
                if (!_errand.sit && Heard) ClubAudio.Play(Sfx.LockerOpen, _errand.spot);
            }
            if (_errand.activity != null && StartActivity(_errand.activity)) return;
            if (_errand.sit) { Sit(_errand.spot, _errand.facing, _errand.lift); return; }
            if (_errand.standOn)
            {
                _agent.enabled = false; // like sitting: off the NavMesh so others pass; GetUp puts the agent back
                var (wasAt, wasTurned) = (transform.position, transform.rotation);
                transform.position = _errand.spot;
                if (_errand.facing.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(new Vector3(_errand.facing.x, 0f, _errand.facing.z), Vector3.up);
                GlideFrom(wasAt, wasTurned, _errand.lift - _figureAt.y);
                PlaceFigure(new Vector3(0f, _errand.lift, 0f));
                Current = State.Waiting;
                return;
            }
            if (_agent.enabled && _agent.isOnNavMesh) _agent.isStopped = true;
            var dir = new Vector3(_errand.facing.x, 0f, _errand.facing.z);
            if (dir.sqrMagnitude > 0.001f) { _faceRotation = Quaternion.LookRotation(dir, Vector3.up); _face = true; }
            Current = State.Waiting;
        }

        void FinishErrand()
        {
            EndActivity();
            if (_errand.changeTo.HasValue) Wear(_errand.changeTo.Value); // also when they gave up on reaching the spot
            if (_errandPhase == ErrandPhase.Doing && _errand.changing && !_errand.sit && Heard) ClubAudio.Play(Sfx.LockerClose, _errand.spot);
            if (_errandPhase == ErrandPhase.Doing && _errand.changing) _bat.gameObject.SetActive(_batBeforeErrand);
            var release = _errand.release;
            _errand = null;
            _errandPhase = ErrandPhase.None;
            release?.Invoke();
            GetUp();
            _face = false;
            if (!_hasNext) return;
            _hasNext = false;
            var cb = _nextArrived;
            _nextArrived = null;
            Walk(_nextTarget, cb, _nextLeaving);
        }

        void Walk(Vector3 target, Action<Person> onArrived, bool leaving)
        {
            _stepping = _stepRelease = _steppedIn = false; // sent off mid-step: back onto the NavMesh from here
            BackOnFloor();
            PlaceFigure(Vector3.zero);
            _face = false;
            Destination = target;
            _onArrived = onArrived;
            if (!EnsureOnNavMesh()) { Despawn(); return; } // nowhere walkable nearby (e.g. boxed in by new equipment)
            _agent.isStopped = false;
            _agent.SetDestination(target);
            _shortSince = -1f; _askedAgain = 0; _shortBest = float.MaxValue;
            Current = leaving ? State.Leaving : State.Walking;
        }

        /// <summary>Sits on a bench seat (agent off so others can pass; visual lowered). <paramref name="lift"/> raises the
        /// figure for seats higher than a chair (the position stays on the floor, so getting up needs no fix).</summary>
        public void Sit(Vector3 seat, Vector3 facing, float lift = 0f)
        {
            _agent.enabled = false;
            var (wasAt, wasTurned) = (transform.position, transform.rotation);
            transform.position = seat;
            if (facing.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(facing, Vector3.up);
            _faceRotation = transform.rotation; // KI-214: an older "look there" must not turn them round on the seat, into the wall
            GlideFrom(wasAt, wasTurned, lift - _figureAt.y);
            PlaceFigure(new Vector3(0, lift, 0));
            if (!IsCharacter)
            {
                PlaceFigure(new Vector3(0, 0.02f + lift, 0));
                _visual.localScale = new Vector3(1f, 0.78f, 1f); // knees bent: shorter
            }
            Current = State.Sitting;
        }

        /// <summary>Stands up from a bench. Ignored while on the way to or busy with an errand (it ends by itself).</summary>
        public void StandUp()
        {
            if (_errandPhase == ErrandPhase.Going || _errandPhase == ErrandPhase.Doing) return;
            GetUp();
        }

        void GetUp()
        {
            _visual.localScale = Vector3.one;
            if (!_despawning) BackOnFloor();
            PlaceFigure(Vector3.zero);
            Current = State.Waiting;
        }

        bool _despawning;

        // KI-178: sitting down, getting up and stepping onto a machine move the person at once (the seat is off the walkable
        // floor); the figure follows over a moment, so it doesn't jump half a metre in one frame.
        const float GlideSeconds = 0.35f, GlideFarthest = 3.5f, GlideStep = 1f, GlideWalk = 1.6f; // further than a step: walks over
        Vector3 _figureAt, _glide;
        Quaternion _glideTurn = Quaternion.identity;
        float _glideLeft, _glideTotal = GlideSeconds;
        bool WalksOver => _glideTotal > GlideSeconds && _glideLeft > GlideSeconds;

        /// <summary>Puts the figure at <paramref name="local"/> on the person (e.g. raised on a high seat).</summary>
        void PlaceFigure(Vector3 local)
        {
            _figureAt = local;
            ShowGlide();
        }

        /// <summary>After the person was moved at once: the figure starts from where it was seen and catches up.
        /// <paramref name="up"/>: how much higher the figure will be placed than now (a high seat, the stand).</summary>
        void GlideFrom(Vector3 wasAt, Quaternion wasTurned, float up = 0f)
        {
            float k = GlideShare(_glideLeft, _glideTotal);
            var off = wasAt - transform.position; off.y = 0f;
            off += _glide * k; off.y -= up;
            float way = new Vector2(off.x, off.z).magnitude;
            bool far = way > GlideFarthest; // a real move to another place
            _glide = far ? Vector3.zero : off;
            _glideTurn = Quaternion.Inverse(transform.rotation) * (way > GlideStep ? Quaternion.LookRotation(new Vector3(-off.x, 0f, -off.z)) // walks over: faces the way
                : wasTurned * Quaternion.Slerp(Quaternion.identity, _glideTurn, k));
            _glideLeft = _glideTotal = far ? 0f : way > GlideStep ? Mathf.Max(GlideSeconds + 0.1f, way / GlideWalk) : GlideSeconds;
            ShowGlide();
        }

        void EndGlide()
        {
            _glideLeft = 0f;
            ShowGlide();
        }

        /// <summary>How much of the way the figure still has to go (1 to 0, soft at both ends).</summary>
        public static float GlideShare(float secondsLeft, float total)
        {
            if (total <= 0f || secondsLeft <= 0f) return 0f;
            float k = Mathf.Clamp01(secondsLeft / total);
            return total > GlideSeconds ? k : Mathf.SmoothStep(0f, 1f, k); // walking over: at one speed
        }

        void ShowGlide()
        {
            float k = GlideShare(_glideLeft, _glideTotal);
            _visual.localPosition = (k > 0f ? _figureAt + transform.InverseTransformVector(_glide * k) : _figureAt) + _sideOffset + Vector3.forward * (_lineShift + _sitShift);
            _visual.localRotation = k > 0f ? Quaternion.Slerp(Quaternion.identity, _glideTurn, WalksOver ? 1f : _glideLeft / GlideSeconds) : Quaternion.identity;
        }

        // PLAY-001: side steps to the ball in your own game. Only the figure moves: the person keeps their place on the walking
        // map, so nobody counts as pushed away and the camera behind you stays still.
        float _side, _sideFrom, _sideTo, _sideT = 1f, _sideSeconds = 1f;
        float _back, _backFrom, _backTo; // MATCH-006: a defender's step away from the table
        Vector3 _sideOffset;

        /// <summary>KI-214: the bought sitting clip has its hips 25 cm behind the person's place, so everybody sat through the
        /// backrest into the wall; our own seated clips sit on it. While that clip plays the figure is this far ahead (metres).</summary>
        public const float SitAhead = 0.22f;
        const float SitAheadSpeed = 0.9f; // m/s: about as long as the clips blend
        float _sitShift;

        void SitOnTheSeat(bool sitClip)
        {
            float to = sitClip ? SitAhead : 0f;
            if (_sitShift == to) return;
            _sitShift = Mathf.MoveTowards(_sitShift, to, SitAheadSpeed * Time.deltaTime);
            ShowGlide();
        }

        /// <summary>Steps to <paramref name="right"/> metres beside (and <paramref name="back"/> behind) their place, there after
        /// <paramref name="seconds"/>.</summary>
        public void SideStep(float right, float seconds, float back = 0f)
        {
            _backFrom = _back; _backTo = back;
            _sideFrom = _side; _sideTo = right; _sideT = 0f; _sideSeconds = Mathf.Max(0.05f, seconds);
        }

        /// <summary>Metres beside their place (their right is positive) they are at or stepping to.</summary>
        public float Side => _sideTo;

        void NoSideStep()
        {
            _side = _sideTo = _back = _backTo = 0f; _sideT = 1f;
            _sideOffset = Vector3.zero;
            _holdLine = false; _lineShift = 0f; _sitShift = 0f;
            if (_visual != null) ShowGlide();
        }

        void StepAside(float dt)
        {
            if (_sideT >= 1f) return;
            _sideT = Mathf.Min(1f, _sideT + dt / _sideSeconds);
            _side = Mathf.Lerp(_sideFrom, _sideTo, Mathf.SmoothStep(0f, 1f, _sideT));
            _back = Mathf.Lerp(_backFrom, _backTo, Mathf.SmoothStep(0f, 1f, _sideT));
            float hop = Mathf.Abs(_sideTo - _sideFrom) + Mathf.Abs(_backTo - _backFrom) > 0.12f ? 0.035f * Mathf.Sin(_sideT * Mathf.PI) : 0f; // feet leave the floor
            _sideOffset = new Vector3(_side, hop, -_back);
            ShowGlide();
        }

        // The chop clips are a defender's, played a metre behind the table. In your own game the body stays at the table: the
        // figure is moved forward by what the clip takes the hips back, but for a small step.
        const float ChopStepBack = 0.15f;
        bool _holdLine;
        float _lineShift;

        /// <summary>How far forward to move a figure whose hips the clip has at <paramref name="hips"/> (m, 0 = its place).</summary>
        public static float LineShift(float hips) => Mathf.Max(0f, -hips - ChopStepBack);

        void HoldLine()
        {
            if (!_holdLine) return;
            var hips = _anim != null ? _anim.GetBoneTransform(HumanBodyBones.Hips) : null;
            if (hips == null) return;
            float shift = LineShift(_visual.InverseTransformPoint(hips.position).z);
            if (Mathf.Abs(shift - _lineShift) < 0.001f) return;
            _lineShift = shift;
            ShowGlide();
        }

        /// <summary>Where the bat meets the ball in this stroke, from this many metres beside their place.</summary>
        public Vector3 ContactFrom(StrokeKind k, float right)
        {
            int state = StateFor(k);
            var at = Contact(state);
            _contactHips.TryGetValue((_anim != null ? _anim.avatar : null, state), out float hips);
            return transform.TransformPoint(at + new Vector3(right, 0f, LineShift(hips)));
        }

        int _timedStroke;
        bool _timedOn; // this one stroke is being played; then back to the ready pose
        const float ReadyBlend = 0.25f;
        float _timedStart, _timedOffset;

        /// <summary>PLAY-001: plays this stroke so that the bat meets the ball in <paramref name="seconds"/>.</summary>
        public void StrokeIn(StrokeKind k, float seconds)
        {
            float swing = _kit.contactTime * RallyModel.StrokeSeconds;
            _timedStroke = StateFor(k);
            _holdLine = true;
            _timedStart = Time.time + Mathf.Max(0f, seconds - swing);
            _timedOffset = Mathf.Clamp(swing - seconds, 0f, swing);
        }

        /// <summary>Back onto the walkable floor beside the seat or machine.</summary>
        void BackOnFloor()
        {
            if (_agent.enabled) return;
            var wasAt = transform.position;
            // First to the floor, then the agent: switched on beside the floor it would move there a frame later.
            if (NavMesh.SamplePosition(wasAt, out var floor, 3f, NavMesh.AllAreas)) transform.position = floor.position;
            _agent.enabled = true;
            if (!_agent.isOnNavMesh) _agent.Warp(NavMesh.SamplePosition(wasAt, out var hit, 3f, NavMesh.AllAreas) ? hit.position : wasAt);
            if (_agent.isOnNavMesh) transform.position = _agent.nextPosition; // now, not at the next frame's walk
            GlideFrom(wasAt, transform.rotation, -_figureAt.y);
        }

        int _react;
        float _reactUntil;

        /// <summary>MATCH-001: a seated spectator claps or cheers (<see cref="CharacterKit.Clap"/> / <see cref="CharacterKit.Cheer"/>)
        /// for <paramref name="seconds"/> (at 1× speed), then sits on. Ignored unless sitting.</summary>
        public void React(int state, float seconds)
        {
            if (Current != State.Sitting) return;
            _react = state;
            _reactUntil = Time.time + seconds / Mathf.Max(0.25f, _speedFactor);
        }

        /// <summary>MATCH-001: clapping or cheering right now.</summary>
        public bool Reacting => Current == State.Sitting && Time.time < _reactUntil;

        /// <summary>Stands still (idle animation) facing <paramref name="lookAt"/>, e.g. a coach waiting aside.</summary>
        public void StandFacing(Vector3 lookAt)
        {
            if (_agent.enabled && _agent.isOnNavMesh) _agent.isStopped = true;
            var dir = lookAt - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.001f) { _faceRotation = Quaternion.LookRotation(dir, Vector3.up); _face = true; }
            Current = State.Waiting;
        }

        public void PlayFacing(Vector3 lookAt)
        {
            if (_agent.enabled && _agent.isOnNavMesh) _agent.isStopped = true;
            var dir = lookAt - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.001f) { _faceRotation = Quaternion.LookRotation(dir, Vector3.up); _face = true; }
            Current = State.Playing;
            _play = CharacterKit.Play; _varied = _timedOn = false;
            _playHome = transform.position;
            _returning = false;
        }

        // ---------------------------------------------------------------- Keeping the place at the table

        /// <summary>Pushed this far (m) off the playing spot, the player walks back; back within <see cref="BackHome"/>, plays on.</summary>
        const float PushedOff = 0.12f, BackHome = 0.08f, GiveUpReturn = 4f;
        /// <summary>Avoidance priority while playing: the most important, so passers-by go round, not through.</summary>
        const int PlayingPriority = 0;

        // KI-141: Unity reports 0 m left while a long route isn't worked out yet, and at the end of a route that stops
        // short. Neither is an arrival: the route is asked for again, and only after several tries that brought the person
        // no nearer does the walk end where they are.
        const float AskAgainSeconds = 0.6f, NearEnough = 0.3f;
        const int AskAgainTries = 6;
        float _shortSince = -1f, _shortBest;
        int _askedAgain;

        /// <summary>True when <paramref name="position"/> is at <paramref name="target"/> on the floor plan (m).</summary>
        public static bool IsAt(Vector3 position, Vector3 target, float within)
        {
            float x = position.x - target.x, z = position.z - target.z;
            return x * x + z * z <= within * within;
        }

        bool ReallyThere(float within, float now)
        {
            within += NearEnough;
            if (IsAt(transform.position, Destination, within)) return true;
            // The target itself may be just off the walkable floor: then the nearest walkable point counts.
            if (NavMesh.SamplePosition(Destination, out var hit, 2f, NavMesh.AllAreas) && IsAt(transform.position, hit.position, within)) return true;
            if (_shortSince < 0f) { _shortSince = now; return false; }
            if (now - _shortSince < AskAgainSeconds) return false; // the route may just be on its way
            _shortSince = now;
            float left = Vector3.Distance(transform.position, Destination);
            if (left < _shortBest - 1f) { _shortBest = left; _askedAgain = 0; }
            if (++_askedAgain > AskAgainTries) return true;
            _agent.isStopped = false;
            _agent.SetDestination(Destination);
            return false;
        }

        // KI-178: a few cm short of the goal with someone standing in the way, people pushed and turned on the spot for up to
        // half a minute. No nearer for a second: that is close enough.
        const float HeldUpSeconds = 1f;
        float _nearFor, _nearBest;

        bool NearButHeldUp(float within)
        {
            if (_agent.isStopped || !IsAt(transform.position, Destination, within)) { _nearFor = 0f; _nearBest = float.MaxValue; return false; }
            float left = Vector3.Distance(transform.position, Destination);
            if (left < _nearBest - 0.03f) { _nearBest = left; _nearFor = 0f; return false; }
            _nearFor += Time.deltaTime;
            if (_nearFor < HeldUpSeconds) return false;
            _nearFor = 0f;
            return true;
        }

        // KI-118: someone walking who gets nowhere (pressed against a player who stands still at a table, or two people
        // facing off in a narrow gap) stops avoiding people for a moment and slips past.
        const float BackSeconds = 0.6f, GhostSeconds = 2f;
        float _backFor, _checkAt = -1f, _ghostUntil = -99f;
        Vector3 _checkFrom;
        bool _ghost;

        void Unstick(float now)
        {
            if (_ghost && now >= _ghostUntil)
            {
                _ghost = false;
            }
            bool trying = !_agent.isStopped && !_agent.pathPending && _agent.hasPath
                          && _agent.remainingDistance > _agent.stoppingDistance + 0.4f;
            if (!trying || _ghost || _speedFactor <= 0f) { _backFor = 0f; _checkAt = -1f; return; }
            // KI-178: in a door or a gap in the separators people gave way by walking back, again and again.
            var ahead = _agent.steeringTarget - transform.position; ahead.y = 0f;
            _backFor = Vector3.Dot(_agent.velocity, ahead.normalized) < -0.1f ? _backFor + Time.deltaTime : 0f;
            bool held = false;
            if (_checkAt < 0f) { _checkAt = now; _checkFrom = transform.position; }
            else if (now - _checkAt >= HeldUpSeconds)
            {
                held = IsAt(transform.position, _checkFrom, 0.2f);
                _checkAt = now; _checkFrom = transform.position;
            }
            if (!held && _backFor < BackSeconds) return;
            _backFor = 0f; _checkAt = -1f;
            // Slipping past didn't help either: caught on a corner of the floor, not by people. A step along the route frees them.
            if (held && now - _ghostUntil < 2f * HeldUpSeconds && ahead.sqrMagnitude > 0.0025f
                && NavMesh.SamplePosition(transform.position + Vector3.ClampMagnitude(ahead, 0.5f), out var free, 0.3f, NavMesh.AllAreas))
            {
                var wasAt = transform.position;
                _agent.Warp(free.position);
                transform.position = free.position;
                GlideFrom(wasAt, transform.rotation);
                _agent.SetDestination(Destination);
                return;
            }
            _ghost = true;
            _ghostUntil = now + GhostSeconds;
        }
        Vector3 _playHome;
        bool _returning;
        float _returnSince;
        int _basePriority = 50;

        /// <summary>True while a player (or coach at a table) walks back to their spot after being pushed off it.</summary>
        public bool OutOfPlace => Current == State.Playing && _returning;

        void KeepPlace()
        {
            var off = transform.position - _playHome;
            off.y = 0f;
            float d = off.magnitude;
            if (!_returning)
            {
                if (d <= PushedOff) return;
                _returning = true;
                _returnSince = Time.time;
                _face = false; // turn to walk; faces the table again on arrival
                _agent.isStopped = false;
                _agent.SetDestination(_playHome);
                return;
            }
            bool stuck = Time.time - _returnSince > GiveUpReturn;
            if (d > BackHome && !stuck) return;
            _agent.ResetPath();
            if (stuck) _agent.Warp(_playHome); // blocked on the way back: don't leave the game hanging
            else { off = _playHome - transform.position; off.y = 0f; _agent.Move(off); } // the last few cm (stopping distance)
            _agent.isStopped = true;
            _returning = false;
            _face = true;
        }

        // ---------------------------------------------------------------- Table tennis strokes (ANIM-002)

        int _play = CharacterKit.Play; // the animation while Playing
        bool _varied, _smashes;        // picks a new stroke each time the swing is back in the ready pose
        // When the running clip is back in the ready pose. Counted from the hit: the animator's own clock can't be
        // trusted around cross-fades (it reports the old clip, and strokes drifted half a swing off).
        float _readyAt = float.MaxValue;

        /// <summary>True when this figure has the serve, ready and stroke animations.</summary>
        public bool HasStrokes => IsCharacter && HasState(CharacterKit.Serve) && HasState(CharacterKit.Ready)
                                  && HasState(CharacterKit.Backhand) && HasState(CharacterKit.Smash);

        public bool VariesStrokes => _varied;
        /// <summary>ANIM-005: the serve's own clip when this body has it (else the pendulum serve).</summary>
        /// <param name="from">PLAY-001: seconds into the serve to start at (skips the steps to the corner).</param>
        public void BeginServe(string serveId = null, float from = 0f)
        {
            _timedStroke = 0;
            if (from > 0f) _gesture = _gestureNext = 0; // still cheering or shaking their head: the serve comes first
            int own = CharacterKit.ServeState(serveId);
            _serveState = IsCharacter && HasState(own) ? own : CharacterKit.Serve;
            _play = _serveState; _varied = _timedOn = false;
            if (from > 0f) _restartAt = from;
        }
        int _serveState = CharacterKit.Serve;
        /// <summary>The serve being played is the high-toss serve (the game throws the ball higher).</summary>
        public bool HighToss => _serveState == CharacterKit.HighTossServe;
        public void BeginReady() { _play = CharacterKit.Ready; _varied = _timedOn = false; _timedStroke = 0; }

        /// <summary>From now on: mixed strokes. A server first finishes the serve; anyone else starts a stroke now.</summary>
        public void BeginStrokes(bool smashes)
        {
            _varied = true; _smashes = smashes; _timedOn = false;
            if (CharacterKit.IsServeState(_play)) _readyAt = Time.time + RallyModel.ServeSeconds - RallyModel.ServeHitAt;
            else { PickStroke(); _readyAt = float.MaxValue; }
        }

        void PickStroke()
        {
            if (_queued != 0) { _play = _queued; _queued = 0; return; } // TECH-002: the planned stroke
            if (Technique != null && HasState(CharacterKit.Ready)) { _play = CharacterKit.Ready; return; } // wait for the plan
            var s = RallyModel.Next(UnityEngine.Random.value, _smashes);
            _play = s == Stroke.Backhand ? CharacterKit.Backhand : s == Stroke.Smash ? CharacterKit.Smash : CharacterKit.Play;
        }

        bool IsStroke(int state) => CharacterKit.IsStrokeState(state);

        // ---------------------------------------------------------------- Fault pose (TECH-003)

        /// <summary>TECH-003: the technique fault this person shows while playing, and how strongly (0–1).</summary>
        public FaultLook ShownFault { get; private set; }
        public float ShownStrength { get; private set; }

        /// <summary>TECH-008: the fault pose also while standing (a coach turning the player's blade right).</summary>
        public bool FaultPoseStanding { get; set; }
        /// <summary>The middle of the bat's blade (world).</summary>
        public Vector3 BladePoint => BladeCentre();

        /// <summary>ANIM-007: pulls the left hand (IK) to <paramref name="target"/> by <paramref name="weight"/> (0 = the clip's own hand).</summary>
        public void ReachLeftHand(Vector3 target, float weight)
        {
            if (_anim == null) return;
            if (_reachL == null)
            {
                if (weight <= 0f) return;
                _reachL = _anim.gameObject.AddComponent<HandReach>();
                _reachL.anim = _anim; _reachL.goal = AvatarIKGoal.LeftHand;
            }
            _reachL.target = target; _reachL.weight = weight;
        }
        /// <summary>This figure has the animator state (a gesture clip).</summary>
        public bool CanPlay(int state) => IsCharacter && HasState(state);

        public void ShowFault(FaultLook look, float strength)
        {
            ShownFault = strength > 0.02f ? look : FaultLook.None;
            ShownStrength = Mathf.Clamp01(strength);
        }

        /// <summary>
        /// Bends the animated pose toward the fault, scaled by its strength: straight legs (hips lowered back onto the
        /// feet), an upright back, a square waist, a locked elbow, a turned blade, a hanging free arm. Only while playing
        /// and on screen; a few bone rotations.
        /// </summary>
        void ApplyFaultPose()
        {
            if (ShownFault == FaultLook.None || (Current != State.Playing && !FaultPoseStanding) || !IsCharacter || _body == null || !_body.isVisible) return;
            float s = ShownStrength;
            var up = transform.up; var right = transform.right;
            switch (ShownFault)
            {
                case FaultLook.Knees:
                {
                    var hips = _anim.GetBoneTransform(HumanBodyBones.Hips);
                    float lift = Straighten(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, 0.75f * s)
                               + Straighten(HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, 0.75f * s);
                    if (hips != null) hips.position += up * (lift * 0.5f); // the feet stay on the floor
                    break;
                }
                case FaultLook.Spine:
                case FaultLook.Recovery:
                    Turn(HumanBodyBones.Spine, right, -16f * s);
                    Turn(HumanBodyBones.Chest, right, -8f * s);
                    break;
                case FaultLook.Hips:
                {
                    // Square shoulders: undo the trunk's turn away from the table.
                    var l = _anim.GetBoneTransform(HumanBodyBones.LeftShoulder); var r = _anim.GetBoneTransform(HumanBodyBones.RightShoulder);
                    if (l == null || r == null) break;
                    var line = Vector3.ProjectOnPlane(r.position - l.position, up);
                    float yaw = Vector3.SignedAngle(right, line, up);
                    Turn(HumanBodyBones.Spine, up, -yaw * 0.8f * s);
                    break;
                }
                case FaultLook.Elbow:
                    Straighten(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, 0.8f * s);
                    break;
                case FaultLook.FaceClosed:
                case FaultLook.FaceOpen:
                {
                    var hand = _anim.GetBoneTransform(HumanBodyBones.RightHand); var fore = _anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
                    if (hand == null || fore == null) break;
                    var axis = (hand.position - fore.position).normalized;
                    hand.rotation = Quaternion.AngleAxis((ShownFault == FaultLook.FaceClosed ? 28f : -28f) * s, axis) * hand.rotation;
                    break;
                }
                case FaultLook.FreeArm:
                {
                    var arm = _anim.GetBoneTransform(HumanBodyBones.LeftUpperArm); var elbow = _anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                    if (arm == null || elbow == null) break;
                    var dir = elbow.position - arm.position;
                    arm.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(dir, -up), 0.8f * s) * arm.rotation;
                    break;
                }
            }
        }

        // ---------------------------------------------------------------- Fault hint (TECH-005b)

        /// <summary>
        /// TECH-005b: rings round the body area where the shown fault is, a label naming the area and, for a turned
        /// blade, an arrow from the racket showing where its face sends the ball (down: closed, up: open). Set by the director on the one player the
        /// manager can check (walk mode); a few sprites, only then.
        /// </summary>
        public bool FaultHintOn { get; set; }

        sealed class HintView
        {
            public GameObject root;
            public SpriteRenderer[] rings;
            public LineRenderer arrow;
            public TMPro.TextMeshPro label;
        }

        HintView _hint;
        static Sprite _ringSprite;
        static readonly Color HintColour = new Color(1f, 0.55f, 0.15f);
        /// <summary>Bat root (grip centre) to the blade's centre along the handle (ART-009 bat).</summary>
        const float BladeCentreFromGrip = 0.13f;
        /// <summary>The face arrow's tilt from level (down for a closed blade, up for an open one).</summary>
        const float FaceArrowDegrees = 40f;
        readonly Vector3[] _hintAt = new Vector3[2];
        readonly float[] _hintRadius = new float[2];

        void UpdateFaultHint()
        {
            bool on = FaultHintOn && ShownFault != FaultLook.None && gameObject.activeInHierarchy;
            if (!on) { if (_hint != null && _hint.root.activeSelf) _hint.root.SetActive(false); return; }
            if (_hint == null) _hint = MakeHint();
            if (!_hint.root.activeSelf) _hint.root.SetActive(true);
            var cam = Camera.main;
            int n = HintPoints();
            float pulse = 1f + 0.12f * Mathf.Sin(Time.unscaledTime * 6f);
            var toCam = cam != null ? cam.transform.position : transform.position + transform.forward * 3f;
            for (int i = 0; i < _hint.rings.Length; i++)
            {
                var r = _hint.rings[i];
                bool show = i < n;
                if (r.enabled != show) r.enabled = show;
                if (!show) continue;
                var at = _hintAt[i];
                // A little towards the camera, so the limb inside the ring doesn't hide it.
                r.transform.position = at + (toCam - at).normalized * 0.15f;
                if (cam != null) r.transform.rotation = cam.transform.rotation;
                r.transform.localScale = Vector3.one * (_hintRadius[i] * 2f * pulse);
            }
            // Where the blade sends the ball: down into the net (closed) or up and long (open). The live face normal
            // turns all through the stroke, so the arrow shows the result instead of a flickering direction.
            bool face = ShownFault == FaultLook.FaceClosed || ShownFault == FaultLook.FaceOpen;
            if (_hint.arrow.enabled != face) _hint.arrow.enabled = face;
            if (face)
            {
                var c = BladeCentre();
                float tilt = (ShownFault == FaultLook.FaceClosed ? -1f : 1f) * FaceArrowDegrees * Mathf.Deg2Rad;
                var dir = transform.forward * Mathf.Cos(tilt) + transform.up * Mathf.Sin(tilt);
                _hint.arrow.SetPosition(0, c);
                _hint.arrow.SetPosition(1, c + dir * 0.45f);
            }
            if (n > 0)
            {
                var right = cam != null ? cam.transform.right : transform.right;
                _hint.label.transform.position = _hintAt[0] + right * (_hintRadius[0] + 0.06f) + (toCam - _hintAt[0]).normalized * 0.15f;
                if (cam != null) _hint.label.transform.rotation = cam.transform.rotation;
            }
            _hint.label.text = TechniqueFaults.AreaLabel(TechniqueFaults.AreaOf(ShownFault));
        }

        /// <summary>Where the rings go for the shown fault (up to 2); fills <see cref="_hintAt"/> / <see cref="_hintRadius"/>.</summary>
        int HintPoints()
        {
            switch (ShownFault)
            {
                case FaultLook.FaceClosed: case FaultLook.FaceOpen: case FaultLook.Timing:
                    return Point(0, BladeCentre(), 0.17f);
                case FaultLook.Knees:
                    return Point(0, Bone(HumanBodyBones.LeftLowerLeg, 0.5f), 0.14f) + Point(1, Bone(HumanBodyBones.RightLowerLeg, 0.5f), 0.14f);
                case FaultLook.Recovery:
                    return Point(0, Bone(HumanBodyBones.LeftFoot, 0.08f), 0.15f) + Point(1, Bone(HumanBodyBones.RightFoot, 0.08f), 0.15f);
                case FaultLook.Spine:
                    return Point(0, Bone(HumanBodyBones.Chest, 1.25f), 0.3f);
                case FaultLook.Hips:
                    return Point(0, Bone(HumanBodyBones.Hips, 0.95f), 0.3f);
                case FaultLook.Elbow:
                    return Point(0, Bone(HumanBodyBones.RightLowerArm, 1.1f), 0.13f);
                case FaultLook.FreeArm:
                    return Point(0, Bone(HumanBodyBones.LeftLowerArm, 1.0f), 0.13f) + Point(1, Bone(HumanBodyBones.LeftHand, 0.85f), 0.12f);
                case FaultLook.Toss: case FaultLook.HiddenBall:
                    return Point(0, Bone(HumanBodyBones.LeftHand, 1.0f), 0.14f);
                default:
                    return 0;
            }

            int Point(int i, Vector3 at, float radius) { _hintAt[i] = at; _hintRadius[i] = radius; return 1; }
        }

        /// <summary>A bone's position, or a point at this height on a placeholder body.</summary>
        Vector3 Bone(HumanBodyBones bone, float fallbackHeight)
        {
            var b = IsCharacter ? _anim.GetBoneTransform(bone) : null;
            return b != null ? b.position : transform.position + transform.up * fallbackHeight;
        }

        Vector3 BladeCentre() => _bat.position + _bat.up * BladeCentreFromGrip;

        HintView MakeHint()
        {
            var root = new GameObject("FaultHint");
            root.transform.SetParent(transform, false);
            var view = new HintView { root = root, rings = new SpriteRenderer[2] };
            for (int i = 0; i < 2; i++)
            {
                var go = new GameObject("Ring" + i);
                go.transform.SetParent(root.transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = RingSprite();
                sr.color = HintColour;
                sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                view.rings[i] = sr;
            }
            var line = new GameObject("FaceArrow").AddComponent<LineRenderer>();
            line.transform.SetParent(root.transform, false);
            line.sharedMaterial = view.rings[0].sharedMaterial; // the sprite material: vertex colour, no shader lookup
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.widthCurve = new AnimationCurve(new Keyframe(0f, 0.04f), new Keyframe(0.72f, 0.04f), new Keyframe(0.73f, 0.09f), new Keyframe(1f, 0f));
            line.startColor = line.endColor = HintColour;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.numCapVertices = 0;
            line.enabled = false;
            view.arrow = line;
            var label = new GameObject("AreaLabel").AddComponent<TMPro.TextMeshPro>();
            label.transform.SetParent(root.transform, false);
            label.rectTransform.sizeDelta = new Vector2(1.4f, 0.3f);
            label.rectTransform.pivot = new Vector2(0f, 0.5f);
            label.alignment = TMPro.TextAlignmentOptions.MidlineLeft;
            label.fontSize = 1.3f; // about 0.12 m
            label.fontStyle = TMPro.FontStyles.Bold;
            label.color = HintColour;
            label.outlineWidth = 0.25f;
            label.outlineColor = new Color32(20, 24, 32, 255);
            var mr = label.GetComponent<MeshRenderer>();
            if (mr != null) mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            view.label = label;
            return view;
        }

        /// <summary>A soft ring, made once (64 px, 1 unit across).</summary>
        static Sprite RingSprite()
        {
            if (_ringSprite != null) return _ringSprite;
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "FaultHintRing", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / c; // 0 centre, 1 edge
                    float a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.86f) / 0.1f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return _ringSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        }

        /// <summary>Turns a bone about a world axis.</summary>
        void Turn(HumanBodyBones bone, Vector3 axis, float degrees)
        {
            var b = _anim.GetBoneTransform(bone);
            if (b != null) b.rotation = Quaternion.AngleAxis(degrees, axis) * b.rotation;
        }

        /// <summary>Straightens a joint (knee, elbow) by <paramref name="amount"/> (0–1); returns how much longer the limb got.</summary>
        float Straighten(HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones end, float amount)
        {
            var u = _anim.GetBoneTransform(upper); var l = _anim.GetBoneTransform(lower); var e = _anim.GetBoneTransform(end);
            if (u == null || l == null || e == null) return 0f;
            float before = Vector3.Distance(u.position, e.position);
            var straight = Quaternion.FromToRotation(e.position - l.position, l.position - u.position);
            l.rotation = Quaternion.Slerp(Quaternion.identity, straight, amount) * l.rotation;
            return Vector3.Distance(u.position, e.position) - before;
        }

        // ---------------------------------------------------------------- Planned strokes (TECH-002)

        /// <summary>TECH-002: the visit's training session at a table (set by the director; cleared on spawn).</summary>
        public TechniqueParticipant Technique;
        int _queued;

        /// <summary>The animator state for a stroke kind: its own ANIM-005 state when the controller has it, else the
        /// nearest existing clip (backhand kinds → Backhand, smash / lob → Smash, the rest → the forehand drive).</summary>
        public int StateFor(StrokeKind k)
        {
            int own = CharacterKit.StrokeState(k);
            if (!IsCharacter || HasState(own)) return own;
            if (k == StrokeKind.FhLob || k == StrokeKind.FhSmash) return HasState(CharacterKit.Smash) ? CharacterKit.Smash : CharacterKit.Play;
            return TechniqueCatalog.IsBackhand(k) && HasState(CharacterKit.Backhand) ? CharacterKit.Backhand : CharacterKit.Play;
        }

        /// <summary>The stroke this person plays next, from the planner: taken when the swing is back in the ready pose
        /// (or at once when they are already in the ready stance between points).</summary>
        public void QueueStroke(StrokeKind k)
        {
            _queued = StateFor(k);
            if (_varied && !IsStroke(_play) && !CharacterKit.IsServeState(_play)) { _play = _queued; _queued = 0; }
        }

        /// <summary>World point where the bat meets the ball in the current stroke.</summary>
        public Vector3 StrokeContact => transform.TransformPoint(Contact(IsStroke(_play) ? _play : CharacterKit.Play) + new Vector3(_side, 0f, -_back));
        /// <summary>World point where the bat will meet the ball in the queued (or current) stroke.</summary>
        public Vector3 NextContact => transform.TransformPoint(Contact(_queued != 0 ? _queued : IsStroke(_play) ? _play : CharacterKit.Play) + new Vector3(_side, 0f, -_back));
        /// <summary>World point where the bat meets the tossed ball.</summary>
        public Vector3 ServeContact => transform.TransformPoint(Contact(_serveState) + new Vector3(_side, 0f, -_back));

        static readonly Dictionary<(Avatar, int), Vector3> _contacts = new Dictionary<(Avatar, int), Vector3>();
        /// <summary>How far in front of (behind: negative) their place the hips are at a stroke's contact.</summary>
        static readonly Dictionary<(Avatar, int), float> _contactHips = new Dictionary<(Avatar, int), float>();

        static Vector3 DefaultContact(int state) =>
            CharacterKit.IsServeState(state) ? RallyModel.ServeContact : state == CharacterKit.Backhand ? RallyModel.Contact(Stroke.Backhand)
            : state == CharacterKit.Smash ? RallyModel.Contact(Stroke.Smash) : RallyModel.Contact(Stroke.Forehand);

        /// <summary>A stroke's contact from this body's root. Tall and short bodies differ by up to 30 cm, so each body type
        /// is posed once per stroke at its contact frame and the bat's blade measured.</summary>
        Vector3 Contact(int state)
        {
            if (!HasStrokes || _anim.avatar == null || !HasState(state)) return DefaultContact(state);
            if (_contacts.TryGetValue((_anim.avatar, state), out var known)) return known;
            Renderer blade = null;
            foreach (var r in _bat.GetComponentsInChildren<Renderer>()) if (blade == null || r.name.EndsWith("_Bat")) blade = r;
            if (blade == null) return DefaultContact(state);
            var now = _anim.GetCurrentAnimatorStateInfo(0);
            var culling = _anim.cullingMode;
            _anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _anim.Play(state, 0, CharacterKit.IsServeState(state) ? RallyModel.ServeHitAt / RallyModel.ServeSeconds : _kit.contactTime);
            _anim.Update(0f);
            var made = transform.InverseTransformPoint(blade.bounds.center) - _sideOffset - Vector3.forward * _lineShift;
            var hips = _anim.GetBoneTransform(HumanBodyBones.Hips);
            if (hips != null) _contactHips[(_anim.avatar, state)] = _visual.InverseTransformPoint(hips.position).z;
            _anim.Play(now.shortNameHash, 0, now.normalizedTime);
            _anim.Update(0f);
            _anim.cullingMode = culling;
            _contacts[(_anim.avatar, state)] = made;
            return made;
        }

        /// <summary>The open left palm (the ball rests here before a serve).</summary>
        public Vector3 LeftPalm
        {
            get
            {
                var hand = IsCharacter ? _anim.GetBoneTransform(HumanBodyBones.LeftMiddleProximal) : null;
                return hand != null ? hand.position + Vector3.up * 0.045f : transform.TransformPoint(RallyModel.ServeRelease);
            }
        }

        float _restartAt = -1f; // PLAY-001: the stroke starts (again) at this second of its clip

        /// <summary>Picks the next stroke when the running clip has come back to the ready pose.</summary>
        void NextStroke()
        {
            if (_timedStroke != 0 && Time.time >= _timedStart) // PLAY-001
            {
                _play = _timedStroke; _timedStroke = 0;
                _timedOffset += Time.time - _timedStart; // this frame is a little late: the bat still meets the ball on time
                _restartAt = _timedOffset;
                _timedOn = true;
                _readyAt = Time.time + RallyModel.StrokeSeconds - _timedOffset; // Swing sets it anew at the hit
                return;
            }
            if (_timedOn && !_varied && Time.time >= _readyAt - ReadyBlend) // KI-206: the clip loops: no second swing without a ball
            {
                _timedOn = false;
                _readyAt = float.MaxValue;
                if (IsStroke(_play) && HasState(CharacterKit.Ready)) _play = CharacterKit.Ready;
                return;
            }
            if (!_varied || Time.time < _readyAt) return;
            _readyAt = float.MaxValue; // until the next hit (the same stroke again just loops on)
            PickStroke();
        }

        public void Swing()
        {
            _swingUntil = Time.time + 0.28f;
            // The forehand loop matches the rally rhythm (1.6 s per own hit); re-sync it so contact lands on the hit.
            if (IsCharacter && Current == State.Playing && IsStroke(_animState))
            {
                // At the contact itself: the app's swing is fast there, and starting 0.03 early put the bat ~15 cm off.
                // TECH-003 late contact: the swing is still behind when the ball arrives (up to 0.12 s).
                float late = ShownFault == FaultLook.Timing ? 0.12f * ShownStrength / RallyModel.StrokeSeconds : 0f;
                _anim.CrossFade(_animState, 0.06f, 0, Mathf.Max(0f, _kit.contactTime - late));
                _readyAt = Time.time + (1f - _kit.contactTime) * RallyModel.StrokeSeconds;
            }
        }

        /// <summary>Coaches standing beside a table carry no bat.</summary>
        public void SetBatVisible(bool visible) => _bat.gameObject.SetActive(visible);
        public bool BatVisible => _bat != null && _bat.gameObject.activeSelf;

        /// <summary>
        /// SITE-001: gives the person a badminton racket for the neighbour hall: the ART-005 model when
        /// <paramref name="model"/> is set (made once, held at its grip end), otherwise the bat stretched into a racket
        /// shape. False restores the bat.
        /// </summary>
        public void UseRacket(bool racket, GameObject model = null)
        {
            var handle = _bat.Find("Handle");
            var head = _bat.Find("Bat");
            var made = _bat.Find("RacketModel");
            if (racket && model != null && made == null)
            {
                made = Instantiate(model, _bat, false).transform;
                made.name = "RacketModel";
                made.localPosition = new Vector3(0f, -0.06f, 0f); // the hand holds the grip a little above its end
            }
            bool useModel = racket && made != null;
            if (made != null) made.gameObject.SetActive(useModel);
            var realBat = _bat.Find("BatModel");
            if (realBat != null) realBat.gameObject.SetActive(!useModel);
            foreach (var part in new[] { handle, head })
                if (part != null && part.TryGetComponent<Renderer>(out var r)) r.enabled = !useModel;
            if (head == null || useModel) return;
            if (racket)
            {
                if (handle != null) { handle.localPosition = new Vector3(0f, 0.12f, 0f); handle.localScale = new Vector3(0.022f, 0.34f, 0.022f); }
                head.localPosition = new Vector3(0f, 0.42f, 0f);
                head.localScale = new Vector3(0.2f, 0.25f, 0.008f);
            }
            else
            {
                if (handle != null) { handle.localPosition = Vector3.zero; handle.localScale = new Vector3(0.028f, 0.1f, 0.024f); }
                head.localPosition = new Vector3(0f, 0.13f, 0f);
                head.localScale = new Vector3(0.15f, 0.16f, 0.012f);
            }
        }

        public void ShowMood(Sprite sprite, float seconds)
        {
            _bubble.sprite = sprite;
            _bubble.enabled = sprite != null;
            _bubbleUntil = Time.time + seconds;
        }

        /// <summary>
        /// Puts the agent back on the NavMesh if equipment placed or moved on top of it carved its spot away
        /// (otherwise every isStopped / SetDestination logs "can only be called on an active agent…").
        /// </summary>
        bool EnsureOnNavMesh()
        {
            if (!_agent.enabled) return false;
            if (_agent.isOnNavMesh) return true;
            if (!NavMesh.SamplePosition(transform.position, out var hit, 3f, NavMesh.AllAreas)) return false;
            _agent.Warp(hit.position);
            return _agent.isOnNavMesh;
        }

        public void SetSpeedFactor(float factor)
        {
            _speedFactor = Mathf.Max(0f, factor); // errands keep their clock while sitting (agent off)
            if (!_agent.enabled) return;
            _agent.speed = _baseSpeed * Mathf.Max(0.01f, factor);
            _agent.acceleration = 6f * Mathf.Max(1f, factor); // DR-062: faster walkers start and stop as briskly (same as before at 1×)
            bool paused = factor <= 0f;
            if ((Current == State.Walking || Current == State.Leaving) && EnsureOnNavMesh()) _agent.isStopped = paused;
        }

        /// <summary>CAM-002: shows the figure at <paramref name="at"/> for the player to walk (street clothes, no bat).</summary>
        public void BeginDriven(Vector3 at, float heading)
        {
            Spawn(at, false, null);
            Wear(Outfit.Street);
            _bat.gameObject.SetActive(false);
            _agent.updateRotation = false;
            if (_agent.isOnNavMesh) { _agent.ResetPath(); _agent.isStopped = true; }
            transform.rotation = Quaternion.Euler(0f, heading, 0f);
            _drivenVelocity = Vector3.zero;
            PlayerDriven = true;
            Current = State.Waiting;
        }

        /// <summary>
        /// CAM-002: walks <paramref name="velocity"/> (m/s, flat) for this frame, kept on the NavMesh (walls, rooms and
        /// equipment stop it), and turns towards where it walks. Call every frame, with zero to stand.
        /// </summary>
        /// <remarks>CAM-005: where <paramref name="mayCross"/> says so (the play area round a table, kept free of everyone
        /// else) the manager also walks off the NavMesh.</remarks>
        public void Drive(Vector3 velocity, float dt, System.Func<Vector3, bool> mayCross = null)
        {
            if (!PlayerDriven || dt <= 0f) return;
            if (_agent.enabled) _crossing = false;
            if (!_crossing && (!_agent.enabled || !_agent.isOnNavMesh)) { _drivenVelocity = Vector3.zero; return; }
            velocity.y = 0f;
            var before = transform.position;
            if (velocity.sqrMagnitude > 1e-6f)
            {
                var step = velocity * dt;
                if (!_crossing)
                {
                    _agent.Move(step);
                    var got = transform.position - before;
                    // Held back by the edge: straight on across a play area, if there is one.
                    if (mayCross != null && Vector3.Dot(got, step) < 0.9f * step.sqrMagnitude && mayCross(before + step))
                    {
                        _agent.enabled = false;
                        _crossing = true;
                        transform.position = before + step;
                    }
                }
                else CrossStep(before, step, mayCross);
            }
            var moved = transform.position - before;
            moved.y = 0f;
            _drivenVelocity = Vector3.Lerp(_drivenVelocity, moved / dt, 1f - Mathf.Exp(-15f * dt)); // smooth: no flicker at walls
            if (velocity.sqrMagnitude > 0.01f)
            {
                var want = Quaternion.LookRotation(velocity, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, want, 540f * dt);
            }
        }

        /// <summary>The manager stands off the walkable floor, inside a table's play area.</summary>
        public bool OffPath => _crossing;
        bool _crossing; // CAM-005: the manager is inside a table's play area, off the NavMesh
        static readonly float[] CrossTurns = { 0f, 25f, -25f, 50f, -50f, 75f, -75f };

        /// <summary>CAM-005: one step off the NavMesh; slides along what is solid, and is a normal walker again on the NavMesh.</summary>
        void CrossStep(Vector3 from, Vector3 step, System.Func<Vector3, bool> mayCross)
        {
            foreach (float turn in CrossTurns)
            {
                var to = from + Quaternion.Euler(0f, turn, 0f) * step * Mathf.Cos(turn * Mathf.Deg2Rad);
                if (NavMesh.SamplePosition(to, out var hit, 0.3f, NavMesh.AllAreas)
                    && new Vector2(hit.position.x - to.x, hit.position.z - to.z).sqrMagnitude < 0.02f * 0.02f)
                {
                    transform.position = to;
                    _crossing = false;
                    _agent.enabled = true;
                    _agent.Warp(hit.position);
                    if (_agent.isOnNavMesh) _agent.isStopped = true;
                    return;
                }
                if (mayCross == null || !mayCross(to)) continue;
                transform.position = to;
                return;
            }
        }

        /// <summary>
        /// CAM-003: the manager (or MAINT-001 a maintenance worker standing at an item) talks or works towards
        /// <paramref name="lookAt"/> for a while.
        /// </summary>
        public void TalkTowards(Vector3 lookAt, float seconds, bool work = false, bool kneel = false)
        {
            if (!PlayerDriven && Current != State.Waiting) return;
            _talkWork = work; // CAM-004: a repair uses the locker (hands busy) loop
            _talkKneel = work && kneel; // MAINT-004: low items are repaired kneeling
            var dir = lookAt - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.001f)
            {
                var look = Quaternion.LookRotation(dir, Vector3.up);
                if (PlayerDriven) transform.rotation = look;
                else { _faceRotation = look; _face = true; }
            }
            _talkUntil = Time.time + seconds;
        }

        /// <summary>MAINT-005: stepping in or out (see <see cref="StepTo"/>).</summary>
        public bool Stepping => _stepping;

        /// <summary>
        /// MAINT-005: walks a short way straight to <paramref name="at"/>, off the NavMesh (e.g. from the edge of a table's
        /// play area right up to the table), then faces <paramref name="lookAt"/>. <see cref="StepBack"/> returns.
        /// </summary>
        public void StepTo(Vector3 at, Vector3 lookAt)
        {
            if (PlayerDriven || Current != State.Waiting) return;
            if (_agent.enabled) { if (_agent.isOnNavMesh) _agent.isStopped = true; _agent.enabled = false; }
            _stepTarget = at;
            _stepLook = lookAt;
            _stepping = true;
            _stepRelease = false;
            _steppedIn = true;
        }

        /// <summary>MAINT-005: after <see cref="StepTo"/>: walks back to <paramref name="at"/> (on the NavMesh) and is a
        /// normal walker again. Nothing to do if the figure never stepped in.</summary>
        public void StepBack(Vector3 at)
        {
            if (!_steppedIn || Current != State.Waiting) return;
            _stepTarget = at;
            _stepping = true;
            _stepRelease = true;
        }

        bool StepUpdate()
        {
            var to = _stepTarget - transform.position;
            to.y = 0f;
            float step = StepSpeed * _speedFactor * Time.deltaTime;
            if (to.magnitude <= step + 0.005f)
            {
                transform.position = new Vector3(_stepTarget.x, transform.position.y, _stepTarget.z);
                _stepping = false;
                if (_stepRelease)
                {
                    _stepRelease = _steppedIn = false;
                    _agent.enabled = true;
                    _agent.Warp(transform.position);
                    if (_agent.isOnNavMesh) _agent.isStopped = true;
                }
                else
                {
                    var look = _stepLook - transform.position;
                    look.y = 0f;
                    if (look.sqrMagnitude > 0.001f) { _faceRotation = Quaternion.LookRotation(look, Vector3.up); _face = true; }
                }
                return false;
            }
            if (step <= 0f) return false; // paused
            transform.position += to.normalized * step;
            _faceRotation = Quaternion.LookRotation(to, Vector3.up);
            _face = true;
            return true;
        }

        // ---------------------------------------------------------------- TECH-013b: a walk away from the table and back

        readonly List<Vector3> _awayPath = new List<Vector3>(4);
        int _awayPhase, _awayIndex, _awayState; // phase: 0 none, 1 going, 2 doing the clip, 3 coming back
        float _awaySeconds, _awayUntil;
        Vector3 _awayHome, _awayLook, _awayHomeLook;
        const float AwaySpeed = 1.25f;

        /// <summary>TECH-013b: walking to (or back from) a match moment away from the playing spot, or doing it.</summary>
        public bool IsAway => _awayPhase != 0;

        /// <summary>
        /// TECH-013b: while playing (the manager included), walks straight along <paramref name="path"/> (off the NavMesh,
        /// at a walking pace), turns to <paramref name="lookAt"/>, plays <paramref name="state"/> for
        /// <paramref name="seconds"/>, walks the path back to where it started and faces <paramref name="homeLook"/>.
        /// </summary>
        public void GoAway(IList<Vector3> path, Vector3 lookAt, int state, float seconds, Vector3 homeLook)
        {
            if (path == null || path.Count == 0 || Current == State.Pooled) return;
            _awayPath.Clear();
            for (int i = 0; i < path.Count; i++) _awayPath.Add(path[i]);
            _awayHome = transform.position;
            _awayLook = lookAt; _awayHomeLook = homeLook;
            _awayState = state; _awaySeconds = seconds;
            _awayIndex = 0; _awayPhase = 1;
            _returning = false;
            if (_agent.enabled) { if (_agent.isOnNavMesh) { _agent.ResetPath(); _agent.isStopped = true; } _agent.enabled = false; }
        }

        /// <summary>MATCH-010: the talk ends in <paramref name="seconds"/> (or that long after they arrive); then they walk back.</summary>
        public void ReturnIn(float seconds)
        {
            if (_awayPhase == 1) _awaySeconds = seconds;
            else if (_awayPhase == 2) _awayUntil = Time.time + seconds;
        }

        /// <summary>TECH-013b: stops a walk away where the figure stands (back on the NavMesh; a player walks home from there).</summary>
        public void CancelAway()
        {
            if (_awayPhase == 0) return;
            _awayPhase = 0;
            Gesture(0, 0f);
            _agent.enabled = true;
            _agent.Warp(transform.position);
            if (_agent.isOnNavMesh) _agent.isStopped = true;
        }

        bool AwayUpdate()
        {
            if (_awayPhase == 2)
            {
                if (Time.time < _awayUntil) return false;
                _awayPhase = 3;
                _awayIndex = _awayPath.Count - 2; // back through the way points, then home
                return false;
            }
            var target = _awayPhase == 1 ? _awayPath[_awayIndex] : _awayIndex >= 0 ? _awayPath[_awayIndex] : _awayHome;
            var to = target - transform.position;
            to.y = 0f;
            float step = AwaySpeed * Time.deltaTime;
            if (to.magnitude > step + 0.005f)
            {
                if (step <= 0f) return false;
                transform.position += to.normalized * step;
                _faceRotation = Quaternion.LookRotation(to, Vector3.up);
                _face = true;
                return true;
            }
            transform.position = new Vector3(target.x, transform.position.y, target.z);
            if (_awayPhase == 1)
            {
                if (++_awayIndex < _awayPath.Count) return true;
                var look = _awayLook - transform.position; look.y = 0f;
                if (look.sqrMagnitude > 0.001f) _faceRotation = Quaternion.LookRotation(look, Vector3.up);
                _awayPhase = 2;
                _awayUntil = Time.time + _awaySeconds;
                Gesture(_awayState, _awaySeconds);
                return false;
            }
            if (--_awayIndex >= -1) return true;
            var home = _awayHomeLook - transform.position; home.y = 0f;
            if (home.sqrMagnitude > 0.001f) _faceRotation = Quaternion.LookRotation(home, Vector3.up);
            _face = true;
            _awayPhase = 0;
            _agent.enabled = true;
            _agent.Warp(transform.position);
            if (_agent.isOnNavMesh) _agent.isStopped = true;
            return false;
        }

        /// <summary>CAM-004: the manager (or a worker) stops talking / working (walked off, or done).</summary>
        public void StopActing() => _talkUntil = 0f;

        /// <summary>
        /// ANIM-006 / TECH-007: plays a gesture for <paramref name="seconds"/>, then <paramref name="next"/> (0: none),
        /// over standing, talking or a paused game (not while walking). Missing states are skipped. 0 stops gesturing.
        /// </summary>
        public void Gesture(int state, float seconds, int next = 0, float nextSeconds = 0f)
        {
            bool first = state != 0 && IsCharacter && HasState(state);
            bool second = next != 0 && IsCharacter && HasState(next);
            if (!first && second) { state = next; seconds = nextSeconds; first = true; second = false; }
            _gesture = first ? state : 0;
            _gestureUntil = first ? Time.time + seconds : 0f;
            _gestureNext = second ? next : 0;
            _gestureNextSeconds = nextSeconds;
        }

        /// <summary>TECH-013: a gesture (or its follow-up) is still playing.</summary>
        public bool InGesture => _gesture != 0 && (Time.time < _gestureUntil || _gestureNext != 0);

        /// <summary>TECH-013: the centre of the left fist (where a held ball sits).</summary>
        public Vector3 LeftFist => IsCharacter && FistGrip(false, out var c, out _) ? c : transform.position + Vector3.up;

        bool Gesturing()
        {
            if (_gesture == 0) return false;
            if (Time.time < _gestureUntil) return true;
            if (_gestureNext == 0) { _gesture = 0; return false; }
            _gesture = _gestureNext; _gestureNext = 0;
            _gestureUntil = Time.time + _gestureNextSeconds;
            _animState = -2; // the same state again still restarts
            return true;
        }

        /// <summary>CAM-003: turns to look at <paramref name="point"/> when standing about (not walking, sitting or playing).</summary>
        public void TurnToFace(Vector3 point)
        {
            if (Current != State.Waiting || PlayerDriven) return;
            if (_agent.enabled && _agent.isOnNavMesh && !_agent.isStopped && _agent.velocity.sqrMagnitude > 0.04f) return;
            var dir = point - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.001f) { _faceRotation = Quaternion.LookRotation(dir, Vector3.up); _face = true; }
        }

        /// <summary>TECH-006: the manager stops playing and walks on (no bat, no stroke waiting, turns by walking again).</summary>
        public void ResumeDriven()
        {
            if (!PlayerDriven) return;
            _bat.gameObject.SetActive(false);
            _face = false;
            _queued = 0; _varied = false; _play = CharacterKit.Play;
            _returning = false;
            _timedStroke = 0; NoSideStep(); // PLAY-001
            CancelAway(); // TECH-013b
            if (_agent.enabled && _agent.isOnNavMesh) { _agent.ResetPath(); _agent.isStopped = true; }
            _drivenVelocity = Vector3.zero;
            Current = State.Waiting;
        }

        /// <summary>
        /// CAM-006: you use a place of the club (a seat, a machine, a shower) like a member does, from where you stand beside
        /// it, until <see cref="EndDrivenUse"/>.
        /// </summary>
        public bool BeginDrivenUse(Errand errand)
        {
            if (!PlayerDriven || errand == null || OnErrand || Current != State.Waiting) return false;
            _crossing = false;
            _drivenVelocity = Vector3.zero;
            _talkUntil = 0f;
            Gesture(0, 0f);
            errand.seconds = 1e9f;
            _hasNext = false;
            _errand = errand;
            ArrivedAtErrand(this);
            return OnErrand;
        }

        /// <summary>CAM-006: gets up (off the machine, out of the shower) and stands beside the place again.</summary>
        public void EndDrivenUse()
        {
            if (!PlayerDriven || !OnErrand) return;
            var beside = _errand.approach;
            bool away = !_agent.enabled && !_actClip; // with a clip, EndActivity steps back by itself
            var wasAt = transform.position;
            if (away)
            {
                transform.position = beside;
                GlideFrom(wasAt, transform.rotation);
            }
            FinishErrand();
            if (_agent.enabled && _agent.isOnNavMesh) { _agent.ResetPath(); _agent.isStopped = true; }
            _drivenVelocity = Vector3.zero;
        }

        /// <summary>CAM-002: the player let go of the figure: it goes back into the pool.</summary>
        public void EndDriven()
        {
            if (!PlayerDriven) return;
            PlayerDriven = false;
            _drivenVelocity = Vector3.zero;
            _agent.updateRotation = true;
            Despawn();
        }

        public void Despawn()
        {
            if (Current == State.Leaving && Heard && !Outside) ClubAudio.Play(Sfx.DoorClose, transform.position);
            EndOutside();
            CancelErrand();
            _onArrived = null;
            _stepping = _stepRelease = _steppedIn = false;
            _visual.localScale = Vector3.one;
            NoSideStep(); // PLAY-001
            PlaceFigure(Vector3.zero);
            _bubble.enabled = false;
            if (_agent.enabled && _agent.isOnNavMesh) _agent.isStopped = true;
            gameObject.SetActive(false);
            Current = State.Pooled;
        }

        // ---------------------------------------------------------------- Frame

        void Update()
        {
            float t = Time.time;
            bool onMesh = _agent.enabled && _agent.isOnNavMesh;
            bool moving = PlayerDriven ? (onMesh || _crossing) && _drivenVelocity.sqrMagnitude > 0.04f
                : onMesh && !_agent.isStopped && _agent.velocity.sqrMagnitude > 0.04f;
            if (_stepping) moving = StepUpdate();
            if (_awayPhase != 0) { moving = AwayUpdate(); onMesh = false; } // TECH-013b
            if (_outPath != null) moving = OutsideUpdate(); // LIFE-001
            if (_agent.enabled)
            {
                int pri = Current == State.Playing ? PlayingPriority : _basePriority;
                if (_agent.avoidancePriority != pri) _agent.avoidancePriority = pri;
            }
            if (Current == State.Playing && onMesh && !PlayerDriven) KeepPlace();
            else if (onMesh && !PlayerDriven && !_stepping) Unstick(t); // KI-118
            if (onMesh)
            {
                // KI-178: whoever stands doesn't dodge (they slid up to 2 m aside with still legs); walkers go round them.
                bool stands = !PlayerDriven && _agent.isStopped && Current != State.Walking && Current != State.Leaving;
                // KI-194: the manager neither: pressed against someone standing close, they were held there for good.
                var avoid = _ghost || stands || PlayerDriven ? ObstacleAvoidanceType.NoObstacleAvoidance : ObstacleAvoidanceType.LowQualityObstacleAvoidance;
                if (_agent.obstacleAvoidanceType != avoid) _agent.obstacleAvoidanceType = avoid;
            }
            StepAside(Time.deltaTime); // PLAY-001
            if (_glideLeft > 0f) { _glideLeft -= Time.deltaTime; ShowGlide(); }
            if (IsCharacter) Animate(onMesh, moving);
            else if (Current != State.Sitting)
            {
                float bob = moving ? Mathf.Abs(Mathf.Sin((t + _bobPhase) * 9f)) * 0.06f : 0f;
                PlaceFigure(new Vector3(0, bob, 0));
            }
            if (moving)
            {
                // AUD-001: a step every ~0.68 m of walking (ClubAudio skips the ones too far from the camera).
                if (t >= _stepAt)
                {
                    if (_stepAt > 0f && (Heard || PlayerDriven)) ClubAudio.Play(Sfx.Step, transform.position);
                    _stepAt = t + Mathf.Clamp(0.68f / Mathf.Max(0.3f, WalkingSpeed), 0.2f, 1f);
                }
            }
            else _stepAt = 0f;
            if (_face) transform.rotation = Quaternion.Slerp(transform.rotation, _faceRotation, 10f * Time.deltaTime);

            // Bat (capsule only): idle low, quick forward swing when hitting. The character swings in its animation.
            if (!IsCharacter)
            {
                float swing = t < _swingUntil ? Mathf.Sin((1f - (_swingUntil - t) / 0.28f) * Mathf.PI) : 0f;
                _bat.localRotation = Quaternion.Euler(-20f + swing * -70f, swing * 40f, 0f);
            }

            if (_bubble.enabled && t > _bubbleUntil) _bubble.enabled = false;

            if (_errandPhase == ErrandPhase.Doing)
            {
                _errandLeft -= Time.deltaTime * _speedFactor;
                if (_errandLeft <= 0f) FinishErrand();
                else if (!_errandDressed && _errand.changeTo.HasValue && _errandLeft <= _errand.seconds * 0.5f)
                {
                    _errandDressed = true; // halfway through: changed
                    Wear(_errand.changeTo.Value);
                }
            }
            else if (_errandPhase == ErrandPhase.Going && t - _errandSince > ErrandGiveUpSeconds) FinishErrand(); // couldn't get there

            // Leaving people only need to reach the doorway (several aim at the same point and would jostle forever).
            float arriveWithin = Current == State.Leaving ? 0.8f : Mathf.Max(0.12f, _agent.stoppingDistance);
            if ((Current == State.Walking || Current == State.Leaving) && onMesh && !_agent.pathPending
                && (_agent.remainingDistance <= arriveWithin && ReallyThere(arriveWithin, t) || NearButHeldUp(arriveWithin + NearEnough)))
            {
                var cb = _onArrived;
                _onArrived = null;
                Current = Current == State.Leaving ? State.Leaving : State.Waiting;
                cb?.Invoke(this);
            }
        }

        /// <summary>Picks the animation from what the person is doing; cross-fades only on change.</summary>
        void Animate(bool onMesh, bool moving)
        {
            int want;
            if (Current == State.Playing) NextStroke();
            if (_actClip && _errandPhase == ErrandPhase.Doing) want = _act.state; // ANIM-003 room activity
            else if (_errandPhase == ErrandPhase.Doing && _errand.changing && HasState(_errand.sit ? CharacterKit.ChangeShoes : CharacterKit.Locker))
                want = _errand.sit ? CharacterKit.ChangeShoes : CharacterKit.Locker; // changing room (ANIM-001)
            else if (WalksOver) want = CharacterKit.Walk; // KI-178: up the stand to the seat
            else if (Current == State.Sitting) want = Time.time < _reactUntil && HasState(_react) ? _react : CharacterKit.Sit; // MATCH-001 clap / cheer
            else if (!moving && Gesturing()) want = _gesture; // TECH-007
            else if (Current == State.Playing && !_returning && !(moving && _awayPhase != 0)) want = _bat.gameObject.activeSelf ? _play : CharacterKit.Talk;
            else if (moving) want = CharacterKit.Walk;
            else if (Time.time < _talkUntil && _talkKneel && HasState(CharacterKit.Fix)) want = CharacterKit.Fix; // MAINT-004 kneeling repair
            else if (Time.time < _talkUntil && _talkWork && HasState(CharacterKit.Locker)) want = CharacterKit.Locker; // CAM-004 / MAINT-001 repair
            else if (Time.time < _talkUntil && HasState(CharacterKit.Talk)) want = CharacterKit.Talk; // CAM-003
            else want = CharacterKit.Idle;
            SitOnTheSeat(want == CharacterKit.Sit);
            if (want == CharacterKit.Walk)
                _anim.SetFloat(CharacterKit.WalkSpeed, Mathf.Clamp(WalkingSpeed / _kit.walkClipSpeed, 0.3f, 2f));
            if (_restartAt >= 0f)
            {
                float at = _restartAt; _restartAt = -1f;
                if (Current == State.Playing && want == _play) { _anim.CrossFadeInFixedTime(want, CharacterKit.IsServeState(want) ? 0.25f : 0.1f, 0, at); _animState = want; return; }
            }
            if (want == _animState) return;
            // a fresh figure snaps into its pose; changes blend
            if (_animState == -1) _anim.Play(want, 0, UnityEngine.Random.value);
            // Between strokes both clips are in the same ready pose: a short blend, from the start of the clip.
            else if (Current == State.Playing && (IsStroke(want) || CharacterKit.IsServeState(want))) _anim.CrossFadeInFixedTime(want, 0.08f, 0, 0f);
            else if (want == _gesture) _anim.CrossFadeInFixedTime(want, 0.25f, 0, 0f); // a gesture always from its start
            else _anim.CrossFade(want, want == CharacterKit.Walk || _animState == CharacterKit.Walk ? 0.15f : 0.25f);
            _animState = want;
        }


        /// <summary>
        /// KI-078: a shakehand grip. The frame comes from the character's own hand bones: the handle lies diagonally
        /// across the palm (butt at the heel on the little-finger side), the blade comes out past the thumb–index web,
        /// the forehand (red, +Z) face is on the palm side. The fingers get a fixed curled pose, made once from the
        /// bind pose and set after the animation each frame (idempotent, so culled animators don't accumulate it).
        /// </summary>
        internal sealed class Grip
        {
            /// <summary>Handle angle from the finger direction towards the index side, degrees.</summary>
            const float HandleAngle = 50f;
            /// <summary>Hand bone to the handle's centre line, along the palm normal (palm flesh + half the handle).</summary>
            const float PalmOffset = 0.026f;
            /// <summary>Bat root (grip centre) to the top of the handle, where the blade starts (ART-009 model).</summary>
            const float GripToHandleTop = 0.05f;
            /// <summary>Handle moved towards the knuckles so the fingers close on it and only its butt shows at the heel.</summary>
            const float TowardsKnuckles = 0.025f;
            /// <summary>Half the blade's thickness (ART-009: 10 mm with rubbers) and a finger's radius, metres.</summary>
            const float BladeHalfThickness = 0.005f, FingerRadius = 0.008f;
            /// <summary>Distal bone length estimated as this fraction of the intermediate one (no tip bone in the rig).</summary>
            const float TipFactor = 0.8f;

            Transform[] _bones;
            Quaternion[] _curled, _loose;

            public static Grip Make(Animator anim, Transform hand, Transform pivot)
            {
                Transform B(HumanBodyBones b) => anim.GetBoneTransform(b);
                var index = B(HumanBodyBones.RightIndexProximal);
                var middle = B(HumanBodyBones.RightMiddleProximal);
                var little = B(HumanBodyBones.RightLittleProximal);
                if (little == null) little = B(HumanBodyBones.RightRingProximal);
                var thumb = B(HumanBodyBones.RightThumbProximal);
                if (index == null || middle == null || little == null || thumb == null)
                {
                    pivot.localPosition = new Vector3(0f, 0.06f, 0f); // no finger bones: the old flat hold
                    return null;
                }
                Vector3 L(Transform t) => hand.InverseTransformPoint(t.position);
                Vector3 fingers = L(middle).normalized;                                   // wrist → knuckles
                Vector3 across = Vector3.ProjectOnPlane(L(index) - L(little), fingers).normalized; // little → index side
                Vector3 palm = Vector3.Cross(fingers, across).normalized;
                var thumbTip = B(HumanBodyBones.RightThumbDistal);
                if (thumbTip == null) thumbTip = thumb;
                if (Vector3.Dot(palm, L(thumbTip)) < 0f) palm = -palm;                    // the thumb closes on the palm side

                float a = HandleAngle * Mathf.Deg2Rad;
                Vector3 handle = (Mathf.Cos(a) * fingers + Mathf.Sin(a) * across).normalized;
                Vector3 web = (L(thumb) + L(index)) * 0.5f + palm * PalmOffset;
                pivot.localPosition = web - handle * GripToHandleTop + fingers * TowardsKnuckles;
                pivot.localRotation = Quaternion.LookRotation(palm, handle);

                // Middle, ring and little fingers curl about the little-finger axis round the handle (tips towards the
                // palm; proximal → distal, children follow). Index and thumb are laid flat on the blade's two faces:
                // index along the back (black), thumb on the front (red) — never through it (KI-079).
                var g = new Grip();
                var bones = new System.Collections.Generic.List<Transform>();
                var angles = new System.Collections.Generic.List<float>();
                Transform[] Chain(HumanBodyBones p, HumanBodyBones i, HumanBodyBones d)
                {
                    var list = new System.Collections.Generic.List<Transform>(3);
                    foreach (var b in new[] { p, i, d }) { var t = B(b); if (t != null) list.Add(t); }
                    return list.ToArray();
                }
                void Curl(Transform[] chain, float ap, float ai, float ad)
                {
                    var deg = new[] { ap, ai, ad };
                    for (int k = 0; k < chain.Length; k++) { bones.Add(chain[k]); angles.Add(deg[Mathf.Min(k, 2)]); }
                }
                Curl(Chain(HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal), 70f, 85f, 50f);
                Curl(Chain(HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate, HumanBodyBones.RightRingDistal), 72f, 85f, 50f);
                Curl(Chain(HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal), 75f, 85f, 50f);
                var indexChain = Chain(HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightIndexDistal);
                var thumbChain = Chain(HumanBodyBones.RightThumbProximal, HumanBodyBones.RightThumbIntermediate, HumanBodyBones.RightThumbDistal);
                Curl(indexChain, 0f, 0f, 0f); // posed by LayOnFace below
                Curl(thumbChain, 0f, 0f, 0f);

                g._bones = bones.ToArray();
                g._curled = new Quaternion[bones.Count];
                var before = new Quaternion[bones.Count];
                for (int k = 0; k < bones.Count; k++) before[k] = bones[k].localRotation;
                Vector3 axis = hand.TransformDirection(-across);
                // KI-213: the empty hand hanging down: every finger a little bent, more towards the little finger; the thumb as built.
                g._loose = new Quaternion[bones.Count];
                foreach (var (proximal, deg) in new[] { (index, 14f), (middle, 20f), (B(HumanBodyBones.RightRingProximal), 25f), (little, 29f) })
                    for (int k = 0; k < bones.Count; k++)
                        if (proximal != null && bones[k].IsChildOf(proximal)) bones[k].rotation = Quaternion.AngleAxis(bones[k] == proximal ? deg : deg * 1.2f, axis) * bones[k].rotation;
                for (int k = 0; k < bones.Count; k++) g._loose[k] = bones[k].localRotation;
                for (int k = 0; k < bones.Count; k++) bones[k].localRotation = before[k];
                for (int k = 0; k < bones.Count; k++)
                    if (angles[k] != 0f) bones[k].rotation = Quaternion.AngleAxis(angles[k], axis) * bones[k].rotation;
                const float OnFace = BladeHalfThickness + FingerRadius;
                LayOnFace(indexChain, pivot, -OnFace);
                LayOnFace(thumbChain, pivot, OnFace);
                for (int k = 0; k < bones.Count; k++) g._curled[k] = bones[k].localRotation;
                for (int k = 0; k < bones.Count; k++) bones[k].localRotation = before[k];
                return g;
            }

            /// <summary>
            /// Turns each joint of <paramref name="chain"/> (proximal → distal) so the next joint — for the last bone, its
            /// estimated tip — lies at <paramref name="z"/> along the blade normal (pivot +Z, the red face): the finger
            /// rests on that face instead of passing through the blade.
            /// </summary>
            static void LayOnFace(Transform[] chain, Transform pivot, float z)
            {
                float Z(Vector3 p) => Vector3.Dot(p - pivot.position, pivot.forward);
                for (int k = 0; k < chain.Length; k++)
                {
                    var bone = chain[k];
                    Vector3 next;
                    if (k + 1 < chain.Length) next = chain[k + 1].position;
                    else if (k > 0) next = bone.position + (bone.position - chain[k - 1].position) * TipFactor;
                    else break;
                    Vector3 v = next - bone.position;
                    float len = v.magnitude;
                    Vector3 turnAxis = Vector3.Cross(v, pivot.forward);
                    if (len < 1e-4f || turnAxis.sqrMagnitude < 1e-10f) continue;
                    float bz = Z(bone.position);
                    float want = Mathf.Asin(Mathf.Clamp((z - bz) / len, -1f, 1f));
                    float now = Mathf.Asin(Mathf.Clamp((Z(next) - bz) / len, -1f, 1f));
                    float deg = (want - now) * Mathf.Rad2Deg;
                    var q1 = Quaternion.AngleAxis(deg, turnAxis);
                    var q2 = Quaternion.AngleAxis(-deg, turnAxis);
                    var q = Mathf.Abs(Z(bone.position + q1 * v) - z) <= Mathf.Abs(Z(bone.position + q2 * v) - z) ? q1 : q2;
                    bone.rotation = q * bone.rotation;
                }
            }

            public void Apply()
            {
                for (int k = 0; k < _bones.Length; k++) _bones[k].localRotation = _curled[k];
            }

            public void Loosen(float weight)
            {
                for (int k = 0; k < _bones.Length; k++) _bones[k].localRotation = Quaternion.Slerp(_bones[k].localRotation, _loose[k], weight);
            }
        }

        bool HasState(int hash) => _anim.HasState(0, hash);

        // ---------------------------------------------------------------- Room activities (ANIM-003, ART-014, AUD-005)

        /// <summary>
        /// Where the activity clip is (0–1 through its cycle), or −1 when it isn't playing (blending in, a capsule body,
        /// no activity). Machines follow it.
        /// </summary>
        public float ActivityPhase
        {
            get
            {
                if (!_actClip || _anim == null) return -1f;
                var st = _anim.GetCurrentAnimatorStateInfo(0);
                return st.shortNameHash == _act.state ? Mathf.Repeat(st.normalizedTime, 1f) : -1f;
            }
        }

        /// <summary>The activity the person is busy with (null = none). For checks.</summary>
        public Activity CurrentActivity => _errandPhase == ErrandPhase.Doing ? _act : null;

        /// <summary>True if the activity is shown with its own clip (else the person just sits / stands there).</summary>
        bool StartActivity(Activity a)
        {
            _act = a;
            _actLastPhase = -1f;
            _actHeard = Heard;
            if (a.arrive.HasValue && Heard) ClubAudio.Play(a.arrive.Value, transform.position + Vector3.up);
            _actClip = a.state != 0 && IsCharacter && HasState(a.state);
            if (!_actClip) return false;
            _agent.enabled = false; // like sitting: off the NavMesh so others pass; GetUp puts the agent back
            _face = false;
            var (wasAt, wasTurned) = (transform.position, transform.rotation);
            transform.SetPositionAndRotation(a.pos, a.rot);
            GlideFrom(wasAt, wasTurned);
            PlaceFigure(Vector3.zero);
            _visual.localScale = Vector3.one;
            _batBeforeActivity = _bat.gameObject.activeSelf; // hands are busy
            _bat.gameObject.SetActive(false);
            if (a.machine != null) a.machine.Use(this);
            if (a.prop == HeldProp.Cup)
            {
                _propR = Prop("Cup");
                if (_reach == null) { _reach = _anim.gameObject.AddComponent<HandReach>(); _reach.anim = _anim; }
                _reach.weight = 0f;
                _cupGrip = Vector3.zero;
            }
            else if (a.prop == HeldProp.Dumbbells) { _propR = Prop("Dumbbell"); _propL = Prop("Dumbbell"); }
            else if (a.prop == HeldProp.ServeCup) _propR = Prop("Cup"); // CHAR-008: café staff serve a cup
            else if (a.prop == HeldProp.Newspaper) _propR = Prop("Newspaper"); // STAFF-003: staff read between customers
            else if (a.prop == HeldProp.Mop) // CHAR-008 / SYS-002 cleaner: a holder, so the model keeps its import rotation
            {
                var model = Prop("Mop");
                if (model != null)
                {
                    _propR = new GameObject("MopHolder").transform;
                    _propR.SetParent(transform, false);
                    model.SetParent(_propR, false);
                }
            }
            Current = State.Waiting;
            return true;
        }

        void EndActivity()
        {
            if (_act == null) return;
            if (_act.machine != null) _act.machine.Release(this);
            ClubAudio.Loop(ref _actLoop, Sfx.Shower, Vector3.zero, false);
            if (_propR != null) Destroy(_propR.gameObject);
            if (_propL != null) Destroy(_propL.gameObject);
            _propR = _propL = null;
            if (_reach != null) _reach.weight = 0f;
            if (_actClip)
            {
                _bat.gameObject.SetActive(_batBeforeActivity);
                // Step off where they came from (the use point is inside the machine's footprint).
                if (_errand != null)
                {
                    var wasAt = transform.position;
                    transform.position = _errand.approach;
                    GlideFrom(wasAt, transform.rotation);
                }
            }
            _act = null;
            _actClip = false;
        }

        void UpdateActivity()
        {
            bool heard = Heard;
            var at = transform.position + Vector3.up;
            if (_act.loop.HasValue) ClubAudio.Loop(ref _actLoop, _act.loop.Value, at, heard);
            // Tapped while already busy: play the arrive sound now (the café's coffee machine), not only on arrival.
            if (heard && !_actHeard && _act.arrive.HasValue) ClubAudio.Play(_act.arrive.Value, at);
            _actHeard = heard;
            float ph = ActivityPhase;
            bool cup = _act.prop == HeldProp.Cup;
            if (ph >= 0f)
            {
                if (_act.cycle.HasValue && heard && _actLastPhase >= 0f
                    && (Crossed(_actLastPhase, ph, _act.cycleAt) || cup && Crossed(_actLastPhase, ph, RoomActivities.CupFrom)))
                    ClubAudio.Play(_act.cycle.Value, at); // the cup clinks when picked up and when put down
                _actLastPhase = ph;
            }
            if (_propR == null || _anim == null) return;
            if (cup)
            {
                var rest = transform.TransformPoint(RoomActivities.CupOnTable);
                var hand = _anim.GetBoneTransform(HumanBodyBones.RightHand);
                bool gripped = FistGrip(true, out var g, out _);
                if (gripped && hand != null) _cupGrip = g - hand.position; // wrist → fist centre, for the reach
                bool inHand = gripped && ph >= RoomActivities.CupFrom && ph <= RoomActivities.CupTo;
                var flat = transform.forward; flat.y = 0f;
                if (flat.sqrMagnitude < 0.001f) flat = Vector3.forward;
                var upright = Quaternion.LookRotation(flat, Vector3.up);
                // Sip: the top tips towards the mouth and back.
                float sip = ph < 0f ? 0f : Mathf.Sin(Mathf.InverseLerp(RoomActivities.SipFrom, RoomActivities.SipTo, ph) * Mathf.PI);
                var tilt = Quaternion.AngleAxis(-RoomActivities.SipTilt * sip, Vector3.Cross(Vector3.up, flat).normalized);
                _propR.SetPositionAndRotation(inHand ? g : rest, tilt * upright);
                if (_reach != null)
                {
                    _reach.weight = RoomActivities.ReachWeight(ph);
                    _reach.target = rest - _cupGrip;
                }
                return;
            }
            if (_act.prop == HeldProp.Mop) { PlaceMop(_propR); return; }
            if (_act.prop == HeldProp.ServeCup) { PlaceServedCup(_propR, ph); return; }
            if (_act.prop == HeldProp.Newspaper) { PlaceNewspaper(_propR); return; }
            PlaceDumbbell(_propR, true);
            if (_propL != null) PlaceDumbbell(_propL, false);
        }

        /// <summary>
        /// CHAR-008: café staff (TT_Staff_CafeServe) take a cup from the counter, set it down nearer the customer, and the
        /// customer takes it. Not playing yet (blending in): it waits on the counter.
        /// </summary>
        void PlaceServedCup(Transform cup, float ph)
        {
            bool taken = ph >= RoomActivities.ServeTaken;
            if (cup.gameObject.activeSelf == taken) cup.gameObject.SetActive(!taken);
            if (taken) return;
            var flat = transform.forward; flat.y = 0f;
            var upright = Quaternion.LookRotation(flat.sqrMagnitude > 1e-4f ? flat : Vector3.forward, Vector3.up);
            var g = Vector3.zero;
            bool inHand = ph >= RoomActivities.ServePickUp && ph < RoomActivities.ServeSetDown && FistGrip(true, out g, out _);
            if (inHand) { cup.SetPositionAndRotation(g, upright); return; }
            var rest = transform.TransformPoint(ph >= RoomActivities.ServeSetDown ? RoomActivities.ServeCupTo : RoomActivities.ServeCupFrom);
            cup.SetPositionAndRotation(rest, upright);
        }

        /// <summary>CHAR-008: the mop's pivot (its upper grip) to the pad's centre, metres; +Y runs up the shaft, the pad's long side is X.</summary>
        const float MopGripToPad = 0.96f;
        /// <summary>CHAR-008 clip: the pad is about this far in front of the right grip (0.79 − 0.32 m).</summary>
        const float MopPadAhead = 0.47f;

        /// <summary>
        /// CHAR-008 / SYS-002: the pad sits on the floor ahead of the hands (towards the left fist), the shaft runs from it
        /// through the right fist and slides in the hands as needed, so it fits every body even where the retargeted arms
        /// differ from the clip's rig. The pad's long side lies across the cleaner's front.
        /// </summary>
        void PlaceMop(Transform mop)
        {
            if (!FistGrip(true, out var top, out _)) return;
            var toward = FistGrip(false, out var low, out _) ? low - top : transform.forward;
            toward.y = 0f;
            if (toward.sqrMagnitude < 1e-4f) toward = transform.forward;
            toward.Normalize();
            var pad = top + toward * MopPadAhead;
            pad.y = transform.position.y + 0.03f;
            var up = top - pad;
            if (up.sqrMagnitude < 1e-4f) return;
            up.Normalize();
            var face = Vector3.ProjectOnPlane(transform.forward, up);
            if (face.sqrMagnitude < 1e-4f) face = Vector3.ProjectOnPlane(transform.right, up);
            mop.SetPositionAndRotation(pad + up * MopGripToPad, Quaternion.LookRotation(face.normalized, up));
        }

        /// <summary>
        /// STAFF-003 (TT_Staff_SitRead): the open paper hangs between both fists, its pages (model +Z, the Blender −Y front)
        /// facing the reader, its fold (model +Y) up, so it follows the page turn.
        /// </summary>
        void PlaceNewspaper(Transform paper)
        {
            if (!FistGrip(true, out var r, out _) || !FistGrip(false, out var l, out _)) return;
            var across = r - l;
            if (across.sqrMagnitude < 1e-4f) across = transform.right;
            var toReader = Vector3.Cross(across.normalized, Vector3.up); // the right fist is on the reader's right: towards them
            if (Vector3.Dot(toReader, transform.forward) > 0f) toReader = -toReader;
            var mid = (r + l) * 0.5f - Vector3.up * NewspaperHang - toReader * NewspaperOut; // held from behind
            paper.SetPositionAndRotation(mid, Quaternion.LookRotation(toReader, Vector3.up));
        }

        /// <summary>STAFF-003 newspaper: its top edge (held) to its pivot at the bottom, metres (ART-024 model 0.40 m tall).</summary>
        const float NewspaperHang = 0.30f;
        /// <summary>STAFF-003: the paper just beyond the fists (away from the reader), so the hands hold it from behind.</summary>
        const float NewspaperOut = 0.05f;

        void PlaceDumbbell(Transform prop, bool right)
        {
            if (!FistGrip(right, out var at, out var across)) return;
            var hand = _anim.GetBoneTransform(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
            var fingers = at - hand.position;
            // Model Z (the handle) lies across the fist; its plates stick out at the thumb and little-finger sides.
            prop.SetPositionAndRotation(at, Quaternion.LookRotation(across, fingers.sqrMagnitude > 1e-6f ? fingers : Vector3.up));
        }

        /// <summary>
        /// Centre of the fist (between the palm and the curled middle finger) and the direction across it (little finger →
        /// index), from the body's own bones, so held props fit every body.
        /// </summary>
        bool FistGrip(bool right, out Vector3 centre, out Vector3 across)
        {
            centre = default; across = Vector3.right;
            var hand = _anim.GetBoneTransform(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
            var mid = _anim.GetBoneTransform(right ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal);
            if (hand == null || mid == null) return false;
            var tip = _anim.GetBoneTransform(right ? HumanBodyBones.RightMiddleDistal : HumanBodyBones.LeftMiddleDistal);
            var palm = Vector3.Lerp(hand.position, mid.position, 0.6f);
            centre = tip != null ? (palm + tip.position) * 0.5f : palm;
            var index = _anim.GetBoneTransform(right ? HumanBodyBones.RightIndexProximal : HumanBodyBones.LeftIndexProximal);
            var little = _anim.GetBoneTransform(right ? HumanBodyBones.RightLittleProximal : HumanBodyBones.LeftLittleProximal);
            if (index != null && little != null && (index.position - little.position).sqrMagnitude > 1e-6f) across = (index.position - little.position).normalized;
            return true;
        }

        /// <summary>True if a cycle position moved past <paramref name="at"/> between two frames (wrapping at 1).</summary>
        static bool Crossed(float from, float to, float at) => to >= from ? from < at && at <= to : at > from || at <= to;

        static readonly Dictionary<string, GameObject> PropPrefabs = new Dictionary<string, GameObject>();

        Transform Prop(string key)
        {
            if (!PropPrefabs.TryGetValue(key, out var prefab)) PropPrefabs[key] = prefab = Resources.Load<GameObject>("RoomProps/" + key);
            if (prefab == null) return null;
            var go = Instantiate(prefab, transform);
            return go.transform;
        }

        void LateUpdate()
        {
            ChooseMesh(); // PERF-003
            HoldLine(); // PLAY-001
            ApplyFaultPose(); // TECH-003: before the grip, so the fingers follow a turned hand
            // KI-078: after the animation, the fingers close round the handle while the bat is in hand.
            if (_grip != null)
            {
                bool bat = _bat.gameObject.activeSelf;
                _looseHand = bat ? 0f : Mathf.MoveTowards(_looseHand, CharacterKit.GripsBat(_animState) ? 1f : 0f, Time.deltaTime * 5f);
                if (bat) _grip.Apply();
                else if (_looseHand > 0f) _grip.Loosen(_looseHand); // KI-213: a coach without a bat
            }
            if (_hint != null || FaultHintOn) UpdateFaultHint(); // TECH-005b: after the fault pose and the grip
            if (_act != null && _errandPhase == ErrandPhase.Doing) UpdateActivity();
            if (!_bubble.enabled) return;
            var d = ClubLifeDirector.Instance;
            if (d != null && d.ManagerPlaying && d.MpAtTable(this)) { _bubble.enabled = false; return; } // KI-104
            var cam = Camera.main;
            if (cam == null) return;
            _bubble.transform.rotation = cam.transform.rotation; // billboard
            // KI-104: the same size on screen close up (walk mode) as from the tycoon camera, 12 m and more away.
            float dist = Vector3.Distance(cam.transform.position, _bubble.transform.position);
            _bubble.transform.localScale = Vector3.one * (MoodSize * Mathf.Clamp(dist / MoodFullAt, 0.3f, 1f));
        }
    }
}
