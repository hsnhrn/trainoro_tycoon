# ART-014: Gym machines with moving parts, plus a cup and a dumbbell
Status: Reviewed · Owner: Codex · Written by Claude 2026-12-12

## Goal
The ANIM-003 clips pedal, row, run and lift, but the machines' parts are merged into the material meshes, so the pedals, rower seat and bar would stand still in the game. Split those parts out so the code can move them, and add the two props the clips hold.

## Inputs
- `AGENTS.md` (your rules). No Unity or C# changes, nothing in `Assets/`.
- ART-007 (`ArtSource/RoomFurniture/`) and ART-010 (`ArtSource/ClubItems/`): sources and build scripts of the machines.
- `ArtSource/Animations/Own/export/room_anims.json` and `scripts/build_room_anims.py`: the part movements and prop offsets you measured.

## Outputs
- Re-exported FBXs, same paths and names: `RoomFurniture/export/ExerciseBike.fbx`, `RoomFurniture/export/WeightBench.fbx`, `ClubItems/export/Rower.fbx`, `ClubItems/export/Treadmill.fbx`. Update the build scripts and blends to match. Keep a copy of the four old FBXs in `ArtSource/RoomFurniture/review/ART-014/before/` (git-ignored).
- New props in `ArtSource/RoomFurniture/export/`: `Cup.fbx` (≤ 150 triangles) and `Dumbbell.fbx` (≤ 200 triangles), matching the preview props in ANIM-003.
- `ArtSource/RoomFurniture/export/moving_parts.json`: per part, its node name, parent, pivot, axis and movement over the clip, in Unity axes relative to the furniture pivot.
- `ArtSource/RoomFurniture/review/ART-014/`: before / after renders, the four clips staged with the new parts, `qa.json`.

## Moving parts
| Model | New child node(s) | Movement |
|---|---|---|
| `ExerciseBike` | `ExerciseBike_Crank`, with `ExerciseBike_PedalL` and `ExerciseBike_PedalR` under it | Crank turns about its axle, one turn per 1.60 s; pedals stay level |
| `Rower` | `Rower_Seat`, `Rower_Handle` | Seat slides on the rail; handle follows the hands |
| `WeightBench` | `WeightBench_Bar` (bar and plates) | Follows the hands; rests on the rack when not in use |
| `Treadmill` | `Treadmill_Belt` | Belt surface as its own mesh, with UVs running along the belt so the code can scroll a texture |

## Specs
- **Pivots:** each part's origin is on its real axis or rest point (crank axle, pedal spindle, seat centre, grip centre).
- **Mesh children** under a part node are named `<Part>_<Material>`.
- **Nothing else changes:** pivot, outer size, look and material names at rest stay the same. Triangles may grow by at most 10 % per model, to close holes that the moving parts uncover.
- **Cup and dumbbell:** origin at the grip centre, same orientation as the offsets in `room_anims.json`. Shared flat materials, no textures.

## Done when
- [ ] Before / after renders of the four machines at rest match, apart from closed holes.
- [ ] Each part moves through its whole clip in the staged renders without passing through the machine or leaving the hands or feet (limit 2 cm).
- [ ] `qa_check.py` (game profile) reports 0 errors on all six models.
- [ ] `moving_parts.json` is complete and the Result section is filled in.

## Notes for running Blender
**The PC has limited memory, and Unity may be open.** Run one headless Blender at a time and make sure it exits.

## Result (Codex fills in)

### Files

- Updated [RoomFurniture.blend](../../ArtSource/RoomFurniture/RoomFurniture.blend) (357,636 bytes) and [ClubItems.blend](../../ArtSource/ClubItems/ClubItems.blend) (416,303 bytes). The four machine exports and the two new held props are linked below.
- Updated the [RoomFurniture builder](../../ArtSource/RoomFurniture/scripts/build_furniture.py) and [ClubItems builder](../../ArtSource/ClubItems/scripts/build_club_items.py). Both pack render scripts and the ClubItems FBX check now traverse the part hierarchy. The [targeted builder](../../ArtSource/RoomFurniture/scripts/build_moving_parts.py) updates the six assets in the existing packs.
- [moving_parts.json](../../ArtSource/RoomFurniture/export/moving_parts.json) (56,451 bytes) records seven part nodes with their parents, furniture-relative pivots and motion in Unity axes. It includes the ANIM-003 hand offsets for the held props.
- The four original FBXs are in [before/](../../ArtSource/RoomFurniture/review/ART-014/before/). All four were byte-compared with the originals before export and their SHA-256 hashes matched the original Git LFS pointers. [qa.json](../../ArtSource/RoomFurniture/review/ART-014/qa.json) (61,354 bytes) records the measurements and Blender QA results.

Run the targeted builder with Blender `-b -noaudio -t 2 --python-exit-code 1 -P <script>`, then run the [review script](../../ArtSource/RoomFurniture/scripts/review_moving_parts.py) with the same flags and `-- --check --render`. Use a clean Blender user config for these static mesh and bake reads if the portable add-ons try to write to a read-only config.

### Measurements

Dimensions are width × depth × height in metres. All six models use flat materials and contain zero textures.

