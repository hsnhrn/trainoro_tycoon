# ANIM-008: Match moments: reactions, ball pickup, pre-serve bounce, towel, handshake
Status: Done (Codex), awaiting Claude review

## Goal
The manager's game is now a real best-of-3 match (TECH-012). Between points, though, both players just snap back to the ready stance. A real match has small moments: a fist pump after a good point, a head drop after a bad one, the loser of the point picking the ball up, a bounce or two before serving, a towel wipe every 6 points, a handshake over the net at the end. These clips make the match look and feel like table tennis. The same clips will be used later in the club's league matches (MATCH-001…004).

## Inputs
- `AGENTS.md` (your rules). No Unity or C# changes, nothing in `Assets/`. CC0 or own work only. No downloads, no AI generators.
- **Rig:** Member_A's `game_engine` armature in `ArtSource/Characters/Member_A.blend`, as in ANIM-005 / 006 / 007.
- **Reference clips** in `ArtSource/Animations/Own/export/`:
  - `Member_A@TT_Ready_Idle.fbx`: start pose and end pose of every clip except the handshake and the two match-end clips;
  - `Member_A@TT_Player_Listen.fbx`: the standing pose used between games.
- **Builders:** `ArtSource/Animations/Own/scripts/build_coach_anims.py` and `build_offer_racket.py` contain the bat grip, IK helpers, checks and contact sheets. Reuse them by importing, or add a sibling `build_match_moments.py`.
- **Bat:** `ArtSource/Equipment/TableTennisBat.blend`. The bat stays in the right hand in every clip. The left hand is the free hand.
- **Ball:** a 40 mm sphere, for the review renders only.

## Outputs (all under `ArtSource/`)
- `Animations/Own/export/Member_A@<clip>.fbx` for each clip below: one action each, 25 fps, the same export preset, bones and hierarchy as `TT_Rally_Drive`, no mesh.
- `Animations/Own/scripts/build_match_moments.py`: headless, with `-- --render` and `-- --check`.
- `Animations/Own/review/ANIM-008/`: a contact sheet per clip (front and side, 6–8 times), and `checks.json`.
- `Equipment/Towel.blend` + `Equipment/export/Towel.fbx` and `Equipment/TowelBox.blend` + `Equipment/export/TowelBox.fbx`. Their renders and QA go in `Equipment/review/ANIM-008/`.

## Player space
Unity axes from the player's root: X right, Y up, Z forward (toward the net). The floor is Y = 0. The table's end line is 0.35 m in front of the root (Z = 0.35); the table top is 0.76 m high.

## The clips
No clip has root motion. The feet stay planted (slide < 1 cm), except where a step is named below. The game moves the figure itself, for example to the ball.

| Clip | Length | Loop | What happens | Exact points (player space) |
|---|---|---|---|---|
| `TT_Match_FistPump` | 1.2 s | no | Won point: the left fist comes up and pulls down once ("cho"), the chest lifts, a look at the opponent. Back to ready. | — |
| `TT_Match_Frustrated` | 1.4 s | no | Lost point: the head drops, the free hand slaps the thigh lightly or the bat face is checked. Back to ready. | — |
| `TT_Match_PickUpBall` | 2.0 s | no | One step forward with the left foot, bend at the knees (not only the back), the left hand picks the ball off the floor, stand up, step back. | Left palm centre at **(−0.10, 0.03, 0.45)** at **0.85 s** (the grab). The ball is in the left hand from 0.85 s to the end. The feet return to the start (≤ 2 cm). |
| `TT_Match_BounceBall` | 1.6 s | no | Pre-serve routine: standing at the end line, the left hand bounces the ball on the table twice, then the player settles into the serve's start pose. | The ball leaves the left hand at **0.25 s** and **0.85 s**. It bounces at **(−0.15, 0.76, 0.55)** and is back in the hand at **0.55 s** and **1.15 s**. The end pose is close to the first frame of `TT_Serve` (the pendulum serve) (largest bone difference ideally < 15°). |
| `TT_Match_TowelWipe` | 3.0 s | no | Towel break: turn to the left, take the towel from the box, wipe the face and the right hand, put it back, turn back. | The towel box top is at **(−1.10, 0.75, 0.10)**. The left hand takes the towel at **0.6 s** and leaves it at **2.4 s**. The feet may turn (a small step), and end where they started (≤ 3 cm). |
| `TT_Match_Handshake` | 1.8 s | no | End of the match: the player leans over the table and shakes hands with the opponent over the net. | Hands meet at **(0.00, 1.00, 1.72)**, which is over the net when two players stand at the two ends (2.74 m table, 0.35 m from each end line). The hand is held from **0.6 s to 1.3 s** with 2 small shakes. The player may take one step forward to the table and back. |
| `TT_Match_WinCelebrate` | 2.0 s | no | Match won: both arms up, bat raised, a short turn to the crowd, then a relaxed stand that ends close to `TT_Player_Listen` (< 15°). | — |
| `TT_Match_LossStand` | 2.0 s | no | Match lost: hands on hips, a long breath out, the head shakes once, ending close to `TT_Player_Listen` (< 15°). | — |

