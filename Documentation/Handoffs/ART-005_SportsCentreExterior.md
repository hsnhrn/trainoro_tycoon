# ART-005: Sports-centre exterior, site props and badminton
Status: Integrated (Claude reviewed 2026-12-03) · Owner: Codex · Written by Claude 2026-12-03 · Feature SITE-001 ([Feature_SportsCentre.md](../Feature_SportsCentre.md), DR-037)

## Goal
The club hall now stands in a small sports centre: a badminton wing next door, a car park with cars coming and going, a road, trees and a club sign. Claude built all of it as a blockout of boxes, spheres and cylinders. Replace the blockout with **realistic, low-poly** models and tileable textures, so the place reads as a real modern sports centre from the game's orbiting camera (about 45° down, 10–30 m away, on a phone).

The building's walls and roofs stay procedural, because the cutaway code needs exact wall pieces. For those, deliver **tileable textures**, not models.

## Inputs
- **Look at the blockout:** Unity scene `Assets/Trainoro/Scenes/TrainingHall.unity`, root `TrainingHall/Surroundings`. The builder is `Assets/Trainoro/Scripts/Editor/SurroundingsBuilder.cs`; read it for sizes and positions, but don't edit it.
- **Builder conventions:** `ArtSource/Equipment/scripts/kit.py` (one child mesh per material, `<Model>_<Material>`) and the FBX export settings in `ArtSource/Equipment/scripts/build_robot.py` (`axis_forward='-Z'`, `axis_up='Y'`, unit scale).
- **Material names Unity maps (use only these):**
  - existing: `Metal`, `White`, `Rubber`, `Net`, `Wood`, `Glass`;
  - new with SITE-001: `Facade`, `Roof`, `Grass`, `Asphalt`, `Pavement`, `Bark`, `Leaves`, `CarPaint`, `CarGlass`, `CourtGreen`, `LampHead`.
  - Ask in the Result if you need another one.
- **Real sizes:**
  - car about 4.3 × 1.8 × 1.45 m;
  - parking bay 2.5 × 5 m;
  - lamp post 6 m;
  - badminton net 1.55 m at the posts, court 13.4 × 6.1 m;
  - shuttle about 8.5 cm long;
  - badminton racket 0.67 m.

## Outputs (all under `ArtSource/Environment/`, nothing in `Assets/`)
1. **`export/*.fbx`**, one file per model. Root named after the model; children named `<Model>_<Material>`.
   - `Car_Hatchback`, `Car_Saloon`, `Car_Estate`: 3 shapes sharing the materials `CarPaint` (Unity tints it), `CarGlass` (windows **and** tyres, so a dark colour) and `Metal`.
   - `Tree_Deciduous_A`, `Tree_Deciduous_B`, `Tree_Conifer`: `Bark` + `Leaves`.
   - `Hedge_2m`: a 2 m straight segment that tiles end to end, `Leaves`.
   - `LampPost`: 6 m, single arm, `Metal` + `LampHead`.
   - `BikeRack`: 5 bikes' worth of hoops, no bikes, `Metal`.
   - `Bench_Outdoor`: `Wood` + `Metal`.
   - `Canopy_Entrance`: 1.5 × 2.8 m flat canopy over a 1.8 m door, top at 2.9 m, with 2 posts, `Roof` + `Metal`.
   - `Sign_Club`: a 3.6 × 1.4 m board on 2 posts with a frame, and **no text** (Unity draws the text on a flat area on the south face, 0.14 m in front of the post line), `Roof` + `Metal`.
   - `GlassLink`: a 3 × 1.3 × 3 m glass corridor (2 glass walls, a roof slab, thin mullions), `Glass` + `Roof` + `Metal`.
   - `Badminton_NetPosts`: posts on round bases plus the net, 6.1 m between posts, `Metal` + `Net` + `White` (top tape).
   - `Badminton_Racket`: `Metal` + `White` (strings as one flat face).
   - `Shuttle`: `White` + `Wood` (cork).
