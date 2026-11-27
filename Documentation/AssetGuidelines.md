# Asset Guidelines (project-specific)
Full rules: skill reference `asset-pipeline.md` (game-development-director). This file holds project specifics.

## Folders
`Assets/Trainoro/{Models,Prefabs,Materials,Textures,Animations,Audio,Data,Scenes,UI}/<Category>/` · sources in `ArtSource/<Category>/` (outside Assets).

## Categories
`Building` (hall kit), `Equip` (tables, nets, robots, barriers, baskets), `Furniture` (benches, desks, lockers), `Char` (members, coaches, staff), `Prop` (balls, bats, bags), `FX`.

## Reference dimensions
| Item | Dimensions |
|---|---|
| Table | 2.74 × 1.525 m, top 0.76 m |
| Net | 1.83 m long, 0.1525 m high |
| Court (training) | 9 × 5 m incl. surround (competition 14 × 7 m) |
| Barrier panel | 1.4 × 0.75 m |
| Hall ceiling | ≥ 5 m (prototype 6 m) |
| Door | 1.1 m leaf, 2.1–2.5 m high |
| Adult character | 1.55–1.95 m |

## Gameplay metadata for equipment
Stable id, grid footprint, clearance zone, player standing points (two ends of table, ~0.9 m behind end line), coach point, capacity, price/upkeep via ScriptableObject.

## Status flow
placeholder → spec'd → in production → integrated → approved (recorded in AssetInventory).
