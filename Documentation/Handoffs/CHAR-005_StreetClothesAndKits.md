# CHAR-005: Street clothes and more sportswear designs
Status: Integrated · Owner: Codex · Written by Claude 2026-12-01 · Milestone M6 step 9 · Builds on [CHAR-003](CHAR-003_SportsAndStaffClothes.md) / [CHAR-004](CHAR-004_ClothAndHairFixes.md) · Decisions DR-026, DR-027

## Goal
Members and visitors now come into the club, change in the changing room, and then play. Two things are still missing:
1. **Street clothes.** Today everyone arrives already in sportswear. They should come in everyday clothes, change into sportswear in the changing room, and (often) change back before going home.
2. **Design variety.** Kit *colours* now vary per person in Unity (10 colours via a shader). But every member of a body wears the *same cut and pattern*. A club should show different kinds of sportswear.

Coaches (Coach_A, Coach_B) don't change and are **not** part of this task.

## Inputs
- Your character pipeline: `ArtSource/Characters/scripts/build_character.py`, `specs/*.json`, the CHAR-003 sportswear scripts (`make_sportswear.py`, `fit_cloth_poses.py`, …) and the CHAR-004 fixes (`cloth_hair_fixes.py`).
- The five member bodies: **Member_A_v2, Member_B, Member_C, Member_D, Member_E** (same people, faces, hair and skin as now).
- MakeHuman CC0 assets (see `AGENTS.md`): the casual garments you replaced in CHAR-003 (jeans, T-shirts, hoodie / jacket `male_casualsuit05`, …) are good bases for street clothes.
- **How Unity colours clothes now:** shader `Assets/Trainoro/Shaders/Character.shader` (read only).
  - Mask **R** marks the main colour area. Unity replaces its hue and saturation and keeps the fabric's light/dark shading.
  - Mask **G** marks a second colour area (trim, panels, stripes) for two-tone designs.
  - So sportswear fabric should be painted in **neutral light grey with real shading** (folds, seams, knit). Hue in the texture is ignored where the mask is on.

## What to make (per member body)
| Outfit | Name in the FBX | Notes |
|---|---|---|
| Street clothes | `<Name>_Outfit_Street` | Everyday and age-appropriate: e.g. jeans or chinos + hoodie / jacket / jumper, trainers. Real colours in the texture (no mask). Every body should look different. |
| Sport design 1 | `<Name>_Outfit_Sport1` | Today's shirt + shorts / track pants. Keep its look so nothing regresses. Mask R = shirt (+ shorts only if they should match). |
| Sport design 2 | `<Name>_Outfit_Sport2` | A different cut, e.g. sleeveless / tank top or polo with collar, or a skort for the women. Two-tone: G = side panels or collar. |
| Sport design 3 | `<Name>_Outfit_Sport3` | Another pattern, e.g. raglan sleeves in the second colour, a chest band, or shoulder stripes (G). |

- The squad's future uniform will be one of these designs, later with its own artwork. Nothing extra for it now.
- Shoes and socks may stay part of the body if they're the same for all outfits (trainers + white socks).

## Specs and budgets
- **One FBX per body, one armature:** `export/<Name>/<Name>.fbx` contains:
  - the body mesh (skin, head, hair; no clothes);
  - the four outfit meshes;
  - all skinned to the same `game_engine` rig, with the same bone names and hierarchy as today.

  Unity turns outfits on and off. Only one outfit is visible at a time.
- **Triangles:** body + any one outfit ≤ 10,000 (as today). Each outfit mesh ≤ 4,000.
- **Textures:**
  - Body atlas `<Name>_Atlas.png`, 1024², alpha only for hair cards (as today).
  - **One outfits atlas** `<Name>_Outfits.png`, 1024², shared by all four outfits.
  - **Outfit mask** `<Name>_OutfitsMask.png`, 1024², RGB: R main colour, G second colour, B unused / black. Same UV layout as the outfits atlas.
  - Pad the islands (as CHAR-004) so mipmaps don't bleed. Grow the mask into the padding the same way.
- **Materials:** the body uses its own material; all outfits share one material (`Outfits`). That's 2 materials and 2 draw calls per person.
- **Body hiding (important):**
  - Delete hidden body faces only where **every** outfit covers them. Otherwise skin goes missing under a sleeveless top or shorts.
  - Where an outfit leaves skin visible that another covers, keep the body and make sure that outfit doesn't let the body poke through (offset / fit as in CHAR-004).
