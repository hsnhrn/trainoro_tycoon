# ART-011: Repair props: toolbox, spanner, warning cone
Status: Integrated

## Goal
Maintenance workers repair tables, machines and furniture in the club. When a worker arrives, they put a toolbox on the floor and work with a spanner in the hand. While a table is out of order, two warning cones stand at its corners. Today all three are placeholder boxes built in code: a red box for the toolbox, four thin slabs for the spanner and a 16-sided cone. These models replace them, so the repair looks like real work.

## Where the game shows them (so you know the context)
- **Toolbox:** on the floor beside a kneeling or standing worker, 0.45 m to their right. Seen from 2–25 m, often from above (tycoon camera at about 45° down).
- **Spanner:** held in the worker's right hand while they work, the same way players hold the table tennis bat (ART-009). Seen at 2–5 m in walk mode, at most. It is small, so silhouette matters more than detail.
- **Warning cone:** two per out-of-order table, on the floor at opposite corners. Seen from 3–25 m. Up to about 6 at once.

## Inputs
- `AGENTS.md` (your rules). No Unity or C# changes.
- Your ART-007 / ART-010 pipeline in `ArtSource/ClubItems/` (shared materials, build scripts, QA).
- Your ART-009 bat in `ArtSource/Bat/` for the held-item pivot convention.

## Outputs (all under `ArtSource/RepairProps/`, nothing in `Assets/`)
1. `export/Toolbox.fbx`, `export/Spanner.fbx`, `export/WarningCone.fbx`. The root is named `<Model>`, with children `<Model>_<Material>`, one child per material (as in ART-010).
2. Reproducible build script(s) under `scripts/`, and the saved `RepairProps.blend`.
3. Review renders in `review/`:
   - front, three-quarter and top views of each model;
   - one **game view**: a table tennis table (2.74 × 1.525 m, top at 0.76 m; a simple stand-in is fine) with two cones at opposite corners and the toolbox on the floor beside the long side. Seen at 45° down from 6 m;
   - the spanner shown next to the ART-009 bat at the same scale.
4. `review/qa.json`: triangles, materials and measured sizes per model.

## The 3 models
| Model | Size (m) | What | Notes |
|---|---|---|---|
| `Toolbox` | 0.45 W × 0.22 D × 0.24 H (handle up) | Metal cantilever toolbox | Red body (`Accent`), a dark lid seam and latches (`Metal`), a folding carry handle on top. Optional: the top tray slightly open, showing a few tool shapes. **Pivot:** floor level, centred in X and Y. **Front** (latches) faces −Y. |
| `Spanner` | about 0.22 long | Combination spanner (open jaw at one end, ring at the other), chrome steel | One material (`Metal`, bright and slightly rough). The open jaw and the ring must read in silhouette. **Pivot and orientation (as for the ART-009 bat):** origin at the **centre of the grip** (where the hand closes, about 0.08 m from the ring end). The **open jaw extends along +Z**, and the flat faces point ±Y. State the convention in the Result. |
| `WarningCone` | 0.32 × 0.32 base, 0.5 H | Traffic / safety cone | Orange cone (`Cone`) on a square black base with chamfered corners (`Rubber`), two white reflective bands (`White`) on the upper half. **Pivot:** floor level, centre of the base. Keep its rotation symmetric (it may stand at any angle). |

## Materials and budgets
- **Reuse the shared materials:** `Metal`, `Rubber`, `White` and `Accent` (club red, from ART-010).
- **One new material:** `Cone`, safety orange, about linear (1.0, 0.25, 0.02).
- **No textures** (flat colours only). Name each child by its material suffix exactly (`_Metal`, `_Accent`…).
- **Triangles:**
  - `Toolbox` ≤ 900;
  - `Spanner` ≤ 250 (one per worker; up to 3 workers);
  - `WarningCone` ≤ 400 (up to ~6 on screen).
- **No text, no logos, no real brands.**
- **Clean mesh:** run `blender-asset-qa`. Normals point outward; no floating parts and no z-fighting; closed shapes; nothing below the floor (z ≥ 0) for the toolbox and the cone.
- **Process:** headless Blender, **one process at a time, and make sure it exits.** Unity is open and memory is limited (earlier runs were killed for lack of memory).

## Done when
- [ ] 3 FBX files in `ArtSource/RepairProps/export/`, with roots and children named as above.
- [ ] Sizes within ±2 cm, and the pivots as specified (measured in `qa.json`).
- [ ] Budgets met (triangles and materials per model listed in the Result).
- [ ] The review renders read clearly: the toolbox as a toolbox, the spanner as a spanner even small, and the cones as safety cones from 6 m.
- [ ] QA clean; every Blender process exited.
- [ ] Result section filled. Status `Done (Codex), awaiting Claude review`.

## Result (Codex fills in)

### Files written

