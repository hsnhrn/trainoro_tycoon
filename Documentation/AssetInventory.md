# Asset Inventory
_Last updated: 2026-11-27_

## Assets
| ID | Asset | Unity path | Source | Origin | Tris | Materials | Status | Notes |
|---|---|---|---|---|---|---|---|---|
| A-001 | Training hall blockout (shell, lights, banner; courts are now equipment) | `Assets/Trainoro/Scenes/TrainingHall.unity` (root `TrainingHall`) | `Scripts/Editor/TrainingHallBuilder.cs` | Own, procedural primitives | not measured | 16 shared | placeholder | Rebuild via menu Trainoro → Build Training Hall |
| A-002 | Material library (21: + PlayZone, TableTop_Green, TableTop_Black) | `Assets/Trainoro/Materials/*.mat` | builder | Own | — | — | placeholder | URP Lit: Ground, Wood, SportsFloor, Wall, Wainscot, Ceiling, TableTop, White, Metal, Rubber, Net, Barrier, Glass, Ball, Banner, LightPanel, GhostValid, GhostInvalid (transparent build previews) |
| A-003 | Training hall facility definition | `Assets/Trainoro/Data/TrainingHallDefinition.asset` | — | Own | — | — | prototype | 5 levels |
| A-005 | Equipment prefabs: Table_Full, Table_Mini, Barrier (1.5 m), ScorerDesk, Bench, BallBasket (Court_ITTF legacy, unused) | `Assets/Trainoro/Prefabs/Equipment/*.prefab` | builder | Own, procedural primitives | not measured | shared library | placeholder | Pivot = footprint centre on floor, long side +X; NavMeshObstacle (carve); replaced by ART-002 |
| A-006 | Equipment definitions + catalog (8 sold items; `court_ittf` asset kept only for reference) | `Assets/Trainoro/Data/Equipment/*.asset`, `Data/EquipmentCatalog.asset` | builder (first build), then hand-tuned | Own | — | — | prototype | Stable ids `court_ittf`, `bench`, `ball_basket` — never rename |
| A-007 | Space-tier materials `GhostMedium`, `GhostSmall`, `ZoneOptimal`, `ZoneMedium`, `ZoneSmall` (+ stronger `GhostValid`/`GhostInvalid`) | `Assets/Trainoro/Materials/` | builder | Own | — | — | prototype | M3a; translucent URP Lit — overdraw to check on device (M5) |
| A-004 | Review screenshots | `Assets/Screenshots/*.png` | MCP | Own | — | — | temporary | Delete or move out of Assets (KI-004) |

## License register
| Asset | Source URL | Author | License | Attribution | Date | Used in |
|---|---|---|---|---|---|---|
| Unity URP template assets | Unity | Unity Technologies | Unity Companion License | No | 2026-11-27 | Settings/ |
| (MakeHuman CC0 system assets — when used) | makehumancommunity.org | MakeHuman community | CC0 | No | — | not yet used |
