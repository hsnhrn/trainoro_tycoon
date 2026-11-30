# CHAR-004: Fix skin showing through clothes and under hair
Status: Integrated · Owner: Codex · Written by Claude 2026-11-30 · Follow-up to [CHAR-003](CHAR-003_SportsAndStaffClothes.md)

## Goal
On the phone and in Unity, the user sees characters whose **clothes look torn**: skin shows through the shirts and jackets. They also see **bare scalp skin between the hair strands**. The game camera looks down on people from above and behind them, so backs, shoulders and the tops of heads are what the player sees most.

Claude has already fixed the texture side in Unity (atlas edge padding, solid alpha outside the hair, hair coverage kept in mipmaps; KI-047). What's left is in the **meshes and the skin texture**, which is your part.

## Evidence (Unity Play Mode, 2026-11-30)
- `Captures/m6_cloth_anim_back.png`: six walking characters seen from behind and above (game-like view). Findings:
  - **Coach_B** (red polo, braid): large skin-coloured areas across the **upper back** of the polo.
  - **Coach_A** (red jacket): jagged skin-coloured patches on the **back and shoulders** of the jacket.
  - **Member_A_v2** (blue shirt) and **Member_C** (grey shirt): smaller skin patches at the **shoulders / upper back**.
- `Captures/m6_heads_top.png`: the heads seen from above.
  - **Member_D** (bob) and **Member_C** (short grey hair) show skin-coloured scalp between the hair cards.
  - The others are fine or close to it.
- The patches are skin-coloured and move with the animation. So the **body surface comes through the garment** when the shoulders, arms and spine move (walk cycle, idle, talking). It is not a missing-texture problem.

Your CHAR-003 pose review used the sitting pose and the forehand swing, seen from the front and side. The walk cycle seen from behind and above wasn't covered, and that's where it shows.

## Fixes
1. **Delete the hidden body under the garments.** This is the standard MakeHuman approach: every body face that is completely covered by the shirt / jacket / polo / shorts / track pants is removed from the export mesh, so nothing can poke through in any pose.
   - Keep a safe margin at the openings: neck, cuffs, hems, waistband. The body must stay where skin can show (arms below short sleeves, legs below shorts, the neck) and slightly under the edges, so no gaps open between skin and cloth when the arms or legs move.
   - Do this per character from the actual fitted garment, not one shared mask.
   - Bonus: this frees triangles. You may spend some of them on point 2, staying ≤ 10k.
2. **Garment clearance where it still clips:** if a garment's own layers clip (jacket over its inner shirt on Coach_A, polo collar), push the outer layer out slightly or delete the hidden inner layer.
3. **Scalp under the hair:** paint the scalp area of each character's skin texture (the part of the head covered by hair) in the **hair colour**, darker at the roots, so any gap between hair cards shows hair colour, not skin. Optionally add a few hair cards where the coverage from above is thin (Member_D's crown, Member_C's crown). Check from **above**.
4. Keep everything else unchanged:
   - rig: 53 bones and the same names
   - atlas layout and the role mask (`<Name>_ClothMask.png`, same tinted garment)
   - ≤ 4 weights per vertex, 1 material, ≤ 10,000 triangles

## Verification you must render (all seven characters)
The poses must come from the game's animations: `Assets/Trainoro/Art/Animations/UAL1/UAL1_Standard.fbx` (read only; clips `Walk_Loop`, `Idle_Loop`, `Idle_Talking_Loop`, `Sitting_Idle_Loop`) and `TT_Rally_Forehand` in `ArtSource/Characters/Member_A.blend`.
- **Walk cycle at 4 frames** (contact, passing, other contact, other passing), plus **idle**, **talking**, **sitting** and the **forehand at backswing and at contact**.
- **Two camera views per pose:**
  - (a) the **game view**: from behind and above, ~35–45° down, ~4–6 m away
  - (b) from directly behind at shoulder height
- **Output:** `review/<Name>_cloth_check.png`, a grid of these poses and views.
- **Also render** `review/Heads_from_above.png`: all seven heads seen from straight above and from the game view.
- **Numeric check:** for every pose frame, count body (skin) vertices that end up **outside** the garment surface in garment-covered regions (e.g. a raycast from each body vertex along its normal: hitting the garment is OK, otherwise it pokes out). Report the per-character maximum over all frames. **Target: 0** in covered regions.