2. **`textures/`**: tileable 512 × 512 PNG base-colour maps (+ an optional normal map, OpenGL) for the procedural surfaces. These surfaces are UV-mapped in **metres** (1 UV = 1 m), so state each tile's real size in the Result:
   - `T_Facade`: modern sports-hall cladding, for example vertical metal panels or rendered blocks with a plinth band (about 2 m tile).
   - `T_Roof`: flat roof membrane or gravel (4 m tile).
   - `T_Asphalt` (4 m), `T_Pavement` (paving slabs, 2 m), `T_Grass` (4 m), `T_CourtGreen` (sports floor, 4 m).
3. **The scripts** that build everything (reproducible, headless) and a saved `.blend`.
4. **Review renders** in `review/art005/`:
   - per model: front, side, 3/4;
   - **one site shot**: 2 cars in bays, a tree, a lamp and the sign together, from about 45° down at 15 m;
   - a texture sheet showing each texture tiled 3 × 3.

## Specs and budgets (mobile; the whole site is merged into few meshes)
| Item | Max triangles | Max materials | Notes |
|---|---|---|---|
| Each car | 1,200 | 3 | up to 14 on screen; wheels can be simple 8-sided cylinders |
| Deciduous tree | 400 | 2 | ~70 on the site; a low-poly clustered crown, not a sphere |
| Conifer | 250 | 2 | |
| Hedge segment | 80 | 1 | |
| Lamp post | 250 | 2 | |
| Bike rack, bench | 300 each | 2 | |
| Canopy, sign, glass link | 300 each | 3 | |
| Net + posts | 300 | 3 | |
| Racket | 150 | 2 | held in the hand, so the pivot is at the grip end |
| Shuttle | 60 | 2 | |
- **Pivots:** on the ground at the base centre (racket: the grip end; shuttle: the cork tip). The front of cars, bench, sign and canopy points along **Blender −Y**. Claude sets the import yaw, so just state it in the Result.
- **Original designs only:** no real car makes or logos, no number plates with real text, no brand shapes.
- **Clean mesh:** applied scale, outward normals, no floating parts, no z-fighting, closed shapes where visible (run the `blender-asset-qa` checks).
- **Process:** headless Blender, **one process at a time**, and make sure every process exits. Unity is open and the machine has little free memory (Unity has been OOM-killed before).

## Done when
- [ ] Every FBX above exists, with root and child names as specified and only the listed materials.
- [ ] Triangle and material counts are within budget (a table in the Result).
- [ ] The 6 textures tile seamlessly (the 3 × 3 sheet shows no seams), with their tile sizes in metres in the Result.
- [ ] Review renders, including the site shot: it reads as a real small sports centre at game distance.
- [ ] QA is clean, and every Blender process has exited.

## Result (Codex fills in)

Completed 2026-12-03. Delivered all **16 original models**, **six periodic 512 × 512 base-colour maps**, reproducible scripts, the source blend, and the requested reviews. Asset outputs are entirely under `ArtSource/Environment/`. No extra material names are needed.

