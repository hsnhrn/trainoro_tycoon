using System.Collections.Generic;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// PERF-003: light copies of the people's meshes, about a quarter of the triangles, for people who are small on the screen.
    /// People were the dearest thing in a full hall: without them the SM-A376B's graphics chip fell from 1300 to 900 MHz.
    /// Made by Trainoro → Build Far People (<c>FarPeopleBuilder</c>), again after every change to a character model.
    /// Found by the mesh's name, so that this list doesn't keep the full models of unused characters in memory.
    /// </summary>
    public sealed class FarPeople : ScriptableObject
    {
        /// <summary>The far mesh is <c>names[i] + "_Far"</c>; vertices of the full mesh it was made from (tests: still up to date?).</summary>
        public string[] names = new string[0];
        public int[] madeFrom = new int[0];
        public Mesh[] meshes = new Mesh[0];

        /// <summary>A standing person's share of the screen height: smaller = light mesh, larger = full mesh, in between = as it was.</summary>
        public const float SmallBelow = 0.17f, LargeAbove = 0.19f;

        static FarPeople _shared;
        static bool _looked;
        Dictionary<string, Mesh> _byName;

        /// <summary>Off for comparisons.</summary>
        public static bool On = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() { _shared = null; _looked = false; On = true; }

        /// <summary>The light copy of a mesh; null: there is none.</summary>
        public static Mesh For(Mesh full)
        {
            if (!_looked) { _looked = true; _shared = Resources.Load<FarPeople>("Look/FarPeople"); }
            return _shared != null && full != null ? _shared.Find(full.name) : null;
        }

        public Mesh Find(string name)
        {
            if (_byName == null)
            {
                _byName = new Dictionary<string, Mesh>();
                for (int i = 0; i < names.Length && i < meshes.Length; i++) if (meshes[i] != null) _byName[names[i]] = meshes[i];
            }
            return _byName.TryGetValue(name, out var m) ? m : null;
        }

        /// <summary>Whether the light mesh should show, given what shows now.</summary>
        public static bool Small(float distance, float fieldOfView, bool now)
        {
            float share = 1.8f / Mathf.Max(0.01f, 2f * distance * Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad));
            return On && share < (now ? LargeAbove : SmallBelow);
        }
    }
}
