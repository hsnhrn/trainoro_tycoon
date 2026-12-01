# ART-003: Reception and changing room (entrance annex)
Status: Integrated · Owner: Codex · Written by Claude 2026-11-30 · Milestone M6 step 7 · Decision DR-022 (visual only, ~6 × 14 m strip on the entrance side)

## Goal
Today people appear at the hall's west door out of nowhere. A real club has an **entrance with a reception** and a **changing room** before the hall. This task builds that annex on the west side of the hall:
- People will walk in from outside through a glass entrance, past the reception desk, and into the hall through the existing door.
- Later, members may stop in the changing room. Claude does the walking code.
- No new gameplay yet: it's the club's front room and should feel like a real sports club.

## Coordinates (game / Unity world, metres): use these exactly
- **Axes:** X east, Z north, Y up, floor at Y = 0.
- **Hall:** inside x −11 … +11, z −7 … +7, walls 6 m high. Its **west wall at x = −11** has the existing double door (your `Wall_Door` from ART-001) centred at **z = 0**, opening 1.8 m.
- **Annex (new):** inside **x −17 … −11, z −7 … +7**, ceiling height **3.0 m** (lower than the hall). It shares the hall's west wall; don't build a wall at x = −11.
  - **Outer walls:** west at x = −17 (7 modules along z); north at z = +7 and south at z = −7 (3 modules each, along x from −17 to −11).
  - **Partition wall** at **z = +1**, from x = −17 to −11, splitting the annex:
    - **Reception / foyer:** south part, z −7 … +1 (6 × 8 m). It contains the hall door at z = 0.
    - **Changing room:** north part, z +1 … +7 (6 × 6 m).
  - **Entrance:** a glass double door in the **outer west wall at z = −4** (module centred on z = −4). People walk from it to the hall door at (−11, 0): **keep a clear 1.5 m walking path** between them, and between the partition door and the hall door.
  - **Partition door:** at **x = −14** (centre of the partition), so members can walk from the foyer into the changing room.
- **Camera trick (same as ART-001):**
  - The camera orbits outside and above the whole building. **Outer walls** are single-sided, facing into the rooms (no outer skin, no top caps), so the camera sees in.
  - **No ceiling.**
  - The **partition** is an interior wall, so it has two faces. Make it **2.4 m high** (lower than the outer walls) so the camera can still look over it.

## Modules (2 m wide, conventions as ART-001)
- **Convention:** pivot at floor level, centred on the interior face line; width along Blender X (−1 … +1); height along Z; interior face pointing **−Y**; depth (frames, reveals) toward +Y.
- **Height:** outer modules **3.0 m**.

| Model | What | Notes |
|---|---|---|
| `Annex_Wall_Plain` | painted wall, skirting | 3.0 m |
| `Annex_Wall_Window` | wall with a window 0.9–2.4 m | aluminium frame, sill, `Glass` pane |
| `Annex_Entrance` | **glass double doors**, opening 1.8 × 2.2 m, aluminium frames, one leaf open ~70° inward | must be walkable; no threshold above 1 cm |
| `Annex_Corner` | inside corner trim, 3.0 m | |
| `Annex_Partition` | interior wall 2 m × 2.4 m, **both faces** | |
| `Annex_Partition_Door` | interior wall 2 m × 2.4 m, both faces, with a door opening 0.9 × 2.1 m and an **open** door leaf | walkable, no threshold |

## Furniture and props (own models)
- **Convention:** pivot at floor level, centred on the footprint; **front facing −Y** in Blender (the side people use or look at).
- **Seats** are used by the people in the game: the sitting pose puts the hips ~0.23 m behind and the feet ~0.2–0.3 m in front of the seat point.
  - **Seat height:** ~0.45 m.
  - **Front edge:** no more than **0.2 m** in front of the seat's centre line.
  - **Below the front edge:** open (legs/frame only, nothing solid), so feet don't clip.