### Files written
- `ArtSource/Environment/export/`: `Car_Hatchback.fbx`, `Car_Saloon.fbx`, `Car_Estate.fbx`, `Tree_Deciduous_A.fbx`, `Tree_Deciduous_B.fbx`, `Tree_Conifer.fbx`, `Hedge_2m.fbx`, `LampPost.fbx`, `BikeRack.fbx`, `Bench_Outdoor.fbx`, `Canopy_Entrance.fbx`, `Sign_Club.fbx`, `GlassLink.fbx`, `Badminton_NetPosts.fbx`, `Badminton_Racket.fbx`, `Shuttle.fbx`.
- `ArtSource/Environment/Environment.blend` — **234,012 bytes**. Separate named model collections laid out on a 9 × 10 m grid for source inspection. Each FBX was exported at its own zero-position pivot before arranging this source layout.
- `ArtSource/Environment/scripts/build_environment.py` — inline model specs, deterministic geometry using the existing equipment `kit.Builder`, QA, FBX export, source save, reviews and independent FBX read-back. Existing `kit.py` and `build_robot.py` were only read.
- `ArtSource/Environment/scripts/run_blender.py` — sequential subprocess runner; waits for each exit before the next stage, records return codes/times and terminates any timed-out child.
- `ArtSource/Environment/scripts/make_textures.py` — original seeded periodic texture synthesis (numpy + Pillow), manifest and 3 × 3 tile sheets.
- `ArtSource/Environment/scripts/make_review_index.py` — overview contact sheet and delivery completeness checks.
- `ArtSource/Environment/textures/`: `T_Facade.png`, `T_Roof.png`, `T_Asphalt.png`, `T_Pavement.png`, `T_Grass.png`, `T_CourtGreen.png`, `texture_manifest.json`.
- `ArtSource/Environment/review/art005/`: for **each** model, `<Model>_front.png`, `<Model>_right.png`, `<Model>_three_quarter.png` (512²) plus `<Model>.png` (1,024² contact sheet): **48 individual views + 16 sheets**.
- Additional reviews: `models_overview.png` (1,800 × 1,900), `site_overhead.png` (1,500 × 1,100), `textures_tiled_3x3.png` (4,768 × 3,312; native-resolution 3 × 3 samples), `textures_tiled_preview.png` (1,800 × 1,250).
- Reports/logs in that review directory: `metrics.json`, `qa.json`, `qa_summary.json`, `fbx_roundtrip.json`, `reviews.json`, `site_camera.json`, `delivery_check.json`, `process_runs.json`, `host_process_check.json`, `build.log`, `review.log`, `verify.log`.

### Model numbers
Dimensions below are **Blender X × Y × Z in metres**, including protrusions. Car bodies are 1.8 m wide; mirrors bring the full width to 1.964 m. Net bases extend outside the 6.1 m post-centre span.

| Model | Triangles / budget | Materials / budget | Full dimensions (m) | FBX bytes |
|---|---:|---:|---|---:|
| `Car_Hatchback` | 976 / 1,200 | 3 / 3 | 1.964 × 4.263 × 1.479 | 51,388 |
| `Car_Saloon` | 972 / 1,200 | 3 / 3 | 1.964 × 4.563 × 1.468 | 51,052 |
| `Car_Estate` | 976 / 1,200 | 3 / 3 | 1.964 × 4.683 × 1.509 | 51,404 |
| `Tree_Deciduous_A` | 212 / 400 | 2 / 2 | 3.686 × 3.514 × 6.191 | 29,852 |
| `Tree_Deciduous_B` | 212 / 400 | 2 / 2 | 3.011 × 2.793 × 6.768 | 29,740 |
| `Tree_Conifer` | 200 / 250 | 2 / 2 | 2.900 × 2.900 × 6.150 | 27,260 |
| `Hedge_2m` | 44 / 80 | 1 / 1 | 2.000 × 0.857 × 1.100 | 17,692 |
| `LampPost` | 168 / 250 | 2 / 2 | 0.310 × 1.400 × 6.000 | 25,516 |
| `BikeRack` | 244 / 300 | 1 / 2 | 2.400 × 0.670 × 0.818 | 24,588 |
| `Bench_Outdoor` | 288 / 300 | 2 / 2 | 1.800 × 0.603 × 0.930 | 27,884 |
| `Canopy_Entrance` | 180 / 300 | 2 / 3 | 2.800 × 1.500 × 2.900 | 24,780 |
| `Sign_Club` | 84 / 300 | 2 / 3 | 3.600 × 0.254 × 2.200 | 22,044 |
| `GlassLink` | 156 / 300 | 3 / 3 | 3.000 × 1.300 × 3.000 | 27,372 |
| `Badminton_NetPosts` | 234 / 300 | 3 / 3 | 6.460 × 0.360 × 1.550 | 30,268 |
| `Badminton_Racket` | 146 / 150 | 2 / 2 | 0.211 × 0.029 × 0.669 | 24,764 |
| `Shuttle` | 54 / 60 | 2 / 2 | 0.062 × 0.062 × 0.085 | 22,124 |

