using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Trainoro
{
    /// <summary>
    /// KI-127: many item views drawn as one mesh, one draw per material. The items' own renderers only stop drawing
    /// (<c>forceRenderingOff</c>): picking, NavMesh, wear and colours work as before. Whatever can't be merged (see-through
    /// materials, text, unreadable meshes, property blocks) keeps drawing itself. The mesh is kept on the GPU only.
    /// </summary>
    public sealed class MergedMesh
    {
        readonly string _name;
        readonly Transform _parent;
        readonly bool _shadows;
        readonly Dictionary<Material, List<CombineInstance>> _parts = new Dictionary<Material, List<CombineInstance>>();
        static readonly List<Material> Mats = new List<Material>();
        MeshFilter _filter;
        MeshRenderer _renderer;
        Mesh _mesh;

        public MergedMesh(string name, Transform parent, bool shadows) { _name = name; _parent = parent; _shadows = shadows; }

        /// <summary>Triangles and draws now merged (tests, checks).</summary>
        public int Draws => _renderer != null && _renderer.enabled ? _renderer.sharedMaterials.Length : 0;

        public void Begin() => _parts.Clear();

        public static bool CanMerge(MeshRenderer r, Mesh mesh, List<Material> mats)
        {
            if (!r.enabled || mesh == null || !mesh.isReadable || r.HasPropertyBlock() || mats.Count != mesh.subMeshCount) return false;
            foreach (var m in mats) if (m == null || m.renderQueue >= (int)RenderQueue.Transparent) return false; // see-through parts need sorting
            return !r.TryGetComponent<TMPro.TMP_Text>(out _);
        }

        /// <summary>Takes one renderer in and stops it drawing itself; false (and drawing) if it can't be merged.</summary>
        public bool Add(MeshRenderer r)
        {
            var mesh = r.TryGetComponent<MeshFilter>(out var f) ? f.sharedMesh : null;
            r.GetSharedMaterials(Mats);
            bool can = CanMerge(r, mesh, Mats);
            r.forceRenderingOff = can;
            if (!can) return false;
            for (int i = 0; i < Mats.Count; i++)
            {
                if (!_parts.TryGetValue(Mats[i], out var list)) _parts[Mats[i]] = list = new List<CombineInstance>();
                list.Add(new CombineInstance { mesh = mesh, subMeshIndex = i, transform = r.localToWorldMatrix });
            }
            return true;
        }

        /// <summary>Builds the mesh from what was added since <see cref="Begin"/>.</summary>
        public void Apply()
        {
            FreeMesh();
            if (_renderer != null) _renderer.enabled = _parts.Count > 0;
            if (_parts.Count == 0) return;
            if (_renderer == null)
            {
                var go = new GameObject(_name);
                go.transform.SetParent(_parent, false);
                _filter = go.AddComponent<MeshFilter>();
                _renderer = go.AddComponent<MeshRenderer>();
                _renderer.shadowCastingMode = _shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
            _filter.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); // world-space geometry
            var perMaterial = new CombineInstance[_parts.Count];
            var materials = new Material[_parts.Count];
            int k = 0;
            foreach (var p in _parts)
            {
                var m = new Mesh { indexFormat = IndexFormat.UInt32 };
                m.CombineMeshes(p.Value.ToArray(), true, true);
                perMaterial[k] = new CombineInstance { mesh = m };
                materials[k++] = p.Key;
            }
            _mesh = new Mesh { name = _name, indexFormat = IndexFormat.UInt32 };
            _mesh.CombineMeshes(perMaterial, false, false);
            _mesh.RecalculateBounds();
            _mesh.UploadMeshData(true); // no second copy in main memory
            _filter.sharedMesh = _mesh;
            _renderer.sharedMaterials = materials;
            foreach (var c in perMaterial) Free(c.mesh);
            _parts.Clear();
        }

        /// <summary>Drops the mesh (the hall isn't shown any more).</summary>
        public void Clear()
        {
            _parts.Clear();
            FreeMesh();
            if (_renderer != null) _renderer.enabled = false;
        }

        void FreeMesh()
        {
            if (_mesh != null) Free(_mesh);
            _mesh = null;
        }

        static void Free(Object o) { if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o); }
    }
}
