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
        ClubEmblem _watchedEmblem;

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

        /// <summary>MATCH-009: whose shirts "ours" are: a bought club's team in its hall or its coached match (null: the main squad's).</summary>
        RivalClub KitTeam => _arenaKit ? _arenaTeam : TeamHere;
        RivalClub _arenaTeam; bool _arenaKit;

        void WatchKits()
        {
            var kits = _guests != null ? _guests.Kits : _sim != null && _sim.Club != null ? _sim.Club.Kits : null;
            if (_watchedKits != null) _watchedKits.Changed -= ApplyKits;
            _watchedKits = kits;
            if (kits != null) kits.Changed += ApplyKits;
            if (_watchedEmblem != null) _watchedEmblem.Changed -= ApplyKits;
            _watchedEmblem = _sim?.Club?.Emblem;
            if (_watchedEmblem != null) _watchedEmblem.Changed += ApplyKits;
            ApplyKits();
        }

        void ReleaseKits()
        {
            if (_watchedKits != null) _watchedKits.Changed -= ApplyKits;
            _watchedKits = null;
            if (_watchedEmblem != null) _watchedEmblem.Changed -= ApplyKits;
            _watchedEmblem = null;
            foreach (var m in _rivalMats) if (m != null) Destroy(m);
            _rivalMats.Clear();
            foreach (var m in _hostMats) if (m != null) Destroy(m);
            _hostMats.Clear();
            _ourPrints.Release(); _rivalPrints.Release(); _hostPrints.Release();
            if (_rivalShirtMade != null) Destroy(_rivalShirtMade);
            if (_hostShirtMade != null) Destroy(_hostShirtMade);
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
            var team = KitTeam; // MATCH-009: a bought club's team plays in its own logo's colours
            var logo = team != null ? _sim.EmblemOf(team) : _guests != null ? GameBootstrap.EmblemHere : _sim.Club.Emblem.Design;
            _ourPrints.Show(OurShirtNames());
            foreach (var (role, m) in _kitMats)
            {
                if (m == null) continue;
                var k = _watchedKits[role];
                if (team != null && role == KitRole.Squad)
                {
                    m.SetColor(ClothColorId, KitColour(logo.Main)); m.SetColor(ClothColor2Id, KitColour(logo.Second));
                    SetPattern(m, 0); SetBadge(m, logo); _ourPrints.PutOn(m, KitColour(logo.Main), KitColour(logo.Second));
                    continue;
                }
                m.SetColor(ClothColorId, KitColour(k.Main));
                m.SetColor(ClothColor2Id, KitColour(k.Second));
                if (role == KitRole.Squad) { SetPattern(m, k.Pattern); SetBadge(m, logo); _ourPrints.PutOn(m, KitColour(k.Main), KitColour(k.Second)); }
            }
            var squad = _watchedKits[KitRole.Squad];
            if (_squadShirt != null) _squadShirt.color = KitColour(team != null ? logo.Main : squad.Main); // capsule figures (no character art)
            if (_coachShirt != null) _coachShirt.color = KitColour(_watchedKits[KitRole.Coach].Main);
            if (_kit == null) return;
            if (_kit.squadDesign != squad.Design)
            {
                _kit.squadDesign = squad.Design;
                foreach (var p in _pool) if (p != null && p.gameObject.activeSelf && p.InSquadKit) p.SetDesign(squad.Design);
            }
        }

        // ---------------------------------------------------------------- CLUB-LOGO: the badge on the chest, the opponents' kit

        static readonly int BadgeTexId = Shader.PropertyToID("_BadgeTex"), BadgeRectId = Shader.PropertyToID("_BadgeRect"), BadgePlaceId = Shader.PropertyToID("_BadgePlace");
        readonly List<Material> _rivalMats = new List<Material>(), _hostMats = new List<Material>();
        Material _rivalShirtMade, _hostShirtMade;
        /// <summary>The role "opponents in a coached match" (a key only: every body has its own material for it).</summary>
        Material _rivalShirt => _rivalShirtMade != null ? _rivalShirtMade : _rivalShirtMade = Tinted(visitorShirt, Color.red, "RivalShirt");
        /// <summary>MATCH-007: the home team of a match we only watch.</summary>
        Material _hostShirt => _hostShirtMade != null ? _hostShirtMade : _hostShirtMade = Tinted(visitorShirt, Color.blue, "HostShirt");

        /// <summary>
        /// Where the badge goes on the sport shirt's texture: over the heart, just above the sponsor's name. Worked out from the
        /// name's first measured place (CHAR-006) (<paramref name="print"/>, turned <paramref name="turns"/> quarters), so it needs no new art data.
        /// </summary>
        public static Vector4 BadgeRect(Vector4 print, int turns)
        {
            if (print.z <= print.x) return Vector4.zero;
            float w = print.z - print.x, h = print.w - print.y;
            const float aspect = 3f; // the name's place is 3 : 1 on the shirt, whatever its shape on the texture (bodies differ)
            const float size = 0.30f, left = 0.70f, gap = 0.08f; // parts of the name's width
            Vector2 a = new Vector2(left, 1f + gap * aspect), b = a + new Vector2(size, size * aspect);
            Vector2 Uv(Vector2 st)
            {
                var p = (turns & 3) == 0 ? st : (turns & 3) == 1 ? new Vector2(1f - st.y, st.x) : (turns & 3) == 2 ? Vector2.one - st : new Vector2(st.y, 1f - st.x);
                return new Vector2(print.x + p.x * w, print.y + p.y * h);
            }
            Vector2 p0 = Uv(a), p1 = Uv(b);
            return new Vector4(Mathf.Min(p0.x, p1.x), Mathf.Min(p0.y, p1.y), Mathf.Max(p0.x, p1.x), Mathf.Max(p0.y, p1.y));
        }

        void SetBadge(Material m, ClubEmblemDesign design)
        {
            if (!m.HasProperty(BadgeRectId)) return;
            m.SetTexture(BadgeTexId, EmblemArt.Get(design, true));
            m.SetVector(BadgeRectId, m.GetVector(BadgePlaceId)); // worked out by CharacterBuilder
        }

        Material RivalKit(Material squad, List<Material> into)
        {
            if (squad == null) return null;
            string name = squad.name + " (opponents)";
            foreach (var m in into) if (m.name == name) return m; // CHAR-011: bodies that share their clothes share the shirt
            var copy = new Material(squad) { name = name };
            into.Add(copy);
            return copy;
        }

        /// <summary>The opponents' shirts for this match: their logo's colours, changed round when they look like ours.</summary>
        void DressRivals(ClubEmblemDesign e, int clubId)
        {
            _rivalPrints.Show(NamesOf(clubId));
            DressTeam(_rivalMats, e, _arenaTeam != null ? _sim.EmblemOf(_arenaTeam).Main : _sim.Club.Kits[KitRole.Squad].Main, _rivalPrints);
        }

        // ---------------------------------------------------------------- BRAND-001: sponsors on the shirts

        readonly ShirtPrints _ourPrints = new ShirtPrints("ours"), _rivalPrints = new ShirtPrints("opponents"), _hostPrints = new ShirtPrints("hosts");
        float _nextPrintCheck;

        string[] NamesOf(int clubId) => _sim?.Club?.Sponsors.ShirtNames(clubId, _sim.League);
        /// <summary>In another club's hall the squad on the floor isn't ours.</summary>
        string[] OurShirtNames() => _guests != null ? null : NamesOf(KitTeam?.Id ?? League.Us);

        /// <summary>A sponsor came or went: about once a second the shirts look whether their names are still right.</summary>
        void WatchShirtPrints()
        {
            if (Time.unscaledTime < _nextPrintCheck || _watchedKits == null) return;
            _nextPrintCheck = Time.unscaledTime + 1f;
            if (_ourPrints.Show(OurShirtNames())) ApplyKits();
        }

        /// <summary>MATCH-007: two other clubs, each in its logo's colours; one or both change theirs round when they look alike.</summary>
        void DressBoth(ClubEmblemDesign home, ClubEmblemDesign away, int homeId, int awayId)
        {
            _hostPrints.Show(NamesOf(homeId)); _rivalPrints.Show(NamesOf(awayId));
            var (h, a) = ShirtColours(home, away);
            DressTeam(_hostMats, home, h == home.Main ? -1 : home.Main, _hostPrints);
            DressTeam(_rivalMats, away, a == away.Main ? -1 : away.Main, _rivalPrints);
        }

        /// <summary>The main colours of both shirts: the logos' own if they can be told apart, else the first change that can.</summary>
        public static (int home, int away) ShirtColours(ClubEmblemDesign home, ClubEmblemDesign away)
        {
            const float clear = 0.5f;
            var best = (home.Main, away.Main); float far = -1f;
            foreach (var pick in new[] { best, (home.Main, away.Second), (home.Second, away.Main), (home.Second, away.Second) })
            {
                Color x = KitColour(pick.Item1), y = KitColour(pick.Item2);
                float d = new Vector3(x.r - y.r, x.g - y.g, x.b - y.b).magnitude;
                if (d >= clear) return pick;
                if (d > far) { far = d; best = pick; }
            }
            return best;
        }

        /// <summary>A team in its logo's colours, changed round when its main one is <paramref name="taken"/>.</summary>
        void DressTeam(List<Material> shirts, ClubEmblemDesign e, int taken, ShirtPrints prints)
        {
            int main = e.Main, second = e.Second;
            if (main == taken) (main, second) = (second, main);
            foreach (var m in shirts)
            {
                m.SetColor(ClothColorId, KitColour(main));
                m.SetColor(ClothColor2Id, KitColour(second));
                SetBadge(m, e);
                prints.PutOn(m, KitColour(main), KitColour(second));
            }
        }

        /// <summary>
        /// ART-022: pattern 1–4 = channel R/G/B/A of <c>&lt;Body&gt;_Patterns</c>, 5–8 of <c>_Patterns2</c>; 0 = plain (no texture
        /// loaded). Masks load from Resources only when a pattern is chosen, so plain kits cost no memory.
        /// </summary>
        void SetPattern(Material m, int pattern) => SetPattern(m, pattern, _kitBody.TryGetValue(m, out var body) ? body : null);

        void SetPattern(Material m, int pattern, string body)
        {
            Texture2D map = null;
            if (pattern > 0 && body != null)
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
