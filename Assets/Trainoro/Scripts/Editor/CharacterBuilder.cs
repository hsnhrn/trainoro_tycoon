using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Trainoro.EditorTools
{
    /// <summary>
    /// M6 characters: imports the bodies Codex exports to <c>ArtSource/Characters/export/&lt;Name&gt;/</c> (CHAR-002),
    /// makes each body's material, its four role-coloured materials and its prefab, and builds the shared people
    /// AnimatorController. Role colours keep the hall readable (DR-014 / DR-018 / DR-023): members orange, visitors
    /// grey, squad blue, coaches red. Only the garment in <c>&lt;Name&gt;_ClothMask.png</c> is recoloured (white = tint);
    /// bodies without a mask fall back to the old "blue fabric in the top-right quarter" rule (Member_A).
    /// </summary>
    public static class CharacterBuilder
    {
        const string CharacterFolder = "Assets/Trainoro/Art/Characters";
        const string PrefabFolder = "Assets/Trainoro/Prefabs/Characters";
        const string ExportFolder = "ArtSource/Characters/export";
        const string TemplateMaterial = "Assets/Trainoro/Art/Characters/Member_A/Member_A.mat"; // URP Lit, alpha clip (hair), two-sided
        const string ControllerPath = "Assets/Trainoro/Art/Animations/People.controller";

        /// <summary>Bodies used in the hall (CHAR-002). "Coach…" bodies are reserved for coaches. Member_A (crop top) is retired.</summary>
        public static readonly string[] Bodies = { "Member_A_v2", "Member_B", "Member_C", "Member_D", "Member_E",
            "Look_M1", "Look_M2", "Look_M3", "Look_M4", "Look_M5", "Look_M6", "Look_W1", "Look_W2", "Look_W3", // CHAR-011
            "Look_W4", "Look_W5", "Look_M7", "Look_M8", // CHAR-013: teenagers
            "Coach_A", "Coach_B", "Coach_C", "Coach_D", "Coach_E", "Coach_F", "Coach_G", "Coach_H", "Staff_A", "Staff_B",
            "Staff_Reception", "Staff_Cleaner", "Staff_Cafe", "Staff_Physio" }; // CHAR-008 / SYS-002 hall staff

        /// <summary>CHAR-011, CHAR-012: a new head on this finished body, in its clothes (null: a body of its own).</summary>
        public static string BaseOf(string name)
        {
            switch (name)
            {
                case "Look_M1": case "Look_M2": case "Look_M3": case "Look_M4": case "Look_M5": case "Look_M7": case "Look_M8": return "Member_B";
                case "Look_M6": return "Member_C";
                case "Look_W1": return "Member_A_v2";
                case "Look_W2": case "Look_W4": case "Look_W5": return "Member_D";
                case "Look_W3": return "Member_E";
                case "Coach_C": case "Coach_D": case "Coach_E": return "Coach_B";
                case "Coach_F": case "Coach_G": case "Coach_H": return "Coach_A";
            }
            return null;
        }

        public static bool IsCoachBody(string name) => name.StartsWith("Coach");

        /// <summary>CHAR-007: maintenance staff in work clothes, used only for the maintenance crew.</summary>
        public static bool IsStaffBody(string name) => name.StartsWith("Staff") && HallJobOf(name) == null;

        /// <summary>CHAR-008 / SYS-002: the hall-staff job a body is dressed for (null = not a hall-staff body).</summary>
        public static Trainoro.Simulation.StaffJob? HallJobOf(string name)
        {
            switch (name)
            {
                case "Staff_Reception": return Trainoro.Simulation.StaffJob.Reception;
                case "Staff_Cleaner": return Trainoro.Simulation.StaffJob.Cleaner;
                case "Staff_Cafe": return Trainoro.Simulation.StaffJob.Cafe;
                case "Staff_Physio": return Trainoro.Simulation.StaffJob.Physio;
            }
            return null;
        }

        /// <summary>CHAR-008: the job colour of a hall-staff body's work top (its "Staff" material), sRGB.</summary>
        static Color JobColour(Trainoro.Simulation.StaffJob job)
        {
            switch (job)
            {
                case Trainoro.Simulation.StaffJob.Reception: return new Color32(20, 150, 160, 255);
                case Trainoro.Simulation.StaffJob.Cleaner: return new Color32(70, 160, 60, 255);
                case Trainoro.Simulation.StaffJob.Cafe: return new Color32(150, 40, 60, 255);
                default: return new Color32(110, 170, 230, 255);
            }
        }

        /// <summary>Women's bodies (CHAR-002 / CHAR-003 / CHAR-007), for names that fit.</summary>
        public static bool IsFemaleBody(string name) =>
            name.StartsWith("Look_W") || BaseOf(name) == "Coach_B" || name == "Member_A_v2" || name == "Member_D" || name == "Member_E" || name == "Coach_B" || name == "Staff_B"
            || name == "Staff_Reception" || name == "Staff_Physio";

        /// <summary>CHAR-003: Coach_A wears the tracksuit (performance coach), Coach_B the polo (club coach).</summary>
        public static Trainoro.Simulation.CoachRole CoachRoleOf(string name) =>
            (BaseOf(name) ?? name) == "Coach_B" ? Trainoro.Simulation.CoachRole.Club : Trainoro.Simulation.CoachRole.Performance;

        public static readonly (string role, Color colour, Color second)[] Roles =
        {
            ("Member", new Color(0.95f, 0.45f, 0.1f), Color.white),
            ("Visitor", new Color(0.6f, 0.62f, 0.66f), Color.white),
            ("Squad", new Color(0.2f, 0.45f, 0.95f), Color.white),
            ("Coach", new Color(0.78f, 0.12f, 0.16f), Color.white),
            ("Staff", new Color(1f, 0.55f, 0.05f), Color.white), // MAINT-001 / CHAR-007: maintenance orange
        };

        [MenuItem("Trainoro/Build Character Assets")]
        public static void Build()
        {
            ImportExports();
            foreach (var name in Bodies) BuildBody(name);
            FinishBuild();
        }

        /// <summary>CHAR-008 / SYS-002: builds only the four hall-staff bodies (the others are left as they are).</summary>
        [MenuItem("Trainoro/Build Hall Staff Bodies")]
        public static void BuildHallStaff()
        {
            ImportExports();
            foreach (var name in Bodies) if (HallJobOf(name) != null) BuildBody(name);
            FinishBuild();
        }

        static void BuildBody(string name)
        {
            if (BaseOf(name) != null) { BuildLook(name); return; }
            {
                if (!File.Exists($"{CharacterFolder}/{name}/{name}.fbx")) { Debug.LogWarning($"[Trainoro] {name}.fbx missing, skipped"); return; }
                PrepareAtlas($"{CharacterFolder}/{name}/{name}_Atlas.png");
                if (HasOutfits(name)) PadOutfits(name);
                BuildBaseMaterial(name);
                if (HasOutfits(name)) BuildOutfitMaterials(name); else BuildRoleMaterials(name);
                BuildPrefab(name);
            }
        }

        /// <summary>CHAR-011: builds only the new heads, their light meshes, and puts them into the hall's scene.</summary>
        [MenuItem("Trainoro/Build Player and Coach Looks")]
        public static void BuildLooks()
        {
            ImportExports();
            foreach (var name in Bodies) if (BaseOf(name) != null) BuildLook(name);
            AssetDatabase.SaveAssets();
            FarPeopleBuilder.Build();
            var life = Object.FindFirstObjectByType<ClubLifeDirector>();
            if (life == null) { Debug.LogWarning("[Trainoro] Player looks: open the hall scene to put them in."); return; }
            TrainingHallBuilder.AssignCharacters(life);
            EditorUtility.SetDirty(life);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(life.gameObject.scene);
            Debug.Log("[Trainoro] Player looks built.");
        }

        /// <summary>The base body's prefab with another body mesh (head, hair, skin) on its own skeleton.</summary>
        static void BuildLook(string name)
        {
            string dir = $"{CharacterFolder}/{name}", wears = BaseOf(name);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{dir}/{name}.fbx");
            var source = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/{wears}.prefab");
            if (model == null || source == null) { Debug.LogError($"[Trainoro] {name}: model or {wears} missing"); return; }
            PrepareAtlas($"{dir}/{name}_Atlas.png");
            bool coach = IsCoachBody(name); // a coach's clothes are part of the body: one mesh, one picture, one material per role
            Material Like(string suffix)
            {
                string path = $"{dir}/{name}{suffix}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                var like = AssetDatabase.LoadAssetAtPath<Material>($"{CharacterFolder}/{wears}/{wears}{suffix}.mat");
                if (m == null) { m = new Material(like); AssetDatabase.CreateAsset(m, path); }
                SetAtlas(m, AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{name}_Atlas.png"));
                return m;
            }
            var mat = Like(coach ? "" : "_Body");
            if (coach) foreach (var (role, _, _) in Roles) Like("_" + role); // the base body's cloth mask fits: the clothes are its own
            string part = coach ? "_Mesh" : "_Body";

            var go = (GameObject)PrefabUtility.InstantiatePrefab(source);
            var from = model.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name.EndsWith(part));
            var to = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name.EndsWith(part));
            var bones = new Dictionary<string, Transform>();
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) bones[t.name] = t;
            var rest = new Dictionary<string, Matrix4x4>();
            for (int i = 0; i < to.bones.Length; i++) rest[to.bones[i].name] = to.sharedMesh.bindposes[i];
            float off = 0f; var skeleton = new Transform[from.bones.Length];
            for (int i = 0; i < skeleton.Length; i++)
            {
                string bone = from.bones[i].name;
                if (!bones.TryGetValue(bone, out skeleton[i])) { Debug.LogError($"[Trainoro] {name}: {wears} has no bone {bone}"); Object.DestroyImmediate(go); return; }
                if (rest.TryGetValue(bone, out var m)) for (int k = 0; k < 16; k++) off = Mathf.Max(off, Mathf.Abs(m[k] - from.sharedMesh.bindposes[i][k]));
            }
            if (off > 0.002f) { Debug.LogError($"[Trainoro] {name}: rests differently from {wears} ({off:0.0000})"); Object.DestroyImmediate(go); return; }
            to.sharedMesh = from.sharedMesh;
            to.bones = skeleton;
            to.rootBone = bones[from.rootBone.name];
            to.localBounds = from.localBounds;
            to.sharedMaterial = mat;
            go.name = name;
            PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabFolder}/{name}.prefab");
            Object.DestroyImmediate(go);
            Debug.Log($"[Trainoro] {name}: {from.sharedMesh.triangles.Length / 3} triangles on {wears}, rest pose within {off:0.000000}");
        }

        static void FinishBuild()
        {
            ImportOwnClips();
            BuildController();
            AssetDatabase.SaveAssets();
            // Keep the open scene's people pointing at the rebuilt assets.
            var life = Object.FindFirstObjectByType<ClubLifeDirector>();
            if (life != null && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                TrainingHallBuilder.AssignCharacters(life);
                EditorUtility.SetDirty(life);
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(life.gameObject.scene);
            }
            Debug.Log("[Trainoro] Character assets built (bodies, role materials, prefabs, People.controller).");
        }

        /// <summary>Copies newer FBX / atlas / mask files from ArtSource exports into Assets (Codex never writes into Assets).</summary>
        public static void ImportExports()
        {
            foreach (var name in Bodies)
            {
                string src = $"{ExportFolder}/{name}", dst = $"{CharacterFolder}/{name}";
                if (!Directory.Exists(src)) continue;
                Directory.CreateDirectory(dst);
                bool Newer(string file) => File.Exists($"{src}/{file}") &&
                    (!File.Exists($"{dst}/{file}") || File.GetLastWriteTimeUtc($"{dst}/{file}") < File.GetLastWriteTimeUtc($"{src}/{file}"));
                // The outfits atlas and mask are padded together (PadOutfits), so a new mask (CHAR-006 B channel) brings a fresh atlas.
                bool outfitPair = Newer($"{name}_Outfits.png") || Newer($"{name}_OutfitsMask.png");
                foreach (var file in new[] { $"{name}.fbx", $"{name}_Atlas.png", $"{name}_ClothMask.png", $"{name}_Outfits.png", $"{name}_OutfitsMask.png", $"{name}_PrintRects.json", $"{name}_TrimMask.png" })
                {
                    string s = $"{src}/{file}", d = $"{dst}/{file}";
                    if (!File.Exists(s)) continue;
                    bool pair = outfitPair && (file == $"{name}_Outfits.png" || file == $"{name}_OutfitsMask.png");
                    if (!pair && !Newer(file)) continue;
                    File.Copy(s, d, true);
                }
            }
            AssetDatabase.Refresh();
        }

        /// <summary>
        /// Atlas UV rectangles (u0, v0, w, h) whose cards are alpha-tested: hair (bottom-left quarter) and eyebrows
        /// (CHAR-002 layout). Everything else is solid cloth / skin / shoes / eyes.
        /// </summary>
        static readonly Rect[] AlphaRects = { new Rect(0f, 0f, 0.5f, 0.5f), new Rect(0.875f, 0.25f, 0.125f, 0.125f) };

        /// <summary>
        /// M6 fix (KI-047): the baked atlas is transparent between its UV islands. Mip levels mixed that transparency into
        /// the island edges, the 0.5 alpha cutoff then cut holes along every seam (torn-looking shirts with skin showing
        /// through) once the camera was a few metres away. Here: (1) solid alpha everywhere except the hair / eyebrow
        /// rectangles, (2) the islands' colours are pushed out into the empty space (edge padding), so filtering at
        /// any distance only blends with matching colour. Idempotent; rewrites the copy under Assets, never ArtSource.
        /// </summary>
        public static void PrepareAtlas(string path)
        {
            if (!File.Exists(path)) return;
            var tex = LoadPng(path);
            int w = tex.width, h = tex.height;
            var px = tex.GetPixels32();
            Object.DestroyImmediate(tex);

            var filled = new bool[px.Length];
            for (int i = 0; i < px.Length; i++) filled[i] = px[i].a > 0;

            // Edge padding: grow every island outward by averaging filled neighbours, 32 rings (beyond the smallest mip
            // that still matters on the phone).
            var next = new bool[px.Length];
            for (int pass = 0; pass < 32; pass++)
            {
                bool grew = false;
                System.Array.Copy(filled, next, filled.Length);
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int i = y * w + x;
                        if (filled[i]) continue;
                        int r = 0, g = 0, b = 0, n = 0;
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int xx = x + dx, yy = y + dy;
                                if ((dx == 0 && dy == 0) || xx < 0 || yy < 0 || xx >= w || yy >= h) continue;
                                int j = yy * w + xx;
                                if (!filled[j]) continue;
                                r += px[j].r; g += px[j].g; b += px[j].b; n++;
                            }
                        if (n == 0) continue;
                        px[i] = new Color32((byte)(r / n), (byte)(g / n), (byte)(b / n), 0);
                        next[i] = true;
                        grew = true;
                    }
                System.Array.Copy(next, filled, filled.Length);
                if (!grew) break;
            }

            // Solid alpha outside the alpha-tested rectangles.
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
                    bool cards = false;
                    foreach (var rc in AlphaRects) if (rc.Contains(new Vector2(u, v))) cards = true;
                    if (!cards) px[y * w + x].a = 255;
                }

            var outTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            outTex.SetPixels32(px);
            outTex.Apply();
            File.WriteAllBytes(path, outTex.EncodeToPNG());
            Object.DestroyImmediate(outTex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }

        static void BuildBaseMaterial(string name)
        {
            string dir = $"{CharacterFolder}/{name}";
            string path = $"{dir}/{name}.mat";
            var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{name}_Atlas.png");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                var template = AssetDatabase.LoadAssetAtPath<Material>(TemplateMaterial);
                mat = template != null ? new Material(template) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            SetAtlas(mat, atlas);
        }

        static void SetAtlas(Material mat, Texture2D atlas)
        {
            mat.SetTexture("_BaseMap", atlas);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", atlas);
            EditorUtility.SetDirty(mat);
        }

        /// <summary>
        /// DR-026: sportswear colours for members and visitors (one picked per person), sRGB. No squad blue / coach red, so
        /// the squad's uniform and the staff stay distinct.
        /// </summary>
        /// Second colour = trim / panels of the CHAR-005 two-tone designs (Sport2 / Sport3).
        public static readonly (string name, Color colour, Color second)[] Kits =
        {
            ("Orange", new Color(0.95f, 0.45f, 0.10f), new Color(0.12f, 0.12f, 0.14f)),
            ("Navy", new Color(0.12f, 0.18f, 0.40f), new Color(0.95f, 0.95f, 0.95f)),
            ("Sky", new Color(0.40f, 0.68f, 0.92f), new Color(0.12f, 0.18f, 0.40f)),
            ("Teal", new Color(0.00f, 0.55f, 0.55f), new Color(0.95f, 0.55f, 0.15f)),
            ("Green", new Color(0.15f, 0.62f, 0.25f), new Color(0.95f, 0.95f, 0.95f)),
            ("Yellow", new Color(0.98f, 0.82f, 0.12f), new Color(0.08f, 0.08f, 0.09f)),
            ("Purple", new Color(0.45f, 0.22f, 0.65f), new Color(0.98f, 0.82f, 0.12f)),
            ("Black", new Color(0.08f, 0.08f, 0.09f), new Color(0.85f, 0.15f, 0.20f)),
            ("White", new Color(0.95f, 0.95f, 0.95f), new Color(0.12f, 0.18f, 0.40f)),
            ("Pink", new Color(0.95f, 0.40f, 0.62f), new Color(0.95f, 0.95f, 0.95f)),
        };

        const string CharacterShader = "Trainoro/Character";

        /// <summary>
        /// DR-026: the role materials (&lt;name&gt;_&lt;Role&gt;.mat, kept in place so scene references survive) and the kit
        /// materials (&lt;name&gt;_Kit_&lt;Colour&gt;.mat) all use <c>Trainoro/Character</c>: the one body atlas plus a grown
        /// cloth mask, recoloured in the shader. Replaces the old baked per-role atlases (deleted here), so more colours
        /// cost no texture memory. Bodies without a mask (legacy Member_A) are skipped.
        /// </summary>
        public static void BuildRoleMaterials(string character)
        {
            string dir = $"{CharacterFolder}/{character}";
            var shader = Shader.Find(CharacterShader);
            if (shader == null) { Debug.LogError($"[Trainoro] Shader {CharacterShader} not found"); return; }
            var src = LoadPng($"{dir}/{character}_Atlas.png");
            int w = src.width, h = src.height;
            Object.DestroyImmediate(src);
            float[] mask = LoadMask($"{dir}/{character}_ClothMask.png", w, h);
            if (mask == null) { Debug.LogWarning($"[Trainoro] {character}: no cloth mask, kit colours skipped"); return; }
            GrowMaskIntoPadding(mask, $"{ExportFolder}/{character}/{character}_Atlas.png", w, h);
            // ART-023: trims (coach clothes) take the second colour: G = trim, taken out of R so the two never mix.
            float[] trim = LoadMask($"{dir}/{character}_TrimMask.png", w, h);
            if (trim != null) GrowMaskIntoPadding(trim, $"{ExportFolder}/{character}/{character}_Atlas.png", w, h);

            // Grown mask, R = main colour area, G = second colour (ART-023 trims; empty without a trim mask).
            string maskPng = $"{dir}/{character}_ClothMaskGrown.png";
            var mt = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var mp = new Color32[w * h];
            for (int i = 0; i < mp.Length; i++)
            {
                float g = trim != null ? Mathf.Clamp01(trim[i]) : 0f;
                float r = Mathf.Clamp01(mask[i]) * (1f - g);
                mp[i] = new Color32((byte)Mathf.RoundToInt(r * 255f), (byte)Mathf.RoundToInt(g * 255f), 0, 255);
            }
            mt.SetPixels32(mp);
            mt.Apply();
            File.WriteAllBytes(maskPng, mt.EncodeToPNG());
            Object.DestroyImmediate(mt);
            AssetDatabase.ImportAsset(maskPng, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(maskPng) is TextureImporter ti && (ti.sRGBTexture || ti.maxTextureSize != 1024))
            {
                ti.sRGBTexture = false;
                ti.maxTextureSize = 1024;
                ti.alphaSource = TextureImporterAlphaSource.None;
                ti.SaveAndReimport();
            }
            var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{character}_Atlas.png");
            var maskTex = AssetDatabase.LoadAssetAtPath<Texture2D>(maskPng);

            void Make(string path, Color colour)
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
                else if (mat.shader != shader) mat.shader = shader;
                mat.SetTexture("_BaseMap", atlas);
                mat.SetTexture("_ClothMask", maskTex);
                mat.SetColor("_BaseColor", Color.white);
                mat.SetColor("_ClothColor", colour);
                mat.SetColor("_ClothColor2", Color.white);
                mat.SetFloat("_Cutoff", 0.5f);
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
                mat.shaderKeywords = new string[0];
                EditorUtility.SetDirty(mat);
            }
            var job = HallJobOf(character); // CHAR-008: a hall-staff body's work top is in its job colour
            foreach (var (role, colour, _) in Roles) Make($"{dir}/{character}_{role}.mat", role == "Staff" && job.HasValue ? JobColour(job.Value) : colour);
            foreach (var (kit, colour, _) in Kits) Make($"{dir}/{character}_Kit_{kit}.mat", colour);

            // The old baked role atlases are no longer used.
            foreach (var (role, _, _) in Roles)
            {
                string old = $"{dir}/{character}_Atlas_{role}.png";
                if (File.Exists(old)) AssetDatabase.DeleteAsset(old);
            }
        }

        /// <summary>CHAR-005 body: separate outfit meshes with their own atlas and RG mask.</summary>
        public static bool HasOutfits(string name) =>
            File.Exists($"{CharacterFolder}/{name}/{name}_Outfits.png") && File.Exists($"{CharacterFolder}/{name}/{name}_OutfitsMask.png");

        static readonly string[] OutfitMeshes = { "_Outfit_Street", "_Outfit_Sport1", "_Outfit_Sport2", "_Outfit_Sport3" };

        /// <summary>
        /// CHAR-005 (DR-026/027): the body mesh gets &lt;name&gt;_Body.mat (body atlas, no tint); the four outfits share one
        /// material per person. The role (&lt;name&gt;_&lt;Role&gt;.mat) and kit (&lt;name&gt;_Kit_&lt;Colour&gt;.mat) materials are
        /// kept in place (scene references survive) and now use the outfits atlas + RG mask: R main colour, G second
        /// colour. Street has an empty mask, so any of them shows it in its own colours. Codex pads atlas and mask together.
        /// </summary>
        public static void BuildOutfitMaterials(string character)
        {
            string dir = $"{CharacterFolder}/{character}";
            var shader = Shader.Find(CharacterShader);
            if (shader == null) { Debug.LogError($"[Trainoro] Shader {CharacterShader} not found"); return; }
            string atlasPath = $"{dir}/{character}_Outfits.png", maskPath = $"{dir}/{character}_OutfitsMask.png";
            SetTextureImport(atlasPath, srgb: true);
            SetTextureImport(maskPath, srgb: false);
            var bodyAtlas = AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{character}_Atlas.png");
            var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(atlasPath);
            var mask = AssetDatabase.LoadAssetAtPath<Texture2D>(maskPath);

            Material Make(string path, Texture2D baseMap, Texture2D clothMask, Color colour, Color second)
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
                else if (mat.shader != shader) mat.shader = shader;
                mat.SetTexture("_BaseMap", baseMap);
                mat.SetTexture("_ClothMask", clothMask);
                mat.SetColor("_BaseColor", Color.white);
                mat.SetColor("_ClothColor", colour);
                mat.SetColor("_ClothColor2", second);
                mat.SetFloat("_Cutoff", 0.5f);
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
                mat.shaderKeywords = new string[0];
                EditorUtility.SetDirty(mat);
                return mat;
            }
            Make($"{dir}/{character}_Body.mat", bodyAtlas, null, Color.white, Color.white);
            // CHAR-006: only the squad uniform carries sponsors.
            var print = LoadPrintRect($"{dir}/{character}_PrintRects.json", "Sport1");
            foreach (var (role, colour, second) in Roles)
            {
                var mat = Make($"{dir}/{character}_{role}.mat", atlas, mask, colour, second);
                SetPrint(mat, role == "Squad" ? print : null, role == "Squad" ? PrintPlacesOf($"{dir}/{character}_PrintRects.json") : null);
            }
            foreach (var (kit, colour, second) in Kits) SetPrint(Make($"{dir}/{character}_Kit_{kit}.mat", atlas, mask, colour, second), null);

            // The old single-mesh mask (other UV layout) is no longer used for this body.
            string grown = $"{dir}/{character}_ClothMaskGrown.png";
            if (File.Exists(grown)) AssetDatabase.DeleteAsset(grown);
        }

        [System.Serializable] public class PrintDesign { public float[] rect; public int rotation; public string upright; }
        [System.Serializable] public class PrintDesigns { public PrintDesign Sport1, Sport2, Sport3; }
        [System.Serializable] public class PrintPlaces { public PrintDesign chest, belly, back, backlow; }
        [System.Serializable] public class PrintRects { public string body; public int texture; public PrintDesigns designs; public PrintPlaces places; }

        /// <summary>CHAR-006: (u0, v0, u1, v1) and quarter turns CCW of one design's chest print area, or null.</summary>
        public static (Vector4 rect, int quarterTurns)? ParsePrintRect(string json, string design)
        {
            if (string.IsNullOrEmpty(json)) return null;
            var data = JsonUtility.FromJson<PrintRects>(json);
            var d = data?.designs == null ? null : design == "Sport1" ? data.designs.Sport1 : design == "Sport2" ? data.designs.Sport2 : design == "Sport3" ? data.designs.Sport3 : null;
            if (d?.rect == null || d.rect.Length != 4 || d.rect[2] <= d.rect[0] || d.rect[3] <= d.rect[1]) return null;
            return (new Vector4(d.rect[0], d.rect[1], d.rect[2], d.rect[3]), ((d.rotation / 90) % 4 + 4) % 4);
        }

        static (Vector4 rect, int quarterTurns)? LoadPrintRect(string path, string design)
        {
            if (!File.Exists(path)) return null;
            var r = ParsePrintRect(File.ReadAllText(path), design);
            if (r == null) Debug.LogWarning($"[Trainoro] {path}: no valid {design} print rect");
            return r;
        }

        /// <summary>BRAND-001: the places (chest, front below it, back, back below), written by brand001_print_places.py.</summary>
        public static Vector4[] PrintPlacesOf(string path)
        {
            var d = File.Exists(path) ? JsonUtility.FromJson<PrintRects>(File.ReadAllText(path))?.places : null;
            Vector4 R(PrintDesign p) => p?.rect != null && p.rect.Length == 4 ? new Vector4(p.rect[0], p.rect[1], p.rect[2], p.rect[3]) : Vector4.zero;
            return d == null ? null : new[] { R(d.chest), R(d.belly), R(d.back), R(d.backlow) };
        }

        /// <summary>BRAND-001: only the print places of the squad materials (no new import of the people).</summary>
        [MenuItem("Trainoro/Characters/Update shirt print places")]
        public static void UpdatePrintPlaces()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Material _Squad", new[] { CharacterFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid), json = path.Replace("_Squad.mat", "_PrintRects.json");
                if (!path.EndsWith("_Squad.mat") || !File.Exists(json)) continue;
                SetPrint(AssetDatabase.LoadAssetAtPath<Material>(path), LoadPrintRect(json, "Sport1"), PrintPlacesOf(json));
                var q = PrintPlacesOf(json); Debug.Log($"[Trainoro] Print places: {path} {q[0]} {q[1]} {q[2]} {q[3]}");
            }
            AssetDatabase.SaveAssets();
        }

        static void SetPrint(Material mat, (Vector4 rect, int quarterTurns)? print, Vector4[] more = null)
        {
            for (int i = 1; i < 4; i++) mat.SetVector("_PrintRect" + i, more != null ? more[i] : Vector4.zero);
            var first = print?.rect ?? Vector4.zero;
            mat.SetVector("_PrintRect", more != null && more[0] != Vector4.zero ? more[0] : first); // BRAND-002: larger than CHAR-006's
            mat.SetVector("_BadgePlace", ClubLifeDirector.BadgeRect(first, print?.quarterTurns ?? 0));
            mat.SetFloat("_PrintRot", print?.quarterTurns ?? 0);
            mat.SetColor("_PrintColor", Color.white);
            EditorUtility.SetDirty(mat);
        }

        /// <summary>
        /// KI-047 for the outfits atlas: Codex pads islands by 6 px on a black background, which the phone's lower mips
        /// blend into garment edges (dark seams). Grows the islands' colour 32 rings into the black, and the RG mask with
        /// it (max of neighbours, like <see cref="GrowMaskIntoPadding"/>). Empty = exactly black in the atlas (no fabric
        /// is pure black). Rewrites the Assets copies only; idempotent (a padded atlas has no black left).
        /// </summary>
        public static void PadOutfits(string name)
        {
            string dir = $"{CharacterFolder}/{name}";
            string atlasPath = $"{dir}/{name}_Outfits.png", maskPath = $"{dir}/{name}_OutfitsMask.png";
            var at = LoadPng(atlasPath); var mt = LoadPng(maskPath);
            int w = at.width, h = at.height;
            var px = at.GetPixels32(); var mp = mt.GetPixels32();
            bool sameSize = mt.width == w && mt.height == h;
            Object.DestroyImmediate(at); Object.DestroyImmediate(mt);
            if (!sameSize) { Debug.LogWarning($"[Trainoro] {name}: outfits mask size differs, not padded"); return; }
            var filled = new bool[px.Length];
            int empty = 0;
            for (int i = 0; i < px.Length; i++) { filled[i] = px[i].r + px[i].g + px[i].b > 0; if (!filled[i]) empty++; }
            if (empty == 0) { StripPrintChannel(maskPath, w, h, mp); return; }
            var next = new bool[px.Length];
            for (int pass = 0; pass < 32; pass++)
            {
                bool grew = false;
                System.Array.Copy(filled, next, filled.Length);
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int i = y * w + x;
                        if (filled[i]) continue;
                        int r = 0, g = 0, b = 0, n = 0, mr = 0, mg = 0;
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int xx = x + dx, yy = y + dy;
                                if ((dx == 0 && dy == 0) || xx < 0 || yy < 0 || xx >= w || yy >= h) continue;
                                int j = yy * w + xx;
                                if (!filled[j]) continue;
                                r += px[j].r; g += px[j].g; b += px[j].b; n++;
                                mr = Mathf.Max(mr, mp[j].r); mg = Mathf.Max(mg, mp[j].g);
                            }
                        if (n == 0) continue;
                        px[i] = new Color32((byte)Mathf.Max(1, r / n), (byte)(g / n), (byte)(b / n), 255);
                        mp[i] = new Color32((byte)mr, (byte)mg, 0, 255);
                        next[i] = true;
                        grew = true;
                    }
                System.Array.Copy(next, filled, filled.Length);
                if (!grew) break;
            }
            void Write(string path, Color32[] data)
            {
                var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
                t.SetPixels32(data);
                t.Apply();
                File.WriteAllBytes(path, t.EncodeToPNG());
                Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
            Write(atlasPath, px);
            for (int i = 0; i < mp.Length; i++) mp[i].b = 0;
            Write(maskPath, mp);
        }

        /// <summary>
        /// CHAR-006: the game copy of the mask drops B (print area). The shader prints inside the JSON rect, which B fills
        /// exactly; a hard B edge in an ASTC block shifted the R/G tint and outlined the print.
        /// </summary>
        static void StripPrintChannel(string maskPath, int w, int h, Color32[] mp)
        {
            bool any = false;
            for (int i = 0; i < mp.Length; i++) if (mp[i].b != 0) { mp[i].b = 0; any = true; }
            if (!any) return;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.SetPixels32(mp);
            t.Apply();
            File.WriteAllBytes(maskPath, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(maskPath, ImportAssetOptions.ForceUpdate);
        }

        static void SetTextureImport(string path, bool srgb)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) return;
            if (ti.sRGBTexture == srgb && ti.maxTextureSize == 1024 && ti.alphaSource == TextureImporterAlphaSource.None) return;
            ti.sRGBTexture = srgb;
            ti.maxTextureSize = 1024;
            ti.alphaSource = TextureImporterAlphaSource.None; // outfits are opaque; mask uses R/G only
            ti.SaveAndReimport();
        }

        static Texture2D LoadPng(string path)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(File.ReadAllBytes(path));
            return t;
        }

        /// <summary>Mask weights 0–1 per atlas pixel, or null when there is no mask (or its size doesn't match the atlas).</summary>
        static float[] LoadMask(string path, int w, int h)
        {
            if (!File.Exists(path)) return null;
            var t = LoadPng(path);
            float[] m = null;
            if (t.width == w && t.height == h)
            {
                bool alphaOnly = t.format == TextureFormat.Alpha8;
                var px = t.GetPixels32();
                m = new float[px.Length];
                for (int i = 0; i < px.Length; i++) m[i] = (alphaOnly ? px[i].a : px[i].r) / 255f;
            }
            else Debug.LogWarning($"[Trainoro] {path} is {t.width}×{t.height}, atlas {w}×{h}: mask ignored");
            Object.DestroyImmediate(t);
            return m;
        }

        /// <summary>
        /// The atlas padding (PrepareAtlas) extends each island's colour; the role tint has to extend with it, or the
        /// padded edge of a shirt keeps its untinted colour and shows as a light seam at a distance. Grows the mask only
        /// into pixels that were empty in the original export (never onto neighbouring trims / other garments).
        /// </summary>
        static void GrowMaskIntoPadding(float[] mask, string rawAtlasPath, int w, int h)
        {
            if (!File.Exists(rawAtlasPath)) return;
            var raw = LoadPng(rawAtlasPath);
            if (raw.width != w || raw.height != h) { Object.DestroyImmediate(raw); return; }
            var rp = raw.GetPixels32();
            Object.DestroyImmediate(raw);
            var known = new bool[mask.Length];
            for (int i = 0; i < mask.Length; i++) known[i] = rp[i].a > 0;
            var next = new bool[mask.Length];
            for (int pass = 0; pass < 32; pass++)
            {
                bool grew = false;
                System.Array.Copy(known, next, known.Length);
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int i = y * w + x;
                        if (known[i]) continue;
                        float best = -1f;
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int xx = x + dx, yy = y + dy;
                                if ((dx == 0 && dy == 0) || xx < 0 || yy < 0 || xx >= w || yy >= h) continue;
                                int j = yy * w + xx;
                                if (known[j] && mask[j] > best) best = mask[j];
                            }
                        if (best < 0f) continue;
                        mask[i] = best;
                        next[i] = true;
                        grew = true;
                    }
                System.Array.Copy(next, known, known.Length);
                if (!grew) break;
            }
        }

        static void BuildPrefab(string name)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{CharacterFolder}/{name}/{name}.fbx");
            var mat = AssetDatabase.LoadAssetAtPath<Material>($"{CharacterFolder}/{name}/{name}.mat");
            Directory.CreateDirectory(PrefabFolder);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
            bool outfits = HasOutfits(name);
            var bodyMat = outfits ? AssetDatabase.LoadAssetAtPath<Material>($"{CharacterFolder}/{name}/{name}_Body.mat") : mat;
            var outfitMat = outfits ? AssetDatabase.LoadAssetAtPath<Material>($"{CharacterFolder}/{name}/{name}_Member.mat") : mat;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                int outfit = System.Array.FindIndex(OutfitMeshes, o => r.name.EndsWith(o));
                r.sharedMaterial = outfit >= 0 ? outfitMat : bodyMat;
                if (outfit >= 0) r.enabled = outfit == 1; // Person switches them (street / sport design)
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabFolder}/{name}.prefab");
            Object.DestroyImmediate(go);
        }

        /// <summary>One shared controller; states are driven from code with CrossFade (no transition graph to maintain).</summary>
        // ANIM-001 (Codex): own changing-room loops, exported to ArtSource/Animations/Own/export/.
        const string OwnClipSource = "ArtSource/Animations/Own/export";
        const string OwnClipFolder = "Assets/Trainoro/Art/Animations/Own";
        static readonly string[] OwnClips = { "TT_Locker_Use", "TT_Bench_ChangeShoes",
            "TT_Rally_Backhand", "TT_Rally_Smash", "TT_Serve", "TT_Ready_Idle", "TT_Rally_Drive", // ANIM-002, ANIM-004
            "TT_Gym_Bike", "TT_Gym_Treadmill", "TT_Gym_Row", "TT_Gym_BenchPress", "TT_Gym_Dumbbell", // ANIM-003 room activities
            "TT_Cafe_Drink", "TT_Desk_Type", "TT_Physio_Lie", "TT_Spectator_Clap", "TT_Spectator_Cheer", // MATCH-001 spectators
            // ANIM-005 / TECH-004: the app's other strokes and serves.
            "TT_Rally_FhTopspin", "TT_Rally_BhTopspin", "TT_Rally_FhPush", "TT_Rally_BhPush", "TT_Rally_FhBlock", "TT_Rally_BhBlock",
            "TT_Rally_FhFlick", "TT_Rally_BhFlick", "TT_Rally_FhCounter", "TT_Rally_BhCounter", "TT_Rally_FhChop", "TT_Rally_BhChop",
            "TT_Rally_FhLob", "TT_Serve_ReversePendulum", "TT_Serve_Tomahawk", "TT_Serve_BhBackspin", "TT_Serve_FastLong",
            "TT_Serve_HighToss", "TT_Serve_SideTopspin",
            // ANIM-006 / TECH-007: coaching gestures
            "TT_Coach_PointHigh", "TT_Coach_PointMid", "TT_Coach_PointLow", "TT_Coach_ShowKnees", "TT_Coach_ShowWaist",
            "TT_Coach_ShowBlade", "TT_Coach_ShowReady", "TT_Coach_ShowToss", "TT_Coach_AdjustRacket", "TT_Coach_Approve",
            "TT_Player_OfferRacket", // ANIM-007
            "TT_Player_Stand", "TT_Player_Pump", "TT_Player_Down", "TT_Player_Win", "TT_Player_Loss", // ANIM-011 / KI-217
            "TT_Coach_Call", "TT_Coach_TimeOut", // ANIM-010 / MATCH-006
            // ANIM-008 / TECH-013: match moments
            "TT_Match_PickUpBall", "TT_Match_BounceBall", "TT_Match_Handshake",
            "TT_Staff_Mop", "TT_Staff_DeskWork", "TT_Staff_CafeServe", "TT_Staff_PhysioTreat", // CHAR-008 / SYS-002 hall staff
            "TT_Staff_TidyBed", "TT_Staff_TidyDesk", "TT_Staff_SitRead", "TT_Staff_TidyKitchen", "TT_Staff_TidyCounter" }; // ANIM-009 / STAFF-003 / STAFF-004 / STAFF-005 staff between customers

        /// <summary>ANIM-003 review: these start and end with the hands in the lap; only their middle loops (seconds).</summary>
        internal static readonly Dictionary<string, (float from, float to)> LoopPart = new Dictionary<string, (float, float)>
        {
            { "TT_Desk_Type", (1.24f, 3.76f) },
            { "TT_Spectator_Clap", (0.52f, 1.88f) }, // MATCH-001
        };

        /// <summary>ANIM-003: activity state name → clip (states are made only for clips that are present).</summary>
        static readonly (string state, string clip)[] ActivityStates =
        {
            ("GymBike", "TT_Gym_Bike"), ("GymTreadmill", "TT_Gym_Treadmill"), ("GymRow", "TT_Gym_Row"), ("GymBench", "TT_Gym_BenchPress"),
            ("GymDumbbell", "TT_Gym_Dumbbell"), ("CafeDrink", "TT_Cafe_Drink"), ("DeskType", "TT_Desk_Type"), ("PhysioLie", "TT_Physio_Lie"),
            ("Clap", "TT_Spectator_Clap"), ("Cheer", "TT_Spectator_Cheer"), // MATCH-001
            // ANIM-006 / TECH-007: state "Coach_PointHigh" plays TT_Coach_PointHigh, and so on
            ("Coach_PointHigh", "TT_Coach_PointHigh"), ("Coach_PointMid", "TT_Coach_PointMid"), ("Coach_PointLow", "TT_Coach_PointLow"),
            ("Coach_ShowKnees", "TT_Coach_ShowKnees"), ("Coach_ShowWaist", "TT_Coach_ShowWaist"), ("Coach_ShowBlade", "TT_Coach_ShowBlade"),
            ("Coach_ShowReady", "TT_Coach_ShowReady"), ("Coach_ShowToss", "TT_Coach_ShowToss"), ("Coach_AdjustRacket", "TT_Coach_AdjustRacket"),
            ("Coach_Approve", "TT_Coach_Approve"), ("Player_Listen", "TT_Player_Stand"),
            ("Player_OfferRacket", "TT_Player_OfferRacket"), // ANIM-007 / TECH-008
            ("Coach_Call", "TT_Coach_Call"), ("Coach_TimeOut", "TT_Coach_TimeOut"), // ANIM-010 / MATCH-006
            // ANIM-008 / TECH-013: match moments
            ("Match_FistPump", "TT_Player_Pump"), ("Match_Frustrated", "TT_Player_Down"), ("Match_PickUpBall", "TT_Match_PickUpBall"),
            ("Match_BounceBall", "TT_Match_BounceBall"), ("Match_Handshake", "TT_Match_Handshake"),
            ("Match_WinCelebrate", "TT_Player_Win"), ("Match_LossStand", "TT_Player_Loss"),
            // CHAR-008 / SYS-002: hall staff at work
            ("Staff_Mop", "TT_Staff_Mop"), ("Staff_DeskWork", "TT_Staff_DeskWork"), ("Staff_CafeServe", "TT_Staff_CafeServe"),
            ("Staff_PhysioTreat", "TT_Staff_PhysioTreat"),
            // ANIM-009 / STAFF-003: tidying a bed / desk, reading the paper on a staff chair
            ("Staff_TidyBed", "TT_Staff_TidyBed"), ("Staff_TidyDesk", "TT_Staff_TidyDesk"), ("Staff_SitRead", "TT_Staff_SitRead"), ("Staff_TidyKitchen", "TT_Staff_TidyKitchen"), ("Staff_TidyCounter", "TT_Staff_TidyCounter"),
        };

        [MenuItem("Trainoro/Update People Animations (keeps bodies and scene)")]
        public static void UpdateAnimations()
        {
            ImportOwnClips();
            BuildController();
            AssetDatabase.SaveAssets();
            Debug.Log("[Trainoro] People animations updated (own clips imported, People.controller rebuilt in place).");
        }

        /// <summary>
        /// KI-213: an own clip's file holds its first frame as the rig's rest pose, so Unity measured every joint from there. The
        /// coaching gestures start with curled fingers: in the game fists stayed open, the index tip bent back and the thumb stood
        /// off. Their bones take the rest pose of the body they were made on; all other sets keep their own file's.
        /// </summary>
        static void RestFromBody(ModelImporter mi)
        {
            string name = Path.GetFileNameWithoutExtension(mi.assetPath);
            if (!name.StartsWith("Member_A@TT_Coach_") && (!name.StartsWith("Member_A@TT_Player_") || name == "Member_A@TT_Player_OfferRacket")) return;
            if (!(AssetImporter.GetAtPath($"{CharacterFolder}/Member_A/Member_A.fbx") is ModelImporter body)) return;
            var rest = new Dictionary<string, SkeletonBone>();
            foreach (var b in body.humanDescription.skeleton) rest[b.name] = b;
            var human = mi.humanDescription;
            var bones = human.skeleton;
            var used = new HashSet<string>();
            foreach (var h in human.human) used.Add(h.boneName);
            int set = 0;
            for (int i = 0; i < bones.Length; i++)
                if (used.Contains(bones[i].name) && rest.TryGetValue(bones[i].name, out var r)) { bones[i].rotation = r.rotation; bones[i].position = r.position; set++; }
            if (set == 0) { Debug.LogWarning($"[Trainoro] {name}: no rest pose taken from the body"); return; }
            human.skeleton = bones;
            mi.humanDescription = human;
        }

        /// <summary>
        /// Copies newer own clips into Assets and imports them like TT_Rally_Forehand: Humanoid (avatar from the file),
        /// one looping clip per file, root kept as authored (no root motion; the seated hip offset stays as keyed).
        /// </summary>
        public static void ImportOwnClips()
        {
            foreach (var clip in OwnClips)
            {
                string src = $"{OwnClipSource}/Member_A@{clip}.fbx", dst = $"{OwnClipFolder}/Member_A@{clip}.fbx";
                if (!File.Exists(src)) continue;
                bool copied = false;
                if (!File.Exists(dst) || File.GetLastWriteTimeUtc(dst) < File.GetLastWriteTimeUtc(src)) { File.Copy(src, dst, true); copied = true; }
                if (copied) AssetDatabase.ImportAsset(dst, ImportAssetOptions.ForceSynchronousImport);
                if (!(AssetImporter.GetAtPath(dst) is ModelImporter mi)) continue;
                mi.animationType = ModelImporterAnimationType.Human;
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                RestFromBody(mi);
                mi.importAnimation = true;
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                var takes = mi.importedTakeInfos;
                if (takes == null || takes.Length == 0) { Debug.LogWarning($"[Trainoro] {dst}: no animation take"); continue; }
                var take = takes[0];
                float first = take.startTime * take.sampleRate, last = take.stopTime * take.sampleRate;
                if (LoopPart.TryGetValue(clip, out var part)) { last = first + Mathf.Round(part.to * take.sampleRate); first += Mathf.Round(part.from * take.sampleRate); } // also in ArtModelImporter
                mi.clipAnimations = new[]
                {
                    new ModelImporterClipAnimation
                    {
                        name = clip, takeName = take.name,
                        firstFrame = first, lastFrame = last,
                        loopTime = true, loopPose = true,
                        lockRootRotation = true, lockRootHeightY = true, lockRootPositionXZ = true,
                        keepOriginalOrientation = true, keepOriginalPositionY = true, keepOriginalPositionXZ = true,
                    },
                };
                mi.SaveAndReimport();
            }
        }

        public static void BuildController()
        {
            var ual = "Assets/Trainoro/Art/Animations/UAL1/UAL1_Standard.fbx";
            var own = "Assets/Trainoro/Art/Animations/Own/Member_A@TT_Rally_Forehand.fbx";
            // Rebuild in place: deleting and recreating the asset gave it a new GUID, which broke the scene's reference
            // (people fell back to capsules; KI-048).
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (ctrl == null) ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            foreach (var prm in ctrl.parameters) ctrl.RemoveParameter(prm);
            ctrl.AddParameter("WalkSpeed", AnimatorControllerParameterType.Float);
            var ps = ctrl.parameters; ps[0].defaultFloat = 1f; ctrl.parameters = ps;
            // Café cup: Person's HandReach moves the right hand to the cup on the table (needs the layer's IK pass).
            var layers = ctrl.layers; layers[0].iKPass = true; ctrl.layers = layers;
            var sm = ctrl.layers[0].stateMachine;
            foreach (var old in sm.states) sm.RemoveState(old.state);
            void State(string name, string file, string clip, bool walk = false)
            {
                var motion = Clip(file, clip);
                if (motion == null) { Debug.LogWarning($"[Trainoro] Clip {clip} not found in {file}"); return; }
                var st = sm.AddState(name);
                st.motion = motion;
                st.writeDefaultValues = true;
                if (walk) { st.speedParameterActive = true; st.speedParameter = "WalkSpeed"; }
                if (name == "Idle") sm.defaultState = st;
            }
            State("Idle", ual, "Idle_Loop");
            State("Walk", ual, "Walk_Loop", walk: true);
            State("Sit", ual, "Sitting_Idle_Loop");
            State("Play", $"{OwnClipFolder}/Member_A@TT_Rally_Drive.fbx", "TT_Rally_Drive"); // ANIM-004: the app's forehand drive
            State("Backhand", $"{OwnClipFolder}/Member_A@TT_Rally_Backhand.fbx", "TT_Rally_Backhand"); // ANIM-002
            State("Smash", $"{OwnClipFolder}/Member_A@TT_Rally_Smash.fbx", "TT_Rally_Smash");
            State("Serve", $"{OwnClipFolder}/Member_A@TT_Serve.fbx", "TT_Serve");
            State("Ready", $"{OwnClipFolder}/Member_A@TT_Ready_Idle.fbx", "TT_Ready_Idle");
            State("Talk", ual, "Idle_Talking_Loop");
            State("Celebrate", ual, "Dance_Loop");
            State("PickUp", ual, "PickUp_Table");
            State("Fix", ual, "Fixing_Kneeling"); // MAINT-004: kneeling repair (maintenance staff, the manager)
            // ANIM-001: changing-room stops (missing clips → no state; Person falls back to Idle / Sit).
            if (File.Exists($"{OwnClipFolder}/Member_A@TT_Locker_Use.fbx")) State("Locker", $"{OwnClipFolder}/Member_A@TT_Locker_Use.fbx", "TT_Locker_Use");
            if (File.Exists($"{OwnClipFolder}/Member_A@TT_Bench_ChangeShoes.fbx")) State("ChangeShoes", $"{OwnClipFolder}/Member_A@TT_Bench_ChangeShoes.fbx", "TT_Bench_ChangeShoes");
            // ANIM-005 / TECH-004: a state per stroke kind ("FhTopspin" plays TT_Rally_FhTopspin) and per serve ("Serve_Tomahawk").
            foreach (var kind in System.Enum.GetNames(typeof(StrokeKind)))
                if (File.Exists($"{OwnClipFolder}/Member_A@TT_Rally_{kind}.fbx")) State(kind, $"{OwnClipFolder}/Member_A@TT_Rally_{kind}.fbx", $"TT_Rally_{kind}");
            foreach (var serve in CharacterKit.ServeClips)
                if (File.Exists($"{OwnClipFolder}/Member_A@TT_{serve}.fbx")) State(serve, $"{OwnClipFolder}/Member_A@TT_{serve}.fbx", $"TT_{serve}");
            foreach (var (state, clip) in ActivityStates)
                if (File.Exists($"{OwnClipFolder}/Member_A@{clip}.fbx")) State(state, $"{OwnClipFolder}/Member_A@{clip}.fbx", clip);
            EditorUtility.SetDirty(ctrl);
        }

        static AnimationClip Clip(string file, string name)
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(file))
                if (o is AnimationClip c && c.name == name) return c;
            return null;
        }
    }
}
