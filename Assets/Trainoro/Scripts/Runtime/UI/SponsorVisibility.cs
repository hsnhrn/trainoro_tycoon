using System.Collections.Generic;
using Trainoro.Simulation;
using TMPro;
using UnityEngine;

namespace Trainoro
{
    /// <summary>
    /// DR-035 (user, 2026-12-02): every sponsor is shown in the hall, more for those who pay more.
    /// <list type="bullet">
    /// <item>A sponsor atlas: each sponsor's name, white on its colour, rendered once by a hidden camera into one texture.</item>
    /// <item>Far wall: a big banner per Premium sponsor, a smaller sign per Partner.</item>
    /// <item>Separator boards on both faces of every separator, shared by category (Title 40 %, Premium 20 % each,
    /// Partner 5 % each, Supporters the rest), in runs along the lines.</item>
    /// </list>
    /// <item>BRAND-001: Trainoro's separators show its big barrier print; before the league (no sponsors yet) every fourth one.</item>
    /// Walls and boards are one combined mesh with one unlit material (+1 draw call, the Trainoro prints +1). The best-paying sponsor
    /// is on the main club banner (<see cref="SponsorBannerView"/>), the shirts are <see cref="ShirtPrints"/>. Rebuilt when the sponsor list
    /// or the separators change (checked about once a second).
    /// </summary>
    public sealed class SponsorVisibility : MonoBehaviour
    {
        const int AtlasW = 512, AtlasH = 1024, Rows = 16, HiddenLayer = 31;
        static readonly Color[] Palette =
        {
            new Color(0.70f, 0.08f, 0.10f), new Color(0.10f, 0.30f, 0.70f), new Color(0.08f, 0.45f, 0.20f), new Color(0.90f, 0.45f, 0.05f),
            new Color(0.40f, 0.15f, 0.55f), new Color(0.05f, 0.45f, 0.50f), new Color(0.10f, 0.10f, 0.12f), new Color(0.75f, 0.60f, 0.10f),
        };

        Club _club;
        TrainingHallView _hall;
        RenderTexture _atlas;
        Material _mat;
        Mesh _mesh;
        MeshRenderer _renderer, _printRenderer;
        Mesh _printMesh;
        Material _printMat;
        string _signature;
        float _nextCheck;
        readonly Dictionary<int, int> _row = new Dictionary<int, int>(); // sponsor id → atlas row

        /// <summary>For the first hall, and for every hall shown after it (KI-172: only the first one had signs).</summary>
        public static SponsorVisibility Attach(Club club, TrainingHallView hall = null)
        {
            if (hall == null) hall = FindFirstObjectByType<TrainingHallView>();
            if (hall == null || club == null) return null;
            var v = hall.GetComponent<SponsorVisibility>();
            if (v == null) v = hall.gameObject.AddComponent<SponsorVisibility>();
            v._club = club;
            v._hall = hall;
            return v;
        }

        public Texture Atlas => _atlas;
        /// <summary>UV rect of a sponsor's row in the atlas.</summary>
        public Rect RowRect(Sponsor s) => _row.TryGetValue(s.Id, out int r) ? new Rect(0f, 1f - (r + 1f) / Rows, 1f, 1f / Rows) : Rect.zero;

        void LateUpdate()
        {
            if (_club == null || _hall == null || _hall.State == null || Time.unscaledTime < _nextCheck) return;
            _nextCheck = Time.unscaledTime + 1f;
            string sig = Signature();
            if (sig == _signature) return;
            _signature = sig;
            Rebuild();
        }

        string Signature()
        {
            var sb = new System.Text.StringBuilder();
            if (GameBootstrap.Visiting) return "visiting";
            foreach (var s in _club.Sponsors.Active) sb.Append(s.Id).Append(':').Append((int)s.Category).Append(',');
            sb.Append('|');
            foreach (var item in _hall.State.Layout.Items)
                if (item.Definition.category == EquipmentCategory.Separator) sb.Append(item.Id).Append('@').Append(item.X).Append('.').Append(item.Y).Append('.').Append(item.Rotation).Append(',');
            return sb.ToString();
        }

        // ---------------------------------------------------------------- Build