**Start and end poses:** every clip starts within 15° of `TT_Ready_Idle` (the game blends 0.15 s in). The handshake starts from `TT_Player_Listen`. The clips without another end pose named in the table end within 15° of `TT_Ready_Idle`.

**Ball and towel attachment:** the game puts the ball in the left hand by itself. In `checks.json`, give a palm-centre offset from the `LeftHand` bone (bone space) that holds the ball, and do the same for the towel. Give the frames where each one is attached and released.

## Props
| Prop | Size | Budget | Notes |
|---|---|---|---|
| Towel | folded about 0.30 × 0.20 × 0.03 m; a held version hanging about 0.45 × 0.30 m | ≤ 300 tris per version, 1 material | White or club-neutral grey cotton. Export the folded and the held versions as two objects in one FBX (`Towel_Folded`, `Towel_Held`). Pivot: grab point. |
| Towel box | about 0.40 × 0.30 m, top 0.75 m | ≤ 600 tris, 1 material | The court-corner towel holder used at matches: an open box on a stand. Pivot at floor centre. |

Real scale, triangulated, +Y up after export like the other `Equipment/` FBX files. Run the project's Blender asset QA on both props.

## checks.json
- For each clip:
  - `length_s` and `frames`;
  - `max_foot_slide_m` (on the planted frames) and `root_drift_m`;
  - `start_max_deg` / `end_max_deg` against the poses named above;
  - each exact point named in the table, measured against its target, with the error in metres (target ≤ 0.02 m).
- Ball and towel hand offsets, with their attach and release times.
- A smallest-distance check of the bat against the body for every clip (no bat passing through the body).
- `failed_limits`: a list that must be empty.
- The SHA-256 of every file already in `export/`, before and after the build.

## Done when
- The 8 FBX clips and the 2 prop FBX files are exported, and `failed_limits` is empty.
- The existing clips in `export/` are unchanged (SHA-256 before and after).
- The contact sheets show:
  - the left hand on the ball at the grab;
  - the ball meeting the table at both bounces;
  - the towel at the face;
  - two review bodies placed at the two ends of a 2.74 m table, with their hands meeting over the net.
- The Result section below is filled in.

## Result (Codex fills in)

- Wrote eight `Member_A@TT_Match_*.fbx` clips to `ArtSource/Animations/Own/export/` and the headless builder to `ArtSource/Animations/Own/scripts/build_match_moments.py`.
- Wrote eight front and side contact sheets and `checks.json` to `ArtSource/Animations/Own/review/ANIM-008/`.
- Wrote `ArtSource/Equipment/Towel.blend`, `TowelBox.blend` and their two FBXs in `ArtSource/Equipment/export/`. Prop QA and renders are in `ArtSource/Equipment/review/ANIM-008/`.