- **No poke-through and no torn look** for **each** outfit in these poses, same checks as CHAR-004: idle, walk, sitting (UAL1 `Sitting_Idle_Loop`), TT_Rally_Forehand, TT_Locker_Use, TT_Bench_ChangeShoes.
- No logos, brand names or readable text anywhere.
- Licences as before: CC0 MakeHuman assets or your own work only. List every source asset.

## Outputs (all under `ArtSource/Characters/`, nothing in `Assets/`)
- The updated build script(s) and specs, reproducible from scratch, headless.
- Per body:
  - `export/<Name>/<Name>.fbx`
  - `export/<Name>/<Name>_Atlas.png`
  - `export/<Name>/<Name>_Outfits.png`
  - `export/<Name>/<Name>_OutfitsMask.png`
  - `<Name>.blend`
- Keep the old `export/<Name>/<Name>_ClothMask.png` until Claude switches over; don't delete it.
- `review/` (git-ignored):
  - a front / side / back turntable of each body in each outfit;
  - a sheet of the three sport designs with the mask tinted in 3 example colour pairs (e.g. navy/white, yellow/black, teal/orange), to show the R/G areas read well;
  - the poke-through check renders per pose;
  - `char005_checks.json` with the numbers.

## Done when
- [ ] 5 bodies × 4 outfits built by the script. `qa_check.py --profile game` on every mesh. Remaining warnings explained.
- [ ] Bone names / hierarchy unchanged vs. today's FBX (list differences: should be none).
- [ ] Triangle table (body, each outfit, body + largest outfit ≤ 10k), texture sizes, material count = 2.
- [ ] Poke-through check passes for every outfit × pose, with renders as evidence.
- [ ] Tinted design sheet shows clean main / second colour areas without bleeding into skin or trim seams.
- [ ] Result section filled. Status `Done (Codex), awaiting Claude review`.

## Notes for running Blender
**Limited memory, and Unity is open.** One Blender process at a time, headless. Make sure it exits after each step; a leftover headless Blender ran for 18 h after ART-003. This task is bigger than earlier ones: batch per body, not all five at once.

## Result (Codex fills in)

Completed 2026-12-01. Five bodies × four independently selectable outfits. No coaches or Unity files edited. All files remain uncommitted.

### Files written

- `ArtSource/Characters/scripts/char005_outfits.py` — rebuilds body/outfit meshes, shared atlas/mask, Blender files and FBXs from the frozen CHAR-004 input bodies.
- `ArtSource/Characters/scripts/char005_review.py` — game-profile QA, actual animation pose sampling, FBX round trips and review renders; `run_char005.py` — serial subprocess driver with exit logging/timeouts; `char005_report.py` — measured summary and annotated sheets.
- `ArtSource/Characters/specs/char005_outfits.json` — street palettes, designs, padding, tailoring parameters and Member_D seam calibration. Existing five body specs remain unchanged.
- `ArtSource/Characters/work/char005_inputs/` — unedited pre-task `<Name>.blend`, `<Name>.fbx`, `<Name>_Atlas.png` snapshots for each of the five bodies, plus `manifest.json` (bytes/SHA-256). Snapshot hashes verified unchanged.
- For **each** of `Member_A_v2`, `Member_B`, `Member_C`, `Member_D`, `Member_E`: `ArtSource/Characters/<Name>.blend` and `ArtSource/Characters/export/<Name>/{<Name>.fbx,<Name>_Atlas.png,<Name>_Outfits.png,<Name>_OutfitsMask.png}`. The body atlas is byte-identical to its input; all five old `<Name>_ClothMask.png` files are retained.
- `ArtSource/Characters/review/char005_checks.json` — combined measured report, exact file sizes, mask checks and full warning lists. `review/char005/<Name>_{build,checks,fbx}.json` contains the detailed geometry, per-pose and FBX results.
- `review/char005/`: 20 front/side/back turntable sheets; 20 sheets covering idle, walk, sit, rally, locker and shoe-tying, each from front and back/above; five 3-design × 3-colour-pair sheets. The individual **345 rendered views** and `_labelled.png` sheets are present. `<Name>_sport_colours_labelled.png` is the quickest colour/design review. Logs and `process_exits.jsonl` are in the same folder. Review files are git-ignored.

