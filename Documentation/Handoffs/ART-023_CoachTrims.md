# ART-023: Trim areas on the coach clothes
Status: Integrated 2026-12-21 (Claude reviewed)

## Goal
In the club kit designer, coaches get a main colour and a second (trim) colour. The second colour changes nothing today, because the coach bodies' cloth masks only mark one colour area. Squad kits have trims; the coaches don't.

Paint **trim masks** for the two coach bodies, so the second colour shows on clear, sporty details:
- **`Coach_A`** (performance coach, tracksuit): two side stripes down the sleeves and down the outer legs, the cuffs and ankle bands, and the collar / zip placket.
- **`Coach_B`** (club coach, polo + trousers): the polo collar, the sleeve-end bands, the button placket, and a thin side stripe down the trousers.

## Inputs
- `ArtSource/Characters/Coach_A.blend` and `Coach_B.blend`.
- `ArtSource/Characters/export/<Coach>/<Coach>_Atlas.png` and `<Coach>_ClothMask.png`, 1024 × 1024. The cloth mask marks the tintable garment, white = tint, and Unity grows it into the padding.
- The squad sport outfits' trims (CHAR-005, the G channel of `Member_*_OutfitsMask.png`), for the style and width of trims that read at game distance.

## Outputs (all under ArtSource/)
1. `ArtSource/Characters/export/<Coach>/<Coach>_TrimMask.png` for `Coach_A` and `Coach_B`:
   - 1024 × 1024, greyscale (or RGBA with R used), **linear**, the same UV layout as `<Coach>_Atlas.png`;
   - 1 = trim (second colour), 0 = everything else;
   - trims lie **inside** the existing cloth-mask area only.
2. The script `ArtSource/Characters/scripts/art023_coach_trims.py`: headless and reproducible. As in ART-022, define the trims in 3D body space, then bake them to UV.
3. **Review renders in `ArtSource/Characters/review/ART-023/`:** both coaches, front, back and side, in 3 colour pairs (red / white, navy / gold, black / lime), plus a UV overlay of each trim mask over its atlas.
4. A short `trims_art023.json`: trim coverage in % of the cloth area per body, plus notes.

## Specs
- **Widths at game distance (10–30 m, phone):** side stripes about 3–4 cm (two stripes about 1.5 cm each with a 1 cm gap is fine), cuffs and bands 3–5 cm, collar the whole collar.
- **Bake quality:** anti-aliased edges and 4 px dilation inside the cloth area so mip-maps don't bleed. Nothing on skin, hair, shoes or the face.
- **Original designs only:** no brand marks (no three-stripe or other trademark look).
- **Process:** headless Blender, **one process at a time**, and make sure every process exits. Unity may be open and the machine has little free memory.
- Write nothing in `Assets/`.

## Done when
- [ ] 2 trim masks exist with the correct size and UVs, 0 outside the cloth mask, and the trims continuous across seams.
- [ ] Review renders show clear trims in all 3 colour pairs for both coaches.
- [ ] The script re-creates the masks, and every Blender process has exited.

