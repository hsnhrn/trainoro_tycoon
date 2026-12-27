using System;
using Trainoro.Simulation;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Trainoro.EditorTools
{
    /// <summary>
    /// ROOM-008: the shop pictures of the ready-made rooms. Each template is built by the simulation on an empty test plot
    /// (so the picture shows the furniture exactly where the game puts it), then its floor, low walls and furniture prefabs
    /// are rendered from above at an angle, far below the hall. Saved as Resources/RoomTemplates/Icon_template.&lt;id&gt;.png
    /// (loaded by <see cref="RoomsUI.TemplateIcon"/>). Nothing stays in the scene.
    /// </summary>
    public static partial class TrainingHallBuilder
    {
        const string TemplateIconFolder = "Assets/Trainoro/Resources/RoomTemplates";
        const int TemplateIconW = 512, TemplateIconH = 384;

        [MenuItem("Trainoro/Rooms/Render Ready-made Room Pictures")]
        public static void RenderTemplateIcons() => RenderTemplateIcons(null);

        /// <summary>Only the ready-made rooms <paramref name="which"/> picks (null: all).</summary>
        static void RenderTemplateIcons(Predicate<RoomTemplate> which)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[Trainoro] Leave Play Mode first."); return; }
            var hallDef = AssetDatabase.LoadAssetAtPath<FacilityDefinition>(DefinitionPath);
            var kit = AssetDatabase.LoadAssetAtPath<RoomKit>(RoomKitPath);
            if (hallDef == null || hallDef.rooms == null) { Debug.LogError("[Trainoro] No room settings on the hall definition."); return; }
            var rules = hallDef.rooms;
            Func<string, EquipmentDefinition> find = id => rules.FindItem(id);
            EnsureFolder("Assets/Trainoro/Resources");
            EnsureFolder(TemplateIconFolder);

            var rt = new RenderTexture(TemplateIconW, TemplateIconH, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var camGo = new GameObject("TemplateIconCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.enabled = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0, 0, 0, 0);
            cam.allowHDR = false;
            cam.allowMSAA = true;
            cam.fieldOfView = 30f;
            cam.targetTexture = rt;
            var lightGo = new GameObject("TemplateIconLight");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.0f;
            light.shadows = LightShadows.None;
            lightGo.transform.rotation = Quaternion.Euler(55f, -30f, 0f);
            var tex = new Texture2D(TemplateIconW, TemplateIconH, TextureFormat.RGBA32, false);
            var origin = new Vector3(0f, -520f, 0f);
            int done = 0;
            try
            {
                foreach (var t in rules.Templates)
                {
                    if (t.purpose == RoomType.Room) continue; // empty rooms: no picture
                    if (which != null && !which(t)) continue;
                    var f = new FacilityState("template_icon", hallDef, new HallLayout(4, 4), 3, 0);
                    f.IgnoreShopLock = true;
                    if (rules.Find(t.purpose).crownOnly) f.SetSize(HallSize.Grand, 1f); // REGION-001
                    f.AttachRooms(new RoomLayout(new RoomPlot { width = 20, depth = 20, hallY0 = 0, hallY1 = 20, doorY0 = 8, doorY1 = 10, streetSide = PlotSide.West }, rules));
                    var ledger = new Ledger(10000000);
                    int w = t.width, d = t.depth;
                    if (!RoomTemplates.TryBuild(f, f.Rooms, t, 20 - w, Math.Min(8, 20 - d), 0, ledger, find, out var room, out _, out string why))
                    { Debug.LogWarning($"[Trainoro] Ready-made {t.id}: {why}"); continue; }

                    var root = new GameObject($"Template_{t.id}");
                    root.transform.position = origin;
                    var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    floor.transform.SetParent(root.transform, false);
                    floor.transform.localPosition = new Vector3(w / 2f, -0.025f, d / 2f);
                    floor.transform.localScale = new Vector3(w, 0.05f, d);
                    if (kit != null) floor.GetComponent<Renderer>().sharedMaterial = kit.FloorFinish(t.floor);
                    const float wallH = 0.35f, wallT = 0.12f;
                    void Wall(Vector3 at, Vector3 size)
                    {
                        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        g.transform.SetParent(root.transform, false);
                        g.transform.localPosition = at;
                        g.transform.localScale = size;
                        if (kit != null && kit.interiorWall != null) g.GetComponent<Renderer>().sharedMaterial = kit.interiorWall;
                    }
                    Wall(new Vector3(w / 2f, wallH / 2f, -wallT / 2f), new Vector3(w + 2 * wallT, wallH, wallT));
                    Wall(new Vector3(w / 2f, wallH / 2f, d + wallT / 2f), new Vector3(w + 2 * wallT, wallH, wallT));
                    Wall(new Vector3(-wallT / 2f, wallH / 2f, d / 2f), new Vector3(wallT, wallH, d));
                    Wall(new Vector3(w + wallT / 2f, wallH / 2f, d / 2f), new Vector3(wallT, wallH, d));

                    const float cell = HallLayout.CellSize;
                    foreach (var item in room.Furniture.Items)
                    {
                        var def = item.Definition;
                        if (def == null || def.prefab == null) continue;
                        var fp = def.FootprintFor(item.Rotation);
                        var rot = Quaternion.Euler(0f, item.Rotation * 90f, 0f);
                        var c = new Vector3((item.X + fp.x / 2f) * cell, 0f, (item.Y + fp.y / 2f) * cell);
                        var go = (GameObject)PrefabUtility.InstantiatePrefab(def.prefab);
                        go.transform.SetParent(root.transform, false);
                        go.transform.localPosition = def.onWall ? c + rot * Vector3.forward * 0.25f : c;
                        go.transform.localRotation = rot;
                    }
                    foreach (var col in root.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(col);

                    // From the south-west, above: the whole room fills the picture.
                    var centre = origin + new Vector3(w / 2f, 0.4f, d / 2f);
                    float radius = new Vector3(w / 2f + 0.3f, 1.0f, d / 2f + 0.3f).magnitude;
                    var dir = new Vector3(-0.55f, 1.25f, -0.9f).normalized;
                    float dist = radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 0.82f;
                    cam.transform.position = centre + dir * dist;
                    cam.transform.LookAt(centre);
                    cam.nearClipPlane = Mathf.Max(0.05f, dist - radius * 2f);
                    cam.farClipPlane = dist + radius * 2f;
                    cam.Render();
                    var prev = RenderTexture.active;
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, TemplateIconW, TemplateIconH), 0, 0);
                    tex.Apply();
                    RenderTexture.active = prev;
                    Object.DestroyImmediate(root);

                    string path = $"{TemplateIconFolder}/Icon_template.{t.id}.png";
                    System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                    var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                    importer.textureType = TextureImporterType.Sprite;
                    importer.alphaIsTransparency = true;
                    importer.mipmapEnabled = false;
                    importer.maxTextureSize = 512;
                    importer.SaveAndReimport();
                    done++;
                }
            }
            finally
            {
                cam.targetTexture = null;
                Object.DestroyImmediate(camGo);
                Object.DestroyImmediate(lightGo);
                Object.DestroyImmediate(tex);
                rt.Release();
                Object.DestroyImmediate(rt);
            }
            Debug.Log($"[Trainoro] Ready-made room pictures: {done} rendered into {TemplateIconFolder}.");
        }
    }
}