### Numbers

Triangle counts refer to the exported meshes; only one outfit is enabled at a time.

| Body | Body tris | Street | Sport1 | Sport2 | Sport3 | Body + largest | Height m | FBX KiB | Blend KiB |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Member_A_v2 | 7335 | 2615 | 1599 | 1607 | 1599 | 9950 | 1.604 | 1631.8 | 581.0 |
| Member_B | 7270 | 2615 | 1599 | 1607 | 1599 | 9885 | 1.859 | 1549.8 | 538.6 |
| Member_C | 7191 | 1599 | 1599 | 1607 | 1599 | 8798 | 1.765 | 1532.3 | 515.2 |
| Member_D | 7212 | 2697 | 1595 | 1603 | 1595 | 9909 | 1.546 | 1618.0 | 563.0 |
| Member_E | 7367 | 1599 | 1599 | 1607 | 1599 | 8974 | 1.693 | 1542.2 | 518.7 |

All bodies: **one armature, 53 bones, five skinned meshes, two materials, ≤4 weights/vertex**. Every outfit is ≤4,000 tris; every body + one outfit is ≤10,000. The body includes the shared trainers/socks. Body dimensions (XYZ metres), weight limits and byte sizes of every output are in `char005_checks.json`.

| Body | Atlas bytes | Outfits bytes | RG mask bytes | R pixels incl. padding | G pixels incl. padding |
|---|---:|---:|---:|---:|---:|
| Member_A_v2 | 662732 | 217994 | 10964 | 150193 | 33253 |
| Member_B | 530688 | 176224 | 9460 | 94279 | 28108 |
| Member_C | 501297 | 163906 | 9900 | 95890 | 30177 |
| Member_D | 570667 | 207468 | 10732 | 151500 | 31381 |
| Member_E | 669383 | 193123 | 11069 | 148105 | 35068 |

Every image is **1024×1024**. Body/outfit atlases are RGBA; masks are RGB. Outfits alpha is opaque. Mask B is black, Street has R=G=0, overlapping R/G pixels = 0 for every body. Masked fabric is exactly neutral: measured maximum RGB channel difference = **0/255** in every outfits atlas. Albedo and masks grow together through **6 px padding** within each outfit quadrant.

### QA / pose evidence

- Ran the supplied `qa_check.run(profile="game", objects=[body, active_outfit])` gate on all **20 visible combinations**, covering every deliverable mesh. **20 passes, 0 remaining errors**. Checking the visible pair avoids falsely treating the four overlapping alternatives as one asset.
- Ran **50 pose samples per outfit = 1,000 outfit/pose checks**: rest; UAL1 idle, four walk phases, talk and `Sitting_Idle_Loop`; actual `TT_Rally_Forehand` backswing/contact; `TT_Locker_Use` and `TT_Bench_ChangeShoes` at 10-frame intervals plus task peaks/endpoints. The rally action is evaluated with its recorded rotation channels (measured right-hand travel 0.422 m on the reference rig).
- Clearance uses rest-enclosed/touching skin, 12 mm garment-opening exclusion, 0.5 mm outside tolerance, skin vertices and four barycentric face probes. Exposed rest skin is retained/excluded from covered-skin tests. Potential exits are checked by first-hit visibility rays from front, back and both sides; front/oblique and back/above renders cover the six requested pose types for every outfit. **Maximum visible vertex exits = 0 and visible face-probe exits = 0 for every outfit.**
- Raw capped-component volume exits are **not all zero**: maximum Street counts are Member_A_v2=17, Member_B=5, Member_C=0, Member_D=11, Member_E=0. These are occluded opening/layer transition samples; the component-cap test is broader than visible cloth coverage. Their indices and per-pose results remain in the detailed JSON; they are not silently reported as zero.
- Reimported each original FBX and each final FBX: **bone-name/parent differences `[]` for all five**; each final import has one armature, the body plus the four named outfit meshes, exactly two materials and at most four weights/vertex.
- Sport1 preserves the original garment coverage. Sport2 adds folded collar tabs and two-tone panels; Sport3 adds raglan/chest-band patterning. None shortens the original sleeves or shorts. Street adds full-length tailored legs where needed. Consequently the common hidden-body region remains the original Sport1 coverage; further removals use only that common garment surface. Member_D retains the exposed shorts skin and uses matching-weight inner-thigh fabric/seam reinforcement in Street instead of deleting that skin.

