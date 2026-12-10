# CHAR-007: Maintenance staff in work clothes
Status: Integrated

## Goal
Each hall can hire up to 5 maintenance workers. Up to 3 are shown walking the hall. They kneel at tables, stand at machines and talk to the manager. Today they are **club members in sportswear** with the shirt tinted orange, so they look like players, not staff. The player should see at a glance that this is the repair crew: practical work clothes, boots, a tool pouch.

## What the game does with them (so you know the context)
- **Animations:** walk, idle, talk, a standing hands-busy loop, and a **kneeling repair loop** (UAL1 `Fixing_Kneeling`: one knee down, hands forward at table-leg height). Clothes must survive kneeling: no skin through the trousers at the knee or the hips.
- **Role colour:** Unity tints the white area of `<Name>_ClothMask.png` with the staff colour, **orange** (about sRGB 255, 140, 13). The tinted garment is the work top.
- **Held item:** a spanner in the right hand, attached to the same hand bone as the players' bats. Keep the right hand free (no gloves needed).
- **Seen from:** 2–5 m in walk mode, 8–25 m from the tycoon camera.

## Inputs
- Your CHAR-002 / CHAR-003 pipeline in `ArtSource/Characters/`: `scripts/build_character.py`, `make_sportswear.py`, `run_sportswear_batch.py`, `verify_sportswear.py`, `specs/*.json`.
- MakeHuman CC0 assets (see `AGENTS.md`). Use or derive from the existing CC0 garments, as in CHAR-003:
  - **Work trousers:** the full-length trousers retextured as **dark grey or navy work trousers**: heavier cotton look, side thigh pocket, **knee-pad patches** painted (or slightly raised) on the knees, a slightly darker hem.
  - **Work top:** a **polo shirt or a short-sleeved work shirt**, light / mid-tone, plain (it gets tinted orange). Add **two light reflective bands** round the torso, or over the shoulders. Paint them lighter so they stay visible after tinting.
  - **Boots:** dark safety boots / work shoes. The closest CC0 shoe, retextured dark with a thick sole look; or your own simple boot.
  - **Tool pouch (optional but wanted):** a small pouch on a belt at the right hip, ≤ 300 triangles, part of the atlas, weighted to the hips. Not in the mask.
  - **Cap (optional):** only if a CC0 cap exists in the MakeHuman assets, or a simple one you make. Navy or grey (not in the mask). Skip it if it fights the hair.
- No logos, text or brands anywhere (no company name on the shirt).

## Characters to add
| Name | Person | Outfit |
|---|---|---|
| **Staff_A** (new) | man ~45, sturdy build | work polo + work trousers with knee pads, boots, tool pouch |
| **Staff_B** (new) | woman ~30 | work shirt (short sleeves) + work trousers with knee pads, boots, tool pouch; hair tied back |

Macro suggestions:
- Staff_A: gender 1, age ~0.62, muscle 0.6, weight 0.6, height 0.5.
- Staff_B: gender 0, age ~0.45, muscle 0.55, weight 0.5, height 0.5.

Pick skins, hair and eyebrows that differ from the existing seven (CHAR-003 table) and from each other.

## Role colour mask
- The mask covers the **work top only**. Trousers, boots, the pouch and the cap keep their own colours.
- The tinted top must be a light / mid-tone, fairly plain fabric in the atlas. The reflective bands are clearly lighter and the collar / placket clearly darker, so they read after an orange tint.

## Specs and budgets (same as CHAR-003)
- **Per character:**
  - ≤ 10,000 triangles;
  - 1 material, 1 atlas 1024² RGBA, 1 mask 1024² greyscale;
  - the tinted garment in the top-right quarter of the atlas, as before (`verify_sportswear.py` checks that the mask stays in that quarter).
- **Rig:** game_engine rig unchanged (53 bones, names, rest pose), ≤ 4 weights per vertex, no shape keys, scale 1, feet at 0, facing like Member_A.
- **One outfit per body** (like the coaches): no Street / Sport variants.
- **Licences:** only CC0 MakeHuman sources or your own work.
- **Process:** headless Blender, **one process at a time, and make sure it exits.** Unity is open and memory is limited.

