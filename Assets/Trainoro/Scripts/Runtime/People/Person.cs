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

        /// <summary>Builds the figure from primitives with shared materials (no colliders).</summary>
        public static Person Create(Transform parent, Material skin, Material shirt, Material bat, int index)
        {
            var root = new GameObject($"Person_{index}");
            root.transform.SetParent(parent, false);
            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            Part(PrimitiveType.Capsule, "Body", visual, new Vector3(0, 0.78f, 0), new Vector3(0.42f, 0.74f, 0.3f), shirt);
            Part(PrimitiveType.Sphere, "Head", visual, new Vector3(0, 1.62f, 0), new Vector3(0.27f, 0.29f, 0.27f), skin);
            var batPivot = new GameObject("BatPivot").transform;
            batPivot.SetParent(visual, false);
            batPivot.localPosition = new Vector3(0.27f, 1.0f, 0.1f);
            Part(PrimitiveType.Cube, "Bat", batPivot, new Vector3(0, 0, 0.14f), new Vector3(0.16f, 0.02f, 0.22f), bat);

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

            var p = root.AddComponent<Person>();
            p._agent = agent;
            p._visual = visual;
            p._bat = batPivot;
            p._bubble = bubble;
            p._bobPhase = index * 0.7f;
            root.SetActive(false);
            return p;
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
            IsVisitor = visitor;
            var body = _visual.Find("Body");
            if (body != null) body.GetComponent<Renderer>().sharedMaterial = shirt;
            gameObject.SetActive(true);
            _bat.gameObject.SetActive(true);
            _agent.enabled = true;
            _agent.Warp(at);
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
            var body = _visual.Find("Body");
            if (body != null) body.GetComponent<Renderer>().sharedMaterial = shirt;
        }

        /// <summary>World point at chest height, for tap picking.</summary>
        public Vector3 PickPoint => transform.position + Vector3.up * 1.1f;

        public void WalkTo(Vector3 target, Action<Person> onArrived, bool leaving = false)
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

        /// <summary>Sits on a bench seat (agent off so others can pass; visual lowered).</summary>
        public void Sit(Vector3 seat, Vector3 facing)
        {
            _agent.enabled = false;
            transform.position = seat;
            if (facing.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(facing, Vector3.up);
            _visual.localPosition = new Vector3(0, 0.02f, 0);
            _visual.localScale = new Vector3(1f, 0.78f, 1f); // knees bent: shorter
            Current = State.Sitting;
        }

        public void StandUp()
        {
            _visual.localScale = Vector3.one;
            _visual.localPosition = Vector3.zero;
            if (!_agent.enabled) { _agent.enabled = true; _agent.Warp(transform.position); }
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

        public void Swing() => _swingUntil = Time.time + 0.28f;

        /// <summary>Coaches standing beside a table carry no bat.</summary>
        public void SetBatVisible(bool visible) => _bat.gameObject.SetActive(visible);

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
            if (!_agent.enabled) return;
            _agent.speed = _baseSpeed * Mathf.Max(0.01f, factor);
            bool paused = factor <= 0f;
            if ((Current == State.Walking || Current == State.Leaving) && EnsureOnNavMesh()) _agent.isStopped = paused;
        }

        public void Despawn()
        {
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
            if (Current != State.Sitting)
            {
                float bob = moving ? Mathf.Abs(Mathf.Sin((t + _bobPhase) * 9f)) * 0.06f : 0f;
                _visual.localPosition = new Vector3(0, bob, 0);
            }
            if (_face) transform.rotation = Quaternion.Slerp(transform.rotation, _faceRotation, 10f * Time.deltaTime);

            // Bat: idle low, quick forward swing when hitting.
            float swing = t < _swingUntil ? Mathf.Sin((1f - (_swingUntil - t) / 0.28f) * Mathf.PI) : 0f;
            _bat.localRotation = Quaternion.Euler(-20f + swing * -70f, swing * 40f, 0f);

            if (_bubble.enabled && t > _bubbleUntil) _bubble.enabled = false;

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

        void LateUpdate()
        {
            if (!_bubble.enabled) return;
            var cam = Camera.main;
            if (cam != null) _bubble.transform.rotation = cam.transform.rotation; // billboard
        }
    }
}