### Retained game-profile warnings and reasons

| Body | Body UV overlap | Body duplicate vertices | Street UV overlap | Other retained warnings |
|---|---:|---:|---:|---|
| Member_A_v2 | 19.66% | 31 | 17.52% | hidden back-to-back faces: Body (2 pairs) - delete to save tris; hidden back-to-back faces: Body<->Outfit_Street (1 pairs) - delete to save tris; hidden back-to-back faces: Body<->Outfit_Sport1 (1 pairs) - delete to save tris; hidden back-to-back faces: Body<->Outfit_Sport2 (1 pairs) - delete to save tris; hidden back-to-back faces: Body<->Outfit_Sport3 (1 pairs) - delete to save tris |
| Member_B | 14.87% | 51 | 21.63% | hidden back-to-back faces: Body (3 pairs) - delete to save tris |
| Member_C | 16.65% | 14 | 0% | hidden back-to-back faces: Body (1 pairs) - delete to save tris |
| Member_D | 27.08% | 34 | 18.73% | Outfit_Street: duplicate verts=1 loose verts=0; hidden back-to-back faces: Body (11 pairs) - delete to save tris |
| Member_E | 69.46% | 19 | 0% | hidden back-to-back faces: Body (8 pairs) - delete to save tris; hidden back-to-back faces: Outfit_Sport2 (3 pairs) - delete to save tris |

Mirrored/stacked skin, hair-card and periodic cloth UVs are intentional; the body UVs/atlas are inherited unchanged. Coincident seam vertices retain distinct skinning/UV data. Hidden back-to-back pairs are inherited body interfaces or the folded collar/cloth opening interfaces; they are retained to preserve the reviewed seams/folds. Member_D Street keeps one duplicate seam vertex from its matched skin patch. There are no remaining z-fighting, floating-part, degenerate-face, normal, UV-bounds or weight errors. Full unabridged warning strings are in the measured report.

### Rebuild / import notes

Run from the project root:

```sh
python3 ArtSource/Characters/scripts/run_char005.py
python3 ArtSource/Characters/scripts/char005_report.py
```

The driver processes one body at a time, waits for each headless Blender child, and logs its exit before launching the next. `--names <Name>` and `--stages build numbers verify renderStreet renderSport1 renderSport2 renderSport3 renderColours` allow short serial batches. Rebuilds start from the frozen CHAR-004 input sources, not edited final meshes. The prior `build_character.py`/body specs remain the CC0-to-input pipeline; the optional `--regenerate-inputs` route was **not rerun in this handoff**. Portable MPFB startup attempted a read-only log write in this sandbox; outfit generation uses the saved source data and did not need MPFB execution.

Two early long review invocations terminated with exit 143; their affected review stages were rerun in shorter serial batches. Initial fit/UV/collar trials also failed and were corrected. The numbers above are from final reruns. **All final Blender stages completed and their children exited with code 0; no Blender job is left running by the driver.**

In Unity, use `<Name>_Body` with `<Name>_Atlas.png` and a black cloth mask. Enable exactly one `<Name>_Outfit_{Street,Sport1,Sport2,Sport3}` renderer. All four share `Outfits`, `<Name>_Outfits.png` and the **linear / sRGB-off** `<Name>_OutfitsMask.png`. The old ClothMask is preserved for the transition, but does not describe the new outfits UV layout. Colour sheets emulate the current shader HSV tint rule for navy/white, yellow/black and teal/orange target pairs; they are Blender renders, not Unity screenshots.

### Assets used

All character source assets below are the provided **MakeHuman CC0 system assets**, inherited through the frozen CHAR-004 bodies. No downloads, paid assets, AI generation, new brands or readable garment text were used.

