# CHAR-008: Hall staff: receptionist, cleaner, café staff, physio (bodies, work clips, mop props)
Status: Integrated 2026-12-18 (SYS-002 part 3)

## Goal
The club can now hire hall staff (SYS-002). There are four jobs, each a named person with 1–5 stars:
- **Receptionist**: stands behind the reception desk.
- **Cleaner**: mops the hall and the rooms.
- **Café staff**: works behind the café counter.
- **Physio**: treats players on the treatment bed.

The player should see them at work and recognise each job at a glance. This task makes:
- **4 bodies** in job clothes;
- **4 work loops**, one per job;
- **2 props**: a mop, and a mop bucket on wheels.

The game logic is Claude's work; you make only the art.

## What the game does with them (context)
- **Seen from:** 2–5 m in walk mode, 8–25 m from the tycoon camera. Up to 4 staff on screen per hall.
- **Role colour:**
  - Unity tints the white area of `<Name>_ClothMask.png` with the job colour.
  - The colours are about sRGB: Receptionist teal (20, 150, 160), Cleaner green (70, 160, 60), Café burgundy (150, 40, 60), Physio light blue (110, 170, 230).
  - Only the work top is tinted. The tinted fabric must be light or mid-tone and fairly plain, as in CHAR-007.
- **Other clips:** the game also uses the existing walk, idle and talk clips on these bodies, so clothes must survive walking and the work loops below.
- **The cleaner's mop:** the game puts the mop in the cleaner's right hand, attached to the same hand bone as the players' bats. The bucket stands on the floor beside the cleaner.

## Inputs
- `AGENTS.md` (your rules). No Unity or C# changes, nothing in `Assets/`. CC0 or own work only. No downloads, no AI generators.
- **Bodies:** your CHAR-002 / 003 / 007 pipeline in `ArtSource/Characters/`: `scripts/build_character.py`, `make_workwear.py`, `run_sportswear_batch.py`, `verify_sportswear.py`, `specs/*.json`.
- **Rig and clips:**
  - Member_A's `game_engine` armature in `ArtSource/Characters/Member_A.blend`, as in ANIM-005…008. All bodies share that rig.
  - Use `ArtSource/Animations/Own/export/Member_A@TT_Player_Listen.fbx` (or the idle you used before) as the neutral standing pose.
  - Builders to reuse: `ArtSource/Animations/Own/scripts/build_coach_anims.py` and `build_match_moments.py` (IK helpers, checks, contact sheets). Add a sibling `build_staff_work.py`.
- **Furniture to measure the clips against** (read only): `ArtSource/Annex/export/ReceptionDesk.fbx`, `ArtSource/RoomFurniture/export/CafeCounter.fbx`, `ArtSource/RoomFurniture/export/TreatmentBed.fbx` (also `Cup.fbx`). Measure each work-surface height from these files and write it in `checks.json`.

## Part 1: four bodies
| Name | Person | Outfit (tinted part in bold) |
|---|---|---|
| **Staff_Reception** | woman ~35 | **smart polo or blouse**, dark trousers, dark shoes; hair neat |
| **Staff_Cleaner** | man ~50 | **work tunic / short-sleeved coverall top**, grey work trousers, dark work shoes; optional rubber-glove look on the hands (painted, no extra mesh) |
| **Staff_Cafe** | man ~25 | **shirt**, with a dark **apron** (not tinted) from chest to knee; dark trousers, shoes |
| **Staff_Physio** | woman ~40 | **clinical polo** (short sleeves), navy track trousers, white trainers; hair tied back |

- Pick skins, hair and eyebrows that differ from the existing bodies (CHAR-003 / CHAR-007 tables) and from each other.
- No logos, text or brands.
- **Budgets and rig:** as CHAR-007.
  - ≤ 10,000 triangles;
  - 1 material, 1 atlas 1024² RGBA, 1 mask 1024² greyscale, with the tinted garment in the top-right quarter;
  - game_engine rig unchanged (53 bones, rest pose), ≤ 4 weights per vertex, no shape keys, scale 1, feet at 0;
  - one outfit per body.

