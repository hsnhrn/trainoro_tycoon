# ART-019: Production UI kit: frames, icons and font (UI-003)
Status: Integrated (Claude, 2026-12-17)

## Goal
The game's UI is built in code (`UIKit`): every panel, button, tab and card is a plain flat rectangle in a solid colour, buttons are text only, and the few icons (camera turn, home, walker) are drawn in code. The user chose a **"clean sports app"** look for the production UI: flat, rounded corners, dark navy translucent panels, white text, ball-orange accent, crisp line icons, like a modern sports or club-management app, fitting the realistic 3D hall.

You make the art kit; Claude applies it centrally in `UIKit`, so every screen changes at once. **All frames are white / grey shapes that the code tints**: the colours stay in code, so one frame serves blue, green, dark and orange buttons.

## Inputs
- `AGENTS.md` (your rules). No Unity or C# changes.
- Today's look, for reference: screenshots `Captures/tech011_free_table.png` (walk mode, play buttons), `Captures/art017_card_icon.png` (hall panel, person card), `Captures/art017_check.png` (question panel).
- Your icon pipeline and style from ART-016 / ART-017 (`ArtSource/UI/StrokeIcons/`, `ArtSource/UI/FaultIcons/`: SVG sources, `build.py`, line weights). Reuse it.
- Palette used in code (for the mock only; frames stay white):

  | Name | Hex | Use |
  |---|---|---|
  | Panel | `#12171F` at 92 % | panels, cards |
  | Button blue | `#2E73E0` | main buttons |
  | Button dark | `#333B4D` | secondary buttons |
  | Accent orange | `#FF9426` | highlights, selected tab |
  | Positive green | `#73E680` | money up, SHOP |
  | Negative red | `#FF6661` | money down, warnings |
  | Gold | `#FFD659` | money |
  | Muted | `#B3BDCC` | secondary text |

- **Font:** only fonts already installed on this PC (no downloads). Use **Ubuntu Sans** (`/usr/share/fonts/truetype/ubuntu/UbuntuSans[wdth,wght].ttf`) or **Noto Sans / Noto Sans Display** (`/usr/share/fonts/truetype/noto/`), whichever reads better as a sports-app UI at small sizes on a phone. Before choosing, confirm its licence is SIL OFL 1.1 from the font's own metadata / the distro's copyright file, and record it.

## Outputs (all under `ArtSource/UI/Kit/`)
### 1. Frames: `frames/<name>.png` + `frames/slices.json`
White (`#FFFFFF`) shapes with alpha, to be **9-sliced** and tinted in code. `slices.json` gives each file's border (left, bottom, right, top in px) so the corners never stretch.

| File | What | Size | Notes |
|---|---|---|---|
| `panel.png` | Rounded panel | 128 × 128 | corner radius 24 px, 1 px lighter inner edge at 12 % alpha (subtle) |
| `panel_header.png` | Panel top strip (title bar) | 128 × 64 | top corners rounded 24 px, bottom square |
| `card.png` | Shop / list card | 96 × 96 | radius 18 px |
| `button.png` | Filled button | 96 × 96 | radius 18 px |
| `button_outline.png` | Outline (secondary) button | 96 × 96 | radius 18 px, 3 px stroke, empty centre |
| `pill.png` | Fully round pill (tabs, chips, speed buttons, badges) | 96 × 48 | radius 24 px |
| `circle.png` | Round icon button / badge | 96 × 96 | full circle (sliced at 48) |
| `field.png` | Text input / value box | 96 × 64 | radius 12 px |
| `bar_track.png` / `bar_fill.png` | Progress bar | 64 × 24 each | radius 12 px |
| `toast.png` | Toast / notice | 128 × 64 | radius 32 px |
| `shadow.png` | Soft drop shadow for panels | 128 × 128 | black at ≤ 35 % alpha, 16 px blur, same 24 px corners (placed under the panel, offset 0, −6) |
| `divider.png` | Thin line | 8 × 2 | |
| `focus_ring.png` | Selected / highlight ring | 96 × 96 | radius 18 px, 4 px stroke |