| Model | Size (approx.) | Notes |
|---|---|---|
| `ReceptionDesk` | 2.2 × 0.8 m, counter 1.05 m with a 0.75 m working top behind | front panel toward the visitors; a monitor and a small bell on the counter |
| `WaitingChairs` | 3 seats on a beam, 1.8 m | seat rules above |
| `TrophyCabinet` | 1.2 × 0.4 × 1.8 m, glass front | 4–6 generic cups / plaques inside; **no text, no real brands** |
| `NoticeBoard` | 1.2 × 0.9 m, wall-mounted | cork with blank papers / pinned colour cards (no readable text) |
| `PlantPot` | 0.4 m pot, ~1.2 m plant | low-poly; alpha-tested leaves allowed (keep the texture small) |
| `LockerBank` | 4 lockers, 1.2 × 0.5 × 1.9 m | painted metal doors with vents and handles |
| `ChangingBench` | 1.6 × 0.4 m, seat 0.45 m | wooden slats; seat rules above |
| `CoatRail` | wall-mounted 1.6 m rail with hooks, at 1.7 m | |
| `Sign_Reception`, `Sign_Changing` | 0.4 × 0.4 m wall plates | pictograms only ("i", a changing-room figure), **no text** |
| `DoorMat` | 1.8 × 1.0 m | inside the entrance; flat (≤ 1 cm) so nothing trips |

## Materials and textures
- **Child mesh rule:** one child mesh per material, named `<Model>_<Material>`.
- **Existing shared materials:** reuse them where they fit: `Wall`, `Wainscot`, `Metal`, `Glass`, `Wood`, `Rubber`, `White`, `Banner`, `LoungeFabric`, `Screen`.
- **New materials, allowed where needed:**
  - `Locker`: painted metal, plain colour
  - `Trophy`: gold metallic, plain colour
  - `AnnexFloor` with texture `T_AnnexFloor.png`: 512², light grey vinyl or 0.3 m tiles, tile = 2 × 2 m; Claude puts it on the annex floor
  - `Signs` with texture `T_Signs.png`: 256², the pictograms
  - `Plant` with texture `T_Plant.png`: ≤ 256², alpha
- **Textures:** your own procedural work; tileable where they repeat; UV0 in metres for walls and floor (as ART-001).

## Layout: you place it, Claude's code reads it
Deliver **`ArtSource/Annex/layout.json`**: every module and prop placement in **game coordinates**. Claude's builder reads it as is.
```json
{ "items": [ { "model": "Annex_Wall_Plain", "x": -17.0, "z": 5.0, "front": "+x" },
             { "model": "ReceptionDesk",    "x": -15.0, "z": -5.5, "front": "+z" } ] }
```
- **`front`:** the game direction the model's front / interior face points to: `+x`, `-x`, `+z` or `-z`. Outer west wall modules point `+x`, the north wall `-z`, the south wall `+z`. The partition is two-sided; give its door module's `front` as `-z` (toward the foyer).
- **Placement rules:**
  - The reception desk faces people coming in.
  - Waiting chairs and the trophy cabinet go in the foyer.
  - Lockers, benches, the coat rail and the changing sign go in the changing room. Lockers stand against walls; benches are free-standing with ≥ 0.8 m clearance.
  - The notice board and the reception sign are on foyer walls.
  - The plant goes in a corner; the door mat inside the entrance.
- **Keep clear:**
  - the 1.5 m walking path entrance → hall door (−11, 0)
  - the path foyer → partition door (−14, +1)
  - 1 m in front of the hall door

## Budgets (mobile)
- **Modules:** ≤ 600 triangles each; `Annex_Entrance` and `Annex_Partition_Door` ≤ 1,500.
- **Props:** ≤ 1,500 triangles each; `TrophyCabinet` ≤ 2,500.
- **Whole annex** as laid out in `layout.json`: **≤ 15,000 triangles**. Report the total.
- Few materials per prop (≤ 4).

