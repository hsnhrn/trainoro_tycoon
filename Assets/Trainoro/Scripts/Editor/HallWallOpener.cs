using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using Trainoro.Simulation;
using UnityEngine;

namespace Trainoro.EditorTools
{
    /// <summary>
    /// ROOM-003: the hall's wall towards the building plot is no longer baked. The player puts hall doors anywhere in it,
    /// so <see cref="RoomsView"/> builds it at runtime with a gap at each one. This step takes the baked wall out of the
    /// scene, and can be run again safely:
    /// <list type="bullet">
    /// <item>its inner face, wainscot and skirting go from the merged hall-kit meshes (the vent grilles stay);</item>
    /// <item>the old door's frame and leaf go;</item>
    /// <item>its façade face goes from the club's wall mesh;</item>
    /// <item>its blockout colliders go;</item>
    /// <item>the equipment block in front of the old door goes (each hall door keeps its own floor free now).</item>
    /// </list>
    /// RoomsView then gets the hall's wall materials and builds the wall. The builders run this again after a rebuild.
    /// </summary>
    public static partial class TrainingHallBuilder
    {
        [MenuItem("Trainoro/Rooms/Open Hall Wall Towards The Plot (ROOM-003)")]
        public static void OpenHallWallTowardsPlot()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[Trainoro] Leave Play Mode first."); return; }
            var view = UnityEngine.Object.FindFirstObjectByType<TrainingHallView>();
            var rooms = view != null ? view.GetComponent<RoomsView>() : null;
            if (rooms == null || !view.hasRoomPlot) { Debug.LogError("[Trainoro] No hall with a building plot and RoomsView in the open scene."); return; }
            int removed = StripHallWall(view);

            var kit = view.transform.Find("Shell/HallKit");
            Material Mat(string mesh) => kit != null && kit.Find(mesh) is Transform t && t.TryGetComponent<MeshRenderer>(out var r) ? r.sharedMaterial : null;
            Undo.RecordObject(rooms, "Open hall wall");
            rooms.hallWallMaterial = Mat("Mesh_Wall");
            rooms.hallWainscotMaterial = Mat("Mesh_Wainscot");
            rooms.hallSkirtingMaterial = Mat("Mesh_Metal");
            rooms.buildHallWall = true;
            EditorUtility.SetDirty(rooms);

            // The old door's equipment block: each hall door keeps its own floor free now (FacilityState).
            var plot = view.Plot;
            int y0 = 2 * plot.doorY0 + plot.hallCellShift, y1 = 2 * plot.doorY1 + plot.hallCellShift;
            int blocks = view.blockedAreas.RemoveAll(b => b.x == 0 && b.y < y1 && b.YMax > y0);
            EditorUtility.SetDirty(view);

            EditorSceneManager.MarkSceneDirty(view.gameObject.scene);
            EditorSceneManager.SaveScene(view.gameObject.scene);
            Debug.Log($"[Trainoro] Hall wall towards the plot opened: {removed} baked triangles / colliders removed, {blocks} equipment block(s) removed. RoomsView builds the wall now.");
        }

        /// <summary>After a builder rebuilt the hall or its façade: take the wall out again if RoomsView builds it.</summary>
        static void ReopenHallWallIfBuiltAtRuntime(Transform root)
        {
            var view = root != null ? root.GetComponent<TrainingHallView>() : null;
            var rooms = view != null ? view.GetComponent<RoomsView>() : null;
            if (rooms == null || !rooms.buildHallWall || !view.hasRoomPlot) return;
            int n = StripHallWall(view);
            foreach (var side in rooms.builtHallWalls) n += StripSideWall(view, side); // DR-048
            if (n > 0) Debug.Log($"[Trainoro] Hall wall towards the plot: {n} rebuilt baked parts removed again (RoomsView builds it).");
        }