        void Rebuild()
        {
            var sponsors = new List<Sponsor>(_club.Sponsors.Active);
            if (_renderer == null && !CreateRenderer()) return;
            if (GameBootstrap.Visiting) { _renderer.enabled = _printRenderer.enabled = false; return; }
            if (sponsors.Count > 0) RenderAtlas(sponsors);

            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            BuildWallSigns(sponsors, v, uv, tris);
            var print = new PrintMesh();
            BuildBoards(v, uv, tris, print);
            _mesh.Clear();
            _mesh.SetVertices(v); _mesh.SetUVs(0, uv); _mesh.SetTriangles(tris, 0);
            _mesh.RecalculateBounds();
            _renderer.enabled = v.Count > 0;
            _printMesh.Clear();
            _printMesh.SetVertices(print.v); _printMesh.SetNormals(print.n); _printMesh.SetUVs(0, print.uv); _printMesh.SetTriangles(print.tris, 0);
            _printMesh.RecalculateBounds();
            _printRenderer.enabled = print.v.Count > 0;
        }

        sealed class PrintMesh
        {
            public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<int> tris = new List<int>();
        }

        /// <summary>
        /// A URP Unlit material. Built from <c>Resources/SponsorUnlit.mat</c> so the shader ships in player builds:
        /// <c>Shader.Find</c> alone returned null on the phone (no asset referenced URP Unlit, so the build stripped it).
        /// </summary>
        internal static Material NewUnlit(string name)
        {
            if (_unlitTemplate == null) _unlitTemplate = Resources.Load<Material>(UnlitTemplatePath);
            if (_unlitTemplate != null) return new Material(_unlitTemplate) { name = name };
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            return shader != null ? new Material(shader) { name = name } : null;
        }
        const string UnlitTemplatePath = "SponsorUnlit";
        static Material _unlitTemplate;

        bool CreateRenderer()
        {
            var mat = NewUnlit("SponsorAtlas");
            if (mat == null)
            {
                Debug.LogError($"[Trainoro] Sponsor visibility off: Resources/{UnlitTemplatePath}.mat (URP Unlit) missing");
                enabled = false;
                return false;
            }
            _mat = mat;
            var go = new GameObject("SponsorVisibility");
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            _mesh = new Mesh { name = "SponsorBoards" };
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = go.AddComponent<MeshRenderer>();
            _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.sharedMaterial = _mat;

            var prints = new GameObject("TrainoroBarriers");
            prints.transform.SetParent(go.transform, false);
            _printMesh = new Mesh { name = "TrainoroBarriers" };
            prints.AddComponent<MeshFilter>().sharedMesh = _printMesh;
            _printRenderer = prints.AddComponent<MeshRenderer>();
            _printRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _printRenderer.receiveShadows = false;
            _printMat = NewUnlit("TrainoroBarriers");
            _printMat.SetTexture("_BaseMap", Resources.Load<Texture2D>(BarrierPrint.Texture));
            _printMat.SetColor("_BaseColor", new Color(0.86f, 0.86f, 0.86f)); // unlit: a little darker, so it does not shine
            _printRenderer.sharedMaterial = _printMat;
            return true;
        }

