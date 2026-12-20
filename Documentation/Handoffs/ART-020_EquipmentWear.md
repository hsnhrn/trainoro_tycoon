# ART-020: Worn looks for equipment (scuffs, scratches, worn nets)
Status: Integrated 2026-12-20

## Goal
SYS-003 makes equipment age. Tables, machines and furniture wear down with use, and old items can't be fully repaired. A table's net also wears through and must be replaced. At the moment, worn equipment only fades towards a dusty grey (`WearLook`, ART-003 / KI-037). The player should be able to **see** what needs fixing: scuffs and scratches on worn items, more on very worn ones, and a frayed, sagging net on a table whose net is nearly gone.

Claude puts these textures on the existing materials. Worn variants are made once per material and shared, so batching on mobile is unchanged. Codex only makes the textures, plus net UVs if needed.

## Inputs
- How worn variants are made now: `Assets/Trainoro/Scripts/Runtime/Facilities/WearLook.cs` (read only):
  - stage 0 is fine;
  - stage 1 is below 60 % condition;
  - stage 2 is below 30 %.
- Table models: `ArtSource/Equipment/Tables.blend` (Club, Training, Competition, Mini) and the ART-015 tournament table under `ArtSource/TournamentTable/`. Each net has its own material slot called `Net`. In Unity it is a plain dark colour with no texture (`Assets/Trainoro/Materials/Net.mat`).
- Material slot names used in the game: `TableTop`, `White` (lines), `Metal`, `Rubber`, `Net`, `Wood`, `LoungeFabric`, `Screen`, `Barrier`. Machines (ART-010) and furniture (ART-007) use their own textures.
- Rules: `AGENTS.md`. Own work or CC0 only. No downloads, no AI generators, no paid assets.

## Outputs (exact paths, all under ArtSource/)
1. **Tileable wear detail maps** (`ArtSource/Equipment/WearTextures/`):
   - `wear_detail_light.png`: stage 1. A few scuffs and fine scratches, light dust in corners. 512 × 512, sRGB, RGB.
   - `wear_detail_heavy.png`: stage 2. Many scuffs, scratches, rubbed edges, chips, grime. 512 × 512, sRGB, RGB.
   - `wear_detail_normal.png`: a matching subtle scratch normal map. 512 × 512, linear, OpenGL (Y+) convention, tileable.
   - All three use the URP **detail albedo ×2** convention: mid-grey `#808080` = no change, darker = darker. Keep it neutral grey with no colour tint, so it works on blue table tops, white lines, metal and fabric alike. Average luminance should be close to 128, slightly darker for heavy.
2. **Net textures** (`ArtSource/Equipment/NetTextures/`):
   - `net_new.png`: a clean square mesh with a white top tape. RGBA with alpha for the holes, for alpha clip. About 1024 × 128, tileable along the width.
   - `net_worn.png`: the same layout, but frayed: 3–6 broken strands, a few small holes, a sagging middle (the mesh line dips), and a greyer, dirtier tape.
   - Both must fit the net's UVs in `Tables.blend`.
     - First check the UVs of the `Net` faces. If they already run 0–1 across the net, author the textures to them.
     - If they don't, unwrap **only** the `Net` faces to 0–1, with U along the net's length and V up. Change no geometry and nothing else.
     - Then re-export the 4 table FBXs and the tournament table FBX to their usual `export/` paths with the same names, scale, pivots and material slots.
3. **Review** (`ArtSource/Equipment/WearTextures/review/`):
   - `wear_sheet.png`: the three detail maps tiled 2 × 2. Show them over a blue table-top colour (`#103A7A`), a light grey metal (`#B8BCC2`) and a dark fabric (`#2A2E36`), at stage 1 and 2 side by side.
   - `net_sheet.png`: both nets on a Club table render, front view and 30° view, over the hall floor colour.
   - `checks.json`: for each file give the size, colour space, average luminance, whether it tiles (edge difference), and whether it has alpha. For the nets, also say whether the table FBXs were re-exported and which UVs were changed.

## Specs and budgets
- Mobile: 512² for the detail maps and at most 1024 × 128 for the nets. PNG, no 16-bit.
- The detail maps must tile seamlessly: no visible seam at 2 × 2.
- Keep the patterns irregular, with no obvious repeats inside one tile.
- Scratches should run in a few directions, the way bats and shoes scuff a real table.
- The wear must read at hall-camera distance (8–20 m) without looking like noise up close (1.5 m in walk mode).
  - Light should be clearly visible but subtle.
  - Heavy should look obviously old.
