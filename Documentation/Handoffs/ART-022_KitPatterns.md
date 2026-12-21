# ART-022: Kit patterns for squad shirts
Status: Done (Codex), awaiting Claude review · Owner: Codex · Written by Claude 2026-12-21 · Feature CHAR-010 (club kits)

## Goal
The player designs the club's squad kit: the cut (sport design 1–3), a main and a second colour, and a **pattern**, which shows the second colour on the shirt. Colours and cuts already work through the shader tint. Patterns need masks.

For each member body, bake **pattern masks** in the UV space of its sport-outfit atlas, so Unity can show 8 patterns on all 3 sport designs. Both colours come from Unity, so the masks are just greyscale coverage.

## Inputs
- **Bodies (5):** `Member_A_v2`, `Member_B`, `Member_C`, `Member_D` and `Member_E`. Sources are in `ArtSource/Characters/*.blend`.
- **Outfit pipeline:** the CHAR-005 scripts, mainly `ArtSource/Characters/scripts/char005_outfits.py` and `char006_print_area.py`. Each body has `<Body>_Outfit_Street` and `<Body>_Outfit_Sport1..3` meshes sharing one 1024 × 1024 atlas: `<Body>_Outfits.png` plus `<Body>_OutfitsMask.png`.
  - In the mask, R = main colour area and G = second colour area (the existing trims).
- **The print area:** the CHAR-006 sponsor print on the chest (`<Body>_PrintRects.json`) is drawn over the shirt by the shader. Patterns may run under it; the print stays readable because it is drawn on top.

## Outputs (exact paths, all under ArtSource/)
1. `ArtSource/Characters/export/<Body>_Patterns.png` and `<Body>_Patterns2.png` for each of the 5 bodies:
   - 1024 × 1024 RGBA, **linear** greyscale per channel, the same UV layout as `<Body>_OutfitsMask.png`;
   - 1 = second colour, 0 = main colour.

   | File | R | G | B | A |
   |---|---|---|---|---|
   | `_Patterns.png` | vertical stripes | horizontal hoops | diagonal sash (right shoulder to left hip, front and back) | halves (left / right) |
   | `_Patterns2.png` | chevron (V across the chest) | side panels (under the arms, down the sides) | shoulder yoke (shoulders and the top of the sleeves) | thin pinstripes |

2. **The scripts:** a headless, reproducible script `ArtSource/Characters/scripts/art022_patterns.py` that bakes the masks.
3. **Review renders in `ArtSource/Characters/review/ART-022/`:**
   - for 2 bodies (one male, one female), each of the 8 patterns on Sport1, Sport2 and Sport3, front and back, tinted with a sample pair (for example navy main, white second);
   - one contact sheet of all 5 bodies wearing stripes and sash;
   - a UV view of the masks over the atlas.
4. **`ArtSource/Characters/export/patterns_art022.json`:** per body, the coverage per channel (% of the shirt area) and any notes.

## Specs
- **Shirts only:** patterns cover only the shirt and top of each sport design, inside its main-colour area (`OutfitsMask` R > 0.5). Shorts, socks, skin, hair, the street outfit and the existing G trims stay 0.
- **Project in 3D, then bake to UV:**
  - stripes, hoops, sash, chevron and pinstripes are defined in body space;
  - stripes run along the vertical axis, hoops at fixed heights, the sash and halves on the body's front and back planes;
  - this keeps patterns continuous across UV seams and the same size on every body and design.
- **Sizes (real metres on the body):**

  | Pattern | Size |
  |---|---|
  | Stripes | about 6 cm wide, 6 cm gap |
  | Hoops | about 7 cm, 7 cm gap |
  | Sash | about 12 cm wide |
  | Chevron | arms about 8 cm wide |
  | Pinstripes | about 0.8 cm wide, 4 cm apart (they must still read at 1024²; widen a little if they alias) |
  | Side panels | about 8 cm wide on each side |
  | Yoke | down to about 10 cm below the shoulder line |

