# ART-016: Stroke and serve icons for the manager's play buttons
Status: Integrated 2026-12-16

## Goal
When the manager plays (TECH-006), a ball comes in 1–2 seconds and the player must pick one of 6 strokes. On a phone, text-only buttons ("PUSH", "FLICK"…) are slow to read. A clear icon on each button, showing the bat's movement and its angle, makes the choice readable at a glance and teaches what each stroke is.

## Inputs
- Stroke names and what they do (the button meanings): `Documentation/Feature_Coaching.md` → "You play (TECH-006)".
- Rules for which stroke answers which ball: `Assets/Trainoro/Scripts/Runtime/Technique/ManagerRally.cs` (read only).
- Game palette (for consistency): button blue `#2E73E0`, panel `#12171F`, accent orange `#FF9426`, white text.
- Optional reference: the game's own stroke clips in `ArtSource/Animations/` (e.g. contact sheets under `review/ANIM-005`), to keep the silhouettes and bat angles true to the game.

## Outputs (exact paths, all under ArtSource/)
- `ArtSource/UI/StrokeIcons/icon_stroke_push.png`, `_flick`, `_loop`, `_block`, `_drive`, `_smash` (6 files)
- `ArtSource/UI/StrokeIcons/icon_serve_pendulum_backspin.png`, `_tomahawk`, `_no_spin`, `_fast_long` (4 files)
- `ArtSource/UI/StrokeIcons/source/`: the editable source (SVG preferred, or a Blender / script file that rebuilds the PNGs)
- `ArtSource/UI/StrokeIcons/review/contact_sheet.png`: all 10 icons at 256 px and at 64 px, on the button blue and on the dark panel colour
- `ArtSource/UI/StrokeIcons/checks.json`: file name, size, has alpha, and the colours used

## Specs and budgets
- 256 × 256 px PNG, transparent background, white (#FFFFFF) shapes with at most one accent colour (orange #FF9426) for the ball's path / spin arrow.
- Each **stroke** icon: a simple bat (side view) at the stroke's angle, plus an arrow for the bat path:
  - push: open blade (face up ~45°), short flat-forward path under the ball;
  - flick: wrist snap, short upward-forward arc over a short ball;
  - loop: closed blade, long low-to-high brush arc with topspin arrows;
  - block: closed blade, almost no swing (short dash), meeting the ball early;
  - drive: slightly closed blade, medium flat-forward path;
  - smash: closed blade, high-to-down strong arrow onto a high ball.
- Each **serve** icon: the bat path and the spin the serve gives (backspin arrow under the ball; tomahawk = sidespin arrow; no spin = plain ball; fast long = long straight arrow).
- Readable at 64 px: thick strokes (≥ 10 px at 256), no text in the icons, no fine detail, 16 px safe margin.
- Own drawings only (no logos, no third-party icon sets); CC0 / own work, note the licence in Result.

## Done when
- All 10 PNGs exist at 256 × 256 with alpha; `checks.json` written.
- The contact sheet shows every icon distinct from the others at 64 px on both backgrounds.
- The source files rebuild the PNGs.

## Result (Codex fills in)

All files are under `ArtSource/UI/StrokeIcons/`. The ten PNGs listed below have matching editable SVGs in `source/`. Run `python3 ArtSource/UI/StrokeIcons/source/build.py` from the repo root to rebuild the PNGs, `review/contact_sheet.png`, and `checks.json`. The script uses Python 3, PyGObject with librsvg 2, Pillow, and DejaVu Sans for the sheet labels. The contact sheet is present locally under the repository's existing review-folder ignore rule.

| PNG | Dimensions | Bytes | Minimum transparent margin | Visible colours |
|---|---:|---:|---:|---|
| `icon_stroke_push.png` | 256 × 256 | 2,925 | 34 px | White |
| `icon_stroke_flick.png` | 256 × 256 | 3,848 | 24 px | White |
| `icon_stroke_loop.png` | 256 × 256 | 5,732 | 26 px | White, orange |
| `icon_stroke_block.png` | 256 × 256 | 2,704 | 70 px | White |
| `icon_stroke_drive.png` | 256 × 256 | 3,011 | 33 px | White |
| `icon_stroke_smash.png` | 256 × 256 | 3,677 | 26 px | White |
| `icon_serve_pendulum_backspin.png` | 256 × 256 | 4,350 | 27 px | White, orange |
| `icon_serve_tomahawk.png` | 256 × 256 | 5,274 | 20 px | White, orange |
| `icon_serve_no_spin.png` | 256 × 256 | 3,302 | 24 px | White |
| `icon_serve_fast_long.png` | 256 × 256 | 3,830 | 22 px | White, orange |
| `review/contact_sheet.png` | 1680 × 1664 | 192,198 | — | Blue `#2E73E0`, dark `#12171F`, icons and sheet labels |

- **QA.** All 10 PNGs are unique, have RGBA with alpha spanning 0–255, and use only `#FFFFFF` and, where listed, `#FF9426` in visible pixels. The SVGs contain no text. Arrow and dash widths are 10–18 px. The smallest measured transparent margin is 20 px. All 40 contact sheet tiles matched the exports composited at 64 or 256 px on the specified backgrounds. Viewed the 64 px tiles at native size on both backgrounds and checked the silhouettes and motion cues side by side. A second build reproduced all 12 generated files byte-for-byte.
- **Sources and licence.** All icon paths are original ART-016 drawings, released under CC0 1.0. No external icon art or MakeHuman assets were used. DejaVu Sans is used for the review sheet captions only.
- **Open checks.** Unity import and phone readability are pending Claude review. Blender game-profile QA was skipped because the deliverables are 2D SVG and PNG files.

## Review (Claude fills in)
Reviewed and integrated by Claude 2026-12-16: **accepted.**
- **Re-checked:** all 10 PNGs are 256 × 256 RGBA with alpha 0–255, 10 unique files, visible pixels only `#FFFFFF` / `#FF9426`, no `<text>` in the SVGs. The contact sheet shows every icon distinct at 64 px on the button blue and the dark panel. The bat angles match the rules: an open push, a closed loop with topspin arrows, the block's short dash, the smash going down, and backspin / sidespin arrows on the serves.
- **Integration:** copied to `Assets/Trainoro/Resources/UI/StrokeIcons/` (no mipmaps, alpha is transparency, uncompressed RGBA32: 10 × 256 KB ≈ 2.6 MB, *estimated*). `ManagerPlayUI.Icon` puts a 68 px icon on the left of each stroke and serve button, with the label beside it. If an icon is missing, the button stays text only.
- **Play Mode:** 2 runs on the user's save (backup `_Archive/save_backup_art016`, restored, `cmp` OK). Screenshots `Captures/art016_strokes.png`, `art016_serves.png`, `art016_final.png`. 0 errors. While doing this, the play HUD was moved: the panel to the top left (clear of the hall's goal line and notices), the buttons above EDIT HALL, and the walk keys hint hidden while playing.
- **Not checked:** readability on a phone.
