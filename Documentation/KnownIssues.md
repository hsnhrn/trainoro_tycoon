# Known Issues
_Last updated: 2026-11-27_

| ID | Issue | Severity | Status | Notes |
|---|---|---|---|---|
| KI-001 | No save/load — progress lost on exit | High | fixed 2026-11-27 | CORE-004: autosave daily + pause/quit |
| KI-002 | HUD uses legacy Text font; not touch-optimized | Low | open | UI-003 |
| KI-003 | Clicking any hall collider (incl. walls) selects the hall; ground excluded by name check | Low | open | Replace with layer-based selection in M2 |
| KI-004 | Review screenshots stored in `Assets/Screenshots` (imported as assets) | Low | partly fixed | New captures go to `Captures/`; old `Assets/Screenshots` still to clear out |
| KI-005 | Android Build Support not installed | High (for M5) | fixed 2026-11-27 | Installed via Unity Hub |
| KI-006 | Camera has no touch controls | Medium | open | MOB-001 |
| KI-007 | Economy has no failure pressure (always profitable) | Medium | partly fixed | M3a: unhappy members leave (bad space / greedy prices). Still no wages; M4 |
| KI-008 | Upgrade-level visuals all visible in edit mode (only applied in Play Mode) | Low | by design | Add editor preview tool if needed |
| KI-009 | No in-game "New game"/slot menu; Play Mode always resumes the `main` save | Low | open | Dev reset via GameBootstrap context menu; real menu with UI-003 |
| KI-010 | Saves written on main thread each day (small file, measured ~0.3 KB) — cost on device not measured | Low | open | Profile in M5 |
| KI-011 | Equipment and starter court only appear in Play Mode (spawned from the layout) | Low | open | BUILD-006 editor preview |
| KI-012 | Build mode is mouse/keyboard only (no touch drag/rotate) | Medium | open | BUILD-005 with MOB-001 |
| KI-013 | (partly fixed: prefab parts merged per material 2026-11-27) Primitive-built equipment: a full court (table ≈ 40 renderers + 16 separators × 4) ≈ 100 renderers; a 4-court hall ≈ 400+ — draw-call risk on mobile (estimated, not measured) | Medium | open | Merged Blender meshes (ART-002) + GPU instancing for separators; measure in M5 |
| KI-014 | NavMeshObstacles (carve) are on tables/benches/baskets but there is no NavMeshSurface yet | Low | fixed 2026-11-27 | Runtime-baked shell NavMesh (DR-014) |
| KI-015 | Benches and ball baskets have no gameplay effect | Low | fixed 2026-11-27 | Comfort score (M3a) |
| KI-016 | Hall-panel click (outside build mode) still uses first physics hit; walls count as "hall" so it works, but items behind walls aren't distinguished | Low | open | Layer-based selection (see KI-003) |
| KI-017 | Recompiling scripts while in Play Mode wipes the runtime simulation (NullReferenceExceptions every frame until Play is restarted) | Low | open | Editor-only. Happened again 2026-11-27 (M3a edits during the user's Play session; save was intact). Set Preferences → General → Script Changes While Playing = "Recompile After Finished Playing" |
| KI-019 | Zone plates / ghosts are translucent over a red floor: early colours read wrong (green → olive, yellow → orange) | Low | fixed 2026-11-27 | Stronger, more opaque tier materials; recheck on device (M5) |
| KI-020 | A maxed hall at 1.5× the fair fee stays at ~63 happiness and full: +50 % income (measured in editor on the user's save) | Low | open | Intended "premium club" reward for now; review in balance pass HAP-004 |
| KI-021 | Visitors only use capacity not taken by members; a full club gets none | Low | open | By design for now; revisit with M3b table occupancy (time slots) |
| KI-022 | Build-mode ghost tier + downgrade preview recomputed every frame (≈ tables × items × 3 rect tests) | Low | open | Estimated negligible (≈ 1–2 k rect tests for 80 items); measure in M5 |
| KI-023 | ~250 draw calls with only the starter court on the phone (measured) — full hall 1,139 | High (mobile) | fixed 2026-11-27 | Prefabs merged per material: full hall 336 draws, 59.9 fps at a 60 cap (measured) | Merge equipment meshes (ART-002), GPU instancing / SRP Batcher check for separators, static-batch the shell; measure again (MOB-003) |
| KI-024 | Phone: zone plate of the starter table renders as a partial green triangle (depth fighting with the floor on Vulkan, visible in a device screenshot) | Low | fix applied 2026-11-27 (plates raised to 2 cm), verify on device | Raise plates (≈ 2 cm) or draw them as a decal/unlit overlay |
| KI-025 | Phone runs at Unity's default 30 fps cap; real headroom unknown | Low | answered 2026-11-27 | Full hall holds 60 fps (GPU 13.3 ms); toggle stays 30 by default for battery | Expose a 30/60 fps setting (MOB-002) and re-measure |
| KI-026 | Phone: camera and build mode need touch input (mouse/keyboard only); UI buttons work by tapping | High (mobile) | fixed 2026-11-27 | Touch camera + touch placing/editing (needs user device verification) |
| KI-027 | Unity was killed by systemd-oomd during an IL2CPP Android build when started from VS Code (same process group); 13 GB RAM is tight for Unity + IL2CPP + VS Code | Medium | open | Start Unity from Unity Hub / a terminal; close browsers before builds; consider IL2CPP "Faster (smaller) builds" for dev APKs |
| KI-028 | Club / Training / Competition tables share one model, so their shop pictures look identical | Low | open | Distinct models or a tier badge on the icon (ART-002) |
| KI-029 | People are capsule placeholders; no walk/play animation clips (bob + bat swing only); stand in place at tables | Low | open | MPFB characters + animations in M6 (CHAR-001, ANIM-001) |
| KI-030 | A table inside a fully enclosed court (no gap in the separators) is never used by people | Low | open | By design (unreachable); consider a hint in Edit hall |
| KI-031 | Long-run behaviour (stuck agents over 20+ min, many layout edits while people walk) not yet tested; a 120–180 s give-up guard exists | Medium | partly checked 2026-11-28 | 20-min device session: no errors, no thermal throttling; visual stuck check pending user feedback | Soak test in M4 / on device |
| KI-032 | M4 had to be built while the Unity drive was unmounted; first Unity compile failed (CS1061: `SetEffects` internal, invisible to the test assembly) | — | fixed 2026-11-29 | Made public; 100/100 EditMode tests in Unity; Play Mode verified |
| KI-036 | MCP screenshots during Play Mode occasionally log "PlayerLoop internal function has been called recursively" and once captured a frame without UI | Low | open (tooling) | Editor-side, from the capture tool; retake the screenshot |
| KI-033 | Coaches and squad players are numbers only: not shown in the hall | Low | fixed 2026-11-29 | STAFF-002: squad sessions + coach figures |
| KI-034 | Late-game economy too generous | Medium | mitigated 2026-11-29 | ECO-001 (DR-016): maintenance + market-rate contracts. A maxed hall still nets ~$900–1,100/day; tighten hall upkeep if playtests say so |
| KI-035 | Squad players never age (wages now renegotiate every 90 days) | Low | open | PLAYER-002 |
| KI-037 | Worn equipment looks new (condition only shown as numbers) | Low | open | ART-003 |
| KI-038 | Up to 32 people in the hall now (24 members/visitors + 8 staff); phone fps only measured with ~14 | Medium | open | Measure on the SM-A376B; lower MaxStaffShown or use Low quality if needed |
| KI-039 | Unity's save-on-quit can land after a script restores the save file (seen in testing): restore only after Play Mode has fully stopped | Low | open (test process) | Wait a few seconds after stop, then verify the restored file |
| KI-040 | Agents off the NavMesh after equipment was placed on them logged "Resume can only be called on an active agent…" | Low | fixed 2026-11-29 | `Person.EnsureOnNavMesh` |
| KI-041 | Pooled figures could be read through a previous pair (wrong mood reason; stuck guard could despawn a reused figure) | Medium | fixed 2026-11-29 | `Person.Owner` |
| KI-042 | Recompiling while the user is in Play Mode reloads scripts under the running game (NullReferenceExceptions) | Low | open (process) | Claude checks editor state before compiling; user may set Preferences → Script Changes While Playing → Recompile After Finished Playing |
| KI-043 | Builder overwrote existing mesh assets with CopySerialized: saved data changed but the editor's GPU copy stayed stale (new table models drew the old procedural shapes) | Medium | fixed 2026-11-29 | MergeByMaterial rebuilds the mesh in place via the Mesh API + UploadMeshData |
| KI-044 | Blender part meshes are open shells (lines cut out of the top): recalculating normals flipped the top inward | Low | fixed 2026-11-29 | build_tables.py keeps primitive normals (no recalc) |
| KI-018 | Separator line preview counts affordability in order; segments blocked mid-line are skipped silently except for the "(n blocked)" toast | Low | open | Polish in UI-003 |
