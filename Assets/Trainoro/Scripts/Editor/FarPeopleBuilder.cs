using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Trainoro.EditorTools
{
    /// <summary>PERF-003: makes the light meshes of <see cref="FarPeople"/> from the character prefabs, with Unity's own mesh simplifier.</summary>
    public static class FarPeopleBuilder
    {
        const string Folder = "Assets/Trainoro/Art/Characters/Far", ListPath = "Assets/Trainoro/Resources/Look/FarPeople.asset";
        /// <summary>The bodies in use (Member_A was replaced by Member_A_v2).</summary>
        public static readonly string[] Bodies = { "Member_A_v2", "Member_B", "Member_C", "Member_D", "Member_E",
            "Look_M1", "Look_M2", "Look_M3", "Look_M4", "Look_M5", "Look_M6", "Look_W1", "Look_W2", "Look_W3", "Look_W4", "Look_W5", "Look_M7", "Look_M8", "Coach_A", "Coach_B",
            "Coach_C", "Coach_D", "Coach_E", "Coach_F", "Coach_G", "Coach_H",
            "Staff_A", "Staff_B", "Staff_Cafe", "Staff_Cleaner", "Staff_Physio", "Staff_Reception" };

        [MenuItem("Trainoro/Build Far People")]
        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Trainoro/Art/Characters", "Far");
            var names = new List<string>(); var from = new List<int>(); var meshes = new List<Mesh>();
            foreach (var body in Bodies)
                foreach (var r in AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Trainoro/Prefabs/Characters/{body}.prefab").GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (r.sharedMesh == null || names.Contains(r.sharedMesh.name)) continue;
                    if (r.name.Contains("_Outfit_Street")) continue; // the simplifier tears trousers and sleeves: they stay as they are
                    // Clothes are thin and lie close to the body: half; bodies: a quarter.
                    var far = Light(r.sharedMesh, r.name.Contains("_Outfit_") ? 1 : 2);
                    string path = $"{Folder}/{far.name}.asset";
                    var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if (old != null) { EditorUtility.CopySerialized(far, old); Object.DestroyImmediate(far); far = old; }
                    else AssetDatabase.CreateAsset(far, path);
                    var so = new SerializedObject(far); so.FindProperty("m_IsReadable").boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); // no second copy in memory
                    names.Add(r.sharedMesh.name); from.Add(r.sharedMesh.vertexCount); meshes.Add(far);
                }
            var list = AssetDatabase.LoadAssetAtPath<FarPeople>(ListPath);
            if (list == null) { list = ScriptableObject.CreateInstance<FarPeople>(); AssetDatabase.CreateAsset(list, ListPath); }
            list.names = names.ToArray(); list.madeFrom = from.ToArray(); list.meshes = meshes.ToArray();
            EditorUtility.SetDirty(list);
            var wanted = new HashSet<string>(meshes.Select(AssetDatabase.GetAssetPath));
            foreach (var g in AssetDatabase.FindAssets("t:Mesh", new[] { Folder })) { var p = AssetDatabase.GUIDToAssetPath(g); if (!wanted.Contains(p)) AssetDatabase.DeleteAsset(p); }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Trainoro] {meshes.Count} far meshes built");
        }

        /// <summary>One detail level of the simplifier as a mesh of its own: only the corners it uses, so that moving them with the bones gets cheaper too.</summary>
        public static Mesh Light(Mesh full, int level)
        {
            var work = Object.Instantiate(full);
            MeshLodUtility.GenerateMeshLods(work, level);
            level = Mathf.Min(level, work.lodCount - 1);
            var map = new Dictionary<int, int>(); var keep = new List<int>(); var parts = new List<int[]>();
            for (int s = 0; s < work.subMeshCount; s++)
            {
                var tri = work.GetIndices(s, level);
                for (int i = 0; i < tri.Length; i++)
                {
                    if (!map.TryGetValue(tri[i], out int k)) { map[tri[i]] = k = keep.Count; keep.Add(tri[i]); }
                    tri[i] = k;
                }
                parts.Add(tri);
            }
            T[] Pick<T>(T[] all) => all == null || all.Length == 0 ? null : keep.Select(i => all[i]).ToArray();
            var far = new Mesh { name = full.name + "_Far", vertices = Pick(work.vertices), normals = Pick(work.normals), tangents = Pick(work.tangents), colors32 = Pick(work.colors32) };
            for (int c = 0; c < 4; c++) { var uv = new List<Vector2>(); work.GetUVs(c, uv); if (uv.Count > 0) far.SetUVs(c, Pick(uv.ToArray())); }
            far.boneWeights = Pick(work.boneWeights);
            far.bindposes = work.bindposes;
            far.subMeshCount = parts.Count;
            for (int s = 0; s < parts.Count; s++) far.SetTriangles(parts[s], s, false);
            far.bounds = full.bounds;
            Object.DestroyImmediate(work);
            return far;
        }
    }
}