**Total:** 5,146 triangles, **487,728 FBX bytes** across all 16 models. All children are exactly `<Model>_<Material>`, with one correctly named material slot per child. Actual material names per model are in `metrics.json` and match the lists above; car tyres and windows both use `CarGlass`.

### Pivots, orientation and design details
- All exported roots are at `(0,0,0)` with unit scale. Ground-based models rest at Z = 0. Cars, bench, sign and canopy face **Blender −Y**, unchanged from the requested convention. Export uses `axis_forward='-Z'`, `axis_up='Y'`, unit scale, selected root/children only, no animation, cameras or review staging.
- Racket pivot: grip end at origin; shaft/head extend along +Z; length **0.6694 m**. The requested single flat string-bed face is triangulated for FBX.
- Shuttle pivot: cork tip at origin; feathers extend along +Z; length **0.085 m**. Eight separate closed feather blades around a hollow centre plus a rounded cork tip, 54 triangles total.
- Cars: separate hatchback, saloon and estate roof/rear profiles; actual wheel arches, eight-sided tyres, inset hubs, window pillars, mirrors, handles, grille and lamp housings. Neutral `CarPaint` supports Unity tinting. No badges, text, plates or real-brand references.
- Deciduous A has a broad seven-cluster irregular crown; B a taller, narrower seven-cluster crown. Both have tapered trunks and three branching boughs. Conifer has four overlapping whorls. No single spherical crowns.
- `Hedge_2m` runs along X from −1 to +1 m. Both end cross-sections are identical for end-to-end placement; only the centre cross-section is irregular.
- Lamp top is exactly **6.0 m**, with one bent arm and an inset `LampHead` lens. Bike rack has five hoops. Outdoor bench has separate wood slats, armrests and metal supports.
- Canopy: **2.8 m wide along X × 1.5 m projection along Y**, roof top **2.9 m**, two front posts, 2.46 m between their centres (clear of the 1.8 m entrance).
- Sign framed board: **3.6 × 1.4 m**, centred at Z = 1.5 m, on two posts. Blank south face, board front at Y = −0.10 m, front frame at −0.125 m. Unity's specified text plane Y = −0.14 m has at least **15 mm clearance** in front of the frame.
- Glass link: **3 × 1.3 × 3 m**, two glass side walls with three mullions each, open ends, roof slab. Embedded `Glass` material has alpha 0.28; Unity should map it to the existing transparent Glass material.
- Badminton net: post centres X = ±3.05 m, top tape at **1.55 m** over the posts and 1.53 m in the centre. Two round weighted bases. Geometric open-weave ribbons avoid an extra alpha texture; the weave is deliberately simplified for mobile/game-distance viewing.

### Texture numbers and tiling
All six maps are **512 × 512, RGB PNG, sRGB base colour**, with no baked directional light, labels or logos. Opposite PNG edge samples match **exactly** (maximum channel difference **0** for every map). Native-resolution 3 × 3 sheets were generated, and the combined preview was visually inspected without visible tile seams. Optional normal maps were not generated.

| Texture | Real tile size | Unity texture scale for 1 UV = 1 m | PNG bytes | Surface |
|---|---|---|---:|---|
| `T_Facade.png` | 2 × 2 m | `(0.5, 0.5)` | 139,307 | Four 500 mm vertical coated metal panels with folded joints |
| `T_Roof.png` | 4 × 4 m | `(0.25, 0.25)` | 271,756 | Grey mineral-finished membrane and roll laps |
| `T_Asphalt.png` | 4 × 4 m | `(0.25, 0.25)` | 330,602 | Fine dark road aggregate |
| `T_Pavement.png` | 2 × 2 m | `(0.5, 0.5)` | 127,857 | Staggered 500 mm concrete paving slabs |
| `T_Grass.png` | 4 × 4 m | `(0.25, 0.25)` | 277,629 | Short maintained turf with fine blade variation |
| `T_CourtGreen.png` | 4 × 4 m | `(0.25, 0.25)` | 185,374 | Green sports vinyl with fine stipple; no painted court lines |

