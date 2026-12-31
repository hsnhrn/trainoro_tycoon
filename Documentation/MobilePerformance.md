# Mobile Performance
_Last updated: 2026-12-31_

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
| + hall kit (walls only, merged), sportswear, 7 bodies / 28 role atlases (2026-11-30 17:54, user's phone save, 60 fps setting, ~35 s) | 60 | **59.9** (worst 17 ms) | **12.8–13.1** | 8.0–9.0 / 1.1–1.2 | 211–217 | 52 | **195–196** (PSS 460 MB, Graphics 153 MB) |
| + M6 art at 60 fps (2026-11-30, same session) | 60 | **59.9** | **13.8–13.9** | 8.4–8.7 / 1.5–1.6 | 261–266 | 79 | 209 |
| + entrance annex (ART-003, 7.2 k tris, 14 meshes) + people walking in through it (2026-12-01 09:46, user's phone session, 60 fps setting, ~45 s, 9 samples) | 60 | **59.9** (worst 17–18 ms) | **12.5–13.9** | 6.9–8.4 / 1.0–1.7 | 230–281 (42 in one zoomed-in sample) | 41–64 | **216–217** (PSS 462 MB, Graphics 154 MB) |
| + changing-room stops with own locker / shoe-tying clips (ANIM-001) (2026-12-01 10:33, user's phone session, 60 fps setting, ~45 s, 9 samples) | 60 | **59.9** (worst 17–18 ms) | **13.2–14.2** | 5.7–8.1 / 1.1–1.6 | 125–226 (camera views varied) | 47–64 | **215–216** (PSS 438 MB, Graphics 148 MB) |
| + M6 art: 6 skinned characters (CHAR-002, 9–9.2 k tris each), 24 role atlases, Blender equipment (2026-11-30, user's hall, 30 fps setting) | 30 | **30.0** (worst 36–37 ms) | 22.4–23.1* | 11.3–12.0 / 1.8–1.9 | 266–268 | 83 | **206–207** (PSS 454 MB, Graphics 146 MB) |

M6 reading (measured via `DevStats` logcat, `dumpsys meminfo`, SurfaceFlinger frame timestamps: 30.0 fps, median frame 33.4 ms, p95 42 ms; skin 33 °C, thermal status 0). Unity memory is **+45–70 MB** over the capsule builds (137–163 MB), in line with the role-atlas estimate. **60 fps (same session, measured):** 59.9 fps steady (worst frame 17–18 ms; SurfaceFlinger median 16.7 ms), GPU 13.8–13.9 ms, CPU main 8.4–8.7 / render 1.5–1.6 ms, draw calls 261–266, Unity 209 MB, skin 33 °C, thermal status 0. Compared with the capsule build (13.2 ms GPU, 7.2 ms CPU): skinned characters cost about **+0.7 ms GPU, +1.4 ms CPU**. GPU headroom at 60 fps is about 2.8 ms. Short run (~20 s); a 20-min soak at 60 fps is still to do (M6 step 9).

**20-minute soak (2026-11-28, measured, user playing by hand, 30 fps setting):** 30.0 fps every minute (worst frame 34–44 ms), battery 28.0 → 31.8 °C peak, Android thermal status 0 (none) throughout, Unity memory 141 → 163 MB (step at ~min 4, then flat), 0 errors. Draw calls 105–194 (smaller hall on the phone save).

Cost experiments at 60 fps (same build, `-exp` options): no point/spot lights −1.5 ms GPU; no shadows −0.3 ms GPU / −0.8 ms CPU / −51 draws; no glass ±0; render scale 0.6 −1.6 ms GPU; all off 8.9 ms GPU. Kept everything on (≈3 ms GPU headroom). Runs were ~40 s each — sustained/thermal behaviour over 20 min not yet measured.

## How to measure (dev builds)
Since TEST-001 the start screen of a dev build has TEST CLUB (own save): the quickest way to a late-game hall or any arena.
`Trainoro → DevStats` is created automatically in development builds on a device and logs every 5 s:
`-exp census` in the options file logs once what draws and what uses memory (`DevCensus`). **Trainoro → Build Phone Dev APK** makes the measured build; `PhoneBuild.PlainApk` (headless) the normal one, without development tools.
`adb logcat -s Unity | grep DevStats` → fps, worst frame, CPU main/render + GPU ms, draw calls, batches, SetPass, shadow casters, used/GC memory. Options file `/sdcard/Android/data/com.trainoro.ttctycoon/files/devstats_args.txt` (e.g. `-targetFps 60 -exp noShadows`; command-line extras did not reach the player). Script used: push save + options, launch, read 40 s of DevStats. Memory: `adb shell dumpsys meminfo com.trainoro.ttctycoon`.
Build: switch to Android, Development Build, output `Builds/Android/` (git-ignored), `adb install -r`.

## Current scene notes (editor only, not device)
Prototype hall: ~700 primitive objects (static batching flag), 9 realtime lights (4 shadowed spots + sun + fill), see-through walls. Expected to need: baked lighting, merged meshes, fewer realtime lights for mobile.

## Measurements
**PC, 2026-12-27 (PERF-001, editor, pictures + models of the project only, copy of the user's club):** start 122 MB. After visiting six other buildings in a row 225 MB before, 150 MB after the change; back home 217 → 127 MB. Half-size pictures: 83 → 70 MB in the editor, which keeps an extra copy; the phone should save more (estimated 30 MB).

**Phone, 2026-12-27 (PERF-001, SM-A376B, release builds before (KI-178) and after, copy of the user's club, five clubs visited in a row, one run each, `dumpsys meminfo`).** *Measured*, PSS / Graphics in MB:

| Stop | Before | After |
|---|---|---|
| Home, start | 528 / 189 | 534 / 188 |
| Central Warehouse | 610 / 218 | 619 / 218 |
| Village Hall | 605 / 211 | 606 / 205 |
| Silverbrook | 637 / 236 | 630 / 224 |
| Crown Bay | 677 / 247 | 655 / 229 |
| Kingsmead | 653 / 248 | 645 / 223 |
| Home again | 645 / 240 | 627 / 206 |

Graphics memory back home is 34 MB lower. The total is only 18 MB lower and still about 90 MB above the start; the total also differs between runs (Warehouse, same build: 581 to 623 MB), so its gain is not certain. Half-size pictures and the Low setting: see the next check.

**Where the rest goes (same day, SM-A376B).** *Measured*:
- Release build, only staying at home: 529 → 548 MB in the first minute (people arrive), then flat.
- Release build, the same club (Central Warehouse) visited five times: home 535 → 570, 574, 573, 574, 574 MB. It levels off, so no leak that grows with every visit.
- Dev build census (`devstats_census.txt`), home before and after Warehouse, Silverbrook and Crown Bay: Unity memory in use 196 → 201 MB, but reserved 321 → 377 MB. So about 56 MB is memory Unity keeps after loading a big building, mostly empty. Script memory 19 → 29 MB, graphics 141 → 156 MB. Of the pictures, ten shirt pattern masks (`KitPatterns`, 9.4 MB) stay loaded once visitors' shirts have used them.

**Graphics settings (dev build, one run each, 60 fps cap, `-exp high|low|medium`).** *Measured*; Graphics from `dumpsys`, used = Unity's own count:

| Setting | Place | Graphics MB | Used MB | fps | GPU ms | Draws | Shadow casters |
|---|---|---|---|---|---|---|---|
| High | home / Crown Bay | 189 / 231 | 357 / 411 | 59.9 / 59.9 | 12.2 / 12.9 | 190 / 226 | 50 / 80 |
| Medium | home / Crown Bay | 185 / 225 | 351 / 405 | 59.9 / 59.9 | 12.1 / 13.8 | 179 / 197 | 35 / 46 |
| Low | home / Crown Bay | 156 / 189 | 320 / 365 | 59.9 / 59.9 | 11.8 / 11.9 | 142 / 162 | 0 / 0 |

Low saves 33 to 42 MB of graphics memory; whole app 589 → 573 MB at home and 663 → 650 MB in Crown Bay (varies between runs). Medium saves only 4 to 6 MB here, because this phone (5,398 MB reported) keeps full-size pictures on Medium; a phone below 4,500 MB gets half size there too (not measured). GPU times hardly differ under the 60 fps cap, where the phone may lower its clock. Not tried on a 3 or 4 GB phone.

| Date | Device | Build | Scene / scenario | FPS avg/min | CPU ms | GPU ms | Memory | Notes |
|---|---|---|---|---|---|---|---|---|
| 2026-12-26 | Samsung SM-A376B | Dev APK (ECO-006 + QA fixes), IL2CPP ARM64 | **Crown Bay, 19-min soak**, test save, default view, `-targetFps 60`, 1× speed, on USB | **59.9 median**; 1 of 230 samples below 58 (start left out) | 10.2 | 12.8 median (max 15.4) | Unity used 404–437 MB; PSS 663–700 MB | **Measured.** Draw calls 290 median (max 410). 4 hitches over 50 ms in 19 min; the hitch at every day change is gone. Battery 22.8 → 28.1 °C, skin 34.9 °C at the end, thermal status 0. No exceptions |
| 2026-12-25 | Samsung SM-A376B | Dev APK with KI-142 and KI-127 fixes (126 MB), IL2CPP ARM64; normal build 91 MB | Crown Bay, same test save and view, about 1-min runs, 1× speed | 59.9 median | render 1.7 | ~15 | Unity used ~395 MB (was 449), meshes 61 MB, textures 85 MB; PSS 0.72 GB (dev), 0.68 GB (normal build) | **Measured.** Draw calls ~380 with a full hall (was ~650), shadow casters ~82 (was 234). Day change ~5 ms (was ~113). Temperature not measured again |
| 2026-12-25 | Samsung SM-A376B | Dev APK (REGION-001 + KI-141, uncommitted), IL2CPP ARM64, **105 MB** (all 12 scenes with the club buildings now included; was 79 MB) | **Crown Bay, 10-min soak**, test save (12 tables, about 50 people walking or playing, 3 robots), default view, hall panel open, `-targetFps 60`, 1× speed, USB charging | **59.9 median / 45.6 lowest 5 s sample**; 78 of 121 samples ≥ 59 | main 11.1, render 1.9 | 14.6 (max 17.0) | Unity used 391–456 MB, GC 20–33 MB; PSS 694–745 MB (Graphics 250 MB) | **Measured.** Draw calls 521–667 (median 626), SetPass 36. **A hitch of 110–330 ms every 15 s** (= every day change, KI-142). Skin 30.8 → 38.1 °C and still rising slowly at the end, thermal status 0 throughout; battery 23.9 → 26.9 °C. 0 errors. A table was selected by a touch between minutes 3 and 6. Grand Masters, rooms and other views not measured |
| 2026-12-25 | Samsung SM-A376B | Dev APK (commit a9e5adc + staff fixes not yet in it), IL2CPP ARM64, **79 MB**, clean build cache | **(a)** phone's own save and **(b)** the user's PC save (staff room, 3 cafés, physio, 5 staff), 60 fps setting, 1× speed. (b) includes a **10-min soak** while the user played on the phone | (a) 59.9 (game still on the title screen: hall frozen). (b) soak: **59.9 median**, 7/121 samples below 58 (min 54.4); 14 hitches over 50 ms, worst **417 ms**, in two bursts (about min 1.5 and min 4.5–5.5, while the phone was in use) | main **10.3** median (9.0–11.9), render 1.7–2.0 | **13.3** median (11.5–14.0) | Unity used **378 → 410 MB**, flat from about min 5 (was 191–216 MB on 2026-12-02); PSS ~600 MB, Graphics ~192 MB | **Measured.** Draw calls **395 median (218–475)**; 541 on the phone's own save view (was 285 median on 2026-12-02; mid-tier budget 250). Shadow casters 116–128, SetPass 35–43. Thermal status 0 all 10 min; battery 23.0 → 25.3 °C (charging over USB). **0 errors.** Build user assets only 85 MB (textures 49 MB), so the extra memory is runtime-built (rooms, walls, NavMesh, character atlases): not yet profiled. Not measured: a match day, 4× speed, a site hall |
| 2026-11-27 | Samsung SM-A376B (Xclipse 530 GPU, Vulkan, 8 cores, 5.4 GB RAM, Android 17, 2340×1080) | Dev APK, IL2CPP ARM64, Mobile quality, 44 MB | New game: starter court (1 table + 16 separators), build mode open, 1× speed | **30.0 / ~24** (worst frame 34–42 ms) | — | — | Unity used 131 MB, GC 6 MB; PSS 307 MB (Graphics 97 MB) | **Measured** via `DevStats` logcat lines + `dumpsys meminfo`. 30 fps = Unity's Android default cap (targetFrameRate −1), so headroom is unknown. Draw calls 247–267, batches 241–261, SetPass 12 — already at the mid-tier budget with only the starter court. Start: first launch ~24 s (one-time il2cpp extraction + shader compile), relaunch 5.7 s to scene + one ~2 s hitch (shader warm-up) |
| 2026-12-01 | Samsung SM-A376B | Dev APK (coach fixes, foyer queue, `Trainoro/Character` shader, KI-052, CHAR-005 outfits) | User's save, normal play, 1× speed, ~45 s | **59.8–59.9** (worst frame 17–25 ms) | main 9.0–9.1, render 1.6–1.8 | 13.9–14.3 | Unity used 213–214 MB, GC 9 MB; PSS 453 MB (Graphics 142 MB) | **Measured.** Draw calls 293–302 (members now body + outfit = 2 draws each), SetPass 14–21, 64 shadow casters. 0 errors, thermal 0 (AP 43.4 °C). |
| 2026-12-02 | Samsung SM-A376B | Dev APK, IL2CPP ARM64, **59.8 MB** (M6: baked lighting DR-030, audio + music DR-029, CHAR-005) | **M6 baseline: 20-min soak**, the phone's own save, 1× speed, nobody touching the phone (stay-awake on USB), `-targetFps 60`, charging over USB | **59.9 median**; 239/240 five-second samples ≥ 59.2 (the 1st sample is the 2.2 s start-up); 4 hitches of 42–50 ms in 20 min | main 9.0 (6.1–15.0), render 1.6 | **11.9 median (10.9–13.6)** | Unity 191 → 206 MB (flat from ~min 10), GC 9–12 MB; PSS 452 → 416 MB (Android swapped out ~130 MB) | **Measured** (DevStats every 5 s + `dumpsys` every minute). Draw calls 126–325 (median 285), SetPass 14–27, shadow casters 19–68. Thermal status 0 throughout; battery 24.4 → 27.1 °C (charging adds heat); SKIN sensor read 33.2 °C every minute (probably not updating). **0 errors.** Baked lighting vs 2026-12-01 (realtime spots): GPU −2.2 ms (13.9–14.3 → ~11.9), Unity memory −8 to −16 MB at the start. |

**SITE-001 sports centre (2026-12-03, editor only, *measured in the editor*, not on the phone):** Game view, High tier, the user's save. The surroundings add **+15** draw calls in the normal play view (374 vs 359) and **+58** while looking into the badminton wing (403 vs 345; 4 players, 2 moving cars, shuttles). Medium shows 1 court and 1 moving car, Low none. Phone numbers are *estimated* until the next device run. After the ART-005 models (same day, editor): **+18** play view (388 vs 370), **+61** badminton view (407 vs 346); about +30 k triangles in the play-view frame.

**APK size note (2026-12-02):** the dev APK grew 59.8 → **75.0 MB** with TextMeshPro (DR-031). User assets only +1.4 MB (font atlas 1.0 MB + font file 0.3 MB); the rest is IL2CPP code (`libil2cpp.so` 68.6 MB uncompressed / 18.9 MB in the APK) in a **development build without managed stripping**. Release-size check (managed stripping Medium/High, release build, AAB) is still to do before the beta (ReleaseChecklist).

## Better graphics (GFX-001, 2026-12-29, measured, SM-A376B, 60 fps setting, test club in Crown Bay, hall panel open)
One run of 10 to 15 s each. Dev builds use more memory than release builds.

| Build | FPS | GPU ms | Graphics / total MB |
|---|---|---|---|
| Release before GFX-001: Crown Bay / small hall | 59.9 / 59.9 | - | 255 / 677 and 205 / 561 |
| Dev, first version, everything on | 53-55 | 18.6-18.9 | 352 / 885 |
| - without edge smoothing (4x) | 59.9 | 13.3-13.5 | 279 / 807 |
| - without post-processing | 59.8 | 15.1-15.8 | 341 / 873 |
| - without bloom | 56.6 | 17.3-17.8 | 350 / 878 |
| - without HDR | 54.9 | 17.8-18.3 | 344 / 867 |
| - without contact shadows | 59.4 | 15.6-16.3 | 342 / 868 |
| - without sun shadows | 60.0 | 14.8-15.3 | 344 / 868 |
| Dev, first version, small hall | 60.0 | 13.0-13.5 | 296 / 760 |
| Dev, 2x smoothing, narrower patches: two runs | 59.5 / 59.9 | 15.4 / 14.1-14.6 | 319 / 821 |
| - without bloom | 59.8 | 15.4-16.0 | 327 / 851 |
| - without contact shadows | 59.9 | 14.0-14.5 | - |
| - walking | 59.9 | 13.2-13.4 | 313 / 846 |

**Heat, 2x smoothing, dev build:** started warm after two hours of tests on USB (surface 38.6 °C, battery 29.9 °C). In the 4.5 min until the screen switched off: median **56.1 fps** (lowest 50.3), GPU 17.7 ms; surface up to 41.8 °C, thermal status 2. The 2026-12-26 soak held 59.9 fps but stayed much cooler (34.9 °C at the end), so the two do not compare directly; the old version was never measured warm. Automatic sharpness (DR-118) was added after this.
**Release builds one after the other, same Crown Bay save and view, on USB, 24 s samples (2026-12-29, measured):**

| Run | Surface °C | FPS | Graphics / total MB |
|---|---|---|---|
| Old, 6 min, cool start | 30.8 → 36.1 | 59.7-59.9 | 260 / 650 |
| New, 6.5 min, straight after | 36.3 → 40.2 | 57.2-59.9, median 59.75 | 305 / 713 |
| Old again, 2 min | 39.8 → 40.3 | 59.3-59.9 | 260 / 631 |

Automatic sharpness stepped 0.80 → 0.75 → 0.70 within a minute and to its lowest, 0.65, after about 3.5 min; from then on 59.7-59.9 except one sample of 57.2. Screenshot at 0.65: hardly different. The old version needs no such help at 40 °C. How much hotter the new version makes the phone was not separated from USB charging and the warm start.
New release, warm phone, no sharpness step: small hall 59.9 (270 / 641 MB; before 205 / 561), walking there 59.8, walking in Crown Bay 59.9.

**Cost of single effects on the warm phone (40-41 °C, dev build, fixed sharpness, 15-20 s each).** GPU rises about 1 ms per run while people come in. Everything on 14.0-15.5 ms; without sun shadows 12.8-13.5; without edge smoothing 12.9-13.2; without extra lights 13.2-13.6; scale 0.7 13.3-13.6; without post-processing 13.3-14.2. Hard shadows, no relief, no reflection picture, no HDR: no saving.

## Futuristic look, first hall (CITY-001 step 1, 2026-12-29, measured, SM-A376B, 60 fps setting, dev builds, about 26 s each, cool phone: battery 24-26 °C)
| Run | FPS | GPU ms | CPU main ms | Draw calls | Graphics / total MB |
|---|---|---|---|---|---|
| Small hall, before | 59.4-59.9 | 13.2-13.8 | 9.7-9.9 | 218-235 | 273 / 746 |
| Small hall, new | 59.9 | 13.0-14.2 | 9.5-10.4 | 227-247 | 275 / 782 |
| Crown Bay, before | 59.8-59.9 | 12.9-13.8 | 10.1-11.1 | 306-364 | 328 / 848 |
| Crown Bay, new | 59.9 | 12.8-14.9 | 10.1-11.9 | 317-374 | 313 / 852 |
| First hall with rooms on all sides and sponsors, new | 59.9 | 13.1-14.2 | 10.6-11.0 | 432-468 | 297 / 806 |
| The same, zoomed out, new | 59.9, once 57.6 | 12.8-13.0 | 11.1-11.7 | 491-503 | - |

The 57.6 is one pause of 0.2 s when a new day began; not compared with the old version. Release download 107.0 MB (before 105.5). Not measured: a long run on a warm phone.

## Futuristic look, furniture and rooms (CITY-001 step 2, 2026-12-29, measured, SM-A376B, 60 fps setting, dev builds, about 26 s each, battery 25-27 °C)
| Run | FPS | GPU ms | CPU main ms | Draw calls | Graphics / total MB |
|---|---|---|---|---|---|
| Small hall, step 1 | 59.3-59.9 | 13.3-13.5 | 8.5-9.8 | 226-242 | 274 / 721 |
| Small hall, step 2 | 59.9 | 13.1-13.4 | 9.1-9.7 | 209-221 | 273 / 733 |
| Crown Bay, step 1 | 59.9 | 12.9-14.3 | 10.0-11.3 | 307-370 | 333 / 868 |
| Crown Bay, step 2 | 59.9 | 13.0-13.7 | 10.0-11.1 | 278-341 | 322 / 829 |
| Crown Bay with full rooms and sponsors, step 1 | 59.7-59.9 | 13.9-16.1 | 10.5-13.5 | 352-399 | 334 / 869 |
| The same, step 2 | 59.5-59.9 | 13.6-15.6 | 10.6-12.8 | 326-369 | 319 / 830 |
| First hall with full rooms, step 1 | 59.9 | 13.0-14.0 | 10.2-10.7 | 441-471 | 304 / 773 |
| The same, step 2 | 59.9 | 13.4-13.9 | 10.5-10.7 | 417-446 | 289 / 751 |

Fewer draw calls because the furniture shares one material. The new version ran second, on a phone 1 °C warmer. Release download 105.9 MB (step 1 107.0, before CITY-001 105.5). Not measured: a long run on a warm phone, the camera close to a full room.

## Futuristic look, village and town (CITY-001 step 3, first part, 2026-12-29, measured, SM-A376B, 60 fps setting, dev builds, battery 24-26 °C)
Busy test halls (57 members, 6 tables; small hall 2 tables), three views each: normal, zoomed out, zoomed out and turned; 16-26 s per view. Old = step 2, new = step 3.
| Hall | FPS old / new | GPU ms old / new | CPU main ms old / new | Draw calls old / new | Graphics MB old / new |
|---|---|---|---|---|---|
| Town, larger | 59.8-59.9 / 59.4-59.9 | 13.6-14.1 / 13.2-14.0 | 8.4-10.2 / 9.4-10.5 | 271-287 / 246-277 | 283 / 282 |
| Town, small | 59.3-59.9 / 59.2-59.9 | 13.5-14.2 / 13.0-13.7 | 9.3-9.8 / 9.0-9.8 | 162-189 / 140-172 | 286 / 284 |
| Village, larger | 59.1-59.9 / 59.2-59.9 | 13.0-13.4 / 13.0-13.8 | 9.2-10.1 / 9.6-10.3 | 229-251 / 227-249 | 286 / 284 |

Values below 59.8 are single pauses of up to 0.08 s, in both versions. More triangles, but no slower: one material for whole buildings. Release download 105.0 MB (step 2: 105.9). Not measured: village small hall, walk mode, a long run on a warm phone.

## Futuristic look, suburb, campus and city (CITY-001 step 3, second part, 2026-12-30, measured, SM-A376B, 60 fps setting, dev builds, battery 24-27 °C)
Busy test halls (57 members, 6 tables), three views each: normal, zoomed out, zoomed out and turned. Old = build with the old look of these places, new = step 3 complete. The new version ran second, on a warmer phone. The medium halls were measured in the new version only.
| Hall | FPS old / new | GPU ms old / new | CPU main ms old / new | Draw calls old / new | Graphics MB old / new |
|---|---|---|---|---|---|
| Suburb, large | 59.3-59.9 / 59.7-59.9 | 13.3-14.1 / 13.0-14.0 | 9.6-10.0 / 9.5-10.0 | 206-270 / 198-259 | 283 / 286 |
| Campus, large | 59.3-59.9 / 59.3-59.9 | 12.6-13.5 / 12.8-14.0 | 9.2-10.1 / 9.2-10.3 | 200-265 / 197-259 | 278 / 278 |
| City, large | 59.4-59.9 / 59.3-59.9 | 12.8-13.8 / 12.9-13.5 | 8.7-10.2 / 9.8-10.1 | 202-272 / 200-259 | 288 / 278 |
| Suburb, medium | - / 59.4-59.9, once 56.6 | - / 12.1-14.0 | - / 9.5-11.8 | - / 250-275 | - / 283 |
| Campus, medium | - / 59.4-59.9 | - / 13.1-14.1 | - / 9.3-10.2 | - / 247-267 | - / 284 |
| City, medium | - / 59.3-59.9 | - / 13.1-14.0 | - / 9.1-10.1 | - / 254-268 | - / 279 |

Campus large, zoomed out: about 0.4 ms more GPU time than before, still 60 fps. The 56.6 in the medium suburb hall is one 5 s window with a busy main processor (11.8 ms) and some memory swapping; the GPU was not slower. Release download 102.4 MB (village and town only: 105.0; before CITY-001: 105.5). Not measured: walk mode, a long run on a warm phone, the camera close to full rooms.

## Futuristic look, Crown Bay (CITY-001 step 4, 2026-12-30, measured, SM-A376B, 60 fps setting, dev builds, battery 25 °C)
Crown Bay test club (163-223 members, 12 tables, robots). Old = step 3 build with the old Crown Bay, new = step 4. The new version ran second.
| View | FPS old / new | GPU ms old / new | CPU main ms old / new | Draw calls old / new |
|---|---|---|---|---|
| Normal | 59.9 / 59.4-59.9 | 12.9-14.3 / 13.1-13.6 | 10.2-11.2 / 10.1-11.3 | 286-345 / 269-327 |
| Zoomed out | 59.6-59.9 / 59.3-59.9, once 57.1 | 15.8-16.0 / 15.1 | 12.4-13.2 / 12.8-13.3 | 399-408 / 379-390 |
| Zoomed out, turned | 59.9 / 59.9 | 15.6-15.8 / 14.8-14.9 | 12.2-12.3 / 12.5-12.7 | 377-385 / 368-371 |

The 57.1 is the first 5 s window after zooming out (CPU 16.0 ms, GPU 15.9 ms); it did not come back. Graphics memory 307 / 315 MB, total 828 / 783 MB (new: 59 MB more swapped). Release download 101.7 MB (step 3: 102.4; before CITY-001: 105.5). Not measured: walk mode, a long run on a warm phone, the view straight over the sea, the camera close to full rooms.

## LIFE-001 people and cars outside, Crown Bay (2026-12-31, measured, SM-A376B, 60 fps setting, dev build, USB)
20 minutes of play (00:02-00:23), same club, day, view and speed as the PERF-003 run, a tap every 30 s.

| | PERF-003 | With LIFE-001 |
|---|---|---|
| Surface | 28.8 -> 38.4 °C | 30.3 -> 38.3 °C |
| Processor (AP) at the end | 47.2 °C | 46.8 °C |
| Battery | 22.4 -> 28.5 °C | 23.8 -> 29.3 °C |
| Android heat warning | none | none |
| GPU ms median | 13.0 | 13.0 |
| GPU work (clock x busy), median | 922 MHz | 899 MHz |
| Main thread ms median | 11.2 | 11.1 |
| FPS median | 59.9 | 59.9 |
| PSS | 780-836 MB | 774-819 MB |

One run each; the phone was 1.5 °C warmer at the start. The camera looked into the hall. **Camera on the forecourt**, cars hidden and shown in turn (2 rounds, about 17 s each): 59.8-59.9 fps in all of them, GPU work 661 / 674 MHz with and 669 / 644 MHz without cars: no measurable cost. The people outside can't be switched off, so their share is not known separately. No exceptions. Release download 103.21 -> 103.25 MB.

## What heats the phone in Crown Bay (PERF-003, 2026-12-30, measured, SM-A376B, 60 fps setting, dev build, USB)
Parts switched off one at a time in the running game, about 15 s each. **GPU ms alone misleads: the clock changes with the load**, so clock and busy time are listed (`/sys/kernel/gpu/gpu_clock`, `gpu_busy`; 1300 MHz is the top).

| Off | GPU clock / busy | GPU ms |
|---|---|---|
| nothing | 1300 MHz / 88-92 % | about 15 |
| **people** | **897 MHz / 82 %** | |
| hall | 450 MHz / 52 % | |
| UI | 1300 / 81 % | 13.1 |
| post-processing | 1300 / 84 % | 13.8 |
| sun shadows | 1276 / 82 % | 13.4 |
| edge smoothing | 1030 / 80 % | 12.9 |
| bloom; contact shadows | no saving | |
| 30 instead of 60 fps | 492 MHz / 75 % | |

Sharpness 0.7 (845 MHz) and no HDR (no clear saving) were measured with fewer people in the hall (1000-1045 MHz with everything on). Surface 30.1 -> 37.5 °C during the test. Main thread about 11 ms, spread evenly (drawing 3.4, animation 2.4, scripts 1.5): nothing big to win.

**Change: light meshes for people who are small on the screen (DR-121).** Counted on the PC, same club, 49 people: 421,000 -> 155,000 triangles, 355,000 -> 186,000 vertices. Release download 101.7 -> 103.2 MB.

**Light people off / on in the running game** (4 rounds, warm phone; work = GPU clock x busy time, in MHz):

| Round | Off | On |
|---|---|---|
| 1 | 822 | 790 |
| 2 | 898 | 1039 |
| 3 (fuller hall) | 1201 | 930 |
| 4 (fuller hall) | 1189 | 931 |

About 10 % less on average, 22 % less in the fuller hall; in the emptier one no clear saving. GPU 14.9 -> 13.0 ms at 1300 MHz off and 1150-1190 MHz on (rounds 3-4).

**20 minutes of play again** (22:03-22:23, same club, day and speed as the run below, a tap every 30 s):

| | Before | With light people |
|---|---|---|
| Surface | 28.7 -> 40.3 °C | 28.8 -> **38.4 °C** |
| Processor (AP) at the end | 52.5 °C | 47.2 °C |
| Battery | 24.8 -> 29.5 °C | 22.4 -> 28.5 °C |
| Android heat warning | light, at minute 20 | none |
| Sharpness lowered | one step (0.75) | never |
| GPU ms median | 14.2 | 13.0 |
| FPS median (lowest 5 s) | 59.9 (43.5) | 59.9 (42.5) |

One run each. **Not quite like for like:** the battery was cooler at the start and at 99 % instead of 67 %, so part of the difference can come from there. The surface was still rising slowly at the end. No exceptions; PSS 780-836 MB.

## Futuristic look, Crown Bay, 20 minutes of play (2026-12-30, measured, SM-A376B, 60 fps setting, dev build with the KI-204 fix, USB)
Repeat of the run below; a tap every 30 s closed pictures and kept the screen on; a screenshot every minute shows play each time (day 6994 -> 7013, 1x speed, hall panel open).

| Part | FPS median (lowest 5 s) | GPU ms median (max) | CPU main ms median (max) | Draw calls |
|---|---|---|---|---|
| Play, 19 min | 59.9 (43.5) | 14.3 (17.4) | 11.8 (21.3) | 266-379 |
| Trophy scene and newspaper, 25 s | 59.9 (59.0) | 7.7 (7.8) | 9.3 (9.7) | 58 (before the fix 326-339, GPU 15.1) |

4 of 225 five-second samples of play below 58 fps: two right after the pictures closed (hitch of 284 ms), one at min 18, and 43.5 / 56.0 at 15:02. Battery 24.8 -> 29.5 °C, surface 28.7 -> 40.3 °C and rising faster in the last five minutes (37.1 -> 40.3); **thermal status 1 (light) at minute 20**; automatic sharpness stepped down once, to 0.75, at 15:02. So 20 minutes at Crown Bay are fine, but the end of the reserve is near; what comes after is not measured. Old look 2026-12-26: 34.9 °C after 19 min, start 22.8 °C battery, so not directly comparable. PSS 790-842 MB. No exceptions. From 14:49 to 14:57 the hall needed fewer draw calls (about 285, GPU 12.9); pictures show the same hall, cause not looked into.

## Futuristic look, Crown Bay, 20-minute run (2026-12-30, measured, SM-A376B, 60 fps setting, dev build of step 4, USB)
**Only the first 6 minutes are normal play.** At 14:04 the club won the Grand Masters and the trophy picture stayed open to the end, with the hall still drawn behind it (330 draw calls). The screen also switched off for 25 s at minute 10 (the phone's 10-minute timeout; `KEYCODE_WAKEUP` does not reset it). Next time: a tap every minute, which also closes pictures.

| Part | FPS median (lowest 5 s) | GPU ms | CPU main ms | Draw calls |
|---|---|---|---|---|
| Play, 6 min | 59.9 (53.6) | 14.4 median, 15.6 max | 12.4 median, 16.1 max | 227-377 |
| Trophy picture over the hall, 14 min | 59.9 (52.5) | 15.1 median, 17.8 max | 11.1 median, 16.5 max | 326-339 |

Battery 24.0 -> 29.1 °C, surface 29.4 -> 39.3 °C (still rising slowly), Android thermal status 0 at every minute. PSS 796-868 MB (soak of 2026-12-26, old look: 663-700). No exceptions. Not proven: 20 minutes of normal play.

## Drawing order (PERF-002, 2026-12-27, measured, SM-A376B, Crown Bay test club, 60 fps setting, game frozen at the same moment)
Dev builds, hall view with the hall panel open:

| Build | GPU ms | FPS |
|---|---|---|
| Before UI-018 | 16.8-17.0 | 57.8-58.5 |
| UI-018 menus (part B) | 14.7-14.9 | 59.9 |
| UI-018 complete, two builds | 19.5-19.8 | 50.5-51.2 |
| UI-018 complete without the 14 pictures, which are not even loaded here | 16.7 | 58.8 |
| Order switched live in one session: as built / ground last / ground and building last / both first | 21.1 / 13.8 / **12.9** / 19.5 | 47.4 / 59.8 / 59.8 / 51.0 |

Release builds: before the fix 56.1-57.2 fps, shop open 52.2-52.9; with the fix 59.9 and 59.4-59.5, in the running game 59.9-60.0 and 59.5-59.9; before UI-018 59.9 and 59.5. The fixed version shows somewhat more single uneven frames than the old one (99 % of frames within 25 ms, old 17-24 ms). Interface cost (complete UI-018): about 0.3 ms GPU, open shop about 1.5 ms more. Memory with the shop open: graphics 265 MB, total 687 MB (before UI-018: 259 and 672). A scene, letter or page adds about 1-3 MB of graphics memory and 10-20 MB in total, mostly given back when closed.

**When the frame rate changes after adding assets:** compare dev builds with the game paused at the same moment. `devstats_ui.txt` next to the save (dev builds) takes lines like `hide NAME`, `show NAME`, `hide *` and `order 2 /Landscape/`.

## Battery saving in menus and pauses (PERF-004, 2026-12-31, measured, SM-A376B, dev build, 60 fps setting, the user's club on day 245, on the charger)
Two launches each way, alternating (off, on, off, on); 26 s per value, nobody touching the phone.

| Paused | Saver | fps | Processor cores busy: game / whole phone | GPU ms | Battery current (mean) |
|---|---|---|---|---|---|
| Hall | off | 59.9 | 1.13, 1.22 / 3.06, 2.89 | 13.4 | -110, -162 mA |
| Hall | on | 30.0 | 0.86, 0.88 / 2.20, 2.19 | 21.4* | +132, +32 mA |
| CLUB window | off | 59.9 | 1.20, 1.20 / 2.83, 2.81 | 13.5 | -161, -93 mA |
| CLUB window | on | 30.0 | 0.87, 0.87 / 2.08, 2.13 | 21.4* | -27, +131 mA |

\* The phone lowers the graphics chip's clock at 30 fps; not comparable with 60 fps.

Reading: the game needs about 27 % less processor time, the whole phone about 26 % less. The battery current jumps (5 readings per value, on the charger), but all four runs with the saver were better than all four without: about 200 mA on average. Skin temperature 37.5 °C throughout; the runs were too short to say anything about heat. Not measured: hours of play on battery.

## Coached matches in the arenas (MATCH-006, 2026-12-31, measured, SM-A376B, release build, 60 fps setting, club on day 245)
One run each, on USB power; 20 s of play, light show 3 s. No picture took longer than 34 ms.

| Arena | Pictures | fps | Memory (PSS) | Graphics memory |
|---|---|---|---|---|
| Regional (28 spectators at most) | 1201 in 20 s | 60 | 702 MB | - |
| National (120) | 1200 in 20 s | 60 | 709 MB | 280 MB |
| International (380) | 1200 in 20 s | 60 | 735 MB | 294 MB |
| International, light show | 182 in 3 s | 60 | - | - |

The opening shot was on the screen in the first picture taken 1.5 s after the tap (both new arenas). Battery 23 °C throughout, so nothing is said about heat in long matches. Download 105.0 MB (before the two arenas 103.7).