## Part 2: four work loops
- All are **loops** at 25 fps. They have no root motion, and the feet stay planted (slide < 1 cm) unless a step is named.
- The first and last frames match (< 2°), and start and end within 15° of the neutral standing pose (the game blends 0.25 s).
- **Player space:** X right, Y up, Z forward, floor Y = 0.

| Clip | Length | What happens | Exact points (player space) |
|---|---|---|---|
| `TT_Staff_Mop` | 2.4 s | Mopping: both hands on the mop handle, the right hand higher. The mop head sweeps left-right on the floor in front, with a small weight shift and the body slightly bent. | The mop head stays on the floor (Y ≤ 0.02) at about Z = 0.65, sweeping between X = −0.35 and X = +0.35. Give the hand grip points on the handle. |
| `TT_Staff_DeskWork` | 4.0 s | Behind the reception desk: types or writes on the desk top, looks up and gives a short friendly nod, back to the desk. | The hands work on the desk top at its measured height, at Z = 0.35. |
| `TT_Staff_CafeServe` | 4.0 s | Behind the café counter: wipes the counter with the right hand, then puts a cup forward on the counter with the right hand and lets go. | The counter top at its measured height, at Z = 0.40. The cup is put down at (0.05, top, 0.55). |
| `TT_Staff_PhysioTreat` | 4.0 s | Standing at the side of the treatment bed, both hands press and knead along a patient's leg (the patient is not part of the clip), with a slight lean. | The bed top at its measured height. The hands work between Z = 0.30 and 0.45, X from −0.20 to +0.20. |

**The mop in the hand:** in `checks.json`, give the mop's attachment as an offset and rotation from the `RightHand` bone, so the handle passes through both hands in every frame (the left hand within 2 cm of the handle).

## Part 3: props
| Prop | Size | Budget | Notes |
|---|---|---|---|
| `Mop` | handle about 1.30 m, head about 0.40 × 0.12 m | ≤ 400 tris, 1 material | Light metal or wooden handle, flat microfibre head. Pivot at the right-hand grip, with the handle along local +Y. |
| `MopBucket` | about 0.45 × 0.30 × 0.45 m (a wheeled bucket with a wringer) | ≤ 700 tris, 1 material | Yellow or grey plastic, small wheels. Pivot at floor centre. |

- Real scale, triangulated, +Y up after export like the other `Equipment/` FBX files.
- Run the project's Blender asset QA on both props.
- Output: `ArtSource/Equipment/Mop.blend`, `MopBucket.blend`, `ArtSource/Equipment/export/Mop.fbx`, `MopBucket.fbx`.

## Outputs (all under `ArtSource/`, nothing in `Assets/`)
- **Bodies:**
  - `Characters/specs/Staff_<Job>.json`;
  - `Characters/Staff_<Job>.blend`;
  - `Characters/export/Staff_<Job>/` with the FBX, atlas and mask;
  - textures under `Characters/textures/workwear/`.
- **Clips:**
  - `Animations/Own/export/Member_A@TT_Staff_*.fbx`: one action each, with the same export preset, bones and hierarchy as the ANIM-008 clips, and no mesh;
  - `Animations/Own/scripts/build_staff_work.py`: headless, with `-- --render` and `-- --check`.
- **Props:** `Equipment/Mop*.blend`, `Equipment/export/Mop.fbx`, `MopBucket.fbx`.
- **Review renders:**
  - `Characters/review/`: per body, a sheet (front, side, back, ¾), `_mask_check.png`, and a pose sheet with walk and its work loop;
  - a **tinted line-up** of all four in their job colours, next to Staff_A (orange) and one member in a sports kit.
  - `Animations/Own/review/CHAR-008/`: a contact sheet per clip (front and side, 6–8 times), showing the furniture model and the cup, mop or bucket in place.
  - `Equipment/review/CHAR-008/`: the props.
