# ART-009: Table tennis bat held by the players
Status: Integrated (Claude reviewed 2026-12-09) · Owner: Codex · Written by Claude 2026-12-09 · Bug report from the user: "rackets which players hold are not real"

## Goal
Every player in the hall holds a table tennis bat in the right hand. Today that bat is two grey boxes: a stick and a square plate. It should look like a **real table tennis bat**:
- a rounded blade with **red rubber on one face and black on the other**;
- a thin wooden edge between the rubbers;
- a flared wooden handle.

It's seen from the orbiting camera at about 3–15 m on a phone, and up close when the player zooms in. Up to ~40 people hold one at the same time, so it must be very cheap.

## Inputs
- `ArtSource/Equipment/scripts/kit.py`: the equipment builder kit, also used for the ball robot (`build_robot.py`). Build the bat with it or in the same style, in a new `build_bat.py`.
- Real sizes (an ordinary club bat):
  - blade about **150 mm wide × 158 mm long**, a rounded shape: wider than a circle at the top, narrowing towards the handle;
  - total length about **255 mm**;
  - blade wood about 6 mm thick; each rubber with its sponge about 2 mm. The bat is about **10 mm thick** at the blade.
- Handle about **100 mm long**: a "flared" shape, about 25 mm thick and about 33 mm wide near the blade, widening to about 38 mm at the butt end. Light wood, with a slightly darker wooden centre strip on both flat sides (an ordinary handle look).
- **No logos, text or brand shapes.**

## Outputs (all under `ArtSource/Equipment/`, nothing in `Assets/`)
1. `export/TableTennisBat.fbx`: root `TableTennisBat`, **one mesh child** `TableTennisBat_Bat`, one material `Bat`.
2. `textures/T_Bat.png`: a small atlas for that material (**128 × 128**, sRGB) with red rubber, black rubber, blade-edge wood and handle wood (with the centre strip).
3. `scripts/build_bat.py` (reproducible) and `TableTennisBat.blend`.
4. Review renders in `review/art009/`:
   - front (red face), back (black face), side (edge on) and 3/4;
   - one shot of the bat lying on a table top next to a 40 mm ball, about 45° down from 1 m away (scale check);
   - one shot at game distance, 45° down from about 5 m.

## Specs and budgets
- **Budget:** at most **300 triangles**, **1 material**, 1 texture (128²). There's one bat per person, so 40 people means 40 bats. More materials would mean more draw calls per person.
- **Shape:**
  - the blade's outline smooth enough to read as round at 1–2 m (about 24–32 outline segments);
  - the rubbers stop about 1 mm inside the wood edge, so a thin wood line shows around the blade from the side;
  - the handle is flared and slightly rounded.
  - No grooves, holes or bevel geometry beyond what reads at that size.
- **Pivot and orientation (Blender):**
  - Origin at the **centre of the handle grip**: halfway along the handle, at its middle (where the hand closes).
  - The blade extends along **Blender +Z** from the origin. The blade centre lands about 0.12–0.13 m above the origin.
  - The **red face** points along **Blender −Y**, the black face along +Y.
  - Claude sets the rotation in the hand in Unity, so keep this convention and state it in the Result.
- **UVs:** one non-overlapping layout into the atlas (each rubber face, edge and handle in its own atlas area). The atlas needs at least 2 px of padding so mipmaps don't bleed red into black.
- **Clean mesh:** applied scale, outward normals, closed shape, no z-fighting between rubber and wood. Run the `blender-asset-qa` checks.
- **Process:** headless Blender, one process at a time, and make sure it exits. Unity is open and memory is limited.

## Done when
- [x] `export/TableTennisBat.fbx` with root `TableTennisBat` and a single child `TableTennisBat_Bat` with material `Bat`.
- [x] `textures/T_Bat.png`, 128 × 128.
- [x] ≤ 300 triangles, 1 material (numbers in the Result).
- [x] Pivot at the grip centre, blade along Blender +Z, red face along Blender −Y; real dimensions within ±5 mm (measured, in the Result).
- [x] Review renders: reads as a real red/black table tennis bat at 1 m and at 5 m.
- [x] QA clean (normals, scale, no loose parts, no z-fighting); every Blender process exited.

## Result (Codex fills in)

### Files

| File | Contents | Bytes |
|---|---|---:|
| [build_bat.py](../../ArtSource/Equipment/scripts/build_bat.py) | Procedural geometry, atlas, export, QA and renders | 22,289 |
| [TableTennisBat.blend](../../ArtSource/Equipment/TableTennisBat.blend) | Source mesh with packed atlas | 119,608 |
| [TableTennisBat.fbx](../../ArtSource/Equipment/export/TableTennisBat.fbx) | `TableTennisBat` root and single `TableTennisBat_Bat` mesh child | 28,188 |
| [T_Bat.png](../../ArtSource/Equipment/textures/T_Bat.png) | sRGB base-colour atlas, 128 × 128 RGB | 15,664 |

| Review | Dimensions |
|---|---:|
| [Front](../../ArtSource/Equipment/review/art009/front.png) · [Back](../../ArtSource/Equipment/review/art009/back.png) · [Side](../../ArtSource/Equipment/review/art009/side.png) · [Three-quarter](../../ArtSource/Equipment/review/art009/three_quarter.png) | 640 × 800 px each |
| [Table, 1 m](../../ArtSource/Equipment/review/art009/table_1m.png) | 1,080 × 780 px |
| [Table, 5 m](../../ArtSource/Equipment/review/art009/table_5m.png) | 1,280 × 900 px |

