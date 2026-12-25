using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// REGION-001: Crown Bay's humanoid robots (one per dock in a working robot lab, at most <see cref="MaxRobots"/> shown).
    /// They walk from their dock to a free table, play each other or a member, and walk back. The body is loaded the first
    /// time a hall with robots is shown (Resources/Characters/Robot), so no other club pays for it.
    /// </summary>
    public partial class ClubLifeDirector
    {
        public const int MaxRobots = 4;
        static readonly string[] RobotNames = { "Ace-1", "Loop-2", "Spin-3", "Smash-4" };

        readonly List<Person> _robots = new List<Person>();
        CharacterBody _robotBody;
        bool _robotTried;
        float _nextRobots;

        /// <summary>Robots in the hall now (tests, checks).</summary>
        public int RobotsShown { get { int n = 0; foreach (var r in _robots) if (r.Current != Person.State.Pooled) n++; return n; } }

        void ResetRobots()
        {
            foreach (var r in _robots) if (r.Current != Person.State.Pooled) { r.Owner = null; r.Despawn(); }
            _nextRobots = 0f;
        }

        void UpdateRobots(FacilityState f)
        {
            if (Time.time < _nextRobots) return;
            _nextRobots = Time.time + 3f;
            int have = Mathf.Min(MaxRobots, f.RobotPlayers);
            if (have <= 0) return;
            if (!EnsureRobots(have)) return;
            Person a = null, b = null;
            for (int i = 0; i < have && b == null; i++)
            {
                if (_robots[i].Current != Person.State.Pooled) continue;
                if (a == null) a = _robots[i]; else b = _robots[i];
            }
            if (a == null) return;
            bool duel = false; // two robots against each other at one table; the others play members
            foreach (var pr in _pairs) if (pr.robots && !pr.leaving && pr.a.Role == MoodRole.Robot && pr.b.Role == MoodRole.Robot) duel = true;
            if (!duel && b == null) return;
            var table = RobotTable();
            if (table == null) return;
            SpawnRobot(a);
            if (duel)
            {
                b = FreePerson();
                if (b == null) { a.Despawn(); return; }
                b.Spawn(_entrance, false, memberShirt);
                b.Membership = f.PickMembership(Random.value); b.HasMembership = true;
                Name(b);
            }
            else SpawnRobot(b);
            var pair = new Pair { a = a, b = b, since = Time.time, robots = true };
            a.Owner = b.Owner = pair;
            GoToTable(pair, table);
            _pairs.Add(pair);
        }

        void SpawnRobot(Person r)
        {
            r.Spawn(DockOf(r), false, null);
            r.Role = MoodRole.Robot;
            r.DisplayName = RobotNames[_robots.IndexOf(r) % RobotNames.Length];
        }

        /// <summary>A free table without a ball machine, leaving at least two free for the members.</summary>
        TableSlot RobotTable()
        {
            TableSlot best = null;
            int free = 0;
            foreach (var t in _tables.Values)
            {
                if (t.pair != null || !t.reachable || t.outOfOrder || Reserved(t)) continue;
                free++;
                if (!t.robot && (best == null || Random.value < 0.4f)) best = t;
            }
            return free > 2 ? best : null;
        }

        /// <summary>In front of the robot's own dock (the entrance while the lab has no way in).</summary>
        Vector3 DockOf(Person r)
        {
            int i = _robots.IndexOf(r), n = 0;
            foreach (var s in _visitSpots) if (s.kind == "RobotDock" && n++ == i) return s.spot;
            return _entrance;
        }

        bool EnsureRobots(int count)
        {
            if (_robotBody == null)
            {
                if (_robotTried || _kit == null) return false;
                _robotTried = true;
                var prefab = Resources.Load<GameObject>("Characters/Robot");
                if (prefab == null) { Debug.LogWarning("[Trainoro] Robot body missing (Trainoro → Crown Bay → Build Kit)."); return false; }
                _robotBody = new CharacterBody { prefab = prefab };
            }
            while (_robots.Count < count)
            {
                var r = Person.Create(_peopleRoot, skinMaterial, memberShirt, batMaterial, 2000 + _robots.Count, _kit, batModel, _robotBody);
                r.name = $"Robot_{_robots.Count}";
                _robots.Add(r);
            }
            return true;
        }
    }
}