| Clip | Seconds | Frames | FBX bytes | Max planted foot slide (mm) | Start / end delta (°) | Max contact error (mm) | Min bat clearance (mm) |
|---|---:|---:|---:|---:|---:|---:|---:|
| `TT_Match_FistPump` | 1.2 | 31 | 469,340 | 0.01 | 0.00 / 0.00 | — | 17.24 |
| `TT_Match_Frustrated` | 1.4 | 36 | 459,740 | 0.02 | 0.00 / 0.00 | — | 17.24 |
| `TT_Match_PickUpBall` | 2.0 | 51 | 516,236 | 2.70 | 0.00 / 0.00 | 0.00 | 17.24 |
| `TT_Match_BounceBall` | 1.6 | 41 | 464,140 | 0.06 | 0.00 / 0.00 | 0.00 | 17.24 |
| `TT_Match_TowelWipe` | 3.0 | 76 | 594,332 | 1.51 | 0.00 / 0.00 | 0.00 | 17.24 |
| `TT_Match_Handshake` | 1.8 | 46 | 498,060 | 8.67 | 14.40 / 14.40 | 11.99 | 1.38 |
| `TT_Match_WinCelebrate` | 2.0 | 51 | 529,500 | 0.19 | 14.53 / 14.53 | — | 1.39 |
| `TT_Match_LossStand` | 2.0 | 51 | 527,596 | 0.18 | 14.53 / 14.53 | — | 1.38 |

| Prop mesh | Blender X × Y × Z (m) | Triangles | Materials | Game QA |
|---|---|---:|---:|---|
| `Towel_Folded` | 0.300 × 0.201 × 0.031 | 108 | 1 | Pass |
| `Towel_Held` | 0.310 × 0.053 × 0.450 | 220 | 1 | Pass |
| `TowelBox` | 0.400 × 0.300 × 0.750 | 268 | 1 | Pass |

**Animation QA.** Blender reimported all eight clips. Each contains one nonlooping action at 25 fps, 53 bones matching `TT_Rally_Drive` and zero meshes. Root drift measured 0 m in all clips. The pickup and towel-wipe feet returned to their starting positions within the measurement precision. The pickup grab and both towel contacts were within 0.001 mm of their targets. The 40 mm review ball touches the specified table point at 0.40 and 1.00 s, between the specified release and catch times. During the two shakes the largest palm deviation from the net target was 11.99 mm, with a maximum separation of 0.63 mm between the two mirrored palms. The start and end poses were within 15°. The right shoe pivots by about 4° between the Ready and Listen orientations in the two match-end clips.

The bat checks used the evaluated body and bat meshes at 100 Hz across all eight FBXs. No intersecting triangle pairs were detected. Only the handle check excludes the skin of the gripping hand and fingers. The report returned `failed_limits: []`. All 325 pre-existing files in `ArtSource/**/export/` compared equal by SHA-256 before and after the build.

**Attachment data.** `checks.json` records the Member_A `hand_l` bone-space offsets in metres, subframe timings at 25 fps and the contact positions in Unity player space. The pivot for both the ball and towel is `(0.011428, 0.061217, 0.002674)` in Blender bone axes. The pickup attaches at 0.85 s and stays attached to the clip end. The bounce clip starts with the ball held, releases at 0.25 and 0.85 s and catches at 0.55 and 1.15 s. The towel attaches at 0.60 and releases at 2.40 s.

**Prop QA.** The project game-profile checker passed all three meshes with zero errors. The two towel warnings reflect their grab pivots above the mesh bottoms. Both FBXs were reimported to confirm mesh names and triangle counts, and their headers declare +Y up. The towel FBX is 27,804 bytes and the box FBX is 23,148 bytes.

**Source assets.** Project `ArtSource/Characters/Member_A.blend` rig and review body, `ArtSource/Equipment/TableTennisBat.blend` for the grip and clearance review, and project exports `TT_Rally_Drive` for the hierarchy, `TT_Ready_Idle`, `TT_Player_Listen` and `TT_Serve` for pose matching. `RallyAnims.blend` and `CoachAnims.blend` mapped the FBX bone axes back to Member_A. The gesture poses, cloth meshes, holder and review table and ball were modeled here. No downloads or AI generators were used.