### 2. Icons: `icons/icon_<name>.png` (+ SVG sources)
128 × 128 px PNG, transparent, **white line icons** (rounded caps, consistent 8 px stroke at 128, 10 px safe margin), all in one family. Orange only where noted. No text, no logos. Readable at 32 px.

| Icon | Meaning in the game |
|---|---|
| `money` | Cash (coin or banknote) |
| `income` | Money per day (coin with up/down arrow) |
| `calendar` | Game day |
| `reputation` | Club reputation (star) |
| `pause` / `play` / `fast` / `faster` | Game speed: pause, 1×, 2× (one double chevron), 4× (triple chevron) |
| `settings` | Settings (gear) |
| `region` | Region map (map with pin) |
| `club` | Club overview (shield crest, plain) |
| `hall` | Training hall panel (sports hall building) |
| `shop` | Shop (bag) |
| `edit` | Edit hall (pencil over a floor grid) |
| `rooms` | Rooms (door with frame) |
| `template` | Ready-made room (blueprint sheet) |
| `upgrade` | Upgrade (arrow up in a box) |
| `close` | Close (X) |
| `back` | Back (arrow left) |
| `undo` / `redo` | Undo / redo (curved arrows) |
| `rotate` | Rotate item (circular arrow with a small square) |
| `confirm` | Place / done (check mark) |
| `cancel` | Cancel (crossed circle) |
| `sell` | Sell item (coin with minus) |
| `paint` | Repaint (brush) |
| `members` | Members (two people) |
| `visitor` | Visitor (person with a ticket) |
| `coach` | Coach (whistle) |
| `staff` | Maintenance staff (wrench + hard hat outline) |
| `fix` | Fix (wrench) |
| `call` | Call staff (hand-held radio) |
| `talk` | Talk (speech bubble) |
| `check` | Check technique (magnifier over a figure) |
| `play_tt` | Play table tennis (bat + ball, ball orange) |
| `run` | Run (running figure) |
| `walk` | Walk mode (walking figure) |
| `overview` | Back to bird's-eye camera (eye over a grid) |
| `turn_left` / `turn_right` | Turn the camera 45° (curved arrow) |
| `home_view` | Home camera view (house) |
| `zoom_in` / `zoom_out` | + / − magnifier |
| `sound` / `music` | Sound / music volume |
| `quality` | Graphics quality (sliders) |
| `new_game` | New game (plus over a sheet) |
| `save` | Save (download tray) |
| `rename` | Rename (pencil + text line) |
| `goal` | Goals (flag) |
| `trophy` | Tournaments / trophies |
| `sponsor` | Sponsors (handshake) |
| `info` | Info (i in a circle) |
| `warning` | Warning (triangle with !, orange) |
| `lock` | Locked item |
| `question` | Member has a question (? in a bubble, orange ?) |
| `plus` / `minus` | +/− steppers |