- **Edges:** anti-aliased (1–2 px soft edge), no stair-stepping. Dilate 4 px past each UV island so mip-maps don't bleed main into second at the seams.
- **Clean:** no stray pixels outside the shirt islands. Every channel is exactly 0 outside them.
- **Process:** headless Blender, **one process at a time**, and make sure every process exits. Unity may be open and the machine has little free memory.
- Write nothing in `Assets/`.

## Done when
- [ ] 10 PNG files exist (2 per body), 1024², RGBA, with the channel layout in the table above.
- [ ] Review renders show each pattern continuous across seams and the same size on all bodies and designs, with nothing on the shorts.
- [ ] `patterns_art022.json` exists, and the script re-creates the masks.
- [ ] Every Blender process has exited.

## Integration plan (Claude, after review)
- Import the masks next to each body's `_Outfits.png` (linear, no sRGB, mip-maps on).
- **Shader:** add `_PatternMap`, `_PatternMap2` and a select vector. Pattern p = the chosen channel; inside the main area, colour = lerp(main, second, p). The sample is skipped when the pattern is plain.
- **Club kit:** a pattern picker in the club kit designer (plain + 8 patterns), shown on squad players and in the preview.

## Result (Codex fills in)

### Files written

- `ArtSource/Characters/export/<Body>_Patterns.png` and `<Body>_Patterns2.png` for `Member_A_v2`, `Member_B`, `Member_C`, `Member_D` and `Member_E`. All 10 are 1024 × 1024 linear RGBA8 PNGs, with independent RGB and alpha data and the channel order in the handoff.
- `ArtSource/Characters/export/patterns_art022.json` contains per-body and per-cut coverage, anti-aliasing and padding counts, mesh QA results and Blender exit codes.
- `ArtSource/Characters/scripts/art022_patterns.py` reproduces the masks, report and review images with `python3 ArtSource/Characters/scripts/art022_patterns.py`. The host dependencies are NumPy, Pillow and SciPy.
- `ArtSource/Characters/review/ART-022/Member_A_v2_Sport1.png` through `Member_A_v2_Sport3.png`, and the same three files for `Member_B`. Each 2318 × 1140 sheet shows all eight patterns front and back in navy and white. `Contact_Stripes_Sash.png` (995 × 1994) shows all five Sport1 bodies front and back. `UV_Overlay.png` (2212 × 1396) shows all eight channels over each atlas.

### Numbers

| Body | Source tris with Sport1 / 2 / 3 | Main-shirt UV texels, all cuts | Nonzero padding texels, all cuts | Patterns bytes | Patterns2 bytes |
|---|---:|---:|---:|---:|---:|
| Member_A_v2 | 8,934 / 8,942 / 8,934 | 126,521 | 15,738 | 34,517 | 40,863 |
| Member_B | 8,869 / 8,877 / 8,869 | 78,035 | 10,940 | 26,654 | 35,372 |
| Member_C | 8,790 / 8,798 / 8,790 | 79,474 | 11,111 | 29,906 | 40,580 |
| Member_D | 8,807 / 8,815 / 8,807 | 126,555 | 16,921 | 34,133 | 38,113 |
| Member_E | 8,966 / 8,974 / 8,966 | 125,682 | 14,975 | 32,901 | 39,829 |

Source figures use one existing material on the body mesh and one on the active outfit mesh. Pattern coverage below is mean mask weight across each body's three shirt UV regions, including the trim area in the denominator and excluding padding.

| Body | Stripes | Hoops | Sash | Halves | Chevron | Side panels | Yoke | Pinstripes |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Member_A_v2 | 49.78% | 40.79% | 33.27% | 42.69% | 21.93% | 9.93% | 30.36% | 19.78% |
| Member_B | 40.77% | 41.97% | 26.27% | 41.22% | 15.09% | 7.67% | 26.41% | 20.13% |
| Member_C | 38.53% | 43.30% | 24.41% | 40.43% | 15.09% | 5.64% | 26.08% | 17.97% |
| Member_D | 50.19% | 43.68% | 34.57% | 42.65% | 20.76% | 10.38% | 32.23% | 19.10% |
| Member_E | 48.89% | 41.12% | 32.58% | 42.56% | 20.73% | 10.94% | 29.71% | 20.67% |

