# ART-007: Room furniture (café, gym, physio, office, storage, showers)
Status: Integrated (Claude review 2026-12-09) · Owner: Codex · Written by Claude 2026-12-08 · Milestone M7 (ROOM-006) · Decision DR-044

## Goal
Players can now label a room as a café, gym, physio room, office, storage or shower room and furnish it. The game's people walk in and sit at the café tables, train on the gym machines, lie on the treatment bed and so on. Today the 9 furniture items are grey placeholder boxes. Make real, game-ready models in the same style as the ART-003 annex props (clean, modern community sports club, flat colours, readable from the game's overhead camera).

## Inputs
- **Style reference:** `ArtSource/Annex/` (ART-003: `Annex.blend`, `scripts/build_annex.py`, `export/*.fbx`). Same conventions, same shared materials.
- **Placeholder sizes:** `Assets/Trainoro/Scripts/Editor/RoomPlaceholderItems.cs` (read only). The boxes there give the sizes and where people sit. The table below repeats them.
- Blender 5.2.3: `/media/hsn548/F2BAA4BCBAA47F2B/AI_Tools/Blender/blender-5.2.3-linux-x64/blender` (headless).

## Outputs (all under `ArtSource/RoomFurniture/`, nothing in `Assets/`)
1. `export/<Model>.fbx` for each of the 9 models below: root named `<Model>`, children `<Model>_<Material>`, one child per material.
2. The build script(s) under `scripts/` (reproducible) and the saved `RoomFurniture.blend`.
3. Review renders in `review/`: for each model front, three-quarter and top views, plus one **overhead game view** of all 9 side by side (about 45° down, 5 m away).
4. A short QA report (JSON or Markdown) with triangles, materials and measured sizes per model.

## Conventions (same as ART-003 props)
- **Pivot:** at floor level. Horizontally centred on the width (X). In depth, the pivot is at the **back edge**. The model extends from y = 0 at the back to the front. See the Unity note below.
- **Front:** faces **−Y** in Blender, the side people use or look at. Height along Z.
- **Unity note:** Claude maps Blender −Y to the game's +Z on import. The depths below are measured from the back edge, matching the placeholder's z = 0 at the back.
- **Wall items:** the counter, shelf and shower stall stand with their back against a wall. Keep their backs flat.
- **Units:** metres, applied scale.

## The 9 models
Keep the overall size within ±5 cm of the size given. Seats and positions in **bold** must match, because the game puts people there.

| Model | Size W × D × H (m) | What | Notes |
|---|---|---|---|
| `CafeCounter` | 2.0 × 0.7 × 1.05 counter (+ items to ~1.35) | Bar / serving counter | front panel to −Y; top 1.03–1.06 m; a coffee machine, a small glass display with snacks, a few cups. No text or brands |
| `CafeTable` | 1.5 × 1.5 × 0.75 | Round or square café table + **4 chairs** | table centre at (0, depth 0.72). **Chair seats at x = ±0.6 (depth 0.72) and x = 0 (depth 0.12 and 1.32)**, each facing the table centre. Seat height 0.45 m. The seat front edge is ≤ 0.2 m ahead of the seat centre, and open below so feet don't clip |
| `ExerciseBike` | 0.5 × 1.0 × 1.15 | Upright exercise bike | seat at depth ~0.25, h 0.85; handlebars/console at the front (depth ~0.75) |
| `WeightBench` | 1.4 × 1.3 × 1.25 | Flat bench with a barbell rack | bench pad along depth 0.1–1.3 at h 0.45; uprights + barbell with plates at depth ~0.15 |
| `GymMat` | 0.9 × 1.8 × 0.03 | Exercise mat | rounded corners or a slight roll at one end; ≤ 0.04 m high |
| `TreatmentBed` | 1.9 × 0.7 × 0.66 | Physio treatment bed | padded top at h ~0.6–0.66, face hole at one end optional, a small towel/pillow. **People sit on its front long edge at the middle** |
| `OfficeDesk` | 1.4 × 1.25 × 1.15 | Desk + office chair | desk 1.4 × 0.7 at h 0.74 (depth 0–0.7) with a monitor and a few papers. **Office chair centred at depth 1.0**, seat h 0.45, facing the desk (+Y) |
| `StorageShelf` | 1.0 × 0.42 × 2.0 | Metal shelving unit | 4 shelves with boxes, a ball bucket, nets / spare bats as simple shapes |
| `ShowerStall` | 0.9 × 0.9 × 2.1 | Shower cubicle | tiled back and side walls, shower head + mixer, floor tray. Open front (no door) so a person standing inside is visible from the camera |

