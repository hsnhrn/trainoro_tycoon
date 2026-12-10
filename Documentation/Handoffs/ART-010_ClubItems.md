# ART-010: Club items (vending, lounge, screens, office tech, gym, hall sport)
Status: Done (Codex), awaiting Claude review

## Goal
The player can now buy 14 club items that change the game: vending machines and a pro-shop rack earn money, sofas and water coolers make members happier, a TV brings more café guests, screens and an LED scoreboard bring visitors and sponsor money, and new gym machines raise training quality. People walk up to the vending machines, sit on the sofas, run on the treadmill and so on.

Today all 14 are coloured placeholder boxes. Make real, game-ready models in the same style as ART-003 and ART-007: a clean, modern community sports club, flat colours, readable from the game's overhead camera.

## Inputs
- **Style and conventions:**
  - `ArtSource/RoomFurniture/` (ART-007: `scripts/build_furniture.py`, `export/*.fbx`, `review/`);
  - `ArtSource/Annex/` (ART-003 mesh builder and shared palette).
- **Placeholder sizes:** `Assets/Trainoro/Scripts/Editor/RoomPlaceholderItems.cs`, the array `ClubPlaceholderItems` (read only). The table below repeats the sizes.
- **Blender 5.2.3:** `/media/hsn548/F2BAA4BCBAA47F2B/AI_Tools/Blender/blender-5.2.3-linux-x64/blender` (headless).

## Outputs (all under `ArtSource/ClubItems/`, nothing in `Assets/`)
1. `export/<Model>.fbx` for each of the 14 models below. The root is named `<Model>`, with children `<Model>_<Material>`, one child per material.
2. Reproducible build script(s) under `scripts/`, and the saved `ClubItems.blend`.
3. Review renders in `review/`:
   - front, three-quarter and top views of each model;
   - one **overhead game view** of all 14 side by side (about 45° down, 5 m away).
4. A short QA report (`review/qa.json`) with triangles, materials, measured sizes and the bold positions, per model.

## Conventions (identical to ART-007)
- **Pivot:** at floor level, centred on the width (X), at the **back edge** in depth. The model runs from y = 0 at the back towards the front.
- **Front:** faces **−Y** in Blender. Height is along Z. Metres, applied scale.
- **Depth** below is measured from the back edge (positive towards the front).
- **Wall items** (`WallTv`, `InfoScreen`): the back is flat at y = 0 and the model hangs at its real height. The pivot stays on the floor (z = 0) below the item; there is no geometry near the floor.
- **Back-to-wall items:** the vending machines, the pro-shop rack, the filing cabinet and the water cooler stand against a wall, so keep their backs flat.

## The 14 models
Keep the overall size within ±5 cm of the size given. Positions in **bold** must match, because the game puts people there.

