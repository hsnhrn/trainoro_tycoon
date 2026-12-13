# ANIM-003: People using the rooms: gym, café, office, physio, spectators
Status: Reviewed · Owner: Codex · Written by Claude 2026-12-12

## Goal
Players can build gyms, cafés, offices, physio rooms and tournament stands, but there are no clips of people using them. These clips let people cycle, run, row, lift, drink, type, rest on the treatment bed and cheer. Claude writes the code that sends people there and plays them.

## Inputs
- `AGENTS.md` (your rules). No Unity or C# changes, nothing in `Assets/`.
- **Rig and pipeline:** as in ANIM-001 (`Documentation/Handoffs/ANIM-001_ChangingRoomAnimations.md`): Member_A `game_engine` armature, 25 fps, Unity Humanoid, scripts in `ArtSource/Animations/Own/scripts/`.
- **Furniture (read only):** ART-007, ART-010 and ART-012 handoffs name their source folders. Use the exported FBX models as contact geometry: `ExerciseBike`, `Treadmill`, `Rower`, `WeightBench`, `DumbbellRack`, `CafeTable`, `ComputerDesk`, `TreatmentBed`, `SpectatorStand` (with its `seats.json`).
- **Sitting reference:** UAL1 `Sitting_Idle_Loop`, as used in ANIM-001.

## Outputs (all under `ArtSource/Animations/Own/`)
- `scripts/build_room_anims.py` and a new `RoomAnims.blend`. Don't change existing blends or clips.
- `export/Member_A@<Clip>.fbx` for each clip.
- `export/room_anims.json`: the use point of each clip (see Specs).
- `review/ANIM-003/` (git-ignored): a contact sheet per clip **with the real furniture model** (front and side, about 8 frames) and `checks.json`.

## Clips (25 fps, in place, seamless loops), most important first
| # | Clip | Length | What happens |
|---|---|---|---|
| 1 | `TT_Gym_Bike` | 1–2 s | Pedalling on `ExerciseBike`, hands on the handlebar. |
| 2 | `TT_Gym_Treadmill` | 0.7–1.2 s | Easy jog on `Treadmill`, feet landing on the belt. |
| 3 | `TT_Spectator_Clap` | 2–3 s | Seated on `SpectatorStand`, clapping. |
| 4 | `TT_Spectator_Cheer` | 2–4 s | Seated, both arms up, then back down to the sitting pose. |
| 5 | `TT_Cafe_Drink` | 5–7 s | Seated at `CafeTable`: lift a cup with the right hand, sip, put it down, look around. |
| 6 | `TT_Desk_Type` | 4–6 s | Seated at `ComputerDesk`, typing, one short look up. |
| 7 | `TT_Gym_Row` | 2–3 s | Full stroke on `Rower`: legs, back, arms, return. |
| 8 | `TT_Gym_Dumbbell` | 2–4 s | Standing, alternating arm curls. |
| 9 | `TT_Gym_BenchPress` | 2–4 s | Lying on `WeightBench`, pressing the bar up and down. |
| 10 | `TT_Physio_Lie` | 4–6 s | Lying on the back on `TreatmentBed`, calm breathing. |

If you run short of time, finish the clips in this order and say which are missing.

## Specs
- **Use point:** for each clip, `room_anims.json` gives the character root's position and turn **relative to the furniture's pivot**, in Unity axes (metres, degrees), plus the furniture name. For several seats (café chairs, stand rows), give it for one seat and say which. Example: `{"clip": "TT_Gym_Bike", "furniture": "ExerciseBike", "position": [0, 0, 0], "yaw": 0}`.
- **Character root** is at floor level, also when sitting or lying; the clip raises the body through the pelvis.
- **Contact:** hands, feet, hips and back stay within 2 cm of the surface they touch, and nothing passes visibly into the furniture.
- **Moving machine parts:** don't animate the furniture. If a clip needs a moving part (pedals, rower handle and seat, bench bar), say in the Result whether it is a separate child in the existing FBX and give the movement it would need.
- **Held props:** none in the FBX files. For cup and dumbbells, give the right- and left-hand bone offset the prop would need.
- **Seam:** first and last frame match (< 1° largest bone rotation difference). Seated clips start and end in the UAL1 sitting pose, adjusted to the seat height.
- **Style:** calm, natural, readable from 10–20 m. No extreme twists.
- **Licences:** hand-keyed by you. No downloads, no generators.

## Done when
- [ ] Each finished clip has an FBX with the armature and one action, 25 fps, stated length, and bones matching the rally export.
- [ ] `checks.json` holds length, seam and contact distances, all within limits.
- [ ] `room_anims.json` has a use point for every finished clip.
- [ ] Contact sheets rendered with the real furniture and looked at.
- [ ] Result filled in: files, numbers, moving parts, prop offsets, missing clips, open issues.

