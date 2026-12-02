using System.Collections.Generic;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// ART-003 (KI-037): worn equipment looks worn. Below 60 % condition an item's materials fade toward a dusty grey
    /// and lose their gloss; below 30 % more so. Faded variants are made once per source material and stage and shared,
    /// so batching is unchanged. Placeholder look until a scuff texture exists (Codex, later).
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
                v[stage] = w;
                Originals[w] = o;
            }
            return v[stage];
        }

        /// <summary>Sets every renderer of an item view to the stage's materials (back to the originals at 0).</summary>
        public static void Apply(GameObject view, int stage)
        {
            if (view == null) return;
            foreach (var r in view.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var target = For(mats[i], stage);
                    if (target != mats[i]) { mats[i] = target; changed = true; }
                }
                if (changed) r.sharedMaterials = mats;
            }
        }
    }
}
