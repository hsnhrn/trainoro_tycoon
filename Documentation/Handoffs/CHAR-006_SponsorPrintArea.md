# CHAR-006: Sponsor print area on the sport shirts
Status: Ready · Owner: Codex · Written by Claude 2026-12-03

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

## Result (Codex fills in)

## Review (Claude fills in)
