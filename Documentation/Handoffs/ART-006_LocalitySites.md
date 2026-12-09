# ART-006: Locality sites: building textures and landscape models
Status: Integrated (Claude 2026-12-09) · Owner: Codex · Written by Claude 2026-12-09 · Feature LOC-001 phase B ([Feature_ClubLocations.md](../Feature_ClubLocations.md), DR-038, DR-046)

## Goal
The club can rent halls in 5 localities: a village, a small town, a suburb, a university town and a city. Each locality has its own site with its own hall building and surroundings, in two hall sizes (10 site scenes). Today the sites are a **blockout**:
- every wall, roof and floor is a flat colour;
- houses, shops, barns, teaching blocks, warehouses and towers are plain boxes with dark window strips.

Make the sites read as real places from the game's orbiting camera (about 45° down, 10–40 m away, on a phone). This needs two things:
- **Tileable textures** for the hall buildings and the big landscape blocks. Those stay procedural, because the cutaway code and the room plots need exact wall pieces and their sizes change per site.
- **Low-poly models** for the small buildings that repeat: terraced houses, shops, detached houses, a farmhouse, a barn. Add a few props too.

Style: the same clean, realistic low-poly look as ART-005. The ART-005 cars, trees, hedges, lamps, benches, bike racks and sign are already in the sites and stay.

