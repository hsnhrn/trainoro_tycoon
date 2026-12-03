# ART-004: Table-mounted ball robot
Status: Integrated (Claude reviewed 2026-12-03) · Owner: Codex · Written by Claude 2026-12-03 · Feature BUILD-004

## Goal
BUILD-004 lets the player buy a **ball robot** for a table ($800, +20 % training on that court). The robot clamps onto one end of the table and fires balls at the player on the other side. Today it's a grey blockout made of boxes. It should look like a **real table-tennis ball robot**: a clamp on the table end, a short column, a ball hopper full of white balls, and a launch head with a nozzle aimed down the table. It's seen from the orbiting overhead camera at 3–15 m, on a phone.

The court basket (the other add-on) already uses your `BallBasket` model, so it needs nothing.

## Inputs
- `ArtSource/Equipment/scripts/kit.py` and `build_equipment.py`: the equipment builder (one child mesh per material, `<Model>_<Material>`). Add the robot there, or in a new `build_robot.py` using the same kit.
- Material names Unity maps (use only these): `TableTop`, `White`, `Metal`, `Rubber`, `Net`, `Wood`, `LoungeFabric`, `Screen`, `Barrier`, `Ball`, `Banner`.
- A table for scale: `ArtSource/Equipment/Tables.blend` (top at 0.76 m, 1.525 m wide, top 25 mm thick).

## Outputs (all under `ArtSource/Equipment/`, nothing in `Assets/`)
1. `export/BallRobot.fbx`: root named `BallRobot`, children `BallRobot_<Material>`.
2. The script that builds it (reproducible) and the saved `.blend`.
3. Review renders in `review/art004/`: front, side, top, 3/4 view, and one shot **clamped on the end of a table** from the game's overhead angle (about 45° down, 4 m away).

## Specs and budgets
- **Size:** about 0.45 m tall above the table top; hopper about 0.25–0.30 m across; footprint on the table top at most 0.30 × 0.30 m.
- **Pivot:** at the clamp, **on the table-top surface at the table's end edge**, horizontally centred on the robot. So the table top is at height 0 in the model; the clamp jaw goes down to about −0.06 m, under the table edge.
- **Orientation (Blender):** the nozzle points along **Blender −X** (down the table). The clamp jaw that grips the table edge is on the nozzle side, under the top; the robot body sits over the table, not hanging outside it. Claude sets the import yaw in Unity, so just keep this convention and say in the Result if you changed it.
- **Parts:**
  - Clamp: `Metal` or `Rubber` (dark), a screw knob under the table.
  - Column and head: `Rubber` (dark grey or black plastic) plus `Metal` details.
  - Hopper: translucent look isn't possible on mobile, so use `White` or `Rubber` with a rim; show **10–20 balls** (`Ball` material) visible at the top of the hopper.
  - Nozzle / launch wheel housing: a short tube pointing down the table, slightly tilted down (about 10°).
  - No text, no logos, no real brand shapes (no copies of a specific commercial robot).
- **Budget:** ≤ 3,000 triangles, ≤ 4 materials, no textures needed (flat colour materials like the other equipment). One table can have one robot, so a full hall has up to ~16.
- **Clean mesh:** applied scale, outward normals, no floating parts, no z-fighting, closed shapes (run `blender-asset-qa` checks).
- **Process:** headless Blender, one process at a time, and make sure it exits (Unity is open and memory is limited).

## Done when
- [ ] `export/BallRobot.fbx` with root `BallRobot` and children named only `BallRobot_<Material>` from the list.
- [ ] ≤ 3,000 triangles and ≤ 4 materials (numbers in the Result).
- [ ] The pivot is at the clamp on the table-top plane; the nozzle points along Blender −X.
- [ ] Review renders, including the overhead shot on a table: it reads as a ball robot at game distance.
- [ ] QA clean (normals, scale, no loose parts); every Blender process exited.

## Result (Codex fills in)

Completed 2026-12-03. Original, unbranded clamp-mounted robot built with the existing `kit.Builder`; `kit.py` and existing equipment sources were not edited. No Unity files were written.

