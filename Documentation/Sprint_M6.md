# Sprint plan: M6 — Vertical slice (art)
_Created 2026-11-29 · Status: **done 2026-12-02** (user approved the visual bar on the phone) — decisions D1–D3 made (DR-022): CC0 + hand-keyed animation, CC0 SFX, small reception/changing room; D4 at step 1_

**Goal (Roadmap):** the hall looks like a real club: realistic table/net/barriers, modular hall kit, 3–5 MPFB members + 1 coach with walk/play animations, reception + changing room, baked lighting, SFX, polished UI. **Exit:** visual bar approved by the user; phone performance baseline recorded (measured on the SM-A376B).

**Rule:** one asset fully through the pipeline first (Blender → Unity → phone), user approves the look, then the rest. Gameplay code stays; art replaces placeholders behind the same prefabs/ids (equipment ids, `Person` API).

## Order
| # | Item | Tool | Depends on | Output | Check |
|---|---|---|---|---|---|
| 0 | **Setup** (user): Blender running with MCP connected; MPFB Bridge server; Git LFS installed. Me: `ArtSource/` layout, `.gitattributes` (FBX/PNG/blend via LFS), import presets | — | — | pipeline ready | MCP status ok, `git lfs version` |
| 1 | **ART-002 table + net + post set** (ITTF 2.74 × 1.525 × 0.76 m, net 15.25 cm), 3 table styles via materials, mini table, LOD0/LOD1 | Blender (MCP, or headless fallback) | 0 (headless works now) | FBX → `Prefabs/Equipment/Table_*` (same ids) | look in hall + phone fps; **user approves the visual bar** |
| 2 | **ART-002b barrier/separator, bench, ball basket, lounge, scorer's desk** | Blender | 1 approved | FBX → same prefabs | draw calls vs today (336 full hall) |
| 3 | **CHAR-001: 1 member end-to-end** (MPFB → game rig → Blender cleanup → Unity Humanoid), replaces the capsule for members only | MPFB + Blender + Unity | 0, ANIM decision | `Characters/Member_A` | 32 people on the phone: fps measured |
| 4 | **ANIM-001**: idle, walk, sit, rally forehand loop, coach clap/point | see decision D1 | 3 | AnimatorController shared by all | Play Mode + phone |
| 5 | **CHAR-001 variants**: 3–5 members (ages, bodies, skin tones, clothes), coach (track jacket), squad kit colours | MPFB | 3–4 approved | variation set | triangle/material budget |
| 6 | **ART-001 modular hall kit**: walls, window band, doors, floor lines, ceiling lights, cut-away for the camera | Blender | 1 | kit prefabs; builder places them | screenshots + draw calls |
| 7 | **ART-003 reception + changing room** (new rooms off the entrance; people pass through) | Blender + Unity | 6, decision D3 | rooms + NavMesh | Play Mode walk-through |
| 8 | **Lighting bake** (lightmaps, light probes for characters), **AUD-001 SFX** (ball, footsteps, ambience, UI clicks), **UI polish** | Unity | 6–7, D2 | baked scene, audio mixer | phone fps/thermal |
| 9 | **Device baseline**: 20-min soak, fps, memory, thermal, APK size | Unity + phone | all | MobilePerformance.md | measured |

