# ANIM-005: More strokes and serves from the Trainoro app
Status: Integrated 2026-12-16 · Owner: Codex · Written by Claude 2026-12-16

## Goal
The game now plans real table tennis: warm-ups, drills from the Trainoro app, serve & receive and practice games (TECH-002). Players push, loop, block, flick, counter, chop and lob, and serve 16 different serves. In Unity, only 4 clips exist, so for now a push or a block plays the drive clip. These clips let every planned stroke look like that stroke. Claude maps them to the planner (TECH-004).

## Inputs
- `AGENTS.md` (your rules). No Unity or C# changes, nothing in `Assets/`.
- **Pose data, already exported from the app:** `ArtSource/Animations/Own/technique/trainoro_strokes.json` (`export_trainoro_poses.py`). It has every stroke and serve below:
  - strokes: 1.6 s, 41 frames, contact at 0.84 s;
  - serves: 2.2 s, 56 frames, toss release at 0.72 s, contact at 1.40 s.
- **Builder:** `ArtSource/Animations/Own/scripts/build_technique_anims.py` (ANIM-004). It already turns this data into the game's clips: `STROKES` / `RETREAT` maps; the serve from `SERVE_ID` with `SERVE_LEAD`; and the checks and contact sheets. Read it first. **Extend it** (or add `build_technique_anims_005.py` that imports it). Don't change the 5 existing clips: their FBX files must stay byte-identical, or say why not.
- **Rig:** Member_A's `game_engine` armature (same as ANIM-002 / ANIM-004).
- **Table:** 2.74 × 1.525 m, top at 0.76 m, net 0.1525 m high.

## Outputs (all under `ArtSource/Animations/Own/`)
- `export/Member_A@<Clip>.fbx`: one clip per file, with the same export preset and bones as `TT_Rally_Drive`.
- `TechniqueAnims005.blend` (or the ANIM-004 blend, extended).
- `review/ANIM-005/` (git-ignored): a contact sheet per clip (front and side, with bat and table end) and `checks.json` with the same fields as `review/ANIM-004/checks.json`.

## Clips
**13 strokes.** 1.6 s, 41 frames, a loop, in place, right-handed. They start and end in the app's ready pose like `TT_Rally_Drive`, with **contact at 0.84 s (frame 22)**.

| Clip | App id | Retreat | Notes |
|---|---|---|---|
| `TT_Rally_FhTopspin` | fhTopspin | 0.25 m | Low backswing, brush up and forward. |
| `TT_Rally_BhTopspin` | bhTopspin | 0.15 m | |
| `TT_Rally_FhPush` | fhPush | 0 | Short, over the table, open face, compact. |
| `TT_Rally_BhPush` | bhPush | 0 | |
| `TT_Rally_FhBlock` | fhBlock | 0 | Very short, at the table. |
| `TT_Rally_BhBlock` | bhBlock | 0 | |
| `TT_Rally_FhFlick` | fhFlick | 0 | Over the table, wrist flick. |
| `TT_Rally_BhFlick` | bhFlick | 0 | Banana-flick style is fine if the data says so. |
| `TT_Rally_FhCounter` | fhCounter | 0.15 m | |
| `TT_Rally_BhCounter` | bhCounter | 0.10 m | |
| `TT_Rally_FhChop` | fhChop | 0.8 m | Away from the table, high-to-low cut. |
| `TT_Rally_BhChop` | bhChop | 0.8 m | |
| `TT_Rally_FhLob` | fhLob | 1.2 m | Far back, high lift. |

Retreat is a starting value: adjust it so the bat at contact is where the stroke is really played (the push over the table, the chop and lob well behind it). Report the values you used.

**6 serves.** Same timing as `TT_Serve`: 2.76 s, with the `SERVE_LEAD` step to the backhand corner first, toss release at 1.32 s and contact at 2.00 s. They start and end in the ready pose.