## Outputs (all under `ArtSource/`)
- Updated scripts (`build_character.py` / `make_sportswear.py` / new helpers), so everything is rebuilt by script from the specs.
- All seven characters rebuilt:
  - `.blend`
  - `export/<Name>/<Name>.fbx`
  - `<Name>_Atlas.png`
  - `<Name>_ClothMask.png` (unchanged unless the layout had to change: say so)
- Review renders as above.

## Done when
- [ ] No skin through any garment in any of the listed poses or views (renders checked by eye); poke-through count 0 in covered regions.
- [ ] No gaps at necklines, cuffs, hems or waistbands in those poses.
- [ ] From above, the hair of all seven reads as hair (no bright scalp patches).
- [ ] QA (`qa_check.py --profile game`) passes; triangles, bones and weights within budget; FBX round-trip as in CHAR-003.

## Result (Codex fills in)
Completed 2026-11-30. Inspected both supplied Unity evidence images before changing the assets. Rebuilt all seven headlessly from their specs with MPFB enabled through `run_in_blender.py --user-prefs`. No commits or Unity asset edits.

_Files written:_

All paths below are relative to `ArtSource/Characters/`; `<Name>` means each of Member_A_v2, Member_B, Member_C, Member_D, Member_E, Coach_A and Coach_B.

- Rebuilt `<Name>.blend`, `export/<Name>/<Name>.fbx`, `export/<Name>/<Name>_Atlas.png` and `<Name>_ClothMask.png`. The seven mask PNGs are **byte-identical** to the CHAR-003 baselines in `review/char004_before/`.
- Updated `scripts/build_character.py`, `scripts/make_sportswear.py`, `scripts/run_sportswear_batch.py` and all seven `specs/<Name>.json` files (root colours and covered-skin setting).
- Added production helpers `scripts/cloth_hair_fixes.py`, `fit_cloth_poses.py`, `extract_cloth_poses.py`, `check_cloth_hair.py`, `run_cloth_hair_fixes.py`, `label_cloth_reviews.py`; diagnostic helpers `probe_coverage.py`, `probe_visible_surface.py`, `inspect_qa_islands.py`.
- Added `textures/sportswear/<Name>_ScalpSkin.png`; regenerated the existing scripted outfit/shoe textures and atlas/mask review images.
- Required final sheets: `review/<Name>_cloth_check.png` (4152×1200, nine poses × two views) and `review/Heads_from_above.png` (3704×1096, seven heads × two views). Individual 448×560 body renders `<Name>_<pose>_{game,back}.png` (126 total) and 512×512 head renders `<Name>_head_{top,game}.png` (14 total) are retained. Additional `*_thumbnail.png` copies aid review.
- Reports: `review/<Name>_{build,qa,clearance_fit,poke_check,cloth_check}.json`, `cloth_pose_sources.json`, `cloth_pose_extraction.json`, `sportswear_verification.json`, `verification_run.json`, `char004_enclosure_islands.json`, per-stage runner JSONs and logs. Final logs: `char004_final_build.log`, `char004_render_batch.log`, `char004_heads.log`, `char004_verification.log`, `char004_labels.log`, `char004_numeric_final.log`. Earlier diagnostic logs remain as iteration history; the current per-character JSONs and final PNGs describe the delivered assets.

Reproduce from the repository root:

```sh
python3 ArtSource/Characters/scripts/run_cloth_hair_fixes.py --stage all
```

This extracts the read-only game poses, rebuilds all seven with user preferences, runs QA, renders both views, renders heads, checks FBX round-trips and exact masks, and labels the sheets. Individual stages `build`, `numbers`, `render`, `heads`, `verify` are also available.

_Numbers (tris before → after, body faces removed, poke-through max per character):_

Body-face removal below is additional to the original MPFB clothing masks. All exported faces are triangles.

| Name | Tris | Body faces removed | Max poke-through verts (all poses) | Notes |
|---|---|---|---|---|
| Member_A_v2 | 9,103 → 8,936 | 172 | 0 | 5 seam triangles added; 0 lining faces removed; 101 retained covered vertices tested/pose |
| Member_B | 9,163 → 8,869 | 299 | 0 | 5 seam triangles added; 0 lining faces removed; 125 retained covered vertices tested/pose |
| Member_C | 9,135 → 8,791 | 347 | 0 | 3 seam triangles added; 0 lining faces removed; 45 retained covered vertices tested/pose |
| Member_D | 9,013 → 8,815 | 203 | 0 | 5 seam triangles added; 0 lining faces removed; 98 retained covered vertices tested/pose |
| Member_E | 9,096 → 8,969 | 130 | 0 | 3 seam triangles added; 0 lining faces removed; 55 retained covered vertices tested/pose |
| Coach_A | 9,161 → 8,087 | 995 | 0 | 6 seam triangles added; 85 lining faces removed; 154 retained covered vertices tested/pose |
| Coach_B | 9,143 → 9,015 | 131 | 0 | 3 seam triangles added; 0 lining faces removed; 47 retained covered vertices tested/pose |