- Nets need clean alpha, either 0 or 255, for alpha clip without sorting.
- No text, logos or brand marks.

## Done when
- All 5 PNGs exist at the listed sizes and paths, and `checks.json` is written.
- The 2 × 2 tiles in `wear_sheet.png` show no seams. Light and heavy are clearly different steps.
- `net_sheet.png` shows both nets fitting the Club table's net, with no stretching. The worn one is readable as worn at a glance.
- If the table FBXs were re-exported, only the net UVs changed, and that is noted in Result.

## Result (Codex fills in)

- Detail maps in `ArtSource/Equipment/WearTextures/`: `wear_detail_light.png`, `wear_detail_heavy.png` and `wear_detail_normal.png`.
- Alpha-clip nets in `ArtSource/Equipment/NetTextures/`: `net_new.png` and `net_worn.png`.
- Review in `ArtSource/Equipment/WearTextures/review/`: [wear_sheet.png](../../ArtSource/Equipment/WearTextures/review/wear_sheet.png), [net_sheet.png](../../ArtSource/Equipment/WearTextures/review/net_sheet.png), [checks.json](../../ArtSource/Equipment/WearTextures/review/checks.json).
- Updated `ArtSource/Equipment/Tables.blend` and `ArtSource/TournamentTable/TournamentTable.blend`. The four stock FBXs are in `ArtSource/Equipment/export/` and `Table_Tournament.fbx` is in `ArtSource/TournamentTable/export/`.
- Rebuild with `python3 ArtSource/Equipment/scripts/build_equipment_wear.py --blender /path/to/blender`. The entry point calls `equipment_wear_blender.py` for the model exports, QA and renders. Python dependencies are NumPy, SciPy and Pillow.

| PNG | Pixels | Encoding | Mean Y, 8-bit values | Bytes |
| --- | --- | --- | ---: | ---: |
| `wear_detail_light.png` | 512 × 512 | sRGB RGB | 128.065 | 65,702 |
| `wear_detail_heavy.png` | 512 × 512 | sRGB RGB | 126.606 | 107,204 |
| `wear_detail_normal.png` | 512 × 512 | Linear RGB, OpenGL Y+ | 137.024 | 44,073 |
| `net_new.png` | 1024 × 128 | sRGB RGBA, binary alpha | 87.789 opaque | 83,222 |
| `net_worn.png` | 1024 × 128 | sRGB RGBA, binary alpha | 78.207 opaque | 93,164 |
| `wear_sheet.png` | 976 × 1900 | sRGB RGB | 78.665 | 289,560 |
| `net_sheet.png` | 1688 × 1024 | sRGB RGB | 90.768 | 807,837 |

| FBX | Triangles | Material slots | Bounds X × Y × Z (m) | Bytes |
| --- | ---: | ---: | --- | ---: |
| `Table_Club.fbx` | 444 | 5 | 2.740 × 1.852 × 0.9265 | 46,748 |
| `Table_Training.fbx` | 1,212 | 5 | 2.740 × 1.852 × 0.9265 | 74,444 |
| `Table_Competition.fbx` | 468 | 5 | 2.740 × 1.852 × 0.9265 | 47,788 |
| `Table_Mini.fbx` | 444 | 5 | 1.800 × 1.227 × 0.9265 | 46,316 |
| `Table_Tournament.fbx` | 1,048 | 6 | 2.740 × 1.8555 × 0.9265 | 81,436 |

**Texture QA.** All five textures are 8 bits per channel. The three 2 × 2 wear previews show continuous repeats. Mean absolute wrap-edge error by U/V is 0.320/0.225 for light, 0.889/0.990 for heavy and at most 0.180/0.223 per channel for the normal, on a 0–255 scale. Net U edges have zero alpha difference and mean RGB differences of 3.516 (new) and 3.594 (worn) per channel. The nets use only alpha 0/255, with 45.38% and 41.66% opaque coverage. The worn design has five cut yarns, three snags and a nominal centre dip of 19 texels (22.34 mm on the Club net). The review shows it on the Club table from front and 30° azimuth views over the ART-001 sports floor.

