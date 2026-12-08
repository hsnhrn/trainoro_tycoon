using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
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
            Debug.Log($"[Trainoro] Hall wall: {removed} triangles out of {mesh.name} ({mf.name}).");
            return removed;
        }
    }
}
