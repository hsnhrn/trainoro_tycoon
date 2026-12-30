using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Trainoro
{
    /// <summary>
    /// GFX-001: soft dark patches where feet and furniture touch the hall floor, so that nothing seems to float (screen-space
    /// ambient occlusion would need a depth pass the phone can't spare). Two meshes, two draws: the furniture's changes only with
    /// the layout (as <see cref="FloorItemMesh"/>), the people's follows their feet every frame.
    /// </summary>
    public sealed class ContactShadows : MonoBehaviour
    {
        const float Lift = 0.012f, FootFade = 0.22f;
        const int MaxPeople = 96;

        static Material _material;
        Patches _items, _people;
        readonly List<Renderer> _found = new List<Renderer>();

        /// <summary>One mesh of patches.</summary>
        sealed class Patches
        {
            readonly Mesh _mesh;
            readonly List<Vector3> _verts = new List<Vector3>();
            readonly List<Vector2> _uvs = new List<Vector2>();
            readonly List<Color32> _colors = new List<Color32>();
            readonly List<int> _tris = new List<int>();
            readonly GameObject _go;
            int _quads = -1;

            public int Count => _verts.Count / 4;

            public Patches(string name, Transform parent, Material material)
            {
                _go = new GameObject(name);
                _go.transform.SetParent(parent, false);
                _mesh = new Mesh { name = name };
                _mesh.MarkDynamic();
                _go.AddComponent<MeshFilter>().sharedMesh = _mesh;
                var r = _go.AddComponent<MeshRenderer>();
                r.sharedMaterial = material;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }

            public void Begin() { _verts.Clear(); _uvs.Clear(); _colors.Clear(); }

            /// <summary>A patch round <paramref name="centre"/> with these half sides (world space).</summary>
            public void Add(Vector3 centre, Vector3 right, Vector3 forward, float strength)
            {
                var t = _go.transform;
                var c = new Color32(0, 0, 0, (byte)(Mathf.Clamp01(strength) * 255f));
                for (int i = 0; i < 4; i++)
                {
                    float u = i == 0 || i == 3 ? -1f : 1f, v = i < 2 ? -1f : 1f;
                    _verts.Add(t.InverseTransformPoint(centre + right * u + forward * v));
                    _uvs.Add(new Vector2(u, v));
                    _colors.Add(c);
                }
            }

            public void Apply()
            {
                int quads = Count;
                if (quads != _quads)
                {
                    _mesh.Clear();
                    _tris.Clear();
                    for (int i = 0; i < quads * 4; i += 4) { _tris.Add(i); _tris.Add(i + 3); _tris.Add(i + 1); _tris.Add(i + 1); _tris.Add(i + 3); _tris.Add(i + 2); }
                    _quads = quads;
                    _mesh.SetVertices(_verts); _mesh.SetUVs(0, _uvs); _mesh.SetColors(_colors); _mesh.SetTriangles(_tris, 0, false);
                }
                else { _mesh.SetVertices(_verts); _mesh.SetColors(_colors); }
                _mesh.bounds = new Bounds(Vector3.zero, new Vector3(400f, 20f, 400f)); // always near the camera: no need to work it out
                _go.SetActive(quads > 0);
            }

            public void Destroy() { if (_mesh != null) Object.Destroy(_mesh); }
        }

        TrainingHallView _hall;
        bool _dirty = true;

        public static ContactShadows For(TrainingHallView hall)
        {
            var c = hall.GetComponent<ContactShadows>();
            if (c == null) { c = hall.gameObject.AddComponent<ContactShadows>(); c._hall = hall; }
            return c;
        }

        public void MarkDirty() => _dirty = true;
        public void Clear() { if (_items != null) { _items.Begin(); _items.Apply(); } _dirty = true; }

        /// <summary>The patches under the furniture and the people (tests, checks).</summary>
        public int ItemPatches => _items?.Count ?? 0;
        public int PeoplePatches => _people?.Count ?? 0;

        bool Ready()
        {
            if (_material == null) _material = Resources.Load<Material>("Look/ContactShadow");
            if (_material == null) return false;
            if (_items == null) { _items = new Patches("ContactShadowsItems", transform, _material); _people = new Patches("ContactShadowsPeople", transform, _material); }
            return true;
        }

        /// <summary>The hall's furniture as it stands now.</summary>
        public void Rebuild()
        {
            var hall = _hall;
            if (hall == null || hall.State == null || !Ready()) return;
            _items.Begin();
            float floor = hall.transform.TransformPoint(hall.gridOrigin).y + Lift;
            foreach (var item in hall.State.Layout.Items)
            {
                var view = hall.GetItemView(item.Id);
                if (view == null || !view.activeInHierarchy) continue;
                view.GetComponentsInChildren(false, _found);
                bool any = false;
                var b = new Bounds();
                foreach (var r in _found)
                {
                    if (!(r is MeshRenderer) || r.GetComponent<TMPro.TMP_Text>() != null) continue;
                    if (any) b.Encapsulate(r.bounds); else { b = r.bounds; any = true; }
                }
                if (!any || b.min.y > floor + 0.3f) continue;
                bool separator = item.Definition.category == EquipmentCategory.Separator;
                // A table is open underneath: broad and light. A separator nearly touches the floor: narrow and darker.
                float margin = separator ? 0.06f : 0.15f, strength = separator ? 0.5f : item.Definition.isTable ? 0.42f : 0.5f;
                _items.Add(new Vector3(b.center.x, floor, b.center.z), new Vector3(b.extents.x + margin, 0f, 0f), new Vector3(0f, 0f, b.extents.z + margin), strength);
            }
            _items.Apply();
        }

        void LateUpdate()
        {
            if (!Ready()) return;
            if (_dirty) { _dirty = false; Rebuild(); }
            _people.Begin();
            var all = Person.All;
            int n = 0;
            for (int i = 0; i < all.Count && n < MaxPeople; i++)
            {
                var p = all[i];
                if (p == null || p.Current == Person.State.Pooled || p.HiddenOutside) continue; // (sitting in a car)
                n++;
                var t = p.transform;
                float ground = t.position.y + Lift;
                Vector3 r = t.right, f = t.forward;
                if (p.Feet(out var left, out var right))
                {
                    Foot(left, ground, r, f);
                    Foot(right, ground, r, f);
                    var mid = (left + right) * 0.5f;
                    _people.Add(new Vector3(mid.x, ground, mid.z), r * 0.34f, f * 0.34f, 0.36f);
                }
                else _people.Add(new Vector3(t.position.x, ground, t.position.z), r * 0.4f, f * 0.4f, 0.45f);
            }
            _people.Apply();
        }

        /// <summary>Darkest while the foot stands, gone when it is well off the floor.</summary>
        void Foot(Vector3 foot, float ground, Vector3 r, Vector3 f)
        {
            float k = 1f - Mathf.Clamp01((foot.y - ground - 0.1f) / FootFade);
            if (k > 0.02f) _people.Add(new Vector3(foot.x, ground, foot.z) + f * 0.06f, r * 0.11f, f * 0.2f, 0.6f * k);
        }

        void OnDestroy() { _items?.Destroy(); _people?.Destroy(); }
    }
}