| Clip | App id |
|---|---|
| `TT_Serve_ReversePendulum` | srv_fh_reverse_pendulum |
| `TT_Serve_Tomahawk` | srv_fh_tomahawk |
| `TT_Serve_BhBackspin` | srv_bh_backspin |
| `TT_Serve_FastLong` | srv_fh_fast_long |
| `TT_Serve_HighToss` | srv_fh_high_toss (see the note below) |
| `TT_Serve_SideTopspin` | srv_fh_pendulum_side_topspin |

**High-toss note:** keep release and contact at 1.32 s / 2.00 s. The game draws a higher toss itself. If the app's high-toss data can't fit that, tell Claude the times you need instead of changing them.

## Specs
- **Same as ANIM-004:** no root motion; feet return to the start; planted feet slide less than 1 cm; nothing passes through the table top (the `body_in_table` / `bat_in_table` checks). The first and last frame match `TT_Rally_Drive`'s first frame (difference < 1°).
- **Contact:** the stroke clips must hit on frame 22 of 41 exactly. The game syncs the swing to that frame (`contactTime = 0.525` of the loop).
- **Checks per clip:** `contact_unity_m`, the bat-centre position at contact in Unity axes (X right, Y up, Z forward from the root), plus `contact_s`. For serves, also `release_unity_m` (the left palm at release). The game uses these to aim the ball.
- **Style:** the app's technique, readable from 10–20 m. Push, block and flick must look clearly different from a drive: short and over the table. Chop and lob must look clearly different too: far back.
- **Licences:** only the app data and your own keys. No downloads, no generators.

## Done when
- [ ] 19 FBX files, one action each, 25 fps, with the stated length. Bone names and hierarchy match `Member_A@TT_Rally_Drive.fbx`.
- [ ] `checks.json` entries for all 19 clips are within limits (seam, ready pose, feet, table, contact frame).
- [ ] The 5 ANIM-004 clips are unchanged (state their hashes before and after).
- [ ] You looked at the contact sheets. The Result lists each clip's contact position, its retreat, and any open issues.

## Notes for running Blender
**The PC has limited memory and Unity may be open.** Run one headless Blender at a time (`-b -noaudio -t 2 --python-exit-code 1`) and make sure it exits.

## Result (Codex fills in)

### Files

- `ArtSource/Animations/Own/scripts/build_technique_anims_005.py` imports the ANIM-004 builder and bakes the additional actions. Run headless with `-b -noaudio -t 2 --python-exit-code 1 -P <script>`. Append `-- --render` for the sheets or `-- --check` to recheck the existing blend and FBXs.
- `ArtSource/Animations/Own/TechniqueAnims005.blend`, 2,824,995 bytes, contains 19 authored actions on the Member_A rig and its review mesh.
- `ArtSource/Animations/Own/export/Member_A@<Clip>.fbx`, 19 armature-only files, 9,759,700 bytes total. Each has one action on the same 53 bones and hierarchy as `TT_Rally_Drive`.
- `ArtSource/Animations/Own/review/ANIM-005/` contains 19 front/side contact sheets (5,700,404 bytes total) and `checks.json` (25,394 bytes).

### Contacts

All coordinates are metres from the root in Unity X-right, Y-up, Z-forward axes. Strokes loop at 25 fps over 41 frames and 1.60 s, with contact at frame 22 (0.84 s). Serves sample 70 frames at 25 fps over 2.76 s, with release at frame 34 (1.32 s) and contact at frame 51 (2.00 s), including HighToss. Serve release coordinates use the ANIM-004 convention of a ball centre 0.020 m above the open palm.