        /// <summary>One row per sponsor: its colour with the name in white. A hidden camera renders it once.</summary>
        void RenderAtlas(List<Sponsor> sponsors)
        {
            if (_atlas == null)
            {
                _atlas = new RenderTexture(AtlasW, AtlasH, 16, RenderTextureFormat.ARGB32) { name = "SponsorAtlas", useMipMap = true, autoGenerateMips = true, anisoLevel = 4 };
                _atlas.Create();
                _mat.SetTexture("_BaseMap", _atlas);
            }
            _row.Clear();
            var root = new GameObject("SponsorAtlasStage") { layer = HiddenLayer };
            root.transform.position = new Vector3(0f, -500f, 0f);
            var temp = new List<Object>();
            float rowH = 1f, width = rowH * AtlasW / (AtlasH / (float)Rows); // 8 units wide per 1 unit row
            for (int i = 0; i < sponsors.Count && i < Rows; i++)
            {
                var s = sponsors[i];
                _row[s.Id] = i;
                var sign = s.IsTrainoro ? Resources.Load<Texture2D>("Decor/TrainoroSign") : null; // SPON-002: its own logo and colours
                float y = (Rows / 2f - i - 0.5f) * rowH;
                var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.Destroy(bg.GetComponent<Collider>());
                bg.layer = HiddenLayer;
                bg.transform.SetParent(root.transform, false);
                bg.transform.localPosition = new Vector3(0f, y, 1f);
                bg.transform.localScale = new Vector3(width, rowH * 0.98f, 1f);
                var m = NewUnlit("SponsorRow"); m.SetColor("_BaseColor", sign != null ? Color.white : Palette[Mathf.Abs(s.ColorIndex) % Palette.Length]); temp.Add(m);
                bg.GetComponent<MeshRenderer>().sharedMaterial = m;
                if (sign != null) { m.SetTexture("_BaseMap", sign); continue; }

                var tgo = new GameObject("Name") { layer = HiddenLayer };
                tgo.transform.SetParent(root.transform, false);
                tgo.transform.localPosition = new Vector3(0f, y, 0.5f);
                var t = tgo.AddComponent<TextMeshPro>();
                t.rectTransform.sizeDelta = new Vector2(width * 0.84f, rowH * 0.7f); // margin so long names never touch the board edge
                t.text = s.Name.ToUpperInvariant();
                t.fontStyle = FontStyles.Bold;
                t.alignment = TextAlignmentOptions.Center;
                t.color = Color.white;
                t.enableAutoSizing = true; t.fontSizeMin = 1f; t.fontSizeMax = 9f;
                t.textWrappingMode = TextWrappingModes.NoWrap;
            }
            var camGo = new GameObject("SponsorAtlasCamera");
            camGo.transform.SetParent(root.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 0f, -5f);
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = Rows * rowH / 2f;
            cam.aspect = AtlasW / (float)AtlasH;
            cam.cullingMask = 1 << HiddenLayer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.9f, 0.9f, 0.9f, 1f); // unused rows: plain white board
            cam.nearClipPlane = 0.1f; cam.farClipPlane = 20f;
            cam.targetTexture = _atlas;
            cam.enabled = false;
            cam.Render();
            cam.targetTexture = null;
            Object.Destroy(root);
            foreach (var o in temp) Object.Destroy(o);
        }

        // ---------------------------------------------------------------- Geometry

        Vector3 HallCentre => _hall.transform.TransformPoint(_hall.gridOrigin + new Vector3(_hall.gridSize.x * HallLayout.CellSize / 2f, 0f, _hall.gridSize.y * HallLayout.CellSize / 2f));
        float HalfDepth => _hall.gridSize.y * HallLayout.CellSize / 2f;

        /// <summary>Far (north) wall: Premium banners high up, Partner signs below them.</summary>
        void BuildWallSigns(List<Sponsor> sponsors, List<Vector3> v, List<Vector2> uv, List<int> tris)
        {
            var c = HallCentre;
            var wallN = -_hall.transform.forward;                  // the far wall's face looks back into the hall
            float z = HalfDepth + 0.44f;                            // just in front of the wall surface
            float half = _hall.gridSize.x * HallLayout.CellSize / 2f;
            var premium = sponsors.FindAll(s => s.Category == SponsorCategory.Premium);
            var partner = sponsors.FindAll(s => s.Category == SponsorCategory.Partner);
            for (int i = 0; i < premium.Count; i++)
                Quad(c + _hall.transform.right * BayX(i, premium.Count, half, 4.8f) + _hall.transform.forward * z + Vector3.up * 4.3f, wallN, 4.8f, 0.6f, premium[i], v, uv, tris);
            for (int i = 0; i < partner.Count; i++)
                Quad(c + _hall.transform.right * BayX(i, partner.Count, half, 3.2f) + _hall.transform.forward * z + Vector3.up * 2.9f, wallN, 3.2f, 0.4f, partner[i], v, uv, tris);
        }

        /// <summary>
        /// The north wall's open bays (HallKitBuilder: 2 m modules "PVPCPVPCPVP" from x −11 to +11, columns at x ±4):
        /// bay centres −8, 0, +8, 6 m wide. Signs stay inside a bay so the columns never cut them.
        /// KI-202: in the small halls (13 m of floor) the outer signs move inwards, so they stay on the wall.
        /// </summary>
        public static float BayX(int i, int count, float halfWidth, float signWidth)
        {
            float side = Mathf.Min(8f, halfWidth - signWidth / 2f - 0.1f);
            return count == 1 ? 0f : count == 2 ? (i == 0 ? -side : side) : (i - 1) * side;
        }