## Materials and budgets
- **Reuse the shared materials** where they fit: `Metal`, `Wood`, `Rubber`, `White`, `LoungeFabric`, `Screen`, `Glass`.
- **New materials:** at most these 3: `CafeFabric` (seat cushions), `GymMat` (a dark teal/blue rubber), `ShowerTile` (light tiles, may use a small tiling texture ≤ 512², UV0 in metres).
- **Per model:** ≤ 4 materials, no other textures (flat colours).
- **Triangles:** the shower ≤ 1,200, and every other model ≤ 2,500. Total for the 9 ≤ 14,000.
- **No text, no logos, no real brands.**
- **Clean mesh** (run `blender-asset-qa`):
  - outward normals;
  - no floating parts and no z-fighting;
  - closed shapes;
  - nothing below the floor (z ≥ 0).
- **Process:** headless Blender, **one process at a time, and make sure it exits** (Unity is open and memory is limited).

## Done when
- [ ] 9 FBX files in `ArtSource/RoomFurniture/export/`, roots and children named as above.
- [ ] Sizes within ±5 cm, and the seat positions in bold match (measured, in the QA report).
- [ ] Budgets met (triangles and materials per model in the Result).
- [ ] Review renders, including the overhead game view, read clearly as café / gym / physio / office / storage / shower furniture.
- [ ] QA clean; every Blender process exited.

## Result (Codex fills in)

Built all nine original, unbranded models. The Blender source arranges the nine roots for inspection. Each FBX uses the ART-003 Unity static preset and has its own floor-level, back-edge pivot. Front is Blender −Y.

**Files** under `ArtSource/RoomFurniture/`

- `RoomFurniture.blend` (351,368 bytes) and `scripts/build_furniture.py`, `scripts/render_reviews.py`.
- `export/<Model>.fbx` for each model in the table.
- `review/<Model>_front.png`, `_three_quarter.png` and `_top.png` (560 × 480), and `review/Overhead_Game_View.png` (3,360 × 640, all nine side by side, orthographic, 45° down, camera 5 m from the lineup centre).
- `review/qa.json` contains per-model bounds, measured interaction geometry, material names, QA errors and warnings.

| Model | Measured W × D × H (m) | Triangles | Materials | FBX bytes |
|---|---|---:|---:|---:|
| CafeCounter | 2 × 0.7 × 1.35 | 2,116 | 4 | 121,292 |
| CafeTable | 1.499 × 1.4695 × 0.75 | 2,172 | 4 | 129,964 |
| ExerciseBike | 0.5 × 1 × 1.15006 | 1,756 | 3 | 117,356 |
| WeightBench | 1.4 × 1.3 × 1.248 | 1,540 | 3 | 88,812 |
| GymMat | 0.9 × 1.8 × 0.033 | 620 | 1 | 38,172 |
| TreatmentBed | 1.9 × 0.7 × 0.677 | 788 | 4 | 67,324 |
| OfficeDesk | 1.4 × 1.249 × 1.15 | 1,608 | 4 | 109,532 |
| StorageShelf | 1 × 0.42 × 2 | 2,040 | 4 | 120,396 |
| ShowerStall | 0.9 × 0.9 × 2.1 | 1,056 | 4 | 64,908 |

**Total** 13,696 / 14,000 triangles, 0 texture images. The shower uses modelled tile faces with metre-scale UV0. The mat including its grip ribs is 33 mm high.

**Interaction measurements** use positive depth from the back pivot. All four café seats face the table at (0, 0.72). The seat centres (x, depth) are (−0.60, 0.72), (+0.60, 0.72), (0, 0.12) and (0, 1.32). Each cushion is 0.45 m high and projects 0.12 m forward of its centre, with an open leg frame. The office chair faces the desk at depth 1.00 and seat height 0.45 m. The desk top is 0.74 m high. The treatment bed's front seating edge is clear at x 0, depth 0.70, pad top 0.62 m. The pillow sits at the left end. The bike saddle is at depth 0.25 and height 0.85 m. The bench pad runs from depth 0.10 to 1.30 at height 0.45 m. The café countertop is 1.05 m high.

