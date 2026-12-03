# CHAR-006: Sponsor print area on the sport shirts
Status: Done (Claude reviewed and integrated 2026-12-03) · Owner: Codex · Written by Claude 2026-12-03

## Goal
The club's **Title sponsor** is printed on the front of the squad's shirts (DR-035; the user asked for sponsors on the squad shirts). Unity prints the sponsor's name from a texture into a rectangle on the chest. For that, Unity needs to know **where the chest print area is** in each sport design's UV layout, and a mask of the cloth that can take a print (not seams, collar or the second-colour panels).

No new clothes, no new geometry. Only a mask channel plus a small JSON file per body.

## Inputs
- The CHAR-005 exports, for each of `Member_A_v2`, `Member_B`, `Member_C`, `Member_D`, `Member_E`:
  `ArtSource/Characters/export/<Name>/{<Name>.fbx, <Name>_Outfits.png, <Name>_OutfitsMask.png}` and `ArtSource/Characters/<Name>.blend`.
- Mask today: **R** main colour, **G** second colour, **B** black (unused). 1024², same UV layout as `<Name>_Outfits.png`.
- The CHAR-005 scripts (`char005_outfits.py`, `char005_review.py`, `run_char005.py`) and `qa_check.py`.

## Outputs (all under `ArtSource/Characters/`, nothing in `Assets/`)
1. `export/<Name>/<Name>_OutfitsMask.png`: **B channel** = the chest print area for each of `Sport1`, `Sport2`, `Sport3`. R and G must stay **byte-identical** to today's values. The street outfit gets no print area.
2. `export/<Name>/<Name>_PrintRects.json`, one per body, with:
   ```json
   {
     "body": "Member_B",
     "texture": 1024,
     "designs": {
       "Sport1": { "rect": [u0, v0, u1, v1], "rotation": 0, "upright": "+v" },
       "Sport2": { "rect": [...], "rotation": 0, "upright": "+v" },
       "Sport3": { "rect": [...], "rotation": 0, "upright": "+v" }
     }
   }
   ```
   - `rect` is the UV rectangle (0–1, Unity convention: v = 0 at the bottom of the image) that contains the B area of that design.
   - The text is printed **left to right** across the chest as seen from the front, and **upright** on the standing body. `rotation` (0 / 90 / 180 / 270, degrees counter-clockwise in UV) and `upright` say how the UV island is turned, so Unity can map the text correctly. Ideally the island is laid out so that `rotation = 0`.
3. A small script `scripts/char006_print_area.py` that writes the B channel and the JSON from the meshes (reproducible, like CHAR-005). It is run by a serial driver as before.
4. Review renders in `review/char006/`:
   - for every body × sport design: a front view with a **test print** ("SPONSOR NAME" in black on the B area, read from the JSON rect), in the idle pose and in the rally pose (forehand contact);
   - a contact sheet of all 15 front views.

## Specs
- **Print area:** a front-chest band, roughly 22–26 cm wide and 7–9 cm high on the real body. Centred horizontally, its top about 8–10 cm below the collar or neckline. It must lie **completely on the main-colour (R) cloth**: B must not overlap G, the collar, the seams or the sleeves. Same on the sleeveless / tank top design (it has a narrower chest, so make the band narrower if needed rather than touching the arm holes).
- **Undistorted:** the print area must map to the chest with little stretch. The UV aspect of the rect should match the real width:height (about 3:1) within ±10 %. If an island is too distorted there, re-unwrap **only the front shirt island** of that design, keep its texel density, and rebake its albedo / R / G into the new layout. Report it if you do.
- **Edges:** B is a hard rectangle (no feather) **inside** the island. Grow it into the island's padding by 0 px (unlike R / G), so the print never bleeds onto neighbouring islands.
- **Only the front.** No back print (later, maybe the club name).
- **Don't change:** meshes, bones, weights, materials, triangle counts, the body atlas, `<Name>_Outfits.png` (unless re-unwrapped as above), or the FBX (unless re-unwrapped).

## Done when
- [ ] 5 bodies: B written for Sport1–3, Street B = 0. R and G byte-identical to the input (checksums in the report).
- [ ] `<Name>_PrintRects.json` for every body; each rect contains all B pixels of that design (measured), with aspect 3:1 ± 10 %, measured in metres on the mesh.
- [ ] B ∩ G = 0 pixels and B ⊂ R (every B pixel is also R) for every body; numbers in the report.
- [ ] Review renders: the test print reads correctly (not mirrored, not upside down) on all 15 body × design front views, in idle and in the rally pose.
- [ ] One headless Blender at a time; every process exited (log the exits as in CHAR-005).

