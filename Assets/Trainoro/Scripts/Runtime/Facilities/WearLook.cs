using System.Collections.Generic;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// ART-003 (KI-037): worn equipment looks worn. Below 60 % condition an item's materials fade toward a dusty grey
    /// and lose their gloss; below 30 % more so. Faded variants are made once per source material and stage and shared,
    /// so batching is unchanged. ART-020: worn variants also get Codex's scuff / scratch detail maps (light, heavy), and a
    /// table's net (material "Net…") shows the frayed net texture, or nothing once the net is gone (SYS-003).
    /// </summary>
    public static class WearLook
    {
        public const float Worn = 60f, VeryWorn = 30f;
        static readonly Color Dust = new Color(0.56f, 0.53f, 0.48f);

        /// <summary>0 = fine, 1 = worn (&lt; 60), 2 = very worn (&lt; 30).</summary>
        public static int Stage(float condition) => condition < VeryWorn ? 2 : condition < Worn ? 1 : 0;

        /// <summary>A faded colour: toward its own grey and dust, a little darker (testable).</summary>
        public static Color Fade(Color c, int stage)
        {
            if (stage <= 0) return c;
            float g = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
            var dull = Color.Lerp(new Color(g, g, g), Dust, 0.5f);
            float t = stage == 1 ? 0.35f : 0.65f;
            var f = Color.Lerp(c, dull, t) * (stage == 1 ? 0.95f : 0.85f);
            f.a = c.a;
            return f;
        }

        public static float Smoothness(float s, int stage) => stage <= 0 ? s : s * (stage == 1 ? 0.5f : 0.2f);

        /// <summary>SYS-003: 0 = a good net, 1 = frayed (below 35 % left), 2 = none (worn through).</summary>
        public static int NetStage(float net) => net <= 0f ? 2 : net < FrayedNet ? 1 : 0;
        public const float FrayedNet = 35f;

        /// <summary>Detail tiles per UV unit on worn materials (the models' UVs are about 1 per metre).</summary>
        const float DetailTiling = 1f;

        /// <summary>Contrast of the scuffs (URP "scaled" detail): Codex's maps are subtle, so they are pushed to read at
        /// hall-camera distance (tuned in Play Mode on the tables: 3 light, 3.5 heavy).</summary>
        public const float LightScuffs = 3f, HeavyScuffs = 3.5f;

        static Texture2D _light, _heavy, _normal, _netWorn;
        static bool _loaded;

        static void LoadTextures()
        {
            if (_loaded) return;
            _loaded = true;
            _light = Resources.Load<Texture2D>("Wear/wear_detail_light");
            _heavy = Resources.Load<Texture2D>("Wear/wear_detail_heavy");
            _normal = Resources.Load<Texture2D>("Wear/wear_detail_normal");
            _netWorn = Resources.Load<Texture2D>("Wear/net_worn");
        }

        static bool IsNet(Material m) => m != null && m.name.StartsWith("Net");

        /// <summary>ART-020: the scuff / scratch detail maps on a worn variant (URP Lit detail inputs, scaled albedo).</summary>
        static void AddScuffs(Material w, int stage)
        {
            LoadTextures();
            var albedo = stage >= 2 ? _heavy : _light;
            if (albedo == null || !w.HasProperty("_DetailAlbedoMap")) return;
            w.SetTexture("_DetailAlbedoMap", albedo);
            w.SetTextureScale("_DetailAlbedoMap", new Vector2(DetailTiling, DetailTiling));
            w.SetFloat("_DetailAlbedoMapScale", stage >= 2 ? HeavyScuffs : LightScuffs);
            if (_normal != null && w.HasProperty("_DetailNormalMap"))
            {
                w.SetTexture("_DetailNormalMap", _normal);
                w.SetFloat("_DetailNormalMapScale", stage >= 2 ? 1f : 0.6f);
            }
            w.EnableKeyword("_DETAIL_SCALED"); // _DETAIL_MULX2 ignores the scale
        }

        static readonly Dictionary<Material, Material[]> Variants = new Dictionary<Material, Material[]>();
        static readonly Dictionary<Material, Material> Originals = new Dictionary<Material, Material>();

        /// <summary>The unworn material behind a (possibly) worn variant.</summary>
        public static Material Original(Material m) => m != null && Originals.TryGetValue(m, out var o) ? o : m;

        public static Material For(Material m, int stage)
        {
            var o = Original(m);
            if (o == null || stage <= 0) return o;
            if (!Variants.TryGetValue(o, out var v)) Variants[o] = v = new Material[3];
            if (v[stage] == null)
            {
                var w = new Material(o) { name = $"{o.name}_Worn{stage}" };
                if (w.HasProperty("_BaseColor")) w.SetColor("_BaseColor", Fade(w.GetColor("_BaseColor"), stage));
                if (w.HasProperty("_Smoothness")) w.SetFloat("_Smoothness", Smoothness(w.GetFloat("_Smoothness"), stage));
                AddScuffs(w, stage); // ART-020
                v[stage] = w;
                Originals[w] = o;
            }
            return v[stage];
        }

        static readonly Dictionary<Material, Material[]> NetVariants = new Dictionary<Material, Material[]>();

        /// <summary>SYS-003: the net material for a net stage: the original, frayed (ART-020 texture), or invisible.</summary>
        public static Material ForNet(Material m, int netStage)
        {
            var o = Original(m);
            if (o == null || netStage <= 0) return o;
            if (!NetVariants.TryGetValue(o, out var v)) NetVariants[o] = v = new Material[3];
            if (v[netStage] == null)
            {
                LoadTextures();
                var w = new Material(o) { name = $"{o.name}_Net{netStage}" };
                if (netStage == 1 && _netWorn != null && w.HasProperty("_BaseMap")) { w.SetTexture("_BaseMap", _netWorn); w.mainTexture = _netWorn; }
                if (netStage == 2 && w.HasProperty("_BaseColor")) { var c = w.GetColor("_BaseColor"); c.a = 0f; w.SetColor("_BaseColor", c); } // alpha clip: gone
                v[netStage] = w;
                Originals[w] = o;
            }
            return v[netStage];
        }

        /// <summary>Sets every renderer of an item view to the stage's materials (back to the originals at 0).</summary>
        public static void Apply(GameObject view, int stage) => Apply(view, stage, 0);

        /// <summary>As <see cref="Apply(GameObject,int)"/>; net materials follow <paramref name="netStage"/> instead.</summary>
        public static void Apply(GameObject view, int stage, int netStage)
        {
            if (view == null) return;
            foreach (var r in view.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var target = IsNet(Original(mats[i])) ? ForNet(mats[i], netStage) : For(mats[i], stage);
                    if (target != mats[i]) { mats[i] = target; changed = true; }
                }
                if (changed) r.sharedMaterials = mats;
            }
        }
    }
}