- **checks.json** in `Animations/Own/review/CHAR-008/`:
  - per clip: `length_s`, `frames`, `loop_seam_deg`, `max_foot_slide_m`, `start_max_deg`, and each exact point against its target (≤ 0.02 m);
  - the measured furniture heights;
  - the mop hand offsets;
  - the SHA-256 of every file already in `export/`, before and after;
  - `failed_limits`, which must be empty.

## Done when
- [ ] The 4 bodies are built by script from their specs (a fresh headless run each). `qa_check.py --profile game` and `verify_sportswear.py` pass.
- [ ] The mask covers only the tinted top. In the tinted line-up, each job reads clearly and differently from players and from the maintenance staff.
- [ ] The 4 clips are exported, `failed_limits` is empty, and the existing clips are unchanged (SHA-256).
- [ ] The contact sheets show the hands on the desk / counter / bed top at the measured height, and the mop head on the floor with both hands on the handle.
- [ ] Both props are exported, and QA passes.
- [ ] The numbers table (tris, materials, bones, max weights, height, sources) and the Result section are filled in. Status `Done (Codex), awaiting Claude review`.

## Result (Codex fills in)

### Files written

- Each `Staff_Reception`, `Staff_Cleaner`, `Staff_Cafe`, and `Staff_Physio` has a spec, Blender source and an export folder with its FBX, atlas and cloth mask under `ArtSource/Characters/`. Procedural uniform, shoe, detail and scalp source textures are in `Characters/textures/workwear/`. Rebuild one body with `Characters/scripts/build_hall_staff.py -- --job Reception|Cleaner|Cafe|Physio` in a fresh headless Blender process.
- The four action-only FBXs are in `ArtSource/Animations/Own/export/`. `Animations/Own/scripts/build_staff_work.py` builds them. Its `-- --check` option re-imports the exports, and `-- --render` also makes the contact sheets. Reports and sheets are in `Animations/Own/review/CHAR-008/`.
- `ArtSource/Equipment/Mop.blend`, `MopBucket.blend`, and `Equipment/export/{Mop,MopBucket}.fbx` were generated with `Equipment/scripts/build_mop_kit.py`. The two prop review sheets and `qa.json` are in `Equipment/review/CHAR-008/`.
- `ArtSource/Characters/review/` contains the four-angle body sheets, mask overlays, walk/work pose sheets, tinted lineup, per-body build and QA JSON, and `hall_staff_verification.json` and `hall_staff_pose_checks.json`. `Characters/scripts/review_hall_staff.py` builds the sheets and calls the existing `verify_sportswear.py` checks with `-- --verify`.

The tinted lineup reads left to right as Reception, Cleaner, Café, Physio, maintenance Staff_A and sports-kit Member_B. The contact sheets use Member_A, the rig that the contact checks measure. The character pose sheets show two existing walk samples and two work samples on each job body.

### Character metrics

Each body has one material, an RGBA 1024 × 1024 atlas and a one-channel 1024 × 1024 role mask. The source rig remains MPFB game_engine. The exported rigs have the 53-bone Member_A hierarchy, no shape keys, unit scale and soles at Z = 0 within 0.1 mm.

| Body | Tris | Materials | Bones | Max weights | Height (m) | BLEND / FBX / atlas / mask (bytes) |
|---|---:|---:|---:|---:|---:|---:|
| Staff_Reception | 8,460 | 1 | 53 | 4 | 1.468 | 3,004,682 / 856,316 / 253,388 / 4,127 |
| Staff_Cleaner | 9,135 | 1 | 53 | 4 | 1.756 | 3,098,467 / 901,068 / 369,668 / 3,230 |
| Staff_Cafe | 9,332 | 1 | 53 | 4 | 1.586 | 3,287,945 / 917,932 / 443,872 / 3,304 |
| Staff_Physio | 9,588 | 1 | 53 | 4 | 1.660 | 2,673,767 / 979,420 / 471,755 / 4,168 |

### Clip and prop metrics

