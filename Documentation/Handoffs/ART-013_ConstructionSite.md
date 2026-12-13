# ART-013: Construction site: scaffolding, site props, hard hat, hammer, two builder clips
Status: Reviewed · Owner: Codex · Written by Claude 2026-12-11 · Feature CON-001

## Goal
Rooms, wall runs and hall upgrades take days to build. Today the player only sees a 1 m grey wall stub and a text line. With CON-001 a site **looks and sounds like building work**:
- the walls rise day by day behind scaffolding;
- the site is fenced off, with a brick pallet, a turning cement mixer, a wheelbarrow and a sign showing the progress;
- builders in hard hats hammer and plaster at the walls.

Claude writes all the code (rising walls, placing the props, the builders, dust, sounds) with placeholder boxes first. These models and clips replace the placeholders.

## Where the game shows them
- **Sites:**
  - a room or wall run on a plot beside the hall or on the hall floor (3 × 3 m up to 8 × 12 m);
  - a hall upgrade, where scaffolding stands along the hall's outside walls.
- **Camera:** the tycoon camera is 8–30 m away, 35–50° down. In walk mode the player can stand 2–4 m from a builder.
- **Builders:** 1–4 at a time, the existing maintenance worker bodies **Staff_A / Staff_B** (CHAR-007), wearing the hard hat.

## Inputs
- `AGENTS.md` (your rules). No Unity or C# changes.
- Props pipeline: ART-010 / ART-011 in `ArtSource/ClubItems/` and `ArtSource/RepairProps/` (shared materials, build scripts, QA, root / child naming).
- Held-item convention: ART-011 `Spanner` (pivot at the grip, along +Z).
- Clips pipeline: ANIM-001 in `ArtSource/Animations/Own/` (the Member_A `game_engine` rig, 25 fps, Unity humanoid retarget, in place, the checks).
- Staff bodies for pose checks: `ArtSource/Characters/Staff_A.blend`, `Staff_B.blend` (read only).

## Outputs (all under `ArtSource/ConstructionSite/`, nothing in `Assets/`)
1. `export/<Model>.fbx` for each model below.
   - The root is named `<Model>`, with one child per material: `<Model>_<Material>`.
   - `CementMixer` has its drum as a **separate child** `CementMixer_Drum` (any materials under it), pivoted on the drum's spin axis, so the code can turn it.
2. Clips: `ArtSource/Animations/Own/export/Member_A@TT_Build_Hammer.fbx` and `Member_A@TT_Build_Plaster.fbx`. Build script and blend under `ArtSource/Animations/Own/`, as in ANIM-001; don't modify the existing clips or blends.
3. Reproducible build script(s) under `scripts/` and the saved `ConstructionSite.blend`.
4. `review/` (git-ignored):
   - front, three-quarter and top views of each model;
   - one **game view** of a 6 × 5 m site, 40° down from 12 m:
     - walls half up (1.6 m) with scaffolding along two sides;
     - barriers across the open side;
     - the pallet, mixer, wheelbarrow and sign inside;
     - a Staff_A in the hard hat holding the hammer;
   - a contact sheet per clip (front and side, about 8 frames) with a wall plane 0.5 m in front of the root;
   - `qa.json`: triangles, materials and measured sizes per model; for the clips, the ANIM-001 checks (length, foot drift, loop seam, hand reach).