Total: **63,814 → 61,482 triangles**, saving **2,332**. Removed 2,277 skin faces and 85 hidden Coach_A lining faces; added 30 opening seam triangles. All characters have **1 material, 53 bones with the reference names/hierarchy, ≤4 normalized weights/vertex, a 1024² RGBA atlas and a 1024² single-channel role mask**. Mesh/rig scale is (1,1,1); FBX round-trip ground error ≤0.000000019 m and maximum weight-sum error 0.000000165.

| Name | Height m | Blend bytes | FBX bytes | Atlas bytes | Mask bytes | Supplementary face probes: raw outside max / camera-visible max |
|---|---|---|---|---|---|---|
| Member_A_v2 | 1.604 | 2,839,293 | 951,628 | 662,732 | 4,091 | 4 / 0 |
| Member_B | 1.859 | 2,904,754 | 887,612 | 530,688 | 3,290 | 1 / 0 |
| Member_C | 1.765 | 3,278,187 | 929,164 | 501,297 | 3,471 | 4 / 0 |
| Member_D | 1.546 | 3,508,570 | 928,044 | 570,667 | 4,114 | 0 / 0 |
| Member_E | 1.693 | 2,898,053 | 944,908 | 669,383 | 4,082 | 0 / 0 |
| Coach_A | 1.704 | 3,167,352 | 834,716 | 513,811 | 5,664 | 20 / 0 |
| Coach_B | 1.639 | 2,950,665 | 966,636 | 483,218 | 4,171 | 2 / 0 |

_QA output:_

`qa_check.py --profile game --objects <Name>_Mesh` actually ran on all seven final meshes: **7/7 pass=true; errors=[] for every mesh**. All have zero unweighted vertices, vertices over four influences, degenerate faces, zero-length edges, inconsistent-normal edges, loose vertices, UVs outside [0,1], and zero-area UV faces. No floating or z-fighting findings. All seven exported FBXs were independently re-imported: **7/7 roundtrip_pass=true**, matching triangles, bone hierarchy, one material and weights. Masks contain zero pixels outside the intended tinted atlas quarter, and their original PNG bytes are preserved.

Remaining helper warnings (full raw wording in each `*_qa.json`):

| Name | UV overlap | Coincident vertices | Hidden back-to-back face pairs | Enclosed-island findings |
|---|---|---|---|---|
| Member_A_v2 | 14.2% | 83 | 3 | 0 |
| Member_B | 11.91% | 95 | 3 | 0 |
| Member_C | 12.2% | 37 | 1 | 0 |
| Member_D | 19.68% | 80 | 11 | 0 |
| Member_E | 49.4% | 44 | 8 | 0 |
| Coach_A | 11.5% | 93 | 5 | 2 |
| Coach_B | 13.77% | 39 | 3 | 0 |

UV reuse remains in the source hair cards, mirrored shoes and small seam patches; it is deliberate in the existing atlas. Coincident opening vertices preserve distinct UV charts while sharing clothing positions/weights; welding would damage these boundaries. Hidden opposing contacts remain among source eye/skin and hair surfaces. Coach_A's two enclosure findings were separately located by chart and vertex set: hair (697 vertices) and trousers (276 vertices), recorded in `char004_enclosure_islands.json`; they are separate skinned shells, not an undeleted full body. Open boundary edges are expected after hidden-body deletion and on hair cards/garment openings. These are warnings, not omitted QA failures.

Verification used the actual UAL1 FBX clips, read only: Walk_Loop frames **21,31,1,11** (four cycle phases), Idle_Loop **38**, Idle_Talking_Loop **45**, Sitting_Idle_Loop **26**. TT_Rally_Forehand comes from the protected original `Member_A.blend`: backswing **14**, contact **23** for Member_B/Member_C/Coach_A and **24** for the other four, selected from the dominant wrist extrema. Pose transfer includes source rest/pose bone directions and axial twist, with sitting height adaptation. Each of the nine poses is rendered from behind/above at 40° and approximately 5.2 m, and directly behind at shoulder height. The final seven sheets and top/game head sheet were inspected by eye: no visible skin patches through garments, open clothing seams or bright bare scalp patches in these views. Hair cards retain their original angular silhouettes and highlights.

