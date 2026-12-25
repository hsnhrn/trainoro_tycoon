using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// CHAR-010: club kits. Each body's squad, coach and staff materials are copied once at start (the assets stay
    /// untouched) and tinted from <see cref="Club.Kits"/>; the copies replace the originals one for one, so batching
    /// and draw calls stay as before. The squad's cut (sport design 1–3) is chosen too.
    /// </summary>
    public partial class ClubLifeDirector
    {
        static readonly int ClothColorId = Shader.PropertyToID("_ClothColor");
        static readonly int ClothColor2Id = Shader.PropertyToID("_ClothColor2");
        static readonly int PatternMapId = Shader.PropertyToID("_PatternMap"), PatternSelectId = Shader.PropertyToID("_PatternSelect");

        readonly List<(KitRole role, Material mat)> _kitMats = new List<(KitRole, Material)>();
        readonly Dictionary<Material, Material> _kitCopies = new Dictionary<Material, Material>();
        /// <summary>Squad copies → their body's name (which ART-022 pattern masks fit its UVs).</summary>
        readonly Dictionary<Material, string> _kitBody = new Dictionary<Material, string>();
        readonly Dictionary<string, Texture2D> _patternMaps = new Dictionary<string, Texture2D>();
        ClubKits _watchedKits;

        /// <summary>The runtime copy of a body's role material (one per source material), tinted for <paramref name="role"/>.</summary>
        Material OwnKit(Material source, KitRole role, string body = null)
        {
            if (source == null) return null;
            if (_kitCopies.TryGetValue(source, out var copy)) return copy;
            copy = new Material(source) { name = source.name + " (club kit)" };
            _kitCopies[source] = copy;
            if (body != null) _kitBody[copy] = body;
            _kitMats.Add((role, copy));
            return copy;
        }

        void WatchKits()
        {
            var kits = _guests != null ? _guests.Kits : _sim != null && _sim.Club != null ? _sim.Club.Kits : null;
            if (_watchedKits != null) _watchedKits.Changed -= ApplyKits;
            _watchedKits = kits;
            if (kits != null) kits.Changed += ApplyKits;
            ApplyKits();
        }

        void ReleaseKits()
        {
            if (_watchedKits != null) _watchedKits.Changed -= ApplyKits;
            _watchedKits = null;
            foreach (var (_, m) in _kitMats) if (m != null) Destroy(m);
            _kitMats.Clear();
            _kitCopies.Clear();
            _kitBody.Clear();
            _patternMaps.Clear();
        }

        public static Color KitColour(int paletteIndex)
        {
            var c = KitPalette.Colours[KitPalette.Clamp(paletteIndex)];
            return new Color(c.r, c.g, c.b, 1f);
        }

        /// <summary>Tints every kit copy from the club's kits and puts the squad's cut on squad players in the hall.</summary>
        void ApplyKits()
        {
            if (_watchedKits == null) return;
            foreach (var (role, m) in _kitMats)
            {
                if (m == null) continue;
                var k = _watchedKits[role];
                m.SetColor(ClothColorId, KitColour(k.Main));
                m.SetColor(ClothColor2Id, KitColour(k.Second));
                if (role == KitRole.Squad) SetPattern(m, k.Pattern);
            }
            var squad = _watchedKits[KitRole.Squad];
            if (_squadShirt != null) _squadShirt.color = KitColour(squad.Main); // capsule figures (no character art)
            if (_coachShirt != null) _coachShirt.color = KitColour(_watchedKits[KitRole.Coach].Main);
            if (_kit == null) return;
            if (_kit.squadDesign != squad.Design)
            {
                _kit.squadDesign = squad.Design;
                foreach (var p in _pool) if (p != null && p.gameObject.activeSelf && p.InSquadKit) p.SetDesign(squad.Design);
            }
        }

        /// <summary>
        /// ART-022: pattern 1–4 = channel R/G/B/A of <c>&lt;Body&gt;_Patterns</c>, 5–8 of <c>_Patterns2</c>; 0 = plain (no texture
        /// loaded). Masks load from Resources only when a pattern is chosen, so plain kits cost no memory.
        /// </summary>
        void SetPattern(Material m, int pattern)
        {
            Texture2D map = null;
            if (pattern > 0 && _kitBody.TryGetValue(m, out var body))
            {
                string key = $"KitPatterns/{body}_Patterns{(pattern > 4 ? "2" : "")}";
                if (!_patternMaps.TryGetValue(key, out map)) _patternMaps[key] = map = Resources.Load<Texture2D>(key);
            }
            if (map == null)
            {
                m.SetVector(PatternSelectId, Vector4.zero);
                m.SetTexture(PatternMapId, null);
                return;
            }
            var select = Vector4.zero;
            select[(pattern - 1) % 4] = 1f;
            m.SetTexture(PatternMapId, map);
            m.SetVector(PatternSelectId, select);
        }

        /// <summary>ART-022: the masks are there (a build without them hides the pattern choice).</summary>
        public static bool PatternMasksAvailable => Resources.Load<Texture2D>("KitPatterns/Member_B_Patterns") != null;

        // ---------------------------------------------------------------- The designer's preview figure

        /// <summary>How many different bodies can show <paramref name="role"/>'s kit in the preview.</summary>
        public int KitBodyCount(KitRole role) => KitBodies(role).Count;

        List<CharacterBody> KitBodies(KitRole role)
        {
            if (_kit == null) return new List<CharacterBody>();
            switch (role)
            {
                case KitRole.Squad: return _kit.members;
                case KitRole.Coach: return _kit.coaches.Count > 0 ? _kit.coaches : _kit.members;
                case KitRole.Maintenance: return _kit.staff.Count > 0 ? _kit.staff : _kit.members;
                default:
                    var list = _kit.HallStaffBodies((StaffJob)((int)role - (int)KitRole.Reception));
                    return list.Count > 0 ? list : _kit.members;
            }
        }

        /// <summary>
        /// A still figure wearing <paramref name="role"/>'s kit on body <paramref name="variant"/> (idle pose, no agent,
        /// no shadows) for the kit designer. Null without character art. The caller destroys it.
        /// </summary>
        public GameObject BuildKitFigure(KitRole role, int variant, Transform parent)
        {
            var bodies = KitBodies(role);
            if (bodies.Count == 0) return null;
            var body = bodies[((variant % bodies.Count) + bodies.Count) % bodies.Count];
            if (body.prefab == null) return null;
            var key = role == KitRole.Squad ? _squadShirt : role == KitRole.Coach ? _coachShirt : StaffShirt;
            var mat = body.For(key);
            var go = Instantiate(body.prefab, parent, false);
            go.name = "KitFigure";
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
            var anim = go.GetComponent<Animator>();
            if (anim == null) anim = go.AddComponent<Animator>();
            anim.runtimeAnimatorController = _kit.controller;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            anim.updateMode = AnimatorUpdateMode.UnscaledTime; // it breathes while the game is paused
            int design = role == KitRole.Squad && _watchedKits != null ? _watchedKits[KitRole.Squad].Design : 1;
            Renderer single = null;
            bool outfits = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                if (r.name.EndsWith("_Body")) continue;
                int at = r.name.IndexOf("_Outfit_", System.StringComparison.Ordinal);
                if (at >= 0)
                {
                    outfits = true;
                    r.enabled = r.name.EndsWith("_Outfit_Sport" + design);
                    if (r.enabled && mat != null) r.sharedMaterial = mat;
                }
                else if (r is SkinnedMeshRenderer) single = r;
            }
            if (!outfits && single != null && mat != null) single.sharedMaterial = mat;
            return go;
        }

        /// <summary>CHAR-010: re-dresses a preview figure after a cut change (cheaper than building it again).</summary>
        public void SetKitFigureDesign(GameObject figure, int design)
        {
            if (figure == null) return;
            Material mat = null;
            foreach (var r in figure.GetComponentsInChildren<Renderer>(true))
                if (r.name.Contains("_Outfit_Sport") && r.enabled) mat = r.sharedMaterial;
            foreach (var r in figure.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.name.Contains("_Outfit_")) continue;
                r.enabled = r.name.EndsWith("_Outfit_Sport" + design);
                if (r.enabled && mat != null) r.sharedMaterial = mat;
            }
        }
    }
}