## Outputs (all under `ArtSource/Annex/`, nothing in `Assets/`)
- `scripts/build_annex.py` (all models from scratch, headless, JSON summary) and `scripts/make_textures.py`
- `Annex.blend`
- `export/<Model>.fbx` for every model (`export_asset.py --preset unity`, static)
- `export/textures/T_*.png`
- `layout.json`
- `review/` (git-ignored):
  - each model: front, three-quarter, and outside view (outer modules must look culled from outside)
  - texture 3 × 3 seam tests
  - **an assembled preview**: hall west wall + door, the annex with everything placed, seen from above at the game camera angle (about 45° down, from the south-west), with the culled outer walls

## Done when
- [ ] Every model built by the script; `qa_check.py --profile game` passes on every model's meshes (remaining warnings explained).
- [ ] Outer walls culled from outside; the partition visible from both sides; doors walkable (no thresholds).
- [ ] `layout.json` complete. The paths are clear: check them in the assembled preview with a 1.5 m-wide strip drawn on the floor.
- [ ] Seats follow the seat rules (render a side view of `WaitingChairs` and `ChangingBench` with a seated figure, if you can pose one from the game rig, or with the measurements marked).
- [ ] Numbers table filled in, including the whole-annex total.

## Notes for running Blender
**The PC has limited memory: Unity is often open and has been killed by the system when memory ran out.** Run **one Blender process at a time** and close it after each step (your batch scripts already do this).

## Result (Codex fills in)

_Files written:_

- All asset output is under `ArtSource/Annex/`; no files in `Assets/` were written.
- `scripts/build_annex.py`, `scripts/make_textures.py`, `scripts/render_reviews.py`, `scripts/validate_layout.py`, `scripts/run_all.py`, and `scripts/diagnose_qa.py`.
- `Annex.blend` (218,537 bytes), 17 static `export/<Model>.fbx` files (602,060 bytes combined; 16,908–86,460 bytes each), and `layout.json` (32 placements in Unity world coordinates).
- `export/textures/`: `T_AnnexFloor.png`, `T_Signs.png`, `T_Plant.png`, `T_Wood.png`, `T_Wall_Block.png`.
- `review/` (git-ignored): 51 model views (front / three-quarter / outside), five rendered 3×3 seam tests plus five PNG mosaics, two measured seat side views, four assembled views, and JSON QA/export/texture/layout/summary/render reports. Primary views: `Annex_Assembled_SW.png`, `Annex_Assembled_SW_paths.png`, `Annex_Layout_Top_paths.png`, `Annex_Foyer_SW.png`.

_Numbers:_

Dimensions below are Blender local X width × Y depth × Z height, measured from vertices. Open leaves and handles are included. Mounting heights are already in the vertices, with floor-level root pivots: notice board centre 1.5 m, signs 1.6 m, coat rail 1.7 m. Layout placements use game X / Z and `front` exactly as specified.