## Models
| Model | Size (m) | What | Notes |
|---|---|---|---|
| `ScaffoldBay` | 2.0 L × 0.75 D × 2.0 H | One bay, one lift of tube scaffolding: 4 standards (vertical tubes), ledgers and transoms, one diagonal brace, wooden boards on top, toe board | **Stackable:** a second bay placed 2.0 m higher continues the standards seamlessly. Bays also join end to end along X. Pivot at floor level, at the **wall-side** edge, centred in X; the bay extends to −Y (away from the wall). Materials `Metal`, `Wood`. ≤ 700 triangles. |
| `SiteBarrier` | 2.0 L × 0.6 D (feet) × 1.1 H | Pedestrian barrier panel: red / white plastic panel on two feet | Joins end to end along X. Pivot at floor level, centre. Materials `Accent` (red), `White`, `Rubber` (feet). ≤ 300 triangles. |
| `BrickPallet` | 1.0 × 1.0 × 0.8 H | Wooden pallet with stacked bricks or blocks, strapped | Pivot at floor level, centre. Materials `Wood`, `Brick` (new), `Rubber` (straps). ≤ 500 triangles. |
| `CementMixer` | about 1.2 L × 0.7 W × 1.3 H | Small site mixer: frame on 2 wheels with a handle, tilted drum | Drum child (see Outputs) spins about its own axis. Materials `Accent` or a new `SiteYellow`, `Metal`, `Rubber`. ≤ 1,200 triangles in total. |
| `Wheelbarrow` | about 1.4 L × 0.65 W × 0.6 H | Builder's wheelbarrow, one wheel | Pivot at floor level, centre of the footprint. ≤ 600 triangles. |
| `SiteSign` | 1.0 W × 1.5 H (board 1.0 × 0.6, its centre at 1.15 m) | Sign board on 2 legs, front towards −Y | The board face is a **plain light panel** with a yellow / black hazard border. The game writes the room name, days left and a progress bar on it, so no text on the model. State the face rectangle (local coordinates) in the Result. ≤ 250 triangles. |
| `HardHat` | standard size | Safety helmet, `SiteYellow`, small brim | **Pivot and orientation:** origin where it sits on the head bone `Head` of the game_engine rig (state the local offset), front along +Z. Check it on Staff_A and Staff_B (render). ≤ 400 triangles. |
| `Hammer` | about 0.32 long | Claw hammer: steel head, wooden or rubber grip | Held like the ART-011 spanner: origin at the **centre of the grip**, head along +Z, the strike face towards +Y. ≤ 250 triangles. |

### Materials and budgets
- **Reuse the shared materials:** `Metal`, `Wood`, `Rubber`, `White`, `Accent`.
- **New materials:**
  - `Brick`: warm red-brown, a flat colour, or a 256 px tiling texture if you think it is needed;
  - `SiteYellow`: safety yellow, about linear (0.9, 0.6, 0.02).
- Flat colours otherwise; no textures over 256 px.
- Name each child by its material suffix exactly.
- Up to 4 sites at once (about 25 scaffold bays, 16 barriers), so keep within the triangle budgets.

## Clips (Member_A `game_engine` rig, 25 fps, in place, seamless loops; same rules and checks as ANIM-001)
| Clip | Length | What happens |
|---|---|---|
| `TT_Build_Hammer` | 3–4 s | Standing **0.5 m from a wall**, facing it. The left hand steadies something on the wall at chest height (1.2–1.4 m). The right hand swings the hammer: 3–4 strikes at the left hand's spot, then a short pause looking at the work. |
| `TT_Build_Plaster` | 4–5 s | Standing 0.5 m from the wall. The right hand sweeps a trowel or float over the wall in wide arcs between 0.9 and 1.8 m high; the left hand holds a hawk (a small board) at waist height. A weight shift between the feet. |

- Hands never pass **0.55 m** in front of the root (the wall plane is at 0.5 m; the tool may touch it).
- Feet stay planted: each foot bone moves < 1 cm, except a weight shift, which must return.
- The game holds the `Hammer` in the right hand for both clips. If you prefer, `Plaster` may use no held prop; say so.

## Done when
- [ ] The 8 FBX models exist with the root / child naming, the pivots as stated, and the triangle budgets met (`qa.json`).
- [ ] `ScaffoldBay` stacks and joins without gaps or overlaps (render 2 × 2 bays).
- [ ] The hard hat sits on both Staff bodies without clipping through the hair or head (render).
- [ ] Both clips meet the ANIM-001 checks: length, 25 fps, one action each, bone names match the rally export, foot drift, loop seam, and hand reach ≤ 0.55 m.
- [ ] The game-view render is in `review/`.
- [ ] The Result section is filled in: files, numbers, pivots and offsets (hard hat, sign face rectangle, drum axis), and open issues.

## Notes for running Blender
**The PC has limited memory, and Unity is open.** Run **one Blender process at a time**, headless, and make sure it exits when the step is done.

## Result (Codex fills in)

Built eight original props and two in-place builder loops. Use the hammer with `TT_Build_Hammer` and leave both hands free for `TT_Build_Plaster`. The latter poses the left hand to support a hawk.

### Files written