| FBX | Triangles before → after | Materials | Dimensions (m) | Bytes before → after | Rest comparison |
|---|---:|---:|---|---:|---|
| [ExerciseBike](../../ArtSource/RoomFurniture/export/ExerciseBike.fbx) | 1,756 → 1,756 | 3 | 0.500 × 1.000 × 1.150 | 117,356 → 129,436 | [Two views](../../ArtSource/RoomFurniture/review/ART-014/ExerciseBike_rest.png) |
| [WeightBench](../../ArtSource/RoomFurniture/export/WeightBench.fbx) | 1,540 → 1,540 | 3 | 1.400 × 1.300 × 1.248 | 88,812 → 96,716 | [Two views](../../ArtSource/RoomFurniture/review/ART-014/WeightBench_rest.png) |
| [Rower](../../ArtSource/ClubItems/export/Rower.fbx) | 1,740 → 1,740 | 4 | 2.200 × 0.550 × 0.604 | 108,716 → 123,180 | [Two views](../../ArtSource/RoomFurniture/review/ART-014/Rower_rest.png) |
| [Treadmill](../../ArtSource/ClubItems/export/Treadmill.fbx) | 1,164 → 1,164 | 4 | 0.800 × 1.800 × 1.443 | 90,396 → 95,372 | [Two views](../../ArtSource/RoomFurniture/review/ART-014/Treadmill_rest.png) |
| [Cup](../../ArtSource/RoomFurniture/export/Cup.fbx) | 124 / 150 budget | 1 | 0.064 × 0.064 × 0.093 | 21,676 | |
| [Dumbbell](../../ArtSource/RoomFurniture/export/Dumbbell.fbx) | 192 / 200 budget | 2 | 0.104 × 0.104 × 0.193 | 27,068 | |

### QA

- Re-imported all six exports and ran `qa_check.py` with the game profile. All six had 0 errors, 0 boundary edges and 0 non-manifold edges. The 19 UV warnings are for stacked projections on flat-colour geometry. The two floor warnings are for the handheld origins, with lowest points at −0.0465 m and −0.0965 m. The treadmill’s 10 top-deck triangles share a longitudinal V projection with a 1.514 m repeat.
- Inspected both views of all four parked machines. Six of eight before/after image pairs matched pixel for pixel. The largest RGB channel difference in the other two was 1 level out of 255. The largest re-imported vertex displacement was 0.06 µm, and the material names and colours matched. The moving parts were already closed meshes, so the four triangle counts stayed the same.
- Inspected both views on all four motion sheets. Sampled the re-imported geometry at every source frame and half-frame, for 422 transform and contact samples. The only moving machine intersections were at the bike axle and pedal spindle joints and at the rower seat carriage against its rail.
- Measured nearest hand-to-grip gaps against the final prop FBXs with Member_A and the published offsets. The cup’s maximum was 0.09 mm across 43 fully held frames. The dumbbell’s maximum was 0.15 mm across 86 frames per hand.
- Rebuilt both complete packs in a scratch directory. The RoomFurniture furniture set passed its build gate at 13,696 triangles across nine models, plus the two held props. ClubItems passed its build gate at 18,524 triangles and its FBX round-trip check on all 14 models. Both pack overhead review renders completed and were inspected.

| Staged clip | Duration | Samples | Largest contact gap | Largest sampled inward depth |
|---|---:|---:|---:|---:|
| [Bike](../../ArtSource/RoomFurniture/review/ART-014/TT_Gym_Bike_contact_sheet.png) | 1.60 s | 81 | 16.8 mm | 18.7 mm |
| [Rower](../../ArtSource/RoomFurniture/review/ART-014/TT_Gym_Row_contact_sheet.png) | 2.60 s | 131 | 12.9 mm | 16.4 mm |
| [Bench press](../../ArtSource/RoomFurniture/review/ART-014/TT_Gym_BenchPress_contact_sheet.png) | 3.20 s | 161 | 15.3 mm | 11.8 mm |
| [Treadmill](../../ArtSource/RoomFurniture/review/ART-014/TT_Gym_Treadmill_contact_sheet.png) | 0.96 s | 49 | 16.6 mm | 5.5 mm |

Use the bike character position in `moving_parts.json`. Its Unity Y is 0.0035 m above the original ANIM-003 placement, which brought the deepest saddle contact from 22.2 mm down to 18.7 mm. The bike crank turns once per cycle and the pedals counter-rotate. The rower handle and bench bar start the clips clear of their parked positions. The treadmill is staged at 1.245 m/s rearward with a review-only stripe texture.

### Sources and open checks

- Reused the original ART-007 ExerciseBike and WeightBench and ART-010 Rower and Treadmill builder geometry and materials. The review uses the existing ANIM-003 `RoomAnims.blend` Member_A bakes, `room_anims.json` and `build_room_anims.py`. The held props reuse the dimensions and colours of the original ANIM-003 preview geometry. All new geometry and review markers are original work.
- Unity import and Humanoid retargeting, runtime rack and dock transitions, the runtime treadmill material scroll, prop pickup and release, fit on other body variants and Android remain unchecked.
- A retry started before a stalled Blender launch had fully exited. The stalled launch was interrupted. Subsequent build, QA and render processes ran serially and exited.

## Review (Claude, 2026-12-13)
**Accepted.** Not in the game yet.
- **Files re-checked** in a clean headless Blender: `qa_check.py` (game profile, UV checks off) gives 0 errors on all six models. The four machines keep the same size, triangle count and materials as the backed-up originals. All seven part nodes exist under the right parents.
- **Renders looked at:** before / after views of the four machines look identical. In the staged clips the pedals, seat, handle, bar and belt follow the hands and feet.
- **Taken from the Result, not re-measured:** contact gaps (largest 16.8 mm), inward depth (largest 18.7 mm), prop offsets.
- **For integration:**
  - The prefab build must keep the part nodes separate, not merge them by material.
  - Use the bike position from `moving_parts.json` (Y 0.0035), not the one in `room_anims.json`.
  - Check the crank's turning direction in Unity; a wrong axis sign would pedal backwards.
  - The belt needs a striped texture, or the scroll can't be seen.
  - Rower handle and bench bar start away from their rest positions, so blend them in and out.
- **Open:** Unity import, fit on the other bodies, phone.