| Model | Tris | Materials (parts) | Size X × Y × Z (m) |
|---|---:|---|---|
| Annex_Wall_Plain | 4 | 2 (Metal, Wall) | 2.000 × 0.000 × 3.000 |
| Annex_Wall_Window | 86 | 3 (Glass, Metal, Wall) | 2.000 × 0.210 × 3.000 |
| Annex_Entrance | 214 | 3 (Glass, Metal, Wall) | 2.023 × 0.925 × 3.000 |
| Annex_Corner | 4 | 1 (Metal) | 0.054 × 0.054 × 3.000 |
| Annex_Partition | 36 | 2 (Metal, Wall) | 2.000 × 0.132 × 2.400 |
| Annex_Partition_Door | 168 | 3 (Metal, Wall, Wood) | 2.000 × 0.985 × 2.400 |
| ReceptionDesk | 352 | 4 (Metal, Screen, White, Wood) | 2.200 × 0.800 × 1.155 |
| WaitingChairs | 496 | 2 (LoungeFabric, Metal) | 1.700 × 0.520 × 0.835 |
| TrophyCabinet | 1526 | 4 (Glass, Metal, Trophy, Wood) | 1.200 × 0.440 × 1.800 |
| NoticeBoard | 176 | 4 (Banner, Metal, White, Wood) | 1.200 × 0.098 × 0.900 |
| PlantPot | 436 | 3 (Plant, Rubber, Wood) | 0.837 × 0.823 × 1.191 |
| LockerBank | 616 | 2 (Locker, Metal) | 1.200 × 0.534 × 1.900 |
| ChangingBench | 216 | 2 (Metal, Wood) | 1.600 × 0.400 × 0.450 |
| CoatRail | 524 | 2 (Metal, Wood) | 1.600 × 0.206 × 0.130 |
| Sign_Reception | 46 | 2 (Metal, Signs) | 0.400 × 0.037 × 0.400 |
| Sign_Changing | 46 | 2 (Metal, Signs) | 0.400 × 0.037 × 0.400 |
| DoorMat | 344 | 2 (Metal, Rubber) | 1.800 × 1.000 × 0.009 |

| Texture | Pixels | Bytes | Repeat |
|---|---|---:|---|
| T_AnnexFloor.png | 512 × 512 | 180,231 | Periodic; opposite-edge channel delta 0 |
| T_Plant.png | 128 × 128 | 1,501 | Pictogram/leaf atlas; repetition not intended |
| T_Signs.png | 256 × 256 | 1,744 | Pictogram/leaf atlas; repetition not intended |
| T_Wall_Block.png | 512 × 512 | 180,506 | Periodic; opposite-edge channel delta 0 |
| T_Wood.png | 512 × 512 | 208,270 | Periodic; opposite-edge channel delta 0 |

_Whole annex (layout.json) total:_

**7,146 triangles in 32 placements**, versus the 15,000 limit. Unique models total 5,290 triangles. Every module/prop meets its individual budget and every prop uses at most four materials. The procedural floor is supplied as a texture, not an extra model in the layout: adding a two-triangle floor makes 7,148 triangles. The ART-001 hall reference is excluded.

_QA output (summary + remaining warnings with reasons):_

- Unchanged helper `qa_check.run(objects=<all model child meshes>, profile="game")`: **17/17 PASS, 0 errors, 54 warning records**. Full per-mesh metrics and warnings: `review/qa.json`. No triangle-limit scan was skipped. `export_asset.run(preset="unity", no_anim=True)`: **17/17 OK**, no export warnings; see `review/export_report.json`.
- Remaining warnings: **28 UV-overlap records** from intentional box-projected/repeating albedos and stacked plant cards (UV0 is not a unique bake atlas); **8 duplicate-vertex records** at deliberately separate primitive/architectural seams (no loose vertices); **14 hidden back-to-back contact-face records** at frame, shelf, trim and surface-layer joints, retained within budget; **4 above-ground records** for the wall-mounted notice board, two signs and coat rail, whose roots remain at floor level. No enclosed/floating-part warnings remain.
- `review/layout_validation.json`: **PASS**. Exact projected-triangle audit at pedestrian heights 0.05–1.9 m: 1.5 m entrance-to-hall strip clear (nearest geometry 0.75413 m from centreline); 1.5 m partition approach clear; actual partition opening **0.9 m** clear. The required 1 m hall-door approach is free of furniture. Bench clearances are **1.00090 m** to the nearest locker and **1.32392 m** to the coat rail, both above 0.8 m. Teal strips in the preview are 1.5 m; the red partition throat is 0.9 m.
- Seats are 0.45 m high; front edges are 0.19 m (WaitingChairs) and 0.20 m (ChangingBench) ahead of the centre line, with open frames below. Both side-elevation measurement renders were produced; no posed game character was used. Reception counter top is 1.05 m, work top 0.75 m; total model height includes the monitor. Door mat maximum height is 0.009 m. No threshold spans either new doorway.
- Outer wall skins are single-sided, without caps; partition geometry has both faces. The plain-wall outside render has zero nontransparent pixels, while the partition remains visible from behind. Window/door frames and transparent panes remain visible from outside. All model views and seam tests were rendered headlessly. The assembled orthographic view is from the south-west at approximately 45° down, using the real ART-001 west wall/door as read-only context.
- Earlier development QA found coplanar frame/furniture joints and a sign offset; these were corrected before the final passes. An initial long render batch terminated with exit 143; shorter sequential batches completed the reviews. An initially unsaved unused floor material was fixed by retaining materials in the blend. Blender also printed read-only MPFB log/thumbnail-cache warnings outside the workspace; MPFB is not used by this asset. Final build/export/QA and completed render batches exited 0.

