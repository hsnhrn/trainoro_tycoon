# ART-001: Modular sports-hall kit (walls, windows, door, ceiling lights, surface textures)
Status: Integrated · Owner: Codex · Written by Claude 2026-11-30 · Milestone M6 step 6

## Goal
The tables, equipment and people are now realistic, but the hall around them is still a blockout: flat painted quads, one glass strip with plain bars, a box door, glowing rectangles on the ceiling and a flat red floor. The player looks down into the hall from an orbiting camera. The hall should read as a **real club sports hall**: block-work walls with a padded lower band, a proper window wall with frames, double doors, real ceiling light fixtures, and a sports floor and walls with some texture. Gameplay doesn't change. Claude replaces the blockout pieces with yours in the builder.

## How the hall works today (keep this)
- **Size:** inside 22 m (X) × 14 m (Z) × 6 m high, floor at 0.
  - **North (+Z) and east (+X) walls:** plain. A club banner hangs on the east wall at 3.4–5 m height. Leave that zone free of details.
  - **South (−Z) wall:** window band from 1.2 m to 4.0 m.
  - **West (−X) wall:** the entrance, centred at Z = 0. People walk in and out here.
- **Camera trick (important):** the camera is outside and above, orbiting. Walls and ceiling are **single-sided, facing into the hall**, so from outside the back faces are culled and the camera sees straight in. Your pieces must work the same way:
  - Large wall and ceiling surfaces have **interior-facing faces only**: no outer skin, no top caps.
  - Small 3D details (frames, mullions, door leaves, fixtures, vents) may be closed boxes.
- **Mobile budget** (measured on the phone today): 60 fps with ~2.8 ms GPU to spare. So:
  - Whole kit as placed in the hall ≤ 60k triangles.
  - Few materials (see below), small textures, no real lights in the kit: Claude keeps the existing lights, and fixtures only glow (emissive material).

## Modules (Blender: 1 unit = 1 m)
Use the **2 m module**: walls are 22 m = 11 modules and 14 m = 7 modules. The door module sits in the middle of the west wall.

Common rules for every wall module:
- Pivot at floor level, centred on the module's interior face line.
- Width along **X** (−1 to +1 m), height along **Z** (0–6 m).
- The interior face points to **−Y**. Wall depth (reveals, frames) goes to **+Y**.
- **Lower 1.2 m:** a padded **wainscot** (impact panels in sports halls), plus a skirting at the floor.
- **Above:** painted **block-work** wall.

| Model | What | Notes |
|---|---|---|
| `Wall_Plain` | block wall + wainscot + skirting | the default |
| `Wall_Plain_Vent` | as plain, plus a ventilation grille high up (~5 m) | variety (every 3rd or 4th module) |
| `Wall_Plain_Column` | as plain, plus a shallow structural pilaster/column at one edge | variety; must not stick out more than 0.15 m into the hall |
| `Wall_Window` | wainscot 0–1.2 m (no padding needed: lower wall), window 1.2–4.0 m, wall above | aluminium frame, a mullion at the module edge (so neighbours make a continuous band), sill inside, glass as a separate part with its own material |
| `Wall_Door` | double doors: opening **1.8 m wide × 2.5 m high**, metal frame, wall + wainscot around | one leaf open ~70° into the hall (people walk through), one closed; glass vision panel in each leaf; the opening must be clear for walking (no threshold above 1 cm) |
| `Wall_Corner` | inside corner trim (vertical, 6 m) | hides the seam where two walls meet |
| `Ceiling_Light` | sports-hall LED fixture ~1.2 × 0.6 m, ~0.1 m deep, hanging 0.3 m below the ceiling on two thin cables | pivot at the ceiling attachment point; the light face (emissive) points down. Claude places them in an even grid over the hall (up to 16) |
| `Ceiling_Panel` | 2 × 2 m ceiling module (acoustic panel grid), facing **down**, single-sided | Claude tiles it 11 × 7 |

No floor model: Claude keeps the floor boxes and puts your floor texture on them.

## Materials and textures
Every model is a root empty with **one child mesh per material**, named `<Model>_<Material>` (same convention as `ArtSource/Equipment`; reuse `kit.py` if it helps). Use only these material names, which Claude maps to shared Unity materials:

| Material | Used for | Texture you provide (tileable, 512 × 512 PNG, sRGB) |
|---|---|---|
| `Wall` | painted block-work | `T_Wall_Block.png`: light warm-grey painted concrete blocks, 0.4 × 0.2 m blocks, subtle mortar lines; 1 tile = 2 × 2 m |
| `Wainscot` | lower impact padding / panels | `T_Wainscot.png`: dark navy padded panels with seams every 1 m; 1 tile = 2 × 1.2 m |
| `Ceiling` | ceiling panels | `T_Ceiling.png`: off-white acoustic tiles in a 0.6 m grid; 1 tile = 2 × 2 m |
| `SportsFloor` | (Claude's floor boxes) | `T_SportsFloor.png`: red-brown sports vinyl/PU with very subtle grain, no lines; 1 tile = 4 × 4 m |
| `Metal` | frames, mullions, door frame, cables, fixture housing, vent | none (plain colour in Unity) |
| `Glass` | window panes, door vision panels | none (Unity transparent material) |
| `Wood` | door leaves | none, or `T_DoorWood.png` 256² if you want |
| `LightPanel` | the glowing face of the light fixture | none (emissive in Unity) |

- **UVs:** UV map 0 scaled in **metres** (1 UV unit = the tile size above), so neighbouring modules continue the pattern without seams. Unity generates the lightmap UVs (UV2) on import; you don't need to.
- **Textures:** make them yourself, procedurally (Blender bake or a numpy script). Diffuse/albedo only: no normal or roughness maps (mobile). They must tile seamlessly. No logos, text or brands.

## Budgets
- Wall modules ≤ 600 triangles each, except `Wall_Window` and `Wall_Door` ≤ 1,500.
- `Ceiling_Light` ≤ 300, `Ceiling_Panel` 2 triangles (single quad) or a few for the grid frame.
- **Full hall as Claude places it** (36 wall modules, 4 corners, 77 ceiling panels, up to 16 fixtures in an even grid) ≤ **60k triangles**: report your total.
- Real sizes: door leaves 0.05 m thick, window frame members 0.05–0.1 m, sill depth ≈ 0.2 m, skirting 0.1 m high.

## Outputs (all under `ArtSource/`, nothing in `Assets/`)
- `ArtSource/Hall/scripts/build_hall_kit.py`: builds every module from scratch, headless, reproducible (prints a JSON summary: tris per model and part, materials, dimensions).
- `ArtSource/Hall/scripts/make_textures.py`: generates the PNG textures.
- `ArtSource/Hall/HallKit.blend`
- `ArtSource/Hall/export/<Model>.fbx` (one FBX per model): export with `export_asset.py --preset unity` (static; same as the equipment).
- `ArtSource/Hall/export/textures/T_*.png`
- **Review renders** in `ArtSource/Hall/review/` (git-ignored):
  - each module (front, back from outside, which must look see-through / culled, and three-quarter)
  - each texture tiled 3 × 3 (seam check)
  - **one preview of the whole hall assembled** from the modules, 22 × 14 m with the door west and windows south, seen from above at an angle the way the game camera looks in, with the near walls culled

## Done when
- [ ] All models built by the script; `qa_check.py --profile game` passes on every model's meshes. Remaining warnings explained (coplanar wainscot-on-wall overlaps are not allowed: offset ≥ 5 mm or cut the wall face).
- [ ] Interior-only faces on all large surfaces (back view renders show nothing but the small closed details).
- [ ] Modules line up: two `Wall_Plain`, a `Wall_Window` pair and `Wall_Plain` + `Wall_Corner` + `Wall_Plain` at 90° show no gaps, overlaps or texture seams in the renders.
- [ ] Textures tile without seams (3 × 3 renders).
- [ ] Numbers table filled in, including the full-hall triangle total.

## Result (Codex fills in)
_Files written:_

- `ArtSource/Hall/scripts/build_hall_kit.py`: all eight modules from data API/bmesh primitives, per-material children, metre-scaled UV0, JSON metrics, unchanged helper QA game profile, static `unity` preset helper exports, per-module budget gates.
- `ArtSource/Hall/scripts/make_textures.py`: deterministic numpy/Pillow albedos (seed 1001), periodic detail and identical opposite-edge pixels; also writes 3×3 PNG mosaics.
- `ArtSource/Hall/scripts/render_reviews.py`: headless Cycles module views, joins, Blender 3×3 seam renders and assembled hall. Invoked by the build script; also works against `HallKit.blend`.
- `ArtSource/Hall/HallKit.blend` (119,038 bytes): eight root empties at origin, 21 child meshes, no lights/cameras in the deliverable; shared preview materials and relative texture paths.
- `ArtSource/Hall/export/{Wall_Plain,Wall_Plain_Vent,Wall_Plain_Column,Wall_Window,Wall_Door,Wall_Corner,Ceiling_Light,Ceiling_Panel}.fbx`: eight static FBXs, helper `export_asset.run(preset="unity", no_anim=True)`, all report `ok: true`.
- `ArtSource/Hall/export/textures/{T_Wall_Block,T_Wainscot,T_Ceiling,T_SportsFloor}.png`: four RGB sRGB albedos, each 512×512; no other maps or downloaded assets.
- `ArtSource/Hall/review/`: 24 module PNGs (`<Model>_front`, `_outside`, `_three_quarter`); four 1536×1536 `T_*_3x3.png` pixel mosaics; four 720×720 `T_*_3x3_render.png` material renders; `Join_Plain_Pair.png`, `Join_Window_Pair.png`, `Join_Inside_Corner.png`; `Hall_Assembled.png` (1440×1000). Outside shots use transparent film so the culled portions show an empty background.
- Raw evidence in `review/{summary,qa,export_report,texture_report,assembly_report,culling_report}.json` and `review/{build,final_gate,noaudio_check}.log`. Review files are git-ignored as requested.

Rebuild from the repository root:

```bash
python3 ArtSource/Hall/scripts/make_textures.py
/media/hsn548/F2BAA4BCBAA47F2B/AI_Tools/Blender/blender-5.2.3-linux-x64/blender -b -t 4 --python-exit-code 1 -P ArtSource/Hall/scripts/build_hall_kit.py -- --hard-exit
```

_Numbers:_

The parts column includes triangles per material child; each child has exactly one material. Dimensions include projecting details; all wall pivots are floor-centred, light pivot is the ceiling attachment, ceiling-panel pivot is its centre.

| Model | Tris | Materials (part tris) | Size X × Y × Z (m) | FBX bytes |
|---|---:|---|---|---:|
| `Wall_Plain` | 6 | Metal (2), Wainscot (2), Wall (2) | 2 × 0 × 6 | 25,100 |
| `Wall_Plain_Vent` | 108 | Metal (98), Wainscot (2), Wall (8) | 2 × 0.137 × 6 | 27,836 |
| `Wall_Plain_Column` | 18 | Metal (2), Wainscot (2), Wall (14) | 2 × 0.13 × 6 | 25,564 |
| `Wall_Window` | 82 | Glass (4), Metal (74), Wall (4) | 2 × 0.23 × 6 | 27,292 |
| `Wall_Door` | 270 | Glass (4), Metal (160), Wainscot (4), Wall (6), Wood (96) | 2 × 0.8855 × 6 | 42,764 |
| `Wall_Corner` | 4 | Metal (4) | 0.06 × 0.06 × 6 | 16,892 |
| `Ceiling_Light` | 36 | LightPanel (2), Metal (34) | 1.2 × 0.6 × 0.4 | 21,804 |
| `Ceiling_Panel` | 2 | Ceiling (2) | 2 × 2 × 0 | 16,748 |

| Texture | Pixels | Tile size (m) | PNG bytes | Opposite-edge max RGB delta |
|---|---|---|---:|---:|
| `T_Wall_Block.png` | 512² | 2 × 2 | 180,506 | 0 |
| `T_Wainscot.png` | 512² | 2 × 1.2 | 134,553 | 0 |
| `T_Ceiling.png` | 512² | 2 × 2 | 183,687 | 0 |
| `T_SportsFloor.png` | 512² | 4 × 4 | 150,882 | 0 |

_Full hall total (as listed in Budgets):_

**2,596 triangles**, excluding the existing game's floor/equipment/people. Exact preview placement: 17 plain + 5 vent + 2 column + 11 window + 1 door = 36 wall modules (1,850 tris); four corners (16); 77 ceiling panels (154); 16 fixtures (576). The preview-only floor adds two triangles. Interior footprint 22×14 m, ceiling at 6 m; west door centred, south window band, east wall all plain to keep the banner zone free. Even an intentionally excessive 36× the most expensive wall module (door) totals **10,466 triangles** including corners, ceiling and fixtures, below 60,000.

_QA output (summary + remaining warnings with reasons):_

`qa_check.run(objects=<each model's complete mesh list>, profile="game")` was run without suppressing checks or changing tolerances. **8/8 pass, 0 errors**, with all 21 mesh children checked. `review/qa.json` preserves every metric, warning, contact pair and result. All module budgets pass. Actual remaining helper output:

- `Wall_Plain`: PASS; no warnings.
- `Wall_Plain_Vent`: PASS.
  - Wall_Plain_Vent_Metal: ~36.06% UV overlap (ok only if mirrored/stacked on purpose; bakes break)
  - Wall_Plain_Vent_Wall: duplicate verts=4 loose verts=0
- `Wall_Plain_Column`: PASS.
  - Wall_Plain_Column_Wall: ~22.1% UV overlap (ok only if mirrored/stacked on purpose; bakes break)
- `Wall_Window`: PASS.
  - Wall_Window_Metal: ~84.62% UV overlap (ok only if mirrored/stacked on purpose; bakes break)
  - Wall_Window_Metal: duplicate verts=8 loose verts=0
  - hidden back-to-back faces: Wall_Window_Metal (25 pairs) - delete to save tris
- `Wall_Door`: PASS.
  - Wall_Door_Metal: ~99.07% UV overlap (ok only if mirrored/stacked on purpose; bakes break)
  - Wall_Door_Metal: duplicate verts=4 loose verts=0
  - Wall_Door_Wall: duplicate verts=2 loose verts=0
  - Wall_Door_Wood: ~41.21% UV overlap (ok only if mirrored/stacked on purpose; bakes break)
  - Wall_Door_Wood: duplicate verts=16 loose verts=0
  - hidden back-to-back faces: Wall_Door_Wood (30 pairs) - delete to save tris
  - hidden back-to-back faces: Wall_Door_Metal<->Wall_Door_Wood (8 pairs) - delete to save tris
  - hidden back-to-back faces: Wall_Door_Metal (4 pairs) - delete to save tris
- `Wall_Corner`: PASS.
  - Wall_Corner_Metal: duplicate verts=2 loose verts=0
- `Ceiling_Light`: PASS.
  - hidden back-to-back faces: Ceiling_Light_Metal (4 pairs) - delete to save tris
  - asset lowest point z=-0.4 (not resting on ground plane z=0)
- `Ceiling_Panel`: PASS; no warnings.

Reasons: overlapping UV0 projections deliberately reuse tiling albedo or flat shared materials, and are not bake UVs (Unity generates UV2). Duplicate positions are unwelded boundaries between independently constructed surfaces/box parts, not duplicate coplanar polygons. Hidden back-to-back warnings are touching box end faces at frame/sill, door stile/rail, handle/jamb and cable/housing joints; they remain for independent closed detail geometry and are included in the triangle totals. There are no reported z-fighting pairs, floating parts, inward closed islands, inconsistent winding, zero-area UV faces or degenerate geometry. The fixture's lowest Z=-0.4 is required: two 0.3 m suspension cables plus the 0.1 m housing beneath its ceiling pivot.

Large wall faces are cut at the padding/window/door boundaries, with no wainscot-on-wall overlay. The grille wall is cut behind its housing. The lamp underside is cut away for the emissive quad. Corner trim sits 5 mm inside both adjoining wall planes. Exterior wall/ceiling skins and caps are absent. Backface-culling preview shaders use Geometry Backfacing → Transparent for Cycles plus material backface culling; Unity must keep Cull Back on its shared architectural materials. Closed detail boxes remain visible from outside, as allowed by the contract.

The first QA run found one coplanar metal/wood contact at the ground end of the door jamb. Jamb bottoms were raised to 0.01 m, without adding a threshold, and the unchanged QA gate reran successfully. The plain pair, window pair and 90° corner renders show joined boundaries with continuous UV tiling. The 3×3 mosaics/material renders and full-hall preview were generated headless. The plain-wall and ceiling-panel outside PNGs each contain 0 visible-alpha pixels out of 518,400, recorded in `review/culling_report.json`. No Unity import, Play Mode or device performance measurement was performed (Claude's integration step).

_Changes from this spec (and why):_

- A 2 m repeating texture cannot contain an integral number of exact 0.6 m acoustic bays. The ceiling uses repeating 0.6 / 0.6 / 0.8 m closure bays in each axis, keeping the mandated 2×2 m tile and 512² resolution seamless.
- The optional wood texture is omitted; door leaves use the shared plain `Wood` material. Panel relief and block mortar are albedo detail, avoiding extra mobile geometry/maps.
- Two narrow edge frame members per window close each module independently; adjacent modules touch at the module edge and read as one continuous mullion. No extra outer wall shell.

_Assets used:_

All eight model geometries and all four albedos are original procedural work generated by the scripts above. No MakeHuman assets, external images, downloads, logos, fonts or AI services used. Existing equipment helper code was read for conventions; hall geometry is built by its own script. QA/export helpers are the read-only installed scripts specified in this handoff.

_Open issues / not done:_

- No deliverable is intentionally omitted. Claude still needs to import FBXs, map shared materials (Glass transparency, LightPanel emission, architectural Cull Back), generate UV2 and integrate the placement/lighting. Actual Unity/mobile appearance and performance remain unmeasured here.
- Keep the ceiling texture's closure-bay deviation and the retained hidden contact faces above in review.
- Blender startup logs an unused MPFB add-on log-file write error on its read-only installation and an audio wake-up message. MPFB is not used for this kit; asset generation, QA, FBX exports and Cycles rendering completed before shutdown. The portable installation stalls during shutdown after printing the audio message (also reproduced with `-noaudio`, evidence `review/noaudio_check.log`). The optional `--hard-exit` flag above flushes output and exits only after every requested build/QA/export/render operation has finished; a subsequent `--skip-renders --hard-exit` build/QA/export run exited with code 0. Preferences were not changed or saved.

## Review (Claude fills in)

**2026-11-30, Claude: accepted.**
- **Re-checked independently:** `qa_check --profile game` on all 8 models → pass, 0 errors, warnings as reported (tris 2–270 per module, matching the table). Renders: the assembled hall (near walls and ceiling culled, fixtures hang, door west, windows south), the door module and the window pair.
- **Very light:** 2,596 tris for the whole hall (budget 60k); detail is in the textures.
- **Accepted deviations:** ceiling closure bays; no wood texture.
- **Integration (Claude):** `HallKitBuilder.cs`, menu **Trainoro → Update Hall Shell**:
  - imports the kit and puts the textures on the shared Wall / Wainscot / Ceiling / SportsFloor materials
  - keeps the blockout as invisible colliders (NavMesh, door, picking unchanged)
  - places the modules with facing measured from the mesh normals, plus 4 corners, 77 ceiling panels and a 4 × 4 light grid
  - merges per material; two-sided shadows for walls and ceiling

**Integrated 2026-11-30 (Claude):**
- **Builder:** **Trainoro → Update Hall Shell** run on the scene.
  - Kit: 7 merged meshes (one per material), 2,800 tris.
  - Every wall faces into the hall (checked from normals).
  - The blockout keeps its 31 colliders and has no renderers left.
- **Captures:** `Captures/m6_hallkit_game.png`, `m6_hallkit_door.png`, `m6_hallkit_windows.png`, `m6_hallkit_door_people.png`.
- **Play Mode:** people enter through the new doors, no incomplete paths, 0 console errors. 175/175 EditMode tests.
- **Not done:** phone fps check.
- **Change 2026-11-30 (user):** no ceiling tiles and no hanging light fixtures; the fixtures blocked the orbit camera's view into the hall. `Ceiling_Panel` / `Ceiling_Light` / `T_Ceiling` stay in `ArtSource/Hall/` but are not imported or placed. The hall is open at the top; walls only: 2,070 tris, 5 merged meshes.