## Notes for running Blender
**The PC has limited memory, and Unity may be open.** Run one headless Blender at a time and make sure it exits.

## Result (Codex fills in)

### Files and measurements

- [Build script](../../ArtSource/Animations/Own/scripts/build_room_anims.py), 44,525 bytes. Run with the documented Blender executable using `-b -noaudio -t 2 --python-exit-code 1 -P <script>`, then run Blender separately with `-- --render`.
- [RoomAnims.blend](../../ArtSource/Animations/Own/RoomAnims.blend), 2,240,859 bytes, with Member_A and the ten original actions.
- [room_anims.json](../../ArtSource/Animations/Own/export/room_anims.json), 88,699 bytes, provides every furniture use point, sampled preview part transforms in clip space and hand-local prop offsets.
- [checks.json](../../ArtSource/Animations/Own/review/ANIM-003/checks.json), 43,786 bytes. The ten contact sheets are 1,856 × 580 px each, with eight poses in two views staged on the real FBXs.

Positions and yaw are relative to the furniture pivot in Unity X-right, Y-up, Z-forward axes. Contact is the largest absolute measured gap at an intended support, grip or touch across the sampled frames.

| Clip | Frames / seconds | FBX bytes | Furniture use point (X, Y, Z / yaw) | Max contact gap | Review |
|---|---:|---:|---|---:|---|
| [TT_Gym_Bike](../../ArtSource/Animations/Own/export/Member_A@TT_Gym_Bike.fbx) | 1–41 / 1.60 | 480,588 | ExerciseBike (0, 0, 0.25) / 0° | 13.3 mm | [Sheet](../../ArtSource/Animations/Own/review/ANIM-003/TT_Gym_Bike_contact_sheet.png) |
| [TT_Gym_Treadmill](../../ArtSource/Animations/Own/export/Member_A@TT_Gym_Treadmill.fbx) | 1–25 / 0.96 | 439,212 | Treadmill (0, 0, 0.88) / 0° | 16.6 mm | [Sheet](../../ArtSource/Animations/Own/review/ANIM-003/TT_Gym_Treadmill_contact_sheet.png) |
| [TT_Spectator_Clap](../../ArtSource/Animations/Own/export/Member_A@TT_Spectator_Clap.fbx) | 1–61 / 2.40 | 536,412 | SpectatorStand (0, 0, 0.7) / 0° | 12.4 mm | [Sheet](../../ArtSource/Animations/Own/review/ANIM-003/TT_Spectator_Clap_contact_sheet.png) |
| [TT_Spectator_Cheer](../../ArtSource/Animations/Own/export/Member_A@TT_Spectator_Cheer.fbx) | 1–76 / 3.00 | 587,820 | SpectatorStand (0, 0, 0.7) / 0° | 12.0 mm | [Sheet](../../ArtSource/Animations/Own/review/ANIM-003/TT_Spectator_Cheer_contact_sheet.png) |
| [TT_Cafe_Drink](../../ArtSource/Animations/Own/export/Member_A@TT_Cafe_Drink.fbx) | 1–151 / 6.00 | 825,852 | CafeTable (0, 0, 0.12) / 0° | 12.4 mm | [Sheet](../../ArtSource/Animations/Own/review/ANIM-003/TT_Cafe_Drink_contact_sheet.png) |
| [TT_Desk_Type](../../ArtSource/Animations/Own/export/Member_A@TT_Desk_Type.fbx) | 1–126 / 5.00 | 745,292 | ComputerDesk (0, 0, 0.95) / -180° | 16.2 mm | [Sheet](../../ArtSource/Animations/Own/review/ANIM-003/TT_Desk_Type_contact_sheet.png) |
| [TT_Gym_Row](../../ArtSource/Animations/Own/export/Member_A@TT_Gym_Row.fbx) | 1–66 / 2.60 | 567,996 | Rower (0.45, 0, 0.275) / -90° | 12.9 mm | [Sheet](../../ArtSource/Animations/Own/review/ANIM-003/TT_Gym_Row_contact_sheet.png) |
| [TT_Gym_Dumbbell](../../ArtSource/Animations/Own/export/Member_A@TT_Gym_Dumbbell.fbx) | 1–86 / 3.40 | 627,948 | DumbbellRack (0, 0, 0.97) / -180° | 2.9 mm | [Sheet](../../ArtSource/Animations/Own/review/ANIM-003/TT_Gym_Dumbbell_contact_sheet.png) |
| [TT_Gym_BenchPress](../../ArtSource/Animations/Own/export/Member_A@TT_Gym_BenchPress.fbx) | 1–81 / 3.20 | 593,548 | WeightBench (0, 0, 0.763) / 0° | 15.3 mm | [Sheet](../../ArtSource/Animations/Own/review/ANIM-003/TT_Gym_BenchPress_contact_sheet.png) |
| [TT_Physio_Lie](../../ArtSource/Animations/Own/export/Member_A@TT_Physio_Lie.fbx) | 1–126 / 5.00 | 722,908 | TreatmentBed (0.05, 0, 0.35) / -90° | 16.4 mm | [Sheet](../../ArtSource/Animations/Own/review/ANIM-003/TT_Physio_Lie_contact_sheet.png) |

