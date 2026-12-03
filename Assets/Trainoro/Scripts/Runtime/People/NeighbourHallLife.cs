using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace Trainoro
{
    /// <summary>
    /// SITE-001: badminton next door (decoration only). Singles on each court while the neighbour wing is open (the camera
    /// looks into it); nobody is shown while its roof is on. Pairs play a few minutes, walk out through the wing's door and
    /// a new pair walks in. Uses the club's bodies and the table-tennis forehand clip with a racket until a badminton clip
    /// exists (ANIM-002, optional). Racket and shuttle are Codex's ART-005 models (prefabs from the Surroundings builder);
    /// without them a stretched bat and a ball stand in. Nothing here is simulated or saved.
    /// </summary>
    public class NeighbourHallLife : MonoBehaviour
    {
        [System.Serializable]
        public class Court
        {
            public Vector3 spotA, spotB; // local, where the two players stand
            [System.NonSerialized] public Person a, b;
            [System.NonSerialized] public bool arrivedA, arrivedB, leaving;
            [System.NonSerialized] public float until, t, nextPair;
            [System.NonSerialized] public bool towardsB;
            [System.NonSerialized] public GameObject shuttle;
        }

        public string wingName = "Neighbour";
        public List<Court> courts = new List<Court>();
        public Vector3 door;                 // local, just inside the wing's door
        public Vector3 navCentre, navSize;   // local bake volume over the wing's floor
        public Material shuttleMaterial;
        [Tooltip("ART-005 racket prefab (grip end at the pivot, head along +Y). Null: the bat is stretched instead.")]
        public GameObject racketModel;
        [Tooltip("ART-005 shuttle prefab (cork tip at the pivot, feathers along +Y). Null: a small ball.")]
        public GameObject shuttleModel;
        [Tooltip("The shuttle is drawn larger than real (8.5 cm) so it reads from the game camera on a phone.")]
        public float shuttleScale = 1.8f;
        public Vector2 playSeconds = new Vector2(90f, 160f);
        public float halfRallySeconds = 1.05f;

        FacadeCutaway _facade;
        GraphicsQuality _quality;
        readonly List<Person> _pool = new List<Person>();
        bool _ready, _wasOpen;

        void Start()
        {
            _facade = GetComponentInParent<FacadeCutaway>();
            if (_facade == null) _facade = FindFirstObjectByType<FacadeCutaway>();
            _quality = FindFirstObjectByType<GraphicsQuality>();
        }

        bool Setup()
        {
            var director = ClubLifeDirector.Instance;
            if (director == null) return false;
            var surface = new GameObject("NeighbourNavMesh").AddComponent<NavMeshSurface>();
            surface.transform.SetParent(transform, false);
            surface.collectObjects = CollectObjects.Volume;
            surface.center = navCentre;
            surface.size = navSize;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();
            for (int i = 0; i < courts.Count * 2; i++)
            {
                var p = director.CreateExtraPerson(transform, i);
                p.UseRacket(true, racketModel);
                _pool.Add(p);
            }
            _ready = true;
            return true;
        }

        int CourtsShown => _quality == null || _quality.Tier == QualityTier.High ? courts.Count : _quality.Tier == QualityTier.Medium ? Mathf.Min(1, courts.Count) : 0;

        void Update()
        {
            if (!_ready && !Setup()) return;
            bool open = _facade != null && _facade.IsOpen(wingName);
            float speed = ClubLifeDirector.Instance != null ? ClubLifeDirector.Instance.LifeSpeed : 1f;
            if (open != _wasOpen)
            {
                _wasOpen = open;
                for (int i = 0; i < courts.Count; i++)
                {
                    if (open && i < CourtsShown) StartPlaying(courts[i], walkIn: false);
                    else Clear(courts[i]);
                }
            }
            if (!open) return;
            foreach (var p in _pool) if (p.Current != Person.State.Pooled) p.SetSpeedFactor(speed);
            if (speed <= 0f) return;
            for (int i = 0; i < courts.Count; i++)
            {
                var c = courts[i];
                if (i >= CourtsShown) { if (c.a != null) Clear(c); continue; }
                if (c.a == null)
                {
                    if (Time.time >= c.nextPair) StartPlaying(c, walkIn: true);
                    continue;
                }
                bool playing = !c.leaving && c.arrivedA && c.arrivedB;
                if (playing && Time.time >= c.until) SendOut(c);
                else if (c.leaving && c.a.Current == Person.State.Pooled && c.b.Current == Person.State.Pooled)
                {
                    c.a = c.b = null;
                    c.leaving = false;
                    c.nextPair = Time.time + 4f / speed;
                }
                Animate(c, playing, speed);
            }
        }

        Person Free()
        {
            foreach (var p in _pool) if (p.Current == Person.State.Pooled) return p;
            return null;
        }

        Vector3 World(Vector3 local) => transform.TransformPoint(local);

        void StartPlaying(Court c, bool walkIn)
        {
            if (c.a != null) Clear(c);
            var a = Free(); if (a == null) return;
            a.Spawn(World(walkIn ? door : c.spotA), false, ClubLifeDirector.Instance.memberShirt);
            var b = Free(); if (b == null) { a.Despawn(); return; }
            b.Spawn(World(walkIn ? door : c.spotB), false, ClubLifeDirector.Instance.memberShirt);
            a.UseRacket(true, racketModel); b.UseRacket(true, racketModel);
            c.a = a; c.b = b;
            c.leaving = false;
            c.until = Time.time + Random.Range(playSeconds.x, playSeconds.y);
            c.t = 0f; c.towardsB = true;
            if (walkIn)
            {
                c.arrivedA = c.arrivedB = false;
                a.WalkTo(World(c.spotA), _ => { c.arrivedA = true; Face(c); });
                b.WalkTo(World(c.spotB), _ => { c.arrivedB = true; Face(c); });
            }
            else
            {
                c.arrivedA = c.arrivedB = true;
                Face(c);
            }
        }

        void Face(Court c)
        {
            if (c.leaving) return;
            if (c.arrivedA) { if (c.arrivedB) c.a.PlayFacing(World(c.spotB)); else c.a.StandFacing(World(c.spotB)); }
            if (c.arrivedB) { if (c.arrivedA) c.b.PlayFacing(World(c.spotA)); else c.b.StandFacing(World(c.spotA)); }
        }

        void SendOut(Court c)
        {
            c.leaving = true;
            if (c.shuttle != null) c.shuttle.SetActive(false);
            c.a.StandUp(); c.b.StandUp();
            c.a.WalkTo(World(door), q => q.Despawn(), leaving: true);
            c.b.WalkTo(World(door), q => q.Despawn(), leaving: true);
        }

        void Clear(Court c)
        {
            if (c.a != null && c.a.Current != Person.State.Pooled) c.a.Despawn();
            if (c.b != null && c.b.Current != Person.State.Pooled) c.b.Despawn();
            c.a = c.b = null;
            c.leaving = false;
            c.nextPair = Time.time + 2f;
            if (c.shuttle != null) c.shuttle.SetActive(false);
        }

        /// <summary>The shuttle flies a high arc from racket to racket; the hitter swings as it leaves.</summary>
        void Animate(Court c, bool playing, float speed)
        {
            if (!playing) { if (c.shuttle != null && c.shuttle.activeSelf) c.shuttle.SetActive(false); return; }
            if (c.shuttle == null) c.shuttle = MakeShuttle();
            if (!c.shuttle.activeSelf) c.shuttle.SetActive(true);
            c.t += Time.deltaTime * speed / halfRallySeconds;
            if (c.t >= 1f)
            {
                c.t -= 1f;
                c.towardsB = !c.towardsB;
                (c.towardsB ? c.a : c.b).Swing();
            }
            var hitter = World(c.towardsB ? c.spotA : c.spotB) + Vector3.up * 1.9f;
            var receiver = World(c.towardsB ? c.spotB : c.spotA) + Vector3.up * 1.9f;
            var from = Vector3.Lerp(hitter, receiver, 0.08f);
            var to = Vector3.Lerp(hitter, receiver, 0.92f);
            var pos = Vector3.Lerp(from, to, c.t) + Vector3.up * (Mathf.Sin(c.t * Mathf.PI) * 2.4f);
            var st = c.shuttle.transform;
            var travel = pos - st.position;
            st.position = pos;
            // Cork first: the feathers (+Y) trail behind the flight direction.
            if (shuttleModel != null && travel.sqrMagnitude > 1e-6f) st.rotation = Quaternion.FromToRotation(Vector3.up, -travel);
        }

        GameObject MakeShuttle()
        {
            if (shuttleModel != null)
            {
                var m = Instantiate(shuttleModel, transform, false);
                m.name = "Shuttle";
                m.transform.localScale = Vector3.one * shuttleScale;
                return m;
            }
            var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            s.name = "Shuttle";
            Destroy(s.GetComponent<Collider>());
            s.transform.SetParent(transform, false);
            s.transform.localScale = Vector3.one * 0.08f; // larger than real so it reads on a phone
            var r = s.GetComponent<Renderer>();
            if (shuttleMaterial != null) r.sharedMaterial = shuttleMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return s;
        }
    }
}