Both table views are 45° down, with the bat and a 40 mm ball on the club table. The six review PNGs total 3,467,781 bytes and follow the existing review-folder Git ignore rule.

### Measurements

| Metric | Value |
|---|---:|
| Mesh | 148 vertices, 292 triangles, 1 connected component |
| Material and texture | 1 material `Bat`, 1 atlas, 2 px edge padding per island |
| Overall bounds (width × max thickness × length) | 150 × 25 × 255 mm |
| Blade (width × length × thickness) | 150 × 158 × 10 mm |
| Blade layers | 6 mm plywood, 2 mm rubber/sponge per face, 1 mm face inset |
| Handle | 97 mm long, 33 mm wide near the blade, 38 mm wide at the flare |
| Grip pivot | (0, 0, 0), halfway from the butt at Z = −48.5 mm to the blade shoulder at Z = +48.5 mm |
| Blade centre and directions | Z = +127.5 mm, tip along Blender +Z, red face normal −Y, black face normal +Y |

### Rebuild

Run from the project root using Blender 5.2.3. Each command runs one headless process.

```bash
blender_exe=/media/hsn548/F2BAA4BCBAA47F2B/AI_Tools/Blender/blender-5.2.3-linux-x64/blender
bat_script=ArtSource/Equipment/scripts/build_bat.py
bat_blend=ArtSource/Equipment/TableTennisBat.blend
"$blender_exe" -b -noaudio -t 4 --python-exit-code 1 -P "$bat_script" -- --build-only
"$blender_exe" -b -noaudio -t 4 --python-exit-code 1 -P "$bat_script" -- --verify-export
"$blender_exe" -b "$bat_blend" -noaudio -t 4 --python-exit-code 1 -P "$bat_script" -- --review front back
"$blender_exe" -b "$bat_blend" -noaudio -t 4 --python-exit-code 1 -P "$bat_script" -- --review side three_quarter
"$blender_exe" -b "$bat_blend" -noaudio -t 4 --python-exit-code 1 -P "$bat_script" -- --review table_1m table_5m
```

In the sandbox, the runs used an empty `BLENDER_USER_CONFIG`, a writable `XDG_CACHE_HOME` with `thumbnails/large`, `PULSE_SERVER` set to an unused local socket, `SDL_AUDIODRIVER=dummy` and `ALSOFT_DRIVERS=null`.

### QA

- `blender-asset-qa` game profile passed on both the source mesh and the re-imported FBX with zero errors. It found zero open or non-manifold edges, inverted or inconsistent normals, loose parts, zero-area faces, and z-fighting pairs. Scale was (1, 1, 1). The ground-plane warning is expected because the grip pivot puts the lowest vertex at Z = −0.0485 m.
- The helper's 128 × 128 UV sampling reported 0.46% shared samples. The triangle interior intersection test found zero positive-area overlaps, with shared edges allowed. The PNG readback confirmed two replicated texels on every side of all seven atlas regions.
- The FBX readback verified the hierarchy, one `Bat` material, relative atlas reference, dimensions, origin and face orientation. The .blend packs its copy of the atlas.
- Read back and visually checked all six review renders. The bat silhouette and red face read at both table distances, and the studio side view shows wood between the red and black layers. An initial combined preview run ended with exit code 143. The final build, FBX readback and three render batches ran serially, reported `Blender quit` and exited with code 0.

### Sources and integration

The bat geometry and texture are original procedural work. The table shots reuse the club table geometry from `build_tables.py` and stage a 40 mm sphere built with `kit.py`. Unity hand placement and Play Mode are pending Claude integration.

## Review (Claude fills in)

**Reviewed 2026-12-09 by Claude: accepted, integrated.**
- **Checked:**
  - the numbers against the spec: 292 / 300 triangles, 1 material, 128² atlas, 150 × 158 × 10 mm blade, 255 mm overall;
  - all review renders: it reads as a real red/black bat at 1 m and at 5 m, with the wood edge visible from the side;
  - the atlas: clean islands with padding.
- **Integration:**
  - `Trainoro → People → Build Table Tennis Bat (ART-009)` (`BatBuilder.cs`) sets the imports (no imported materials, atlas max 128) and makes `Materials/TableTennisBat.mat` (URP Lit, smoothness 0.25) and `Prefabs/Characters/TableTennisBat.prefab` (no shadows, probe-lit, like the people). It assigns the prefab to `ClubLifeDirector.batModel` in TrainingHall.
  - `Person.Create` puts it on the hand's bat pivot unchanged. The pivot and axes matched the old box bat (blade +Y, faces ±Z), so no offset was needed.
  - The badminton players (SITE-001) still swap to the racket model, and the bat hides meanwhile. The capsule fallback keeps the box bat.
- **Verified in Play Mode** on a copy of the user's save (restored after, cmp):
  - all 36 pooled people got the bat;
  - checked on a person walking in (grip in the fist, black face and edge) and in a rally (red face in the ready stance);
  - 0 console errors; EditMode 306/306.
- **Draw calls:** one renderer per bat, where the box bat had two. Estimated, not measured on the phone.
- **Not checked:** the phone.