| Clip | Seconds / frames at 25 fps | FBX bytes | Loop seam (°) | Foot slide (mm) | Max contact error (mm) | Opening vs. Listen (°) |
|---|---:|---:|---:|---:|---:|---:|
| TT_Staff_Mop | 2.4 / 61 | 544,620 | < 0.001 | 0.054 | 6.71 | 166.38 |
| TT_Staff_DeskWork | 4.0 / 101 | 658,700 | < 0.001 | 0.019 | 16.96 | < 0.001 |
| TT_Staff_CafeServe | 4.0 / 101 | 658,700 | < 0.001 | 0.071 | 11.22 | < 0.001 |
| TT_Staff_PhysioTreat | 4.0 / 101 | 669,308 | < 0.001 | 0.086 | 17.99 | < 0.001 |

All four FBX round trips contain one action each on the standard Member_A hierarchy and zero meshes. Root drift was 0 m. The 335 pre-existing files in ArtSource export folders retained identical SHA-256 digests. Both digest maps are in `checks.json`.

| Prop | Tris | Materials | Dimensions W × D × H (m) | BLEND / FBX (bytes) |
|---|---:|---:|---:|---:|
| Mop | 296 | 1 | 0.400 × 0.111 × 1.327 in pivot space | 97,110 / 29,500 |
| MopBucket | 692 | 1 | 0.450 × 0.300 × 0.444 | 106,625 / 39,900 |

The mop uses a 1.30 m shaft and a 0.40 × 0.12 m pad. Its FBX pivot is the upper grip, with local +Y toward the shaft cap. The bucket pivot is at floor centre. The two FBXs include their palette images. The mop pad underside measured 2.96–3.15 mm above the floor during the loop. The left palm stayed within 2.51 mm of the shaft and grips 0.126 m below the right hand. `checks.json` records the Member_A `hand_r` attachment, sampled grip coordinates, cup pickup and release timing, and furniture placements.

### QA

- All four bodies passed the Blender game profile. UV-overlap warnings were 16.41%, 11.19%, 11.54%, and 12.81% in job order. The reused UV layouts have overlapping source islands, including hair cards. QA also reported 50, 46, 48, and 96 coincident vertices at mesh seams, and 6, 6, 8, and 3 back-to-back triangle pairs from layered shells. None of the four reports flagged a game-profile error.
- The FBX and mask round trip called `verify_sportswear.py` for all four bodies. It found 1,290 / 1,178 / 1,168 / 1,260 mask-covered shirt triangle centres in job order, zero mask coverage on other triangle centres, and zero nonblack pixels outside the top-right quarter.
- Blender's game profile passed both props. The mop reported 12 back-to-back triangle pairs at overlapping assembled parts and a lowest pivot-space Z of −0.9808 m. The hand-grip pivot puts the pad below the local origin. The bucket reported zero warnings.
- Work surfaces measured from the supplied FBXs were reception **0.750 m** at the staff-side wood desktop, café **1.050 m** at the main counter and physio **0.620 m** at the main treatment pad. Cup height **0.093 m**. The checks use work intervals and FBX samples every 0.01 s, with the movement phases and target points recorded in player space.

### Sources

| Body | CC0 MakeHuman skin | Hair source | Brows | Suit source | Shoes |
|---|---|---|---|---|---|
| Staff_Reception | middleage_asian_female | long01, gathered | eyebrow008 | female_casualsuit01 | shoes05 |
| Staff_Cleaner | old_caucasian_male | short03, reshaped and grey | eyebrow012 | male_casualsuit04 | shoes05 |
| Staff_Cafe | young_african_male | short02, reshaped and darkened | eyebrow001 | male_casualsuit04 | shoes05 |
| Staff_Physio | young_african_female | bob02, gathered | eyebrow004 | female_casualsuit01 | shoes05 |

All use the CC0 low-poly eyes with the brown material and the MPFB base mesh. The uniforms, apron, hair buns and cleaning props use original procedural detailing or geometry. The reviews use existing project assets `Member_A`, `TT_Player_Listen`, UAL1 walk pose samples, `ReceptionDesk`, `CafeCounter`, `TreatmentBed`, `Cup`, `Staff_A` and the `Member_B` sports kit.

