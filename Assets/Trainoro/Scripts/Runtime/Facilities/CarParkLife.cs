using System.Collections.Generic;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// SITE-001 car-park rules (plain logic, tested): which bays are free, how many cars move at once per quality tier.
    /// Decoration only: nothing here touches the simulation.
    /// </summary>
    public sealed class CarParkModel
    {
        readonly bool[] _taken;

        public CarParkModel(int bays, IEnumerable<int> alwaysTaken = null)
        {
            _taken = new bool[Mathf.Max(0, bays)];
            if (alwaysTaken != null) foreach (var i in alwaysTaken) if (i >= 0 && i < _taken.Length) _taken[i] = true;
        }

        public int Bays => _taken.Length;
        public bool IsTaken(int bay) => bay >= 0 && bay < _taken.Length && _taken[bay];
        public int Free { get { int n = 0; foreach (var t in _taken) if (!t) n++; return n; } }

        /// <summary>Reserves a free bay (the <paramref name="pick"/>-th free one, wrapped); −1 when the car park is full.</summary>
        public int Reserve(int pick)
        {
            int free = Free;
            if (free == 0) return -1;
            int k = ((pick % free) + free) % free;
            for (int i = 0; i < _taken.Length; i++)
            {
                if (_taken[i]) continue;
                if (k-- == 0) { _taken[i] = true; return i; }
            }
            return -1;
        }

        public void Release(int bay) { if (bay >= 0 && bay < _taken.Length) _taken[bay] = false; }

        /// <summary>Cars driving around at once: High 2, Medium 1, Low none.</summary>
        public static int MovingCars(QualityTier tier) => tier == QualityTier.High ? 2 : tier == QualityTier.Medium ? 1 : 0;
    }

    /// <summary>
    /// SITE-001: a few cars drive in from the road, park in a free bay for a while and drive off again. Simple waypoint
    /// movement (no NavMesh, no physics). Bays, road and template car come from the Surroundings builder.
    /// </summary>
    public class CarParkLife : MonoBehaviour
    {
        [Tooltip("Parking bays (position = bay centre, forward = the way a parked car's nose points).")]
        public List<Transform> bays = new List<Transform>();
        [Tooltip("Bays already filled by the static parked cars.")]
        public List<int> parkedBays = new List<int>();
        [Tooltip("Inactive car to clone for moving cars (one mesh per material).")]
        public GameObject carTemplate;
        [Tooltip("Paint materials to pick from for each moving car.")]
        public List<Material> paints = new List<Material>();
        [Tooltip("Road ends (cars appear at one and leave at the other), the car-park gate on the road and the gate inside.")]
        public Vector3 roadWest, roadEast, gateRoad, gateInside;
        [Tooltip("x of the aisle between the two rows of bays.")]
        public float aisleX;
        public float speed = 5f;
        public Vector2 parkedSeconds = new Vector2(40f, 120f);
        public Vector2 arrivalGap = new Vector2(6f, 18f);

        enum Phase { Arriving, Parked, Leaving }

        class Car
        {
            public GameObject go;
            public Renderer paintRenderer;
            public List<Vector3> path = new List<Vector3>();
            public int next, bay;
            public Phase phase;
            public float until;
            public bool reverse; // backing out of the bay
        }

        CarParkModel _model;
        readonly List<Car> _cars = new List<Car>();
        readonly Stack<Car> _pool = new Stack<Car>();
        GraphicsQuality _quality;
        float _nextArrival;

        void Start()
        {
            _model = new CarParkModel(bays.Count, parkedBays);
            _quality = FindFirstObjectByType<GraphicsQuality>();
            if (carTemplate != null) carTemplate.SetActive(false);
            _nextArrival = Time.time + 2f;
        }

        float Speed => ClubLifeDirector.Instance != null ? ClubLifeDirector.Instance.LifeSpeed : 1f;

        void Update()
        {
            float k = Speed;
            if (k <= 0f || carTemplate == null) return;
            int wanted = CarParkModel.MovingCars(_quality != null ? _quality.Tier : QualityTier.High);
            if (_cars.Count < wanted && Time.time >= _nextArrival) Arrive();
            for (int i = _cars.Count - 1; i >= 0; i--)
            {
                var c = _cars[i];
                if (c.phase == Phase.Parked)
                {
                    if (Time.time < c.until && _cars.Count <= wanted) continue;
                    Leave(c);
                }
                if (Drive(c, Time.deltaTime * k)) continue;
                if (c.phase == Phase.Arriving)
                {
                    c.phase = Phase.Parked;
                    c.until = Time.time + Random.Range(parkedSeconds.x, parkedSeconds.y) / k;
                }
                else // left the site
                {
                    _model.Release(c.bay);
                    c.go.SetActive(false);
                    _pool.Push(c);
                    _cars.RemoveAt(i);
                }
            }
        }

        void Arrive()
        {
            _nextArrival = Time.time + Random.Range(arrivalGap.x, arrivalGap.y);
            int bay = _model.Reserve(Random.Range(0, 1000));
            if (bay < 0) return;
            var c = _pool.Count > 0 ? _pool.Pop() : NewCar();
            c.bay = bay;
            c.phase = Phase.Arriving;
            c.reverse = false;
            c.path.Clear();
            bool fromWest = Random.value < 0.5f;
            var b = bays[bay];
            var start = fromWest ? roadWest : roadEast;
            c.path.Add(start);
            c.path.Add(gateRoad);
            c.path.Add(gateInside);
            c.path.Add(new Vector3(aisleX, start.y, b.localPosition.z));
            c.path.Add(b.localPosition);
            c.next = 1;
            if (paints.Count > 0 && c.paintRenderer != null) c.paintRenderer.sharedMaterial = paints[Random.Range(0, paints.Count)];
            c.go.transform.localPosition = start;
            c.go.transform.localRotation = Quaternion.LookRotation(gateRoad - start);
            c.go.SetActive(true);
            _cars.Add(c);
        }

        void Leave(Car c)
        {
            c.phase = Phase.Leaving;
            var b = bays[c.bay];
            c.path.Clear();
            c.path.Add(b.localPosition);
            c.path.Add(new Vector3(aisleX, b.localPosition.y, b.localPosition.z)); // back out into the aisle
            c.path.Add(gateInside);
            c.path.Add(gateRoad);
            c.path.Add(Random.value < 0.5f ? roadWest : roadEast);
            c.next = 1;
            c.reverse = true;
        }

        /// <summary>Moves along the path; false once the last point is reached.</summary>
        bool Drive(Car c, float dt)
        {
            if (c.next >= c.path.Count) return false;
            var t = c.go.transform;
            var target = c.path[c.next];
            var pos = t.localPosition;
            var to = target - pos;
            float step = speed * dt * (c.reverse ? 0.4f : 1f);
            if (to.magnitude <= step)
            {
                t.localPosition = target;
                c.next++;
                if (c.reverse && c.next >= 2) c.reverse = false; // out of the bay: drive forwards
                return c.next < c.path.Count;
            }
            t.localPosition = pos + to.normalized * step;
            var dir = c.reverse ? -to : to;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f)
                t.localRotation = Quaternion.RotateTowards(t.localRotation, Quaternion.LookRotation(dir), 160f * dt);
            return true;
        }

        Car NewCar()
        {
            var go = Instantiate(carTemplate, transform, false);
            go.name = "MovingCar";
            var c = new Car { go = go };
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                if (paints.Contains(r.sharedMaterial)) c.paintRenderer = r;
            return c;
        }
    }
}
