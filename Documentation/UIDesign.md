# UI / UX Design
_Last updated: 2026-11-27_

## Principles
Landscape · touch first (≥ 48 dp targets, thumbs at bottom corners) · respect safe areas · show cause of every number change (tooltips/breakdowns) · minimal modal dialogs.

## Current HUD (prototype, runtime-built uGUI)
- **Top bar:** brand · money (gold, red when negative) · net/day · day + progress · speed buttons (II/1×/2×/4×; Space toggles pause) · "Training Hall" toggle.
- **Facility panel (bottom-left):** name, level/title, description, stats (tables, members/capacity, fee, last income, upkeep, net, quality), next upgrade preview (deltas), construction progress, Upgrade button with reason when disabled. Opens on clicking the building; Esc/X closes.
- **Toasts:** upgrade started/completed.

## Planned (MVP)
- Build/shop mode: bottom tray with categories, placement ghost (green/red), rotate, confirm/cancel.
- **Buy vs edit (2026-11-27, after the first phone test):** two separate buttons. **SHOP** (top-right, green) opens a full-screen shop window: tabs Tables / Separators / Furniture, picture cards (auto-rendered icons, name, price, stats, lock reason) and table colours; picking a card starts placing (phone: the ghost appears mid-screen, a finger on the floor moves it, Rotate / Place / Cancel in the bottom bar; separators: drag a line, Done). Cancel or running out of money returns to normal play. **EDIT HALL** (bottom-right) is only for what is already placed: tap select, drag move, Rotate, Sell, repaint; **DONE** leaves. Camera on phones: one finger on the floor pans, pinch zooms, two-finger twist rotates, two fingers up/down tilt; +/− zoom buttons on the right; 30/60 FPS toggle in the top bar.
- **Selection & colour cards (2026-11-27):** the selected item gets a glowing cyan frame around its footprint and a bobbing diamond above it (Edit hall only). The shop shows every table colour as its own card with its own picture and price (3 per row: Blue / Green / Black); repaint swatches in Edit hall charge the price difference.
- **Editing placed items (2026-11-27):** click an item to select it (panel: Sell, Repaint); press on an item and drag to move it (ghost keeps the grab point, tier colours, release drops, a red spot snaps back with a notice); R rotates the selection in place (or the ghost while dragging); Esc / right-click cancels a drag; clicking another item switches the selection, clicking the floor deselects; Del sells. No Move button. Same gestures map to touch later (BUILD-005).
- Members & roster panel, staff hiring panel, finance breakdown (daily ledger).
- Tutorial overlay with highlighted targets.
- Settings (SETTINGS button, top bar): graphics quality Low/Medium/High, frame rate 30/60 (done 2026-11-29); audio later.

## Controls
| Action | Touch | Mouse/Keyboard |
|---|---|---|
| Pan | one-finger drag | middle-drag / WASD |
| Zoom | pinch | scroll |
| Rotate | two-finger twist | right-drag / Q,E |
| Select | tap | left click |

## Tech
Production UI: uGUI prefabs + TextMeshPro (or UI Toolkit — decide in M4, DR to be written). Canvas Scaler 1920×1080 reference, match 0.5.