| Model | Size W × D × H (m) | What | Notes |
|---|---|---|---|
| `VendingDrinks` | 0.9 × 0.8 × 1.85 | Cold-drinks vending machine | Club-red body (`Accent`), a large glass front showing rows of bottles and cans as simple shapes, a small keypad and coin panel on the right, a pick-up flap at the bottom. **People stand 0.45 m in front of it.** |
| `VendingSnacks` | 0.9 × 0.8 × 1.85 | Snack vending machine | Dark body. Glass front with spiral rows of snack packets (simple coloured blocks), a keypad panel, a pick-up flap. It must look clearly different from the drinks machine. |
| `LoungeSofa` | 2.0 × 0.9 × 0.85 | 3-seat lounge sofa | Seat top at **h 0.45**, seat cushions from depth ~0.2 to 0.9, back cushions at depth 0–0.25, arms on both ends. **Three seats centred at x = −0.6, 0, +0.6.** Use `LoungeFabric`. Open or short legs. |
| `WallTv` | 1.25 × 0.07 × 0.72 | Flat TV, wall-mounted | Screen centre at **h 1.75**, so the bottom edge is at about 1.39. Thin bezel, a plain dark screen (`Screen`), wall bracket at the back. |
| `ComputerDesk` | 1.2 × 1.2 × 1.15 | Desk with computer and office chair | Desk 1.2 × 0.65 at h 0.74 (depth 0–0.65), a monitor at depth ~0.15, keyboard and mouse, a PC tower under the right side. **Office chair centred at depth 0.95**, seat h 0.45, facing the desk (+Y). |
| `InfoScreen` | 0.62 × 0.06 × 1.06 | Portrait info display, wall-mounted | Centre at **h 1.55**. A dark screen with a slim frame. It may show plain coloured blocks (timetable bars), **no text.** |
| `FilingCabinet` | 0.47 × 0.62 × 1.32 | 4-drawer metal filing cabinet | Drawer fronts with handles and label slots (no text). |
| `ProShopRack` | 1.2 × 0.5 × 1.8 | Pro-shop display unit | Back panel; 3 shelves with table tennis bats (simple paddle shapes, red/black faces), ball boxes, rubber packs and a shirt on a hook; a low base. Use `Accent` for the club colour. |
| `Treadmill` | 0.8 × 1.8 × 1.45 | Treadmill | Running deck from depth ~0.1 to 1.6 with the belt top at **h 0.26**. Uprights and console at the **front** (depth ~1.55–1.7), side handrails. **People stand on the belt at depth ~0.9 facing the console** and step on from the back. |
| `Rower` | 2.2 × 0.55 × 0.6 | Rowing machine | Long axis along **X**. Flywheel housing at the **+X end**, monorail along X, foot plates at x ≈ +0.5, sliding seat at **x = −0.45, h 0.42–0.45**, a support leg at the −X end. People sit on the seat facing +X. |
| `DumbbellRack` | 1.3 × 0.5 × 0.9 | Two-tier dumbbell rack | Metal frame with ~10 pairs of hexagonal dumbbells. **People stand in front** (depth > 0.5). |
| `WaterCooler` | 0.33 × 0.33 × 1.4 | Bottled water cooler | White cabinet with a blue water bottle on top (`Water`, slightly transparent is optional) and a tap with a small drip tray at h ~0.85. |
| `Scoreboard` | 1.6 × 0.45 × 2.2 | Freestanding LED scoreboard | Two legs with floor feet, a big panel 1.6 × 0.8 at h 1.35–2.15 with a dark LED face (`Screen`). It may show simple coloured digit blocks or two score boxes, **no text, logos or real brands.** |
| `UmpireChair` | 0.7 × 0.9 × 1.7 | Table tennis umpire's chair | Tall 4-leg frame, seat at h ~1.1, a back rest, a small score desk in front at h ~1.3, two foot rungs/steps. |

## Materials and budgets
- **Reuse the shared materials:** `Metal`, `Wood`, `Rubber`, `White`, `LoungeFabric`, `Screen`, `Glass`, plus ART-007's `CafeFabric` and `GymMat`.
- **New materials:** at most these 2:
  - `Accent`: club red, about linear (0.72, 0.16, 0.13);
  - `Water`: light blue.
- **Per model:**
  - ≤ 4 materials;
  - no textures (flat colours only);
  - **name each child by its material suffix exactly** (`_Metal`, `_Accent`…). Unity maps parts by suffix and warns on unknown ones.
- **Triangles:**
  - wall screens, filing cabinet and water cooler ≤ 800 each;
  - every other model ≤ 2,500;
  - total for the 14 ≤ 22,000.
- **No text, no logos, no real brands** anywhere, including the screens, packets, bottles and bats.
- **Clean mesh:** run `blender-asset-qa`. Normals point outward; no floating parts and no z-fighting; closed shapes; nothing below the floor (z ≥ 0).
- **Process:** headless Blender, **one process at a time, and make sure it exits.** Unity is open and memory is limited (earlier runs were killed for lack of memory).

## Done when
- [ ] 14 FBX files in `ArtSource/ClubItems/export/`, with roots and children named as above.
- [ ] Sizes within ±5 cm. The bold positions match, and are measured in `qa.json`: sofa seats, chair, treadmill belt, rower seat, screen heights.
- [ ] Budgets met (triangles and materials per model listed in the Result).
- [ ] Review renders, including the overhead game view, read clearly as what each item is. The two vending machines are easy to tell apart.
- [ ] QA clean; every Blender process exited.