### Open issues

- `failed_limits` contains one item, `TT_Staff_Mop: neutral opening`. The opener and closing frame use the two-handed work grip so the pad stays on the floor throughout the loop. The largest opening difference from `TT_Player_Listen` is 166.38° on `index_03_l`, above the 15° limit. The other three clips meet the neutral-opening limit.
- Unity import, job-body retargeting in Unity, and the 0.25 s in-game blend were outside this art pass.

### CHAR-008b work-loop redo

The following clip results supersede the first-pass animation results above. Rebuilt `Member_A@TT_Staff_{Mop,DeskWork,CafeServe,PhysioTreat}.fbx` with `ArtSource/Animations/Own/scripts/build_staff_work.py`. The updated `ArtSource/Animations/Own/review/CHAR-008/` contains the four new contact sheets and `checks.json`. The front and side rows show the FBX round trips on Member_A. The third row fits each accepted job mesh to those measured bone poses for the Blender review.

| Clip | Root to edge (m) | Peak knee flex (°) | Min pelvis / Listen | Peak spine tilt (°) | Max contact error (mm) | FBX bytes |
|---|---:|---:|---:|---:|---:|---:|
| `TT_Staff_Mop` | 0.788 | 28.75 | 1.0292 | 17.06 | 19.94 | 547,180 |
| `TT_Staff_DeskWork` | 0.190 | 21.80 | 1.0395 | 22.93 | 16.96 | 679,388 |
| `TT_Staff_CafeServe` | 0.185 | 17.01 | 1.0455 | 12.97 | 11.22 | 658,236 |
| `TT_Staff_PhysioTreat` | 0.165 | 24.30 | 1.0337 | 44.45 | 17.99 | 697,132 |

The mop distance is the nominal centre-stroke pad depth. The furniture distances run from the root to the near edge of the flat work surface. Contacts moved with the furniture placements. The desktop, counter and bed work surfaces measured 0.750, 1.050 and 0.620 m. The fitted cup-set-down target and event timing are in `checks.json`.

- Sampled the re-imported FBXs every 0.01 s. The maximum ankle spacing across all clips was 0.291 m sideways and 0.132 m front to back. Knee flex is measured at the knee centres, pelvis height is measured against `TT_Player_Listen`, and spine tilt is measured from the pelvis-to-neck line to vertical. Loop seams were under 0.001° and foot slide under 0.02 mm, with zero root drift.
- Desk, café and physio start and end within 14.78° of `TT_Player_Listen`. The mop uses the work-grip opening accepted in the Review section. On the revised sweep, the shaft was 59.79–59.81° to the floor, the pad sole was 0.97–16.95 mm above the floor, and the left palm was at most 3.77 mm from the shaft. The upper shaft runs close to the clothes, with a sampled minimum centreline distance of 7.6 mm from the Member_A torso.
- All four animation-only FBXs passed the round-trip hierarchy, action, frame and mesh checks. `failed_limits` is empty. The before and after SHA-256 maps match for all 349 other exports, including the accepted bodies and props. Headless Blender ran sequentially and all processes exited.
- Sources were the existing Member_A rig and Listen action, the four accepted job meshes and their masks, ReceptionDesk, CafeCounter, TreatmentBed, Cup, Mop and MopBucket. Unity Humanoid retargeting and placement were outside this Blender review.

## Review (Claude fills in)

**2026-12-18, Claude: bodies and props accepted; the 4 work loops go back for a posture redo (CHAR-008b).**
- **Looked at:**
  - `Hall_staff_lineup_tinted.png`: the four jobs read clearly, and differently from the orange maintenance staff and from players. Accepted.
  - The four clip contact sheets.
- **Accepted as they are:**
  - **Bodies:** tris, masks and rig are within limits.
  - **Props:** Mop and MopBucket.
  - **The mop's "neutral opening":** the 166° is the left index finger curled round the handle. Accepted.