| Clip | Retreat (m) | Forward step (m) | Bat centre at contact (X, Y, Z) | Release (X, Y, Z) | FBX bytes |
|---|---:|---:|---|---|---:|
| `TT_Rally_FhTopspin` | 0.25 | 0.000 | 0.492, 0.829, -0.002 | — | 481,324 |
| `TT_Rally_BhTopspin` | 0.15 | 0.000 | -0.002, 0.865, 0.220 | — | 481,388 |
| `TT_Rally_FhPush` | 0.00 | 0.040 | 0.339, 0.944, 0.532 | — | 481,436 |
| `TT_Rally_BhPush` | 0.00 | 0.040 | 0.020, 0.931, 0.507 | — | 481,228 |
| `TT_Rally_FhBlock` | 0.00 | 0.110 | 0.425, 0.915, 0.482 | — | 481,260 |
| `TT_Rally_BhBlock` | 0.00 | 0.095 | 0.003, 0.924, 0.489 | — | 481,308 |
| `TT_Rally_FhFlick` | 0.00 | 0.040 | 0.320, 0.941, 0.557 | — | 481,548 |
| `TT_Rally_BhFlick` | 0.00 | 0.040 | 0.034, 0.944, 0.536 | — | 481,292 |
| `TT_Rally_FhCounter` | 0.15 | 0.000 | 0.468, 0.904, 0.180 | — | 481,164 |
| `TT_Rally_BhCounter` | 0.10 | 0.000 | 0.003, 0.902, 0.283 | — | 481,052 |
| `TT_Rally_FhChop` | 0.80 | 0.000 | 0.498, 0.738, -0.534 | — | 481,276 |
| `TT_Rally_BhChop` | 0.80 | 0.000 | -0.045, 0.715, -0.404 | — | 481,644 |
| `TT_Rally_FhLob` | 1.20 | 0.000 | 0.507, 0.748, -0.983 | — | 481,836 |
| `TT_Serve_ReversePendulum` | — | — | -0.188, 0.862, 0.147 | -0.223, 1.026, 0.108 | 583,468 |
| `TT_Serve_Tomahawk` | — | — | -0.207, 1.067, 0.128 | -0.245, 1.033, 0.079 | 583,740 |
| `TT_Serve_BhBackspin` | — | — | -0.299, 0.819, 0.062 | -0.308, 1.032, 0.005 | 583,596 |
| `TT_Serve_FastLong` | — | — | -0.171, 0.754, 0.116 | -0.176, 1.026, 0.094 | 583,724 |
| `TT_Serve_HighToss` | — | — | -0.169, 0.852, 0.146 | -0.163, 1.026, 0.094 | 583,740 |
| `TT_Serve_SideTopspin` | — | — | -0.197, 0.852, 0.144 | -0.147, 1.026, 0.074 | 583,676 |

### QA

- All 19 passed the animation checks. Blender reimported every FBX and verified one action, 25 fps, the expected duration and the same bone names and parents as the drive. The exported bat centre at the contact key read back within 0.65 mm of the `checks.json` coordinates, including coordinate rounding.
- Across 1,887 samples at half-frame intervals, body and bat had 0 intersections with the 2.74 × 1.525 m tabletop slab. Checked the authored hand pose and the game grip preview. Root translation drift was 0 m. Maximum horizontal ankle drift in a planted interval was 9.74 mm. Loop seam rotation was at most 0.000005° with 0 m seam position difference. First and last poses differed from the drive by at most 0.000015° in the blend and 0.000155° after FBX reimport. Maximum racket-axis error at keyed samples was 0.000° at Blender's vector-angle precision.
- Reviewed all 19 contact sheets. The push, block and flick contacts are 0.022–0.097 m over the end line. The forehand and backhand chops meet the ball 0.994 m and 0.864 m behind it, and the lob is 1.443 m behind it. The serve sheets show the lead step, open-palm release and recovery. The higher toss arc is drawn for the HighToss review.
- Game-profile mesh QA returned `pass: false` on the inherited Member_A review mesh, which has 9,164 triangles and one material. Errors were 352 vertices with more than four influences and 41 coplanar overlap pairs. Warnings were 15.67% sampled UV overlap, 18 wire edges and three back-to-back face pairs. The FBXs contain zero mesh triangles, materials or textures.

### ANIM-004 FBX hashes

