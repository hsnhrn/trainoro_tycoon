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
        public bool IsVisitor { get; private set; }
        public Vector3 Destination { get; private set; }

        // ---- Mood (HAP-005): set by the director
        public MoodRole Role { get; set; }
        public string DisplayName { get; set; }
        public MoodReason Reason { get; set; }
        public Trainoro.Simulation.ClubPlayer Player { get; set; }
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
            /// <summary>Changing (locker / shoes animation, bat away). False = just waiting, e.g. in the foyer queue.</summary>
            public bool changing = true;
            /// <summary>Clothes put on during the stop (halfway; at the latest when it ends). Null = no change (queue).</summary>
            public Outfit? changeTo;
            /// <summary>Real seconds at 1× speed; infinity = until <see cref="ReplaceErrand"/> (queue).</summary>
            public float seconds;
            /// <summary>Frees the spot (called once when the errand ends, is cancelled or the figure despawns).</summary>
            public Action release;
        }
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
        Renderer _body;
        int _animState = -1;
        bool IsCharacter => _anim != null;
        /// <summary>This figure wears the coach look (track jacket); the director prefers it for coaches.</summary>
        public bool IsCoachBody => _character != null && _character.coach;
        /// <summary>Coach type this body is dressed for (meaningful only when <see cref="IsCoachBody"/>).</summary>
        public Trainoro.Simulation.CoachRole CoachBodyRole => _character != null ? _character.coachRole : default;

        /// <summary>
        /// Builds the figure: the skinned character from <paramref name="kit"/> when given (M6), otherwise the capsule
        /// placeholder from primitives. Shared materials, no colliders, no shadows.
        /// </summary>
        public static Person Create(Transform parent, Material skin, Material shirt, Material bat, int index, CharacterKit kit = null)
        {
            var root = new GameObject($"Person_{index}");
            root.transform.SetParent(parent, false);
            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            var batPivot = new GameObject("BatPivot").transform;
            Animator anim = null;
            Renderer body = null;
            Renderer[] outfits = null;
            var character = kit != null && kit.Valid ? kit.BodyFor(index) : null;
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
                    if (r is SkinnedMeshRenderer) body = r;
                }
                outfits = FindOutfits(ch.transform, ref body);
                var hand = anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
                batPivot.SetParent(hand != null ? hand : visual, false);
                // Hand bone: +Y runs along the fingers, Z is the palm normal. Handle in the palm, blade past the fingertips,
                // blade face parallel to the palm (shakehand grip, simplified; reads as a bat at game distance).
                batPivot.localPosition = hand != null ? new Vector3(0f, 0.06f, 0f) : new Vector3(0.27f, 1.0f, 0.1f);
                batPivot.localRotation = Quaternion.identity;
                Part(PrimitiveType.Cube, "Handle", batPivot, Vector3.zero, new Vector3(0.028f, 0.1f, 0.024f), bat);
                Part(PrimitiveType.Cube, "Bat", batPivot, new Vector3(0, 0.13f, 0), new Vector3(0.15f, 0.16f, 0.012f), bat);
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
            bubbleGo.transform.localScale = Vector3.one * 0.45f;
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
            p._visual = visual;
            p._bat = batPivot;
            p._kit = anim != null ? kit : null;
            p._character = anim != null ? character : null;
            p._anim = anim;
            p._body = body;
            p._outfits = outfits;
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

        static readonly string[] OutfitNames = { "_Outfit_Street", "_Outfit_Sport1", "_Outfit_Sport2", "_Outfit_Sport3" };

        /// <summary>Puts on street clothes or this visit's sport design (no-op for bodies without outfits).</summary>
        public void Wear(Outfit outfit)
        {
            _wearing = outfit;
            if (_outfits == null) return;
            int on = outfit == Outfit.Street ? 0 : Mathf.Clamp(_design, 1, _outfits.Length - 1);
            for (int i = 0; i < _outfits.Length; i++) _outfits[i].enabled = i == on;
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
            CancelErrand();
            _kitIndex = UnityEngine.Random.Range(0, 1 << 16); // own kit colour for this visit (DR-026)
            _design = _character != null ? _character.DesignFor(shirt, UnityEngine.Random.value) : 1;
            IsVisitor = visitor;
            SetShirt(shirt);
            Wear(Outfit.Sport); // the director dresses arrivals in street clothes when they will change (DR-027)
            gameObject.SetActive(true);
            _animState = -1;
            _bat.gameObject.SetActive(true);
            _agent.enabled = true;
            _agent.Warp(at);
            if (Heard) ClubAudio.Play(Sfx.DoorOpen, at); // AUD-001 / DR-029 (rarely: nobody can tap them before they exist)
            _visual.localPosition = Vector3.zero;
            _face = false;
            _bubble.enabled = false;
            Current = State.Waiting;
            Role = visitor ? MoodRole.Visitor : MoodRole.Member;
            DisplayName = null; Player = null; Coach = null; Quitting = Joining = false; Owner = null;
            Reason = default;
            NextReasonTime = NextBubbleTime = 0f;
        }

        /// <summary>Changes shirt in place (a visitor who signs up becomes a member).</summary>
        public void SetShirt(Material shirt)
        {
            if (_body == null) return;
            var m = _character != null ? _character.Resolve(shirt, _kitIndex) : shirt; // a visitor who joins keeps their kit
            if (m == null) return;
            if (_outfits == null) { _body.sharedMaterial = m; return; }
            foreach (var r in _outfits) r.sharedMaterial = m; // street ignores the tint (mask empty)
        }

        /// <summary>World point at chest height, for tap picking.</summary>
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

        /// <summary>Drops the errand (spot freed). A person busy with it stands up; the walk after it is forgotten.</summary>
        public void CancelErrand()
        {
            if (!OnErrand) return;
            var release = _errand.release;
            bool busy = _errandPhase == ErrandPhase.Doing;
            if (busy && _errand.changing) _bat.gameObject.SetActive(_batBeforeErrand);
            _errand = null;
            _errandPhase = ErrandPhase.None;
            _hasNext = false;
            _nextArrived = null;
            release?.Invoke();
            if (busy) GetUp();
        }

        void ArrivedAtErrand(Person _)
        {
            _errandPhase = ErrandPhase.Doing;
            _errandLeft = _errand.seconds;
            _errandDressed = false;
            if (_errand.changing)
            {
                _batBeforeErrand = _bat.gameObject.activeSelf; // hands are busy: bat away while changing
                _bat.gameObject.SetActive(false);
                if (!_errand.sit && Heard) ClubAudio.Play(Sfx.LockerOpen, _errand.spot);
            }
            if (_errand.sit) { Sit(_errand.spot, _errand.facing, _errand.lift); return; }
            if (_agent.enabled && _agent.isOnNavMesh) _agent.isStopped = true;
            var dir = new Vector3(_errand.facing.x, 0f, _errand.facing.z);
            if (dir.sqrMagnitude > 0.001f) { _faceRotation = Quaternion.LookRotation(dir, Vector3.up); _face = true; }
            Current = State.Waiting;
        }

        void FinishErrand()
        {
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
            if (!_agent.enabled) { _agent.enabled = true; _agent.Warp(transform.position); }
            _visual.localPosition = Vector3.zero;
            _face = false;
            Destination = target;
            _onArrived = onArrived;
            if (!EnsureOnNavMesh()) { Despawn(); return; } // nowhere walkable nearby (e.g. boxed in by new equipment)
            _agent.isStopped = false;
            _agent.SetDestination(target);
            Current = leaving ? State.Leaving : State.Walking;
        }

        /// <summary>Sits on a bench seat (agent off so others can pass; visual lowered). <paramref name="lift"/> raises the
        /// figure for seats higher than a chair (the position stays on the floor, so getting up needs no fix).</summary>
        public void Sit(Vector3 seat, Vector3 facing, float lift = 0f)
        {
            _agent.enabled = false;
            transform.position = seat;
            if (facing.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(facing, Vector3.up);
            _visual.localPosition = new Vector3(0, lift, 0);
            if (!IsCharacter)
            {
                _visual.localPosition = new Vector3(0, 0.02f + lift, 0);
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
            _visual.localPosition = Vector3.zero;
            if (!_agent.enabled) { _agent.enabled = true; _agent.Warp(transform.position); }
            Current = State.Waiting;
        }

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
        }

        public void Swing()
        {
            _swingUntil = Time.time + 0.28f;
            // The forehand loop matches the rally rhythm (1.6 s per own hit); re-sync it so contact lands on the hit.
            if (IsCharacter && Current == State.Playing && _animState == CharacterKit.Play)
                _anim.CrossFade(CharacterKit.Play, 0.06f, 0, _kit.contactTime - 0.03f);
        }

        /// <summary>Coaches standing beside a table carry no bat.</summary>
        public void SetBatVisible(bool visible) => _bat.gameObject.SetActive(visible);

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
            bool paused = factor <= 0f;
            if ((Current == State.Walking || Current == State.Leaving) && EnsureOnNavMesh()) _agent.isStopped = paused;
        }

        public void Despawn()
        {
            if (Current == State.Leaving && Heard) ClubAudio.Play(Sfx.DoorClose, transform.position);
            CancelErrand();
            _onArrived = null;
            _visual.localScale = Vector3.one;
            _visual.localPosition = Vector3.zero;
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
            bool moving = onMesh && !_agent.isStopped && _agent.velocity.sqrMagnitude > 0.04f;
            if (IsCharacter) Animate(onMesh, moving);
            else if (Current != State.Sitting)
            {
                float bob = moving ? Mathf.Abs(Mathf.Sin((t + _bobPhase) * 9f)) * 0.06f : 0f;
                _visual.localPosition = new Vector3(0, bob, 0);
            }
            if (moving)
            {
                // AUD-001: a step every ~0.68 m of walking (ClubAudio skips the ones too far from the camera).
                if (t >= _stepAt)
                {
                    if (_stepAt > 0f && Heard) ClubAudio.Play(Sfx.Step, transform.position);
                    _stepAt = t + Mathf.Clamp(0.68f / Mathf.Max(0.3f, _agent.velocity.magnitude), 0.2f, 1f);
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
                && _agent.remainingDistance <= arriveWithin)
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
            if (_errandPhase == ErrandPhase.Doing && _errand.changing && HasState(_errand.sit ? CharacterKit.ChangeShoes : CharacterKit.Locker))
                want = _errand.sit ? CharacterKit.ChangeShoes : CharacterKit.Locker; // changing room (ANIM-001)
            else if (Current == State.Sitting) want = CharacterKit.Sit;
            else if (Current == State.Playing) want = _bat.gameObject.activeSelf ? CharacterKit.Play : CharacterKit.Talk;
            else if (moving) want = CharacterKit.Walk;
            else want = CharacterKit.Idle;
            if (want == CharacterKit.Walk)
                _anim.SetFloat(CharacterKit.WalkSpeed, Mathf.Clamp(_agent.velocity.magnitude / _kit.walkClipSpeed, 0.3f, 2f));
            if (want == _animState) return;
            // a fresh figure snaps into its pose; changes blend
            if (_animState < 0) _anim.Play(want, 0, UnityEngine.Random.value);
            else _anim.CrossFade(want, want == CharacterKit.Walk || _animState == CharacterKit.Walk ? 0.15f : 0.25f);
            _animState = want;
        }

        bool HasState(int hash) => _anim.HasState(0, hash);

        void LateUpdate()
        {
            if (!_bubble.enabled) return;
            var cam = Camera.main;
            if (cam != null) _bubble.transform.rotation = cam.transform.rotation; // billboard
        }
    }
}