- **Rejected: the postures.** Every clip reaches its contact points, but the body gets there in an unnatural way:
  - `TT_Staff_Mop`: a wide, deep squat with the knees far apart. With a 1.3 m handle and the pad 0.65 m in front, people mop almost upright.
  - `TT_Staff_DeskWork` and `TT_Staff_CafeServe`: the feet are planted far back in a lunge and the body leans hard onto the surface.
  - `TT_Staff_PhysioTreat`: a deep crouch at the bed, where a physio bends at the hips with the legs nearly straight.

## CHAR-008b: redo the four work loops (Codex)
Keep the clip names, lengths, loop rules and props. Keep the work-surface heights you measured. Change how the body gets to the work:

- **Stance:**
  - feet about hip-width apart and under the hips;
  - no lunge: the front-to-back distance between the feet ≤ 0.30 m, and between the feet sideways ≤ 0.45 m;
  - a small step or weight shift is fine.
- **Legs:** soft knees only. Knee flexion ≤ 25° at every frame, ≤ 35° for the mop. Pelvis height ≥ 0.93 × its height in `TT_Player_Listen` (≥ 0.88 for the mop).
- **Upper body:**
  - bend at the hips, not the knees, with a straight back;
  - spine forward tilt ≤ 30° for the desk and café, ≤ 45° for the physio, ≤ 25° for the mop.
- **Where the staff stands:** choose the root-to-surface-edge distance yourself, so a relaxed person reaches the work points without leaning onto the surface (for example 0.15–0.25 m from the desk, counter or bed edge). Move the contact targets with it, keeping the same heights. Write that distance per clip in `checks.json` as `root_to_edge_m`; the game places the figure with it.
- **Mop:** an upright two-handed sweep. The arms and shoulders move the mop, with a slight hip turn. The pad stays on the floor in an arc in front (Z 0.6–0.8, X ±0.35). The shaft is at about 50–60° to the floor.
- **checks.json:** add per clip `max_knee_flex_deg`, `min_pelvis_ratio`, `max_spine_tilt_deg` and `foot_spacing_m`, and add each limit above to `failed_limits` when it is not met.
- **Renders:** new contact sheets, with the bodies' own job meshes in one extra row (Staff_Cleaner with the mop, Staff_Reception at the desk, Staff_Cafe at the counter, Staff_Physio at the bed).
- **Unchanged:** existing exports other than these 4 clips stay byte-identical (SHA-256). Set the Status to `Done (Codex), awaiting Claude review` again.


## Review of CHAR-008b (Claude, 2026-12-18)
- **Accepted: all four work loops.** `failed_limits` is empty.
  - `TT_Staff_Mop` and `TT_Staff_PhysioTreat`: contact sheets viewed with the job meshes. They now stand upright and bend at the hips.
  - `TT_Staff_DeskWork` and `TT_Staff_CafeServe`: judged on the numbers (knee ≤ 21.8°, pelvis ratio ≥ 1.03, spine ≤ 23°); their sheets were not viewed.
- **Integration (SYS-002 part 3):**
  - Menu "Trainoro/Build Hall Staff Bodies" imports and builds the 4 bodies. Each body's "Staff" material is its job colour.
  - The 4 clips are Animator states `Staff_Mop`, `Staff_DeskWork`, `Staff_CafeServe` and `Staff_PhysioTreat`.
  - `Mop.fbx` and `MopBucket.fbx` are in `Resources/RoomProps/`. Each is placed through a holder object, so it keeps its import rotation.
  - Work places use `checks.json` `placement_player_m`: furniture at +Z in front of the root, and the root facing the model's +Z.
  - The mop runs from the right fist towards the left fist, with the pad on the floor 0.47 m ahead. It slides in the hands, so every body fits.
- **Seen in Play Mode:**
  - receptionist behind the reception desk and café staff behind the café counter, both facing the customer side;
  - cleaner mopping with the pad flat on the floor and the bucket upright beside him.
- **Not seen:** the physio at a bed (that save has no physio room), the café cup (not used, see below), the phone.
- **Not used:** the café cup staging. The café staff work without a cup prop for now.