- `ArtSource/ConstructionSite/ConstructionSite.blend`, `scripts/build_construction_site.py`, and `scripts/render_construction_reviews.py`. The prop blend is 149,633 bytes.
- `ArtSource/ConstructionSite/export/{ScaffoldBay,SiteBarrier,BrickPallet,CementMixer,Wheelbarrow,SiteSign,HardHat,Hammer}.fbx`.
- `ArtSource/Animations/Own/ConstructionAnims.blend`, `scripts/build_construction_anims.py`, and `export/Member_A@TT_Build_Hammer.fbx` / `export/Member_A@TT_Build_Plaster.fbx`.
- `ArtSource/ConstructionSite/review/` holds `qa.json`, the build and render logs, front / three-quarter / top views, `ScaffoldBay_2x2.png`, helmet fit views, `ConstructionSite_Game_12m.png`, and both eight-frame front / side contact sheets. The front contact-sheet view cuts away the wall surface and retains its edges. The side view shows the complete wall plane.

### Prop measurements

Sizes are Blender X × Y × Z in metres. Flat materials use zero textures.

| Model | Size (m) | Triangles / budget | Materials | FBX bytes |
|---|---:|---:|---|---:|
| `ScaffoldBay` | 2 × 0.75 × 2 | 340 / 700 | Metal, Wood | 23,628 |
| `SiteBarrier` | 2 × 0.6 × 1.1 | 252 / 300 | Accent, Rubber, White | 24,972 |
| `BrickPallet` | 1 × 1 × 0.8 | 492 / 500 | Brick, Rubber, Wood | 26,620 |
| `CementMixer` | 1.1303 × 0.706 × 1.2751 | 1,040 / 1,200 | Metal, Rubber, SiteYellow | 46,492 |
| `Wheelbarrow` | 1.3255 × 0.65 × 0.596 | 380 / 600 | Metal, Rubber | 27,228 |
| `SiteSign` | 1 × 0.32 × 1.45 | 240 / 250 | Metal, Rubber, SiteYellow, White | 27,980 |
| `HardHat` | 0.236 × 0.353 × 0.157 | 316 / 400 | SiteYellow | 22,428 |
| `Hammer` | 0.037 × 0.3185 × 0.165 | 240 / 250 | Metal, Wood | 23,420 |

- `ScaffoldBay` starts at floor Z = 0 and extends from the wall edge toward −Y. Use 2.000 m spacing along X and 2.000 m per lift in Z. Each end contributes a half standard at the module boundary. The two halves meet along X and their vertical sections align at the lift seam. Adjacent deck and toe boards have 6 mm and 10 mm shadow gaps respectively.
- `CementMixer_Drum` is an empty with its own material children. Blender root-local pivot is **(0.075, 0, 0.906) m** and axis is **(0.669981, 0, 0.742379)**. Rotate around the drum node's **local +Z** axis. Its FBX uses the non-baked axis preset to preserve the nested pivot and orientation.
- `SiteSign` writable face has **X ∈ [−0.448, +0.448], Y = −0.043, Z ∈ [0.902, 1.398] m** in Blender root coordinates. Its normal is −Y. Offset the game text slightly toward the front. I used the specified board size and centre, which put the board top at **1.45 m**.
- `Hammer` is 0.3185 m long. Its grip centre is the model origin, with tool-space +Z toward the head and +Y toward the strike face. Those axes correspond to −Y and +Z in the Blender prop source. The Blender review uses a fixed power grip derived from the index, middle, little finger and thumb bones. `hammer_grip` in the animation script contains the attachment transform.
- `HardHat` uses head-local +Y up and +Z forward. These correspond to Blender prop-source +Z and −Y. The game_engine head-local offset is **(0, 0.076, 0.025) m** for Staff_A and **(0, 0.072, 0.022) m** for Staff_B. Staff_A uses zero added rotation. Staff_B uses **+9° about local X**, bringing the rear brim above the bun. Both use unit scale.

### Animation checks

| Clip | Duration | Source frames at 25 fps | FBX takes / bones | FBX bytes | Max foot drift after FBX round trip | Source / FBX forward hand reach | Loop seam |
|---|---:|---:|---:|---:|---:|---:|---:|
| `TT_Build_Hammer` | 3.60 s | 1–91 | 1 / 53 | 645,788 | 6.17e-07 m | 0.4983 / 0.4989 m | 0° / 0° |
| `TT_Build_Plaster` | 4.80 s | 1–121 | 1 / 53 | 739,116 | 6.15e-07 m | 0.4842 / 0.4850 m | 0° / 0° |


