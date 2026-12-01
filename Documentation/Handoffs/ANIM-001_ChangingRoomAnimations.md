# ANIM-001: Changing-room animations (locker, changing shoes)
Status: Integrated · Owner: Codex · Written by Claude 2026-12-01 · Milestone M6 step 8

## Goal
Members now stop in the changing room before and after playing. Today they only **stand still facing a locker** or **sit still on a bench**. Two short looping clips make that read as "getting changed":
- `TT_Locker_Use`: standing at an open locker.
- `TT_Bench_ChangeShoes`: sitting on a bench and tying their shoes.

Claude adds them to the animator and plays them during the stop. The code is already done.

## Inputs
- **Rig:** Member_A's `game_engine` armature in `ArtSource/Characters/Member_A.blend`.
  - It already holds our own hand-keyed clip `TT_Rally_Forehand` (1.6 s loop, 25 fps). Use it as the reference for rig, frame rate and export.
  - Unity imports the clip as **Humanoid** and retargets it to every body (Member_A_v2, B–E, Coach_A/B), so stick to normal humanoid motion. Avoid extreme twists.
- **Sitting reference:** the Quaternius UAL1 `Sitting_Idle_Loop` (CC0) in `ArtSource/Animations/UAL1/`.
  - The game cross-fades from it into your bench clip and back, so match its seated pose at the clip's start and end: pelvis height, thigh angle, feet on the floor.
- **Game geometry:** 1 unit = 1 m, character root at the feet, front = the way the character faces.
  - **Locker stop:** the root stands **0.42 m in front of the locker doors**, facing them. Handle height 1.0–1.2 m, top shelf ~1.5 m.
  - **Bench stop:** bench seat height **0.45 m**, depth 0.4 m, no backrest. The root is on the bench's **centre line**. In the seated pose the hips are ~0.23 m behind the root and the feet 0.2–0.3 m in front.

## Outputs (all under `ArtSource/Animations/Own/`, nothing in `Assets/`)
- `scripts/build_changing_anims.py`: builds both actions from scratch, keyframed from a spec (JSON or Python dict), headless, prints a JSON summary.
- `ChangingAnims.blend`: a **new** file with the Member_A armature + body appended from `Member_A.blend`, plus the two actions. **Don't modify `Member_A.blend`** or its `TT_Rally_Forehand` action.
- `export/Member_A@TT_Locker_Use.fbx` and `export/Member_A@TT_Bench_ChangeShoes.fbx`:
  - armature with that one action each, Unity skeletal preset;
  - same bone names and hierarchy as the rally export (check against `Assets/Trainoro/Art/Animations/Own/Member_A@TT_Rally_Forehand.fbx`; read only).
- `review/` (git-ignored):
  - a key-frame contact sheet per clip (front + side, ~8 frames), with a simple locker box 0.42 m ahead (locker clip) or a 0.45 m bench box (bench clip);
  - a short MP4 or GIF of each loop if you can render one cheaply;
  - `checks.json` with the numbers below.

## Specs and budgets
| Clip | Length | What happens (loops seamlessly) |
|---|---|---|
| `TT_Locker_Use` | 4–6 s at 25 fps | Weight on both feet. Right hand opens the door (handle ~1.1 m). One or both hands reach in, take or put something on the shelf (~1.4–1.5 m), look down into the locker, small weight shift. Close the door partway and return to the start pose. |
| `TT_Bench_ChangeShoes` | 6–8 s at 25 fps | Starts in the UAL1 sitting pose. Lean forward and tie the left shoe (hands at the left foot), sit up briefly, tie the right shoe, sit up, look around, back to the start pose. |

