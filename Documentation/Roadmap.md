# Roadmap
_Last updated: 2026-12-26 (status column only)_

| M | Phase | Name | Scope | Exit criteria | Status |
|---|---|---|---|---|---|
| M0 | 0 | Environment ready | Readiness report; Android module; MCP servers known | Unity MCP ok ✔; Android module installed; Blender/MPFB start procedure verified | Partial |
| M1 | 2 | Foundations | asmdefs; simulation extracted to plain C#; GameBootstrap composition root (no static singletons); JSON save/load (versioned, stable IDs); EditMode tests | Boots from TrainingHall scene; save→load round-trip test passes; ≥ 10 EditMode tests pass via run_tests | **Done** 2026-11-27 |
| M2 | 3 | Placement & shop | Grid (0.5 m), equipment definitions (table, bench, robot), buy/place/move/sell, placement validation, NavMesh carving | Place 4 tables via UI, persist through save/load, invalid placement rejected | **Done** 2026-11-27 (M2.5 modular courts; M3a removed the table limit) |
| M3a | 3 | Space tiers & happiness | No table limit; table space tiers; member/visitor happiness (space, separators, comfort, value); player-set prices; visitors | Happiness drives join/leave in tests; tiers visible in build mode | **Done** 2026-11-27 |
| M3b | 3 | NPC visuals | NPC spawn/pool, NavMesh walk, table occupancy (pairs), visits & leave — driven by the M3a member/visitor counts | 20 simulated days, no stuck NPCs, occupancy matches simulation | **Done** 2026-11-27 (live picture; 60 fps on device with ~14 people; long-run stuck check still to do) |
| M4 | 3 | Coaches, players, reputation | Staff hiring/wages, roster of ~8 players with skills, training quality, reputation → demand; finance panel | **Core loop complete**; 30-day playtest w/o errors; balance sim test | Done 2026-11-29 (100 EditMode tests, 41-day real-time Play Mode run without errors); played on the phone since |
| M5 | 3 | Mobile prototype | Touch camera & input, UI on safe areas, quality tiers, first Android dev build, profiling | Runs on a real Android device; measured FPS/memory recorded | Done 2026-11-29; production UI (UI-003) done 2026-12-17, checked on the phone 2026-12-26 |
| M6 | 4 | Vertical slice | Modular hall kit + realistic table/equipment (Blender), 3–5 MPFB members + coach, walk/play anims, reception, changing room, baked lighting, SFX, polished UI, tutorial | Visual bar approved by user; device performance baseline recorded | **Done** 2026-12-02: user approved the look on the phone; 20-min baseline 59.9 fps / GPU 11.9 ms (MobilePerformance.md). Guided tutorial moved after the final UI |
| M7 | 5 | Production | Per-member satisfaction, membership types, employees, durability, competitions/leagues, sponsors, expansion, audio, more content | Feature-by-feature | **In progress**: all listed systems are in the game; guided tutorial open |
| M8 | 6–7 | Alpha → Beta | Long-run sims, exploits, save migration, optimization, device matrix, usability | Alpha/beta checklists | Partly: save migration and long simulations tested, 19-min phone run measured; only one phone tested |
| M9 | 8 | Release prep | Store assets, licenses, privacy, AAB, (iOS via Mac/cloud), soft launch | ReleaseChecklist complete + user approval | Started 2026-12-26: checklist, licences, privacy and store text drafted; blockers open |

Deferred (post-launch): first-person walking mode, interactive equipment, realistic match simulation, international competitions, relationships, PC release.

## First implementation milestone: M1 — Foundations
1. CORE-001 asmdefs (Runtime/Editor/Tests).
2. CORE-002 Extract `FacilitySimulation` + `Ledger` (plain C#) from `TrainingHall`; `TrainingHallView` for visuals.
3. CORE-003 `GameBootstrap` composition root; remove `GameClock.Instance`/`Economy.Instance`.
4. CORE-004 SaveService (JSON, version 1, stable ids, atomic write) + autosave daily + load on start.
5. TEST-001 EditMode tests: member growth caps, daily accounting, upgrade cost/time, cannot upgrade while building/max, save round-trip.
