# Technical Design
_Last updated: 2026-11-27_

## 1. Engine & versions
Unity 6000.3.29f1 · URP 17.3 (PC_RPAsset/Mobile_RPAsset from template) · Input System 1.20.1 · AI Navigation 2.0.16 · Test Framework 1.6.0 · uGUI 2.0 · MCP for Unity 10.3.0. Targets: Android (ARM64, IL2CPP), iOS later.

## 2. Current implementation (prototype, 2026-11-27)
| Script | Responsibility | Notes |
|---|---|---|
| `Runtime/Core/GameClock.cs` | Day ticks (`secondsPerDay`, speed), `DayPassed` event | Static `Instance` |
| `Runtime/Core/Economy.cs` | Money, `TrySpend`, `Add`, `MoneyChanged` | Static `Instance`; startingMoney 1000 |
| `Runtime/Facilities/FacilityDefinition.cs` | ScriptableObject: levels (cost, days, tables, capacity, fee, upkeep, quality, lighting) | Asset `Data/TrainingHallDefinition.asset` |
| `Runtime/Facilities/TrainingHall.cs` | Level, members, construction, daily income/upkeep, toggles `UpgradeLevelVisual`s and light intensity | Simulation + presentation mixed |
| `Runtime/Facilities/UpgradeLevelVisual.cs` | `minLevel` marker for unlockable visuals | — |
| `Runtime/UI/TrainingHallUI.cs` | Runtime-built uGUI HUD; click-to-select via raycast | Legacy `Text` |
| `Runtime/OrbitCameraController.cs` | Mouse/keyboard orbit, pan, zoom | No touch yet |
| `Editor/TrainingHallBuilder.cs` | Menu `Trainoro/Build Training Hall`: procedural hall, materials, markers, GameSystems | Re-runnable |

## 3. Target architecture (M1)
> **Status 2026-11-27:** implemented except `Trainoro.Tests.PlayMode` (not yet created) and `MemberPool` (members are still a count inside `FacilityState`; no RNG used yet). Code map:
> `Scripts/Runtime/Simulation/` (ClubSimulation, Ledger, FacilityState, SimulationClock, SaveData) · `Scripts/Runtime/Persistence/SaveService.cs` · `Scripts/Runtime/Core/GameBootstrap.cs` · `Scripts/Runtime/Facilities/TrainingHallView.cs` · `Scripts/Tests/EditMode/`.
> Day order: construction progresses → members join → fees/upkeep booked → autosave.
> **M2 (2026-11-27):** `HallLayout` (grid 0.5 m, bounds/blocked/overlap checks, item ids) owned by `FacilityState` (buy/move/sell rules: level lock, table limit, money). `EquipmentDefinition`/`EquipmentCatalog` ScriptableObjects (`Scripts/Runtime/Equipment/`). `TrainingHallView` builds the grid + starter items and spawns prefabs from layout events; `BuildModeController` (`Scripts/Runtime/Building/`) handles ghost preview, rotation, selection; `BuildUI` + shared `UIKit` helpers. Save v2 stores items (id, equipmentId, cell, rotation) + nextItemId.
> **M2.5 (2026-11-27):** `EquipmentDefinition` has `category` (Table/Separator/Furniture), `playZone`, `capacityFactor`, `quality`, `colorOptions`. `HallLayout.Check(def,…)` enforces zones (physical ∉ any zone, zones don't overlap). Pure helpers `BarrierLine` (drag → segments) and `CourtKitLayout` (legacy kit → table + 16 separators). Save v3 adds `colorIndex` and converts v2 kits in `SaveService.TryMigrate`. Colour applied via `ColorableRenderer`; build mode shows play-zone plates.
> **M3a (2026-11-27):** `EquipmentDefinition` zones per `SpaceTier` (`zoneOptimal` [formerly `playZone`], `zoneMedium`, `zoneSmall`) + `comfort`. `HallLayout.Check` uses the small zone; `PlacedItem.Space` is recomputed after every add/move/remove (`SpaceChanged` event); `SpaceTierAt` / `PreviewDowngrades` serve the ghost. New pure `Simulation/Happiness.cs` (`HappinessSettings` on `FacilityDefinition`, `HappinessBreakdown`, factor + join/leave/visitor functions). `FacilityState`: `MemberFee`/`VisitPrice` (player-set), `MemberHappiness`/`VisitorHappiness`, `LastDayVisitors/Joined/Left`, `EvaluateHappiness()`; `maxTables` removed. Day order: construction → happiness drift → leaves → joins → visitors → conversions → income/upkeep → autosave. Save v4 (−1 sentinels = pre-v4 → fair prices, happiness 70).

- **Assemblies:** `Trainoro.Runtime`, `Trainoro.Editor`, `Trainoro.Tests.EditMode`, `Trainoro.Tests.PlayMode`.
- **Simulation layer (plain C#):** `ClubSimulation` owning `Ledger`, `FacilityState`, `MemberPool`, later `Roster`, `Staff`. Advanced by `Tick(day)`; deterministic (seeded RNG).
- **Presentation:** MonoBehaviours observe simulation events (`TrainingHallView` toggles visuals; NPC views later).
- **Composition root:** `GameBootstrap` MonoBehaviour in the scene creates services (clock, simulation, save) and injects them into views/UI. Replaces static `Instance` singletons.
- **Save:** `SaveData` DTO (version, day, money, facilities by stable id, placed equipment by id + grid pos, members…) → JSON (`JsonUtility` or Newtonsoft if needed) at `Application.persistentDataPath/save_<slot>.json`; atomic write (temp + replace); migration by version.
- **Input:** pointer abstraction handling mouse + touch (tap, drag-pan, pinch-zoom, two-finger rotate).
- **UI:** move to uGUI prefabs + TextMeshPro in M4/M5.

## 4. Time & simulation
Day = 5 s at 1× (configurable). Simulation runs on day ticks; NPC visuals have their own lightweight tick (4–10 Hz) and represent state, they don't own it.

## 5. Technical debt
| ID | Debt | Impact | Fix |
|---|---|---|---|
| TD-1 | Static singletons (GameClock, Economy) | Hidden dependencies, hard tests | **Resolved M1** (GameBootstrap) |
| TD-2 | Simulation inside `TrainingHall` MonoBehaviour | Not unit-testable | **Resolved M1** (FacilityState + TrainingHallView) |
| TD-3 | No assembly definitions | Slow compiles later, no test asm | **Resolved M1** |
| TD-4 | No save/load | Progress lost | **Resolved M1** (SaveService) |
| TD-5 | HUD built in code with legacy Text | Hard to style, not touch-optimized | M4–M5 |
| TD-6 | Camera mouse/keyboard only | No mobile control | M5 |
| TD-7 | Hall built from primitives; walls as one-sided quads | Fine for prototype; no modular kit | M6 |