| Body | Skin | Hair | Original garment | Trainers | Eyebrows |
|---|---|---|---|---|---|
| Member_A_v2 | young_asian_female | ponytail01 | female_casualsuit02 | shoes05 | eyebrow005 |
| Member_B | young_caucasian_male | short02 | male_casualsuit04 | shoes06 | eyebrow002 |
| Member_C | middleage_caucasian_male | short01 | male_casualsuit06 | shoes05 | eyebrow009 |
| Member_D | young_caucasian_female | bob01 | female_casualsuit02 | shoes05 | eyebrow004 |
| Member_E | middleage_african_female | afro01 | female_casualsuit01 | shoes05 | eyebrow006 |

Shared eyes: `eyes/low-poly` with the CC0 brown eye material. Original work for this handoff: neutral knit/fold/stitch albedo, five street palettes, RG design masks/padding, collar alterations, tailored trouser legs/gussets and Member_D inner-thigh reinforcement. Pose references only: the existing project UAL1 CC0 library and project-original `TT_Rally_Forehand`, `TT_Locker_Use`, `TT_Bench_ChangeShoes`; no animation exports were changed.

### Open issues / scope limits

No missing requested output and no final QA errors. These are **sampled Blender pose checks**, not a proof over every interpolated frame after Unity Humanoid retargeting. Unity import, renderer switching, shader assignment and on-device review remain for Claude; `Assets/`, scenes, prefabs, C# and other documentation were not edited. Review the labelled sheets and JSON before copying exports into Unity. Git LFS status inspection could not complete because its clean filter attempted to create a temporary file in read-only `.git`; deliverables were audited directly by file contents instead. No commit, push, branch or stash was performed.

### Rework

Completed 2026-12-01 in response to Claude's Street-only review. **The measurements below supersede the earlier Street/file-size rows.** Sport1–3 remain the accepted designs.

- **Member_A_v2 / Member_B / Member_D:** replaced the extended-shorts construction with the straight Member_C trouser topology, fitted to each body's corresponding CC0 human surface. The fit targets 25 mm thigh clearance and tapers toward the ankle; the old tube/gusset construction is gone. Front/back, sitting, rally and shoe-tying renders were reviewed. C/E retain their accepted trouser base; local internal coverage/seam geometry was added where required by pose checks.
- **A_v2, C, D, E:** long-sleeve zip jackets, with rose, rust, lavender and ochre fabric respectively. **B:** forest crew-neck jumper with full sleeves, rib shading and chinos. B's loose-jacket trials failed the locker/shoe-tying fit or triangle budget, so it uses the requested **close-fitting long-sleeve fallback**. Four outfits are jackets, satisfying the minimum of two.
- Body geometry, body UVs, body weights and body hiding are unchanged. No additional body faces were removed. All five Street outfits use real texture colours with **R=G=0**.

**Files and reproducibility**

- Updated all five `ArtSource/Characters/<Name>.blend`, `export/<Name>/<Name>.fbx` and `export/<Name>/<Name>_Outfits.png` files. Body atlases and the entire outfits-mask files are byte-identical to the accepted snapshots. The old `<Name>_ClothMask.png` files remain present.
- New builder/spec: `scripts/char005_street_rework.py`, `specs/char005_street_rework.json`. The spec contains the measured seam corrections and B's jumper fallback. Inputs are frozen in `work/char005_rework_inputs/` (accepted Blender/FBX/textures, legacy masks and `Coach_A_source.blend`), alongside the existing CHAR-004 inputs. The builder regenerates Street from these sources rather than editing the final mesh by hand.
- QA/rebuild tools: `char005_street_coverage.py`, `fit_char005_street_rework.py`, `char005_rework_diagnose.py`, `run_char005_street_rework.py`, `char005_rework_gate.py`, `char005_rework_report.py`; updated `char005_review.py` and the rework dispatch in `run_char005.py`.
- Reports: `review/char005_checks.json`, `review/char005_rework_checks.json`; per-body `review/char005/<Name>_{rework_build,rework_contract,checks,fbx}.json`. The rework report records output byte sizes/SHA-256 and source hashes.
- Re-rendered **75 Street views**: front/side/back plus six poses from front and back/above for each body. Five turntable sheets, five pose sheets and their labelled copies are in `review/char005/`. Quick comparison: `review/char005_street_rework_lineup.png` (front/back, all five). Accepted sports render inputs were retained.

```sh
python3 ArtSource/Characters/scripts/run_char005_street_rework.py
python3 ArtSource/Characters/scripts/char005_report.py
python3 ArtSource/Characters/scripts/char005_rework_report.py
```