## Integration plan (Claude, after review)
`CharacterBuilder` writes the trim mask into the G channel of `<Coach>_ClothMaskGrown.png` (grown like R, and taken out of R so the colours don't mix) and rebuilds the coach materials. The designer then turns on the coach second colour (`KitDesignerUI.CoachTrimsReady`).

## Result (Codex fills in)

Delivered the agreed upper-body trims. Coach A has one stripe on each outer sleeve, 4 cm cuffs, collar and zip placket. Coach B has 3.4 cm sleeve bands, collar and button placket. Both shipped cloth masks cover only the tops. The original neutral trouser stripes visible in the review are baked into the atlases.

### Files written

- `ArtSource/Characters/export/Coach_A/Coach_A_TrimMask.png`
- `ArtSource/Characters/export/Coach_B/Coach_B_TrimMask.png`
- `ArtSource/Characters/export/trims_art023.json`
- `ArtSource/Characters/scripts/art023_coach_trims.py`
- `ArtSource/Characters/review/ART-023/Coach_A_Trim_Review.png` and `Coach_B_Trim_Review.png` (996 × 1581 each, front/back/side in red/white, navy/gold and black/lime)
- `ArtSource/Characters/review/ART-023/Coach_A_UV_Overlay.png` and `Coach_B_UV_Overlay.png` (1024 × 1024 each, cyan over the original atlas)

| Body | Source triangles | Source materials | Mask format | Mask bytes | Weighted cloth coverage | Nonzero texels | Partial texels | Padded trim texels |
|---|---:|---:|---|---:|---:|---:|---:|---:|
| Coach_A | 8,087 | 1 | 1024 × 1024 linear L8 | 4,079 | 12.433% | 8,522 | 823 | 631 |
| Coach_B | 9,015 | 1 | 1024 × 1024 linear L8 | 2,896 | 8.818% | 7,318 | 654 | 225 |

Coverage is the sum of trim weights divided by the original cloth mask area. Each bake uses 25 subpixel samples per texel and extends the UV-island edges up to 4 px into permitted cloth-mask padding.

### QA

- The game-profile Blender gate passed for both source meshes with 0 errors and 0 vertices over four influences. Source warnings were 11.5% and 13.77% approximate UV overlap, 93 and 39 duplicate vertices, and 5 and 3 back-to-back face pairs, respectively. Coach A also had two enclosed islands. These warnings come from the existing geometry. The rasterizer excluded 475 conflicting stacked cloth subsamples on Coach B and 0 on Coach A.
- PNG verification confirmed 8-bit greyscale, gamma 1.0, 0 nonzero texels outside either original ClothMask, and 0 trim texels overlapping non-garment UV samples. Compared the two atlases, two ClothMasks and two Blender sources to their tracked content.
- Inspected all 18 views and both UV overlays. The outer sleeve stripes read continuously in the side view, and the sleeve bands read from front and back. The trim shapes were checked in Blender renders. Unity mipmaps and 10–30 m phone readability await integration.
- Two final script runs produced identical SHA-256 hashes for both masks, the JSON and all four review images. Four sequential Blender workers per run exited with code 0, and a final process check found no Blender workers. Portable MPFB logged a read-only startup log warning in the sandbox. The bake and review used the existing meshes and did not invoke MPFB.

### Sources

- `Coach_A.blend`, `Coach_B.blend`, and their existing `_Atlas.png` and `_ClothMask.png` exports. The baked source characters inherit the CC0 MakeHuman assets recorded in their specs. Coach A uses `middleage_asian_male`, `short03`, `male_casualsuit05`, `shoes06` and `eyebrow003`. Coach B uses `middleage_caucasian_female`, `braid01`, `female_casualsuit01`, `shoes05` and `eyebrow007`. Both use the `low-poly` eyes and each has existing project-authored sportswear textures.
- The script reuses the ART-022 bake conventions and CHAR-005 preview material. The trim shapes are drawn from the existing garment geometry using original procedural placements.

### Open items

- The approved scope omits trouser trim and Coach A ankle bands. The review PNGs are local under the existing Git ignore rule for `ArtSource/**/review/`. Unity integration is pending Claude review.

## Review (Claude fills in)
**Accepted and integrated 2026-12-21.**
- **Scope:** trims on the tops only. That is right: the coach cloth masks cover only the tops, and the trousers' grey stripes are baked into the atlases.
- **Re-checked:** both masks are 1024² greyscale, with 0 texels outside the cloth mask (12.4 % / 8.8 % of the cloth). Codex changed no existing file.
- **Renders looked at:** both review sheets. Sleeve stripes, cuffs, collar and zip on the tracksuit; collar, sleeve bands and placket on the polo; all clear in the 3 colour pairs, with no brand look.
- **Integration:**
  - `CharacterBuilder` imports `<Coach>_TrimMask.png`, grows it into the padding like the cloth mask, and writes it into G of `<Coach>_ClothMaskGrown.png`, taking it out of R;
  - only the coach bodies' role and kit materials were rebuilt; their diff is only the new pattern shader properties;
  - `KitDesignerUI.CoachTrimsReady` is on.
- **Checked in Play Mode** on a copy of the user's save: coaches in navy with gold trims on both bodies in the preview (`Captures/art023_coachA.png`, `art023_coachB.png`); 0 console errors; EditMode 495/495. Not checked on the phone or on coaches in the hall.