        static int StripHallWall(TrainingHallView view)
        {
            var root = view.transform;
            var plot = view.roomPlot;
            float xOut = view.plotOrigin.x + plot.width;        // façade plane
            float xIn = view.gridOrigin.x - 0.5f;               // hall inner face
            float zA = view.plotOrigin.y + plot.hallY0, zB = view.plotOrigin.y + plot.hallY1;
            float zDoor = view.plotOrigin.y + (plot.doorY0 + plot.doorY1) / 2f;
            int removed = 0;

            bool OnInnerFace(Vector3 p) => Mathf.Abs(p.x - xIn) < 0.006f && p.z > zA - 0.002f && p.z < zB + 0.002f;
            bool InOldDoor(Vector3 p) => p.x > xIn - 0.15f && p.x < xIn + 0.85f && Mathf.Abs(p.z - zDoor) < 1.05f && p.y < 2.62f;

            var kit = root.Find("Shell/HallKit");
            if (kit != null)
                foreach (var mf in kit.GetComponentsInChildren<MeshFilter>(true))
                {
                    switch (mf.name)
                    {
                        case "Mesh_Wall":
                        case "Mesh_Wainscot":
                            removed += Strip(mf, OnInnerFace);
                            break;
                        case "Mesh_Metal":
                            removed += Strip(mf, p => OnInnerFace(p) && p.y < 0.101f || InOldDoor(p)); // skirting, old door frame
                            break;
                        case "Mesh_Wood":
                        case "Mesh_Glass":
                            removed += Strip(mf, InOldDoor); // old door leaf
                            break;
                    }
                }

            // Façade face of this wall (the parapet's inner face and top stay).
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                if (mf.name == "Club_Walls")
                    removed += Strip(mf, p => Mathf.Abs(p.x - xOut) < 0.006f && p.z > zA - 0.45f && p.z < zB + 0.45f);

            // Blockout colliders of the wall and the old door.
            foreach (var name in new[] { "Wall_West_A", "Wall_West_B", "Wall_West_Lintel", "Wainscot_West_A", "Wainscot_West_B", "DoorFrame" })
            {
                var t = root.Find("Shell/Walls/" + name);
                if (t == null) continue;
                Undo.DestroyObjectImmediate(t.gameObject);
                removed++;
            }
            if (removed > 0) AssetDatabase.SaveAssets();
            return removed;
        }

        // ---------------------------------------------------------------- DR-048: plots on the first hall's other free sides