### 3. Font: `font/`
- The chosen font as static TTFs: **Regular, SemiBold (or Medium), Bold** (instantiate from the variable font with `fontTools.varLib.instancer` if needed; Blender's bundled Python or system Python, whichever has fontTools; if neither has it, copy the static files that exist and say so).
- `font/LICENSE.txt` (the OFL text) and `font/README.md`: family, version, source path, why chosen.
- `font/specimen.png`: the three weights at 18 / 24 / 32 / 48 px with the game's real strings ("TTC HEGNACH", "$1,929,908", "−$24 / day", "Day 6492", "PLAY with Elif", "Meet Elif at the free table · CANCEL", "Too late: no stroke chosen before the ball arrived.") on the dark panel colour.

### 4. Review (git-ignored `review/`)
- `review/frames_sheet.png`: every frame 9-sliced to 3 sizes (small, wide, tall) and tinted with the palette, on a mid-grey hall-like background.
- `review/icons_sheet.png`: every icon at 128 and 32 px, on button blue, button dark and the panel colour, with its name.
- `review/style_mock.png` (1920 × 1080): a **mock of the game's HUD** using the kit and the font over `Captures/art017_card_icon.png` (darkened behind): the top bar (club name, money, net/day, day, speed pills with icons, SETTINGS / REGION / CLUB / Training Hall as icon + label), the hall panel (header strip, a few rows, + / − steppers, a progress bar, an Upgrade button), the person card (avatar circle, text, fault icon, button), the right camera column (round icon buttons), and SHOP / EDIT HALL. This is for the user to approve the look; follow the layout of the screenshot, don't invent new features.
- `review/checks.json`: per PNG: size, alpha, colours used (frames: white only, apart from the shadow; icons: white and #FF9426 only), minimum transparent margin; per frame: its slice border and that the border region is ≤ half the size.

## Specs
- Frames and icons are flat: no gradients, no bevels, no glossy highlights (the "clean sports app" choice), apart from the subtle inner edge on `panel` and the shadow.
- Anti-aliased edges; corners crisp at 1× on a 1920 × 1080 canvas scaled to a phone.
- Own drawings only; no third-party icon sets, no logos.
- Build script `source/build.py` rebuilds every PNG, the sheets, the mock and the checks; a second run gives the same bytes.
- Do not change the ART-016 / ART-017 files.

## Done when
- [ ] 14 frames + `slices.json`, 58 icons, the font (3 weights + licence + specimen) exist as specified.
- [ ] `checks.json` passes (colours, margins, sizes, slice borders).
- [ ] The sheets and `style_mock.png` rendered; you looked at them and say what you checked (icons distinct at 32 px, text readable at 18 px, corners clean when 9-sliced).
- [ ] Result section filled (list every source; licence of the font), Status `Done (Codex), awaiting Claude review`.

## Notes
Blender isn't needed. If you use its Python: one headless process at a time and make sure it exits (Unity is open and memory is limited).

## Result (Codex fills in)

### Files written

- `ArtSource/UI/Kit/frames/` contains the 14 requested PNGs and `slices.json`. Border values are in Unity order (left, bottom, right, top).
- `ArtSource/UI/Kit/icons/` contains one PNG and one editable SVG for each of the 58 names in the handoff.
- `ArtSource/UI/Kit/font/` contains `NotoSans-Regular.ttf`, `NotoSans-Medium.ttf`, `NotoSans-Bold.ttf`, `LICENSE.txt`, `README.md`, and `specimen.png`.
- `ArtSource/UI/Kit/review/` contains `frames_sheet.png`, `icons_sheet.png`, `style_mock.png`, and `checks.json`.
- `ArtSource/UI/Kit/source/` contains `build.py`, `drawings.py`, `font_assets.py`, and `previews.py`. Run `python3 ArtSource/UI/Kit/source/build.py` from the repository root. It uses local PyGObject/librsvg, Pillow, fontTools, FreeType, and the inputs listed below.

### Numbers

| Output | Count / dimensions | File size |
|---|---|---:|
| Frames and slice metadata | 14 RGBA PNGs, 8 × 2 through 128 × 128 px, plus JSON | 11,831 B |
| Icons | 58 RGBA PNGs at 128 × 128 px, plus 58 SVGs | 112,455 B |
| Noto Sans static TTFs | 400 / 500 / 700, 2,842 Unicode mappings each | 507,652 / 349,284 / 510,776 B |
| Font specimen | 1900 × 1740 px, 18 / 24 / 32 / 48 px | 374,051 B |
| Frame sheet | 1752 × 1630 px, 42 tinted previews | 110,970 B |
| Icon sheet | 1696 × 3040 px, 128 and 32 px on three colours | 688,535 B |
| HUD mock | 1920 × 1080 px | 964,093 B |
| Checks | 76 PNG records with alpha and colour data | 534,365 B |

### QA

- The build printed `Verified 14 frames, 58 icons and 76 PNGs.` All 14 slice borders fit their respective half-dimensions. The panel alpha peaks at 238/255 with a 235/255 interior. The black shadow peaks at 89/255 (34.9%). The other frames use white RGB, including the outline and focus ring with transparent centres.
- Every icon has at least 10 px of transparent padding. The SVGs use 8 px strokes. The only orange appears in `play_tt`, `warning`, and `question`. Both file formats match the handoff's 58-name list.
- Two serial builds matched SHA-256 for all 141 generated files, including the TTFs and the review files.
- I inspected the frame sheet at all three slice sizes for clean corners, continuous borders and hollow rings. I inspected the large icon sheet and all 58 icons at 32 px on blue, dark button and panel backgrounds. The camera arrows read as mirrored directions, while undo/redo and rotate have different silhouettes. I inspected the 18 px specimen at native pixel size for the real strings and checked that the 48 px lines fit. I also reviewed the assembled HUD for icon and text alignment, legible currency and day values, and the panel sizes against the supplied screenshot.

### Sources and licence

- The 14 frames, 58 icons, minus and arrow glyphs, and mock avatar are original drawings made for Trainoro. The raster pipeline follows the local ART-016 and ART-017 `source/build.py` scripts with librsvg, Pillow and RGB palette snapping.
- The mock uses the local Trainoro screenshot `Captures/art017_card_icon.png` and the existing Trainoro drawing `ArtSource/UI/FaultIcons/icon_fault_late_contact.png` (ART-017, person card only).
- Installed Noto Sans 2.004 sources are `/usr/share/fonts/truetype/noto/NotoSans-Regular.ttf` and `/usr/share/fonts/truetype/noto/NotoSans-Bold.ttf`. SIL Open Font License 1.1 is confirmed by name-table metadata on both source faces and `/usr/share/doc/fonts-noto-core/copyright`. The licence and copyright notice are included. Medium is derived locally from Regular by thickening the outlines with FreeType. All three faces include kit-drawn U+2212 and U+2192, which the installed faces lack.

### Open issues

- Unity/TMP import, runtime slicing and phone readability remain for integration review. The verified previews are desktop raster renders.

## Review (Claude fills in)
**Accepted 2026-12-17.**
- **Checked by Claude:** `review/style_mock.png` (matches the "clean sports app" brief), `review/icons_sheet.png` (all 58 icons clean, distinct, same stroke weight), `review/frames_sheet.png`, `slices.json` borders; Noto Sans licence is SIL OFL 1.1 with the copyright notice, no Reserved Font Name.
- **Integrated:**
  - Frames + `slices.json` → `Assets/Trainoro/Resources/UI/Kit/frames/`, icons → `.../Kit/icons/`. `Scripts/Editor/UIKitImporter.cs` imports them as sprites (no mipmaps, clamp, uncompressed) and sets the 9-slice borders from `slices.json`.
  - Fonts → `Assets/Trainoro/Fonts/NotoSans/` (TTF + LICENSE + README). TMP SDF assets (dynamic, 90 pt, 1024²) for Regular / Medium / Bold; Medium and Bold in Regular's weight table; Liberation Sans SDF as the fallback. TMP Settings default font = Noto Sans Regular SDF.
  - **Line metrics:** Noto's line height is 1.36 × size against Liberation's 1.15, which made wrapped text overflow cells laid out for the old font (seen in the club window). The three assets use Liberation's proportions (line height 1.15, ascent 0.905, descent −0.212 × size) so every existing layout keeps its spacing.
  - `UIKit`: `Kit / Frame / Icon / Skin / Panel / IconOn / IconIn`. Every `Btn` uses the `button` frame; close (X) and +/− steppers show the kit icons; progress bars use `bar_track` / `bar_fill`; input fields use `field`; 14 main panels use `panel` with a soft drop shadow.
  - Icons on: top bar (money, day, reputation; speed buttons icon-only on pills; settings, region, club, hall), camera column (walk, zoom, turn, home view, overview), walk actions (talk, fix, call, coach, check, play, run), build bar (shop, edit, done, rooms, undo, redo, place), shop tab "Ready-made rooms", hall Upgrade, New game.
- **Not used yet:** `tab`, `toast`, `card`, `tooltip` frames and the remaining icons (they stay available in `Resources/UI/Kit`).
- **Checked in the game:** EditMode 445/445; Play Mode on the user's save (backup `_Archive/save_backup_ui003`, restored, `cmp` OK): start screen, HUD + hall panel, shop, club window, settings, walk mode (screenshots `Captures/ui003_*.png`). 0 errors from the game. **Not on the phone.**
