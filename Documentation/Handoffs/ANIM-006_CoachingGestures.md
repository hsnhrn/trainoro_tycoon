# ANIM-006: Coaching gestures (coach, manager and the player who listens)
Status: Integrated 2026-12-16

## Goal
Coaches and the manager now find a player's technique fault and correct it (TECH-003 / TECH-005). In the game a pulsing ring marks the body area of the fault: racket, arms, legs and feet, upper body, toss hand. During the "explain" step the coach plays the generic `Talk` loop, and the player just stands. These clips make the teaching visible on the body:
- the coach points at the faulty area;
- the coach shows the right movement with their own body (knees, waist, blade angle, ready position, toss);
- the coach turns the player's racket by hand;
- the coach approves when the fix works;
- the player listens and nods.

The manager uses the same clips (same humanoid rig) when they CHECK a player. Claude wires them into the lesson and the check (TECH-007).

## Inputs
- `AGENTS.md` (your rules). No Unity or C# changes, nothing in `Assets/`.
- **Rig:** Member_A's `game_engine` armature in `ArtSource/Characters/Member_A.blend`, the same as ANIM-001 / ANIM-004 / ANIM-005.
- **Reference clips:**
  - `ArtSource/Animations/Own/export/Member_A@TT_Rally_Drive.fbx`: right-hand bat grip, ready stance.
  - `Member_A@TT_Ready_Idle.fbx`: the ready pose.
  - `Member_A@TT_Serve.fbx`: open-palm toss.
  - `ArtSource/Animations/UAL1/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx`, clips `Idle_Loop` and `Idle_Talking_Loop`. These are the game's `Idle` and `Talk` states, which these clips blend from and to.
- **Builder examples:**
  - `ArtSource/Animations/Own/scripts/build_room_anims.py` (ANIM-003 style, hand-keyed with IK helpers `solve_chain`, `setting_hand` and so on). Reuse or import it.
  - `build_technique_anims.py` / `build_technique_anims_005.py` (bat grip, checks, contact sheets).
- **Bat:** `ArtSource/Equipment/TableTennisBat.blend` (review only; the game attaches its own bat to the right hand).
- **Table:** 2.74 × 1.525 m, top at 0.76 m. Only needed for the review scene, so you can see the scale.

## Outputs (all under `ArtSource/Animations/Own/`)
- `scripts/build_coach_anims.py`: headless; `-- --render` makes the sheets and `-- --check` re-checks existing exports.
- `CoachAnims.blend`.
- `export/Member_A@<Clip>.fbx`: one action per file, 25 fps, the same export preset, bones and hierarchy as `TT_Rally_Drive`, no mesh.
- `review/ANIM-006/` (git-ignored):
  - a contact sheet per clip: front and side, plus the target marker where a clip aims at something;
  - `checks.json`.