| Clip | SHA-256 before | SHA-256 after |
|---|---|---|
| `TT_Rally_Drive` | `fb4f60e5a53d721ce8d3b1792dce48fdd3d1b8063f47d9c59141f6310d682766` | `fb4f60e5a53d721ce8d3b1792dce48fdd3d1b8063f47d9c59141f6310d682766` |
| `TT_Rally_Backhand` | `40a5183613f6c69d9438943566969fdd5a75e80377b3daa90a82d778efef609b` | `40a5183613f6c69d9438943566969fdd5a75e80377b3daa90a82d778efef609b` |
| `TT_Rally_Smash` | `07624a71b9acfc431a81d6197baa050195292ea0224ad4fb96152a4b0b38bbe9` | `07624a71b9acfc431a81d6197baa050195292ea0224ad4fb96152a4b0b38bbe9` |
| `TT_Ready_Idle` | `307126512d59b7d59cb4e1df9f3597671ed75c0488d6a0988d715c70811a2958` | `307126512d59b7d59cb4e1df9f3597671ed75c0488d6a0988d715c70811a2958` |
| `TT_Serve` | `e5bc938e4ca70e35efa23f0d51bc42b7d7d74478976f1fcc21309a84fcab1d02` | `e5bc938e4ca70e35efa23f0d51bc42b7d7d74478976f1fcc21309a84fcab1d02` |

### Sources and open issues

- Used the app's `technique/trainoro_strokes.json` pose data, the project rig and review mesh from `ArtSource/Characters/Member_A.blend`, and the project review bat from `ArtSource/Equipment/TableTennisBat.blend`. The ANIM-004 `TechniqueAnims.blend` and `TT_Rally_Drive` FBX served as pose and hierarchy references. The steps, clearance offsets, review table and ball were generated in the builder.
- Retained the specified setbacks and added small forward steps for the compact shots. Retargeted the wrists during the swing and recovery for tabletop clearance. The lowest review mesh vertex reached 16.0 mm below the nominal floor in the lob. Unity playback, ball sync and the phone view at 10–20 m remain for integration review.
- An early diagnostic finished sampling but hung during Blender shutdown and overlapped briefly with the next bake. I interrupted it. The final bake, check and render ran serially and exited successfully.


## Review (Claude fills in)

**Accepted 2026-12-16.**
- **Re-checked by Claude:**
  - The SHA-256 of the 5 ANIM-004 FBX files matches the hashes before (unchanged).
  - 19 new FBX files are in `export/`.
  - In `checks.json`, all 19 clips have 0 body / bat in the table, a seam < 0.00001°, a first pose matching the ready pose, and toes at most 16 mm below the floor (the lob; the others 8–15 mm).
  - Strokes: 41 frames with contact at 0.84 s. Serves: 70 frames with release at 1.32 s and contact at 2.00 s.
- **Contact sheets looked at:**
  - FhPush is short and over the table.
  - FhChop retreats about 0.8 m with a high-to-low cut.
  - FhLob goes far back with a high lift.
  - Tomahawk and BhBackspin show the lead step, the open-palm toss and the contact at the right times.
- **Not a blocker:** the "fail" in game-profile mesh QA is on the inherited review mesh, which isn't exported (the FBX files carry no mesh).
- **For integration (TECH-004):** contact points come from each clip in Unity (`Person.Contact(state)` is measured per avatar and state), so the ball meets the bat at the chop / lob distances. To check in Play Mode: the steps back and in for the chop and lob within a 1.6 s rally beat, and the toe at −16 mm in the lob.

**Integrated 2026-12-16 (TECH-004):**
- The 19 clips were imported with `Trainoro → Update People Animations`. States are named like the stroke kinds (`FhTopspin` … `FhLob`) and the serves (`Serve_Tomahawk` …).
- Every app serve uses its own clip or the nearest one (`CharacterKit.ServeState`); the high-toss serve's ball is drawn 2.2× higher with the same timing.
- **Checked:**
  - EditMode 417/417.
  - Play Mode on the user's save: 4 snapshots showed `FhTopspin`, `BhPush`, `FhBlock`, `FhFlick`, `BhFlick`, `Serve_BhBackspin` and the old clips mixed; ball at the bat in the screenshots (`Captures/tech004_rally_*.png`); 0 console errors.
- **Not seen yet:** chop, lob, or the high-toss serve in Play; the phone.