**Total texture PNG bytes: 1,332,525.** Import with Repeat wrapping. Surface materials should use a white/neutral base-colour multiplier with these already-coloured maps to avoid double tinting. Tile sizes, texture scales, edge-test results and colour space are also recorded in `textures/texture_manifest.json`.

### QA actually run
- Required read-only `blender-asset-qa/scripts/qa_check.py`, `run(objects=[all children of one model], profile="game")`, on **all 16 models**: **16 PASS, 0 errors, 0 warnings**. Full per-object output is in `qa.json`, with a compact `qa_summary.json`.
- Across the kit: **0** z-fighting pairs, detached/floating islands, inside-out islands, inconsistent winding edges, nonmanifold edges, wire edges, loose/duplicate vertices, degenerate faces or zero-length edges. All scales are `(1,1,1)`. Smart-projected UVs: **0% out-of-bounds**, no zero-area UV faces on every child. The helper's coarse raster overlap estimates are **0.90%** for `Car_Hatchback_CarPaint`, **0.76%** for `Car_Saloon_CarPaint`, and **0%** for all other children, below its 5% warning threshold. No texture baking is used on these flat-colour models.
- All solid mechanical, plant, vehicle and feather components are closed. **Intentional open surfaces:** the net's textile ribbons (188 boundary edges) and the explicitly requested racket string-bed face (12 boundary edges). The game QA profile permits these; they are not unreported watertight solids. See the two-sided material note below.
- Independent fresh-scene FBX re-import on **all 16 exports**: **16 PASS**. Checked exact root/child names and material names, one material per mesh, no extra objects, root at zero, unit scales, triangle counts and metre dimensions against authored metrics. See `fbx_roundtrip.json`.
- `make_review_index.py`: **PASS**, all 16 FBX files, 48 individual views, 16 model sheets and six 512² RGB textures present; all final QA/FBX results pass. See `delivery_check.json`.
- Workbench material-colour reviews: front, right side and three-quarter for every model, plus a real-scale site group with two cars in 2.5 × 5 m bays, tree, lamp, sign, rack, bench and hedge. Site camera is **15 m** from its aim, **45° down**, 32 mm lens; full lamp is in frame. Geometry overview, individual problem/detail views, site shot and tiled texture preview were visually inspected.
- Final sequential stages: **build exit 0** (1.92 s), **review exit 0** (9.35 s), **verify exit 0** (0.77 s). Each child was waited for before starting the next. `process_runs.json` preserves the history, including two earlier failed builds whose geometry checks were corrected. The builder flushes and exits explicitly after all saves/renders to avoid the host's known audio shutdown hang. **Final host-level `ps -C blender`: no Blender processes remain**, recorded in `host_process_check.json`.
- Environment-only log messages: portable MPFB cannot write its read-only log/cache location, Blender cannot write its normal home thumbnail cache, and Workbench reports EGL context fallback messages. No MPFB assets are used. These did not prevent builds, renders or verification; return codes and QA results above are the actual final results.

### Sources / licence
- All 16 model designs and all six texture images are original procedural work for this project. No downloaded photos/models, real brands, number plates, fonts in assets, paid assets or generative services were used.
- Existing project `ArtSource/Equipment/scripts/kit.py`: unchanged, read-only reuse of the primitive builder and naming convention; SITE-001 material colours/names are extended only inside the new script's running process.
- Existing `ArtSource/Equipment/scripts/build_robot.py`: read only for the established FBX settings and explicit-exit safeguard.
- `Assets/Trainoro/Scripts/Editor/SurroundingsBuilder.cs` and `Assets/Trainoro/Scenes/TrainingHall.unity`: read-only blockout size/layout references; no Unity content was edited.
- Project-provided read-only `qa_check.py` and `review_shots.py`: QA/review helpers. Blender, numpy and Pillow create the outputs; Pillow's default font is used only on review labels, never in textures or model assets.

