# ART-017: Fault icons for the coaching questions and the training card
Status: Integrated 2026-12-16

## Goal
Players have technique faults: straight legs, a closed blade on the push, a low serve toss and so on (TECH-003). When the manager checks a table (CHECK, X), a multiple-choice question asks "What is Ravi doing wrong?" and offers 4 faults as text. The player's training card also lists their faults. On a phone, text alone is slow to read. A small icon per fault, showing the body part and the mistake, makes the options readable at a glance and teaches what each fault looks like.

## Inputs
- The faults and their problem / fix texts: `Assets/Trainoro/Scripts/Runtime/Technique/TechniqueFaults.cs` (read only). The ids are in `enum FaultId`.
- The icon style to match: **your ART-016 set** in `ArtSource/UI/StrokeIcons/` (SVG sources, `source/build.py`, contact sheet). Reuse that pipeline and its look: the same bat shape and the same line weights.
- Game palette: button blue `#2E73E0`, panel `#12171F`, accent orange `#FF9426`, white.
- Optional reference for the poses: the coaching gesture contact sheets under `ArtSource/Animations/Own/review/ANIM-006/`.

## Outputs (exact paths, all under `ArtSource/UI/FaultIcons/`)
- 12 PNGs, `icon_fault_<id>.png`, named exactly as in the table below.
- `source/`: editable SVGs and a build script that rebuilds the PNGs, the sheet and the checks (extend or copy the ART-016 `build.py`).
- `review/contact_sheet.png`: all 12 icons at 256 px and at 64 px, on the button blue and on the dark panel.
- `checks.json`: per file: name, size, has alpha, colours used, minimum transparent margin.

