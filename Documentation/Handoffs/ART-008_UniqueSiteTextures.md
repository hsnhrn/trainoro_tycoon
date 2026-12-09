# ART-008: Own textures for the 5 new site halls
Status: Done (Codex), awaiting Claude review · Owner: Codex · Written by Claude 2026-12-09 · Feature LOC-001 / DR-047 ([Feature_ClubLocations.md](../Feature_ClubLocations.md), [Decisions.md](../Decisions.md) DR-047)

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

### Files written

- The 16 new sRGB base-colour PNGs have manifest entries for their material keys, metre repeats, Unity UV scales and file sizes. [Textures](../../ArtSource/Sites/textures/) · [Manifest](../../ArtSource/Sites/textures/texture_manifest.json)
- The two scripts extend the ART-006 pipeline. [Texture builder](../../ArtSource/Sites/scripts/make_textures.py) · [Review renderer](../../ArtSource/Sites/scripts/render_reviews.py)
- The texture sheet shows all 16 maps tiled 3 × 3. The street and comparison PNGs are in the same local-only review folder. Each comparison places the new hall on the left. WillowGreen shows the proposed plinth with its ART-006 roof and floor. [Texture sheet](../../ArtSource/Sites/review/textures_art008_3x3.png)

| Theme | Street | Comparison |
|---|---|---|
| WillowChapel | [Street](../../ArtSource/Sites/review/street_WillowChapel.png) | [WillowGreen](../../ArtSource/Sites/review/compare_WillowChapel_WillowGreen.png) |
| MillbrookDrill | [Street](../../ArtSource/Sites/review/street_MillbrookDrill.png) | [Millbrook](../../ArtSource/Sites/review/compare_MillbrookDrill_Millbrook.png) |
| KingsmeadArena | [Street](../../ArtSource/Sites/review/street_KingsmeadArena.png) | [Kingsmead](../../ArtSource/Sites/review/compare_KingsmeadArena_Kingsmead.png) |
| AshfordHall | [Street](../../ArtSource/Sites/review/street_AshfordHall.png) | [Ashford](../../ArtSource/Sites/review/compare_AshfordHall_Ashford.png) |
| CentralTramShed | [Street](../../ArtSource/Sites/review/street_CentralTramShed.png) | [Central](../../ArtSource/Sites/review/compare_CentralTramShed_Central.png) |

### Texture list

| PNG stem | Metres per repeat |
|---|---:|
| `T_Site_WillowChapel_Facade` | 2 × 2 |
| `T_Site_WillowChapel_Roof` | 2 × 2 |
| `T_Site_WillowChapel_Floor` | 2 × 2 |
| `T_Site_MillbrookDrill_Facade` | 2 × 2 |
| `T_Site_MillbrookDrill_Roof` | 2 × 2 |
| `T_Site_MillbrookDrill_Floor` | 4 × 4 |
| `T_Site_KingsmeadArena_Facade` | 3 × 3 |
| `T_Site_KingsmeadArena_Roof` | 4 × 4 |
| `T_Site_KingsmeadArena_Floor` | 4 × 4 |
| `T_Site_AshfordHall_Facade` | 3 × 3 |
| `T_Site_AshfordHall_Roof` | 4 × 4 |
| `T_Site_AshfordHall_Floor` | 4 × 4 |
| `T_Site_CentralTramShed_Facade` | 3 × 3 |
| `T_Site_CentralTramShed_Roof` | 3 × 3 |
| `T_Site_CentralTramShed_Floor` | 4 × 4 |
| `T_Site_WillowGreen_FacadePlinth` | 2 × 2 |

| Output | Count | Dimensions | Size |
|---|---:|---|---:|
| RGB base-colour PNGs | 16 | 512 × 512 px each | 3,772,777 bytes total |
| Texture sheet | 1 | 1,808 × 1,968 px | 1,516,877 bytes |
| Street shots | 5 | 1,120 × 840 px each | 6,290,850 bytes total |
| Comparisons | 5 | 1,500 × 760 px each | 5,718,857 bytes total |

### Rebuild

Run from the project root with Python 3, NumPy and Pillow. Use the existing `Sites.blend` and render one pair per Blender process.

```bash
python3 ArtSource/Sites/scripts/make_textures.py --art008

blender_exe=/media/hsn548/F2BAA4BCBAA47F2B/AI_Tools/Blender/blender-5.2.3-linux-x64/blender
for theme in WillowChapel MillbrookDrill KingsmeadArena AshfordHall CentralTramShed; do
  "$blender_exe" -b ArtSource/Sites/Sites.blend -noaudio -t 4 --python-exit-code 1 \
    -P ArtSource/Sites/scripts/render_reviews.py -- art008 --names "$theme" || break
done
```

In the sandbox, the final renders used an empty Blender user config at `/tmp/trainoro_art008_blender_config` and the environment below. This kept MPFB from trying to write to the portable installation and bypassed the audio shutdown hang.

```bash
mkdir -p /tmp/trainoro_art008_blender_config
export BLENDER_USER_CONFIG=/tmp/trainoro_art008_blender_config
export PULSE_SERVER=unix:/tmp/trainoro_art008_no_pulse
export SDL_AUDIODRIVER=dummy ALSOFT_DRIVERS=null
```

### QA

