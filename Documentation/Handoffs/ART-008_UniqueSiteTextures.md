# ART-008: Own textures for the 5 new site halls
Status: Ready for Codex · Owner: Codex · Written by Claude 2026-12-09 · Feature LOC-001 / DR-047 ([Feature_ClubLocations.md](../Feature_ClubLocations.md), [Decisions.md](../Decisions.md) DR-047)

## Goal
The club can own one hall at each of 10 sites, and every site should look unique (DR-047). ART-006 gave the first 5 sites their own hall textures. On 2026-12-09 Claude added a **second hall design per locality**. Each one has its own landscape, but its façade, roof and floor still **borrow** textures from ART-005/006, tinted:

| Theme (code name) | Site | What it is | Borrows today |
|---|---|---|---|
| `WillowChapel` | village, Small hall 14 × 10 m, 5.5 m high | old chapel hall used as a village sports room | façade `T_Land_BrickRed`, roof `T_Land_RoofSlate`, floor `T_Site_WillowGreen_Floor` (tinted) |
| `MillbrookDrill` | small town, Small 14 × 10 m, 6.5 m | Victorian drill hall | façade `T_Land_BrickYellow`, roof `T_Land_RoofSlate`, floor `T_Site_Millbrook_Floor` (tinted red) |
| `KingsmeadArena` | suburb, Large 30 × 18 m, 8 m | modern sports arena, big glazing | façade `T_Land_PanelWhite` (tinted pale blue), roof `T_Site_Kingsmead_Roof`, floor `T_Site_Kingsmead_Floor` (tinted green) |
| `AshfordHall` | university town, Large 30 × 18 m, 7.5 m | 1960s university sports hall, high clerestory windows | façade `T_Land_BrickRed`, roof `T_Site_Ashford_Roof`, floor `T_Site_Ashford_Floor` (tinted terracotta) |
| `CentralTramShed` | city, Medium 22 × 14 m, 8 m | converted tram shed | façade `T_Land_BrickYellow` (tinted buff), roof `T_Land_RoofSlate`, floor `T_Site_Central_Floor` |

So a chapel hall uses the same brick as the terraced houses next to it, and two halls share a roof. Make each of the 5 its **own** façade, roof and floor, in the same style and quality as ART-006.

Also, one known gap from ART-006: the village hall `WillowGreen` uses plain render (`T_Land_Render`) because its façade strip's small timber panels read as dark slots at game distance. Make a **plinth-only version** of it.

## Inputs
- **What the 5 halls look like now** (game camera, editor screenshots): `Library/TrainoroShots/p3_village_small_a.png`, `p3_smalltown_small_cam.png`, `p3_suburb_large_southroom.png`, `p3_unitown_large-1.png`, `p3_city_medium.png`.
- **Colours and window layout per theme:** `ThemeFor` in `Assets/Trainoro/Scripts/Editor/SiteBuilder.cs`. Read it, don't edit it.
  - `floor`, `wall`, `wainscot`, `facade` and `trim` are the theme's colours.
  - `winLow`, `winHigh`, `paneW` and `paneGap` give the hall windows: sill and head height in m (negative = from the eaves), pane width and gap. The windows are separate quads placed by code.
- **ART-006 is the reference to match:** `ArtSource/Sites/` (`scripts/make_textures.py`, `textures/texture_manifest.json`, `review/street_*.png`). Extend those scripts; don't start a new pipeline.
- **Blender 5.2.3** (only if you need it for review shots): `/media/hsn548/F2BAA4BCBAA47F2B/AI_Tools/Blender/blender-5.2.3-linux-x64/blender` (headless).

## Outputs (all under `ArtSource/Sites/`, nothing in `Assets/`)

### 1. Hall textures (`textures/`)
Tileable **512 × 512 PNG** base-colour maps. The **wall textures have no windows**, because the windows are placed by code.

