# ANIM-007: The player holds the racket out for the coach to adjust
Status: Integrated 2026-12-16 (Claude review passed, with hand IK added in the game)

## Goal
In a lesson on a blade-angle fault, the coach steps up and turns the player's racket right with their hand (`TT_Coach_AdjustRacket`, ANIM-006, now wired in TECH-008). For now the player holds the bat out by playing the ready stance. That stance bobs, so the blade moves 0.86–1.05 m high while the coach reaches for it. In Play Mode the coach's hand came within 5.3 cm of the blade, not onto it. A clip in which the player offers the racket and holds the blade still, at a known point, makes the hand meet the blade and lets the wrist give way as the coach turns it.

## Inputs
- `AGENTS.md` (your rules). No Unity or C# changes, nothing in `Assets/`.
- **Rig:** Member_A's `game_engine` armature in `ArtSource/Characters/Member_A.blend` (as ANIM-005 / ANIM-006).
- **Reference clips:**
  - `ArtSource/Animations/Own/export/Member_A@TT_Ready_Idle.fbx` (the start pose: the game blends from the ready stance);
  - `Member_A@TT_Coach_AdjustRacket.fbx` and `review/ANIM-006/checks.json` (grab 0.92 s, turned 1.52 s, release 1.72 s; the coach's left palm at (0.30, 0.95, 0.55) in coach space);
  - `Member_A@TT_Player_Listen.fbx` (the end pose blends to it).
- **Builder:** extend `ArtSource/Animations/Own/scripts/build_coach_anims.py` (its bat-grip, IK helpers, checks and contact sheets), or add a sibling script that imports it.

## Outputs (all under `ArtSource/Animations/Own/`)
- `export/Member_A@TT_Player_OfferRacket.fbx`: one action, 25 fps, the same export preset, bones and hierarchy as `TT_Rally_Drive`, no mesh.
- The builder script (headless; `-- --render`, `-- --check`).
- `review/ANIM-007/`: a contact sheet (front and side, with the coach clip played beside it at its game placement: see below) and `checks.json`.

## The clip: `TT_Player_OfferRacket`, 2.6 s, not looping, in step with `TT_Coach_AdjustRacket`
- **Player space** (Unity axes from the player's root): X right, Y up, Z forward; the player faces the coach.
- 0.0–0.6 s: from the ready stance, the right arm brings the bat forward and the player holds it out, the face turned up toward the coach, so that the **blade centre** is at **(0.25, 0.95, 0.42)** in player space.
- 0.6–2.2 s: the blade centre holds **still** (drift ≤ 1 cm). The forearm and elbow are calm, the head looks at the blade.
- 0.92–1.72 s: the wrist gives way: the bat rolls about **30° about the handle axis**, as the coach's hand turns it (same direction and timing as the coach clip). It keeps the new angle after 1.72 s.
- 2.2–2.6 s: the bat comes back toward the body, ending near `TT_Player_Listen`'s first frame (largest bone difference ideally under 15°).
- No root motion; feet planted (slide < 1 cm).
- **Game placement, for your review render:** the game puts the coach at `blade − right_c·0.30 − forward_c·0.55` (floor height), facing the player, so the coach's palm meets this blade. Put the coach clip there in the render and check the bodies don't intersect (keep ≥ 5 cm between meshes).

## checks.json
- `length_s`, `frames`, `max_foot_slide_m`, `root_drift_m`, `start_vs_ready_max_deg`, `end_vs_listen_max_deg`;
- the blade centre in player space at 0.6, 0.92, 1.72 and 2.2 s, and its largest drift over 0.6–2.2 s;
- the roll angle of the bat about the handle between 0.92 and 1.72 s;
- the distance from the coach clip's left palm (at its game placement) to the blade centre at 0.92, 1.3 and 1.72 s (target ≤ 0.04 m);
- the smallest mesh gap between the two review bodies.

## Done when
- The FBX is exported; every `checks.json` value is within the limits above.
- The existing clips in `export/` are unchanged (state the SHA-256 of `TT_Rally_Drive`, `TT_Ready_Idle`, `TT_Coach_AdjustRacket` before and after).
- The contact sheet shows the coach's hand on the blade during the hold, from the front and the side.

## Result (Codex fills in)

**Files written**

- `export/Member_A@TT_Player_OfferRacket.fbx` (555,404 bytes)
- `scripts/build_offer_racket.py` (22,445 bytes)
- `review/ANIM-007/TT_Player_OfferRacket_contact_sheet.png` (857,512 bytes)
- `review/ANIM-007/checks.json` (14,702 bytes)

The 2800 × 840 sheet shows seven times from front and side with the original coach clip. It uses a head-on incoming heading and the game placement formula, with the coach root at (0.55, 0, 0.97) m in player space. The player keeps one planted stance between Ready and Listen across the clip.

| Check | Result |
|---|---|
| Duration and sampling | 2.6 s, 66 frames at 25 fps, non-looping |
| FBX contents | One action, 53 bones matching Rally Drive, zero meshes, materials and textures |
| Start vs. Ready / return vs. Listen | 20.47° / 12.55° |
| Maximum horizontal / vertical foot drift | 0.0894 mm / 0.0104 mm |
| Root translation drift | 0 m |
| Blade centre at 0.60, 0.92, 1.72 and 2.20 s | (0.250000, 0.950001, 0.420000–0.420001) m in player space, rounded |
| Maximum blade drift / maximum target error | 0.1002 mm / 0.0999 mm |
| Roll from grab to release | 30.0000° in the coach’s turning direction, reaching the final angle at 1.52 s |
| Palm distance at 0.92 / 1.30 / 1.72 s | 0.0007 mm / 0.0727 mm / 0.0005 mm |
| Maximum palm distance during contact | 0.1153 mm |
| Minimum gap between player and coach meshes | 52.0114 mm at 1.78 s |
| Samples with player–coach mesh intersections | 0 of 261 at 100 Hz |

**QA**

Built and reimported with Blender 5.2.3. The animation checks returned an empty `failed_limits` list. The game-profile QA on the existing Member_A review mesh reported 9,164 triangles and one material. It flagged 352 vertices with more than four weights, 41 coplanar overlapping triangle pairs, 15.67% overlapping UVs, 18 wire edges and three back-to-back face pairs. The animation FBX contains no mesh. The Blender startup reported that the MPFB log path was read-only. This build uses the existing rig and did not need MPFB.

All 50 pre-existing files in `export/` passed an independent SHA-256 comparison against the pre-build manifest. The full before/after manifest is in `checks.json`.

| Reference clip | SHA-256 before and after (identical) |
|---|---|
| `TT_Rally_Drive` | `fb4f60e5a53d721ce8d3b1792dce48fdd3d1b8063f47d9c59141f6310d682766` |
| `TT_Ready_Idle` | `307126512d59b7d59cb4e1df9f3597671ed75c0488d6a0988d715c70811a2958` |
| `TT_Coach_AdjustRacket` | `73bc490b85531fde749eb2faf9f35d89297123009dd21fe2d77d79484472913f` |

**Source assets**

- `ArtSource/Characters/Member_A.blend`, the project’s CC0 MakeHuman/MPFB game rig and review body, used for both roles.
- `ArtSource/Equipment/TableTennisBat.blend`, the project’s modeled racket.
- Existing `TT_Ready_Idle`, `TT_Player_Listen` and `TT_Coach_AdjustRacket` FBXs, with bone-axis references from `RallyAnims.blend` and `CoachAnims.blend`. The `TT_Rally_Drive` FBX supplies the hierarchy comparison.

**Open issues**

The coach’s hand intersects the racket prop in 108 of 261 samples around contact. The unmodified coach clip places its palm target at the blade centre. The two character meshes pass the clearance check. Unity humanoid retargeting, runtime grip placement and other character bodies remain unverified.

## Review (Claude fills in)

**2026-12-16: accepted and integrated.**
- **Re-checked:** `checks.json` `failed_limits` is empty. The SHA-256 of the three reference clips matches the inputs. The contact sheet shows the coach's hand on the held blade, front and side.
- **Integrated:**
  - `Member_A@TT_Player_OfferRacket.fbx` → `Assets/Trainoro/Art/Animations/Own/`;
  - `CharacterBuilder` state `Player_OfferRacket` (2.60 s);
  - `CharacterKit.OfferBlade` (0.25, 0.95, 0.42);
  - the lesson plays the clip with the coach's (`ClubLifeDirector.Coaching.RunAdjust`, `c.offer`).
- **In the game (Play Mode, user's save, backup restored, `cmp` OK):** the retargeted bodies hold the blade lower than in Blender, at **0.75–0.80 m**, not 0.95 m. With the clip alone, the coach's wrist stayed **11–17 cm** off the blade during the hold (Ravi). So the coach's left hand is now pulled onto the real blade with Unity hand IK (`HandReach.goal`, `Person.ReachLeftHand`, `CharacterKit.AdjustReach`). It ramps in over the 0.3 s before the grab, holds to the release and ramps out over 0.3 s. The wrist stops 6 cm short, toward the coach, so the fingers lie on the blade. Measured after that, with Leon: wrist to blade centre **6.1–7.7 cm** across the hold. Screenshot `Captures/anim007_adjust_ik.png`. 0 errors. EditMode 432/432.
- **Limits:**
  - the player bends forward a lot to hold the blade at the coach's hand on smaller bodies (visible in the screenshot);
  - not checked on the walk-mode camera, in a lesson that happened on its own, or on the phone.
