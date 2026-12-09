using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Trainoro.EditorTools
{
    /// <summary>
    /// M6 step 8: baked lighting for the hall and the annex (ArtDirection: daylight + bright, even sports lighting).
    /// <list type="bullet">
    /// <item>Sun: Mixed / Baked Indirect: direct light and shadows stay realtime (tables and people move), its bounce is baked.</item>
    /// <item>Ceiling LED panels: baked rectangle area lights (no realtime cost); they replace the 4 realtime court spots + fill.</item>
    /// <item>Static shell (floors, walls, annex) gets lightmaps; people and placed equipment get light probes.</item>
    /// </list>
    /// Menu: Trainoro → Bake Lighting. Re-run after Update Hall Shell / Update Annex / Build Training Hall.
    /// </summary>
    public static partial class TrainingHallBuilder
    {
        const string LightingSettingsPath = "Assets/Trainoro/Scenes/TrainingHall_Lighting.lighting";
        const string PanelPrefix = "LedPanel_";
        const float HallPanelIntensity = 4.2f, AnnexPanelIntensity = 2.6f;
        static readonly Color PanelColor = new Color(1f, 0.97f, 0.93f); // neutral-warm LED (~4500 K)
        static double _bakeStart;

        [MenuItem("Trainoro/Bake Lighting")]
        public static void BakeLighting()
        {
            if (Lightmapping.isRunning) { Debug.LogWarning("[Trainoro] A bake is already running."); return; }
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[Trainoro] Leave Play Mode before baking."); return; }
            if (!SetupBakedLighting()) return;
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Lightmapping.bakeCompleted -= OnBakeCompleted;
            Lightmapping.bakeCompleted += OnBakeCompleted;
            _bakeStart = EditorApplication.timeSinceStartup;
            if (!Lightmapping.BakeAsync()) Debug.LogError("[Trainoro] The lighting bake did not start.");
            else Debug.Log("[Trainoro] Lighting bake started.");
        }

        static void OnBakeCompleted()
        {
            Lightmapping.bakeCompleted -= OnBakeCompleted;
            var maps = LightmapSettings.lightmaps;
            long bytes = 0;
            var sizes = new List<string>();
            foreach (var m in maps)
                if (m.lightmapColor != null)
                {
                    bytes += Profiler.GetRuntimeMemorySizeLong(m.lightmapColor);
                    sizes.Add($"{m.lightmapColor.width}×{m.lightmapColor.height} {m.lightmapColor.format}");
                }
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            int probes = LightmapSettings.lightProbes != null ? LightmapSettings.lightProbes.count : 0;
            Debug.Log($"[Trainoro] Lighting baked in {EditorApplication.timeSinceStartup - _bakeStart:F0} s: {maps.Length} lightmap(s) " +
                      $"[{string.Join(", ", sizes)}], {bytes / 1024f / 1024f:F1} MB in the editor, {probes} light probes. Scene saved.");
        }

        /// <summary>Lights, static flags, probes and lighting settings for the bake (no bake itself). Idempotent.</summary>
        public static bool SetupBakedLighting()
        {
            var root = GameObject.Find(RootName);
            if (root == null) { Debug.LogError("[Trainoro] TrainingHall not found: build the hall first."); return false; }
            var lighting = root.transform.Find("Lighting");
            if (lighting == null) lighting = Child("Lighting", root.transform);

            // Old realtime court spots / fill and earlier panels go; panels are rebuilt below.
            for (int i = lighting.childCount - 1; i >= 0; i--)
            {
                var c = lighting.GetChild(i);
                if (c.GetComponent<Light>() != null || c.name.StartsWith(PanelPrefix) || c.name == "Probes")
                    Object.DestroyImmediate(c.gameObject);
            }

            // Sun: realtime direct light + shadows, baked bounce.
            foreach (var lt in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (lt.type == LightType.Directional) lt.lightmapBakeType = LightmapBakeType.Mixed;

            // Hall: 3 × 2 LED panels just under the wall top (no ceiling: the camera looks in from above).
            float y = HallHeight - 0.2f;
            int n = 0;
            foreach (var x in new[] { -7.3f, 0f, 7.3f })
                foreach (var z in new[] { -3.5f, 3.5f })
                    Panel(lighting, $"{PanelPrefix}Hall_{++n}", new Vector3(x, y, z), new Vector2(4f, 2f), HallPanelIntensity);

            // Annex (west of the hall, 3 m high): reception z −7…1, changing room z 1…7 (ART-003 layout.json).
            var annex = root.transform.Find(AnnexRootName);
            if (annex != null)
            {
                Panel(lighting, $"{PanelPrefix}Reception", new Vector3(-14f, 2.85f, -3f), new Vector2(3f, 2f), AnnexPanelIntensity);
                Panel(lighting, $"{PanelPrefix}Changing", new Vector3(-14f, 2.85f, 4f), new Vector2(3f, 1.5f), AnnexPanelIntensity);
            }

            // SITE-001 neighbour wing (badminton, 7 m): 2 × 2 panels.
            var neighbour = root.transform.Find(SurroundingsRootName + "/Neighbour");
            if (neighbour != null)
            {
                int k = 0;
                foreach (var x in new[] { -5f, 5f })
                    foreach (var z in new[] { 13.5f, 22.5f })
                        Panel(lighting, $"{PanelPrefix}Neighbour_{++k}", new Vector3(x, 6.8f, z), new Vector2(4f, 2f), HallPanelIntensity);
            }

            MarkStaticForBake(root.transform);
            BuildProbes(lighting, annex != null, neighbour != null);
            Lightmapping.lightingSettings = GetOrCreateLightingSettings();
            return true;
        }

        static void Panel(Transform parent, string name, Vector3 pos, Vector2 size, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // area lights shine along +Z: face down
            var l = go.AddComponent<Light>();
            l.type = LightType.Rectangle;
            l.areaSize = size;
            l.intensity = intensity;
            l.color = PanelColor;
            l.lightmapBakeType = LightmapBakeType.Baked;
            l.shadows = LightShadows.Soft;
        }

        /// <summary>
        /// Floors, banner and shell receive lightmaps; glass doesn't (transparent: probes instead). The large outside
        /// ground gets few texels. Placed equipment and people are spawned at runtime and use probes.
        /// </summary>
        static void MarkStaticForBake(Transform root)
        {
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var go = r.gameObject;
                var flags = GameObjectUtility.GetStaticEditorFlags(go);
                bool glass = r.sharedMaterial != null && r.sharedMaterial.name.Contains("Glass");
                bool shell = IsUnder(r.transform, "Shell") || IsUnder(r.transform, AnnexRootName) || IsUnder(r.transform, "ClubBanner");
                if (!shell) continue;
                // An emptied mesh (a hall wall taken out: the first hall's door leaf, its south windows' glass) crashes
                // the lightmapper's UV packing (xatlas, 2026-12-09): keep it out of the bake.
                var mf = r.GetComponent<MeshFilter>();
                bool empty = mf == null || mf.sharedMesh == null || mf.sharedMesh.triangles.Length == 0;
                if (empty) { r.enabled = false; GameObjectUtility.SetStaticEditorFlags(go, flags & ~StaticEditorFlags.ContributeGI); continue; }
                if (glass) flags &= ~StaticEditorFlags.ContributeGI;
                else flags |= StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic;
                GameObjectUtility.SetStaticEditorFlags(go, flags);
                if (glass) continue;
                r.receiveGI = ReceiveGI.Lightmaps;
                var so = new SerializedObject(r);
                so.FindProperty("m_ScaleInLightmap").floatValue = go.name == "Ground" ? 0.05f : 1f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        static bool IsUnder(Transform t, string name)
        {
            for (var p = t; p != null; p = p.parent) if (p.name == name) return true;
            return false;
        }

        /// <summary>Probe grid at foot, chest and head height over the hall and the annex (people + placed equipment).</summary>
        static void BuildProbes(Transform lighting, bool annex, bool neighbour)
        {
            var go = new GameObject("Probes");
            go.transform.SetParent(lighting, false);
            var group = go.AddComponent<LightProbeGroup>();
            var pts = new List<Vector3>();
            float[] heights = { 0.3f, 1.3f, 2.5f };
            for (int ix = 0; ix < 15; ix++)
                for (int iz = 0; iz < 9; iz++)
                    foreach (var h in heights)
                        pts.Add(new Vector3(-10.5f + ix * 1.5f, h, -6.5f + iz * 1.625f));
            if (annex)
                for (int ix = 0; ix < 5; ix++)
                    for (int iz = 0; iz < 11; iz++)
                        foreach (var h in new[] { 0.3f, 1.3f, 2.4f })
                            pts.Add(new Vector3(-16.5f + ix * 1.25f, h, -6.5f + iz * 1.3f));
            // ROOM-001: the building plot (rooms are built at runtime: people and rooms use these probes).
            var view = lighting.parent != null ? lighting.parent.GetComponent<TrainingHallView>() : null;
            if (view != null && view.hasRoomPlot)
                for (float x = view.plotOrigin.x + 0.75f; x < view.plotOrigin.x + view.roomPlot.width; x += 1.5f)
                    for (float z = view.plotOrigin.y + 0.75f; z < view.plotOrigin.y + view.roomPlot.depth; z += 1.5f)
                        foreach (var h in heights) pts.Add(new Vector3(x, h, z));
            if (view != null && view.hasRoomPlot && view.sidePlots != null) // DR-048: the plots on the other sides
                foreach (var s in view.sidePlots)
                {
                    if (s == null || !s.plot.IsValid) continue;
                    for (float x = s.origin.x + 0.75f; x < s.origin.x + s.plot.width; x += 1.5f)
                        for (float z = s.origin.y + 0.75f; z < s.origin.y + s.plot.depth; z += 1.5f)
                            foreach (var h in heights) pts.Add(new Vector3(x, h, z));
                }
            if (neighbour) // SITE-001: badminton players next door
                for (int ix = 0; ix < 8; ix++)
                    for (int iz = 0; iz < 7; iz++)
                        foreach (var h in heights)
                            pts.Add(new Vector3(-10.5f + ix * 3f, h, 9.5f + iz * 2.83f));
            group.probePositions = pts.ToArray();
        }

        static LightingSettings GetOrCreateLightingSettings()
        {
            var s = AssetDatabase.LoadAssetAtPath<LightingSettings>(LightingSettingsPath);
            bool isNew = s == null;
            if (isNew) s = new LightingSettings { name = "TrainingHall_Lighting" };
            s.bakedGI = true;
            s.realtimeGI = false;
            s.mixedBakeMode = MixedLightingMode.IndirectOnly;          // sun direct + shadows stay realtime
            s.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
            s.lightmapResolution = 8f;                                  // texels per metre
            s.lightmapMaxSize = 1024;
            s.lightmapPadding = 2;
            s.directionalityMode = LightmapsMode.NonDirectional;        // cheaper on phones
            s.lightmapCompression = LightmapCompression.NormalQuality;
            s.ao = true;
            s.aoMaxDistance = 1f;
            s.aoExponentIndirect = 1f;
            s.aoExponentDirect = 0f;
            s.maxBounces = 2;
            s.directSampleCount = 32;
            s.indirectSampleCount = 256;
            s.environmentSampleCount = 256;
            s.filteringMode = LightingSettings.FilterMode.Auto;
            if (isNew) AssetDatabase.CreateAsset(s, LightingSettingsPath);
            else EditorUtility.SetDirty(s);
            return s;
        }
    }
}
