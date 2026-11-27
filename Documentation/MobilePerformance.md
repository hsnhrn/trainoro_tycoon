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

## Optimisation pass 2026-11-27 (measured, Samsung SM-A376B, user's full day-870 hall: 6 tables, ~64 separators, furniture)
| Step | Cap | FPS | GPU ms | CPU main / render ms | Draw calls | Shadow casters | Unity MB |
|---|---|---|---|---|---|---|---|
| Before (34-part tables, 43-part baskets) | 30 (launch option not applied) | 30.0 | 19.3* | 11.2 / 3.6 | 1,139 | 518 | 134 |
| Merged prefab meshes per material, separators cast no shadows, mobile HDR off, shadow distance 25 m | 30 | 30.0 | 20–22* | 9.9 / 2.3 | 336 | 78 | 136 |
| Same build, 60 fps target | 60 | **59.9** | **13.3** | 6.9 / – | 336 | – | – |
\* GPU time at the 30 fps cap is inflated by the phone lowering GPU clocks; not comparable with the 60 fps row. A pre-merge 60 fps run was not measured.

| + people (M3b), ~14 in the hall | 60 | **59.9** | **13.2** | 7.2 / 1.9 | ~385 | 78 | 137 |

**20-minute soak (2026-11-28, measured, user playing by hand, 30 fps setting):** 30.0 fps every minute (worst frame 34–44 ms), battery 28.0 → 31.8 °C peak, Android thermal status 0 (none) throughout, Unity memory 141 → 163 MB (step at ~min 4, then flat), 0 errors. Draw calls 105–194 (smaller hall on the phone save).

Cost experiments at 60 fps (same build, `-exp` options): no point/spot lights −1.5 ms GPU; no shadows −0.3 ms GPU / −0.8 ms CPU / −51 draws; no glass ±0; render scale 0.6 −1.6 ms GPU; all off 8.9 ms GPU. Kept everything on (≈3 ms GPU headroom). Runs were ~40 s each — sustained/thermal behaviour over 20 min not yet measured.

## How to measure (dev builds)
`Trainoro → DevStats` is created automatically in development builds on a device and logs every 5 s:
`adb logcat -s Unity | grep DevStats` → fps, worst frame, CPU main/render + GPU ms, draw calls, batches, SetPass, shadow casters, used/GC memory. Options file `/sdcard/Android/data/com.trainoro.ttctycoon/files/devstats_args.txt` (e.g. `-targetFps 60 -exp noShadows`; command-line extras did not reach the player). Script used: push save + options, launch, read 40 s of DevStats. Memory: `adb shell dumpsys meminfo com.trainoro.ttctycoon`.
Build: switch to Android, Development Build, output `Builds/Android/` (git-ignored), `adb install -r`.

## Current scene notes (editor only, not device)
Prototype hall: ~700 primitive objects (static batching flag), 9 realtime lights (4 shadowed spots + sun + fill), see-through walls. Expected to need: baked lighting, merged meshes, fewer realtime lights for mobile.

## Measurements
| Date | Device | Build | Scene / scenario | FPS avg/min | CPU ms | GPU ms | Memory | Notes |
|---|---|---|---|---|---|---|---|---|
| 2026-11-27 | Samsung SM-A376B (Xclipse 530 GPU, Vulkan, 8 cores, 5.4 GB RAM, Android 17, 2340×1080) | Dev APK, IL2CPP ARM64, Mobile quality, 44 MB | New game: starter court (1 table + 16 separators), build mode open, 1× speed | **30.0 / ~24** (worst frame 34–42 ms) | — | — | Unity used 131 MB, GC 6 MB; PSS 307 MB (Graphics 97 MB) | **Measured** via `DevStats` logcat lines + `dumpsys meminfo`. 30 fps = Unity's Android default cap (targetFrameRate −1), so headroom is unknown. Draw calls 247–267, batches 241–261, SetPass 12 — already at the mid-tier budget with only the starter court. Start: first launch ~24 s (one-time il2cpp extraction + shader compile), relaunch 5.7 s to scene + one ~2 s hitch (shader warm-up) |
