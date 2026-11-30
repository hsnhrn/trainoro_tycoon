# CHAR-003: Sportswear for members, distinct staff outfits
Status: Integrated · Owner: Codex · Written by Claude 2026-11-30 · Milestone M6 step 5b · Builds on [CHAR-002](CHAR-002_CharacterVariants.md) / [CHAR-002b](CHAR-002b_RemoveBranding.md)

## Goal
The six club characters work in the game, but the members wear **casual clothes** (T-shirts with jeans or denim shorts, one in brown leather shoes), which doesn't look like a table tennis club. The user asked for:
1. **Sports clothes** for the members.
2. **Different clothes for the staff.** The game has two kinds of coach:
   - the **performance coach** trains the squad at a table;
   - the **club coach** walks between member tables.

   Both are red in the hall (role colour); they should look like different jobs.

Table tennis players wear a short-sleeved sports shirt, sports shorts (or a skort, or track pants for older players), short sports socks and indoor court shoes. Coaches wear tracksuits or a polo shirt with track pants.

## Inputs
- Your CHAR-002 pipeline: `ArtSource/Characters/scripts/build_character.py`, `specs/*.json`, `scripts/clean_textures.py`, cleaned textures in `textures/clean/`.
- MakeHuman CC0 assets (see `AGENTS.md`). **There is no usable sportswear in them** (`female_sportsuit01` is a crop top: don't use). So sportswear has to be **derived from the existing CC0 garments and/or made by you**:
  - **Shorts:** cut the jeans / denim-shorts legs to sports-short length (mid-thigh), close the hem, and give them a plain sports-fabric texture (polyester, no denim, no seams/pockets in the texture).
  - **Track pants:** the full-length trousers retextured as plain dark sports fabric, with a thin side stripe.
  - **Sports shirt:** the existing T-shirts retextured as technical sports fabric (subtle mesh/knit), plain, optionally with contrasting side panels or collar trim.
  - **Track jacket:** the long-sleeved jacket (`male_casualsuit05`) retextured as a zip track jacket (zip line, contrasting shoulder or sleeve stripe).
  - **Polo shirt:** a T-shirt with a collar is fine. If no collared top exists, model a simple collar onto the T-shirt mesh, or use the T-shirt with a placket line and collar painted in the texture.
  - **Socks and shoes:** short white sports socks; trainers only (`shoes05` / `shoes06` or similar); **no leather shoes**.
- If you model new garment geometry, transfer weights from the body (or the source garment) so it deforms with the same rig, and update the body-hiding so no skin pokes through and no hidden body parts become visible (as you did for the cuffs in CHAR-002).

## Characters to rebuild / add
Same people (body, face, skin, hair, specs) as CHAR-002; only the clothes change. Keep the names, so Unity updates in place.

| Name | Person | Outfit |
|---|---|---|
| Member_A_v2 | woman ~25 | sports shirt + sports shorts or skort, socks, trainers |
| Member_B | man ~30, athletic | sports shirt + sports shorts, socks, trainers |
| Member_C | man ~55 | sports shirt + track pants, trainers |
| Member_D | girl ~15 | sports shirt + sports shorts, socks, trainers |
| Member_E | woman ~40 | sports shirt + track pants (or ¾ pants), trainers |
| **Coach_A** | man ~45, **performance coach** | **full tracksuit**: zip track jacket + matching track pants, trainers |
| **Coach_B** (new) | **woman ~35, club coach** | **polo shirt** + dark track pants, trainers; optional whistle on a lanyard (small, ≤ 200 tris, part of the atlas) |

Coach_B macro suggestion: gender 0, age ~0.58, muscle 0.55, weight 0.5, height 0.52. Skin: a different one from Member_A_v2 / Member_E (e.g. `middleage_caucasian_female`). Hair: tied back (ponytail or braid) or short.

## Role colour mask (unchanged rules from CHAR-002)
Unity tints the white area of `<Name>_ClothMask.png` with the role colour: members orange, visitors grey, squad blue, coaches red.
- **Members:** mask = the sports **shirt** only. Shorts, track pants, socks and shoes keep their own colours.
- **Coach_A:** mask = the **track jacket** only. Pants keep their own colour.
- **Coach_B:** mask = the **polo shirt** only.

The tinted garment must be a light/mid-tone, fairly plain fabric in the atlas (it recolours best). Keep trims or stripes darker/lighter so they stay visible after tinting.
- **Non-tinted parts (shorts, pants):** choose believable sports colours. Mostly black or navy, some dark grey; vary between characters so they don't all match.

## Specs and budgets (same as CHAR-002)
- **Body budget:** ≤ 10,000 triangles per character, 1 material, 1 atlas 1024² RGBA, mask 1024² greyscale, same atlas layout (garment that gets tinted in the top-right quarter; other garments in the free rectangle or a split of the clothes quarter, but the **mask must cover only the tinted garment**).
- **Rig:** game_engine rig unchanged (53 bones, names, rest pose), ≤ 4 weights per vertex, no shape keys, scale 1, feet at 0, facing like Member_A.
- **Licences:** no logos, text or brands anywhere; only CC0 MakeHuman sources or your own work.

## Outputs (all under `ArtSource/`, nothing in `Assets/`)
- **Updated:** `build_character.py` / `clean_textures.py` (or a new `make_sportswear.py`) so every outfit is built by script from the specs.
- **Specs:** `specs/<Name>.json` for all seven, including the new `Coach_B.json`.
- **Exports:** `ArtSource/Characters/<Name>.blend` and `export/<Name>/<Name>.fbx`, `<Name>_Atlas.png`, `<Name>_ClothMask.png` for all seven.
- **New textures** under `textures/sportswear/` (own procedural work).
- **Review renders** in `review/`:
  - per character: sheet (front, side, back, ¾)
  - `<Name>_mask_check.png`
  - a **line-up of all seven**
  - one **"tinted" line-up** with the mask tinted in the role colours: members orange, Coach_A and Coach_B red, to check how they read

## Done when
- [ ] All seven built by the script from their specs (fresh headless run each).
- [ ] QA: `qa_check.py --profile game` on every export mesh passes (warnings explained); weights ≤ 4 and normalized.
- [ ] Clothing deforms: render each character in **two poses** from the game's animations, `review/<Name>_poses.png`:
  - a **sitting pose** (hips ~0.48 m, knees forward ~0.1 m, feet ~0.2 m in front of the seat point)
  - a **forehand swing pose**, or any strong arm-raise / torso-twist pose
  
  Check that no skin or body pokes through the shorts, the hems or the jacket.
- [ ] Masks cover only the shirt / jacket / polo (mask overlays checked), and the tinted line-up reads: members clearly in sportswear, Coach_A clearly in a tracksuit, Coach_B clearly in a polo + track pants.
- [ ] Numbers table filled in.

## Result (Codex fills in)
_Files written:_

All asset paths below are relative to `ArtSource/Characters/`.

- Updated `scripts/build_character.py`; new `scripts/make_sportswear.py`. Specs drive outfit type, short length, lower-garment colour and fit corrections. The builder creates each MPFB human from scratch, alters the source garment, makes its textures, bakes the atlas/mask, runs the unmodified game QA helper and exports static-pose skeletal FBX. No interactive edits are required.
- Seven `specs/<Name>.json`, including the new `Coach_B.json`; the six existing people retain their original macros, skin, hair and eyebrows. Member_A_v2 switches the leather shoes01 to trainers05.
- Seven `<Name>.blend` files and `export/<Name>/{<Name>.fbx,<Name>_Atlas.png,<Name>_ClothMask.png}`. Each blend retains hidden MPFB sources and a two-object export collection. The protected `Member_A.blend` and its game action were read only.
- Fourteen original procedural maps: `textures/sportswear/<Name>_Outfit.png` and `<Name>_CourtShoes.png`, each 1024² RGBA. No supplied denim, garment branding or leather-shoe albedo is baked into the new exports. Existing `textures/clean/` files and `clean_textures.py` remain unchanged.
- `scripts/render_sportswear.py`, `extract_review_poses.py`, `run_sportswear_batch.py`, `verify_sportswear.py`; diagnostic scripts `probe_sportswear.py`, `probe_animation.py`, `probe_garment_shells.py`, `diagnose_contacts.py`.
- Per character in `review/`: `<Name>_sheet.png` (1280×1600, front / right / back / ¾), its four 640×800 views; `<Name>_mask_check.png` (512² atlas overlay) and `<Name>_mask_preview.png` (640×800 magenta garment render); `<Name>_poses.png` (1280×800, sitting left / forehand right) plus the individual pose renders.
- `review/Character_lineup.png` and `Character_lineup_tinted.png` (2300×700): all seven at a common camera scale, in the table order; orange member tops and red coach tops in the tinted version. The review-only `*_RolePreview.png` / `*_MaskPreview.png` textures do not replace exported atlases.
- Raw evidence in `review/<Name>_{build,qa,poses}.json`, runner outputs `*_run.json`, `sportswear_verification.json`, `sitting_pose_source.json` and batch logs. Runtime MPFB logs/configuration are confined to `work/mpfb/`; saved user preferences are not modified.

Rebuild, QA, render and verify all seven from the repository root:

```bash
python3 ArtSource/Characters/scripts/run_sportswear_batch.py --stage all
```

The driver uses the specified read-only `run_in_blender.py --user-prefs` with `BLENDER_EXE` pointing at Blender 5.2.3. Each character gets a fresh Blender process. Stages `build`, `review`, `lineup`, `verify` and `--names ...` are available for targeted reruns. MPFB logs are redirected through an in-memory data-path preference before re-enabling the add-on, because its installed portable log directory is read only. Successful scripts flush their output and exit after their checks; this avoids the installation's audio/add-on teardown stall.

_Numbers:_

All seven: one 1024×1024 RGBA8 atlas; one 1024×1024 single-channel 8-bit greyscale mask; one material; one mesh; the built-in game_engine rig with 53 bones; no shape keys; unit scale; rest-pose feet at Z=0. All cloth weights are transferred barycentrically from the full fitted body, then limited to four and normalized. Short hems use interpolated source geometry plus a folded rim; exposed skin rims follow the hem's weights. Member_D additionally fits the neck/sleeve skin boundaries and adds 12 mm of ease around the neckline to prevent the sitting neckline poke-through seen in the first reviews.

| Name | Tris | Materials | Bones | Max weights/vertex | Height (m) | Outfit (source assets + changes) |
|---|---:|---:|---:|---:|---:|---|
| Member_A_v2 | 9,103 | 1 | 53 | 4 | 1.604 | `female_casualsuit02` → technical shirt + mid-thigh sports shorts, folded hems; `shoes05` court trainers |
| Member_B | 9,163 | 1 | 53 | 4 | 1.859 | `male_casualsuit04` → technical shirt + mid-thigh sports shorts, folded hems; `shoes06` court trainers |
| Member_C | 9,135 | 1 | 53 | 4 | 1.765 | `male_casualsuit06` → technical shirt + striped track pants; `shoes05` court trainers |
| Member_D | 9,013 | 1 | 53 | 4 | 1.546 | `female_casualsuit02` → technical shirt + mid-thigh sports shorts, folded hems; `shoes05` court trainers |
| Member_E | 9,096 | 1 | 53 | 4 | 1.693 | `female_casualsuit01` → technical shirt + striped track pants; `shoes05` court trainers |
| Coach_A | 9,161 | 1 | 53 | 4 | 1.704 | `male_casualsuit05` → zip track jacket + matching navy track pants; `shoes06` court trainers |
| Coach_B | 9,143 | 1 | 53 | 4 | 1.639 | `female_casualsuit01` → modelled polo collar/placket + track pants; `shoes05` court trainers |

The added polo collar is included in Coach_B's clothing budget, atlas and mask. No extra bones or accessory materials were added.

| Name | Blend bytes | FBX bytes | Atlas bytes | Mask bytes | Nonblack mask pixels |
|---|---:|---:|---:|---:|---:|
| Member_A_v2 | 2,840,740 | 927,980 | 731,536 | 4,091 | 78,708 |
| Member_B | 2,920,533 | 873,100 | 604,906 | 3,290 | 50,030 |
| Member_C | 3,297,624 | 924,860 | 583,409 | 3,471 | 52,151 |
| Member_D | 3,522,424 | 906,524 | 656,600 | 4,114 | 78,481 |
| Member_E | 2,975,416 | 918,396 | 715,211 | 4,082 | 78,475 |
| Coach_A | 3,214,967 | 884,700 | 587,186 | 5,664 | 65,212 |
| Coach_B | 2,958,013 | 940,604 | 560,298 | 4,171 | 79,320 |

One of each character totals **63,814 triangles**; the maximum individual count is **9,163**. The largest FBX round-trip weight-sum error is **1.65e-07** and largest absolute ground-Z residual is **1.86e-08 m**. All imported rig and mesh scales are exactly `(1, 1, 1)`.

_QA output (summary + remaining warnings with reasons):_

The installed `qa_check.run(objects=["<Name>_Mesh"], profile="game")` ran on each complete export mesh with its default tolerances and checks. **Seven pass; zero errors.** Each character stays below 10,000 triangles. Every successful build records the actual helper output in its `*_qa.json`; build, QA, weight and budget failures stop the batch rather than being silently accepted.

| Name | Errors | UV overlap | Other actual helper warnings |
|---|---:|---:|---|
| Member_A_v2 | 0 | 14.04% | hidden back-to-back faces: Member_A_v2_Mesh (2 pairs) - delete to save tris |
| Member_B | 0 | 11.51% | hidden back-to-back faces: Member_B_Mesh (3 pairs) - delete to save tris |
| Member_C | 0 | 11.88% | hidden back-to-back faces: Member_C_Mesh (1 pairs) - delete to save tris; 2 parts fully enclosed, not touching (eyes/internals?): ['Member_C_Mesh', 'Member_C_Mesh'] |
| Member_D | 0 | 19.4% | Member_D_Mesh: duplicate verts=1 loose verts=0; hidden back-to-back faces: Member_D_Mesh (11 pairs) - delete to save tris |
| Member_E | 0 | 49.06% | hidden back-to-back faces: Member_E_Mesh (8 pairs) - delete to save tris |
| Coach_A | 0 | 11.1% | hidden back-to-back faces: Coach_A_Mesh (3 pairs) - delete to save tris; 4 parts fully enclosed, not touching (eyes/internals?): ['Coach_A_Mesh', 'Coach_A_Mesh', 'Coach_A_Mesh', 'Coach_A_Mesh'] |
| Coach_B | 0 | 13.68% | hidden back-to-back faces: Coach_B_Mesh (3 pairs) - delete to save tris |

The UV overlap is deliberate reuse of mirrored shoe UVs, layered hair-card strand UVs and small folded-hem/collar patches; particularly the afro shares substantial UV area. This is albedo UV0, not a lightmap UV map. The coincident vertex pair in Member_D belongs to separate hair cards; there are no loose vertices. Opposing-face warnings are the retained eye/skin contacts, hair cards and internal garment/shoe contacts. The enclosed shells in Member_C and Coach_A are intentionally hidden lower-leg/internal source shells, not detached visible geometry. Raw counts and per-object metrics remain available in the JSON reports. No z-fighting, floating errors, inverted closed shells, inconsistent winding, zero-area UV faces or degenerate-geometry errors remain.

Fresh FBX round-trip verification (`verify_sportswear.py`) checks one imported mesh/rig, triangle counts, one material, no shape keys, the exact reference 53-bone names/parent hierarchy, normalized weights ≤4, unit scale, and ground Z. It also opens every PNG and checks 1024² RGBA / greyscale formats and **zero nonblack mask pixels outside the top-right tinted-garment quarter**. Pants/shorts now occupy the formerly free bottom-right rectangle. The actual per-file sizes and numeric results are in `sportswear_verification.json`.

Pose sources are the game's existing `Assets/Trainoro/Art/Animations/UAL1/UAL1_Standard.fbx`, action `Sitting_Idle_Loop` at frame 25, and the original `Member_A.blend` action `TT_Rally_Forehand` at frame 17 of 1–41. Sitting is retargeted by bone directions, with hips set to 0.48 m and leg-height adaptation for the fitted character's court shoes. The source clip puts the hips behind the seat root; the 0.33 m rearward offset leaves knees about 0.1 m ahead of the root and shoes farther forward. Pose JSONs record the actual hips, knees, ankles and skin/garment triangle intersections. The intersection counter is diagnostic: intended buried cuff/neck contacts are counted too, so it is not treated as a zero-intersection acceptance test. All seven paired pose renders were inspected: no exposed skin poke-through remains at the reviewed shorts, hems, neckline or jacket. Intended neck openings, hands and legs remain exposed. This covers the two sampled poses, rather than every frame of every game animation. The two poses are review-only and are not exported or saved into the neutral character source.

_Changes from this spec (and why):_

- The existing six people retain their established macros, including Member_D's CHAR-002 age/height adjustment. Member_A_v2's dressed height becomes 1.604 m after changing to trainers; the person macro is unchanged.
- Upper garments use original procedural neutral technical-fabric albedo and darker side accents. Track pants use navy/charcoal variants with thin light side stripes. Coach_A's jacket has a centre zip treatment and light shoulder/sleeve accents; Coach_B has a small attached folded collar and a painted placket. Shorts retain the CC0 garment's underlying fold construction, with plain sports-fabric albedo and newly cut/folded hems.
- The new collar is extruded from the T-shirt neckline so it stays attached; new garment and cuff weights follow the fitted body/source cloth. Redundant occluded coplanar source fold triangles are removed, upper/lower layers separated, and socks compressed under the two female track-pant cuffs where needed. These address actual QA/review failures without relaxing the QA gate.
- Coach_B uses the suggested female macro (gender 0, age .58, muscle .55, weight .5, height .52), `middleage_caucasian_female` skin and tied-back `braid01` hair. Her eyes/fringe receive small spec-driven fit corrections to clear actual skin/eye/hair z-fighting. The optional whistle is omitted.

_Assets used (licence inventory):_

Every row uses the installed CC0 MakeHuman base human/macro targets, game_engine rig and supplied weights; `eyes/low-poly`, `eyes/materials/brown.mhmat` / `brown_eye.png`; plus the skin, hair, clothes, trainers and brow assets below. Their supplied skin, hair, eye and brow textures remain in use. Garment and footwear diffuse maps are replaced by original procedural work in `textures/sportswear/`. No downloads, paid assets, AI generators, logos, text or brands were used. Existing game animations are read only for pose review; UAL1 is the project's existing CC0 Quaternius animation asset, and TT_Rally_Forehand is the existing original project action.

| Name | Skin | Hair | Garment geometry | Shoe geometry | Eyebrows |
|---|---|---|---|---|---|
| Member_A_v2 | `young_asian_female` | `ponytail01` | `female_casualsuit02` | `shoes05` | `eyebrow005` |
| Member_B | `young_caucasian_male` | `short02` | `male_casualsuit04` | `shoes06` | `eyebrow002` |
| Member_C | `middleage_caucasian_male` | `short01` | `male_casualsuit06` | `shoes05` | `eyebrow009` |
| Member_D | `young_caucasian_female` | `bob01` | `female_casualsuit02` | `shoes05` | `eyebrow004` |
| Member_E | `middleage_african_female` | `afro01` | `female_casualsuit01` | `shoes05` | `eyebrow006` |
| Coach_A | `middleage_asian_male` | `short03` | `male_casualsuit05` | `shoes06` | `eyebrow003` |
| Coach_B | `middleage_caucasian_female` | `braid01` | `female_casualsuit01` | `shoes05` | `eyebrow007` |

_Open issues / not done:_

- Unity import, shared role-material generation, Humanoid playback/retargeting and phone performance await Claude's integration. No `Assets/`, C#, scenes, prefabs or project settings were written. The pose renders are Blender retarget reviews, not a claim of Unity animation validation.
- Existing layered hair-card/scalp appearance is retained for the six original people; hair/shoe UV reuse and buried contact warnings are listed above. Review PNGs are present under the repository's ignored review directory.
- MPFB initially logs the portable installation's read-only log-path issue before the script redirects its runtime data path and enables it successfully. Scripts use the successful-work exit described above to avoid a separate teardown stall. No saved Blender preferences were changed.

## Review (Claude fills in)

**2026-11-30, Claude: accepted.**
- **Re-checked independently:** `qa_check --profile game` on all 7 export meshes → pass, 0 errors, 2–3 warnings each (as reported).
- **Looked at:** the tinted line-up (members clearly in sportswear: shirts + shorts / track pants, white socks, trainers; Coach_A red jacket + navy track pants; Coach_B red polo + track pants) and Member_B's sitting / forehand poses (shorts and shirt follow the body, nothing pokes through).
- **Minor, not blocking:** Coach_A's jacket keeps the source blazer's padded volume, so it reads more like a casual jacket than a slim track jacket. Fine at game distance; a slimmer track jacket could be a later polish task.
- **Integration (Claude):** Coach_B added to the bodies. Each coach body carries its coach type: club coaches prefer Coach_B, performance coaches Coach_A, then any coach body, then any body. The 6 coach slots alternate the two coach bodies. Test added.

**Integrated 2026-11-30 (Claude):**
- **Unity:** all 7 imported as valid Humanoid (9,013–9,163 tris, 53 bones), 4 role materials each, prefabs; scene assigned (Coach_A performance, Coach_B club).
- **Tests:** 181/181 EditMode.
- **Play Mode:**
  - club coaches spawned as Coach_B, the performance coach as Coach_A; squad / visitor / member colours correct
  - 0 console errors
  - captures: `Captures/m6_char003_hall.png`, `m6_char003_coach.png`
- **Not done:** phone check.