## Setup every clip shares
- **Coach space** (Unity axes, from the coach's root): X right, Y up, Z forward. The coach faces the player they teach.
- **The taught player** stands **0.9 m in front** of the coach (root at Z = 0.9) unless a clip says otherwise. The game turns and places the coach, so you don't need a second character, but put a grey stand-in (a capsule or the Member_A review mesh) at Z = 0.9 in the review render.
- **Right hand:** holds the bat in every coach clip, in the TT_Rally_Drive grip (the game hides the bat when the coach has none, and a closed hand still reads fine). Gestures are made with the **left (free) hand** unless the table says otherwise.
- **Start and end pose:** a relaxed standing pose: feet hip-width, arms down, right hand in the grip. It must be close to `Idle_Loop`'s first frame: report the largest bone difference, ideally under 12°. The game cross-fades 0.25 s, so it does not need to match exactly. Looping clips must close seamlessly (seam < 1°).
- **No root motion.** Feet stay planted (slide < 1 cm), except where a clip says they move; there they return to the start.
- **Readable from 3–20 m** (walk mode is about 3 m behind the manager; the tycoon camera is far). Make gestures clear and slightly bigger than life, but not cartoonish.

## Clips (11)

| Clip | Length | Loop | What it shows | Used for |
|---|---|---|---|---|
| `TT_Coach_PointHigh` | 2.4 s | no | Left arm raises and points at a point **1.20 m high, 0.9 m ahead**, two small emphasis beats, hold, arm down. Head looks at the point. | upper body (chest, too upright), free arm |
| `TT_Coach_PointMid` | 2.4 s | no | The same at **0.95 m high** (the player's racket, hand and hips). | racket faults, toss hand, waist |
| `TT_Coach_PointLow` | 2.4 s | no | The same at **0.45 m high** (knees and feet): the coach leans and bends a little to point down. | straight legs, no recovery |
| `TT_Coach_ShowKnees` | 3.2 s | yes | The coach sinks into a deep athletic stance (knees clearly bent, about 0.12 m lower), taps the thighs with the left hand, rises a little, sinks again. | "bend the knees" |
| `TT_Coach_ShowWaist` | 3.2 s | yes | Ready stance; a slow shadow forehand driven by the waist: hips and shoulders turn back about 45°, then forward. The left hand rests on the left hip to show the turn. | "turn the waist", arm only |
| `TT_Coach_ShowBlade` | 3.2 s | yes | The bat is held in front at chest height, face toward the player. The wrist tilts the blade **open (face up about 35°)**, back to neutral, then **closed (face down about 35°)**, back, with the left index finger pointing at the face. | closed / open blade |
| `TT_Coach_ShowReady` | 3.2 s | yes | A shadow forehand, then a quick recovery: a small split-step hop (feet leave the floor 3–5 cm) back into the ready pose, a hold, repeat. Feet return to the start. | no recovery |
| `TT_Coach_ShowToss` | 3.0 s | yes | Open flat left palm at about 1.0 m, the hand lifts straight up and stops (a toss of at least 16 cm), the palm stays open, the bat hand waits behind. No ball (the game adds one). | low toss, hidden ball |
| `TT_Coach_AdjustRacket` | 2.6 s | no | The left hand reaches forward and right to the player's blade at **(0.30, 0.95, 0.55)** in coach space (the player stands closer here: root at Z = 0.65), holds it from about 0.9 s to 1.7 s and turns it about 30° around the handle axis, then lets go and steps the hand back. | hands-on blade correction |
| `TT_Coach_Approve` | 1.6 s | no | A clear thumbs-up with the left hand and a nod. | the fix worked |
| `TT_Player_Listen` | 4.0 s | yes | The player listens: weight on one leg, bat hand relaxed at the side, the left hand on the hip or crossed at times, two slow nods and a small shift of weight. | the taught player during "explain" |

**Key times for `checks.json` (seconds):**
- Point clips: `hold_start`, `hold_end` and the fingertip direction during the hold, as a unit vector in coach space. The ray from the left index fingertip must pass within 0.08 m of the target point.
- `TT_Coach_ShowBlade`: `open_s`, `closed_s` and the blade normal at each, in coach space.
- `TT_Coach_AdjustRacket`: `grab_s`, `release_s`, and the left palm position at grab, which must be within 0.04 m of (0.30, 0.95, 0.55).
- `TT_Coach_ShowToss`: `release_s` and the palm height at the start and at the top (difference ≥ 0.16 m).
- Every clip: `length_s`, `frames`, `loop`, `seam_deg` (loops), `max_foot_slide_m`, `root_drift_m`, `start_vs_idle_max_deg`, `end_vs_idle_max_deg`.

## Specs
- **Skeleton:** the same 53 bones, names and parents as `Member_A@TT_Rally_Drive.fbx`; one action per file; no mesh, materials or textures in the FBX.
- **Hands:** the left hand gets a readable shape for each gesture: index finger extended for pointing, open flat palm for the toss, thumb up for Approve, a pinch or grip around the blade for AdjustRacket.
- **Bodies:** the same clip plays on all 5 member bodies and both coach bodies through the Unity Humanoid. Avoid poses that only work on Member_A's proportions; for example, keep the hands at least 4 cm away from the body.
- **Licences:** your own keys and the project's existing data only. No downloads, no generators.

## Done when
- [ ] 11 FBX files exported with the stated length; `checks.json` entries are all within limits.
- [ ] The existing clips in `export/` are unchanged (state the SHA-256 of `TT_Rally_Drive`, `TT_Ready_Idle` and `TT_Serve` before and after).
- [ ] You looked at every contact sheet. The pointing clearly aims at the stand-in's chest, racket height or knees; ShowBlade's open and closed faces read from the side; ShowKnees is clearly lower.
- [ ] The Result lists each clip's key times and any open issues.

## Notes for running Blender
**The PC has limited memory and Unity may be open.** Run one headless Blender at a time (`-b -noaudio -t 2 --python-exit-code 1`) and make sure it exits before you start the next one.

## Result (Codex fills in)

Files under `ArtSource/Animations/Own/`. The table gives per-clip sizes for `export/Member_A@<clip>.fbx` and `review/ANIM-006/<clip>_contact_sheet.png`.

- `scripts/build_coach_anims.py` · 38,691 bytes
- `CoachAnims.blend` · 3,481,317 bytes
- `review/ANIM-006/checks.json` · 19,270 bytes

| Clip | Seconds / frames | Loop | Key times (s) | Gesture check | Foot slide (mm) | Seam (°) | FBX / PNG (bytes) |
|---|---:|:---:|---|---|---:|---:|---:|
| `TT_Coach_PointHigh` | 2.4 / 61 | No | reach 0.64, first beat 0.80, recoil 0.92, second beat 1.08, hold start 1.20, hold end 1.76 | 19.1 mm ray miss | 0.001 | 0.00001 | 533,196 / 236,762 |
| `TT_Coach_PointMid` | 2.4 / 61 | No | reach 0.64, first beat 0.80, recoil 0.92, second beat 1.08, hold start 1.20, hold end 1.76 | 19.1 mm ray miss | 0.001 | 0.00001 | 533,260 / 241,394 |
| `TT_Coach_PointLow` | 2.4 / 61 | No | reach 0.64, first beat 0.80, recoil 0.92, second beat 1.08, hold start 1.20, hold end 1.76 | 24.1 mm ray miss | 0.014 | 0.00001 | 533,116 / 249,129 |
| `TT_Coach_ShowKnees` | 3.2 / 81 | Yes | first tap 0.92, rise 1.52, second tap 2.24 | 120 mm pelvis drop | 0.044 | 0.00001 | 624,492 / 244,131 |
| `TT_Coach_ShowWaist` | 3.2 / 81 | Yes | backswing 0.92, forward 1.96 | 45.6° pelvis turn | 0.191 | 0.00001 | 624,348 / 242,901 |
| `TT_Coach_ShowBlade` | 3.2 / 81 | Yes | present 0.52, open 1.04, neutral 1.52, closed 2.08, reset 2.60 | +35.0° / -35.0° face tilt | 0.002 | 0.00001 | 606,252 / 228,146 |
| `TT_Coach_ShowReady` | 3.2 / 81 | Yes | backswing 0.68, stroke 1.12, takeoff 1.36, apex 1.52, landing 1.68, ready 1.88 | 43.0 mm hop | 0.902 | 0.00002 | 623,404 / 384,051 |
| `TT_Coach_ShowToss` | 3.0 / 76 | Yes | palm start 0.84, release 1.24, top hold end 1.64 | 1.000 → 1.205 m palm height | 0.015 | 0.00001 | 599,100 / 220,254 |
| `TT_Coach_AdjustRacket` | 2.6 / 66 | No | grab 0.92, turned 1.52, release 1.72 | 0.000 mm grab miss, 30.0° turn | 0.032 | 0.00002 | 564,572 / 231,398 |
| `TT_Coach_Approve` | 1.6 / 41 | No | thumb up 0.52, nod 0.84, lower 1.12 | Pose reviewed | 0.001 | 0.00001 | 474,140 / 212,193 |
| `TT_Player_Listen` | 4.0 / 101 | Yes | hip 0.76, first nod 1.24, second nod 2.72 | Pose reviewed | 0.014 | 0.00001 | 687,484 / 257,364 |

Blender 5.2.3 `--check` exited 0. Each FBX reimported with one action at 25 fps, the 53 Drive bone names and parents, and zero mesh, material or texture records. Root drift was 0 m in all clips. The largest sampled FBX readback difference was 0.0014 mm and 0.00055°. All 11 front and side sheets were inspected.

| Reference FBX | SHA-256 before | SHA-256 after |
|---|---|---|
| `TT_Rally_Drive` | `fb4f60e5a53d721ce8d3b1792dce48fdd3d1b8063f47d9c59141f6310d682766` | `fb4f60e5a53d721ce8d3b1792dce48fdd3d1b8063f47d9c59141f6310d682766` |
| `TT_Ready_Idle` | `307126512d59b7d59cb4e1df9f3597671ed75c0488d6a0988d715c70811a2958` | `307126512d59b7d59cb4e1df9f3597671ed75c0488d6a0988d715c70811a2958` |
| `TT_Serve` | `e5bc938e4ca70e35efa23f0d51bc42b7d7d74478976f1fcc21309a84fcab1d02` | `e5bc938e4ca70e35efa23f0d51bc42b7d7d74478976f1fcc21309a84fcab1d02` |

All 38 pre-existing FBXs also matched the initial hash list.

**Sources** · `ArtSource/Characters/Member_A.blend` (game_engine rig and review mesh reused for both figures), the UAL1 Standard Unity FBX (`Idle_Loop` frame 1), the three reference FBXs above, and `ArtSource/Equipment/TableTennisBat.blend` (review). The keys, review table and markers were authored for this handoff.

**Open issues**

- The shared start and end pose differs from retargeted Idle by up to 11.69° across body bones and 177.25° at the right index middle joint in component space. The latter exceeds the 12° ideal because the baked bat grip extends the index along the rubber while Idle curls it.
- Game-profile QA on the inherited 9,164-triangle, single-material review mesh returned `pass: false` for 352 vertices with more than four influences and 41 coplanar overlap pairs. Warnings were 15.67% sampled UV overlap, 18 wire edges and three back-to-back face pairs. The FBX exports contain zero mesh triangles.
- Unity Humanoid playback, hand clearance on the other avatars and readability at in-game camera distances remain unverified.

## Review (Claude fills in)

**Accepted 2026-12-16.**
- **Re-checked by Claude:** the SHA-256 of `TT_Rally_Drive`, `TT_Ready_Idle` and `TT_Serve` matches; there are 11 new FBX files in `export/`; `checks.json` has every clip.
- **Contact sheets looked at:**
  - PointLow: the free hand's ray ends at the stand-in's knee; the hold reads well from front and side.
  - ShowBlade: open and closed faces are clear from the side.
  - ShowKnees: clearly lower, with thigh taps.
  - AdjustRacket: the palm meets the target.
- **Not a blocker:**
  - The index finger differs from Idle by 177°. This is the baked bat grip; in the game, `Grip.Apply` sets the fingers while a bat is shown.
  - The mesh QA "fail" is on the review mesh, which isn't exported.
- **For integration (TECH-007):**
  - AdjustRacket leans the coach in close: place the coach from the player's real blade, and check for overlapping bodies in Play Mode.
  - Check the gestures on the other bodies, and how readable they are from the walk-mode camera.

**Integrated 2026-12-16 (TECH-007):**
- 10 clips are used: in the lesson (point, show, approve, listen) and in the manager's CHECK (point, show, listen).
- `Coach_AdjustRacket` is wired since TECH-008 (2026-12-16): the coach is placed from the player's real blade; the hand came within 5.3 cm. ANIM-007 adds the player's side.
- Checked in Play Mode on the manager and a coach body. See ProjectStatus for the details.