A clean rebuild from the original assets reproduced all five texture PNGs byte-for-byte and repeated all five FBX round-trip checks.

**Mesh QA.** The original nets used metre-based UVs. Updated 24 loops per table in the active `Float2` layer. The two broad faces share a 0–1 unwrap, with U along local +Y and V along +Z. The four narrow faces sample the transparent bottom gutter. The saved Blender files passed before/after checks for geometry, transforms, material assignments and non-net UVs. Every re-imported FBX matched its prior triangle geometry, transforms, hierarchy, material slots and non-net UVs, and passed the new net UV projection check. All roots remain at (0, 0, 0) m.

The Blender game profile passed on all five nets with UV checks enabled. It reported the intentional UV overlap and the net's height above the floor (0.762 m). Full-table QA with UV checks disabled reproduced the exact existing results. Club and Mini each flag four detached rubber-foot islands. Existing warnings cover metal/rubber n-gons, Training and Competition back-to-back faces and Training enclosed rubber parts. Geometry changes were outside this handoff.

**Source assets.** Original procedural textures. Review reused the ART-002 Club table from `ArtSource/Equipment/Tables.blend` and the ART-001 floor texture `ArtSource/Hall/export/textures/T_SportsFloor.png`. The UV pass reused the four ART-002 table models and the ART-015 `TournamentTable.blend`. The review labels use original stroke lettering. No downloaded, paid or AI-generated assets.

**Unity integration.** The six straight tape faces are part of the existing `White` mesh. The review masks them in memory so the texture tape is visible. The exported models still carry those faces. Claude needs to mask the legacy tape when enabling the textured tape, and use alpha clip (review cutoff 0.5), backface culling and Clamp V for `Net`. The detail albedo PNGs carry sRGB metadata, and the project's linear URP shader doubles the sample. Import these two multiplier maps with Unity's sRGB sampling disabled so code value `#808080` samples near 0.5. Import the scratch map as a Y+ normal map. Unity import, phone rendering and in-game visibility at 8–20 m remain unverified.

## Review (Claude fills in)
**Accepted 2026-12-20.** The review sheets look right:
- light and heavy wear are clearly different steps, and the 2 × 2 tiles are seamless;
- the frayed net reads as worn (holes, broken strands, dip), and both nets fit the Club table.

The FBX re-exports only changed the net UVs. In Unity the hall tables' baked net meshes now run 0–1.

**Integration:**
- **Files:** the textures are in `Assets/Trainoro/Resources/Wear/`.
  - Detail maps: sRGB off, repeat. Scratch map: normal map. Nets: sRGB, wrap U repeat / V clamp.
  - The 4 table FBXs were copied to `Art/Models/Equipment`, and the baked meshes rebuilt with "Update Equipment".
  - The tournament table FBX was copied with "Build Room Kit". Its unrelated churn (room glass / wall blend values, trophy cabinet ids, non-table icons) was reverted.
- **Net material:** `Net.mat` is now cutout (alpha clip 0.5, back faces culled) with `net_new`.
- **`WearLook`:**
  - worn variants get the scuffs as URP *scaled* detail (`_DETAIL_SCALED`, light 3, heavy 3.5);
  - at the maps' own ×2 strength, the scuffs couldn't be seen at the hall camera;
  - `_DETAIL_MULX2` ignores the scale.
- **Net stages:** a table's net follows its net stage (`WearLook.NetStage`): new, frayed below 35 % (`net_worn`), or invisible when worn through (alpha 0).
- **Phone build:** two keep-materials (`Resources/Wear/WearDetailKeep*.mat`) keep the detail shader variant in the build.

**Checked in Play Mode** (user's save copy, clock paused):
- heavy wear is clearly old: `Captures/art020_scaled_heavy.png`;
- light wear is subtle: `Captures/art020_scaled_light.png`;
- frayed net: `Captures/art020_frayed_net.png`;
- no net: only the posts and the white tape stay, because the tape is part of the `White` mesh (`Captures/art020_no_net.png`).

**Not done:**
- the legacy white tape is still drawn over the texture's tape (as Codex noted);
- not seen: the tournament table's net in a tournament hall, room furniture wear (rooms don't use `WearLook`), the phone build (variant kept, but not checked on a device).