The driver completes build, measurements, preservation contract, FBX reimport and Street renders for one body before starting the next. Every Blender child is awaited; the final five stages per body exited **0**. `review/char005/process_audit.json` records those exits. A final audit of the Blender executable with `-b` found **no running headless Blender processes**. Development fit/budget/winding/overlap trials failed before correction; they are not counted as passes. Interrupted/hung diagnostic children were stopped before another Blender was started.

**Final measurements**

Street is the largest outfit on every body, so the total below also bounds body + any other outfit. Counts match the final FBX reimports.

| Body | Body tris | Street tris | Body + Street | Street top | FBX bytes | Outfits PNG bytes |
|---|---:|---:|---:|---|---:|---:|
| Member_A_v2 | 7335 | 2582 | 9917 | Long-sleeve zip jacket | 1724796 | 151197 |
| Member_B | 7270 | 2167 | 9437 | Fitted long-sleeve jumper | 1576044 | 175644 |
| Member_C | 7191 | 2332 | 9523 | Long-sleeve zip jacket | 1659628 | 142149 |
| Member_D | 7212 | 2741 | 9953 | Long-sleeve zip jacket | 1725692 | 139482 |
| Member_E | 7367 | 2538 | 9905 | Long-sleeve zip jacket | 1684556 | 150856 |

Every FBX has **one armature, 53 bones, five skinned meshes, two materials, ≤4 weights/vertex**. Every outfit is ≤4,000 triangles; the largest visible combination is **9,953**. All textures are **1024×1024**: RGBA body/outfits atlases and RGB outfits masks. Each body's four outfits share its single `Outfits` atlas/material. Street mask R/G and unused B are zero; sports masked fabric remains neutral (maximum RGB-channel difference **0/255**).

**Final QA and preservation evidence**

- Required `qa_check.run(profile="game", objects=[body, active_outfit])`: **20/20 passes, zero errors**.
- Re-ran **50 samples per outfit, 1,000 outfit/pose combinations**: rest, idle, walk phases, talk, sitting, rally backswing/contact, locker and shoe-tying samples/peaks. **Maximum visible vertex and face-probe exits are zero for every outfit.**
- Street checks include all retained body UV regions in fixed intended trouser/torso/sleeve coverage. They use vertices plus up to ten barycentric probes per triangle (including edges/corners), independently of capped-volume classification, from six directions including the exact front-oblique and back/above review-camera directions. Intended neckline, hand/cuff and ankle openings are excluded. Sports retain their original four-probe/four-direction checks.
- Raw capped-volume Street exit maxima remain **A_v2=34, B=14, C=28, D=10, E=66**. Those candidates are occluded in the checked directions; these diagnostic counts are not reported as zero. Detailed per-pose indices/counts are retained in the JSON.
- Imported both accepted and replacement FBXs: body/Sport1–3 geometry, UV and skin-weight fingerprints are **identical**; mesh/material names, mesh parenting/transforms, bone rest matrices and bone hierarchy are **identical**. Differences: **none**. Whole body-atlas and mask bytes are unchanged; all three sports albedo quadrants are pixel-identical, including alpha.
- Street sheets were inspected, including the back views and sit/rally/shoe-tying rows. They use a review-only unshadowed diffuse/ambient approximation of `Trainoro/Character` (KI-049), with the real atlases and alpha cutoff. This avoids Cycles self-occlusion that resembled tears; flat-colour diagnostics confirmed continuous cloth there. These are Blender previews, not Unity screenshots.

**Remaining game-profile warnings**

| Body | Inherited body UV overlap | Inherited duplicate body verts | Hidden opposite-facing pairs retained |
|---|---:|---:|---|
| Member_A_v2 | 19.66% | 31 | Street 6; Body/Street 4; Body 2 |
| Member_B | 14.87% | 51 | Street 4; Body 3 |
| Member_C | 16.65% | 14 | Street 1; Body 1 |
| Member_D | 27.08% | 34 | Street 10; Body 11 |
| Member_E | 69.46% | 19 | Street 2; Body 8 |

