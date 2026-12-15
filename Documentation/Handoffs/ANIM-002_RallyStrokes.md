# ANIM-002: More table tennis strokes: backhand, serve, smash, ready stance
Status: Integrated 2026-12-13 · Owner: Codex · Written by Claude 2026-12-12

## Goal
Every player in the club repeats the same forehand loop, so a full hall looks copied. Four more clips let the game mix strokes, start a rally with a serve and show a player waiting for the ball. Claude writes the code that picks the strokes and times the ball.

## Inputs
- `AGENTS.md` (your rules). No Unity or C# changes, nothing in `Assets/`.
- **Rig and reference clip:** Member_A's `game_engine` armature and `TT_Rally_Forehand` (1.6 s loop, 25 fps) in `ArtSource/Characters/Member_A.blend`. Read only.
- **Clip pipeline:** `ArtSource/Animations/Own/scripts/` from ANIM-001 and ART-013 (build, export, checks).
- **Bat:** ART-009 (`Documentation/Handoffs/ART-009_TableTennisBat.md`): how the bat is held in the right hand. Use the bat in the renders, not in the exported FBX files.
- **Table:** 2.74 × 1.525 m, top at 0.76 m, net 0.1525 m high.

## Outputs (all under `ArtSource/Animations/Own/`)
- `scripts/build_rally_anims.py` and a new `RallyAnims.blend`. Don't change existing blends or clips.
- `export/Member_A@<Clip>.fbx` for each clip below, same export preset and bones as the rally export.
- `review/ANIM-002/` (git-ignored): a contact sheet per clip (front and side, about 8 frames, with bat and table end) and `checks.json`.

## Clips (25 fps, in place, right-handed)
| Clip | Length | Type | What happens |
|---|---|---|---|
| `TT_Rally_Backhand` | 1.6 s, same as the forehand | Loop | Compact backhand drive in front of the body, then back to ready. |
| `TT_Rally_Smash` | 1.6 s | Loop | High forehand smash: bigger backswing, contact at about head height, strong follow-through, recover to ready. |
| `TT_Serve` | 2.0–2.4 s | Once | Ball on the open left palm, toss of at least 16 cm, forehand serve, recover to ready. The ball itself is drawn by the game. |
| `TT_Ready_Idle` | 2–3 s | Loop | Ready stance: knees bent, bat in front, light bounce between the feet. |

## Specs
- **Shared ready pose:** the first and last frame of all four clips match the first frame of `TT_Rally_Forehand` (largest bone rotation difference < 1°), so the game can switch at any loop end.
- **Same root placement and facing** as `TT_Rally_Forehand`. Measure them from that clip and state them in the Result.
- **Contact time:** find the forehand's contact frame. Hit on the same frame in `TT_Rally_Backhand` and `TT_Rally_Smash` (± 1 frame).
- **Feet:** no root motion. Feet may step or lift, but must return to the start position, and planted feet must not slide more than 1 cm.
- **Table clearance:** hands and bat may reach over the table but never pass through the top.
- **Style:** natural club players, readable from 10–20 m. Avoid extreme twists (Unity retargets the clips to every body).
- **Licences:** hand-keyed by you. No downloads, no generators.

## Done when
- [ ] Four FBX files, each with the armature and exactly one action, 25 fps, stated length.
- [ ] Bone names and hierarchy match the rally export.
- [ ] `checks.json` holds length, seam / ready-pose difference, foot slide and table clearance, all within limits.
- [ ] Result lists, per clip: the contact frame and time, and the **bat-centre position at contact** relative to the root (Unity axes: X right, Y up, Z forward). For the serve, also the toss-release frame and left-palm position. The same numbers for `TT_Rally_Forehand`.
- [ ] Contact sheets looked at; open issues listed.

## Notes for running Blender
**The PC has limited memory, and Unity may be open.** Run one headless Blender at a time and make sure it exits.

## Result (Codex fills in)

### Files and measurements

- [Build script](../../ArtSource/Animations/Own/scripts/build_rally_anims.py), 33,825 bytes. Build with the documented Blender executable using `-b -noaudio -t 2 --python-exit-code 1 -P <script>`. Run a separate Blender process with `-- --render` for the sheets.
- [RallyAnims.blend](../../ArtSource/Animations/Own/RallyAnims.blend), 1,032,779 bytes. Four hand-keyed actions on Member_A.
- [checks.json](../../ArtSource/Animations/Own/review/ANIM-002/checks.json) and four 1,760 × 570 contact sheets, with eight samples each from front and side. [Backhand](../../ArtSource/Animations/Own/review/ANIM-002/TT_Rally_Backhand_contact_sheet.png), [smash](../../ArtSource/Animations/Own/review/ANIM-002/TT_Rally_Smash_contact_sheet.png), [serve](../../ArtSource/Animations/Own/review/ANIM-002/TT_Serve_contact_sheet.png), [ready](../../ArtSource/Animations/Own/review/ANIM-002/TT_Ready_Idle_contact_sheet.png).