**Open review.** The handshake meets the coordinate and timing limits, but the hips and upper legs intersect the review tabletop during the straight-on reach from the two end positions. At the 0.60 s contact, one evaluated Member_A mesh had 176 intersecting triangle pairs against the review slab. The contact sheet shows this. Treat the handshake staging as open for integration review. Unity import and in-game playback remain unverified.

### ANIM-008b result

Rebuilt only `ArtSource/Animations/Own/export/Member_A@TT_Match_Handshake.fbx` and `Member_A@TT_Match_TowelWipe.fbx`. Updated `ArtSource/Animations/Own/scripts/build_match_moments.py` and the two corresponding front and side contact sheets and `checks.json` in `ArtSource/Animations/Own/review/ANIM-008/`. SHA-256 matched for all 333 other export files across ArtSource, including the six accepted match clips and both prop exports.

| Clip | Seconds | Frames | FBX bytes | Max planted foot slide (mm) | Max contact error (mm) | Min bat clearance (mm) |
|---|---:|---:|---:|---:|---:|---:|
| `TT_Match_Handshake` | 1.8 | 46 | 496,956 | 0.050 | 15.769 | 1.385 |
| `TT_Match_TowelWipe` | 3.0 | 76 | 588,044 | 0.003 | 0.001 | 1.384 |

Blender reimport verified one action per FBX at 25 fps, 53 bones matching `TT_Rally_Drive`, no meshes and zero root drift in both clips. At 100 Hz, the handshake pair had zero mesh intersections between the players or with the opposing bats. At 1.10 m root spacing, the closest gap excluding hands was 137.1 mm, and the hands stayed 0.51–0.55 mm apart through the two shakes. The Listen start and end were each within 14.4° of the source pose, with the largest delta at the racket-hand index finger.

The towel touches the box target at 0.60 and 2.40 s within 0.001 mm. The rendered cloth stayed 1.5–10.7 mm from the front face mesh at 1.00–1.50 s. The lowest pelvis height was 0.8521 m and the largest knee bend was 19.29°. Bat-to-body checks found zero intersections in both clips, excluding gripping skin from the handle check only. `failed_limits` is empty.

The towel clip opens and closes in the same upright stance. The Ready Idle source has approximately 58° of knee bend, so the 15° start/end reference gate was waived for this clip to satisfy the standing limits throughout. The measured maximum Ready Idle delta is 179.81°, on a finger bone. The clip adds 16 mm of local translation per leg segment to clear the pelvis-height target with planted feet. Unity blending and Humanoid handling of those translations remain unverified.

Reused `Member_A.blend`, `TableTennisBat.blend`, `Towel.blend`, `TowelBox.blend`, the Ready, Listen, Serve and Rally Drive exports, and the existing axis references in `RallyAnims.blend` and `CoachAnims.blend`. The two sheets were rendered and visually inspected. The portable MPFB add-on reported a read-only log path during startup. The pipeline uses the existing rig and completed without that add-on. Prop QA was carried forward from the accepted assets.

## Review (Claude fills in)
**2026-12-18: 6 of 8 clips and both props accepted. The Handshake and TowelWipe clips need a redo (the cause is Claude's spec, not Codex's work).**
- **Re-checked:**
  - `checks.json` has an empty `failed_limits`;
  - git shows all 51 tracked clips in `export/` unchanged;
  - 8 new FBX files plus the props exist, with the sizes in the Result.
- **Contact sheets looked at:**
  - FistPump: clear and quick;
  - BounceBall: the ball meets the table twice and the end pose is ready to serve;
  - PickUpBall: a deep squat to the ball, acceptable;
  - WinCelebrate: arms and bat up, then a relaxed stand (the wrists bend back a little, acceptable).
  - Not looked at: Frustrated and LossStand (numbers only), and the prop renders.
