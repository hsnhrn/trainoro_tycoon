using System;
using System.Collections.Generic;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// ART-014 / ANIM-003: a gym machine's moving parts (bike crank and pedals, rower seat and handle, bench bar,
    /// treadmill belt), kept out of the room's merged furniture mesh and moved in step with the person using it.
    /// Motion comes from <c>Resources/RoomProps/moving_parts.json</c> (furniture axes = this object's local axes).
    /// Idle: parts at rest; in use they blend in over <see cref="BlendSeconds"/> and back out when the person leaves.
    /// </summary>
    public sealed class RoomMachine : MonoBehaviour
    {
        const float BlendSeconds = 0.5f;
        /// <summary>Treadmill stripes: one light band every this many metres of belt.</summary>
        const float StripeMetres = 0.15f;

        readonly List<PartState> _parts = new List<PartState>();
        Material _belt;
        float _beltRate, _beltV, _weight, _phase, _duration = 1f;
        bool _atRest = true;
        Person _user;

        sealed class PartState
        {
            public Transform t;
            public Vector3 rest;
            public Quaternion restRot;
            public Motion motion;
            public Transform parentPart; // pedals: keep level while the crank turns
            public Quaternion parentRestRot;
        }

        /// <summary>The person on it (null = free).</summary>
        public Person User => _user;

        /// <summary>The clip's cycle length (seconds) in the parts data.</summary>
        public float CycleSeconds => _duration;

        // ---------------------------------------------------------------- Setup

        /// <summary>
        /// Moves the moving parts of furniture <paramref name="instance"/> (its first child is the model) onto a new
        /// machine under <paramref name="parent"/>, so the rest of the instance can be merged. Null if it has none.
        /// </summary>
        public static RoomMachine Split(GameObject instance, Transform parent)
        {
            if (instance.transform.childCount == 0) return null;
            var model = instance.transform.GetChild(0);
            var data = Data(model.name);
            if (data == null || data.parts == null || data.parts.Length == 0) return null;
            var tops = new List<Transform>();
            foreach (var part in data.parts)
            {
                var t = Find(model, part.node);
                if (t != null && t.parent == model) tops.Add(t);
            }
            if (tops.Count == 0) return null;
            var go = new GameObject($"Machine_{model.name}");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(model.position, model.rotation);
            var m = go.AddComponent<RoomMachine>();
            foreach (var t in tops) t.SetParent(go.transform, true);
            m.Init(data);
            return m;
        }

        void Init(ModelData data)
        {
            _duration = Mathf.Max(0.1f, data.duration_s);
            foreach (var part in data.parts)
            {
                var t = Find(transform, part.node);
                if (t == null) continue;
                var ps = new PartState { t = t, rest = t.localPosition, restRot = t.localRotation, motion = part.motion };
                if (t.parent != transform) { ps.parentPart = t.parent; ps.parentRestRot = t.parent.localRotation; }
                _parts.Add(ps);
                if (part.motion != null && part.motion.type == "uv_scroll") SetUpBelt(t, part.motion);
            }
        }

        void SetUpBelt(Transform belt, Motion m)
        {
            var r = belt.GetComponentInChildren<MeshRenderer>();
            if (r == null || r.sharedMaterial == null) return;
            _belt = new Material(r.sharedMaterial) { name = "TreadmillBelt (scrolling)" };
            float repeat = m.metres_per_uv_repeat > 0f ? m.metres_per_uv_repeat : 1.5f;
            float tiles = Mathf.Max(1f, Mathf.Round(repeat / StripeMetres));
            if (_belt.HasProperty("_BaseMap"))
            {
                _belt.SetTexture("_BaseMap", Stripes());
                _belt.SetTextureScale("_BaseMap", new Vector2(1f, tiles));
                // The rubber is near black: lighter base, darkened between the bands, so the bands read on screen.
                if (_belt.HasProperty("_BaseColor")) _belt.SetColor("_BaseColor", new Color(0.3f, 0.31f, 0.32f));
            }
            _beltRate = m.texture_sample_offset_v_per_s * tiles;
            r.sharedMaterial = _belt;
        }

        static Texture2D _stripes;

        /// <summary>A light band across the belt (multiplies the belt colour), so its movement can be seen.</summary>
        static Texture2D Stripes()
        {
            if (_stripes != null) return _stripes;
            const int n = 16;
            _stripes = new Texture2D(2, n, TextureFormat.RGBA32, false) { name = "BeltStripes", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < n; y++)
            {
                float v = y < 3 ? 1f : 0.3f;
                _stripes.SetPixel(0, y, new Color(v, v, v));
                _stripes.SetPixel(1, y, new Color(v, v, v));
            }
            _stripes.Apply(false, true);
            return _stripes;
        }

        void OnDestroy()
        {
            if (_belt != null) Destroy(_belt);
        }

        // ---------------------------------------------------------------- Use

        /// <summary>Someone starts using it (their activity clip drives the parts).</summary>
        public void Use(Person p) => _user = p;

        /// <summary>The person leaves; the parts ease back to rest.</summary>
        public void Release(Person p)
        {
            if (_user == p) _user = null;
        }

        void LateUpdate()
        {
            float phase = _user != null ? _user.ActivityPhase : -1f;
            bool driving = phase >= 0f;
            if (driving) _phase = phase;
            _weight = Mathf.MoveTowards(_weight, driving ? 1f : 0f, Time.deltaTime / BlendSeconds);
            if (_weight <= 0f && !driving)
            {
                if (!_atRest) Apply(0f);
                _atRest = true;
                return;
            }
            _atRest = false;
            Apply(_weight);
            if (_belt != null && driving)
            {
                _beltV = Mathf.Repeat(_beltV + _beltRate * Time.deltaTime, 1f);
                _belt.SetTextureOffset("_BaseMap", new Vector2(0f, _beltV));
            }
        }

        void Apply(float w)
        {
            float time = _phase * _duration;
            foreach (var p in _parts)
            {
                var m = p.motion;
                if (m == null) continue;
                switch (m.type)
                {
                    case "rotate":
                        if (p.parentPart != null)
                        {
                            // Pedals counter-rotate against the crank: they stay level in the machine's frame.
                            p.t.localRotation = Quaternion.Inverse(p.parentPart.localRotation) * p.parentRestRot * p.restRot;
                            continue;
                        }
                        if (w <= 0f) { p.t.localRotation = p.restRot; continue; }
                        // The crank turns only while pedalled (no blend: it just stops where it is when they get off).
                        p.t.localRotation = Quaternion.AngleAxis(m.start_degrees + m.degrees_per_cycle * _phase, Vector3.right) * p.restRot;
                        break;
                    case "translate":
                        p.t.localPosition = p.rest + Sample(m.samples, time) * w;
                        break;
                }
            }
        }

        static Vector3 Sample(Key[] keys, float time)
        {
            if (keys == null || keys.Length == 0) return Vector3.zero;
            if (time <= keys[0].time_s) return keys[0].V;
            for (int i = 1; i < keys.Length; i++)
            {
                if (time > keys[i].time_s) continue;
                var a = keys[i - 1];
                float span = keys[i].time_s - a.time_s;
                return Vector3.Lerp(a.V, keys[i].V, span > 0f ? (time - a.time_s) / span : 0f);
            }
            return keys[keys.Length - 1].V;
        }

        static Transform Find(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform c in root)
            {
                var f = Find(c, name);
                if (f != null) return f;
            }
            return null;
        }

        // ---------------------------------------------------------------- Data (ART-014 moving_parts.json)

        [Serializable] sealed class PartsFile { public ModelData[] models; }
        [Serializable] sealed class ModelData { public string model; public float duration_s; public PartData[] parts; }
        [Serializable] sealed class PartData { public string node; public Motion motion; }
        [Serializable] sealed class Motion
        {
            public string type;
            public float degrees_per_cycle, start_degrees, metres_per_uv_repeat, texture_sample_offset_v_per_s;
            public Key[] samples;
        }
        [Serializable] sealed class Key
        {
            public float time_s;
            public float[] translation_m;
            public Vector3 V => translation_m != null && translation_m.Length >= 3 ? new Vector3(translation_m[0], translation_m[1], translation_m[2]) : Vector3.zero;
        }

        static Dictionary<string, ModelData> _data;

        static ModelData Data(string model)
        {
            if (_data == null)
            {
                _data = new Dictionary<string, ModelData>();
                var text = Resources.Load<TextAsset>("RoomProps/moving_parts");
                if (text != null)
                {
                    var file = JsonUtility.FromJson<PartsFile>(text.text);
                    if (file != null && file.models != null)
                        foreach (var m in file.models) if (m != null && m.model != null) _data[m.model] = m;
                }
            }
            return _data.TryGetValue(model, out var d) ? d : null;
        }
    }
}