## The icons
Draw the **fault**, not the correct pose. White figure or part of a figure, with **orange** (#FF9426) marking the wrong part: an orange outline or stroke on the body part, or the orange arrow showing what goes wrong.

| File | FaultId | What to draw |
|---|---|---|
| `icon_fault_straight_legs.png` | StraightLegs | Side view of the legs and hips standing straight, knees locked; the knees marked orange |
| `icon_fault_upright.png` | Upright | Side view of a player standing bolt upright, the spine marked orange (a straight vertical line) |
| `icon_fault_late_contact.png` | LateContact | Top or side view: body, bat behind the hip meeting the ball; orange ball behind the body line |
| `icon_fault_stiff_arm.png` | StiffArm | An arm held fully straight from shoulder to bat; the elbow marked orange |
| `icon_fault_arm_only.png` | ArmOnly | Top view of shoulders and hips square (no turn), the arm swinging alone; orange crossed-out turn arrow at the waist |
| `icon_fault_closed_face.png` | ClosedFace | Side view of a bat tilted face-down over a low ball, orange ball path dropping into a net line |
| `icon_fault_open_face.png` | OpenFace | Side view of a bat tilted face-up, orange ball path popping high and long |
| `icon_fault_no_recovery.png` | NoRecovery | A figure frozen in follow-through (arm across the body), orange dashed arrow back to the ready stance that isn't taken |
| `icon_fault_free_arm.png` | FreeArmHanging | Front view of a player, the free arm hanging straight down; the free arm marked orange |
| `icon_fault_low_toss.png` | LowToss | Open palm with the ball just above it; an orange short vertical arrow (far under a white dashed 16 cm mark) |
| `icon_fault_hidden_ball.png` | HiddenBall | Side view of a server, the ball behind the body / free arm; the ball drawn orange, half covered |
| `icon_fault_wrong_receive.png` | WrongReceive | A ball with a spin arrow coming in, the bat's answer arrow going the wrong way (orange) into the net line |

## Specs and budgets
- 256 × 256 px PNG, transparent background. White (#FFFFFF) shapes plus orange (#FF9426) only. Same weights as ART-016 (lines ≥ 10 px at 256), 16 px safe margin.
- Readable at 64 px on both backgrounds. No text in the icons, no fine detail. Simple figures (rounded strokes, a circle for the head) are fine; no faces.
- Each icon must be clearly different from the others at 64 px, and the two blade faults clearly opposite.
- Own drawings only (no logos, no third-party icon sets). CC0 / own work: note the licence in the Result section.
- Do not change the ART-016 files.

## Done when
- All 12 PNGs exist at 256 × 256 with alpha; `checks.json` written by the script.
- The contact sheet shows every icon distinct at 64 px on both backgrounds (look at it yourself and say what you checked).
- The build script rebuilds every file (a second run gives the same bytes).
- Result section filled, Status `Done (Codex), awaiting Claude review`.

## Result (Codex fills in)

Built all 12 fault icons in `ArtSource/UI/FaultIcons/`. The deliverables are the PNGs below, their matching editable SVGs in `source/`, `source/build.py`, `review/contact_sheet.png`, and `checks.json`.

Each PNG is 256 × 256 RGBA and uses only white and orange on visible pixels. The review sheet is 1,680 × 1,592 px and 229,184 bytes.

| PNG | Bytes | Minimum transparent margin (px) |
|---|---:|---:|
| `icon_fault_straight_legs.png` | 2,863 | 29 |
| `icon_fault_upright.png` | 3,037 | 23 |
| `icon_fault_late_contact.png` | 4,734 | 25 |
| `icon_fault_stiff_arm.png` | 3,191 | 24 |
| `icon_fault_arm_only.png` | 5,020 | 26 |
| `icon_fault_closed_face.png` | 3,352 | 19 |
| `icon_fault_open_face.png` | 4,006 | 19 |
| `icon_fault_no_recovery.png` | 5,203 | 21 |
| `icon_fault_free_arm.png` | 5,014 | 27 |
| `icon_fault_low_toss.png` | 2,923 | 29 |
| `icon_fault_hidden_ball.png` | 3,895 | 29 |
| `icon_fault_wrong_receive.png` | 4,785 | 19 |

Ran `/usr/bin/python3 ArtSource/UI/FaultIcons/source/build.py` twice on the final drawings. Both runs verified 12 RGBA PNGs. SHA-256 matched for all 27 files, including all generated PNGs, the sheet and the checks. The build checked the SVG stroke widths, the raster palette, the alpha range and the 16 px minimum margin. I inspected the full sheet and the final 64 px tiles at native size on both backgrounds. The 12 faults were visually distinct. In particular, the closed-face path drops into the net, the open-face path rises above it, and wrong receive adds a separate spin cue.

The drawings are original work released under CC0. Reused the original Trainoro ART-016 bat path from `ArtSource/UI/StrokeIcons/source/icon_stroke_push.svg` and adapted `ArtSource/UI/StrokeIcons/source/build.py`. The DejaVu Sans labels are on the review sheet only. No external icon assets used.

No asset issues remain from these checks. In-game placement and phone rendering await Claude review.

## Review (Claude fills in)

**2026-12-16: accepted and integrated.**
- **My own QA:** 12 unique files, 256 × 256 RGBA; visible pixels only #FFFFFF / #FF9426. I looked at the contact sheet: every fault reads at 64 px on both backgrounds, and the closed and open blade are clearly opposite.
- **Integrated:**
  - the PNGs are copied to `Assets/Trainoro/Resources/UI/FaultIcons/` (no mipmaps, uncompressed, like ART-016);
  - `TechniqueFaults.IconPath`; `McqOption.fault`, set on the "What is … doing wrong?" options;
  - `CoachingUI` shows a 56 px icon on the left of each of those options.
  - The fix question (question 2) gets no icons: they would give away which fix belongs to the fault found in question 1.
- **Checked:** EditMode 437/437 (every fault has its icon in Resources; every option names its fault). Play Mode on the user's save (backup `_Archive/save_backup_art017`, restored, `cmp` OK): the CHECK question is shown with 4 icons. Screenshot `Captures/art017_check.png`. 0 errors.
- **Later (TECH-009, at the user's request):** the fix question shows icons too: each fix shows the fault it fixes, and the hint shows the fault found.
- **Not done:** icons on the training card. The card is one text block, and icons there need a TextMesh Pro sprite asset: a later step. Not seen on the phone.