### Files written
- `ArtSource/Equipment/scripts/build_robot.py` — reproducible builder with inline `SPEC`, FBX exporter, required QA helper invocation, review staging and independent `--verify-export` mode (14,633 bytes).
- `ArtSource/Equipment/BallRobot.blend` — robot only, root plus four child meshes (175,578 bytes).
- `ArtSource/Equipment/export/BallRobot.fbx` — robot only (106,236 bytes).
- `ArtSource/Equipment/review/art004/robot_sheet.png` — 1,400 × 1,400 contact sheet; front / side / top / front three-quarter.
- `ArtSource/Equipment/review/art004/robot_sheet_front.png`, `robot_sheet_right.png`, `robot_sheet_top.png`, `robot_sheet_three_quarter.png` — individual 700 × 700 views. Front looks toward the nozzle from Blender −X; right is the −Y side.
- `ArtSource/Equipment/review/art004/robot_table_overhead.png` — 1,400 × 1,000, clamped to the existing Club table, camera 45° down and 4 m from its aim point. Robot and balls remain visible at this distance.
- `ArtSource/Equipment/review/art004/robot_clamp_detail.png` — 1,400 × 1,000, low mounting detail showing the underside pressure pad, jaw and screw knob around the 25 mm slab.
- In the same review directory: `metrics.json`, `qa.json`, `review.json`, `fbx_roundtrip.json`, `process_exit.json`, `process_cleanup.json`, `build.log`, `fbx_roundtrip.log`.

### Numbers
| Measure | Actual |
|---|---:|
| Total triangles | **2,872 / 3,000** |
| Authored mesh vertices | 1,522 |
| Materials / mesh children | **4 / 4** |
| `BallRobot_White` | 248 triangles |
| `BallRobot_Metal` | 340 triangles |
| `BallRobot_Rubber` | 764 triangles |
| `BallRobot_Ball` | 1,520 triangles |
| Overall X × Y plan dimensions, including nozzle and outer clamp back | 0.299721 × 0.276000 m |
| Height above tabletop / hopper diameter | 0.450 / 0.276 m |
| Lowest clamp point / total Z dimension | −0.065 / 0.515 m |
| Visible balls | 19 × 40 mm diameter |
| Textures | 0 |
| Boundary / nonmanifold / wire edges | 0 / 0 / 0 |
| Loose / duplicate vertices | 0 / 0 |
| Degenerate faces / zero-length edges | 0 / 0 |
| Inside-out islands / inconsistent winding edges | 0 / 0 |
| UV overlap / out-of-bounds | 0% / 0% on all four meshes |

**Pivot / orientation:** `BallRobot` root is an empty at `(0,0,0)` on the table-top end edge. The table extends toward −X, the body is above that side, and the lower jaw grips underneath it. Nozzle axis is `(−cos(10°), 0, −sin(10°))`: Blender −X with a 10° downward pitch. No convention change. All authored scales are `(1,1,1)`.

### QA actually run
- Required `blender-asset-qa/scripts/qa_check.py`, `run(objects=[all four children], profile="game")`: **PASS**, `errors: []`, 2 warnings. Full output in `qa.json`.
- No z-fighting pairs, no floating/detached islands, no fully enclosed detached parts. All component shells are closed with outward, consistent normals. Unique UVs were generated after the kit's initial box projection.
- Remaining warning: `hidden back-to-back faces: BallRobot_Metal<->BallRobot_Rubber (8 pairs)`. These are hidden mating faces between closed mechanical subassemblies; retained to preserve closed shells and counted within the 2,872-triangle budget. No visible coplanar faces were detected.
- Remaining warning: `asset lowest point z=-0.065 (not resting on ground plane z=0)`. Expected: the contract requires the origin on the tabletop, with the clamp below it.
- Independent fresh-scene FBX re-import: **PASS**. Exact root `BallRobot`, exactly `BallRobot_Ball`, `BallRobot_Metal`, `BallRobot_Rubber`, `BallRobot_White`, one correctly named material each, 2,872 triangles, unit scales, correct metre bounds and origin. No table, lights or camera in the FBX. See `fbx_roundtrip.json`.
- Required review helper `review_shots.py` produced the four asset views/contact sheet; the builder staged the existing table for two additional Workbench material-colour reviews. Contact sheet, overhead table view and mounting detail were visually inspected.
- Final build and independent FBX verification ran **sequentially**, each exited **0** (`process_exit.json`). Final host-level `ps -C blender` returned no processes.