_Assets used / licences:_

- All 17 meshes, floor vinyl, wood grain, pictograms and alpha leaf artwork are original procedural work in the delivered scripts. No downloaded, paid, MakeHuman or AI-generated assets were used.
- `T_Wall_Block.png` is copied from the project’s own ART-001 texture at `ArtSource/Hall/export/textures/T_Wall_Block.png`, originally generated by `ArtSource/Hall/scripts/make_textures.py`.
- Preview-only source: `ArtSource/Hall/HallKit.blend`, objects `Wall_Plain` and `Wall_Door` and their existing shared materials/textures. It was read, not modified; none of that reference geometry is exported with the annex.

_Changes from this spec (and why):_

- Entrance leaves are open **71° (approximately 70°) and 90° inward**. Opening the second leaf preserves the specified 1.5 m walking strip; a closed second leaf would obstruct it. The path is offset 0.14 m south of the entrance centre and remains clear of the actual leaves and handles.
- The notice-board infill uses the existing warm `Wood` material for a cork-coloured surface, keeping the shared-material naming contract. All child meshes follow `<Model>_<Material>`. The first locker bank is against the west solid-wall module at z = 5.7, leaving the west windows unobstructed.
- No other structural changes: annex bounds, partition line, entrance/door centres and heights match the handoff; no ceiling and no additional x = −11 wall.

_Open issues / not done:_

- No Codex asset deliverable is omitted. Unity importing, material setup, colliders and NavMesh/runtime walking are Claude’s follow-up and were not performed. `Plant` needs two-sided URP alpha clipping (threshold about 0.5); `Glass` needs transparency. Keep wall materials at Cull Back. UV0 is in metres for walls; floor repeat is 2 × 2 m (`x/2`, `z/2`).
- **Existing hall door integration issue:** the unchanged ART-001 `Wall_Door` reference has one closed leaf. The annex corridor is clear up to that door; its existing leaf visuals/collider must be reconciled by Claude if the full 1.5 m route is to continue through it. This task does not overwrite the hall kit.
- Rebuild entry point: `python3 ArtSource/Annex/scripts/run_all.py`. It invokes the texture generator, source build + QA + exports, layout audit, and short render batches sequentially with two Blender threads and a guard against another Blender process. Component steps were run headlessly, one Blender process at a time. No commit, push, branch or stash was made.

## Review (Claude fills in)

_2026-12-01 · **Accepted.** Nothing goes back to Codex. The items below are Claude's integration work._

**Re-run (Claude, on a scratch copy so the deliverables stayed untouched):** `make_textures.py` → `build_annex.py` → `validate_layout.py`, headless, one Blender at a time. All exited 0. `qa.json` is **identical** to the delivered one: 17/17 PASS, 0 errors. Layout audit PASS, **7,146 tris** (budget 15,000). `layout.json` items are identical. The FBX files differ only in header timestamps. PlantPot is +224 bytes because its texture path is longer in the scratch folder.