        /// <summary>Separator boards: shares by category, contiguous runs along the separator order, both faces.</summary>
        void BuildBoards(List<Vector3> v, List<Vector2> uv, List<int> tris, PrintMesh print)
        {
            var seps = new List<Transform>();
            var thick = new HashSet<Transform>(); // SHOP-001: an LED board is thicker than a cloth one
            foreach (var item in _hall.State.Layout.Items)
            {
                if (item.Definition.category != EquipmentCategory.Separator) continue;
                var go = _hall.GetItemView(item.Id);
                if (go != null && go.activeInHierarchy) { seps.Add(go.transform); if (item.Definition.sponsorBonus > 0f) thick.Add(go.transform); }
            }
            if (seps.Count == 0) return;
            seps.Sort((a, b) => a.position.z != b.position.z ? a.position.z.CompareTo(b.position.z) : a.position.x.CompareTo(b.position.x));

            var order = BoardOrder(_club.Sponsors.BoardShares(), seps.Count, out var trainoro);
            int prints = 0;
            for (int i = 0; i < seps.Count; i++)
            {
                if (order[i] == null && !trainoro[i]) continue;
                var t = seps[i];
                var n = new Vector3(t.forward.x, 0f, t.forward.z).normalized;
                var centre = new Vector3(t.position.x, _hall.FloorPlane.ClosestPointOnPlane(t.position).y + 0.40f, t.position.z);
                float off = thick.Contains(t) ? 0.036f : 0.011f;
                if (trainoro[i])
                {
                    var middle = centre + Vector3.down * 0.02f;
                    off += 0.006f; // in front of the separator's white stripe
                    int design = prints++ % 2;
                    BarrierPrint.Quad(middle + n * off, n, 1.4f, 0.43f, design, print.v, print.n, print.uv, print.tris);
                    BarrierPrint.Quad(middle - n * off, -n, 1.4f, 0.43f, design, print.v, print.n, print.uv, print.tris);
                    continue;
                }
                Quad(centre + n * off, n, 1.3f, 0.26f, order[i], v, uv, tris);
                Quad(centre - n * off, -n, 1.3f, 0.26f, order[i], v, uv, tris);
            }
        }

        /// <summary>
        /// Who is on which separator, along the line: runs by share. Trainoro alone: one in three, or by its share; without any
        /// sponsor (before the league): one in four. The others stay plain.
        /// </summary>
        public static Sponsor[] BoardOrder(List<(Sponsor sponsor, float share)> shares, int count, out bool[] trainoro)
        {
            var order = new Sponsor[count];
            trainoro = new bool[count];
            if (shares.Count == 0 || (shares.Count == 1 && shares[0].sponsor.IsTrainoro))
            {
                int step = shares.Count == 0 ? 4 : Mathf.Max(1, Mathf.RoundToInt(1f / Mathf.Max(0.05f, shares[0].share)));
                for (int i = Mathf.Min(1, count - 1); i >= 0 && i < count; i += step) trainoro[i] = true;
                return order;
            }
            int at = 0;
            for (int k = 0; k < shares.Count; k++)
            {
                int n = k == shares.Count - 1 ? count - at : Mathf.Max(1, Mathf.RoundToInt(shares[k].share * count));
                for (int j = 0; j < n && at < count; j++, at++) { order[at] = shares[k].sponsor; trainoro[at] = shares[k].sponsor.IsTrainoro; }
            }
            return order;
        }

        /// <summary>A quad facing <paramref name="normal"/>, readable from that side, showing the sponsor's atlas row.</summary>
        void Quad(Vector3 centre, Vector3 normal, float w, float h, Sponsor s, List<Vector3> v, List<Vector2> uv, List<int> tris)
        {
            var r = RowRect(s);
            if (r.width <= 0f) return;
            var right = Vector3.Cross(Vector3.up, -normal).normalized * (w / 2f); // the viewer's right, looking at the face
            var up = Vector3.up * (h / 2f);
            int b = v.Count;
            v.Add(centre - right - up); v.Add(centre - right + up); v.Add(centre + right + up); v.Add(centre + right - up);
            float inset = r.height * 0.06f;
            uv.Add(new Vector2(r.xMin, r.yMin + inset)); uv.Add(new Vector2(r.xMin, r.yMax - inset));
            uv.Add(new Vector2(r.xMax, r.yMax - inset)); uv.Add(new Vector2(r.xMax, r.yMin + inset));
            tris.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
        }

        void OnDestroy()
        {
            if (_atlas != null) _atlas.Release();
            if (_printMat != null) Destroy(_printMat);
        }
    }
}