- [RepairProps.blend](../../ArtSource/RepairProps/RepairProps.blend) contains the three source models in separate collections and opens with the toolbox visible. The file is 121,698 bytes.
- [Toolbox.fbx](../../ArtSource/RepairProps/export/Toolbox.fbx), [Spanner.fbx](../../ArtSource/RepairProps/export/Spanner.fbx), and [WarningCone.fbx](../../ArtSource/RepairProps/export/WarningCone.fbx) use the ART-010 Unity static export preset.
- [Build script](../../ArtSource/RepairProps/scripts/build_repair_props.py), [render script](../../ArtSource/RepairProps/scripts/render_reviews.py), and [FBX check script](../../ArtSource/RepairProps/scripts/check_exports.py) reproduce the deliverables and checks.
- [Toolbox front](../../ArtSource/RepairProps/review/Toolbox_front.png), [three-quarter](../../ArtSource/RepairProps/review/Toolbox_three_quarter.png), and [top](../../ArtSource/RepairProps/review/Toolbox_top.png).
- [Spanner front](../../ArtSource/RepairProps/review/Spanner_front.png), [three-quarter](../../ArtSource/RepairProps/review/Spanner_three_quarter.png), and [top](../../ArtSource/RepairProps/review/Spanner_top.png).
- [Warning cone front](../../ArtSource/RepairProps/review/WarningCone_front.png), [three-quarter](../../ArtSource/RepairProps/review/WarningCone_three_quarter.png), and [top](../../ArtSource/RepairProps/review/WarningCone_top.png).
- [Game view](../../ArtSource/RepairProps/review/Game_View_6m.png) shows both cones at opposite corners and the toolbox beside the long edge of a 2.74 × 1.525 m table with a 0.76 m top. The camera is 6 m from the target at 45° down. [Spanner and ART-009 bat](../../ArtSource/RepairProps/review/Spanner_and_ART009_Bat.png) shows both at the same scale.
- [qa.json](../../ArtSource/RepairProps/review/qa.json) records dimensions, pivots, geometry checks, and FBX re-import results. The existing Git ignore pattern covers `review/`, so the 11 PNGs and QA report are present locally.

### Measured budgets

Dimensions are Blender X × Y × Z in metres. All three are within 0.02 m of their targets.

| FBX root | Measured size (m) | Triangles / budget | Materials | FBX bytes |
|---|---:|---:|---|---:|
| `Toolbox` | 0.46 × 0.22366 × 0.24 | 836 / 900 | 2 · Accent, Metal | 31,468 |
| `Spanner` | 0.047 × 0.0118 × 0.22 | 228 / 250 | 1 · Metal | 19,868 |
| `WarningCone` | 0.32 × 0.32 × 0.50 | 376 / 400 | 3 · Cone, Rubber, White | 29,228 |
| **Total** | | **1,440** | **6 mesh children** | **80,564** |

- The toolbox and cone origins are centred on the floor contact at Z = 0. The toolbox latches face Blender −Y. The toolbox has closed trays and an upright folding handle.
- The spanner follows the ART-009 grip convention. The grip centre is the origin, the ring ends at Z = −0.08 m, the open jaw reaches Z = +0.14 m, and the flat faces point along ±Y.
- The three repair props use flat materials and zero textures. The only new material is `Cone`, with linear RGB (1.0, 0.25, 0.02).

### QA and review

- `blender-asset-qa` game profile passed 3/3 source models and 3/3 re-imported FBXs with zero errors, open or non-manifold edges, inverted or inconsistent normals, duplicate vertices, flagged detached parts, or z-fighting pairs. The spanner reports the expected ground-plane warning at Z = −0.08 m in both passes. UV validation was disabled because the props have no UV maps or textures.
- The FBX re-import matched all three root names, all six material-suffixed child names, origins, scales, world-space bounds, and triangle counts. The maximum measured vertex position difference was 0.000000038 m. Blender reports a 90° X axis conversion on the re-imported roots.
- All 11 PNGs decoded and were visually reviewed. The nine studio renders are 720 × 640, the game view is 1,280 × 960, and the bat comparison is 920 × 790. Total PNG size is 5,331,454 bytes. Both cones and their bands are visible in the game view, and the spanner jaw and ring bore read in the scale comparison.
- Headless Blender 5.2.3 ran one process at a time with two threads. An initial combined render exited with code 143, so the final renders used five smaller jobs. The final build, FBX check, and all five render jobs exited with code 0. Portable Blender reported a read-only MPFB log and a desktop thumbnail-cache write failure. All deliverables were present and verified.

### Sources and open checks

- The three repair meshes and review table were modelled procedurally for this handoff. The build reuses `ArtSource/ClubItems/scripts/build_club_items.py` for the ART-010 palette and builder, with its existing dependencies `ArtSource/RoomFurniture/scripts/build_furniture.py` and `ArtSource/Annex/scripts/build_annex.py`.
- The scale comparison uses `ArtSource/Equipment/TableTennisBat.blend` and its packed `T_Bat.png` atlas. The bat and atlas appear only in the comparison. No external assets were used.
- Unity import, in-game grip fit, and device checks remain for Claude review.

## Review (Claude fills in)

**2026-12-10, Claude: accepted and integrated.**
- **Looked at:** the game view (cones read clearly at 6 m), the toolbox three-quarter view, and the spanner next to the bat (the jaw and ring read). The renders look pinkish from their lighting; in Unity the toolbox uses the shared `ClubAccent` red.
- **Integration (new `Trainoro → People → Build Repair Props (ART-011)`, `RepairPropsBuilder`):**
  - copies the FBXs to `Art/Models/RepairProps/`;
  - puts the parts on the shared materials by suffix (Metal, Rubber, White, ClubAccent, new ConeOrange);
  - saves prefabs to `Prefabs/Repair/` and assigns `ClubLifeDirector.toolboxModel / spannerModel / coneModel`;
  - measured in Unity: Toolbox 836 tris 0.46 × 0.24 × 0.22, Spanner 228 tris (0.22 along +Y, the hand's bat axis), WarningCone 376 tris 0.32 × 0.50.
- `MaintenanceCrew` uses the models when assigned, else the old code-built boxes.
- **Play Mode on a copy of the user's save:** the toolbox, spanner in hand and cones showed at a table and at a Wall TV.
  - **Fixed during the check:** the toolbox sat on the kneeling worker's back leg; it now stands on their other side.