## Result (Codex fills in)

### Files written

- `ArtSource/ClubItems/ClubItems.blend` contains all 14 source models (413,706 bytes).
- `ArtSource/ClubItems/export/<Model>.fbx` contains 14 Unity-preset FBXs (1,133,688 bytes total).
- `ArtSource/ClubItems/scripts/` contains `build_club_items.py`, `render_reviews.py`, and `check_exports.py`. The build script includes the 14-model spec.
- `ArtSource/ClubItems/review/` contains 42 front, three-quarter, and top PNGs at 640 × 550, plus `Overhead_Game_View.png` at 3840 × 600 (14,854,939 PNG bytes total). The overhead render shows the 14 items side by side from 5 m at 45° down.
- `ArtSource/ClubItems/review/qa.json` contains measured bounds, materials, landmarks, and validation results. The repo's existing ignore pattern covers `review/`. The report and PNGs are present locally.

### Measured budgets

| Model | W × D × H (m) | Triangles | Materials | FBX bytes |
|---|---:|---:|---:|---:|
| `VendingDrinks` | 0.9 × 0.8 × 1.85 | 2,008 | 4 | 114,172 |
| `VendingSnacks` | 0.9 × 0.8 × 1.85 | 2,304 | 4 | 118,236 |
| `LoungeSofa` | 2 × 0.9 × 0.85 | 952 | 2 | 63,884 |
| `WallTv` | 1.25 × 0.0725 × 0.72 | 176 | 3 | 32,476 |
| `ComputerDesk` | 1.2 × 1.2 × 1.15 | 1,984 | 4 | 106,364 |
| `InfoScreen` | 0.62 × 0.067 × 1.06 | 396 | 4 | 45,340 |
| `FilingCabinet` | 0.47 × 0.639 × 1.32 | 760 | 3 | 51,324 |
| `ProShopRack` | 1.2 × 0.5 × 1.8 | 2,160 | 4 | 117,404 |
| `Treadmill` | 0.8 × 1.8 × 1.44266 | 1,164 | 4 | 90,396 |
| `Rower` | 2.2 × 0.55 × 0.6035 | 1,740 | 4 | 108,716 |
| `DumbbellRack` | 1.3 × 0.5 × 0.896 | 1,968 | 2 | 78,524 |
| `WaterCooler` | 0.33 × 0.33 × 1.4 | 780 | 4 | 66,204 |
| `Scoreboard` | 1.6 × 0.45 × 2.2 | 1,176 | 4 | 72,812 |
| `UmpireChair` | 0.7 × 0.887 × 1.7 | 956 | 3 | 67,836 |
| **Total** | | **18,524** | **49 mesh children** | **1,133,688** |

All dimensions are within 5 cm of target. Each model uses 2–4 flat-colour materials and zero textures. The maximum measured dimensional difference is 0.019 m on the filing cabinet depth.

### Placement and QA

- Both vending cases are 0.800 m deep. The stand point is 1.250 m from the back, 0.450 m beyond the mesh front. Sofa seat tops are at 0.450 m, with centres at x = −0.600, 0, and +0.600 m. The desk chair centre is at depth 0.950 m with a 0.450 m seat top and faces +Y.
- The wall TV and info display centres are at 1.750 and 1.550 m. The treadmill stance at depth 0.900 m sits on a 0.260 m belt, with the console centred at depth 1.569 m. The rower seat is at x = −0.450 m and h = 0.439 m, facing +X. Its flywheel is at x = +0.837 m. The dumbbell stance is at depth 0.900 m.
- `blender-asset-qa` game profile passed 14/14 with zero errors, zero boundary or nonmanifold edges, and zero flagged floating parts or z-fighting. Remaining warnings are 38 intentional overlaps from the inherited projected UVs on textureless materials and floor-height notices for the wall TV (1.39 m) and info screen (1.02 m). Both wall pivots are at floor height.
- Blender re-import passed 14/14 for root names and floor origins, material child names and hierarchy, mesh bounds, and triangle parity. All 43 PNGs opened at the expected dimensions. Front, three-quarter, top, and overhead views were reviewed visually. The red cabinet shows drink bottles and cans, and the dark cabinet shows snack packets and coils.
- Headless Blender ran one process at a time. The final build, FBX check, and render each exited with code 0. Portable Blender reported a read-only MPFB log and desktop thumbnail-cache write failure. The FBXs, blend, JSON, and review PNGs were verified.