Body UV stacking and duplicate seam vertices are inherited and preserved. Opposite-facing Street interfaces are retained fold/lining/seam geometry needed across the poses; inherited body interfaces remain unchanged. Redundant same-facing overlaps were removed where flagged, followed by full pose reruns. There are **no remaining z-fighting, floating-part, winding, degenerate-face, UV-bounds or weight errors**. Full warning strings for all twenty combinations are in `char005_checks.json`.

**Sources and scope limits**

Provided MakeHuman **CC0** sources only: `male_casualsuit06` via Member_C for the A/B/D trousers; `male_casualsuit05` via the frozen Coach_A source for four jackets; B's existing `male_casualsuit04` shirt base plus body-derived sleeves modelled for this rework. C/E trouser bases and all bodies/skin/hair/trainers retain the sources listed above. Knit/rib/zipper art, fitting and seam construction are original procedural work. No downloads, paid assets or AI generators were used.

No requested output is missing and no final QA errors remain. Checks cover the stated finite Blender samples; Unity Humanoid interpolation, renderer switching, shader assignment and device review remain for Claude. No `Assets/`, C#, scenes, prefabs or other documentation was edited. No commit, push, branch or stash was performed.

## Review (Claude fills in)

**Claude, 2026-12-01: Changes requested (Street outfits only). The sport designs are accepted.**

Checked independently (headless Blender re-import of all 5 FBX + mask scan; Blender exited):
- 1 armature / 53 bones, body + `Outfit_Street/Sport1/Sport2/Sport3`, 2 materials (`<Name>_Body`, `Outfits`): matches.
- Tri counts identical to the table; body + largest ≤ 9,950.
- Masks 1024², R/G pixel counts identical to the table, R∩G = 0, B = 0.
- Renders viewed: all 5 Street turntables, A Street poses, A sport colour sheet.

Accepted:
- **Sport1–3 (all bodies).** Clean R/G areas, no bleed into skin or seams, readable at game distance in all 3 colour pairs. Sport2 (shoulder yoke) and Sport3 (raglan + chest band) are pattern variants on the same cut, not new cuts. That is acceptable for now.
- Pose / FBX / bone checks, file layout, licences.
- Member_C and Member_E Street: the straight trousers look right.

Changes requested:
1. **Member_A_v2, Member_B, Member_D Street trousers.** These are the shorts extended downwards, and they balloon out:
   - very wide thighs and lower legs, wider than the hips;
   - a bulge at the seat / crotch (clear in the back views and in Sit / Rally / Shoe tying).

   They read as a costume, not jeans or chinos. They need straight or slightly tapered legs following the body (like Member_C and Member_E): ~2–4 cm ease at the thigh, narrowing to the ankle, and no seat bulge.
2. **Street tops (all 5 bodies)** are the same T-shirt cut as Sport1, only recoloured. At game distance, arrival and sportswear then differ only in colour and trouser length.

   The handoff asked for a hoodie / jacket / jumper. Please give each Street outfit a visibly different top:
   - long sleeves (jumper, hoodie or zip jacket), with at least 2 of the 5 being a hoodie or jacket;
   - still one mesh, ≤ 4,000 tris, with the same pose / poke-through checks.

   If long sleeves can't pass the shoe-tying and locker poses, say so and use a long-sleeve top close to the arm instead.

Keep unchanged: Sport1–3 meshes, UVs, masks, bone names, FBX layout and mesh names, material names. Claude is integrating against the current FBX layout now, so the corrected FBXs must be drop-in replacements.

**Claude, 2026-12-01: rework accepted.**

Checked independently:
- headless re-import of all 5 FBX: 53 bones, the same 5 mesh names, 2 materials;
- Street tris 2,582 / 2,167 / 2,332 / 2,741 / 2,538 (largest body + outfit 9,953);
- masks unchanged.

Viewed: the lineup (front / back) and the Member_D Street pose sheet.

What changed:
- Trousers on A, B and D are straight and follow the body. There is no seat bulge any more.
- Four zip jackets and one fitted jumper (B) read clearly as street clothes, distinct from the sport T-shirts.

Cosmetic, accepted: the zip line has small dark blotches, and B's trousers have a small dark patch on the left thigh. These are not visible at game distance; revisit only if seen on device.

Unity note: the outfits atlas background is pure black with 6 px padding. Unity pads it a further 32 px (`CharacterBuilder.PadOutfits`, KI-047).
