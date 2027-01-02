using System.Collections.Generic;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro
{
    /// <summary>UI-021: one team's shirts for a club picture. Own materials, so the hall and the arena keep what they wear.</summary>
    public sealed class PictureKit
    {
        internal readonly Dictionary<CharacterBody, Material> shirts = new Dictionary<CharacterBody, Material>();
        internal readonly ShirtPrints prints = new ShirtPrints("picture");
        internal ClubEmblemDesign logo;
        internal int design = 1;
        public ClubEmblemDesign Logo => logo;
        public int Design => design;
        public IEnumerable<Material> Shirts => shirts.Values;
        public void Release()
        {
            foreach (var m in shirts.Values) if (m != null) Object.Destroy(m);
            shirts.Clear();
            prints.Release();
        }
    }

    public partial class ClubLifeDirector
    {
        /// <summary>UI-021: there are bodies to make pictures with (not the capsule figures).</summary>
        public bool CanMakePictures => _kit != null && _kit.members.Count > 0 && _sim != null;

        /// <summary>Which of the player bodies are women.</summary>
        public List<bool> PictureBodies() => _kit.members.ConvertAll(b => b.female);

        /// <summary>CHAR-011: a player's own body (−1: somebody who isn't a player).</summary>
        public int FaceBody(PictureActor who) => who.Wear == PictureWear.Coach || who.Wear == PictureWear.Staff || who.Name == null ? -1 : _kit.BodyOfFace(_sim.FaceOf(who.Id, who.Name));

        int PlayerBodyIndex(int id, string name) => _kit.PlayerBodyOf(id, name, _sim != null && name != null ? _sim.FaceOf(id, name) : -1);

        static KitRole RoleOf(PictureActor who) => who.Wear == PictureWear.Coach ? KitRole.Coach : ClubKits.RoleOf(who.Job);

        /// <summary>UI-022: the body of somebody alone in a portrait, and a key that is the same for everybody who would look the same.</summary>
        public int PortraitBody(PictureActor who, RivalClub team, out string key)
        {
            int body; string wears;
            switch (who.Wear)
            {
                case PictureWear.Manager:
                    var look = CurrentLook; body = PictureManagerBody();
                    wears = $"{look.Body} {look.Kit} {look.Street} {look.Outfit}"; break;
                case PictureWear.Coach: case PictureWear.Staff:
                    var role = RoleOf(who); var k = _sim.Club.Kits[role];
                    var bodies = KitBodies(role);
                    body = who.Wear == PictureWear.Coach ? _kit.CoachBodyOf(who.Name, who.Coach, who.CoachFace) : -1; // KI-228: as in the hall
                    if (body < 0) body = PictureCast.BodyOf(who.Id, who.Name, bodies.ConvertAll(b => b.female));
                    wears = $"{role} {k.Main} {k.Second} {k.Design} {k.Pattern}"; break;
                case PictureWear.Member:
                    body = PlayerBodyIndex(who.Id, who.Name);
                    wears = $"{((who.Id / 5 % 3) + 3) % 3}"; break; // three colours of clothes are enough
                default:
                    body = PlayerBodyIndex(who.Id, who.Name);
                    wears = PictureKitKey(team); break;
            }
            key = $"{who.Wear} {body} {wears}";
            return body;
        }

        /// <summary>The logo on that team's shirts (null: the main squad).</summary>
        public ClubEmblemDesign PictureLogo(RivalClub team) => team != null ? _sim.EmblemOf(team) : _sim.Club.Emblem.Design;

        /// <summary>Changes when that team's shirts, logo or sponsor names change.</summary>
        public string PictureKitKey(RivalClub team)
        {
            var k = _sim.Club.Kits[KitRole.Squad]; var logo = team != null ? _sim.EmblemOf(team) : _sim.Club.Emblem.Design;
            return $"{team?.Id ?? 0} {k.Main} {k.Second} {k.Design} {k.Pattern} {logo.Shape} {logo.Symbol} {logo.Letters} {logo.Pattern} {logo.Main} {logo.Second} {logo.Ink} {string.Join("|", NamesOf(team?.Id ?? League.Us) ?? new string[0])}";
        }

        /// <summary>The kit of the main squad (null) or a bought club's team, exactly as they play in it.</summary>
        public PictureKit MakePictureKit(RivalClub team)
        {
            var k = _sim.Club.Kits[KitRole.Squad];
            var kit = new PictureKit { logo = team != null ? _sim.EmblemOf(team) : _sim.Club.Emblem.Design, design = k.Design };
            Color main = KitColour(team != null ? kit.logo.Main : k.Main), second = KitColour(team != null ? kit.logo.Second : k.Second);
            kit.prints.Show(NamesOf(team?.Id ?? League.Us));
            var made = new Dictionary<Material, Material>(); // CHAR-011: bodies that share their clothes share the shirt
            foreach (var b in _kit.members)
            {
                var source = b.For(_squadShirt);
                if (source == null) continue;
                if (made.TryGetValue(source, out var same)) { kit.shirts[b] = same; continue; }
                var m = new Material(source) { name = source.name + " (picture)" };
                m.SetColor(ClothColorId, main); m.SetColor(ClothColor2Id, second);
                SetPattern(m, team != null ? 0 : k.Pattern, _kitBody.TryGetValue(source, out var body) ? body : null);
                SetBadge(m, kit.logo);
                kit.prints.PutOn(m, main, second);
                kit.shirts[b] = made[source] = m;
            }
            return kit;
        }

        /// <summary>Which of these bodies the manager has chosen (−1: a coach's).</summary>
        public int PictureManagerBody()
        {
            int i = ManagerLook.BodyIndex(CurrentLook.Body, ManagerBodyNames);
            return i < _kit.members.Count ? i : -1;
        }

        /// <summary>A figure for a picture, dressed as <paramref name="who"/> says (<paramref name="member"/>: the player body,
        /// <paramref name="kit"/>: that team's shirts); the caller owns it.</summary>
        public PictureFigure BuildPictureFigure(PictureActor who, int member, PictureKit kit, Transform parent, bool portrait = false)
        {
            CharacterBody body; Material mat = null; string wears;
            bool works = who.Wear == PictureWear.Coach || who.Wear == PictureWear.Staff;
            if (works) // UI-022, as BuildKitFigure
            {
                body = KitBodies(RoleOf(who))[member];
                mat = body.For(who.Wear == PictureWear.Coach ? _coachShirt : StaffShirt);
                wears = "_Outfit_Sport1";
            }
            else if (who.Wear == PictureWear.Manager)
            {
                var look = CurrentLook; // as DressManager
                body = ManagerBody(ManagerLook.BodyIndex(look.Body, ManagerBodyNames));
                mat = body.coach ? body.For(_coachShirt) : body.Resolve(memberShirt, look.Kit);
                wears = look.Street && !body.coach ? "_Outfit_Street" : "_Outfit_Sport" + Mathf.Max(1, look.Outfit);
            }
            else
            {
                body = _kit.members[member];
                if (who.Wear == PictureWear.Member) { mat = body.Resolve(memberShirt, who.Id); wears = "_Outfit_Street"; }
                else { kit.shirts.TryGetValue(body, out mat); wears = "_Outfit_Sport" + kit.design; }
            }
            bool bat = who.Wear == PictureWear.Ours || who.Wear == PictureWear.Theirs;
            var go = Instantiate(body.prefab, parent, false);
            go.name = "PictureFigure";
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
            var anim = go.GetComponent<Animator>();
            if (anim == null) anim = go.AddComponent<Animator>();
            anim.runtimeAnimatorController = _kit.controller;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            anim.updateMode = AnimatorUpdateMode.UnscaledTime;
            Renderer single = null; bool outfits = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                if (!r.name.Contains("_Outfit_")) { if (r is SkinnedMeshRenderer && !r.name.EndsWith("_Body")) single = r; continue; }
                outfits = true;
                r.enabled = r.name.EndsWith(wears);
                if (r.enabled && mat != null) r.sharedMaterial = mat;
            }
            if (works && !outfits && single != null && mat != null) single.sharedMaterial = mat;
            var f = go.AddComponent<PictureFigure>();
            f.Init(anim, bat && !portrait && PictureFigure.HoldsBat(who.Pose) ? batModel : null);
            return f;
        }
    }
}