        [MenuItem("Trainoro/Rooms/Open Side Plots At The First Hall (DR-048)")]
        public static void OpenFirstHallSidePlots()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[Trainoro] Leave Play Mode first."); return; }
            var view = UnityEngine.Object.FindFirstObjectByType<TrainingHallView>();
            var rooms = view != null ? view.GetComponent<RoomsView>() : null;
            if (rooms == null || !view.hasRoomPlot || view.gameObject.scene.name != "TrainingHall")
            { Debug.LogError("[Trainoro] Open the TrainingHall scene (the first hall, with its building plot) first."); return; }
            ConfigureFirstHallSidePlots(view, rooms);
            int removed = 0;
            foreach (var side in rooms.builtHallWalls) removed += StripSideWall(view, side);
            EditorSceneManager.MarkSceneDirty(view.gameObject.scene);
            EditorSceneManager.SaveScene(view.gameObject.scene);
            Debug.Log($"[Trainoro] First hall: plots east and south ({removed} baked triangles / colliders of those walls removed; RoomsView builds them). Rebuild the surroundings and bake lighting.");
        }

        /// <summary>The first hall's east and south plots, and what RoomsView needs to build those walls: the south wall's
        /// window bays (2 m, sill 1.2 m, transom 4 m) and the east wall's vent grilles (they stay baked).</summary>
        static void ConfigureFirstHallSidePlots(TrainingHallView view, RoomsView rooms)
        {
            Undo.RecordObject(view, "Side plots");
            view.sidePlots = new List<SidePlotSpec>();
            foreach (var s in FirstHallSidePlots)
                view.sidePlots.Add(new SidePlotSpec { plot = s.plot, origin = s.origin, hallShift = s.hallShift });
            EditorUtility.SetDirty(view);

            var kit = view.transform.Find("Shell/HallKit");
            Material Mat(string mesh) => kit != null && kit.Find(mesh) is Transform t && t.TryGetComponent<MeshRenderer>(out var r) ? r.sharedMaterial : null;
            Undo.RecordObject(rooms, "Side plots");
            if (rooms.hallWallMaterial == null) rooms.hallWallMaterial = Mat("Mesh_Wall");
            if (rooms.hallWainscotMaterial == null) rooms.hallWainscotMaterial = Mat("Mesh_Wainscot");
            if (rooms.hallSkirtingMaterial == null) rooms.hallSkirtingMaterial = Mat("Mesh_Metal");
            rooms.hallGlassMaterial = Mat("Mesh_Glass");
            rooms.hallWindowFrameMaterial = Mat("Mesh_Metal");
            rooms.builtHallWalls = new List<PlotSide> { PlotSide.East, PlotSide.South };
            rooms.hallWallOpenings = new List<RoomsView.HallWallOpening>();
            for (int i = 0; i < 11; i++)
                rooms.hallWallOpenings.Add(new RoomsView.HallWallOpening { side = PlotSide.South, centre = -10f + 2f * i, width = 2f, sill = 1.2f, head = 4f });
            foreach (var z in new[] { -6f, 6f })
                rooms.hallWallOpenings.Add(new RoomsView.HallWallOpening { side = PlotSide.East, centre = z, width = 0.9f, sill = 4.72f, head = 5.28f, vent = true });
            EditorUtility.SetDirty(rooms);
        }

        /// <summary>
        /// Takes a baked side wall of the first hall out (RoomsView builds it at runtime): its inner face, wainscot and
        /// skirting; on the south wall the whole window band (glass, frames, sill, transom); its façade face; its blockout
        /// colliders. The east wall's vent grilles and the hall's corner trims stay. Safe to run again.
        /// </summary>
        static int StripSideWall(TrainingHallView view, PlotSide side)
        {
            var root = view.transform;
            const float cell = HallLayout.CellSize;
            bool alongX = side == PlotSide.South || side == PlotSide.North;
            float inner = side == PlotSide.East ? view.gridOrigin.x + view.gridSize.x * cell + 0.5f
                        : side == PlotSide.West ? view.gridOrigin.x - 0.5f
                        : side == PlotSide.South ? view.gridOrigin.z - 0.5f : view.gridOrigin.z + view.gridSize.y * cell + 0.5f;
            float outward = side == PlotSide.East || side == PlotSide.North ? 1f : -1f;
            float outer = inner + outward * 0.35f;
            float a0 = alongX ? view.gridOrigin.x - 0.5f : view.gridOrigin.z - 0.5f;
            float a1 = alongX ? view.gridOrigin.x + view.gridSize.x * cell + 0.5f : view.gridOrigin.z + view.gridSize.y * cell + 0.5f;
            float Perp(Vector3 p) => alongX ? p.z : p.x;
            float Along(Vector3 p) => alongX ? p.x : p.z;
            bool OnInnerFace(Vector3 p) => Mathf.Abs(Perp(p) - inner) < 0.006f && Along(p) > a0 - 0.002f && Along(p) < a1 + 0.002f;
            // The south window band: everything within 0.12 m of the inner face between the corners, up to the wall top.
            bool InBand(Vector3 p) => Mathf.Abs(Perp(p) - inner) < 0.12f && Along(p) > a0 - 0.06f && Along(p) < a1 + 0.06f && p.y < 6.001f;
            // KI-075: the windows' sill ledge on top of the wainscot sticks 0.145 m into the hall, past the band; left in, it ran
            // across the doors of the rooms built against that wall. RoomsView draws a ledge under each window it builds.
            bool OnLedge(Vector3 p)
            {
                float into = (inner - Perp(p)) * outward; // metres from the inner face into the hall (negative: inside the wall)
                return into > -0.12f && into < 0.2f && Along(p) > a0 - 0.06f && Along(p) < a1 + 0.06f && p.y > 1.1f && p.y < 1.25f;
            }
            bool windows = side == PlotSide.South;
            int removed = 0;

            var kit = root.Find("Shell/HallKit");
            if (kit != null)
                foreach (var mf in kit.GetComponentsInChildren<MeshFilter>(true))
                {
                    switch (mf.name)
                    {
                        case "Mesh_Wall":
                        case "Mesh_Wainscot":
                            removed += Strip(mf, OnInnerFace);
                            break;
                        case "Mesh_Metal":
                            removed += Strip(mf, windows ? (p => InBand(p) || OnLedge(p)) : (Func<Vector3, bool>)(p => OnInnerFace(p) && p.y < 0.101f || OnLedge(p)));
                            break;
                        case "Mesh_Glass":
                            if (windows) removed += Strip(mf, InBand);
                            break;
                    }
                }

            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                if (mf.name == "Club_Walls")
                    removed += Strip(mf, p => Mathf.Abs(Perp(p) - outer) < 0.006f && Along(p) > a0 - 0.4f && Along(p) < a1 + 0.4f);

            string[] colliders = side == PlotSide.South ? new[] { "Wall_South_Lower", "Wall_South_Upper", "Windows" }
                               : side == PlotSide.East ? new[] { "Wall_East", "Wainscot_East" }
                               : side == PlotSide.North ? new[] { "Wall_North", "Wainscot_North" } : new string[0];
            foreach (var name in colliders)
            {
                var t = root.Find("Shell/Walls/" + name);
                if (t == null) continue;
                Undo.DestroyObjectImmediate(t.gameObject);
                removed++;
            }
            if (removed > 0) AssetDatabase.SaveAssets();
            return removed;
        }

        /// <summary>Removes the triangles whose three corners (world space) all match; returns how many went.</summary>
        static int Strip(MeshFilter mf, Func<Vector3, bool> match)
        {
            var mesh = mf.sharedMesh;
            if (mesh == null || !mesh.isReadable) return 0;
            var v = mesh.vertices;
            var toWorld = mf.transform.localToWorldMatrix;
            int removed = 0;
            var subs = new List<int[]>();
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var tris = mesh.GetTriangles(s);
                var keep = new List<int>(tris.Length);
                for (int i = 0; i < tris.Length; i += 3)
                {
                    if (match(toWorld.MultiplyPoint3x4(v[tris[i]])) && match(toWorld.MultiplyPoint3x4(v[tris[i + 1]])) && match(toWorld.MultiplyPoint3x4(v[tris[i + 2]])))
                    { removed++; continue; }
                    keep.Add(tris[i]); keep.Add(tris[i + 1]); keep.Add(tris[i + 2]);
                }
                subs.Add(keep.ToArray());
            }
            if (removed == 0) return 0;
            for (int s = 0; s < subs.Count; s++) mesh.SetTriangles(subs[s], s);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            // Nothing left (the first hall's glass was all in its south windows): the lightmapper crashes packing an empty
            // mesh (xatlas, 2026-12-09), so it leaves the bake and the view.
            int left = 0; foreach (var sub in subs) left += sub.Length;
            if (left == 0 && mf.TryGetComponent<MeshRenderer>(out var mr))
            {
                mr.enabled = false;
                GameObjectUtility.SetStaticEditorFlags(mf.gameObject, GameObjectUtility.GetStaticEditorFlags(mf.gameObject) & ~StaticEditorFlags.ContributeGI);
                EditorUtility.SetDirty(mf.gameObject);
            }
            Debug.Log($"[Trainoro] Hall wall: {removed} triangles out of {mesh.name} ({mf.name}).");
            return removed;
        }
    }
}