## Outputs (all under `ArtSource/Characters/`, nothing in `Assets/`)
- `specs/Staff_A.json`, `specs/Staff_B.json`. Extend the builder for the work outfit (a `work` outfit type, or a new `make_workwear.py`), so both are built by script from the specs.
- `Staff_A.blend`, `Staff_B.blend`, and `export/<Name>/<Name>.fbx`, `<Name>_Atlas.png`, `<Name>_ClothMask.png`.
- New textures under `textures/workwear/` (own procedural work).
- Review renders in `review/`:
  - per character: sheet (front, side, back, ¾) and `<Name>_mask_check.png`;
  - `<Name>_poses.png`: a **kneeling pose** from UAL1 `Fixing_Kneeling` (`Assets/Trainoro/Art/Animations/UAL1/UAL1_Standard.fbx`, read only; any frame where one knee is down) and a **walk** pose;
  - one **tinted line-up**: Staff_A and Staff_B tinted orange, next to one tinted member (orange) and Coach_B (red), to check that the staff read as workers, not players.

## Done when
- [ ] Both built by the script from their specs (a fresh headless run each).
- [ ] QA: `qa_check.py --profile game` on both export meshes passes (warnings explained); weights ≤ 4 and normalized; `verify_sportswear.py` (or its workwear equivalent) passes.
- [ ] Kneeling and walk poses rendered: nothing pokes through the trousers at the knee, the hips or the boots.
- [ ] Mask covers only the work top. In the tinted line-up the staff clearly read as maintenance workers (work trousers, boots, reflective bands, pouch), and differently from the orange-tinted member.
- [ ] Numbers table filled in (tris, materials, bones, max weights, height, sources used).
- [ ] Result section filled. Status `Done (Codex), awaiting Claude review`.

## Result (Codex fills in)

Staff_A wears a short-sleeved work polo. Staff_B wears a button-front work shirt with a chest pocket and a low bun. Both have twin reflective torso bands, dark cargo trousers with knee patches, work shoes with thick soles, and a pouch on the right hip. The pouch is rigidly weighted to the pelvis. Both hands are free.

### Files written

- Specs in `ArtSource/Characters/specs/Staff_A.json` and `Staff_B.json`.
- Blender sources in `ArtSource/Characters/Staff_A.blend` and `Staff_B.blend`.
- A skeletal FBX, RGBA atlas and greyscale cloth mask per worker in `ArtSource/Characters/export/Staff_A/` and `export/Staff_B/`.
- Per-worker `_Uniform.png`, `_Boots.png`, `_Accessories.png` and `_ScalpSkin.png` in `ArtSource/Characters/textures/workwear/`.
- Per-worker `_sheet.png` (front, right, back and three-quarter), `_mask_check.png`, and `_poses.png` (two kneeling angles and a walk contact). The shared `Maintenance_lineup_tinted.png` shows Staff_A, Staff_B, the orange Sport1 kit on Member_B, and Coach_B in red, from left to right. All views and QA reports are in `ArtSource/Characters/review/`.
- New `scripts/make_workwear.py` and `scripts/render_workwear.py`. The shared builder, sportswear texture path, batch runner, verifier, scalp paint and garment seam pass handle the workwear specs.

Run this command from the repository root to rebuild both characters and regenerate the reviews.

```bash
python3 ArtSource/Characters/scripts/run_sportswear_batch.py --stage all --names Staff_A Staff_B
```

### Export measurements

| Character | Triangles | Pouch tris | Materials | Bones | Max weights | Height | FBX bytes | Blend bytes | Atlas bytes | Mask bytes |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Staff_A | 8,981 | 176 | 1 | 53 | 4 | 1.8164 m | 911,756 | 3,035,399 | 458,504 | 3,280 |
| Staff_B | 9,775 | 176 | 1 | 53 | 4 | 1.5504 m | 988,924 | 2,842,154 | 503,177 | 4,110 |

### QA and review

