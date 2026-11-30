# CHAR-002: Scripted character pipeline + 6 club characters
Status: Integrated · Owner: Codex · Written by Claude 2026-11-30 · Milestone M6 step 5

## Goal
The club hall currently shows one character (Member_A, a young woman in a crop top) for every person: members, visitors, squad players and coaches. Players need to see a believable mix of club people: men and women, teenager to 55+, different builds and skin tones, in normal sportswear. The person's **role** is shown by the colour of their shirt or jacket (members orange, visitors grey, squad blue, coaches red). Unity recolours that one garment at runtime, so each character needs a **mask** saying where the shirt is.

Member_A was built by hand through a live Blender session. This task turns that recipe into **one reproducible headless script** and builds six characters with it.

## Inputs
- **Reference character:** `ArtSource/Characters/Member_A.blend` (collection `Member_A_Export`: armature `Member_A` + mesh `Member_A_Mesh`; the hidden MPFB source human is in the same file). Don't overwrite this file: write the rebuilt version as `Member_A_v2.blend`.
  - The file also holds the hand-keyed action **`TT_Rally_Forehand`** (fake user). Leave it alone. It plays in Unity through Humanoid retargeting, so the new characters don't need it.
- **Tools, paths and rules:** see `AGENTS.md` (Blender headless with MPFB, MakeHuman CC0 assets, QA/render/export scripts).
- **Available CC0 assets** (folder names under the MakeHuman asset path):
  - clothes: female_casualsuit01/02, female_sportsuit01 (crop top: don't use), male_casualsuit01–06, male_worksuit01, shoes01–06
  - hair: afro01, bob01/02, braid01, long01, ponytail01, short01–04
  - skins: young/middleage/old × african/asian/caucasian × male/female, young_caucasian_female2/male2
  - eyebrows: eyebrow001–012 · eyes: low-poly

## The Member_A recipe (reproduce this in the script)
1. **Human:**
   - `macro = TargetService.get_default_macro_info_dict()`, then set `gender, age, muscle, weight, height, proportions` and `macro["race"] = {"african":…, "asian":…, "caucasian":…}`.
   - `basemesh = HumanService.create_human(macro_detail_dict=macro, feet_on_ground=True, scale=0.1)` (0.1 gives metres).
   - Member_A used: gender 0.0, age 0.5, muscle 0.62, weight 0.45, height 0.52, proportions 0.6, race african 0.2 / asian 0.4 / caucasian 0.4.
2. **Rig:** `HumanService.add_builtin_rig(basemesh, "game_engine", import_weights=True)` (53 bones; the Unity Humanoid avatar maps 52). **Every character must use this rig unchanged:** same bone names, rest pose, no extra bones. The shared animations depend on it.
3. **Skin and assets:**
   - `HumanService.set_character_skin(<skin .mhmat path>, basemesh, skin_type="MAKESKIN")`
   - `HumanService.add_mhclo_asset(<.mhclo path>, basemesh, asset_type=…, subdiv_levels=0, material_type="MAKESKIN")` for eyes (`low-poly`, type "Eyes"), eyebrows ("Eyebrows"), hair ("Hair"), clothes and shoes ("Clothes").
   - **No eyelashes**: they cost triangles and don't show at game distance.
   - Find asset paths with `AssetService.list_mhclo_assets(kind)` / `list_mhmat_assets("skins")`. They return `PosixPath`, so wrap them in `str()`.
4. **Export copy** (in collection `<Name>_Export`; keep the MPFB source human hidden in the .blend):
   1. Copy the rig, naming it `<Name>`. Copy each mesh part, parent it to that rig and point its Armature modifier at it.
   2. **Freeze shape keys first**: `shape_key_remove(all=True, apply_mix=True)` (otherwise modifiers can't be applied).
   3. Apply MASK modifiers (clothes hide the body under them).
   4. Decimate with COLLAPSE + triangulate down to each part's budget: body 5,200 · hair 1,300 · clothes 1,600 · shoes 700 · eyes and eyebrows as they come (~170 / ~190).
   5. Join into one mesh `<Name>_Mesh`. Keep vertex groups. Limit to 4 weights per vertex, then normalize.
5. **Atlas (one material, 1024 × 1024 RGBA):**
   - New UV map `Atlas`, built by scaling each part's original UVs into a fixed rectangle. `uv.pack_islands` fails headless, so do it with numpy.
   - Use a 4 px margin inside each rectangle.
   - Rectangles (u0, v0, w, h; v measured from the bottom):

     | Part | Rectangle |
     |---|---|
     | skin | 0, 0.5, 0.5, 0.5 (top-left) |
     | **upper-body garment** (shirt / jacket / suit) | **0.5, 0.5, 0.5, 0.5 (top-right)** |
     | hair | 0, 0, 0.5, 0.5 |
     | shoes | 0.5, 0.25, 0.25, 0.25 |
     | eyes | 0.75, 0.25, 0.125, 0.125 |
     | eyebrows | 0.875, 0.25, 0.125, 0.125 |
     | free (e.g. separate trousers, if an outfit has them as a separate asset) | 0.5, 0, 0.5, 0.25 |

   - Bake in Cycles (4 samples, no denoise): DIFFUSE with `pass_filter={'COLOR'}`, margin 4, into the atlas. Bake the alpha separately by temporarily routing each material's alpha into an Emission shader. Then combine into an RGBA PNG.
   - Replace all material slots with **one** material `<Name>` using the atlas.
6. **Role mask `<Name>_ClothMask.png`** (1024², 8-bit greyscale, same UV layout):
   - **White** = pixels of the upper-body garment (shirt / T-shirt / jacket) that Unity will tint with the role colour. **Black** = everything else: skin, hair, trousers/shorts, shoes, logos/trim if you want them kept.
   - Soft edges are fine (1–2 px).
   - A simple way: rasterise the garment's UV triangles into the mask, then remove trousers by vertex position (e.g. below the hips), or by the outfit's own material/UV islands if they're separate.
   - Unity keeps the baked shading (value) and replaces hue/saturation, so a **light or mid-tone neutral or bluish garment** recolours best. If an outfit's shirt is very dark or patterned, you may recolour that garment area in the atlas to a plain light grey before export (say so in Result).
7. **Export:** reset the pose to rest, save `<Name>.blend`, then export the rig with `export_asset.py --preset unity_skeletal --objects <Name> --out ArtSource/Characters/export/<Name>/<Name>.fbx --no-anim`. Write the atlas and mask PNGs next to the FBX.
   - Orientation: leave the MPFB default (the character faces Blender −Y), exactly like Member_A. Don't rotate.

## Characters to build
Pick concrete assets from the list above. Pick clothes that **cover the midriff** (full T-shirt / top). Where no sportswear exists, use the casual suit that reads most like a sports T-shirt + trousers or shorts. The role colour comes from the mask anyway.

| Name | Person | Macro hints (age: 0.5 = 25 y, 0.62 ≈ 40 y, 0.73 ≈ 55 y, 0.28 ≈ 15 y) | Skin | Hair | Clothes |
|---|---|---|---|---|---|
| Member_A_v2 | Member_A again: same body and face values as above | as Member_A | young_asian_female | ponytail01 | a female casual suit with a full top (no crop top) + shoes01 |
| Member_B | man ~30, athletic | gender 1, age 0.54, muscle 0.7, weight 0.45, height 0.58 | young_caucasian_male | short02 | male casual suit with T-shirt; shorts if available |
| Member_C | man ~55, heavier | gender 1, age 0.73, muscle 0.45, weight 0.7, height 0.5 | middleage_caucasian_male or old_caucasian_male | short01 (grey hair if the material allows) | male casual suit, T-shirt + trousers |
| Member_D | girl ~15, slim | gender 0, age 0.28, muscle 0.5, weight 0.4, height 0.45 | young_caucasian_female | bob01 or braid01 | female casual suit, full top |
| Member_E | woman ~40, different skin tone | gender 0, age 0.62, muscle 0.5, weight 0.55, height 0.5 | middleage_african_female | afro01 or short hair | female casual suit, full top |
| Coach_A | man ~45, coach | gender 1, age 0.66, muscle 0.55, weight 0.55, height 0.55 | middleage_asian_male or middleage_african_male | short03 | the long-sleeved male suit that reads most like a **track jacket + trousers**: jacket in the mask, trousers not |

Ages, builds and skins are suggestions. Adjust if a combination looks wrong, and say what you changed.

## Outputs (all under `ArtSource/`, nothing in `Assets/`)
- `ArtSource/Characters/scripts/build_character.py`: builds one character from a spec. `run(spec=<json path>, save=<blend>, export_dir=<dir>)`, runnable through `run_in_blender.py --user-prefs` (MPFB needs the user prefs). It prints a JSON summary (tris per part and total, materials, bones, max weights per vertex, height in m, files written).
- `ArtSource/Characters/specs/<Name>.json`: one spec per character (macro, skin, hair, clothes, eyebrows, budgets).
- `ArtSource/Characters/<Name>.blend` for the six names above (`Member_A_v2.blend`, not `Member_A.blend`).
- `ArtSource/Characters/export/<Name>/<Name>.fbx`, `<Name>_Atlas.png`, `<Name>_ClothMask.png`
- `ArtSource/Characters/review/<Name>_*.png`: `review_shots.py` sheets (front, side, back, ¾), plus one line-up image with all six side by side at the same scale.

## Specs and budgets
- ≤ 10,000 triangles per character (Member_A: 9,164) · exactly 1 material · 1 atlas 1024² RGBA PNG · mask 1024² greyscale PNG
- game_engine rig unchanged (bone names, count, rest pose) · ≤ 4 weights per vertex, normalized · no shape keys and no unapplied modifiers except Armature in the export · object scale 1 · feet at Z = 0 · facing like Member_A
- Plausible heights: adults 1.55–1.90 m, the teenager 1.50–1.70 m

## Done when
- [ ] All six characters built **by the script** from their spec files, in one fresh headless run each. Each exists in all of these places:
  - `.blend`
  - FBX
  - atlas
  - mask
  - review sheet
- [ ] `qa_check.py --profile game --objects <Name>_Mesh` run on each export mesh. Errors fixed; any remaining warnings listed with the reason (Member_A's known false positives: none expected beyond "detached parts" for eyes/brows/hair, which are separate shells by design).
- [ ] Numbers table filled in (below).
- [ ] The masks checked visually: overlay each mask on its atlas and render a small preview into `review/<Name>_mask_check.png`. White must cover the shirt/jacket only.
- [ ] Every MakeHuman asset used is listed (for the licence record).

## Result (Codex fills in)

All six variants passed the Blender game QA gate. Each was built in a fresh Blender 5.2.3 headless process through `run_in_blender.py --user-prefs`. The export helper used the `unity_skeletal` preset with animation disabled.

### Files written

Paths below are relative to `ArtSource/Characters/`. The six names in the table apply to every per-character path.

- `scripts/build_character.py` and six `specs/<Name>.json` files. The builder accepts `--spec`, `--save`, and `--export_dir` after the runner's `--`.
- Six `<Name>.blend` files, each containing the hidden MPFB source and a two-object `<Name>_Export` collection.
- Six export directories, each containing `export/<Name>/<Name>.fbx`, `<Name>_Atlas.png` and `<Name>_ClothMask.png` together.
- Six `review/<Name>_sheet.png` sheets and their individual `_front`, `_right`, `_back` and `_three_quarter` PNGs. Six `review/<Name>_mask_check.png` atlas overlays. [Textured line-up at a common orthographic scale](../../ArtSource/Characters/review/Character_lineup.png), ordered left to right as in the table.

### Numbers and CC0 asset inventory

All atlases are 1024 × 1024 RGBA8. All masks are 1024 × 1024 single-channel 8-bit greyscale. Asset IDs below identify the MakeHuman skin material and the hair, outfit, shoes and brow assets with their supplied materials and textures. Every character also uses the MPFB base human and macro targets, the built-in `game_engine` rig and weights, and MakeHuman `eyes/low-poly` with `eyes/materials/brown.mhmat` and `brown_eye.png`.

| Name | Tris | Materials | Bones | Max weights/vertex | Height (m) | Skin / hair / clothes / shoes / eyebrows |
|---|---:|---:|---:|---:|---:|---|
| Member_A_v2 | 9,103 | 1 | 53 | 4 | 1.592 | `young_asian_female` / `ponytail01` / `female_casualsuit02` / `shoes01` / `eyebrow005` |
| Member_B | 9,163 | 1 | 53 | 4 | 1.859 | `young_caucasian_male` / `short02` / `male_casualsuit04` / `shoes06` / `eyebrow002` |
| Member_C | 9,135 | 1 | 53 | 4 | 1.765 | `middleage_caucasian_male` / `short01` / `male_casualsuit06` / `shoes05` / `eyebrow009` |
| Member_D | 9,018 | 1 | 53 | 4 | 1.546 | `young_caucasian_female` / `bob01` / `female_casualsuit02` / `shoes05` / `eyebrow004` |
| Member_E | 9,097 | 1 | 53 | 4 | 1.693 | `middleage_african_female` / `afro01` / `female_casualsuit01` / `shoes05` / `eyebrow006` |
| Coach_A | 9,162 | 1 | 53 | 4 | 1.704 | `middleage_asian_male` / `short03` / `male_casualsuit05` / `shoes06` / `eyebrow003` |

| Name | Width × depth (m) | Blend (KiB) | FBX (KiB) | Atlas (KiB) | Mask (KiB) | Nonblack mask pixels |
|---|---:|---:|---:|---:|---:|---:|
| Member_A_v2 | 0.968 × 0.407 | 2,787.2 | 902.3 | 999.1 | 4.0 | 79,019 |
| Member_B | 1.187 × 0.497 | 2,849.5 | 852.3 | 810.3 | 3.2 | 49,605 |
| Member_C | 1.104 × 0.473 | 3,223.0 | 904.2 | 717.2 | 3.4 | 52,305 |
| Member_D | 0.922 × 0.370 | 3,439.7 | 880.0 | 914.9 | 4.0 | 78,760 |
| Member_E | 1.015 × 0.418 | 2,903.8 | 898.3 | 927.5 | 3.9 | 78,900 |
| Coach_A | 1.084 × 0.489 | 3,138.5 | 865.9 | 702.3 | 5.6 | 65,142 |

### QA and mask checks

`qa_check.py --profile game --objects <Name>_Mesh` returned `pass: true` for each saved export mesh. All six measured ground Z = 0.0000 m, unit object scale, zero unweighted vertices, zero vertices over four influences, zero z-fighting pairs and zero floating parts. The largest measured vertex weight-sum error was 1.65 × 10⁻⁷.

| Name | Errors | UV overlap | Back-to-back triangle pairs | Other warnings |
|---|---:|---:|---|---|
| Member_A_v2 | 0 | 14.49% | 2 eye/skin | — |
| Member_B | 0 | 10.05% | 4 eye/skin, 1 within shoe | 2 enclosed lower-leg skin shells |
| Member_C | 0 | 10.72% | 1 eye/skin | 2 enclosed lower-leg skin shells |
| Member_D | 0 | 17.46% | 8 eye/skin, 3 hair/hair | 1 coincident vertex pair on separate hair cards, 0 loose vertices |
| Member_E | 0 | 45.01% | 2 eye/skin, 6 hair/hair | — |
| Coach_A | 0 | 10.46% | 3 eye/skin | 2 enclosed lower-leg skin shells and 1 hair shell flagged by the enclosure test |

The QA grid traced overlapping UVs exclusively to the shoes and hair. The paired shoes reuse the same texture regions, and layered hair cards reuse strand patterns, particularly on `afro01`. The opposing faces occur where the eyes meet the head, within layered hair, or inside a shoe. The lower-leg shells lie under the trouser and sock layers. The coach's exterior hairstyle is visible in the line-up despite the enclosure heuristic.

Each FBX was imported back into a fresh Blender scene. Every import contained one mesh and one rig, with the triangle count above, one material, and the same 53 bone names and parent relationships as the reference. In each saved blend the export rig's rest matrices matched its fitted source rig. Pose transforms were neutral, the mesh had one Armature modifier and zero shape keys, and the material resolved the adjacent export atlas.

The mask bake used garment face membership before decimation. All six masks had zero nonblack pixels outside the garment rectangle. The six atlas overlays and front/back test renders with a contrasting red tint were inspected. Shirt and jacket fronts, backs and sleeves recoloured through the hems and cuffs. Faces, hands, hair, legs, denim and shoes kept their atlas colours.

### Changes from the suggestions

- Member_D's suggested macro produced a 1.357 m character. Age 0.39 and height 0.54 brought the dressed model to 1.546 m.
- Member_A_v2 retains the specified body and face macro values. She and Member_D wear the full short-sleeved top and shorts from `female_casualsuit02`. Member_B and Member_C wear short sleeves with trousers. Member_E uses the full top and trousers from `female_casualsuit01`.
- Coach_A wears the layered, long-sleeved `male_casualsuit05` jacket. Its upper layers were lightened to neutral grey in the atlas to carry the role colour. Member_C's hair was greyed while preserving strand alpha.
- The builder fits exposed limb boundaries at cuffs, shortens sock shafts under long trousers, corrects inconsistent jacket face winding, and trims overlapping inner hair triangles. Small spec-driven fit adjustments seat Member_A_v2's ponytail, Member_C's brows and Member_D's eyes.

### Open issues

Blender deliverables and checks are complete. Unity Humanoid mapping, animation playback and Android performance await Claude's integration. The review PNGs are present locally under the repository's existing Git ignore rule.

## Review (Claude fills in)

**2026-11-30, Claude: accepted.**
- **Re-checked independently:** `qa_check.py --profile game` on all six export meshes → pass, 0 errors, 2–3 warnings each (matches the table above: UV overlap on shoes/hair, eye/skin back-to-back, enclosed lower-leg shells; all harmless at game distance). All 6 × (blend, FBX, atlas, mask, review sheet) present.
- **Looked at:** the line-up (good variety: ages, builds, skin tones; full shirts, no crop top; the coach reads as a coach in the grey jacket) and Coach_A's mask overlay (jacket pieces only; trousers, shoes, skin black).
- **Notes for later (not blocking):**
  1. Member_D's and Coach_A's fringes cover one eye: fine at game distance.
  2. The MakeHuman shirt logo sits inside the mask, so it takes the role colour with the shirt.
  3. Memory: 6 bodies × 4 role atlases = 24 × 1024² textures (estimated 11–24 MB on device, depending on compression). If that's too much, swap the baked role atlases for one atlas + mask with a tint shader (code task, Claude).
- **Integration (Claude):** `CharacterBuilder` imports from `export/`, builds the base and role materials (mask-weighted tint) and the prefabs. Each pooled person keeps one body: every 5th slot is Coach_A, the rest cycle through the five members. Coaches prefer coach bodies. Member_A (crop top) is retired from the hall.

**Integrated 2026-11-30 (Claude):**
- **Unity:** all six imported as valid Humanoid (9,018–9,163 tris, 53 bones), each with base, member, visitor, squad and coach materials and a prefab (`Prefabs/Characters/<Name>.prefab`).
- **Play Mode:** 20 people. Coaches got Coach_A, members and squad got the five member bodies, all facing forward; 0 console errors. Captures: `Captures/m6_char002_hall.png`, `m6_char002_close.png`.
- **Tests:** 175/175 EditMode, incl. the new `CharacterKitTests`.
- **Not done:** phone performance and memory check.