## Progress
- 2026-11-29 Step 1 (tables): modelled headless in Blender 5.2.3 from a script (reproducible), QA clean, review renders `ArtSource/Equipment/review/`, exported to `Assets/Trainoro/Art/Models/Equipment/`. Builder now prefers these models (procedural fallback) via **Trainoro → Update Equipment**; import preset `ArtModelImporter`. In the hall since 2026-11-29 (`Captures/m6_tables_hall_fixed.png`, `m6_table_closeup.png`): blue/green/black tops with lines, net, posts, legs; colour choice and repaint unchanged; 0 console errors; 170/170 tests. Two bugs found on the way (KI-043 stale merged meshes, KI-044 flipped top). **User approved the visual bar (D4) 2026-11-29.** Phone check still to do.
- 2026-11-29 Step 2 (other equipment) done: separator, bench, ball basket, scorer's desk, lounge from `build_equipment.py`; QA fixes (welded corners, overlaps; ball basket rebuilt as an open bowl); separator kept at 3 materials for draw calls; facing matched to the blockout (builder yaw). In the hall: `Captures/m6_equipment_hall.png`, `m6_equipment_closeup.png`. - 2026-11-30 Step 3 (first member) done in Blender + Unity: MPFB via Blender MCP Python API (the MPFB MCP server is not needed); 31,364 → 9,164 tris, 12 → 1 material (1024² atlas baked in Cycles), weights limited to 4; Humanoid avatar valid (52 bones). In the hall: `Captures/m6_member_a_closeup.png`, `m6_member_a_hall.png`. Readability: slimmer than the capsules — put role colours on the clothing in the variants. - 2026-11-30 Step 4 started: hand-keyed **TT_Rally_Forehand** (1.6 s loop at 25 fps, matches the game's rally rhythm: ready → backswing with torso turn → contact → follow-through) on Member_A's game_engine rig, saved in `ArtSource/Characters/Member_A.blend`. CC0 walk/idle/sit: Quaternius Universal Animation Library ([quaternius.com](https://quaternius.com/packs/universalanimationlibrary.html), CC0) — automated download refused (OpenGameArt 403, itch.io needs a browser) → **user downloads the Standard zip into `ArtSource/Animations/Downloads/`**.
- 2026-11-30 Step 4 done (in the editor): UAL1 Standard (CC0, verified licence) imported as Humanoid (43 clips, no root motion); `People.controller` (Idle, Walk, Sit, Play = TT_Rally_Forehand, Talk, Celebrate, PickUp) built by **Trainoro → Build Character Assets** together with 4 role materials (member orange, visitor grey, squad blue, coach red; only the sportswear is recoloured). `Person` now uses the character (capsule fallback via `useCharacters` / missing art): bat in the right hand, animation chosen from what the person does, walk speed follows the agent, the forehand is re-synced to each ball hit, coaches beside a table play Talk. Fixed on the way: UAL clips played turned 180° (their original root faces −Z) → body-based root orientation for the pack only. Play Mode: 20 people walking/playing/sitting/coaching, facing checked numerically, 0 console errors; `Captures/m6_anim_play_a.png`, `m6_anim_coach.png`, `m6_anim_sit.png`. 170/170 tests. **Not yet:** phone fps with 32 skinned figures (estimated ~300 k skinned tris, needs measuring), looks of the crop-top outfit (replace in step 5), open fingers around the bat.

## Budgets (estimates until measured)
Table ≤ 3 k tris (LOD0), equipment ≤ 1–2 k each; character 5–10 k tris LOD0, 1–2 materials, ≤ 1024² textures; hall kit total ≤ 60 k tris; keep the full-hall draw calls near today's ~340.

## Decisions needed from the user
- **D1 animations:** (a) Mixamo — free, game use allowed, needs your Adobe account to download (you download, I import); (b) CC0 packs (e.g. Quaternius universal animations) — I can fetch, no account, generic moves; (c) hand-keyed in Blender — I make the table-tennis-specific loops (forehand, ready stance, ball pickup). **Recommended: (b) for walk/idle/sit + (c) for the table-tennis loops.**
- **D2 sound effects:** (a) CC0 libraries (Kenney, CC0 on freesound) — free; (b) AI-generated via fal.ai — costs credits (needs your approval each time). **Recommended: (a).**
- **D3 reception + changing room:** extend the building beyond today's 22 × 14 m hall (entrance side), people walk through them, no new gameplay yet. **Recommended: yes, small (≈ 6 × 14 m strip).**
- **D4 visual bar:** approve the first table (step 1) from screenshots + phone before the rest is built.

## Setup the user needs to do (once)
1. **Blender:** start `…/AI_Tools/Blender/blender-5.2.3-linux-x64/blender`, 3D Viewport sidebar (N) → **MCP for Blender → Connect** (port 9876).
2. **MPFB:** in Blender, enable the **MPFB Bridge** add-on and start its command server (add-on preferences, port 9877).
3. **Git LFS:** `sudo apt install git-lfs && git lfs install` (then I add `.gitattributes`; large art goes to LFS instead of normal git history).

