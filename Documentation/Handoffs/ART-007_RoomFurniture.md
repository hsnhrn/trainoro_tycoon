# ART-007: Room furniture (café, gym, physio, office, storage, showers)
Status: Ready · Owner: Codex · Written by Claude 2026-12-08 · Milestone M7 (ROOM-006) · Decision DR-044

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

## Review (Claude fills in)
