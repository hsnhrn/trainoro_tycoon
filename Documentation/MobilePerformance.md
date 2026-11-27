# Mobile Performance
_Last updated: 2026-11-27_

## Targets
30 FPS sustained on a mid-range Android device (default); 60 FPS optional on capable devices; no thermal throttling within 20 min.

## Initial budgets — ESTIMATED (not measured; revise after M5 device test)
| Item | Low tier | Mid/High tier |
|---|---|---|
| Visible triangles | ≤ 150 k | ≤ 400 k |
| Draw calls (SRP batches) | ≤ 120 | ≤ 250 |
| Visible skinned characters | ≤ 12 | ≤ 30 |
| Character LOD0 tris | 5–8 k | 10–15 k |
| Realtime shadowed lights | 1 (sun or none) | 1–2 |
| Texture memory | ≤ 300 MB | ≤ 600 MB |
| Additional lights | baked | ≤ 4 realtime |

## Current scene notes (editor only, not device)
Prototype hall: ~700 primitive objects (static batching flag), 9 realtime lights (4 shadowed spots + sun + fill), see-through walls. Expected to need: baked lighting, merged meshes, fewer realtime lights for mobile.

## Measurements
| Date | Device | Build | Scene / scenario | FPS avg/min | CPU ms | GPU ms | Memory | Notes |
|---|---|---|---|---|---|---|---|---|
| — | — | — | none yet | — | — | — | — | Android module not installed |