**Renders checked:** the contact sheet (all 17 models), the assembled SW view with paths, and the top view with paths.
- Models are clean and read well at game distance: desk with monitor and bell, chairs, trophy cabinet, lockers, benches, coat rail, plant, mat.
- Signs are pictograms only. Nothing has readable text or real branding.
- Outer walls disappear from outside and the partition shows from both sides, as specified.
- Paths are clear: the 1.5 m strip, the 0.9 m partition throat and the 1 m in front of the hall door.

**Spec deviations, accepted:**
- Second entrance leaf open 90° (keeps the 1.5 m strip).
- Cork-coloured infill uses `Wood`.
- `T_Wall_Block` is reused from ART-001.
- Reception desk faces +z, so side-on to the entrance and facing the walking path. That's fine.

**Integration notes (Claude's work, not Codex fixes):**
1. **The hall's west wall (x = −11) has no face toward the annex.** The ART-001 modules are single-sided and face into the hall. The waiting chairs, trophy cabinet and coat rail stand against this wall, so the annex needs its own 3 m skin on x = −11 facing −x, with the 1.8 m door opening. Build it in the Unity builder.
2. **Hall door:** the ART-001 `Wall_Door` has one closed leaf. Open it (or hide it) in Unity so the 1.5 m route continues into the hall. The hall kit stays unchanged.
3. **Materials:**
   - `Glass` needs transparency.
   - `Plant` needs alpha clip (~0.5) and two sides.
   - Walls stay Cull Back.
   - New materials: `Locker`, `Trophy`, `AnnexFloor` (UV = x/2, z/2), `Signs`.
4. **Annex floor, colliders, NavMesh:**
   - Add a floor x −17…−11, z −7…+7.
   - Add colliders for the walls, partition and furniture, leaving the door openings free.
   - Bake the NavMesh so people walk from outside the entrance (≈ −18, −4) to the hall door (−11, 0).
5. **Housekeeping:** a headless Blender (`--python-expr print('HEADLESS_NO_AUDIO_OK')`) from a Codex sandbox was still running 18 h later. It was idle (114 MB). Close leftover processes at the end of a task.

**Integrated (Claude, 2026-12-01):** `AnnexBuilder.cs` (menu *Trainoro → Update Annex*, also part of *Build Training Hall*) reads `layout.json` as is.
- **Visuals:** 32 placements merged into 14 meshes, one per material (`Art/Meshes/Annex_*.asset`), 7,168 tris including the floor and the hall-side skin. Outer walls cast two-sided shadows.
- **Materials:** new `Locker`, `Trophy`, `Signs`, `Plant` (alpha clip 0.5, both sides) and `AnnexFloor` (2 m tiles). The rest are the shared materials. `T_Wood` is not used: the shared `Wood` stays untextured.
- **Notes 1–2 done:** the annex-side skin on x = −11 is 3 m high with a 1.8 m door opening. The hall door's closed leaf is gone: its blockout collider is removed and its wood and glass triangles are cut from the merged hall-kit meshes. The open leaf swings into the hall.
- **Walking:** 16 invisible box colliders (outer walls with the entrance gap, partition with its 0.9 m gap, the six free-standing props). The runtime NavMesh volume now reaches x = −17.3. People appear and leave at `Annex/EntrancePoint` (on the door mat). Scenes without the annex fall back to the hall door.
- **Camera:** pan reaches x = −16.
- **Checked:** Play Mode, 0 errors / warnings. Members walked entrance → foyer → hall door. A probe walked entrance → hall door in 7.5 s. The changing room is reachable (path complete). Screenshots from the game camera angle. EditMode 181/181. **Phone (measured 2026-12-01, SM-A376B, ~45 s, 60 fps setting):** 59.9 fps, worst frame 17–18 ms, GPU 12.5–13.9 ms, 230–281 draw calls, Unity 217 MB, 0 errors, thermal status 0.
