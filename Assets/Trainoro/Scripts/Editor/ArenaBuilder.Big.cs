using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Trainoro.EditorTools
{
    /// <summary>
    /// MATCH-006 step 3: the National arena (a modern hall, red court, stands on two sides) and the International one (dark,
    /// light on the court only, stands all round, glowing boards, video cube, light show). The back rows are light figures
    /// (ArtSource/Arenas/scripts/build_crowd.py → export/crowd.json).
    /// </summary>
    public static partial class TrainingHallBuilder
    {
        const string CrowdFolder = "Assets/Trainoro/Art/Meshes/Crowd";

        [MenuItem("Trainoro/Arenas/Build National (then bake)")]
        public static void BuildNationalArena() => BuildArena("Arena_National", "National league", NationalHall);
        [MenuItem("Trainoro/Arenas/Build International (then bake)")]
        public static void BuildInternationalArena() => BuildArena("Arena_International", "International league", InternationalHall, true);

        static void BigArenaMaterials()
        {
            void M(string n, Color c, float smooth = 0.2f, Color? glow = null) => _mats[n] = Mat(n, c, smooth, 0f, false, glow);
            M("Arena_NatFloor", new Color(0.36f, 0.4f, 0.46f), 0.35f);
            M("Arena_NatCourt", new Color(0.62f, 0.09f, 0.08f), 0.15f);
            M("Arena_NatWall", new Color(0.8f, 0.83f, 0.87f));
            M("Arena_NatBand", new Color(0.07f, 0.13f, 0.32f), 0.3f);
            M("Arena_Step", new Color(0.52f, 0.55f, 0.6f));
            M("Arena_SeatA", new Color(0.1f, 0.24f, 0.62f), 0.35f);
            M("Arena_SeatB", new Color(0.86f, 0.88f, 0.92f), 0.35f);
            M("Arena_Screen", new Color(0.03f, 0.08f, 0.25f), 0.4f, new Color(0.05f, 0.16f, 0.6f));
            M("Arena_IntFloor", new Color(0.035f, 0.04f, 0.055f), 0.6f);
            M("Arena_IntCourt", new Color(0.06f, 0.1f, 0.36f), 0.2f);
            M("Arena_IntWall", new Color(0.025f, 0.028f, 0.04f));
            M("Arena_IntStep", new Color(0.07f, 0.075f, 0.1f));
            M("Arena_IntSeat", new Color(0.05f, 0.07f, 0.16f), 0.3f);
            M("Arena_GlowCyan", new Color(0.1f, 0.6f, 0.8f), 0.3f, new Color(0.15f, 1.1f, 1.6f));
            M("Arena_GlowPink", new Color(0.7f, 0.08f, 0.4f), 0.3f, new Color(1.5f, 0.12f, 0.75f));
            M("Arena_LedBlue", new Color(0.02f, 0.05f, 0.2f), 0.4f, new Color(0.03f, 0.13f, 0.62f));
            M("Arena_LedPink", new Color(0.2f, 0.02f, 0.12f), 0.4f, new Color(0.55f, 0.03f, 0.3f));
        }

        /// <summary>One length of barrier (2 m); its inner side is −z before turning.</summary>
        static void Barrier(ArenaParts a, Vector3 at, float yaw, int k)
        {
            if (!a.led) { Prop(a, "CourtBarrier", at, Mathf.Abs(yaw) == 90f ? 90f : yaw, new Vector3(2f, 0.7f, 0.06f)); return; }
            var g = Child("LedBarrier", a.props);
            g.localPosition = at; g.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Box("Case", g, new Vector3(0f, 0.36f, 0f), new Vector3(1.98f, 0.72f, 0.07f), "Arena_Board");
            string mat = k % 2 == 0 ? "Arena_LedBlue" : "Arena_LedPink", text = k % 2 == 0 ? "TABLE TENNIS" : "INTERNATIONAL LEAGUE";
            foreach (float s in new[] { -1f, 1f })
            {
                Box("Led", g, new Vector3(0f, 0.37f, s * 0.04f), new Vector3(1.88f, 0.58f, 0.012f), mat, false);
                WallText(g, "LedText", new Vector3(0f, 0.37f, s * 0.072f), s < 0f ? 0f : 180f, new Vector2(1.7f, 0.42f), 3f, Color.white, text, TextAlignmentOptions.Center);
            }
        }

        // ------------------------------------------------------------------ Stands

        /// <summary>A fixed stand: <paramref name="rows"/> steps of 0.4 m, its front edge at <paramref name="front"/>, facing yaw.</summary>
        static void Tribune(ArenaParts a, string name, Vector3 front, float yaw, float width, int rows, float y0, string step, string seatA, string seatB, List<(float key, Transform seat, int stand)> into, float far)
        {
            const float Deep = 0.85f, Rise = 0.4f, Pitch = 0.56f;
            int stand = 0;
            foreach (var e in into) stand = Mathf.Max(stand, e.stand + 1);
            var g = Child(name, a.shell);
            g.localPosition = front; g.localRotation = Quaternion.Euler(0f, yaw, 0f);
            for (int r = 0; r < rows; r++)
            {
                float top = y0 + Rise * r;
                if (top > 0.01f) Box("Step", g, new Vector3(0f, top / 2f, -Deep * (r + 0.5f)), new Vector3(width, top, Deep), step, false);
            }
            if (y0 > 0.3f) Box("Front", g, new Vector3(0f, y0 + 0.45f, -0.03f), new Vector3(width, 0.9f, 0.05f), step, false);
            int n = Mathf.FloorToInt((width - 0.3f) / Pitch);
            var shells = new[] { new List<(Vector3 c, Vector3 s)>(), new List<(Vector3 c, Vector3 s)>() };
            for (int r = 0; r < rows; r++)
                for (int k = 0; k < n; k++)
                {
                    if (n > 20 && (k == n / 3 || k == n - 1 - n / 3)) continue; // the stairs
                    var p = new Vector3((k - (n - 1) / 2f) * Pitch, y0 + Rise * r, -Deep * r - 0.5f);
                    var list = shells[(k * 7 + r * 3) % 5 == 0 ? 1 : 0];
                    list.Add((p + new Vector3(0f, 0.42f, 0f), new Vector3(0.46f, 0.05f, 0.42f)));
                    list.Add((p + new Vector3(0f, 0.64f, -0.22f), new Vector3(0.46f, 0.38f, 0.05f)));
                    var seat = Place(a, "Seat", Vector3.zero, Vector3.forward);
                    seat.localPosition = front + g.localRotation * p;
                    seat.localRotation = g.localRotation;
                    into.Add((far + r, seat, stand));
                }
            for (int m = 0; m < 2; m++)
            {
                var go = new GameObject(m == 0 ? "SeatsA" : "SeatsB", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(a.props, false);
                go.transform.localPosition = front; go.transform.localRotation = g.localRotation;
                go.GetComponent<MeshFilter>().sharedMesh = Boxes($"{a.root.name}_{name}_{go.name}", shells[m]);
                var mr = go.GetComponent<MeshRenderer>();
                mr.sharedMaterial = _mats[m == 0 ? seatA : seatB];
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        /// <summary>Many boxes without their undersides as one mesh asset.</summary>
        static Mesh Boxes(string name, List<(Vector3 c, Vector3 s)> list)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            var sides = new[] { Vector3.up, Vector3.forward, Vector3.back, Vector3.left, Vector3.right };
            foreach (var (c, s) in list)
                foreach (var d in sides)
                {
                    var u = d == Vector3.up ? Vector3.forward : Vector3.up; var w = Vector3.Cross(u, d);
                    int i = v.Count;
                    foreach (var (x, y) in new[] { (-1f, -1f), (-1f, 1f), (1f, 1f), (1f, -1f) }) { v.Add(c + Vector3.Scale(d + w * x + u * y, s) / 2f); n.Add(d); }
                    // Clockwise seen from outside.
                    bool cw = Vector3.Dot(Vector3.Cross(v[i + 1] - v[i], v[i + 2] - v[i]), d) > 0f;
                    t.AddRange(cw ? new[] { i, i + 1, i + 2, i, i + 2, i + 3 } : new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
                }
            var m = new Mesh { name = name };
            if (v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, new List<Vector2>(new Vector2[v.Count])); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return SaveMesh(m, $"{SiteMeshFolder}/{name}.asset");
        }

        static Mesh SaveMesh(Mesh m, string path)
        {
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old == null) { AssetDatabase.CreateAsset(m, path); return m; }
            EditorUtility.CopySerialized(m, old); // keeps its identity
            Object.DestroyImmediate(m);
            return old;
        }

        // ------------------------------------------------------------------ Crowd

        [System.Serializable] class CrowdFile { public CrowdBody[] bodies; }
        [System.Serializable] class CrowdBody { public string name; public int[] regions, tris; public float[] sit, clap, cheer; }

        static void Crowd(ArenaParts a, List<(float key, Transform seat, int stand)> seats, string material, Color tint)
        {
            seats.Sort((x, y) => x.key.CompareTo(y.key));
            foreach (var e in seats) { e.seat.name = $"Seat_{a.seats.Count}"; a.seats.Add(e.seat); a.stands.Add(e.stand); }
            EnsureFolder(CrowdFolder);
            var file = JsonUtility.FromJson<CrowdFile>(File.ReadAllText("ArtSource/Arenas/export/crowd.json"));
            Mesh[] Pose(string pose, System.Func<CrowdBody, float[]> of) => System.Array.ConvertAll(file.bodies, b =>
            {
                var c = of(b); var v = new Vector3[c.Length / 3]; var uv = new Vector2[v.Length];
                for (int i = 0; i < v.Length; i++) { v[i] = new Vector3(c[3 * i], c[3 * i + 1], c[3 * i + 2]); uv[i] = new Vector2((b.regions[i] + 0.5f) / 8f, 0f); }
                var m = new Mesh { name = $"Crowd_{b.name}_{pose}", vertices = v, uv = uv, triangles = b.tris };
                m.RecalculateNormals(); m.RecalculateBounds();
                return SaveMesh(m, $"{CrowdFolder}/{m.name}.asset");
            });
            a.info.crowdSit = Pose("Sit", b => b.sit); a.info.crowdClap = Pose("Clap", b => b.clap); a.info.crowdCheer = Pose("Cheer", b => b.cheer);
            var mat = Mat(material, tint, 0.1f);
            mat.SetTexture("_BaseMap", CrowdPalette());
            a.info.crowdMaterial = mat;
        }

        /// <summary>Columns: skin, hair, top, trousers, shoes; rows: eight colours of each.</summary>
        static Texture2D CrowdPalette()
        {
            string path = $"{CrowdFolder}/Crowd_Palette.asset";
            string[] rows =
            {
                "E8B995 D9A27C C68A62 A56A45 7D4B30 5A3522 F0C8A8 B87C55", "15110F 2A1B12 3B2415 54361F 6E4A2A 8D8C8A 1C1512 2B2320",
                "8E2F22 1F5A3A C9962B 27408B 5B3A86 D8D8D5 2F2F36 3E7FA8", "1E2430 2E3440 4A4238 26303F 5A5A5E 1A1A1E 39465E 6B5B45",
                "202020 E6E6E6 3A2A20 50505A 202020 C8C8C8 3A3A40 6A4A30",
            };
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (t == null) { t = new Texture2D(8, 8, TextureFormat.RGBA32, false) { name = "Crowd_Palette" }; AssetDatabase.CreateAsset(t, path); }
            t.filterMode = FilterMode.Point; t.wrapMode = TextureWrapMode.Clamp;
            for (int x = 0; x < 8; x++)
            {
                var cs = rows[Mathf.Min(x, rows.Length - 1)].Split(' ');
                for (int y = 0; y < 8; y++) { ColorUtility.TryParseHtmlString("#" + cs[y], out var c); t.SetPixel(x, y, c); }
            }
            t.Apply(false, false);
            EditorUtility.SetDirty(t);
            return t;
        }

        // ------------------------------------------------------------------ National

        static void NationalHall(ArenaParts a)
        {
            BigArenaMaterials();
            const float X = 14f, Z0 = 9.5f, Z1 = 10f, H = 8.5f;
            a.halfX = X; a.halfZ0 = Z0; a.halfZ1 = Z1; a.height = H;
            a.info.loudness = 1.3f;
            float depth = Z0 + Z1, mid = (Z1 - Z0) / 2f;
            var s = a.shell;
            Box("Floor", s, new Vector3(0f, -0.05f, mid), new Vector3(2f * X, 0.1f, depth), "Arena_NatFloor", false);
            Box("CourtMat", s, new Vector3(0f, 0.003f, 0f), new Vector3(10.6f, 0.006f, 6.6f), "Arena_NatCourt", false);
            void Wall(string n, Vector3 c, Vector3 size) => Box(n, s, new Vector3(c.x, H / 2f, c.z), new Vector3(size.x, H, size.z), "Arena_NatWall");
            Wall("Wall_N", new Vector3(0f, 0f, Z1 + 0.1f), new Vector3(2f * X, 0f, 0.2f));
            Wall("Wall_S", new Vector3(0f, 0f, -Z0 - 0.1f), new Vector3(2f * X, 0f, 0.2f));
            Wall("Wall_W", new Vector3(-X - 0.1f, 0f, mid), new Vector3(0.2f, 0f, depth));
            Wall("Wall_E", new Vector3(X + 0.1f, 0f, mid), new Vector3(0.2f, 0f, depth));
            foreach (var (y, h, mat) in new[] { (5.4f, 0.5f, "Arena_NatBand"), (5.75f, 0.1f, "Arena_LineRed") })
            {
                Box("Band", s, new Vector3(0f, y, Z1 - 0.02f), new Vector3(2f * X, h, 0.05f), mat, false);
                Box("Band", s, new Vector3(0f, y, -Z0 + 0.02f), new Vector3(2f * X, h, 0.05f), mat, false);
                Box("Band", s, new Vector3(X - 0.02f, y, mid), new Vector3(0.05f, h, depth), mat, false);
                Box("Band", s, new Vector3(-X + 0.02f, y, mid), new Vector3(0.05f, h, depth), mat, false);
            }
            Box("Ceiling", s, new Vector3(0f, H + 0.05f, mid), new Vector3(2f * X, 0.1f, depth), "Arena_Ceiling", false);
            for (int k = 0; k < 6; k++) // steel girders
            {
                float x = -11.5f + 4.6f * k;
                Box("Girder", s, new Vector3(x, H - 0.2f, mid), new Vector3(0.18f, 0.18f, depth), "Arena_Beam", false);
                Box("Girder", s, new Vector3(x, H - 0.95f, mid), new Vector3(0.18f, 0.18f, depth), "Arena_Beam", false);
                for (int j = 0; j < 8; j++)
                    Box("Strut", s, new Vector3(x, H - 0.58f, -Z0 + 1.2f + j * 2.45f), new Vector3(0.08f, 0.08f, 1.25f), "Arena_Beam", false).transform.localRotation = Quaternion.Euler(j % 2 == 0 ? 35f : -35f, 0f, 0f);
            }
            int n0 = 0;
            foreach (float x in new[] { -9.2f, -4.6f, 0f, 4.6f, 9.2f })
                foreach (float z in new[] { -5f, 0f, 5f })
                {
                    Box("Lamp", s, new Vector3(x, H - 1.1f, z), new Vector3(3f, 0.1f, 0.45f), "Arena_Lamp", false);
                    Panel(a.lighting, $"{PanelPrefix}Arena_{++n0}", new Vector3(x, H - 1.2f, z), new Vector2(3f, 0.8f), Mathf.Abs(x) < 5f && z == 0f ? 13f : 8.5f);
                }

            var seats = new List<(float, Transform, int)>();
            Tribune(a, "Stand_N", new Vector3(-0.6f, 0f, 4.4f), 180f, 19f, 4, 0f, "Arena_Step", "Arena_SeatA", "Arena_SeatB", seats, 0f);
            Tribune(a, "Stand_E", new Vector3(9.6f, 0f, -1.6f), 270f, 11f, 4, 0f, "Arena_Step", "Arena_SeatA", "Arena_SeatB", seats, 1.5f);
            Crowd(a, seats, "Arena_Crowd", Color.white);

            ScoreWall(a, new Vector3(0f, 3.3f, Z1 - 0.12f), 0.95f); // between the top row's heads and the score line on the screen
            foreach (var (x, text) in new[] { (-6.6f, "NATIONAL LEAGUE"), (6.6f, "TABLE TENNIS") })
            {
                Box("Screen", a.props, new Vector3(x, 3.4f, Z1 - 0.06f), new Vector3(6f, 1.4f, 0.08f), "Arena_Screen", false);
                Box("ScreenLine", a.props, new Vector3(x, 2.76f, Z1 - 0.11f), new Vector3(6f, 0.12f, 0.04f), "Arena_LineRed", false);
                WallText(a.props, "BannerText", new Vector3(x, 3.46f, Z1 - 0.18f), 0f, new Vector2(5.4f, 1f), 8f, Color.white, text, TextAlignmentOptions.Center);
            }
            foreach (var (z, mat) in new[] { (-6f, "Arena_LineBlue"), (-3.6f, "Arena_LineRed"), (-1.2f, "Arena_NatBand"), (1.2f, "Arena_LineRed"), (3.6f, "Arena_LineBlue") })
                Box("Flag", a.props, new Vector3(X - 0.1f, 3.7f, z), new Vector3(0.03f, 2.4f, 1.3f), mat, false);
        }

        // ------------------------------------------------------------------ International

        static void InternationalHall(ArenaParts a)
        {
            BigArenaMaterials();
            const float X = 19f, Z0 = 14f, Z1 = 14.5f, H = 11f;
            a.halfX = X; a.halfZ0 = Z0; a.halfZ1 = Z1; a.height = H;
            a.info.loudness = 1.7f;
            a.info.courtLight.color = new Color(0.95f, 0.97f, 1f);
            float depth = Z0 + Z1, mid = (Z1 - Z0) / 2f;
            var s = a.shell;
            Box("Floor", s, new Vector3(0f, -0.05f, mid), new Vector3(2f * X, 0.1f, depth), "Arena_IntFloor", false);
            Box("CourtMat", s, new Vector3(0f, 0.003f, 0f), new Vector3(10.6f, 0.006f, 6.6f), "Arena_IntCourt", false);
            foreach (float e in new[] { -1f, 1f }) // light lines in the floor
            {
                Box("Glow", s, new Vector3(0f, 0.004f, e * 3.36f), new Vector3(10.78f, 0.008f, 0.06f), "Arena_GlowCyan", false);
                Box("Glow", s, new Vector3(e * 5.36f, 0.004f, 0f), new Vector3(0.06f, 0.008f, 6.78f), "Arena_GlowCyan", false);
            }
            void Wall(string n, Vector3 c, Vector3 size) => Box(n, s, new Vector3(c.x, H / 2f, c.z), new Vector3(size.x, H, size.z), "Arena_IntWall");
            Wall("Wall_N", new Vector3(0f, 0f, Z1 + 0.1f), new Vector3(2f * X, 0f, 0.2f));
            Wall("Wall_S", new Vector3(0f, 0f, -Z0 - 0.1f), new Vector3(2f * X, 0f, 0.2f));
            Wall("Wall_W", new Vector3(-X - 0.1f, 0f, mid), new Vector3(0.2f, 0f, depth));
            Wall("Wall_E", new Vector3(X + 0.1f, 0f, mid), new Vector3(0.2f, 0f, depth));
            Box("Ceiling", s, new Vector3(0f, H + 0.05f, mid), new Vector3(2f * X, 0.1f, depth), "Arena_IntWall", false);
            foreach (var (z, mat) in new[] { (Z1 - 0.03f, "Arena_GlowPink"), (-Z0 + 0.03f, "Arena_GlowPink") }) Box("Ring", s, new Vector3(0f, 5.4f, z), new Vector3(2f * X, 0.08f, 0.05f), mat, false);
            foreach (float e in new[] { -1f, 1f }) Box("Ring", s, new Vector3(e * (X - 0.03f), 5.4f, mid), new Vector3(0.05f, 0.08f, depth), "Arena_GlowPink", false);

            // The light rig over the court.
            const float rig = 7.6f;
            foreach (float e in new[] { -1f, 1f })
            {
                Box("Truss", s, new Vector3(0f, rig, e * 3.4f), new Vector3(11.4f, 0.3f, 0.3f), "Arena_Beam", false);
                Box("Truss", s, new Vector3(e * 5.6f, rig, 0f), new Vector3(0.3f, 0.3f, 7.1f), "Arena_Beam", false);
            }
            int n0 = 0;
            foreach (float x in new[] { -4f, 0f, 4f })
                foreach (float z in new[] { -3.4f, 3.4f })
                {
                    Box("Lamp", s, new Vector3(x, rig - 0.2f, z), new Vector3(1.8f, 0.1f, 0.4f), "Arena_Lamp", false);
                    Panel(a.lighting, $"{PanelPrefix}Arena_{++n0}", new Vector3(x, rig - 0.3f, z * 0.7f), new Vector2(2f, 1f), 17f);
                }

            var seats = new List<(float, Transform, int)>();
            const string St = "Arena_IntStep", Se = "Arena_IntSeat";
            Tribune(a, "Stand_NW", new Vector3(-7.6f, 0f, 4.4f), 180f, 9.6f, 7, 0f, St, Se, Se, seats, 0f);
            Tribune(a, "Stand_NE", new Vector3(7.6f, 0f, 4.4f), 180f, 9.6f, 7, 0f, St, Se, Se, seats, 0f);
            Tribune(a, "Stand_E", new Vector3(9.4f, 0f, -2.2f), 270f, 11.5f, 7, 0f, St, Se, Se, seats, 1.5f);
            Tribune(a, "Stand_W", new Vector3(-9.4f, 0f, -2.2f), 90f, 11.5f, 7, 0f, St, Se, Se, seats, 6f);
            Tribune(a, "Stand_S", new Vector3(0f, 0f, -9.3f), 0f, 17f, 4, 0.8f, St, Se, Se, seats, 20f);
            Crowd(a, seats, "Arena_CrowdDark", new Color(0.5f, 0.52f, 0.62f));

            // The big screen between the stands, and the video cube over the table.
            Box("ScreenFoot", s, new Vector3(0f, 0.7f, 6.35f), new Vector3(5.2f, 1.4f, 0.5f), "Arena_IntStep", false);
            ScoreWall(a, new Vector3(0f, 2.62f, 6.2f), 1.12f);
            foreach (var (y, mat) in new[] { (1.66f, "Arena_GlowCyan"), (3.58f, "Arena_GlowPink") }) Box("ScreenLine", a.props, new Vector3(0f, y, 6.1f), new Vector3(5.2f, 0.06f, 0.06f), mat, false);
            Box("ScreenTop", s, new Vector3(0f, 6.5f, 6.35f), new Vector3(5.2f, 1.5f, 0.3f), "Arena_LedBlue", false); // above the coach camera's picture, for the opening shot
            foreach (float e in new[] { -2.2f, 2.2f }) Box("Hanger", s, new Vector3(e, (7.25f + H) / 2f, 6.35f), new Vector3(0.05f, H - 7.25f, 0.05f), "Arena_Beam", false);
            WallText(a.props, "BannerText", new Vector3(0f, 6.5f, 6.1f), 0f, new Vector2(4.8f, 1.2f), 8f, Color.white, "INTERNATIONAL LEAGUE", TextAlignmentOptions.Center);
            Box("Cube", s, new Vector3(0f, 8.4f, 0f), new Vector3(3.4f, 1.9f, 3.4f), "Arena_Board", false);
            for (int k = 0; k < 4; k++)
            {
                var r = Quaternion.Euler(0f, 90f * k, 0f);
                if (k == 0) Box("CubeHanger", s, new Vector3(0f, (9.35f + H) / 2f, 0f), new Vector3(0.3f, H - 9.35f, 0.3f), "Arena_Beam", false);
                Box("CubeScreen", s, new Vector3(0f, 8.4f, 0f) + r * new Vector3(0f, 0f, -1.72f), k % 2 == 0 ? new Vector3(3.2f, 1.7f, 0.04f) : new Vector3(0.04f, 1.7f, 3.2f), k % 2 == 0 ? "Arena_LedBlue" : "Arena_LedPink", false);
                WallText(a.props, "CubeText", new Vector3(0f, 8.4f, 0f) + r * new Vector3(0f, 0f, -1.8f), 90f * k, new Vector2(2.9f, 1.4f), 8f, Color.white, "TABLE TENNIS", TextAlignmentOptions.Center);
            }

            // Beams for the opening shot.
            var cone = BeamCone();
            var glow = new[] { BeamMaterial("Arena_BeamCyan", new Color(0.35f, 0.8f, 1f, 0.32f)), BeamMaterial("Arena_BeamPink", new Color(1f, 0.35f, 0.75f, 0.32f)) };
            var beams = new List<Transform>();
            foreach (float x in new[] { -5.2f, -1.8f, 1.8f, 5.2f })
                foreach (float z in new[] { -3.4f, 3.4f })
                {
                    var go = new GameObject("Beam", typeof(MeshFilter), typeof(MeshRenderer));
                    go.transform.SetParent(a.lighting, false);
                    go.transform.localPosition = new Vector3(x, rig - 0.2f, z);
                    go.GetComponent<MeshFilter>().sharedMesh = cone;
                    var mr = go.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = glow[beams.Count % 2];
                    mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
                    go.SetActive(false);
                    beams.Add(go.transform);
                }
            a.info.beams = beams.ToArray();
            a.info.shotFrom.localPosition = new Vector3(-8.5f, 5.2f, -10.5f);
            a.info.shotTo.localPosition = new Vector3(-2.2f, 2.6f, -6.4f);
            a.info.shotLook.localPosition = new Vector3(0.6f, 2.1f, 0.5f);
        }

        /// <summary>A cone of light, 9 m long, its tip at the origin, hanging down.</summary>
        static Mesh BeamCone()
        {
            const int N = 14; const float Long = 9f, R0 = 0.09f, R1 = 0.85f;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i <= N; i++)
            {
                float w = i * Mathf.PI * 2f / N;
                var d = new Vector3(Mathf.Cos(w), 0f, Mathf.Sin(w));
                v.Add(d * R0); uv.Add(new Vector2(0.5f, 1f));
                v.Add(d * R1 + Vector3.down * Long); uv.Add(new Vector2(0.5f, 0f));
                if (i < N) { int k = 2 * i; t.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 }); }
            }
            var m = new Mesh { name = "Arena_BeamCone", vertices = v.ToArray(), uv = uv.ToArray(), triangles = t.ToArray() };
            m.RecalculateNormals(); m.RecalculateBounds();
            return SaveMesh(m, $"{SiteMeshFolder}/Arena_BeamCone.asset");
        }

        static Material BeamMaterial(string name, Color color)
        {
            string tex = $"{MaterialFolder}/Arena_BeamFade.asset";
            var fade = AssetDatabase.LoadAssetAtPath<Texture2D>(tex);
            if (fade == null)
            {
                fade = new Texture2D(4, 64, TextureFormat.RGBA32, false) { name = "Arena_BeamFade", wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < 64; y++) for (int x = 0; x < 4; x++) fade.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Pow(y / 63f, 1.4f)));
                fade.Apply(false, false);
                AssetDatabase.CreateAsset(fade, tex);
            }
            string path = $"{MaterialFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(mat, path); }
            mat.SetTexture("_BaseMap", fade); mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Surface", 1f); mat.SetFloat("_Blend", 2f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); mat.SetFloat("_DstBlend", (float)BlendMode.One); mat.SetFloat("_ZWrite", 0f); mat.SetFloat("_Cull", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent"); mat.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