- Two early diagnostic processes overlapped after Blender stalled during shutdown. Both were interrupted. The final builds, export verification and renders ran sequentially and all processes exited.
- Built each spec in a fresh headless Blender 5.2.3 process. `qa_check.py --profile game` passed with zero errors for both export meshes. The reports record UV overlap of 17.03% and 17.67%, respectively. Mirrored and stacked source islands and repeated accessory UVs share atlas texels. QA also records 50 and 92 coincident vertices at retained source and layer seams, zero loose vertices, and three hidden back-to-back pairs per worker.
- `verify_sportswear.py --names Staff_A Staff_B` passed both FBX round trips. Both rigs match the 53-bone Member_A hierarchy, and the builder checked all local rest matrices against the original fitted game_engine rig. Both exports have unit object scale, ground Z within 0.0001 m of zero, zero shape keys and a maximum weight-sum error below 0.00000015. Each atlas is 1024² RGBA and each mask is 1024² single-channel. The top-right quarter contains all 51,027 and 80,614 nonblack mask pixels. All 1,184 and 1,284 sampled shirt triangles hit the mask. Zero non-shirt triangle centres hit it.
- Rendered the read-only UAL1 `Fixing_Kneeling` sample at Blender frame 79 and a procedurally authored walk-contact pose. Both workers had zero lower-body skin/workwear intersection pairs in the two samples. Visual review covered both hips, knees, and boot cuffs. The cuff-to-boot and shirt-to-waistband overlaps keep the openings covered during deformation. The rendered lineup shows the reflective bands, knee patches, pouches and work shoes beside the orange sports kit and red coach polo.
- Reports are `Staff_A_qa.json`, `Staff_B_qa.json`, `workwear_verification.json` and per-worker `_workwear_poses.json`.

### Sources and open issues

| Used for | CC0 MakeHuman source assets |
|---|---|
| Both workers | MPFB MakeHuman base mesh and macro targets, MPFB game_engine rig and deform weights, `eyes/low-poly` with `eyes/materials/brown.mhmat` and `brown_eye.png`, and `clothes/shoes05` geometry |
| Staff_A | `skins/middleage_african_male`, `hair/short04`, `eyebrows/eyebrow010`, and `clothes/male_casualsuit04` garment geometry |
| Staff_B | `skins/young_caucasian_female2`, `hair/bob02`, `eyebrows/eyebrow011`, and `clothes/female_casualsuit01` garment geometry |

The garment, shoe and accessory colours and details are procedural artwork. The pouch and bun are original geometry. The only UAL1 dependency is the read-only kneeling review from `Assets/Trainoro/Art/Animations/UAL1/UAL1_Standard.fbx`. The lineup reads the existing Member_B and Coach_B exports. Unity import, in-game animation and phone review remain for Claude.

## Review (Claude fills in)

**2026-12-10, Claude: accepted and integrated.**
- **Looked at:** the tinted line-up (the workers clearly read as a repair crew next to an orange member: work trousers with knee pads, work shoes, reflective bands, pouch) and both pose sheets (kneeling and walk: nothing pokes through).
- **Checked:** the seven existing exports are untouched (dates from 30 Nov / 1 Dec).
- **Unity import:** both are valid Humanoids, 53 bones; Staff_A 8,981 tris, 1.91 m (with hair), Staff_B 9,775 tris, 1.62 m.
- **Integration:**
  - `CharacterBuilder.Bodies` adds Staff_A / Staff_B, plus a new role colour **Staff** (orange; every body gets a `_Staff.mat`).
  - Staff bodies go to `CharacterKit.staff`, never to the member / coach pool. `CreateWorker` alternates them (falling back to member bodies).
  - Bodies now carry a `female` flag, so worker names fit (Kofi / Nora, not "Mia" on Staff_A). New test.
- **Play Mode on a copy of the user's save** (backup `_Archive/save_backup_char007`, restored after the stop, `cmp` ok):
  - both workers spawned on the new bodies in `Staff_*_Staff` materials;
  - both knelt at tables with the toolbox and cones, and one worked at a Wall TV;
  - console: 0 errors.
- EditMode **350/350**.
- Captures: `Captures/char007_kneel_table-1.png`, `char007_worker_close.png`, `char007_kneel_toolbox_left.png`.
- **Not done:** phone check (+2 bodies' textures in memory, estimated ~3 MB; only up to 3 workers on screen).

