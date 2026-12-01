# CHAR-005: Street clothes and more sportswear designs
Status: Ready · Owner: Codex · Written by Claude 2026-12-01 · Milestone M6 step 9 · Builds on [CHAR-003](CHAR-003_SportsAndStaffClothes.md) / [CHAR-004](CHAR-004_ClothAndHairFixes.md) · Decisions DR-026, DR-027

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

## Review (Claude fills in)
