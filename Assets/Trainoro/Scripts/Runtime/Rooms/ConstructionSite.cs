using System;
using System.Collections.Generic;
using TMPro;
using Trainoro.Simulation;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Trainoro
{
    /// <summary>
    /// CON-001: building work around a room, a free-standing wall or the whole hall (upgrade): scaffolding and builders
    /// outside its free sides, a fenced corner with materials, a sign with the days left. Purely visual (no colliders).
    /// Room and wall sites live under the rooms' root, so the next rebuild removes them.
    /// </summary>
    public sealed class ConstructionSite : MonoBehaviour
    {
        const float BayLength = 2f, BayDepth = 0.75f, Clearance = 0.07f; // between the wall's outer face and the scaffolding
        const int MaxBuilders = 2, MaxBays = 5;
        static readonly float[] Strikes = { 0.68f, 1.28f, 2f }; // TT_Build_Hammer (ART-013)
        static ConstructionKit _kit;

        Func<int> _daysLeft;
        float _face; // rect edge → the wall's outer face
        int _maxSides, _lifts;
        float WallGap => _face + Clearance;
        Rect _rect;
        List<Rect> _others;
        Action _dayPassed;
        int _days;
        TextMeshPro _text;
        Transform _drum;
        ParticleSystem _chips;
        readonly List<(PlayableGraph graph, AnimationClipPlayable clip, Transform body, bool hammer, double last)> _workers
            = new List<(PlayableGraph, AnimationClipPlayable, Transform, bool, double)>();

        /// <summary>The height of walls under construction: they rise as the last days count down.</summary>
        public static float WallHeight(int daysLeft) => daysLeft <= 1 ? 2.2f : daysLeft == 2 ? 1.6f : 1f;

        /// <summary>Puts a site on <paramref name="rect"/> (<paramref name="root"/>'s metres, x / z), whose walls stand out
        /// <paramref name="face"/> m beyond it. <paramref name="dayPassed"/> is called when a day passes but work goes on.</summary>
        public static ConstructionSite Add(Transform root, Func<int> daysLeft, Rect rect, float face, int maxSides, int lifts,
                                           List<Rect> others, Action dayPassed)
        {
            if (!Application.isPlaying) return null;
            if (_kit == null) _kit = Resources.Load<ConstructionKit>(ConstructionKit.ResourcePath);
            if (_kit == null) return null;
            var go = new GameObject("ConstructionSite");
            go.transform.SetParent(root, false);
            var s = go.AddComponent<ConstructionSite>();
            s._daysLeft = daysLeft; s._rect = rect; s._face = face; s._maxSides = maxSides; s._lifts = lifts;
            s._others = others; s._dayPassed = dayPassed; s._days = daysLeft();
            return s;
        }

        // A frame later: the old rooms' colliders are gone, the new ones are in place.
        void Start()
        {
            Physics.SyncTransforms();
            int sides = 0;
            // Long sides first.
            var order = _rect.width >= _rect.height ? new[] { 0, 1, 2, 3 } : new[] { 2, 3, 0, 1 };
            foreach (int side in order)
            {
                if (sides >= _maxSides) break;
                if (Side(side)) sides++;
            }
        }

        bool Side(int side)
        {
            bool alongX = side < 2;
            Vector3 n = side == 0 ? Vector3.back : side == 1 ? Vector3.forward : side == 2 ? Vector3.left : Vector3.right;
            Vector3 along = Vector3.Cross(Vector3.up, n);
            float length = alongX ? _rect.width : _rect.height;
            var mid = new Vector3(_rect.center.x, 0f, _rect.center.y) + n * ((alongX ? _rect.height : _rect.width) / 2f + WallGap);
            var turn = Quaternion.LookRotation(n);
            int bays = Mathf.Clamp(Mathf.FloorToInt(length / BayLength), 1, MaxBays);
            var free = new List<Vector3>();
            for (int i = 0; i < bays; i++)
            {
                var p = mid + along * ((i - (bays - 1) / 2f) * BayLength);
                if (Free(p + n * (BayDepth / 2f), new Vector3(BayLength / 2f - 0.1f, 0.6f, BayDepth / 2f - 0.05f), turn)) free.Add(p);
            }
            if (free.Count == 0) return false;

            // The last free bay stays open for the builder at the wall; the others get scaffolding.
            for (int i = 0; i < free.Count - 1; i++)
                for (int lift = 0; lift < _lifts; lift++) Put(_kit.scaffold, free[i] + Vector3.up * (lift * 2f), turn);
            var work = free[free.Count - 1];
            if (_workers.Count < MaxBuilders) Builder(work + n * (0.5f - Clearance), Quaternion.LookRotation(-n), _workers.Count);

            // Once per site: materials and the sign in front of the first side with room for them.
            var yard = mid + n * (BayDepth + 1f);
            if (_text == null && Free(yard, new Vector3(1.6f, 0.6f, 0.8f), turn))
            {
                Put(_kit.sign, yard - along * 1.1f, turn, out var sign);
                Sign(sign);
                Put(_kit.pallet, yard + along * 0.2f, turn);
                Put(length >= 5f ? _kit.mixer : _kit.wheelbarrow, yard + along * 1.5f, turn, out var machine);
                foreach (var t in machine.GetComponentsInChildren<Transform>()) if (t.name == "CementMixer_Drum") _drum = t;
                Put(_kit.barrier, yard + n * 0.95f + along * 1.2f, turn);
            }
            return true;
        }

        /// <summary>Free of walls, hall equipment and the other rooms.</summary>
        bool Free(Vector3 centre, Vector3 half, Quaternion turn)
        {
            foreach (var r in _others) if (r.Contains(new Vector2(centre.x, centre.z))) return false;
            var at = transform.TransformPoint(centre + Vector3.up);
            return !Physics.CheckBox(at, half, transform.rotation * turn, ~0, QueryTriggerInteraction.Ignore);
        }

        void Put(GameObject model, Vector3 at, Quaternion turn) => Put(model, at, turn, out _);

        void Put(GameObject model, Vector3 at, Quaternion turn, out Transform holder)
        {
            holder = new GameObject(model.name).transform; // the model keeps its own import rotation under it
            holder.SetParent(transform, false);
            holder.localPosition = at; holder.localRotation = turn;
            Instantiate(model, holder, false);
        }

        void Sign(Transform sign)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(sign, false);
            go.transform.localPosition = new Vector3(0f, 1.15f, 0.047f);
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            _text = go.AddComponent<TextMeshPro>();
            _text.textPreprocessor = Loc.Shared; // LANG-001
            _text.rectTransform.sizeDelta = new Vector2(0.84f, 0.44f);
            _text.enableAutoSizing = true; _text.fontSizeMin = 0.3f; _text.fontSizeMax = 1.6f;
            _text.alignment = TextAlignmentOptions.Center;
            _text.color = new Color(0.1f, 0.1f, 0.1f);
            Write();
        }

        void Write()
        {
            if (_text != null) _text.text = "BUILDING\n" + (_days == 1 ? "1 day left" : _days + " days left");
        }

        /// <summary>A few chips and crumbs of plaster fly off the wall at each hammer strike.</summary>
        void Chips(Vector3 at, Vector3 away)
        {
            if (_kit.chipMaterial == null || _kit.chipMesh == null) return;
            if (_chips == null)
            {
                var go = new GameObject("Chips");
                go.transform.SetParent(transform, false);
                _chips = go.AddComponent<ParticleSystem>();
                _chips.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = _chips.main;
                main.loop = false; main.playOnAwake = false; main.maxParticles = 24;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.035f);
                main.gravityModifier = 1f;
                var emission = _chips.emission; emission.enabled = false; // only Emit()
                var shape = _chips.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 40f; shape.radius = 0.02f;
                var r = go.GetComponent<ParticleSystemRenderer>();
                r.renderMode = ParticleSystemRenderMode.Mesh; r.mesh = _kit.chipMesh; r.sharedMaterial = _kit.chipMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            _chips.transform.SetPositionAndRotation(at, Quaternion.LookRotation(away));
            _chips.Emit(6);
        }

        void Builder(Vector3 at, Quaternion turn, int index)
        {
            if (_kit.builders.Length == 0) return;
            int which = index % _kit.builders.Length;
            var body = Instantiate(_kit.builders[which], transform, false);
            body.transform.localPosition = at; body.transform.localRotation = turn;
            var anim = body.GetComponentInChildren<Animator>();
            if (anim == null || !anim.isHuman) return;
            anim.applyRootMotion = false;
            bool hammers = index == 0;
            var head = anim.GetBoneTransform(HumanBodyBones.Head);
            if (head != null)
            {
                // Offsets per body: ART-013 (Staff_B's bun needs the hat tilted).
                var root = body.transform;
                var off = which == 0 ? new Vector3(0f, 0.076f, 0.025f) : new Vector3(0f, 0.072f, 0.022f);
                var hat = new GameObject("HardHat").transform;
                hat.SetPositionAndRotation(head.position + root.rotation * off, root.rotation * Quaternion.Euler(which == 0 ? 0f : 9f, 0f, 0f));
                hat.SetParent(head, true);
                Instantiate(_kit.hardHat, hat, false);
            }
            if (hammers) Hammer(anim);
            var clip = AnimationPlayableUtilities.PlayClip(anim, hammers ? _kit.hammerClip : _kit.plasterClip, out var graph);
            _workers.Add((graph, clip, body.transform, hammers, 0d));
        }

        /// <summary>The same power grip as <c>hammer_grip</c> in the clip's build script, from the finger bones.</summary>
        void Hammer(Animator anim)
        {
            var hand = anim.GetBoneTransform(HumanBodyBones.RightHand);
            var index = anim.GetBoneTransform(HumanBodyBones.RightIndexProximal);
            var little = anim.GetBoneTransform(HumanBodyBones.RightLittleProximal);
            var middle = anim.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            var thumb = anim.GetBoneTransform(HumanBodyBones.RightThumbDistal);
            if (hand == null || index == null || little == null || middle == null || thumb == null) return;
            Vector3 o = hand.position, toMiddle = middle.position - o, fingers = toMiddle.normalized;
            var handle = (index.position - little.position + fingers * 0.018f).normalized;
            var palm = Vector3.Cross(fingers, handle).normalized;
            if (Vector3.Dot(palm, thumb.position - o) < 0f) palm = -palm;
            var grip = new GameObject("Hammer").transform;
            grip.SetPositionAndRotation(o + toMiddle * 0.72f + handle * 0.006f + palm * 0.021f, Quaternion.LookRotation(handle, fingers));
            grip.SetParent(hand, true);
            Instantiate(_kit.hammer, grip, false);
        }

        void Update()
        {
            if (_drum != null) _drum.Rotate(0f, 0f, 150f * Time.deltaTime, Space.Self);
            for (int i = 0; i < _workers.Count; i++)
            {
                var w = _workers[i];
                if (!w.graph.IsValid()) continue;
                double len = w.clip.GetAnimationClip().length, t = w.clip.GetTime() % len;
                if (w.hammer)
                    foreach (float s in Strikes)
                        if (w.last < s && t >= s)
                        {
                            ClubAudio.Play(Sfx.BuildHammer, w.body.position + Vector3.up * 1.3f);
                            Chips(w.body.TransformPoint(0f, 1.33f, 0.48f), -w.body.forward); // off the wall, towards the builder
                        }
                if (!w.hammer && t < w.last) ClubAudio.Play(Sfx.BuildTrowel, w.body.position + Vector3.up * 1.3f);
                w.last = t;
                _workers[i] = w;
            }
            int days = _daysLeft();
            if (days == _days) return;
            _days = days;
            if (days <= 0) { Destroy(gameObject); return; }
            Write();
            _dayPassed?.Invoke(); // the walls rise
        }

        void OnDestroy()
        {
            foreach (var w in _workers) if (w.graph.IsValid()) w.graph.Destroy();
            if (_daysLeft != null && _daysLeft() <= 0 && gameObject.scene.isLoaded)
                ClubAudio.Play(Sfx.BuildDone, transform.TransformPoint(new Vector3(_rect.center.x, 1f, _rect.center.y)));
        }
    }
}