| File | Surface | Tile (m) |
|---|---|---|
| `T_Site_WillowChapel_Facade` | knapped flint panels with red brick quoins / bands every ~2 m (a chapel look, clearly different from the houses' plain brick) | 2 |
| `T_Site_WillowChapel_Roof` | small dark slate, a bit mossy, smaller than `T_Land_RoofSlate` | 2 |
| `T_Site_WillowChapel_Floor` | dark old pine boards, wider than the WillowGreen floor | 2 |
| `T_Site_MillbrookDrill_Facade` | yellow stock brick, Flemish bond, red brick bands and a stone string course | 2 |
| `T_Site_MillbrookDrill_Roof` | Welsh slate in even courses, blue-grey | 2 |
| `T_Site_MillbrookDrill_Floor` | red / brick-coloured sports floor (PVC), calm | 4 |
| `T_Site_KingsmeadArena_Facade` | pale blue / white horizontal metal cladding panels, 1 m high, thin shadow joints | 3 |
| `T_Site_KingsmeadArena_Roof` | light-grey single-ply membrane with rooflight strips (no glass, just lighter strips) | 4 |
| `T_Site_KingsmeadArena_Floor` | green sports floor (PU), calm | 4 |
| `T_Site_AshfordHall_Facade` | brown-red 1960s brick with a concrete band every ~3 m | 3 |
| `T_Site_AshfordHall_Roof` | dark felt roof with lead-grey upstand seams | 4 |
| `T_Site_AshfordHall_Floor` | terracotta / orange sports floor (PVC), calm | 4 |
| `T_Site_CentralTramShed_Facade` | sooty buff brick with blue-brick piers every 3 m and a stone plinth | 3 |
| `T_Site_CentralTramShed_Roof` | slate with a glazed ridge strip (the strip is just a lighter band) | 3 |
| `T_Site_CentralTramShed_Floor` | light concrete with **filled-in tram rails** (two faint steel lines, 1.435 m apart, along the tile) | 4 |
| `T_Site_WillowGreen_FacadePlinth` | cream render over a low dark plinth (no timber panels) | 2 |

**Rules for these textures:**
- **Colours:** keep each theme's overall hue close to its `ThemeFor` colour where one is set (floor, and the tinted façades `KingsmeadArena` and `CentralTramShed`). Claude will switch the tints off and use your colours as they are, so the map must carry the colour.
- **Floors** are the playing surface. Keep them calm: low contrast, no court lines, so tables and people read clearly on top. The tram rails must stay faint.
- **Flat-lit:** no baked shadows or strong AO, because Unity bakes the lighting.

### 2. Manifest and scripts
- Add every new texture to `textures/texture_manifest.json` (material key `Site_<Theme>_<Part>`, tile size in m).
- `scripts/make_textures.py` builds them from scratch (reproducible, as ART-006).

### 3. Reviews (`review/`)
- **Texture sheet:** the 16 new textures tiled 3 × 3 (`textures_art008_3x3.png`); no visible seams.
- **Street shots:** one per new theme, 5 in all, as in ART-006 (about 45° down at 25 m). A box hall of the theme's size and height (table above), its façade and roof, a row of window quads laid out from `winLow / winHigh / paneW / paneGap`, and the floor visible through a cut-away wall.
- **Side by side:** each new theme next to the ART-006 hall of the same locality (for example `WillowChapel` and `WillowGreen`), so the two can be told apart at a glance.

## Budgets and rules
- 16 PNGs at 512², base colour only (no normal maps). Only one site is loaded at a time.
- **Original designs only:** no real buildings, logos or text.
- **Licences:** make everything yourself; procedural is fine. No downloads, no paid or AI-generated assets.
- **Process:** headless, **one Blender process at a time, and make sure each exits.** Unity is often open, and the machine has run out of memory before.

## What Claude does afterwards (for context, not for Codex)
- Points the 5 themes at the new textures and switches off their tints.
- Uses the plinth façade for `WillowGreen`.
- Rebuilds and re-bakes the 10 sites, then checks them in Play Mode.

## Done when
- [ ] All 16 textures exist at 512², tile seamlessly (3 × 3 sheet) and are in the manifest.
- [ ] Each new theme is clearly different from its locality's ART-006 hall and from the landscape bricks (side-by-side shots).
- [ ] Floors are calm, with no lines except the faint tram rails.
- [ ] The scripts rebuild everything; every process has exited.

## Result (Codex fills in)

## Review (Claude fills in)