Spectators use the front-row centre seat (row 1, column 3 from `seats.json`), and the café uses near chair 1. The source UAL1 sitting reference pelvis is at 0.5415 m. The fitted neutral start/end poses are at 0.547 m on the stand and café seats and 0.551 m on the desk chair. Thighs slope down 15.9–17.6° on Member_A after fitting both feet to their supports.

### Moving parts and props

The stock FBXs group these parts in material meshes. Each moving assembly needs an independent transform in the game. The contact sheets reposition the corresponding stock triangles in the review scene. No furniture animation asset was exported.

- Bike crank rotates once per 1.60 s about the lateral axle at model Blender (0, −0.405, 0.398) m. The opposed pedal platforms orbit at radius 0.129 m and stay level.
- Treadmill belt needs rearward surface motion at about 1.25 m/s over the stance phase. The belt is part of the rubber material mesh.
- Rower seat slides 0.192–0.559 m forward from its parked position. The handle shifts 0.140–0.807 m towards the player and rises 0.168–0.247 m from its parked position. The report and use data use clip space for these offsets.
- Bench bar starts unracked. Its centre runs at 0.792–0.995 m high and shifts 0.129–0.262 m towards the lifter's feet from its stock rack position.
- Café cup centre in `hand_r` bone-local Blender metres is (−0.01870, 0.06275, 0.00943). Preview prop attaches from source frame 37 and is released at 109. Table-rest centre in clip-space Unity metres is (0.118, 0.798, 0.357).
- Dumbbell handle centres in Blender bone-local metres are (−0.01725, 0.06263, 0.00806) for `hand_r` and (0.01725, 0.06263, 0.00806) for `hand_l`. `room_anims.json` includes the grip axes and orientations. Cup and dumbbells are preview geometry in the sheets.

### QA and open issues

- Re-imported ten armature-only FBXs. Each declares 25 fps, has one named take and matches all 53 forehand bone names and parents. Each root stayed at floor height with 0 m drift. The largest readback seam was 0.000005°. All ten use points are present.
- Contact measurements against the imported FBX surfaces and staged props are within 20 mm. Inspected both views on all ten sheets. The largest sampled inward depth was 18.6 mm.
- The required game-profile check on the inherited 9,164-triangle review mesh, with one material, reported 352 vertices with over four influences and 41 coplanar overlap pairs as errors. It also reported 15.67% sampled UV overlap, 18 wire edges and three back-to-back face pairs. The FBXs contain no skin or mesh.
- All ten clips were delivered. Blender build, FBX readbacks and rendering ran serially and exited successfully. Unity Humanoid retargeting, runtime alignment across body variants, equipment motion and the 10–20 m game view remain unchecked.

### Sources

Hand-authored FK bakes, original cup and dumbbell preview geometry. Reused the existing Member_A rig and mesh, the forehand FBX for export hierarchy comparison, and the CC0 Quaternius UAL1 `Sitting_Idle_Loop` first pose for sitting reference. The real furniture inputs were the nine own FBXs named in the table from `RoomFurniture`, `ClubItems` and `TournamentHall`, plus `TournamentHall/review/seats.json`. SHA-256 readback confirmed all original inputs were unchanged.

## Review (Claude, 2026-12-12)
**Accepted.** Not in the game yet.
- **Files re-checked** in a clean headless Blender: all ten have one armature, one action, 25 fps, the stated length, matching bones, and a 0.000° seam. `room_anims.json` has ten use points.
- **Contact sheets looked at:** every activity is recognisable and sits properly on the real furniture.
- **Taken from the Result, not re-measured:** contact gaps (largest 16.6 mm).
- **For integration:**
  - `TT_Desk_Type` and `TT_Spectator_Clap` start and end with the hands in the lap, as the spec asked. Played end to end, the hands drop every loop. Loop only the middle (typing about 1.24–3.76 s, clapping about 0.52–1.88 s) and use the rest as start and end.
  - Use points are for one café chair and one stand seat; the other seats must be worked out from the chair layout and `seats.json`.
- **Follow-up:** pedals, rower seat and handle, bench bar and treadmill belt are merged into the furniture meshes, so they can't move: ART-014.
- **Open:** Unity retargeting, fit on the other bodies, phone.
