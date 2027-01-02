using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// MATCH-007 (DR-134): you in the stand of another league's match, with your squad beside you: clapping, cheering, the flag of
    /// the team you are for, and the crowd that joins in. Nothing here touches the match.
    /// </summary>
    public partial class ClubLifeDirector
    {
        /// <summary>Real people whom a wave still has to reach.</summary>
        readonly List<(Person who, float at)> _waving = new List<(Person, float)>();
        HandFlag _fanFlag;
        ArenaVisit _visit;
        float _quietUntil;

        /// <summary>The visitor's own row: you and your squad.</summary>
        void EnterVisitors(ArenaShow show, ArenaVisit visit, WatchSeats seats)
        {
            _visit = visit; _waving.Clear(); _quietUntil = 0f;
            show.you = CreateManager(show.root);
            if (show.you != null)
            {
                show.you.Spawn(Snap(show.info.coach.position), false, memberShirt);
                show.you.SetBatVisible(false);
                show.you.SetSpeedFactor(1f);
                DressManager(show.you);
                SeatAt(show.you, seats.mine[0]);
                _fanFlag = HandFlag.Create(show.you, visit.OurFlag);
            }
            for (int i = 0; i < visit.squad.Count && i + 1 < seats.mine.Count; i++)
            {
                var p = ArenaPerson(visit.squad[i], _squadShirt, PlayerId(visit.squad[i], League.Us));
                SeatAt(p, seats.mine[i + 1]);
                show.friends.Add(p);
            }
            foreach (var at in seats.others)
            {
                var p = ArenaPerson(null, visitorShirt);
                p.Wear(Outfit.Street);
                SeatAt(p, at);
                show.crowd.Add(p);
            }
        }

        /// <summary>How much of the crowd takes part, beside its usual share.</summary>
        public float ArenaMood { get; set; }

        /// <summary>What you do, and how the hall takes it.</summary>
        public void ArenaFan(FanAction a, FanEffect effect)
        {
            if (_arena?.you == null) return;
            var at = _arena.you.transform.position + Vector3.up;
            _arena.you.React(a == FanAction.Clap ? CharacterKit.Clap : CharacterKit.Cheer, a == FanAction.Clap ? 1.8f : 2.4f);
            if (a == FanAction.Flag && _fanFlag != null) _fanFlag.Wave(1.9f);
            ClubAudio.Play(a == FanAction.Clap ? Sfx.WatchClap : Sfx.MatchCheer, at);
            if (effect == FanEffect.TooLoud) { _quietUntil = Time.time + 2f; return; }
            if (effect == FanEffect.Alone) return;
            foreach (var p in _arena.friends) p.React(a == FanAction.Clap ? CharacterKit.Clap : CharacterKit.Cheer, Random.Range(1.4f, 2.4f));
            if (effect == FanEffect.Wave) { ArenaWave(); return; }
            ArenaReact(a == FanAction.Clap ? CharacterKit.Clap : CharacterKit.Cheer, 2.2f, 0.2f + 0.5f * ArenaMood);
            ClubAudio.Play(a == FanAction.Clap ? Sfx.CrowdApplause : Sfx.CrowdCheer, CrowdPlace, 0.5f + 0.5f * ArenaMood);
        }

        /// <summary>The wave: twice through the hall from left to right, everybody up when it reaches them.</summary>
        void ArenaWave()
        {
            const float through = 2.4f;
            float from = 180f, to = -180f;
            if (_arena.figures != null) (from, to) = _arena.figures.Angles();
            else foreach (var p in _arena.crowd) { float a = CrowdFigures.Angle(_arena.info, p.transform.position); if (Mathf.Abs(a) > 120f) continue; from = Mathf.Min(from, a); to = Mathf.Max(to, a); }
            float start = Time.time + 0.4f;
            float When(float angle) => start + Mathf.Clamp01((angle - from) / Mathf.Max(1f, to - from)) * through;
            _arena.figures?.Wave(When);
            _waving.Clear();
            foreach (var p in _arena.crowd) _waving.Add((p, When(CrowdFigures.Angle(_arena.info, p.transform.position))));
            // Behind the court it reaches your own row last.
            if (_arena.you != null) _waving.Add((_arena.you, start + through + 0.2f));
            for (int i = 0; i < _arena.friends.Count; i++) _waving.Add((_arena.friends[i], start + through + 0.3f + 0.12f * i));
            ClubAudio.Play(Sfx.CrowdCheer, CrowdPlace);
        }

        void UpdateVisitors()
        {
            for (int i = _waving.Count - 1; i >= 0; i--)
                if (Time.time >= _waving[i].at) { if (_waving[i].who != null) _waving[i].who.React(CharacterKit.Cheer, 1.1f); _waving.RemoveAt(i); }
        }
    }

    /// <summary>MATCH-007: a small flag on a stick in a spectator's right hand, there while it is waved.</summary>
    [DefaultExecutionOrder(500)] // after the figure's own late touches to its arms
    public sealed class HandFlag : MonoBehaviour
    {
        const float Wide = 0.6f, High = 0.4f, Stick = 0.85f;
        const int Steps = 6;

        Transform _hand;
        Mesh _mesh;
        Material _cloth, _wood;
        GameObject _flag;
        float _until;
        readonly List<Vector3> _v = new List<Vector3>();

        public static HandFlag Create(Person who, ClubEmblemDesign design)
        {
            var anim = who.GetComponentInChildren<Animator>();
            var hand = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
            var f = who.gameObject.AddComponent<HandFlag>();
            f._hand = hand != null ? hand : who.transform;
            f._flag = new GameObject("HandFlag");
            f._flag.transform.SetParent(who.transform, false);
            f._cloth = new Material(Resources.Load<Material>("SponsorUnlit")) { name = "HandFlag" };
            f._cloth.SetColor("_BaseColor", new Color(0.92f, 0.92f, 0.92f));
            f._cloth.SetTexture("_BaseMap", EmblemArt.Get(design));
            f._wood = new Material(Resources.Load<Material>("TrophyCup")) { name = "HandFlagStick", color = new Color(0.72f, 0.55f, 0.35f) };
            f._wood.SetFloat("_Metallic", 0f); f._wood.SetFloat("_Smoothness", 0.3f);

            var v = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i <= 5; i++)
            {
                float a = i * Mathf.PI * 2f / 5f; var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.009f;
                v.Add(d + Vector3.down * 0.1f); v.Add(d + Vector3.up * Stick);
                if (i > 0) { int b = i * 2; t.AddRange(new[] { b - 2, b - 1, b + 1, b - 2, b + 1, b }); }
            }
            var stick = new Mesh { name = "Stick" };
            stick.SetVertices(v); stick.SetTriangles(t, 0); stick.RecalculateNormals(); stick.RecalculateBounds();
            f.Part("Stick", stick, f._wood);

            var uv = new List<Vector2>(); t.Clear();
            var r = EmblemArt.PoleUV; r = new Rect(r.x + 0.004f, r.y + 0.004f, r.width - 0.008f, r.height - 0.008f);
            for (int face = 0; face < 2; face++)
                for (int i = 0; i <= Steps; i++)
                {
                    float k = i / (float)Steps, u = face == 0 ? k : 1f - k;
                    uv.Add(new Vector2(r.x + u * r.width, r.yMin)); uv.Add(new Vector2(r.x + u * r.width, r.yMax));
                    if (i == 0) continue;
                    int b = uv.Count - 4;
                    t.AddRange(face == 0 ? new[] { b, b + 1, b + 3, b, b + 3, b + 2 } : new[] { b, b + 3, b + 1, b, b + 2, b + 3 });
                }
            f._mesh = new Mesh { name = "HandFlag" };
            f._mesh.MarkDynamic();
            f.Shape(0f);
            f._mesh.SetUVs(0, uv); f._mesh.SetTriangles(t, 0);
            f._mesh.bounds = new Bounds(new Vector3(0f, 0.5f, 0f), Vector3.one * 2f);
            f.Part("Cloth", f._mesh, f._cloth);
            f._flag.SetActive(false);
            return f;
        }

        void Part(string name, Mesh m, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_flag.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>The cloth, held by the stick and rippling towards its free end.</summary>
        void Shape(float time)
        {
            _v.Clear();
            for (int face = 0; face < 2; face++)
                for (int i = 0; i <= Steps; i++)
                {
                    float k = i / (float)Steps, wave = Mathf.Sin(k * 6f - time * 11f) * 0.07f * k;
                    _v.Add(new Vector3(k * Wide, Stick - High, wave)); _v.Add(new Vector3(k * Wide, Stick, wave));
                }
            _mesh.SetVertices(_v);
        }

        public void Wave(float seconds) => _until = Time.time + seconds;

        void LateUpdate()
        {
            bool on = Time.time < _until;
            if (_flag.activeSelf != on) _flag.SetActive(on);
            if (!on) return;
            float t = Time.time;
            _flag.transform.position = _hand.position;
            _flag.transform.rotation = transform.rotation * Quaternion.Euler(12f, 0f, 24f * Mathf.Sin(t * 5.5f));
            Shape(t);
        }

        void OnDestroy()
        {
            if (_flag != null) foreach (var f in _flag.GetComponentsInChildren<MeshFilter>(true)) Destroy(f.sharedMesh);
            Destroy(_cloth); Destroy(_wood);
        }
    }
}
