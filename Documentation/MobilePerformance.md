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

## How to measure (dev builds)
`Trainoro → DevStats` is created automatically in development builds on a device and logs every 5 s:
`adb logcat -s Unity | grep DevStats` → fps, worst frame, draw calls, batches, SetPass, used/GC memory. Memory: `adb shell dumpsys meminfo com.trainoro.ttctycoon`.
Build: switch to Android, Development Build, output `Builds/Android/` (git-ignored), `adb install -r`.

## Current scene notes (editor only, not device)
Prototype hall: ~700 primitive objects (static batching flag), 9 realtime lights (4 shadowed spots + sun + fill), see-through walls. Expected to need: baked lighting, merged meshes, fewer realtime lights for mobile.

## Measurements
| Date | Device | Build | Scene / scenario | FPS avg/min | CPU ms | GPU ms | Memory | Notes |
|---|---|---|---|---|---|---|---|---|
| 2026-11-27 | Samsung SM-A376B (Xclipse 530 GPU, Vulkan, 8 cores, 5.4 GB RAM, Android 17, 2340×1080) | Dev APK, IL2CPP ARM64, Mobile quality, 44 MB | New game: starter court (1 table + 16 separators), build mode open, 1× speed | **30.0 / ~24** (worst frame 34–42 ms) | — | — | Unity used 131 MB, GC 6 MB; PSS 307 MB (Graphics 97 MB) | **Measured** via `DevStats` logcat lines + `dumpsys meminfo`. 30 fps = Unity's Android default cap (targetFrameRate −1), so headroom is unknown. Draw calls 247–267, batches 241–261, SetPass 12 — already at the mid-tier budget with only the starter court. Start: first launch ~24 s (one-time il2cpp extraction + shader compile), relaunch 5.7 s to scene + one ~2 s hitch (shader warm-up) |