## Inputs
- **What the sites look like now:** the screenshots `Captures/room001s4_*.png`. There is one per site, seen from the plot side.
  - Each site has the hall, the room plot west of it (paved, with the club's rooms), and the landscape.
  - "Millbrook" is the small town and "Elm Street Centre" is one of its halls.
- **Where everything comes from:** `Assets/Trainoro/Scripts/Editor/SiteBuilder.cs`. Read it, don't edit it.
  - **Themes:** `ThemeFor` holds the 5 hall themes and their colours.
  - **Landscape materials:** `LandMaterials` holds the `Land_*` materials.
  - **Landscapes:** `VillageLandscape`, `SmallTownLandscape`, `SuburbLandscape`, `CampusLandscape` and `CityLandscape` give every building's size and position.
  - **House sizes:** `House` (terraced / detached house or shop) and `Building` (flat-roofed block with window bands).
- **Conventions to copy:** `ArtSource/Environment/` (ART-005).
  - `scripts/build_environment.py`, `scripts/make_textures.py`, `textures/texture_manifest.json`.
  - The `kit.Builder` in `ArtSource/Equipment/scripts/kit.py`.
  - FBX export as in ART-005 (`axis_forward='-Z'`, `axis_up='Y'`, unit scale).
  - Models: one child mesh per material, named `<Model>_<Material>`.
- **Blender 5.2.3:** `/media/hsn548/F2BAA4BCBAA47F2B/AI_Tools/Blender/blender-5.2.3-linux-x64/blender` (headless).

## Outputs (all under `ArtSource/Sites/`, nothing in `Assets/`)

### 1. Hall textures, 5 themes (`textures/`)
Tileable **512 × 512 PNG** base-colour maps. You may add an optional OpenGL normal map (`_N.png`) where relief matters (brick, roof tiles). Claude may leave the normal maps out on phones.

The hall's windows are separate quads placed by code, so **the wall textures have no windows**. In the files below, `<Theme>` is one of the 5 theme names.

| File | Theme | Surface | Tile (m) |
|---|---|---|---|
| `T_Site_WillowGreen_Facade` | Village hall | cream render over a low dark plinth, with a few timber-board panels | 2 |
| `T_Site_WillowGreen_Roof` | Village hall | clay roof tiles (pitched roof) | 2 |
| `T_Site_WillowGreen_Floor` | Village hall | old timber strip floor, warm brown, slightly worn | 2 |
| `T_Site_Millbrook_Facade` | Small-town hall | red brick, English bond, soldier course every ~2 m | 2 |
| `T_Site_Millbrook_Roof` | Small-town hall | flat roof membrane, dark grey with seams | 4 |
| `T_Site_Millbrook_Floor` | Small-town hall | blue sports floor (PVC), faint texture, **no court lines** | 4 |
| `T_Site_Kingsmead_Facade` | Suburban leisure centre | white / light-grey composite cladding panels, thin joints | 3 |
| `T_Site_Kingsmead_Roof` | Suburban leisure centre | standing-seam metal, mid grey | 4 |
| `T_Site_Kingsmead_Floor` | Suburban leisure centre | light-grey sports floor | 4 |
| `T_Site_Ashford_Facade` | Campus gym | fair-faced concrete with board marks and tie holes | 3 |
| `T_Site_Ashford_Roof` | Campus gym | gravel ballast roof | 4 |
| `T_Site_Ashford_Floor` | Campus gym | maple sports floor (narrow boards) | 2 |
| `T_Site_Central_Facade` | City warehouse | dark old brick, some soot, stone band every ~3 m | 3 |
| `T_Site_Central_Roof` | City warehouse | dark bitumen / membrane | 4 |
| `T_Site_Central_Floor` | City warehouse | polished grey concrete, faint saw joints | 4 |

**Rules for the hall textures:**
- **Colours:** keep each theme's overall hue close to its flat colour in `ThemeFor`, so the lighting bake and the UI still match.
  - The hall's **inside** walls keep flat colours, so only the façade and roof are outside surfaces.
  - The **Floor** texture is the hall floor people play on. It has to stay calm: low contrast, no lines, so tables and people read clearly on top of it.
- **Hall window glass:** add `T_Site_WindowFrame` (tile 1 × 1 m), a glass pane with a thin frame on its edges. Claude stretches it per pane. It is shared by all themes.

### 2. Landscape textures (`textures/`)
These go on the existing `Land_*` materials. Each one is **512 × 512**, tileable, metre-scale.

| File | Material | Surface | Tile (m) |
|---|---|---|---|
| `T_Land_BrickRed`, `T_Land_BrickBrown`, `T_Land_BrickYellow` | `Land_BrickRed` / `Land_BrickBrown` / `Land_BrickYellow` | stretcher-bond brick in 3 colours | 2 |
| `T_Land_Render` | `Land_Render` | painted render | 2 |
| `T_Land_Concrete` | `Land_Concrete` | precast concrete panels with joints (teaching blocks, car-park decks) | 3 |
| `T_Land_PanelWhite` | `Land_PanelWhite` | white cladding | 3 |
| `T_Land_WindowBand` | `Land_Window` | a **band of windows**: glass with mullions every 1.5 m, a sill line at the bottom, a slight sky reflection | 1.5 × 1.5 |
| `T_Land_TowerGlass` | `Land_TowerGlass` | glass curtain wall, mullions 1.5 m, floor lines every 3.6 m | 3 × 3.6 |
| `T_Land_RoofSlate`, `T_Land_RoofTile` | `Land_RoofSlate` / `Land_RoofTile` | slate and clay roof tiles (house roofs) | 2 |
| `T_Land_Gravel` | `Land_Gravel` | gravel car park / farmyard | 4 |
| `T_Land_Field`, `T_Land_FieldGreen` | `Land_Field` / `Land_FieldGreen` | wheat stubble rows and pasture, seen from far away | 8 |
| `T_Land_Paving` | `Land_Paving` | plaza / forecourt paving, light grey slabs, 0.6 × 0.6 m | 2.4 |

### 3. Models (`export/*.fbx`)
Each model has a root named after it and children named `<Model>_<Material>`.
- **Pivot:** on the ground at the base centre.
- **Street face (front):** along **Blender −Y**.
- **Materials:** only `Land_*` and the ART-005 names (`Wood`, `Metal`, `White`, `Glass`, `Leaves`, `Roof`). Ask in the Result if you need another one.
- **Wall material:** the wall material is the colour variant, so Claude can swap `Land_BrickRed` / `Land_BrickBrown` / `Land_BrickYellow` / `Land_Render` per house. Build each house with its wall child named `<Model>_Wall` and assign `Land_BrickRed` as its default material.

| Model | Size W × D, wall height (m) | What | Max triangles | Max materials |
|---|---|---|---|---|
| `House_Terrace` | 5.4 × 9, eaves 6.6, ridge +2.2 (ridge along W) | 2-storey terraced house. Street face: front door, 2 + 2 windows with sills / lintels, a chimney. **Side walls flat**, so houses stand in a row | 400 | 4 |
| `Shop_Terrace` | 5.8 × 9, eaves 7, ridge +2.2 | the same row house with a ground-floor shopfront (glass, door, fascia board, **no text**) and an awning (`Land_Awning`) | 450 | 5 |
| `House_Detached` | 10 × 8, eaves 6.2, ridge +2.2 | detached family house: porch, garage door on one side, windows on all four faces | 600 | 4 |
| `Farmhouse` | 9 × 7, eaves 5.6, ridge +2.4 | rendered farmhouse, two chimneys, a small porch | 500 | 4 |
| `Barn` | 10 × 16, eaves 7, ridge +3.4 (ridge along D) | timber-clad barn (`Land_Barn`), big doors on a 10 m end, slate roof | 400 | 3 |
| `RoofUnits` | about 3 × 1.5 × 1.2 | a cluster of roof-top plant: an AC box, ducts, a vent. Claude scatters it on flat roofs | 200 | 2 |
| `Planter_Tree` | 2 × 2 × 0.5 | concrete planter (city plaza); the tree goes on top (ART-005 tree) | 120 | 1 |
| `Fence_Wood_3m` | 3 m long, 1.1 m high | post-and-rail fence segment that tiles end to end (village fields) | 120 | 1 |

**Other rules:**
- **Windows on models:** model them as frames plus glass faces (`Land_Window`, a dark glass). Recess them by about 5 cm, or add sills, so they don't look painted on. No interiors.
- **Variants:** if they fit in the budget, add `House_Terrace_B` and `Shop_Terrace_B` with a different door / window layout (same size), so a row doesn't repeat exactly.

### 4. Scripts, blend and reviews
- `scripts/`: the scripts that build every texture and model from scratch (headless, reproducible), plus `ArtSource/Sites/Sites.blend`.
- `textures/texture_manifest.json`: each texture's tile size in metres and the material it is for.
- `review/`:
  - **Texture sheet:** every texture tiled 3 × 3 (no visible seams).
  - **Per model:** front, side and 3/4 views.
  - **One street shot per theme, 5 in all**, about 45° down at 25 m:
    - a 22 × 14 m box hall, 7 m high, with the theme's façade, roof, a row of hall windows and the theme's floor visible through a cut-away wall;
    - the landscape models and textures that theme uses nearby: terrace + shops for Millbrook, farmhouse + barn + fields for WillowGreen, detached houses for Kingsmead, concrete blocks with window bands for Ashford, a tower + warehouse for Central.
    - These are mock-ups to judge the look, not a copy of the Unity scene.

## Budgets and rules
- **Textures:** 30 PNGs at 512², plus a few optional normal maps. Only one site is loaded at a time, so this is fine on a phone. Keep them **flat-lit**, with no baked shadows or strong AO, because Unity bakes the lighting.
- **Original designs only:** no real buildings, shop names, logos, signs with text or brand shapes.
- **Clean mesh (run `blender-asset-qa`):**
  - applied scale;
  - outward normals;
  - no floating parts and no z-fighting (recessed windows, not coplanar);
  - closed shapes where visible;
  - z ≥ 0.
- **Licences:** model and paint everything yourself (procedural textures are fine). No downloads, no paid or AI-generated assets.
- **Process:** headless Blender, **one process at a time, and make sure each exits.** Unity is often open, and the machine has run out of memory before.

## What Claude does afterwards (for context, not for Codex)
- Gives the site meshes metre-scale UVs.
- Maps the textures onto the theme and `Land_*` materials.
- Swaps the box houses / barn for the models.
- Rebuilds and re-bakes the 10 sites.
- Checks draw calls and the phone.

## Done when
- [ ] Every texture above exists at 512², tiles seamlessly (3 × 3 sheet) and is listed in the manifest with its tile size.
- [ ] Every FBX above exists with root / child names as specified and only allowed materials; sizes within ±5 cm of the table.
- [ ] Triangle and material counts within budget (a table in the Result).
- [ ] The 5 street shots read as a village hall, a small-town brick hall, a modern leisure centre, a campus gym and a city warehouse at game distance.
- [ ] QA is clean, and every Blender process has exited.

## Result (Codex fills in)

### Files written

- [Sites.blend](../../ArtSource/Sites/Sites.blend), 1,300,716 bytes, with one collection per model.
- [Export folder](../../ArtSource/Sites/export/) with the ten FBXs below, including both optional terrace variants.
- [Textures](../../ArtSource/Sites/textures/) with 30 RGB sRGB base-colour PNGs at 512 × 512 pixels, 6,284,855 bytes total. The [texture manifest](../../ArtSource/Sites/textures/texture_manifest.json) records the material keys and metre repeats. No optional normal maps were generated.
- [Build and review scripts](../../ArtSource/Sites/scripts/). Run `make_textures.py` with Python 3, NumPy and Pillow, then run `build_sites.py` in headless Blender with `-- build` and `-- verify`. Run `render_reviews.py` against `Sites.blend`. The `models --names …` and `streets --names …` modes allow serial batches in separate Blender processes.
- [Reviews](../../ArtSource/Sites/review/) include [the 3 × 3 texture sheet](../../ArtSource/Sites/review/textures_tiled_3x3.png) at 2,256 × 2,944, 30 model views at 560 × 480, and five 1,120 × 840 street shots. The street camera is 25.9 m from its target at 44.7° down. The local review folder follows ART-005's existing Git ignore rule.
- Street shots for [WillowGreen](../../ArtSource/Sites/review/street_WillowGreen.png), [Millbrook](../../ArtSource/Sites/review/street_Millbrook.png), [Kingsmead](../../ArtSource/Sites/review/street_Kingsmead.png), [Ashford](../../ArtSource/Sites/review/street_Ashford.png), and [Central](../../ArtSource/Sites/review/street_Central.png).

### Model measurements

Overall height includes chimneys or caps where present. Eaves and ridges are measured separately.

| FBX | W × D × H (m) | Eaves / ridge (m) | Triangles / budget | Materials / budget | FBX bytes |
|---|---:|---:|---:|---:|---:|
| `House_Terrace` | 5.395 × 9.007 × 9.440 | 6.6 / 8.8 | 376 / 400 | 4 / 4 | 42,812 |
| `House_Terrace_B` | 5.395 × 9.007 × 9.440 | 6.6 / 8.8 | 400 / 400 | 4 / 4 | 43,724 |
| `Shop_Terrace` | 5.795 × 9.000 × 9.840 | 7.0 / 9.2 | 328 / 450 | 5 / 5 | 45,468 |
| `Shop_Terrace_B` | 5.795 × 9.000 × 9.840 | 7.0 / 9.2 | 328 / 450 | 5 / 5 | 45,596 |
| `House_Detached` | 10.000 × 8.013 × 8.920 | 6.2 / 8.4 | 592 / 600 | 4 / 4 | 50,988 |
| `Farmhouse` | 9.000 × 7.013 × 8.660 | 5.6 / 8.0 | 480 / 500 | 4 / 4 | 45,996 |
| `Barn` | 10.000 × 16.000 × 10.400 | 7.0 / 10.4 | 312 / 400 | 3 / 3 | 35,772 |
| `RoofUnits` | 3.000 × 1.500 × 1.200 | — | 196 / 200 | 2 / 2 | 28,476 |
| `Planter_Tree` | 2.000 × 2.000 × 0.500 | — | 68 / 120 | 1 / 1 | 19,164 |
| `Fence_Wood_3m` | 3.000 × 0.180 × 1.100 | — | 40 / 120 | 1 / 1 | 18,348 |

Total across all ten FBXs is 3,120 triangles and 376,344 bytes.

### QA and verification

- Blender 5.2.3 `blender-asset-qa` ran with the `game` profile against all ten models, one asset at a time. Final output was **10 passed, 0 errors, 0 warnings**. Ground Z was 0 on every asset. All child meshes reported zero boundary and non-manifold edges. The QA UV coverage check used `LightmapUV`. `MetreUV` is the first FBX UV channel and was checked for nonzero area on every triangle.
- Re-imported all ten FBXs. Root and child names, one material per child, material keys, UV channel names, ground pivots, bounds and triangle counts matched the source build measurements. [QA output](../../ArtSource/Sites/review/qa.json) · [Source measurements](../../ArtSource/Sites/review/metrics.json) · [FBX readback](../../ArtSource/Sites/review/fbx_readback.json)
- Opened all 30 texture files and confirmed RGB, 512 × 512, exact opposite-edge pixel equality, and manifest sizes and metre repeats. Visually inspected the 3 × 3 sheet, all model angles and all five street shots. The final headless build, readback and render batches all exited with code 0.

### Sources

- All new exported geometry and new textures were created procedurally for ART-006. The model build reuses `ArtSource/Equipment/scripts/kit.py`. The Unity blockout screenshots and `SiteBuilder.cs` supplied reference dimensions, layouts and palettes.
- Street mock-ups reuse the existing ART-005 `Tree_Deciduous_A`, `Tree_Deciduous_B`, `Hedge_2m`, `Car_Saloon`, `Car_Hatchback`, `Bench_Outdoor`, `LampPost` and `BikeRack` from `ArtSource/Environment/Environment.blend`, plus `T_Asphalt.png` and `T_Grass.png` from `ArtSource/Environment/textures/`. Those assets appear in street reviews only.

### Integration notes and open verification

- `Farmhouse_Wall` exports with the shared `Land_BrickRed` default. The rendered farmhouse uses `Land_Render` on that child, as shown in the model and street reviews.
- The WillowGreen mock-up registers the decorative façade map at ground level on the first 2 m and uses `Land_Render` above, so the plinth occurs once. The existing `Land_Window` key serves both building bands and model glazing in the blockout. The reviews use `T_Land_WindowBand` on procedural bands, `T_Site_WindowFrame` stretched once per hall pane, and solid dark `Land_Window` behind the geometry frames on the models.
- Unity import, site rebuilds and bakes, draw calls, and phone checks remain for Claude's integration.

## Review (Claude fills in)

**Accepted** 2026-12-09 (Claude).

**What I checked:**
- **Files:** Codex wrote only under `ArtSource/Sites/` and this handoff (`git status`). All 10 FBXs (both terrace variants), 30 textures, the manifest, the scripts, `Sites.blend` and the reviews are there.
- **Textures (own check):** all 30 PNGs are 512 × 512. Opposite edges match (mean edge difference under the flag limit on every file).
- **FBX readback (re-run):** `build_sites.py -- verify` in headless Blender: "FBX readback checks passed for 10 exports", exit 0, no Blender process left.
- **Mesh QA (re-run):** `blender-asset-qa` with `--profile game` on each model's parts in `Sites.blend`: **10 / 10 ok, 0 errors**.
  - The warnings (1–4 per model) are all "UV overlap" on the first UV channel, the metre-tiled one. Tiling UVs overlap by design, so they are fine.
  - Codex's "0 warnings" came from checking the lightmap UV channel instead.
  - Unity makes its own lightmap UVs when the sites merge their meshes.
- **Budgets:** every model is within its triangle and material budget (Codex's table, matched by the readback). In total: 3,120 triangles, 376 KB of FBX, 6.3 MB of PNG.

**Looks (renders inspected):**
- **Texture sheet:** reads well. The hall floors are calm, with no lines.
- **Street shots:** all 5 read as intended at game distance: village hall with farm, brick terrace with shops, leisure centre with detached houses, concrete campus, warehouse with glass towers.
- **House models:** clean, with recessed white-framed windows.

**Notes for integration:**
- **`T_Site_WillowGreen_Facade`** is a 2 m strip: plinth, timber panels and cream render, and its top row is plain cream. I'll clamp it vertically (wrap V = clamp), so the strip shows once at the ground and plain cream continues above. No second material needed.
- **`Land_Window`** keeps a solid dark glass for the model windows and the house panes. The window bands get a new `Land_WindowBand` material (`T_Land_WindowBand`). The hall panes get `Site_WindowFrame` (`T_Site_WindowFrame`).
- **Metre UVs:** the site's box primitives (ground, roads, blocks, towers, decks) still have 0–1 cube UVs. They need metre UVs before the textures can tile. That is Claude's work, not a fault in the delivery.

**Integrated** 2026-12-09 (Claude).
- **Assets:** textures in `Assets/Trainoro/Art/Textures/Sites/` (512², repeat, compressed). Models in `Art/Models/Environment/Sites/`.
- **Builder (`SiteBuilder`):**
  - **Textures:** theme façade, roof and floor textures; landscape textures on the `Land_*` materials.
  - **Window materials:** `Site_WindowFrame` stretched once per hall pane. `Land_WindowBand` on the blocks' window bands, which now hold whole 1.5 m panes.
  - **Metre UVs:** given to every box and quad of the landscape, and to the hall floor (saved mesh `Site_<key>_HallFloor`).
  - **Models:** houses and shops (A/B variants), the detached house, farmhouse and barn are placed by `PlaceSiteModel`. Each is scaled to the old house size in the root's own axes (the FBX root keeps Blender's −90° X), with the wall colour and roof material swapped per house. Fences are 3 m segments, the city planters are `Planter_Tree`, and `RoofUnits` sits on the flat-roofed blocks.
- **Change from the delivery:** the WillowGreen façade uses plain `T_Land_Render`. In the game the strip's small timber panels read as a row of dark slots on every hall and room wall (`Captures/art006_village_close.png`). A plinth-only strip would be a small follow-up for Codex.
- **Checked:**
  - all 10 sites rebuilt and baked (5–6 s each);
  - EditMode 293/293;
  - Play Mode on a copy of the user's save (restored byte-for-byte): village, suburb, campus and city halls rented and shown, plus the user's Elm Street Centre with 8 people on the NavMesh playing; 0 console errors. Screenshots: `Captures/art006_*.png`.
- **Not checked:** draw calls per site, a phone run, and the Small sites and Millbrook Small in Play Mode (they were built and baked only).