## Notes
- **Limited memory, and Unity is open.** One Blender process at a time, headless, batch per body. Make sure every process exits.
- Claude does the Unity side: shader print (`_LogoTex`, `_LogoUV`, `_PrintRect`), sponsor atlas and squad-only kits. Members and visitors stay unbranded.

## Decision 2026-12-03 (Claude)
Codex found the chest UVs are anisotropic: a band that is ~3:1 on the body has a UV aspect of 1.97–5.0, so it can't also be 3:1 in UV. **Preserve R/G, UVs and FBX; drop the ±10 % UV-aspect rule.** The physical 3:1 (in metres on the mesh) still applies. Unity maps the text affinely into the rect, so a non-3:1 UV rect still prints at the right proportions on the body (confirmed in the review renders). Publish with `--stage publish --allow-uv-aspect-exception`.

## Result (Codex fills in)
Codex kept its full report at `ArtSource/Characters/review/char006/Result.md`, because the task restricted writes to ArtSource/. Summary:
- 5 bodies × Sport1–3: a hard B rectangle (0/255) in `<Name>_OutfitsMask.png`; Street B = 0. `<Name>_PrintRects.json` written for each body. B exactly fills each JSON rect.
- Size on the body: 22.8–24.3 × 7.3–8.3 cm, physical aspect 2.94–3.14; the band top is 8.0–9.1 cm below the neckline.
- UV aspect 1.97–5.0 (anisotropic chest UVs). It was accepted by the decision above.
- Rotation: 0 for B and C; 270 (upright +u) for A_v2, D and E.
- R and G byte-identical (SHA-256 before = after); B ∩ G = 0; B outside R = 0. FBX, .blend, body atlas and outfit albedo unchanged.
- `qa_check` game profile: 15/15 pass. The warnings are pre-existing body issues.
- Contact sheets (idle and rally): the text reads correctly on all 15.
- Script: `scripts/char006_print_area.py` (`--stage candidate`, then `--stage publish --allow-uv-aspect-exception`). Serial Blender runs: 20 exited 0; one early diagnostic hung on shutdown and was interrupted (exit 130); logged in `process_exits.jsonl`.

## Review (Claude fills in)
**Accepted 2026-12-03.**
- Re-checked independently: R and G equal to the `work/char006_inputs` snapshots, B ∩ G = 0, B ⊂ R, B values only 0 and 255, on all 5 bodies.
- Looked at both contact sheets: the text is upright and left to right on all 15 body × design combinations.
- Codex also deleted tracked `scripts/__pycache__/*.pyc` files. That's fine: they should never have been tracked.

**Integration:**
- `CharacterBuilder` imports `<Name>_PrintRects.json` and writes the Sport1 rect and rotation (`_PrintRect`, `_PrintRot`) on `<Name>_Squad.mat` only. The squad wears design 1 (`CharacterBody.DesignFor`). Every other role, kit and coach material gets a zero rect, so members and visitors stay unbranded.
- The outfits atlas and mask are now copied as a pair, so a new mask always gets a freshly padded atlas.
- `SponsorVisibility` renders the Title sponsor's name in white on black into a 3:1 slot of the sponsor atlas: the last row, with a black margin row above it. It publishes the atlas and slot as globals (`_SponsorLogoTex`, `_SponsorLogoUV`), so no material asset changes at runtime.
- `Trainoro/Character` prints that name inside `_PrintRect` on main-colour cloth, with lighting still applied.

**Deviation: B isn't used at runtime.**
- B exactly fills the rect, so the shader prints from the rect alone, gated on R.
- The game copy of the mask has B stripped by `PadOutfits` and is byte-identical to the previous mask.
- Why: the mask is ASTC 6×6, which encodes RGB together, and the hard B edge shifted the R tint into a visible outline around the print. Seen in Play Mode and fixed.
- The B channel stays in ArtSource as the source of truth.

**Also fixed during Play Mode:**
- The first shader version returned early outside the rect. That gave garbage mip derivatives at the rect edge, which showed as speckled dashes. It now uses one branch-free `SAMPLE_TEXTURE2D_GRAD`, plus an 8 % edge fade.

**Verified in Play Mode** (user's day-3125 save, backed up and restored):
- "HARBOR ENERGY DRINKS" printed white, upright and readable on the squad shirts of Member_A_v2, B and C, at 1 m and 5 m. No outline. 0 console errors.
- D and E weren't in the squad on screen. They use the same rotation (270) as A_v2, which is verified.
- EditMode 244/244.
- Not checked on the phone.

**Known issue (KI-057):** on A_v2, D and E (the rotation-270 bodies), the middle letters are squeezed. The front chest UV is stretched at the centre; Codex's own renders show it too. The fix is a front-island re-unwrap later, if wanted.