- **In place:** no root motion. Feet stay planted: each foot bone moves **< 1 cm** in world position over the loop. Exception: the bench clip may slide a foot back up to 5 cm while tying, and must return.
- **Clearance:**
  - Locker clip: hands go at most **0.45 m** forward of the root (they reach into the locker's opening, which starts at 0.42 m). Nothing else crosses the 0.42 m plane.
  - Bench clip: pelvis height within **±2 cm** of the UAL1 sitting pose. Nothing goes below the seat top except the legs in front of the bench.
- **Loop seam:** first and last frame identical (max bone rotation difference < 1°).
- **Style:** calm, everyday movement. No exaggerated cartoon poses. Readable from the game camera (~10–20 m, 35–45° down), so keep the motions a bit broad.
- **Licences:** hand-keyed by you; UAL1 is only a pose reference (CC0). No downloads, no generators.

## Done when
- [ ] Both FBX files exist and contain the armature + exactly one action each, at 25 fps, with the stated length.
- [ ] Bone names and hierarchy match the rally export (list any difference).
- [ ] `checks.json`: foot drift, max hand reach (locker), pelvis-height difference vs UAL1 sitting (bench), loop-seam difference. All within the limits above.
- [ ] Contact sheets rendered with the locker / bench box. No hand or body passes through the box except into the locker opening.
- [ ] Result section filled (files, numbers, checks, open issues).

## Notes for running Blender
**The PC has limited memory, and Unity is open.** Run **one Blender process at a time**, headless, and make sure it exits when the step is done. A headless Blender from the last task was left running for 18 h.

## Result (Codex fills in)

Completed 2026-12-01. Both clips are original task-space keyframes baked to FK on the appended Member_A game_engine rig. The new blend contains `Member_A`, `Member_A_Mesh`, and the two actions; FBXs contain only the armature and their named action. No source character, rally animation, Unity asset, scene, prefab, or C# file was changed.

**Files written** (paths relative to `ArtSource/Animations/Own/`):

- `scripts/build_changing_anims.py`: embedded Python motion spec, analytic limb solve, dense FK bake, export, animation checks, mesh QA, FBX reimport verification, render/MP4/contact-sheet generation. Prints JSON; explicitly exits after synchronous writes, including on exceptions.
- `ChangingAnims.blend` — 1,051,810 bytes.
- `export/Member_A@TT_Locker_Use.fbx` and `export/Member_A@TT_Bench_ChangeShoes.fbx`.
- `review/checks.json`, `review/build_summary.json`, `review/export_verification.json`; actual final run logs `build.log`, `verify.log`, `render.log`.
- `review/TT_Locker_Use_contact_sheet.png` and `review/TT_Bench_ChangeShoes_contact_sheet.png` — each 2560 × 915, eight times in front and side views. Locker front view removes the back panel to show the hands; locker front plane remains 0.42 m ahead. Bench top is 0.45 m, depth 0.4 m, centred on the root.
- `review/TT_Locker_Use.mp4` and `review/TT_Bench_ChangeShoes.mp4` — H.264, 320 × 400, exactly 5.000 / 7.000 s (ffprobe verified); inexpensive previews sampled at 63/5 and 88/7 fps. The actual actions/FBXs are 25 fps.
- Supporting review images: `<clip>_{front,side}_00..07.png`; locker `<clip>_loop_000..062.png`, bench `<clip>_loop_000..087.png`.

**Numbers / animation checks**

| Clip | Duration | Blender frames | FPS | Bones / exported actions | FBX bytes | Max foot drift after FBX reimport (m) | Reimport loop seam |
|---|---:|---|---:|---|---:|---:|---:|
| `TT_Locker_Use` | 5 s | 1–126 | 25 | 53 / 1 | 746,748 | 0.000000731 | 0.0° |
| `TT_Bench_ChangeShoes` | 7 s | 1–176 | 25 | 53 / 1 | 880,076 | 0.000000728 | 0.0° |

| Check | Actual result | Limit / interpretation |
|---|---|---|
| Root translation over each loop | 0 m in source and reimport | In place |
| Source loop seam, all bones | 0°; position difference ≤ 1.5e-18 m | < 1° |
| Locker hand reach, including finger endpoints and skinned hand vertices | 0.447855 m forward | ≤ 0.45 m |
| Locker non-hand skinned body reach | 0.327482 m forward | < 0.42 m |
| Locker back, side walls and shelf intersections | 0 triangles at every sampled frame | Hands reach into the opening; no solid-panel intersection |
| UAL1 reference pelvis height | 0.541539 m | First frame of `Sitting_Idle_Loop`, heading normalized |
| Bench pelvis height, whole loop | 0.559539 m | +0.018000 m; within ±0.02 m |
| Bench seat / space below seat | 0 intruding vertices; 0 intersecting triangles | Interior box x ±0.60, y ±0.20, z 0.05–0.45 m; 0.1 mm contact tolerance |
| Hand/foot target solve error | Locker ≤ 1.42e-7 m; bench ≤ 6.71e-8 m | No limb stretching |
| Bone names and parent hierarchy vs rally FBX | Exact match, all 53 bones; differences: none | Independently reimported all three FBXs |
| Appended review body | 9,164 triangles; 5,425 vertices; 1 material; 1024² atlas | Geometry and weights inherited unchanged |

Checks evaluate all 126 locker and 176 bench frames, including both endpoints. Feet remain planted without using the bench slide allowance. FBX reimport yields ranges 2–127 / 2–177 because Blender's importer adds its default one-frame offset; intervals remain exactly 125 / 175 frames at 25 fps. Each take is named `Member_A|<clip>` and has no NLA or extra actions. Both contact sheets were opened and visually reviewed. `checks.json` records `animation_limits_pass: true`.

**Approved seating adjustment / remaining pose difference**

The user explicitly approved moving the seated hips forward to clear the bench while retaining a fixed root and planted feet. Final pelvis Y is **−0.16 m** (0.16 m forward of the root), replacing the requested approximate +0.23 m behind-root position; ankle Y is −0.30 m. This clearance adjustment is embedded in the spec. The seated endpoints are identical, but are **not an exact UAL1 pose match**: Member_A's thigh angle is −24.060° versus raw UAL1 −3.523°, with its shorter legs and the approved hip placement. Claude should review the Humanoid crossfade on the actual bench; Unity retargeting/crossfades were not tested or edited in this task.

**Required mesh QA gate — ran, inherited mesh FAIL**

The helper `qa_check.run(objects=['Member_A_Mesh'], profile='game')` ran on the appended body, and also with `no_modifiers=True` on the unchanged rest mesh. Both report the same errors: **352 vertices with >4 bone influences**, and **41 overlapping coplanar triangle pairs**. Warnings: **15.67% UV overlap**, **18 wire edges**, and **3 back-to-back triangle pairs**. These exist in the source review mesh; no mesh/weight cleanup was performed in this animation-only task. There are 0 unweighted vertices, 0 degenerate faces, and 0 inconsistent-winding edges. The exported FBXs contain no mesh or skin weights. Raw output is retained in `checks.json` (`mesh_qa` and `source_rest_mesh_qa`); this gate is not claimed to pass.

Blender startup logs contain an MPFB logger error because its portable log directory is read-only. Appending and animating the existing rig does not require MPFB; all final build, verify and render processes returned **exit 0**. Runs were serial, two Blender threads each, and every launched Blender session has exited. SHA-256 hashes of `Member_A.blend` and the read-only rally FBX were recorded and verified unchanged after the final run.

**Assets / licences**

- `ArtSource/Characters/Member_A.blend`: existing own/MakeHuman CC0 character and game_engine rig, appended without source edits. Inherited CC0 provenance: MakeHuman/MPFB base human, `young_asian_female` skin, `female_sportsuit01`, `shoes01`, `ponytail01`, `eyebrow004`, low-poly eyes, existing `MA_AtlasColor` atlas. No new external asset was loaded from the system-asset library.
- `ArtSource/Animations/UAL1/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx`, Quaternius CC0: first `Sitting_Idle_Loop` frame used only for pose measurement/reference. No source animation curves were copied.
- `Assets/Trainoro/Art/Animations/Own/Member_A@TT_Rally_Forehand.fbx`: read-only bone/hierarchy and export reference.
- Both motion specs and the locker/bench review boxes are modelled/keyed for this task. No downloads, generators or paid services.

**Rebuild** (from the project root; one command must exit before starting the next):

```bash
BLENDER_EXE=/media/hsn548/F2BAA4BCBAA47F2B/AI_Tools/Blender/blender-5.2.3-linux-x64/blender
"$BLENDER_EXE" -b -t 2 --python-exit-code 1 -P ArtSource/Animations/Own/scripts/build_changing_anims.py
"$BLENDER_EXE" -b -t 2 --python-exit-code 1 -P ArtSource/Animations/Own/scripts/build_changing_anims.py -- --verify
"$BLENDER_EXE" -b -t 2 --python-exit-code 1 -P ArtSource/Animations/Own/scripts/build_changing_anims.py -- --render
```

No commits, branches, pushes or stashes were made. Open review items are the inherited mesh QA failures and the seated-pose/crossfade difference described above.

## Review (Claude fills in)

_2026-12-01 · **Accepted and integrated.** Nothing goes back to Codex._

**Re-run (Claude):** `build_changing_anims.py -- --verify`, headless, exit 0, Blender exited afterwards.
- Hierarchy matches the rally export (53 bones).
- Root drift 0 and foot drift 7e-7 m, both clips.
- Loop seam 0°.

**Renders:** both contact sheets checked.
- Locker: calm reach up into the locker at ~2.2–2.8 s; nothing passes through the box.
- Bench: tying the left, then the right shoe, reads clearly.
- Accepted: the approved hip shift (pelvis 0.16 m in front of the root) makes people sit on the front half of the bench. That's natural for tying shoes and matches the clip's own centred-root bench, which is how the game places them.
- Not an issue: the thigh-angle difference from UAL1 `Sitting_Idle_Loop` doesn't matter, because the clip replaces the Sit state during a changing stop. The two are never blended.
- Out of scope: the inherited mesh QA failures (>4 influences, coplanar pairs) are on the review body only. The FBXs contain no mesh.

**Integrated:**
- *Trainoro → Update People Animations* (also part of *Build Character Assets*) copies the two FBXs to `Art/Animations/Own/`.
- They're imported like TT_Rally_Forehand: Humanoid, avatar from file, loop, root rotation / height / XZ baked and kept as authored.
- The builder adds the states `Locker` / `ChangeShoes` to `People.controller` (rebuilt in place).
- `Person` plays them while busy at a changing-room spot. An older controller without the states falls back to Idle / Sit.
- The bat is put away during the stop and comes back afterwards.

**Checked:**
- Clips import as 5.00 s / 7.00 s looping human motion with a valid avatar.
- Play Mode: people at the lockers play `Locker` and people on the benches play `ChangeShoes`. Screenshots on the real benches show no visible clipping.
- 0 errors. EditMode 186/186.
- **Phone (measured 2026-12-01, SM-A376B, ~45 s, 60 fps setting):** 59.9 fps, worst frame 17–18 ms, GPU 13.2–14.2 ms, Unity 215–216 MB, 0 errors, thermal status 0.

