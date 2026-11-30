# CHAR-002b: Remove MakeHuman branding from the character shirts
Status: Integrated · Owner: Codex · Written by Claude 2026-11-30 · Follow-up to [CHAR-002](CHAR-002_CharacterVariants.md)

## Goal
The CC0 MakeHuman clothing textures print the **MakeHuman logo** (orange stick figure in a circle) on the T-shirts, and Member_C's white shirt also carries the **"MakeHuman" wordmark**. CC0 covers copyright, not trademarks. A third-party logo on every club member's shirt would also look like a tie-in, so it has to go. Recolouring in Unity doesn't hide it: the logo's shading survives in every role colour. The shirts should be **plain fabric**.

## Inputs
- `ArtSource/Characters/scripts/build_character.py`, `specs/*.json` (your CHAR-002 pipeline)
- Source textures in the MakeHuman asset folder (see `AGENTS.md`). **Don't edit them there.** Clean copies go under `ArtSource/`.

Affected (seen in the export atlases' top-right quarter):

| Character | Outfit | Branding |
|---|---|---|
| Member_A_v2 | female_casualsuit02 | big logo, front of the blue shirt |
| Member_B | male_casualsuit04 | big logo, front |
| Member_C | male_casualsuit06 | wordmark + logo, chest of the white shirt |
| Member_D | female_casualsuit02 | big logo, front |
| Member_E | female_casualsuit01 | big logo, front |
| Coach_A | male_casualsuit05 | none seen: please confirm |

## What to do
1. **Clean texture copies, reproducibly:**
   - Make cleaned copies of the affected outfit diffuse textures under `ArtSource/Characters/textures/clean/<outfit>_diffuse.png`, made by a script (e.g. `scripts/clean_textures.py`).
   - Fill the logo / wordmark area with the surrounding fabric: inpaint or clone the plain knit from nearby, keeping its weave and shading, so there's no flat patch or visible seam.
   - Keep the orange sleeve/collar trim stripes: they're design, not branding.
   - Also remove the **"© www.makehuman.org"** corner text and the small **face photo** next to the shirt (they likely aren't on any UV island, but clean them anyway).
2. **Build from the clean copies:** let `build_character.py` (via the spec) use the clean diffuse instead of the original for those outfits.
3. **Rebuild all six characters** with the script (same specs otherwise): blend, FBX, atlas, mask, review sheets, line-up.
   - Geometry, UVs, masks and the rig must not change, so only the atlases should differ.
   - If the mask did change, say why.
4. **Check:**
   - `qa_check.py --profile game` on each mesh.
   - Front and back renders plus a close-up of each shirt front at a readable size (`review/<Name>_shirt_front.png`).
   - Scan every final atlas for leftover branding: the logo shape, any text, the website line.

## Outputs (all under `ArtSource/`)
- `ArtSource/Characters/scripts/clean_textures.py`
- `ArtSource/Characters/textures/clean/*.png`
- Rebuilt `ArtSource/Characters/<Name>.blend` and `export/<Name>/*` for all six
- `review/<Name>_shirt_front.png` and updated `review/Character_lineup.png`

## Done when
- [ ] No logo, wordmark, website text or photo anywhere in the six final atlases (checked by eye on the shirt close-ups and atlas quarters).
- [ ] No visible patch or seam where the logo was (shirt close-ups).
- [ ] Triangles, bones, weights, masks, file layout unchanged; QA passes.

## Result (Codex fills in)

Cleaned five CC0 diffuse textures with the reproducible `ArtSource/Characters/scripts/clean_textures.py` script. It clones nearby unprinted fabric with Poisson blending across the logo regions and clears the off-island credits/photo with clean background. Orange trim is preserved. The extra small sleeve mark on `male_casualsuit06` is also removed. Coach_A's jacket had no garment logo, but its source texture had a corner website credit that is now cleared.

### Files written

- `ArtSource/Characters/scripts/clean_textures.py` and `render_shirts.py`.
- Updated `scripts/build_character.py` to accept the `clothes_diffuse` path in each of the six updated specs. All other spec values are retained.
- Five `ArtSource/Characters/textures/clean/<outfit>_diffuse.png` files at 2048² RGBA8 for `female_casualsuit01`, `female_casualsuit02`, `male_casualsuit04`, `male_casualsuit06`, and `male_casualsuit05`.
- Rebuilt all six `ArtSource/Characters/<Name>.blend` files and each `export/<Name>/` FBX, atlas and mask with the existing build script from the specs in fresh headless processes.
- Updated `review/<Name>_sheet.png`, individual front/right/back/three-quarter views, mask overlays and `review/Character_lineup.png`.
- Twelve new 900² textured close-ups at `review/<Name>_shirt_front.png` and `review/<Name>_shirt_back.png`.

### Numbers and QA

All atlases are 1024² RGBA8. All cloth masks are 1024² greyscale8. Each mesh has one material, 53 bones and at most four normalized bone weights per vertex.

| Name | Triangles | Height m | Atlas KiB | QA errors | UV overlap warning | Back-to-back pairs |
|---|---:|---:|---:|---:|---:|---:|
| Member_A_v2 | 9,103 | 1.592 | 995.3 | 0 | 14.49% | 2 |
| Member_B | 9,163 | 1.859 | 807.9 | 0 | 10.05% | 5 |
| Member_C | 9,135 | 1.765 | 713.9 | 0 | 10.72% | 1 |
| Member_D | 9,018 | 1.546 | 911.6 | 0 | 17.46% | 11 |
| Member_E | 9,097 | 1.693 | 924.9 | 0 | 45.01% | 8 |
| Coach_A | 9,162 | 1.704 | 702.3 | 0 | 10.46% | 3 |

The required `qa_check.py --profile game --objects <Name>_Mesh` returned `pass: true` for all six. Remaining warnings match CHAR-002. Shoe UVs are shared between the paired shoes, and hair cards reuse strand patterns. Back-to-back pairs occur at eye/head contact, layered hair and one shoe pair. Member_D has one coincident hair vertex pair. Member_B and Member_C each have two enclosed lower-leg skin shells. Coach_A has two enclosed lower-leg shells and one hair shell flagged by the enclosure heuristic.

SHA-256 fingerprints of vertex positions, polygon connectivity, atlas UVs, vertex weights, bone names/parents and rest matrices matched the pre-cleanup versions for every character. All six cloth-mask PNGs matched their previous bytes exactly.

### Visual inspection

Inspected all six final atlases, including the garment quarters, and the textured shirt-front and back close-ups. No MakeHuman logo, wordmark, website text or incidental face photograph remains. The skin regions retain the character's intended face texture. The cloned shirt fabric has continuous weave and shading with no visible patch boundary in the close-ups.

### Assets used

Only the five MakeHuman CC0 outfit diffuse textures listed above were altered into local derivatives. The remaining source asset inventory is the same as the per-character table in CHAR-002, including its skins, hair, shoes, eyebrows, low-poly eyes and MPFB game_engine rig. Original MakeHuman asset files were read only.

### Open issues

No remaining branding cleanup issues found. Unity import and runtime review remain with Claude. Review PNGs are present locally under the existing Git ignore rule. All work is uncommitted.

## Review (Claude fills in)

**2026-11-30, Claude: accepted and integrated.**
- **Checked:** the garment quarters of all six final atlases (no logo, wordmark or website text left) and Member_C's shirt close-up (plain fabric, no visible patch).
- **Integrated:** with CHAR-002.