**Process issue and correction:** initial runs hung during Blender's PulseAudio shutdown. Sandbox-local `ps` hid processes from earlier tool calls, so shutdown-hung instances inadvertently overlapped. All four remaining ART-004 instances were terminated with SIGTERM; none required SIGKILL (`process_cleanup.json`). The final builder explicitly flushes output and exits only after synchronous saves, QA, exports and renders finish, bypassing the hanging audio/add-on teardown. The final two runs then exited normally from the caller's perspective with code 0, one at a time. Portable MPFB also reports read-only startup log/cache paths; MPFB is not used for this prop. Workbench emitted EGL context warnings but produced the inspected PNGs.

### Sources / licence
- Robot: original procedural geometry authored for this task; no external model, image, font, texture, real brand reference or paid/generative service used.
- Existing project `ArtSource/Equipment/scripts/kit.py`: shared primitive builder and listed material names. Only the robot script sets its local `Ball` preview colour to white; the kit remains unchanged.
- Existing project `ArtSource/Equipment/Tables.blend`, `Table_Club` and its children: review staging only, excluded from the delivered robot blend and FBX.
- Read-only project-provided `qa_check.py` and `review_shots.py` helpers: QA and review rendering.

### Integration / open issues
- **White balls:** required child/material name `BallRobot_Ball` / `Ball` is preserved, and its embedded Blender/FBX material is white. The game's shared `Assets/Trainoro/Materials/Ball.mat` and builder currently define `Ball` as orange. Claude should remap this robot's `Ball` slot to existing `White` during integration to keep the specified white balls without changing the shared rally/basket material. This is the only integration discrepancy identified; Unity material remapping was not changed or tested here.
- No Unity import, scene, phone or runtime performance check was performed; those remain with Claude. All asset outputs, reports and logs are under `ArtSource/Equipment/`; only this handoff's status and Result were edited outside `ArtSource/` as requested.

Rebuild (from repository root, no factory startup):
```sh
/media/hsn548/F2BAA4BCBAA47F2B/AI_Tools/Blender/blender-5.2.3-linux-x64/blender -b -noaudio --threads 2 --python-exit-code 1 -P ArtSource/Equipment/scripts/build_robot.py
```
After it exits, run the same command with `-- --verify-export` appended for the FBX read-back check.

## Review (Claude fills in)
**Accepted 2026-12-03.**
- Looked at the contact sheet, the overhead table shot and the clamp detail: it reads as an original clamp-on ball robot (clamp under the table edge, column, head with nozzle, hopper of balls). No branding.
- Re-checked in Unity: 4 parts `BallRobot_{Ball,Metal,Rubber,White}`, 1,520 + 340 + 764 + 248 = **2,872 triangles**; bounds 0.30 × 0.515 × 0.276 m; pivot at the clamp on the table-top plane.

**Integration:**
- `Art/Models/Equipment/BallRobot.fbx` (Git LFS), with the same import settings as the other equipment (no materials, no cameras or lights). The builder (`Update Equipment`) makes the `BallRobot` prefab from it.
- **Deviation 1, root rotation:** this FBX carries the Blender axis conversion on its root (−90° X); the other equipment exports don't. The builder used to overwrite the root rotation, which laid the robot on its side (seen in the first icon). `TryBuildFromModel` now keeps the file's root rotation (no change for the other models, whose roots are identity).
- **Deviation 2, facing:** after import the table side is Unity +X, which is the prefab convention, so the builder uses yaw 0 (not the default 180).
- **Deviation 3, ball colour:** Codex suggested remapping `Ball` to `White`. Kept the shared orange `Ball` material instead, so the hopper matches the orange balls the robot fires, the rally ball and the baskets. The handoff text said white; that was my mistake, since the game's balls are orange.
- `TrainingHallView.AddonPose`: the robot's pivot is now at the table end edge (1.37 m on a full table). The robot drill's launch point is at the model's nozzle tip (0.28 m in, 0.25 m above the top).

**Verified in Play Mode** (copy of the user's save, restored): robots on all 5 tables; close-up shows the clamp gripping the end edge and the nozzle aiming down the table; the drill ball leaves from the nozzle; 0 errors. EditMode 254/254. Not checked on the phone (*estimated* +4 draw calls per robot table before batching; 2,872 triangles each).