- Re-imported both files and checked each against the rally FBX. The 53 bone names and parents match exactly. Both have one named take, zero root drift and no mesh. The source checks include finger endpoints and skinned hand vertices. The FBX checks use the skeleton. Each re-import adds Blender's one-frame start offset and preserves the frame count.
- Hammer strikes at **0.68, 1.28 and 2.00 s**. The centre of the strike face reaches the 0.50 m wall plane to within **0.24 mm** on all three contacts. Strike heights are **1.331–1.340 m**. The Member_A plaster sweep reaches **0.970–1.702 m** at the right hand and finger bones. Its upper reach is about 0.10 m below the nominal 1.8 m tool sweep with the chosen prop-free pose.

### Geometry QA and sources

- Opened the 2 × 2 scaffold assembly, the game view, the staff fit renders and sampled images from both contact sheets. The final game view shows the 6 × 5 m site at 12 m and 40° down. Blender BVH tests measured **0 intersecting helmet/body triangle pairs** on Staff_A and Staff_B in the fit views, and **0** on Staff_A in the impact pose.

- All eight props passed `qa_check.py --profile game` with zero errors. Warnings cover hidden mating faces in `SiteBarrier` (6 pairs), `CementMixer` (48), `SiteSign` (20) and `Hammer` (1). The hat and hammer have attachment pivots, so QA records their lowest points below Z = 0. The prop FBXs re-imported with matching hierarchy, material suffixes, triangle counts and vertex positions. The maximum re-imported vertex position difference was 0.18 µm. The mixer drum pivot and spin axis also survived the round trip.
- The unchanged `Member_A_Mesh` in the 1,008,323-byte review blend inherits the ANIM-001 QA errors (352 vertices over four weight influences and 41 coplanar overlap pairs) and warnings (15.67% UV overlap, 18 wire edges and three back-to-back pairs). The animation FBXs contain only the armature.
- Original prop geometry and motion keys. Reused the ART-010 / ART-011 modelling helpers and shared flat materials. Used the read-only `Member_A.blend`, rally FBX and `Staff_A.blend` / `Staff_B.blend`. The characters carry their existing MakeHuman/MPFB CC0 base meshes, game_engine rig and atlases. ANIM-001 records Member_A's CC0 skin, sportswear, shoes, hair, eyebrows and eyes. CHAR-007 records Staff_A / Staff_B's CC0 skin, workwear bases, shoes, hair, eyebrows and eyes. The game review tints Staff_A using its existing `Staff_A_ClothMask.png`. No new external sources.

### Rebuild

Run each command after the previous Blender process exits.

```bash
blender_art=/media/hsn548/F2BAA4BCBAA47F2B/AI_Tools/Blender/blender-5.2.3-linux-x64/blender
"$blender_art" -b -t 2 --python-exit-code 1 -P ArtSource/ConstructionSite/scripts/build_construction_site.py
"$blender_art" -b -t 2 --python-exit-code 1 -P ArtSource/Animations/Own/scripts/build_construction_anims.py
"$blender_art" -b -t 2 --python-exit-code 1 -P ArtSource/ConstructionSite/scripts/render_construction_reviews.py
```

Final headless Blender build and render jobs ran serially and exited successfully. A superseded game render was stopped and rerun. Unity import, Humanoid retargeting on the live controller and device checks remain with Claude.

## Review (Claude, 2026-12-11)
**Reviewed: accepted.** Integration in Unity is next (CON-001).
- **QA re-run:** imported the 8 exported FBXs into a clean headless Blender and ran `qa_check.py --profile game`. **0 errors** on all 8; triangles and materials match the Result (Scaffold 340, Barrier 252, Pallet 492, Mixer 1,040, Wheelbarrow 380, Sign 240, HardHat 316, Hammer 240).
- **Renders looked at:**
  - the 12 m game view reads clearly as a building site;
  - mixer, sign, wheelbarrow, pallet, hammer and the 2 × 2 scaffold views are good;
  - the hard hat on Staff_A / Staff_B sits on the head without clipping (side views);
  - both clips' contact sheets: the hammer strikes land at the 0.5 m wall plane, and the plaster sweep reads well from the side.
- **Notes for integration:**
  - `TT_Build_Plaster` is prop-free (the hammer is only held in `TT_Build_Hammer`);
  - hard-hat offsets per body are in `qa.json`;
  - the mixer drum spins about its node's local +Z;
  - the sign face rectangle is in the Result.
- **Open:** listening in Unity, spatial playback, humanoid retargeting on the live controller, the phone.