| Clip | Source frames / duration | FBX bytes | Largest planted-foot or toe drift | Min bat / hand mesh clearance over tabletop |
|---|---:|---:|---:|---:|
| [TT_Rally_Backhand](../../ArtSource/Animations/Own/export/Member_A@TT_Rally_Backhand.fbx) | 1–41 / 1.60 s | 482,684 | 0.370 mm | 270 / 238 mm |
| [TT_Rally_Smash](../../ArtSource/Animations/Own/export/Member_A@TT_Rally_Smash.fbx) | 1–41 / 1.60 s | 482,876 | 0.925 mm | 316 / 269 mm |
| [TT_Serve](../../ArtSource/Animations/Own/export/Member_A@TT_Serve.fbx) | 1–56 / 2.20 s | 536,700 | 0.079 mm | 299 / 154 mm |
| [TT_Ready_Idle](../../ArtSource/Animations/Own/export/Member_A@TT_Ready_Idle.fbx) | 1–61 / 2.40 s | 547,692 | 0.119 mm | 316 / 256 mm |

### Contact and root

Frames are one-based in the source blend. Times are seconds from clip start. Positions are metres relative to the root, in Unity X-right, Y-up, Z-forward axes. The forehand sets the root at approximately (0, −0.000444, 0) m relative to scene origin, facing (0, 0, 1) in Unity. All four keep that placement and facing.

| Clip | Contact frame / time | Bat blade centre (X, Y, Z) |
|---|---:|---|
| TT_Rally_Forehand | 22 / 0.84 s | (0.1291, 1.1131, 0.4738) |
| TT_Rally_Backhand | 22 / 0.84 s | (−0.1566, 1.1360, 0.4632) |
| TT_Rally_Smash | 22 / 0.84 s | (0.3757, 1.5305, 0.4559) |
| TT_Serve | 35 / 1.36 s | (0.2037, 1.1009, 0.4226) |
| TT_Ready_Idle | No strike | — |

The forehand game contact time of 0.53 normalized (0.848 s) rounds to frame 22. Its bat reaches furthest forward at sampled frame 22.5 and its wrist at frame 24. Smash blade centre is 0.109 m above the head joint at contact.

Serve release is frame 24 (0.92 s), with left palm at (0.1255, 1.1072, 0.4371) relative to root. The preview uses a 40 mm ball. A trajectory from its release point to the measured bat centre rises 0.224 m at 4.92° from vertical and reaches the apex at 1.134 s. The release palm is 23 mm behind the staged end line. The exported action contains the player's motion. The game draws the ball.

### QA and open issues

- Re-imported all four exports. Each declares 25 fps and contains one action on one armature, with all 53 names and parent relations matching the existing forehand FBX. New FBX endpoints differ from its opening pose by at most 0.00153° and 0.001 mm. The existing forehand FBX's re-import reports frames 2–41 and a 1.501° seam. The source forehand is 1–41 and its start pose supplied the new endpoints.
- Checked source poses every half-frame (81, 81, 111 and 121 samples). Root drift was 0 m, source first/last ready differences stayed below 0.00003°, and the slab triangle test found zero body or bat intersections at a 0.46 m end-line offset. Each build and render process exited. Inspected all four contact sheets, including the serve release and recovery. The staged table obscures the knees in the front angle, so the side angle was used for checking the stance.
- Game-profile QA on the inherited review mesh measured 9,164 triangles and one material. It reported 352 vertices with over four influences and 41 coplanar overlap pairs as errors, and 15.67% sampled UV overlap, 18 wire edges and three back-to-back face pairs as warnings. The inherited mesh was preserved and the four FBXs contain only the armature and animation.
- Unity Humanoid retargeting, ball synchronization at the runtime player spacing and readability at 10–20 m in game remain unchecked.

### Sources

Original animation keys and review floor/table/ball geometry. Read-only Member_A rig and mesh, the forehand action from `ArtSource/Characters/Member_A.blend`, the existing forehand FBX for export comparison, and the original ART-009 `TableTennisBat.blend` for the staged bat. The review grip follows `Person.Grip`. The report records SHA-256 checks for the three source asset inputs.

## Review (Claude, 2026-12-12)
**Accepted.** Not in the game yet.
- **Files re-checked** in a clean headless Blender: all four have one armature, one action, 25 fps, the stated length, and bones and parents matching the forehand. Seam 0.000°; start pose differs from the forehand's by 0.000°.
- **Contact sheets looked at:** the backhand, smash and serve are easy to tell apart, and the serve toss reads. `TT_Ready_Idle` is subtle and nearly upright mid-loop; judge it from the game camera.
- **Taken from the Result, not re-measured:** foot drift, table clearance, contact positions.
- **Inherited mesh QA errors** (weights, coplanar overlaps) are in the Member_A review mesh. The exports hold no mesh, so they don't block this.
- **For integration:** strike at 0.84 s in all three rally strokes; serve release 0.92 s, contact 1.36 s. The ball must aim at each stroke's own contact point, because the smash hits about 0.4 m higher than the forehand.
- **Open:** Unity retargeting, ball timing, phone.
