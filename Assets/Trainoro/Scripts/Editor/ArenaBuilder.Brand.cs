using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Trainoro.EditorTools
{
    /// <summary>
    /// BRAND-001 (DR-136): Trainoro's barriers round an arena's court: six of the sixteen, never two side by side. The print is
    /// one mesh for the whole arena just in front of the barriers. Props are lit by the probes, so a finished arena
    /// gets them without a new bake (<see cref="AddTrainoroBarriers"/>).
    /// </summary>
    public static partial class TrainingHallBuilder
    {
        const string BrandName = "TrainoroBarriers";

        /// <summary>For a batch editor: puts the prints into the three finished arenas.</summary>
        [MenuItem("Trainoro/Arenas/Add Trainoro barriers (no bake)")]
        public static void AddTrainoroBarriers()
        {
            LoadMaterials();
            foreach (var w in new[] { "Regional", "National", "International" })
            {
                var scene = EditorSceneManager.OpenScene($"{ArenaFolder}/Arena_{w}.unity", OpenSceneMode.Additive);
                foreach (var root in scene.GetRootGameObjects())
                {
                    var info = root.GetComponent<ArenaInfo>();
                    if (info != null) BrandBarriers(root.transform.Find("Props"), w == "International");
                }
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                EditorSceneManager.CloseScene(scene, true);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>For a batch editor (-executeMethod ... -quit): texture settings, shirt places and barriers.</summary>
        public static void BuildBrand()
        {
            foreach (var n in new[] { "TrainoroBarrier", "TrainoroShirt" })
            {
                var t = (TextureImporter)AssetImporter.GetAtPath($"Assets/Trainoro/Resources/Decor/{n}.png");
                t.mipmapEnabled = true; t.anisoLevel = 4; t.wrapMode = TextureWrapMode.Clamp; t.textureCompression = TextureImporterCompression.CompressedHQ;
                t.SaveAndReimport();
            }
            CharacterBuilder.UpdatePrintPlaces();
            AddTrainoroBarriers();
        }

        /// <summary>Which print the <paramref name="k"/>th barrier of a side has: 0 the name, 1 the address, −1 none.</summary>
        static int BrandPrint(bool longSide, int k, float side) =>
            !longSide ? (k == 1 ? (side < 0f ? 0 : 1) : -1) : side > 0f ? (k == 0 ? 0 : k == 3 ? 1 : -1) : (k == 1 ? 1 : k == 4 ? 0 : -1);

        static void BrandBarriers(Transform props, bool led)
        {
            var old = props.Find(BrandName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            void Side(bool longSide, int count)
            {
                for (int k = 0; k < count; k++)
                    foreach (float s in new[] { -1f, 1f })
                    {
                        int print = BrandPrint(longSide, k, s);
                        if (print < 0) continue;
                        var at = longSide ? new Vector3(-4f + 2f * k, 0f, s * CourtZ) : new Vector3(s * CourtX, 0f, -2f + 2f * k);
                        var barrier = BarrierAt(props, at);
                        if (barrier == null) { Debug.LogError($"[Trainoro] No barrier at {at}."); continue; }
                        if (led) foreach (var t in barrier.GetComponentsInChildren<TMPro.TextMeshPro>(true)) Object.DestroyImmediate(t.gameObject);
                        float w = 1.88f, h = 0.58f, y = 0.37f, half = 0.045f, mid = 0f;
                        if (!led) { (mid, half, y) = Cloth(barrier, longSide); mid -= longSide ? at.z : at.x; w = 1.66f; h = 0.51f; }
                        foreach (float face in new[] { -1f, 1f })
                        {
                            var normal = (longSide ? Vector3.forward : Vector3.right) * face;
                            BarrierPrint.Quad(at + Vector3.up * y + (longSide ? Vector3.forward : Vector3.right) * mid + normal * (half + 0.004f), normal, w, h, print, v, n, uv, tri);
                        }
                    }
            }
            Side(true, 5); Side(false, 3);
            var m = new Mesh { name = led ? "Arena_TrainoroLed" : "Arena_Trainoro" };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateBounds();
            var go = Child(BrandName, props).gameObject;
            go.AddComponent<MeshFilter>().sharedMesh = SaveMesh(m, $"{SiteMeshFolder}/{m.name}.asset");
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = BrandMaterial(led);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Where the cloth stands across the barrier (its feet reach further on one side): place, half thickness, middle height; in the arena's metres.</summary>
        static (float mid, float half, float y) Cloth(Transform barrier, bool longSide)
        {
            var props = barrier.parent;
            float lo = float.MaxValue, hi = float.MinValue, top = 0f, low = float.MaxValue;
            var points = new List<Vector3>();
            foreach (var f in barrier.GetComponentsInChildren<MeshFilter>()) foreach (var p in f.sharedMesh.vertices) points.Add(props.InverseTransformPoint(f.transform.TransformPoint(p)));
            foreach (var p in points) top = Mathf.Max(top, p.y);
            foreach (var p in points) if (p.y > top * 0.5f) { float d = longSide ? p.z : p.x; lo = Mathf.Min(lo, d); hi = Mathf.Max(hi, d); }
            float mid = (lo + hi) / 2f, x0 = longSide ? barrier.localPosition.x : barrier.localPosition.z;
            // The frame's lower bar, away from the feet.
            foreach (var p in points) if (Mathf.Abs((longSide ? p.x : p.z) - x0) < 0.5f && Mathf.Abs((longSide ? p.z : p.x) - mid) < 0.05f) low = Mathf.Min(low, p.y);
            if (low > top) low = 0.1f;
            Debug.Log($"[Trainoro] Cloth of {barrier.name} at {barrier.localPosition}: across {lo:0.000} to {hi:0.000}, height {low:0.000} to {top:0.000}");
            return (mid, (hi - lo) / 2f, (low + top) / 2f);
        }

        static Transform BarrierAt(Transform props, Vector3 at)
        {
            foreach (Transform t in props)
                if (t.name.EndsWith("Barrier") && (t.localPosition - at).sqrMagnitude < 0.01f) return t;
            return null;
        }

        static Material BrandMaterial(bool led)
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Trainoro/Resources/Decor/TrainoroBarrier.png");
            // A lit board is a dark screen whose picture glows; a cloth one takes the light of the hall.
            var m = Mat(led ? "Arena_TrainoroLed" : "Arena_Trainoro", led ? new Color(0.25f, 0.25f, 0.25f) : Color.white, led ? 0.4f : 0.1f, 0f, false, led ? new Color(0.85f, 0.85f, 0.85f) : (Color?)null);
            m.SetTexture("_BaseMap", tex);
            if (led) m.SetTexture("_EmissionMap", tex);
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