- Read back all 46 ART-006 and ART-008 PNGs. Each is RGB at 512 × 512 with a maximum opposite-edge difference of 0 per channel. Verified the material keys, metre repeats, UV scales and byte sizes. The 30 ART-006 manifest entries match the prior revision.
- Rebuilt the full texture set in a clean output directory. All 46 PNGs, the manifest and the ART-008 texture sheet matched the delivered files byte-for-byte.
- Checked the review specs against `SiteBuilder.cs`. All 10 dimensions, palettes and window specs matched. The five new full rows have 5, 5, 6, 7 and 7 panes in the order listed above. The camera offset is 26.0 m at 45.0° down.
- The three PVC/PU floors have a 5th-to-95th percentile spread of 5–6 levels per RGB channel out of 255. The tram rails are specified at 1.435 m apart, measure 1.44 m on the sampled texture and darken the local concrete by 8.2 RGB levels on average at their centres.
- Opened and visually checked the texture sheet and all ten hall reviews. Each final Blender 5.2.3 batch saved two complete RGB PNGs, reported `Blender quit` and exited with code 0. Blender reports deprecation warnings for the ART-006 node setup's `World.use_nodes` and `Material.use_nodes`. Earlier interrupted attempts were superseded by the completed runs.
- The game mesh QA gate applies to exported geometry. This texture handoff used PNG readback, repeat checks and review renders.

### Source assets

- The 16 maps use original procedural colour synthesis. `ThemeFor`, `SiteSpecs` and the five requested `Library/TrainoroShots/p3_*.png` screenshots supplied reference palettes, proportions and window layouts.
- The reviews reuse ART-006's `Sites.blend` models `Farmhouse`, `Barn`, `Fence_Wood_3m`, `House_Terrace`, `House_Terrace_B`, `Shop_Terrace`, `Shop_Terrace_B`, `House_Detached` and `Planter_Tree`. They also use the existing locality façade, roof and floor maps as shown in the comparisons, plus `T_Site_WindowFrame.png` and the `T_Land_*` textures for brick (red, brown, yellow), render, concrete, window band, tower glass, roof slate and tile, gravel, field, green field and paving.
- The street context reuses ART-005's `Tree_Deciduous_A`, `Tree_Deciduous_B`, `Hedge_2m`, `Car_Saloon`, `Car_Hatchback`, `Bench_Outdoor`, `LampPost` and `BikeRack` from `ArtSource/Environment/Environment.blend` and its `T_Asphalt.png` and `T_Grass.png`.

### Placement and integration

- WillowGreen's review applies the plinth texture to the first 2 m of wall at ground-registered V and uses cream render above. The plinth itself is 0.354 m high.
- The tram shed review aligns V = 0 to the ridge and mirrors the slate interval farther down the roof. Full-tile repeating over the whole slope produces additional light strips. The façade repeats its stone basal course as upper stone bands.
- Street shots use ART-006 locality scenery around the new cutaway halls. The new maps still need Claude's Unity import, scene rebuilds and Play Mode checks.

## Review (Claude fills in)

**Accepted 2026-12-09 (Claude).**
- **Re-checked:** all 16 PNGs are 512 × 512 RGB with a seam difference of 0 per channel. Mean colours match the theme colours (for example, the KingsmeadArena floor 128 / 199 / 148 against `ThemeFor` 0.50 / 0.78 / 0.58). The floors are calm, and the tram rails are faint.
- **Looked at:** the 3 × 3 sheet and the WillowChapel / WillowGreen and CentralTramShed / Central comparisons. Each new hall reads clearly differently from the first hall of its locality and from the landscape bricks.
- **Integrated:**
  - the 15 theme textures were copied to `Assets/Trainoro/Art/Textures/Sites/` (max size 512);
  - `ThemeFor` now uses `T_Site_<Theme>_*` with the tints off; tiles are AshfordHall (3, 4, 4) and CentralTramShed (3, 3, 4), the others unchanged;
  - all 10 sites were rebuilt and re-baked.
- **Not integrated: `T_Site_WillowGreen_FacadePlinth`.** The plinth band repeats every 2 m up the wall, and the site façade is one tiled material from the ground to the eaves. Codex's review placed the plinth only on the bottom 2 m, which the façade mesh can't do yet. That needs a separate plinth strip in `SiteBuilder` (a later task), so WillowGreen stays on plain render. The PNG stays in `ArtSource/Sites/textures/`.
- **Checked in Play Mode** on a copy of the user's save (restored after, cmp-verified), with 0 console errors. Screenshots are in `Library/TrainoroShots/a8_*.png`.
  - All 5 new halls shown: inside and stubs, and one hall from outside (AshfordHall: brick with concrete bands, clerestory windows, felt roof).
  - All 10 sites re-baked in 6–7 s each.
  - EditMode tests pass 303/303.
- **Seen on the way (not caused by ART-008):** a cut-away near wall still casts its sun shadow onto the paving in front of the hall. Its inner face still casts a shadow, because it is culled for the camera, not for the sun.
- **Plinth strip done 2026-12-09 (follow-up):**
  - `RoomMeshes.WithPlinth` splits every vertical façade face at 0.5 m. Below that it uses `Site_WillowGreen_FacadePlinth`, with V measured up from the ground, so the band sits once at the foot. Above it stays plain render.
  - This covers the hall's runtime walls, stubs and plot rooms' outer walls (`RoomsView.facadePlinthMaterial` / `facadePlinthHeight`; `SiteTheme.plinthTex`).
  - Village Medium was rebuilt and baked; checked in Play Mode on the user's own village hall (save restored, cmp) with 0 errors; screenshot `Library/TrainoroShots/plinth_village_medium_ext.png`. `FacadePlinthTests` added; EditMode 306/306.
  - The same rebuild also saved the 5 new themes' façade materials, which the ART-008 commit had stored with the old borrowed textures (the editor had the new ones only in memory).