### Sources and integration

- All 14 meshes were modelled procedurally for this handoff. Existing project sources used were `ArtSource/RoomFurniture/scripts/build_furniture.py` (rounded pads and tubes) and `ArtSource/Annex/scripts/build_annex.py` (mesh builder and shared palette). Accent and Water are the only new material names. The build used zero external assets.
- Unity import and in-game pose checks remain for Claude review. Current room code uses 0.5 m grid footprints for visit markers. For these geometries, the room vending marker computes to 0.650 m beyond the actual mesh front, and the computer marker computes to depth 1.000 m on the seat cushion. The model landmarks follow the handoff's 0.450 m vending clearance and 0.950 m chair centre.

## Review (Claude fills in)

**Accepted** 2026-12-10 (Claude).

**Checked**
- `git status`: Codex wrote only under `ArtSource/ClubItems/` and this Result. All the outputs are present: 14 FBXs, `ClubItems.blend`, 3 scripts, 43 renders and `qa.json`. No Blender process was left running.
- `qa.json` matches the Result:
  - 18,524 / 22,000 triangles;
  - wall screens 176 / 396, filing cabinet 760, cooler 780 (all ≤ 800); every other model ≤ 2,304 / 2,500;
  - 2–4 materials per model, only `Accent` and `Water` new, 0 textures, 0 errors.
- **Renders:** the overhead game view and the shop icons read clearly as what each item is. The two vending machines are easy to tell apart (red with drinks, black with snacks). The style matches ART-007, with no text or brands. The info screen and scoreboard show plain blocks.
- **Blender QA:** I did not re-run it (Unity was open; one heavy process at a time). I re-checked Codex's numbers and Unity's import instead (below).

**Integration**
- "Build Room Kit" copies `export/*.fbx` into `Assets/Trainoro/Art/Models/ClubItems/` (`RoomPlaceholderItems.ImportModels`) and builds the 14 prefabs and icons. Every part mapped to a known material (0 warnings). `Accent` becomes a new `ClubAccent` material and `Water` a new `CoolerWater`; `Screen` maps to the non-emissive `RoomFurnitureDark` as in ART-007.
- **Footprints:** unchanged from the placeholders. The rower is 0.55 m deep on a 0.5 m footprint and overhangs by 2.5 cm each side, which is acceptable.
- **Codex's notes on the spots:**
  - the room vending spot is 0.65 m in front of the machine, because the footprint is 1.0 m deep for a 0.8 m case. That is fine: people must stand outside the footprint's collider;
  - the computer seat spot is 5 cm off the chair centre, which can't be seen.
- **Verified:**
  - EditMode 312/312 (from ROOM-007; no code change since);
  - **Play Mode on a copy of the user's save** (restored, cmp): all 14 real models placed in the Training Hall (hall floor, reception, gym). Screenshots: the hall floor (scoreboard, umpire chair, sofa, cooler, both vending machines), the reception (pro shop, sofa, info screen) and the gym. A person stood on the treadmill belt facing the console. 0 console errors.
- **Found:**
  - **KI-082:** wall items (info screen, TV, and the old notice board) can be placed where there is no wall. The test info screen hung in an opening.
  - A treadmill in a crowded gym with its back to a wall has no reachable step-on point. That is the layout, not a bug: people just don't use it.
- **Not verified:** a person sitting on a sofa in a room (people were busy playing during the check; it uses the café seat code); draw calls (*estimated:* up to 2 new shared materials, rooms merged by material); the phone.