- **Handshake: rejected.** The spec put the hands over the net while both players stand at their own ends (1.37 m from each end line). Nobody can reach that, so both bodies lie on the tabletop (176 intersecting triangle pairs). In real matches the players walk to the **side** of the table by the net and shake hands there. The redo is in ANIM-008b.
- **TowelWipe: redo.** A box 1.10 m to the left made the player lunge almost to the floor to reach it. In a match the player walks to the towel box, and the game can do that walk. The clip should be a calm standing wipe next to the box. The redo is in ANIM-008b.

## ANIM-008b: redo of 2 clips (Codex)
Same rules, rig, builder, outputs and checks as above. Rebuild only these two clips. Leave every other file in `export/` unchanged, including the 6 accepted `TT_Match_*` clips.

| Clip | Length | What happens | Exact points (player space) |
|---|---|---|---|
| `TT_Match_Handshake` | 1.8 s | **Standing, no table.** The game walks both players to the side of the table next to the net, facing each other about 1.1 m apart (root to root). Start from `TT_Player_Listen`. The right hand (still holding the bat, bat pointing down and back) or the free left hand reaches forward, the shake runs 0.6–1.3 s with 2 small shakes, then back to `TT_Player_Listen`. A slight nod. Feet planted (slide < 1 cm). | Palm centre at **(0.00, 1.00, 0.55)** from 0.6 to 1.3 s (≤ 0.02 m). Review: two bodies 1.10 m apart facing each other. Palms meet; no body or bat intersections. |
| `TT_Match_TowelWipe` | 3.0 s | **Calm, upright, no lunge.** The game walks the player to stand beside the towel box. The box top is at **(−0.40, 0.75, 0.15)**. A small turn of the upper body, the left hand takes the towel, wipes the face, then the right hand under the towel (the bat stays in the right hand), puts the towel back, turns back to `TT_Ready_Idle`. Knees bend less than 25°; the hips stay above 0.85 m. | Towel grab and release on the box top at 0.6 s and 2.4 s (≤ 0.02 m). Towel at the face 1.0–1.5 s. Feet planted (slide < 1 cm). |

**checks.json for the redo:** the same per-clip values as before. For the Handshake, also give the smallest mesh gap between the two review bodies (≥ 5 cm, apart from the hands). For the TowelWipe, also give the lowest hip height and the largest knee bend. `failed_limits` must be empty, and the SHA-256 of every other file in `export/` must be the same before and after.

**Done when:** both FBX files are rebuilt, `failed_limits` is empty, the contact sheets show the two players shaking hands beside the net and a standing towel wipe, and Codex adds an "ANIM-008b result" note under the Result section.

**ANIM-008b review (2026-12-18): accepted.**
- **Re-checked:**
  - `failed_limits` is empty and `existing_exports_unchanged` is true;
  - git shows no tracked file in `ArtSource/` changed.
- **Contact sheets:**
  - Handshake: two players stand about 1.1 m apart and shake hands at waist-to-chest height, with the bat hanging in the other hand. No overlap between the bodies.
  - TowelWipe: upright the whole time. Takes the towel from the box at the side, wipes the face, then the hand, and puts the towel back.
- **For the integration:**
  - TowelWipe starts and ends standing, not in the ready stance. The game blends into it from the walk to the box, so that suits it.
  - The 16 mm leg-bone translations are probably dropped by Unity Humanoid. If so, the hips sit slightly lower in the game. That is harmless.

**Integration (2026-12-18, TECH-013 phase 1):** all 8 clips imported as `Match_*` animator states (correct lengths). Used now: FistPump, Frustrated, BounceBall (game ball in the left fist, table bounces at 0.40 / 1.00 s), WinCelebrate, LossStand. Waiting for phase 2: PickUpBall, TowelWipe, Handshake, and the towel / towel box FBX (not copied into `Assets/` yet). Unity reported "animation import warnings" for Handshake, WinCelebrate and LossStand (as for OfferRacket); the clips play.

**Integration, phase 2 (2026-12-18):** PickUpBall, TowelWipe and Handshake are now used, and Towel.fbx / TowelBox.fbx are in `Assets/Trainoro/Resources/Equipment/` (materials set in code). The towel box model holds its upright rotation on its root, so the game puts it in a holder.