### QA

- All 10 PNGs passed RGBA8, 1024 × 1024 and linear gamma checks. PNG round-trip checks preserved every channel byte. Two complete bakes produced byte-identical mask PNGs.
- Zero nonzero mask texels failed the shirt and padding constraint, landed on street or sport bottoms, or intersected `R <= 0.5` or `G > 0` in the input outfit masks. Skin, hair and socks use the separate body atlas. All 120 body/cut/channel combinations contained intermediate coverage from 5 × 5 subpixel sampling. Padding extends up to four UV texels where the existing outfit mask permits.
- The six navy/white sheets and the contact and UV sheets were reviewed. The sash runs from the wearer's right shoulder to left hip on both faces. Existing Sport2 collar and side trims and the Sport3 chest band remain visible. Pinstripes use 9 mm ink at 40 mm pitch for atlas readability.
- Blender game mesh QA passed all 15 existing body/outfit combinations with zero errors. Inherited warnings cover body UV overlap (14.87–69.46% by the QA tool's coarse raster), 14–51 duplicated body vertices, and back-to-back face pairs. The face pairs are in the body meshes, at the Member_A_v2 body/outfit interface (one per cut), and in the Member_E Sport2 outfit (three). The Sport2 UV overlap measured during the bake fell entirely outside the eligible main-colour shirt texels.
- All 10 workers in the final run exited with code 0, with one Blender worker at a time. An initial run was interrupted during portable Blender shutdown. The completed runs disabled audio and explicitly exited each worker after closing its outputs.

### Assets used

- Existing `ArtSource/Characters/<Body>.blend` for each of the five bodies, using the rig, body mesh and Sport1–3 outfit meshes.
- Existing `ArtSource/Characters/export/<Body>/<Body>_OutfitsMask.png` for the bake and `<Body>_Outfits.png` and `<Body>_Atlas.png` for the UV/figure review, for the same five bodies. The source meshes and textures carry their existing MakeHuman CC0 and project-authored assets. The eight patterns are procedural and introduce no third-party art.

### Open issues

- Unity import, mipmaps, Android compression and in-game appearance are pending Claude integration. Review images are local under the repository's existing ignore rule for `ArtSource/**/review/`.

## Review (Claude fills in)
**Accepted and integrated 2026-12-21.**
- **Re-checked:** all 10 masks are 1024² RGBA. 0 pattern texels lie more than 6 px from the shirt area, and 0 on the trims. The source `OutfitsMask` used for the bake is fully contained in the game's grown mask, so the masks line up with the game's UVs.
- **Renders looked at:** `Member_B_Sport1.png` and `Contact_Stripes_Sash.png`. All 8 patterns read clearly, are continuous front to back and the same size on all bodies, and stay off the shorts and trims. Side panels are subtle but correct.
- **Integration:**
  - the masks are in `Assets/Trainoro/Resources/KitPatterns/` (`KitPatternImport`: linear, alpha from input, mip-maps, clamp; Android ASTC 6×6, about 0.6 MB each, *estimated*);
  - they load only when a pattern is chosen;
  - `Character.shader` has `_PatternMap` / `_PatternSelect`, sampled under a uniform condition, so plain kits skip the sample;
  - the squad kit copies get the mask of their own body;
  - the designer's pattern row is on.
- **Checked in Play Mode** on a copy of the user's save, with screenshots: stripes in navy / white (`Captures/art022_stripes.png`) and pinstripes in red / white (`art022_pinstripes.png`) on the preview figure, with no visible ASTC smear at preview size. Plain clears the mask again; 0 console errors.
- **Not checked:** the phone, and patterns on squad players on court seen at game distance (the only squad player in the hall during the test was in street clothes).