Until then I can start step 1 with headless Blender (no live viewport, renders to PNG for review).
- 2026-11-30 Step 5 done (in the editor): **first Claude↔Codex handoff** (`AGENTS.md`, `Documentation/Handoffs/`).
  - **Codex (CHAR-002, CHAR-002b):** built a scripted MPFB pipeline and 6 characters with shirt masks, then removed the MakeHuman logo/wordmark from the shirts.
  - **Claude:** reviewed (re-ran QA, checked atlases/renders) and integrated: CharacterBuilder imports from `ArtSource/Characters/export/`, mask-weighted role tint, prefabs. Each pooled person keeps one body; every 5th is Coach_A (coaches prefer it).
  - **Checks:** Play Mode 0 errors (`Captures/m6_char002_hall.png`); 175/175 tests.
  - **Risk to measure on the phone:** 24 role atlases (estimated 11–24 MB) + up to 32 skinned figures.
- 2026-11-30 Step 6 done (in the editor): **ART-001 hall kit by Codex** (8 modules, 4 textures, 2.6k tris for the whole hall), reviewed and integrated by Claude.
  - **Integration:** `HallKitBuilder` / **Trainoro → Update Hall Shell**. Facing is measured from the mesh normals, modules are merged per material, walls/ceiling cast two-sided shadows (no sun through culled backs), the blockout stays as invisible colliders (NavMesh, door, picking unchanged).
  - **Checks:** Play Mode, people enter through the new doors, 0 errors; 175/175 tests.
  - **Next:** phone fps.
  - **User change:** ceiling tiles and the 16 hanging lights removed (they blocked the camera view). Hall open at the top, walls only: 2,070 tris in 5 merged meshes.
- 2026-11-30 User feedback after the phone test ("looking good"): sofa sitters' feet were in the sofa → fixed (KI-045, 180/180 tests). Sportswear + distinct staff outfits requested → **CHAR-003 handed to Codex** (members in sports shirt/shorts/track pants + trainers; Coach_A performance coach in a tracksuit; new Coach_B club coach in a polo + track pants). Claude integrates (club coaches prefer Coach_B, performance coaches Coach_A).
- 2026-11-30 **CHAR-003 integrated:** members in sportswear, Coach_A (performance coach, jacket + track pants) and new Coach_B (club coach, polo + track pants); club coaches use Coach_B, performance coaches Coach_A. 181/181 tests, Play Mode 0 errors (`Captures/m6_char003_hall.png`). Unity was killed four times today by the Linux out-of-memory killer (KI-046, dev PC memory, not the game).
- 2026-12-02 **Step 8 done in the editor** (lighting + audio):
  - **Audio:** AUD-001 sound effects, AUD-002 calm music; DR-029 tap-to-listen. The user approved it.
  - **Lighting (DR-030):** realtime sun plus baked LED panels and light probes. Trainoro → Bake Lighting bakes in 5–13 s: 3 small lightmaps (~0.9 MB) and 570 probes. The realtime point/spot lights went from 5 to 0.
  - **Screenshots:** `Assets/Screenshots/m6_light_before.png` → `m6_light_after.png`, plus `m6_light_after_annex.png`.
  - **UI polish:** not started.
  - **Next:** step 9 device baseline on the phone, which also measures the lighting saving.
- 2026-12-02 **Step 9 device baseline done** (measured, SM-A376B, 20-min soak; details in MobilePerformance.md):
  - 59.9 fps steady at 60; 4 hitches of 42–50 ms in 20 min.
  - GPU 11.9 ms median, down 2.2 ms with the baked lighting. CPU main 9.0 ms.
  - Unity 206 MB, flat; thermal status 0; APK 59.8 MB; 0 errors.
  - **Left for the M6 exit:** the user approves the visual bar (looks on the phone); UI polish from step 8.
- 2026-12-02 **Step 8 UI polish done** (user scope: "fix + readability", tutorial later; DR-031): TextMeshPro text with Liberation Sans, minimum size 18, one-line labels auto-shrink; the CLUB header no longer wraps ("CLU/B", "Reputatio/n"); wage renewals on their own line. Screenshots `Assets/Screenshots/ui_tmp_*.png`. 204/204 tests, 0 warnings. Phone readability: the user checks with the next APK.
- 2026-12-02 **M6 closed:** the user checked the TMP UI build on the phone ("looks good") and approved the visual bar.
