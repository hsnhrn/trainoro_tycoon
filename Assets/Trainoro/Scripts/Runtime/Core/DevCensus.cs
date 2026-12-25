using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;

namespace Trainoro
{
    /// <summary>
    /// KI-127: what is drawn and what fills the memory, as text. Development builds log it once with the options-file switch
    /// <c>-exp census</c> (DevStats). Draws = materials of the renderers the camera or a light sees.
    /// </summary>
    public static class DevCensus
    {
        public static IEnumerable<string> Lines()
        {
            var groups = new Dictionary<string, (int r, int d, int s, long t)>();
            int draws = 0, casters = 0;
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.isVisible || r.forceRenderingOff) continue;
                int d = 0; foreach (var m in r.sharedMaterials) if (m != null) d++;
                bool shadow = r.shadowCastingMode != ShadowCastingMode.Off;
                var mesh = r is SkinnedMeshRenderer sk ? sk.sharedMesh : r.TryGetComponent<MeshFilter>(out var f) ? f.sharedMesh : null;
                long tris = 0; if (mesh != null) for (int i = 0; i < mesh.subMeshCount; i++) tris += mesh.GetIndexCount(i) / 3;
                string k = Group(r);
                groups.TryGetValue(k, out var g);
                groups[k] = (g.r + 1, g.d + d, g.s + (shadow ? d : 0), g.t + tris);
                draws += d; if (shadow) casters += d;
            }
            yield return $"draws {draws} shadow {casters}";
            foreach (var g in groups.OrderByDescending(x => x.Value.d + x.Value.s).Take(45))
                yield return $"D {g.Key}: renderers {g.Value.r} draws {g.Value.d} shadow {g.Value.s} tris {g.Value.t}";

            yield return $"mem used {Profiler.GetTotalAllocatedMemoryLong() >> 20} reserved {Profiler.GetTotalReservedMemoryLong() >> 20} mono {Profiler.GetMonoUsedSizeLong() >> 20} gfx {Profiler.GetAllocatedMemoryForGraphicsDriver() >> 20} MB";
            foreach (var line in Kind<Texture>()) yield return line;
            foreach (var line in Kind<Mesh>()) yield return line;
            foreach (var line in Kind<AnimationClip>()) yield return line;
            foreach (var line in Kind<AudioClip>()) yield return line;
            foreach (var line in Kind<Material>()) yield return line;
            foreach (var line in Kind<Shader>()) yield return line;
            foreach (var line in Kind<GameObject>()) yield return line;
            foreach (var line in Kind<Component>()) yield return line;
            var types = new Dictionary<string, int>();
            foreach (var c in Resources.FindObjectsOfTypeAll<Component>()) { types.TryGetValue(c.GetType().Name, out int n); types[c.GetType().Name] = n + 1; }
            yield return "components " + string.Join(" ", types.OrderByDescending(x => x.Value).Take(25).Select(x => x.Key + "=" + x.Value));
        }

        static IEnumerable<string> Kind<T>() where T : Object
        {
            var all = Resources.FindObjectsOfTypeAll<T>();
            var sizes = new Dictionary<string, (int n, long b)>();
            long total = 0;
            foreach (var o in all)
            {
                long b = Profiler.GetRuntimeMemorySizeLong(o);
                total += b;
                string k = string.IsNullOrEmpty(o.name) ? "(no name)" : System.Text.RegularExpressions.Regex.Replace(o.name, @"[_ ]?\d+$", "#");
                if (o is Texture t) k += $" {t.width}x{t.height} {t.graphicsFormat}{(t.isReadable ? " RW" : "")}";
                sizes.TryGetValue(k, out var s); sizes[k] = (s.n + 1, s.b + b);
            }
            yield return $"M {typeof(T).Name}: {all.Length} objects {total / 1048576f:0.0} MB";
            if (typeof(T) == typeof(GameObject) || typeof(T) == typeof(Component) || typeof(T) == typeof(Material)) yield break;
            foreach (var s in sizes.OrderByDescending(x => x.Value.b).Take(typeof(T) == typeof(Texture) ? 40 : 20))
                yield return $"M   {s.Key}: {s.Value.n} x, {s.Value.b / 1048576f:0.00} MB";
        }

        static string Group(Renderer r)
        {
            var person = r.GetComponentInParent<Person>();
            if (person != null) return "person/" + Strip(r.name);
            var t = r.transform;
            var item = r.GetComponentInParent<PlacedItemView>();
            string addon = null; for (var p = t; p != null; p = p.parent) if (p.name.StartsWith("Addon_")) addon = p.name;
            if (addon != null) return "item/" + addon;
            if (item != null) return "item/" + Strip(item.name);
            var sb = new StringBuilder(); int depth = 0;
            var path = new List<string>(); for (var p = t; p != null; p = p.parent) path.Insert(0, Strip(p.name));
            foreach (var n in path) { if (depth++ == 4) break; if (sb.Length > 0) sb.Append('/'); sb.Append(n); }
            return sb.ToString();
        }

        static string Strip(string s) => System.Text.RegularExpressions.Regex.Replace(s, @"[_ ]?\(?\d+\)?(\(Clone\))?$|\(Clone\)$", "");
    }
}