### Integration / limitations
- **Two-sided materials:** keep `Net` two-sided for the open fabric ribbons and the racket string-bed's `White` surface visible from both faces. Blender materials disable backface culling, but remapping to existing Unity materials must preserve that behaviour. Adding geometric double faces would spend the deliberately tight racket/net budgets.
- The Glass link's Workbench reviews show opaque material colours for shape inspection; runtime transparency comes from Unity's existing `Glass` material. All actual game material assignment, car paint tinting, texture assignment/scaling and scene placement remain with Claude.
- The roof/wall building geometry remains procedural as requested; only its tileable textures are delivered. The site review is temporary staging, excluded from all FBXs and the source model blend.
- No Unity import, scene replacement, lighting bake, phone performance or live runtime check was performed. No additional material requests or asset-generation blockers remain.

Reproduce from repository root (numpy and Pillow required for the non-Blender steps):
```sh
python3 ArtSource/Environment/scripts/make_textures.py
python3 ArtSource/Environment/scripts/run_blender.py build review verify
python3 ArtSource/Environment/scripts/make_review_index.py
```
The runner starts **one headless Blender process at a time**, with two threads and without factory startup. No git operations were performed.

## Review (Claude fills in)
**Reviewed and integrated 2026-12-03.**

**Checked:**
- All 16 FBX files and 6 textures are present. `qa_summary.json` shows 16 PASS. No Blender process was left running (`pgrep`).
- Renders looked at: `models_overview.png`, `site_overhead.png`, `textures_tiled_preview.png`. They read as an original low-poly sports centre: three distinct car profiles, clustered tree crowns, seamless textures, no brands.
- Re-measured in Unity:
  - Car_Hatchback: 976 triangles, 3 parts, 4.26 m along +Z;
  - orientation (yaw 0 = front +Z): bench backrest at −Z, lamp arm along +Z, racket and shuttle along +Y, glass-link walls on ±X;
  - the importer rules apply: Repeat wrap, 512, no imported materials.

**Integration** (`SurroundingsBuilder`, `ArtModelImporter`, `NeighbourHallLife`, `Person.UseRacket`):
- **Files:** models in `Assets/Trainoro/Art/Models/Environment/`, textures in `Art/Textures/Environment/`.
- **Materials:** parts map to the shared materials by suffix. `CarPaint` takes red, blue or silver per car.
  - **Changed from the spec:** car `Metal` trim uses `CarGlass` (one draw call fewer per car group).
- **Textures:** on the site materials (white base colour, tiling 1 / tile size). The ground, road, paths, kerbs and the badminton floor were rebuilt with UVs in metres.
- **Models placed:** trees (A, B and conifer mixed), hedges (2 m segments stretched to fit each run), lamps (arms over the aisle), the canopy against the annex façade, the glass link, the sign (TMP text in front of the blank face), and the nets.
  - **New:** a bike rack and 2 benches at the entrance, and 2 courtside benches.
- **Two-sided surfaces:** the net ribbons and the racket strings are doubled in the mesh, because the shared materials cull back faces.
- **Racket and shuttle** are prefabs in `Prefabs/Environment/` (neutral root, no shadows). The shuttle is drawn at 1.8× and flies cork first.
- **Fixed during integration:** on a rebuild, the racket prefab lost its string mesh, because the new mesh asset wasn't written before the prefab. The builder now saves assets first and updates existing meshes in place.
- **Lighting re-baked** afterwards (KI-062 fixed). **Not done:** phone check.