**QA** Blender 5.2.3, `qa_check.run(profile="game")` on all material children together per model. All nine passed with zero errors, open boundary edges, non-manifold edges, reported floating parts or coplanar z-fights. All nine have a minimum Z of 0. Remaining warnings are intentional overlapping metre-projected UV0 on flat-colour geometry, 11 hidden back-to-back triangle pairs between the desk papers and four at joined shower metalwork. Exact warnings are in the JSON. A fresh Blender session reimported all nine FBXs and verified root names and origins, material-child names, triangle counts and world-space bounds against the source (0.02 mm tolerance). All 28 PNGs passed file integrity checks.

**Sources** All geometry was modelled procedurally for ART-007. The build reuses the project-owned ART-003 mesh builder and the `Metal`, `Wood`, `Rubber`, `White`, `LoungeFabric`, `Screen` and `Glass` palette from `ArtSource/Annex/scripts/build_annex.py`. New flat colours are `CafeFabric`, `GymMat` and `ShowerTile`. No external assets.

**Process and open checks** Two early headless attempts overlapped while stuck during shutdown after a budget failure. Both were terminated and their exits confirmed. Subsequent runs used explicit process exit and ran sequentially. The per-model render batch was resumed after an interrupted process exited. The final render and FBX verification processes exited successfully. Blender also reported read-only cache/thumbnail paths and an optional MPFB startup log failure. These static props use no MPFB data. In-game placement, character animation contact and Android rendering await Claude’s Unity integration.

## Review (Claude fills in)

**Accepted** 2026-12-09 (Claude).

**Checked**
- `git status`: Codex wrote only under `ArtSource/RoomFurniture/` and the Result section above. 9 FBXs, `RoomFurniture.blend`, two scripts, 28 renders and `qa.json` are all present. No Blender process was left running.
- `qa.json` matches the Result:
  - 13,696 / 14,000 triangles; shower 1,056 / 1,200; every other model ≤ 2,172 / 2,500;
  - ≤ 4 materials per model, only the allowed new ones, 0 textures;
  - 0 errors, 0 boundary and non-manifold edges, min Z 0 everywhere.
- **Seats:** café seats (±0.6, 0.72), (0, 0.12), (0, 1.32) at h 0.45; office chair at depth 1.0; bed front edge at depth 0.70.
- **Renders:** the overhead game view and the close-ups (café table, shower) read clearly as café / gym / physio / office / storage / shower furniture. The style matches ART-003, with no text or brands. The shower's open front shows its inside.
- **QA:** I did not re-run Blender QA myself (Unity was busy in batch mode; one process at a time). I re-checked Codex's numbers in `qa.json` and Unity's import instead (below).

**Integration**
- `RoomPlaceholderItems.cs` now copies `export/*.fbx` into `Art/Models/RoomFurniture/` and makes them readable. It turns them to +Z using the same front measurement as ART-003, maps the part suffixes to the shared materials, then builds the prefabs, footprints and icons with the existing pivot rule. The box placeholders stay as a fallback if an FBX is missing.
- **New Unity materials:** `CafeFabric`, `GymMat` and `ShowerTile`. Blender's linear colours are converted so they look like the renders.
- **One fix on the Unity side:** the office chair's seat, back and casters (and the bike's seat and console) use `Screen`. Unity's `Screen` glows blue, so on these 9 items `Screen` maps to a new non-emissive `RoomFurnitureDark`. The monitors read as switched off. Not worth a Codex round trip.
- **Footprints:** unchanged except the café table, which goes from 2 × 2 m to 1.5 × 1.5 m because the real model is 1.5 m and the placeholder boxes were wider. Tables already placed in saves just take less room.
- **Bike seat spot:** moved 0.25 m back onto the saddle (`RoomsView.VisitSpots`). It was at the footprint centre, wrong for the placeholder too.
- **Verified:**
  - `Build Room Kit` in batch mode: 19 props, no warnings about unknown material suffixes;
  - the 9 shop icons were re-rendered and checked by eye, and show the real models;
  - EditMode 292/292.
- **Not verified yet:**
  - Play Mode: people sitting on the real chairs, bench, bed and bike (the editor was closed; next time it's open);
  - draw calls (*estimated:* unchanged, because the rooms merge by material and add up to 4 new shared materials);
  - phone.