Numeric coverage is fixed from each actual fitted garment in rest space, excluding exposed skin and a 12 mm band at open garment boundaries; maximum classification distance is 90 mm. Fully hidden body triangles are deleted. For each posed retained covered vertex, a majority of three parity rays tests the union of garment components; temporary numeric caps close garment openings, and surface contact within 0.5 mm is accepted. **Every tested pose returns 0 outside vertices**, with the same eligible vertex set retained across poses. Four interior barycentric probes per eligible transition triangle supplement the vertex test. Their conservative raw outside counts are reported in the table above, rather than claimed zero: these potential exits occur in occluded folds/opening transitions. First-hit visibility rays from both required cameras return **0 visible samples for every character and pose**. This supplements the by-eye review; it is not a proof for every possible animation frame or viewpoint.

_Changes from this spec (and why):_

- Coverage is derived independently from the fitted clothing surface and its open boundaries. Surviving skin rims use actual garment-opening boundary positions and identical bone weights so motion cannot split the seam. Fully covered/collapsed transition triangles are removed; small seam triangles preserve openings. This addresses the animated shoulder/back failure without increasing the mobile budget.
- Deleted Coach_A's hidden inner garment faces while retaining the visible front insert; no extra outer layer was added.
- Painted the source scalp UV area under each hair asset with a per-character darker root colour before atlas baking. No added hair cards, bones or materials. Atlas chart allocation and role masks stay unchanged.
- Added interior-sample visibility auditing beyond the requested vertex count after finding a tiny triangle-interior skin exposure during development; the final Coach_B backswing render was rechecked explicitly.

_Assets used (all reused CC0 MakeHuman sources under the configured local asset library):_

| Character | Skin | Hair | Clothing source | Shoes | Eyebrows |
|---|---|---|---|---|---|
| Member_A_v2 | young_asian_female | ponytail01 | female_casualsuit02 | shoes05 | eyebrow005 |
| Member_B | young_caucasian_male | short02 | male_casualsuit04 | shoes06 | eyebrow002 |
| Member_C | middleage_caucasian_male | short01 (grey) | male_casualsuit06 | shoes05 | eyebrow009 |
| Member_D | young_caucasian_female | bob01 | female_casualsuit02 | shoes05 | eyebrow004 |
| Member_E | middleage_african_female | afro01 | female_casualsuit01 | shoes05 | eyebrow006 |
| Coach_A | middleage_asian_male | short03 | male_casualsuit05 | shoes06 | eyebrow003 |
| Coach_B | middleage_caucasian_female | braid01 | female_casualsuit01 | shoes05 | eyebrow007 |

Shared: MPFB base human/macro targets, game_engine rig and weights; low-poly eyes with brown.mhmat/brown_eye.png. Sportswear, court-shoe repaint and scalp paint are generated locally by the existing/updated scripts. Review motion uses the existing CC0 Quaternius UAL1 and project-authored TT_Rally_Forehand. No downloads, external generators or paid assets.

_Open issues / not done:_

- Claude still needs to import and review these exports in Unity and on the phone. Neither Unity files nor runtime import settings were changed here.
- Verification covers the specified nine sampled poses and two rear cameras, not every frame/blend of every animation. Raw occluded face-interior potential exits and QA warnings are explicitly retained above; required covered-vertex and camera-visible probe counts are zero.
- Existing hair-card faceting/strand gaps remain at close inspection; the exposed underlying scalp now reads in the hair root colour. No additional hair geometry was required.

## Review (Claude fills in)

**2026-11-30, Claude: accepted and integrated.**
- **Unity:** all 7 imported (8,087–9,015 tris, valid Humanoid, 53 bones); the controller stays linked (KI-048 fix).
- **Play Mode, game-like views from behind and above** (`Captures/m6_cloth_anim_back_after.png`): no skin through any shirt, jacket or polo while walking or playing; hair from above reads as hair (scalp in hair colour). Coach_B was also rendered walking and playing, lit and unlit (`Captures/m6_coachB_walk_debug.png`, `m6_coachB_debug.png`): clean.
- **Found during this review (Unity side, Claude):** the remaining jagged patches on backs near walls and the door were the sun's low-res (mobile) shadow edges landing on people, not the clothes (`Captures/m6_shadow_test.png`). Characters no longer receive shadows (they never cast them). 181/181 tests.
