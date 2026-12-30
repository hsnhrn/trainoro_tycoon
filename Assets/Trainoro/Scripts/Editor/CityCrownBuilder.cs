using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Trainoro.EditorTools
{
    /// <summary>CITY-001 step 4 (DR-119): Crown Bay in the futuristic look: petal roof, waterfront, palms and towers.</summary>
    public static partial class TrainingHallBuilder
    {
        /// <summary>
        /// The Crown Bay roof: one white shell whose edge rises and falls in six petals round the hall, highest above the entrance.
        /// An orange line along the edge, a band of glass with white bars below it, a leaf-shaped skylight in every petal.
        /// Everything is laid along rays from the middle of the hall; inside the walls the shell stays above <paramref name="wallTop"/>.
        /// </summary>
        static void PetalRoof(FacadeCutaway.Wing wing, Transform parent, string name, Rect r, float wallTop, CityColour accent)
        {
            const float low = 5.5f, radius = 5f; const int petals = 6;
            float top = wallTop + 5.1f; var c = r.center;
            var line = RoundRect(r.xMin - 2.8f, r.xMax + 2.8f, r.yMin - 2.8f, r.yMax + 2.8f, radius, 8); var path = new List<Vector2>();
            for (int i = 0; i < line.Count; i++)
            {
                var a = line[i]; var b = line[(i + 1) % line.Count]; int k = Mathf.Max(1, Mathf.RoundToInt(Vector2.Distance(a, b) / 1.3f));
                for (int j = 0; j < k; j++) path.Add(Vector2.Lerp(a, b, j / (float)k));
            }
            int n = path.Count; var normal = new Vector2[n]; var u = new float[n]; float length = 0f;
            for (int i = 0; i < n; i++)
            {
                var d = (path[(i + 1) % n] - path[(i + n - 1) % n]).normalized; normal[i] = new Vector2(d.y, -d.x);
                u[i] = length; length += Vector2.Distance(path[i], path[(i + 1) % n]);
            }
            int west = Enumerable.Range(0, n).OrderBy(i => (path[i] - new Vector2(r.xMin - 2.8f, c.y)).sqrMagnitude).First();
            // Per ray: how far up its petal, the edge's height, where it crosses the wall (0 middle - 1 edge), and how steeply it falls.
            var petal = new float[n]; var edge = new float[n]; var cross = new float[n]; var fall = new float[n];
            for (int i = 0; i < n; i++)
            {
                petal[i] = Mathf.Pow(0.5f + 0.5f * Mathf.Cos(petals * Mathf.PI * 2f * (u[i] - u[west]) / length), 0.85f);
                path[i] += normal[i] * (1.5f * petal[i]);
                edge[i] = Mathf.Lerp(6.15f, 10.7f, petal[i]);
                var d = path[i] - c;
                cross[i] = Mathf.Min(r.width / 2f / Mathf.Max(1e-3f, Mathf.Abs(d.x)), r.height / 2f / Mathf.Max(1e-3f, Mathf.Abs(d.y)));
                float atWall = Mathf.Lerp(wallTop + 0.8f, wallTop + 2.2f, petal[i]);
                fall[i] = Mathf.Log((top - atWall) / (top - edge[i])) / Mathf.Log(cross[i]);
            }
            Vector3 Out(int i) => new Vector3(normal[i % n].x, 0f, normal[i % n].y);
            Vector3 Shell(int i, float q) { i %= n; var p = Vector2.Lerp(c, path[i], q); return new Vector3(p.x, top - (top - edge[i]) * Mathf.Pow(q, Mathf.Lerp(2.2f, fall[i], Mathf.SmoothStep(0f, 1f, q / 0.6f))), p.y); } // round at the very top
            float Q(int i, float s) => Mathf.Lerp(cross[i % n], 1f, s); // from the wall (0) to the edge (1)
            var m = new CityMesh { Colour = CityColour.White };
            var rings = new[] { 1f, 0.68f, 0.34f, 0f };
            var inner = new[] { 0.86f, 0.68f, 0.46f, 0.22f, 0.001f };
            m.Grid(n, rings.Length + inner.Length, (i, k) => Shell(i, k < rings.Length ? Q(i, rings[k]) : cross[i % n] * inner[k - rings.Length]), (i, k) => Vector3.up);
            // The rounded edge and the line of colour under it.
            Vector3 Edge(int i, float o, float y) => Shell(i, 1f) + Out(i) * o + Vector3.up * y;
            var lip = new (float o, float y)[] { (0f, 0f), (0.16f, -0.07f), (0.2f, -0.2f), (0.12f, -0.32f) };
            m.Grid(n, lip.Length, (i, k) => Edge(i, lip[k].o, lip[k].y), (i, k) => Out(i));
            m.Colour = accent;
            var bead = new (float o, float y)[] { (0.1f, -0.29f), (0.2f, -0.38f), (0.12f, -0.53f), (-0.12f, -0.53f), (-0.2f, -0.36f) };
            m.Grid(n, bead.Length, (i, k) => Edge(i, bead[k].o, bead[k].y), (i, k) => Vector3.down);
            // The underside, back to the glass; the glass with its bars; its foot, back to the wall.
            const float glass = 0.36f;
            m.Colour = CityColour.Shell;
            m.Grid(n, 3, (i, k) => k == 0 ? Edge(i, -0.18f, -0.36f) : Shell(i, Q(i, k == 1 ? 0.68f : glass - 0.02f)) + Vector3.down * 0.3f, (i, k) => Vector3.down);
            m.Colour = CityColour.Glass;
            Vector3 Pane(int i, float y) { var p = Shell(i, Q(i, glass)); return new Vector3(p.x, y, p.z); }
            float Head(int i) => Shell(i, Q(i, glass)).y - 0.2f;
            m.Grid(n, 2, (i, k) => Pane(i, k == 0 ? low + 0.1f : Head(i)), (i, k) => Out(i));
            m.Colour = CityColour.White;
            for (int i = 0; i < n; i++)
            {
                var t = new Vector3(-normal[i].y, 0f, normal[i].x) * 0.055f; Vector3 a = Pane(i, low + 0.2f) + Out(i) * 0.07f, b = Pane(i, Head(i)) + Out(i) * 0.07f;
                m.Quad(a - t, a + t, b + t, b - t, Out(i));
            }
            var foot = new (float o, float y)[] { (-0.1f, 0.4f), (0.2f, 0.36f), (0.26f, 0.12f), (0.14f, 0f) };
            m.Grid(n, foot.Length, (i, k) => Pane(i, low + foot[k].y) + Out(i) * foot[k].o, (i, k) => Out(i));
            m.Colour = CityColour.Shell;
            var wall = Rect.MinMaxRect(r.xMin + 0.2f, r.yMin + 0.2f, r.xMax - 0.2f, r.yMax - 0.2f);
            m.Grid(n, 2, (i, k) => { var p = Pane(i, low) + Out(i) * 0.15f; return k == 0 ? p : new Vector3(Mathf.Clamp(p.x, wall.xMin, wall.xMax), low, Mathf.Clamp(p.z, wall.yMin, wall.yMax)); }, (i, k) => Vector3.down);
            // A leaf of glass in every petal, with a slim rim.
            Vector3 On(float at, float q)
            {
                int i = Mathf.FloorToInt(at); float f = at - i; i = ((i % n) + n) % n;
                return Vector3.Lerp(Shell(i, cross[i] * q), Shell(i + 1, cross[(i + 1) % n] * q), f);
            }
            for (int k = 0; k < petals; k++)
            {
                float want = Mathf.Repeat(u[west] + length * k / petals, length); int mid = 0; while (mid < n - 1 && u[mid + 1] <= want) mid++;
                void Leaf(CityColour colour, float wide, float grow, float lift)
                {
                    m.Colour = colour;
                    m.Grid(9, 5, (i, j) =>
                    {
                        float s = i / 8f, w = wide * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp(s, 0.004f, 0.996f)), 0.75f);
                        return On(mid + (j - 2) / 2f * w + 1.6f * (s - 0.5f), Mathf.Lerp(0.36f - grow, 0.93f + grow, s)) + Vector3.up * lift;
                    }, (i, j) => Vector3.up, false);
                }
                Leaf(k % 2 == 0 ? CityColour.Teal : CityColour.Blue, 3.3f, 0.02f, 0.09f);
                Leaf(CityColour.Sky, 2.8f, 0f, 0.14f);
            }
            wing.roofs.Add(m.Save(parent, "Wave_" + name, UnityEngine.Rendering.ShadowCastingMode.TwoSided));
        }

        // ------------------------------------------------------------------ Site

        /// <summary>The sea: a plain shiny surface with a ripple picture, no transparency.</summary>
        static void CityWaterMaterial()
        {
            const string relief = CityTextures + "/T_CityWater_N.png";
            if (AssetImporter.GetAtPath(relief) is TextureImporter t && t.textureType != TextureImporterType.NormalMap)
            {
                t.textureType = TextureImporterType.NormalMap; t.maxTextureSize = 512; t.wrapMode = TextureWrapMode.Repeat; t.mipmapEnabled = true; t.anisoLevel = 4;
                t.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 512, format = TextureImporterFormat.ASTC_6x6, compressionQuality = 100 });
                t.SaveAndReimport();
            }
            CityPicture("CityWater", "T_CityWater", Vector2.one / 16f, 0.88f, false, 512);
            var m = _mats["CityWater"];
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(relief)); m.SetFloat("_BumpScale", 0.25f); m.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(m);
        }

        /// <summary>Ground between two lines with the same number of points; <paramref name="y"/> above the ground.</summary>
        static void FlatBetween(Transform flat, string name, IReadOnlyList<Vector2> a, IReadOnlyList<Vector2> b, string mat, float y)
        {
            var v = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i < a.Count; i++) { v.Add(new Vector3(a[i].x, GroundTop + y, a[i].y)); v.Add(new Vector3(b[i].x, GroundTop + y, b[i].y)); }
            for (int i = 0; i < a.Count - 1; i++) { AddUp(t, v, 2 * i, 2 * i + 1, 2 * i + 3); AddUp(t, v, 2 * i, 2 * i + 3, 2 * i + 2); }
            FlatMesh(flat, name, v, t, mat);
        }

        /// <summary>A palm, by default in its own white bowl.</summary>
        static void Palm(Transform solid, float x, float z, int i, bool bowl = true, float yaw = 90f, float size = 1f)
        {
            if (bowl) PlaceBuilt("Crown_Planter", solid, x, z, yaw);
            PlaceBuilt("Crown_Palm", solid, x, z, i * 67f, bowl ? 0.4f : 0f);
            solid.GetChild(solid.childCount - 1).localScale *= size * (0.95f + (i * 5 % 4) * 0.06f);
        }

        /// <summary>
        /// Crown Bay: the club on the seafront. West, in front of the entrance: a forecourt with the ring, the ball fountain and
        /// banners, the boulevard with luxury cars, a promenade with cafe tables along a bending quay, the sea with boats at two
        /// piers. South: a court of luxury cars and a garden with pools. East and north: wavy hotels, glass towers behind them.
        /// </summary>
        static SiteSign CrownLandscape(Transform land, Transform flat, Transform solid, Plot p)
        {
            CityWaterMaterial();
            const float far = 96f, sea = -1f;
            float courtW = p.front - 17f, roadE = courtW, roadW = roadE - 9f, mid = (roadE + roadW) / 2f; int ti = 0, ci = 0;
            Flat(flat, "Ground", roadW, p.east + 78f, -far, far, "Grass", 0f);

            // The quay: a bending line, bulging out in front of the club. Promenade on one side, the sea on the other.
            float q = roadW - 9f;
            var quay = Bend(new Vector2(q + 4f, -far), new Vector2(q - 1.5f, -66f), new Vector2(q + 2.8f, -36f), new Vector2(q - 4.5f, 0f), new Vector2(q + 2.8f, 36f), new Vector2(q - 1.5f, 66f), new Vector2(q + 4f, far));
            float QuayX(float z) { for (int i = 0; i < quay.Count - 1; i++) if (z <= quay[i + 1].y) return Mathf.Lerp(quay[i].x, quay[i + 1].x, Mathf.InverseLerp(quay[i].y, quay[i + 1].y, z)); return quay[quay.Count - 1].x; }
            FlatBetween(flat, "Promenade", quay, quay.Select(v => new Vector2(roadW, v.y)).ToList(), "Pavement", 0.012f);
            FlatBetween(flat, "Sea", quay.Select(v => new Vector2(q - 120f, v.y * 1.35f)).ToList(), quay.Select(v => new Vector2(v.x + 0.3f, v.y * 1.35f)).ToList(), "CityWater", sea);
            FlatStrip(flat, "QuayLight", quay.Select(v => v + Vector2.right * 1.5f).ToList(), 0.14f, "City", 0.03f, false, CityColour.GlowOrange);
            var edge = new CityMesh();
            void Quay(CityColour colour, params (float o, float y)[] s)
            {
                edge.Colour = colour;
                edge.Grid(quay.Count, s.Length, (i, k) => { var d = (quay[Mathf.Min(quay.Count - 1, i + 1)] - quay[Mathf.Max(0, i - 1)]).normalized; var v = quay[i] + new Vector2(-d.y, d.x) * s[k].o; return new Vector3(v.x, GroundTop + s[k].y, v.y); },
                    (i, k) => new Vector3(-1f, 0.6f, 0f), false);
            }
            Quay(CityColour.White, (-0.75f, 0f), (-0.7f, 0.34f), (-0.45f, 0.45f), (0.1f, 0.42f), (0.3f, 0.22f), (0.28f, -0.1f), (0.1f, -0.24f));
            Quay(CityColour.Orange, (0.1f, -0.22f), (0.24f, -0.32f), (0.2f, -0.5f), (0f, -0.56f));
            Quay(CityColour.Charcoal, (0.02f, -0.52f), (0f, sea - 0.3f));
            // Two piers with boats.
            foreach (var z in new[] { -30f, 34f })
            {
                float x1 = QuayX(z) + 0.2f, x0 = x1 - 24f; var deck = RoundRect(x0, x1, z - 1.6f, z + 1.6f, 1.5f, 4); var c = new Vector2((x0 + x1) / 2f, z);
                edge.Colour = CityColour.Wood; edge.Grid(deck.Count, 2, (i, k) => { var v = k == 0 ? deck[i] : new Vector2(Mathf.Clamp(deck[i].x, x0 + 1.5f, x1 - 1.5f), z); return new Vector3(v.x, GroundTop - 0.2f, v.y); }, (i, k) => Vector3.up);
                edge.Colour = CityColour.White; edge.Grid(deck.Count, 4, (i, k) => { var v = deck[i] + (deck[i] - c).normalized * (k == 0 ? 0f : 0.16f); return new Vector3(v.x, GroundTop + (k == 0 ? -0.19f : k == 1 ? -0.16f : k == 2 ? -0.5f : sea - 0.2f), v.y); }, (i, k) => new Vector3(deck[i % deck.Count].x - c.x, 0f, deck[i % deck.Count].y - c.y));
                PlaceBuilt(z < 0f ? "Crown_Boat" : "Crown_Boat_B", solid, x0 + 8f, z - 3.6f, 90f, sea + 0.2f); PlaceBuilt(z < 0f ? "Crown_Boat_B" : "Crown_Boat", solid, x0 + 15f, z + 3.6f, 270f, sea + 0.2f);
            }
            edge.Save(solid, "Quay", UnityEngine.Rendering.ShadowCastingMode.On, inMemory: true).sharedMaterial = _mats["CityBuilt"];
            foreach (var (x, z, yaw) in new[] { (-22f, -4f, 200f), (-44f, -52f, 20f), (-34f, 58f, 160f) }) PlaceBuilt("Crown_Yacht", solid, q + x, z, yaw, sea + 0.25f);
            PlaceBuilt("Crown_Boat", solid, q - 13f, 14f, 160f, sea + 0.2f);

            // The boulevard.
            Flat(flat, "Boulevard", roadW, roadE, -far, far, "Asphalt", 0.03f);
            foreach (var x in new[] { roadE, roadW }) FlatStrip(flat, "Kerb", new[] { new Vector2(x, -far), new Vector2(x, far) }, 0.35f, "City", 0.05f);
            for (float z = -92f; z < 92f; z += 7f) if (Mathf.Abs(z + 1.3f) > 4f) Flat(flat, "Lane", mid - 0.06f, mid + 0.06f, z, z + 2.6f, "White", 0.045f);
            for (float x = roadW + 0.7f; x < roadE - 0.4f; x += 1.1f) Flat(flat, "Zebra", x, x + 0.55f, -1.8f, 1.8f, "White", 0.045f);

            // The promenade: palms in bowls, cafe tables near the club, benches, lamps.
            for (float z = -84f; z <= 84f; z += 14f)
            {
                Palm(solid, QuayX(z) + 3.6f, z, ti++);
                PlaceModel("LampPost", solid, new Vector3(roadW - 0.9f, GroundTop, z + 7f), 90f);
                if (Mathf.Abs(z) > 30f) PlaceModel("Bench_Outdoor", solid, new Vector3(QuayX(z + 5f) + 2.6f, GroundTop, z + 5f), 270f);
            }
            int cafe = 0; foreach (var z in new[] { -22f, -18f, -8f, 5f, 9f, 20f }) PlaceBuilt(cafe++ % 2 == 0 ? "Crown_Parasol" : "Crown_Parasol_B", solid, QuayX(z) + 4.4f + cafe % 3 * 0.7f, z, cafe * 50f);

            // Forecourt: through the ring to the fountain, banners and palms either side.
            FlatShape(flat, "Forecourt", RoundRect(courtW + 0.4f, p.front, -17.5f, 17.5f, 3f), "Pavement", 0.010f);
            foreach (var side in new[] { -1f, 1f })
            {
                FlatStrip(flat, "WalkLine", Bend(new Vector2(courtW + 0.6f, side * 2.4f), new Vector2(p.front - 13.5f, side * 3f), new Vector2(p.front - 9f, side * 5.6f), new Vector2(p.front - 4.5f, side * 3f), new Vector2(p.front - 1.5f, side * 2.4f)), 0.2f, "City", 0.024f, false, CityColour.Orange);
                for (int i = 0; i < 4; i++) PlaceBuilt(i % 2 == 0 ? "Crown_Banner" : "Crown_Banner_B", solid, p.front - 2.6f - i * 3.6f, side * 14.6f, side > 0f ? 200f : 160f);
                Palm(solid, p.front - 4f, side * 9.6f, ti++, true, 0f); Palm(solid, p.front - 13f, side * 9.6f, ti++, true, 0f);
                PlaceModel("Bench_Outdoor", solid, new Vector3(p.front - 8.5f, GroundTop, side * 9.6f), side > 0f ? 180f : 0f);
            }
            PlaceBuilt("Crown_Gate", solid, p.front - 15f, 0f, 90f);
            PlaceBuilt("Crown_Fountain", solid, p.front - 9f, 0f, 90f);

            // Luxury cars: along the boulevard and in the court south of the club.
            void Lux(float x, float z, float yaw) =>
                PlaceModel(LuxuryModels[ci % LuxuryModels.Length], solid, new Vector3(x, GroundTop, z), yaw, null, LuxuryPaints[(ci / 2 + ci++) % LuxuryPaints.Length]);
            foreach (var z in new[] { -44f, -28f, 26f, 48f }) Lux(roadE - 1.5f, z, 180f);
            foreach (var z in new[] { -56f, -15f, 34f }) Lux(roadW + 1.5f, z, 0f);
            float cz1 = p.south - 3.4f, cz0 = cz1 - 15f, cx0 = p.front + 3f, cx1 = p.east - 4f, cm = (cz0 + cz1) / 2f;
            FlatStrip(flat, "Drive", Bend(new Vector2(roadE - 0.1f, cm - 3f), new Vector2(roadE + 7f, cm - 2.4f), new Vector2(cx0 + 2f, cm)), 6f, "Pavement", 0.011f);
            FlatShape(flat, "CarCourt", RoundRect(cx0, cx1, cz0, cz1, 5f), "Pavement", 0.024f);
            FlatStrip(flat, "CarCourtLine", RoundRect(cx0, cx1, cz0, cz1, 5f), 0.25f, "City", 0.036f, true, CityColour.Blue);
            int bay = 0;
            for (float x = cx0 + 6f; x < cx1 - 5f; x += 6f, bay++) { if (bay % 4 != 2) Lux(x, cz1 - 3.2f, 8f); if (bay % 3 != 1) Lux(x + 1.5f, cz0 + 3.2f, 188f); }
            foreach (var x in new[] { cx0 + 18f, cx0 + 42f }) { FlatShape(flat, "IslandRim", Blob(x, cm, 3f, 1.3f, x, 0.22f), "City", 0.036f); FlatShape(flat, "Island", Blob(x, cm, 3f, 1.3f, x), "Grass", 0.05f); Palm(solid, x, cm, ti++, false, 0f, 0.9f); }

            // The garden beyond it: pools with white rims, a wandering path, palms and round trees.
            float gz = cz0 - 17f;
            FlatStrip(flat, "GardenPath", Bend(new Vector2(roadE + 0.2f, gz + 8f), new Vector2(cx0 + 6f, gz + 6f), new Vector2(cx0 + 24f, gz - 7f), new Vector2(cx0 + 44f, gz + 7f), new Vector2(cx1 + 2f, gz - 4f), new Vector2(p.east + 30f, gz - 2f)), 2.6f, "Pavement", 0.02f);
            foreach (var (x, z, rx, rz, seed) in new[] { (cx0 + 10f, gz - 5f, 7f, 4f, 0.4f), (cx0 + 27f, gz + 5f, 7.5f, 4f, 2.2f), (cx0 + 47f, gz - 6f, 8f, 4.2f, 4f) })
            { FlatShape(flat, "PoolRim", Blob(x, z, rx, rz, seed, 0.5f), "City", 0.03f); FlatShape(flat, "Pool", Blob(x, z, rx, rz, seed), "CityWater", 0.045f); }
            foreach (var (x, z) in new[] { (0f, 1f), (18f, -5f), (19f, 9f), (36f, -2f), (38f, 11f), (57f, 1f), (59f, 10f) }) Palm(solid, cx0 + x, gz + z, ti++, false, 0f, 1.1f);
            foreach (var (x, z) in new[] { (-9f, -9f), (4f, -15f), (21f, -16f), (37f, -15f), (56f, -16f), (68f, -9f) }) Tree(solid, new Vector3(cx0 + x, 0f, gz + z), 0.95f, ti++);

            // North and east: paved walks with palms, two hotels, the towers behind them.
            FlatShape(flat, "NorthWalk", RoundRect(p.front, p.east + 7f, p.north + 1f, p.north + 8f, 3f), "Pavement", 0.010f);
            FlatShape(flat, "EastWalk", RoundRect(p.east + 1f, p.east + 8f, p.south, p.north + 5f, 3f), "Pavement", 0.011f);
            for (float x = p.front + 5f; x < p.east; x += 13f) Palm(solid, x, p.north + 5f, ti++, true, 0f);
            for (float z = -15f; z < 20f; z += 13f) Palm(solid, p.east + 5f, z, ti++);
            Built(solid, "Crown_Hotel", p.front + 21f, p.north + 20f, Vector3.back); Built(solid, "Crown_Hotel_B", p.east + 20f, -6f, Vector3.left);
            Built(solid, "Crown_Leaf", p.east + 14f, p.north + 24f, Vector3.back); Built(solid, "Crown_Leaf_B", p.front - 2f, p.north + 46f, Vector3.back); Built(solid, "Crown_Rings", p.east + 24f, -44f, Vector3.left); Built(solid, "Crown_Rings", p.front + 36f, p.north + 50f, Vector3.back);
            return SiteSignAt(land, solid, new Vector3(courtW + 1.6f, 0f, 11.5f), 90f);
        }
    }
}
