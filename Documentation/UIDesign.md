# UI / UX Design
_Last updated: 2026-12-02_

## Principles
Landscape · touch first (≥ 48 dp targets, thumbs at bottom corners) · respect safe areas · show cause of every number change (tooltips/breakdowns) · minimal modal dialogs.

## Current HUD (prototype, runtime-built uGUI)
- **Top bar:** brand · money (gold, red when negative) · net/day · day + progress · speed buttons (II/1×/2×/4×; Space toggles pause) · "Training Hall" toggle.
- **Facility panel (bottom-left):** name, level/title, description, stats (tables, members/capacity, fee, last income, upkeep, net, quality), next upgrade preview (deltas), construction progress, Upgrade button with reason when disabled. Opens on clicking the building; Esc/X closes.
- **Toasts:** upgrade started/completed.

## Planned (MVP)
- Build/shop mode: bottom tray with categories, placement ghost (green/red), rotate, confirm/cancel.
- **Buy vs edit (2026-11-27, after the first phone test):** two separate buttons. **SHOP** (top-right, green) opens a full-screen shop window: tabs Tables / Separators / Furniture, picture cards (auto-rendered icons, name, price, stats, lock reason) and table colours; picking a card starts placing (phone: the ghost appears mid-screen, a finger on the floor moves it, Rotate / Place / Cancel in the bottom bar; separators: drag a line, Done). Cancel or running out of money returns to normal play. **EDIT HALL** (bottom-right) is only for what is already placed: tap select, drag move, Rotate, Sell, repaint; **DONE** leaves. Camera (CAM-001, DR-050): mouse right-drag pans (grabs the floor), middle-drag turns / tilts, scroll zooms towards the cursor, double-click zooms in there, WASD / arrows / Q/E / Home; phone: one finger grabs the floor, pinch zooms and twist turns about the fingers, two fingers up/down tilt, a flick glides, double-tap zooms in; tilt follows zoom; right edge: + − zoom, turn 45° either way, ⌂ home view; 30/60 FPS toggle in the top bar. **Walk mode** (CAM-002, DR-051): the walking-figure button on top of the camera column (or V) switches to a third-person view as the club manager; WASD walk, Shift run, hold right mouse to look, scroll nearer / further; phone: a stick under the left thumb, a drag elsewhere looks, RUN toggle; the button (now a bird's-eye icon) goes back. Near someone, a TALK button (E) opens their mood card (CAM-003). At a table with a game on, COACH (C, 10 s); at worn equipment, FIX (F, 3 s) and, when the hall has maintenance staff, CALL STAFF (G: they repair it next, MAINT-001); while busy, that button shows progress, and walking off cancels it. Talking and coaching build the manager boost shown in the hall panel (CAM-004, DR-053). **Maintenance staff** (MAINT-001, DR-054): hall panel row "Maint. staff − N +" with wages, table condition and a "wearing" / "too few" warning; workers in orange shirts walk the hall; worn equipment shows a spanner marker (yellow worn, red below 50 %, orange called). **Breakdowns** (MAINT-003) show a toast. A table under repair is out of order (MAINT-004): its players leave, two orange cones stand at its corners, and the worker kneels at it.
- **Selection & colour cards (2026-11-27):** the selected item gets a glowing cyan frame around its footprint and a bobbing diamond above it (Edit hall only). The shop shows every table colour as its own card with its own picture and price (3 per row: Blue / Green / Black); repaint swatches in Edit hall charge the price difference.
- **Editing placed items (2026-11-27):** click an item to select it (panel: Sell, Repaint); press on an item and drag to move it (ghost keeps the grab point, tier colours, release drops, a red spot snaps back with a notice); R rotates the selection in place (or the ghost while dragging); Esc / right-click cancels a drag; clicking another item switches the selection, clicking the floor deselects; Del sells. No Move button. Same gestures map to touch later (BUILD-005).
- Members & roster panel, staff hiring panel, finance breakdown (daily ledger).
- Tutorial card (top centre) with a pulsing ring round the real button; one-time hints use the same card (UI-015, DR-093).
- Settings (SETTINGS button, top bar): graphics quality Low/Medium/High, frame rate 30/60 (done 2026-11-29); SOUND and MUSIC levels (done 2026-12-02, DR-029).
- Tap a person or a table outside Edit hall to *listen* to it (cyan frame on the table; DR-029).

## Controls
| Action | Touch | Mouse/Keyboard |
|---|---|---|
| Pan | one-finger drag | middle-drag / WASD |
| Zoom | pinch | scroll |
| Rotate | two-finger twist | right-drag / Q,E |
| Select | tap | left click |

## Tech
Runtime-built uGUI (`UIKit`) with **TextMeshPro** text since 2026-12-02 (DR-031). **Font since UI-003 (2026-12-17): Noto Sans SDF** Regular / Medium / Bold (SIL OFL, `Assets/Trainoro/Fonts/NotoSans/`), line metrics matched to Liberation Sans (kept as the fallback). **Skin (ART-019):** white 9-slice frames tinted in code and icons in `Resources/UI/Kit/` (`UIKit.Frame / Icon / Skin / Panel / IconOn / IconIn`; borders from `slices.json` via `UIKitImporter`). Text rules: minimum size 18 at the reference resolution, `SingleLine` (auto-shrink, no wrap) for buttons, tabs and titles. Canvas Scaler 1920×1080 reference, match 0.5. Prefabs: UI-003, later.

## Start screen title (ART-030, DR-094)
`TitleView`: "TABLE" and "TENNIS" pop in, the letters of TYCOON fall in and bounce (1.8 s), then a small wave every 4.5 s. Unscaled time, because the game clock is stopped there. 240 units high with CONTINUE, 150 in a new club, so that the name field stays above the phone keyboard.

## Arcade look and news (UI-018, DR-111)
`ArcadeKit`: blue windows with an orange edge, ribbons and 3D lettering (`Title3D`) for titles only, glossy buttons that sink, a pop of 0.2 s. Lists and numbers stay on plain dark blue; text contrast at least 4.5 : 1.

| News | Shown as |
|---|---|
| Coached match won / lost | Picture scene, clock stopped |
| Tournament won | Trophy scene, then front page |
| Season end, new club, new best player | Front page of "The Daily Bounce" |
| League win | Banner for 3.2 s, the game goes on; a message if a window is open |
| New shop step | NEW IN THE SHOP with a delivery picture |
| Letter | Paper on a desk, choices as buttons below |
| Everything else | Message |

**Who is in the pictures (UI-021, DR-139; `PictureCast`):**

| Picture | People | Things |
|---|---|---|
| VICTORY / NEXT TIME | the players who played, in their team's kit | – |
| MATCH WON strip | line-up | – |
| TOURNAMENT WON and front page | the winner, four teammates | cup |
| Promotion, relegation, season over | four players and the manager | arrow up / down |
| Club bought | manager, two players | key; flag of the other club |
| New star | the new player, two teammates | star |
| Trainoro wants to support | one player | barrier |
| Letters wrist, early, advert, quarrel | the player(s) of the letter | bandage, key, cameras, lightning |
| Letters tempt, mock | our players, theirs in their kit | flag of the other club |
| Letters press, film, birthday, school, charity | manager, members in their own clothes | microphones, cameras, cake, heart |
| NEW IN THE SHOP | two players | boxes with the club's logo |
| Posters SMASH, TEAM | one / two players | – |

Too few players: members in their own clothes fill up. Without character figures the old drawn picture is shown. The letters fee, roof and wallet keep their drawn picture.

SETTINGS → Pictures off: scenes, pages and banners become messages. In a new scene picture keep faces above 60 % of the height: lettering and button cover the rest.

## CLUB window (UI-022, DR-140)
- **Structure as data:** `ClubPages` (groups, pages, red dots; plain C#, tested). Window and page switch: `ClubUI.Window.cs`.
- **Pages by file:** `ClubUI.Home` · `.Squad` · `.People` (Youth, Transfers, Coaches, Hall staff) · `.Matches` (League, Clubs) · `.Money` (Finance, Sponsors) · `.Fame` (Goals, Trophies, Reputation, Trends). Shared cards, tiles, bars, gauge: `ClubUI.Cards`.
- **Cards:** portrait, name, large number or stars, bar, at most one badge, price button on the card. Details in the side panel.
- **Portraits:** `Portraits.cs`; a silhouette shows until the photo is ready.
- **A new page** fades in over three frames. Smallest text 18. Long explanations: `InfoButton`.
- **Tutorial targets:** `ClubCanvas/Group_Team`, `Tab_Transfers`, `Sign`. Keep these names.
