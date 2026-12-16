# AUD-006: Stroke sounds: push, loop, smash, block, chop, net and edge
Status: Integrated 2026-12-16

## Goal
Players now play different strokes (TECH-002/004): soft pushes, brushing loops, hard smashes, dead blocks, chops, and balls into the net. Every bat contact still plays the same AUD-001 `ball_bat_*` click, so a push sounds like a smash. Real table tennis is very recognisable by ear: a push is a soft short "tock", a loop has a brushing "zzt", a smash cracks, a block is a dead knock. This set gives each stroke family its own contact sound, plus the ball hitting the net and the table edge.

## What the game will play (so you know the context)
- **One contact sound per stroke.** The game picks a random variant of the stroke's sound. `ball_bat_*` (AUD-001) stays for drives, counters, flicks and serves.
- **Then the bounce** `ball_table_*` (AUD-001), about 0.25–0.6 s later.
- **Heard at 2–5 m** (walk mode, third person, also when the manager plays) and at 8–20 m (tycoon camera), with up to 6 tables rallying at once. So the sounds must be short and clean, and the same sound repeated every ~1 s must not get tiring.
- **Net:** when an error ball hits the net (instead of a bounce). **Edge:** rarely, the ball clips the table edge.

## Inputs
- `AGENTS.md` (your rules). No Unity or C# changes.
- Your AUD-001 pipeline in `ArtSource/Audio/` (`scripts/`, `sources/licences.md`), and the AUD-001 `export/ball_bat_01…06.wav`, `ball_table_01…06.wav` as the reference level and character. Reuse the pipeline.
- Allowed sources (same as AUD-001 / AUD-003):
  - **CC0 only:** e.g. Kenney audio packs, or other clearly CC0 libraries you can download without an account;
  - **or your own work:** synthesis (Python with numpy; Blender 5.2.3's bundled Python has numpy), processing with `ffmpeg` (`/usr/bin/ffmpeg`).
- Not allowed: CC-BY or other attribution / non-commercial licences, ripped game audio, AI audio generators, paid packs, any service that needs an account or spends credits.
- Record the source and licence of **every** file.

## Outputs (all under `ArtSource/Audio/`)
- `export/<name>.wav`: the sounds in the table below.
- `scripts/build_stroke_sounds.py` (or an extension of the AUD-001 script): reproducible, headless.
- `sources/licences.md`: one new row per output file.
- `review/` (git-ignored):
  - `AUD-006_all.wav`: every new sound in table order with 0.5 s gaps.
  - `AUD-006_rally_demo.wav`: 20 s, one table at 3 m over AUD-001 `amb_hall_loop`. Each contact is followed by a `ball_table_*` bounce 0.35 s later, about 0.9 s per shot. Sequence:
    - `ball_bat` serve → push → push → loop → block → loop → smash;
    - then `ball_bat` serve → chop → loop → ball_net (point over);
    - then serve → push → edge.
  - `AUD-006_checks.json`: per file: duration, sample rate, channels, peak dBFS, integrated LUFS (ffmpeg `ebur128`), and the level difference to the `ball_bat_*` average.

## Sounds
| Name | Variants | What | Length | Level vs `ball_bat_*` |
|---|---|---|---|---|
| `hit_push_01…04` | 4 | Short backspin push: a soft, short, slightly dull "tock", little high end | 0.04–0.12 s | about −5 dB |
| `hit_loop_01…04` | 4 | Topspin loop: a quick brushing friction "zzt" (rubber gripping the ball) blending into a light contact click | 0.08–0.2 s | about −1 dB |
| `hit_smash_01…04` | 4 | Smash: a hard, sharp, bright crack with a fast attack | 0.05–0.15 s | about +3 dB |
| `hit_block_01…03` | 3 | Block: a dead, damped knock, short, no brush | 0.03–0.1 s | about −3 dB |
| `hit_chop_01…03` | 3 | Chop (far from the table): a slicing brush downward, softer than the loop, with a soft contact | 0.08–0.2 s | about −4 dB |
| `ball_net_01…03` | 3 | Ball into the net: a soft muffled thud plus a short rustle of the net tape / mesh | 0.15–0.4 s | about −6 dB |
| `ball_edge_01…02` | 2 | Ball clipping the table edge: a higher, harder, slightly woody click than `ball_table` | 0.03–0.1 s | about −2 dB vs `ball_table_*` |

## Specs
- **Format:** WAV, 48 kHz, 16-bit, **mono**. Trim silence to ≤ 5 ms before the attack.
- **Loudness:** peak −1 dBFS at most. The variants of one sound within ±2 dB of each other. The level differences as in the table (±1.5 dB), measured against your AUD-001 files.
- **Character:** realistic, dry (no reverb tails; the game adds distance). Variants differ in pitch, length and texture so a run of 5 pushes doesn't sound copied. Not harsh up close: the smash is bright, not piercing. No voices, no music.
- **Naming:** exactly as in the table (lowercase, two-digit variant numbers). Do not change or overwrite any AUD-001…005 file.

## Done when
- [ ] All 23 files exist in `export/` in the specified format, checked by your script in `AUD-006_checks.json`.
- [ ] Levels within the specs (any exception explained).
- [ ] `licences.md` covers every new file; only CC0 or original synthesis.
- [ ] `AUD-006_all.wav` and `AUD-006_rally_demo.wav` rendered. If you can't play audio, describe how you checked the differences between the strokes, clipping and the mix level numerically (e.g. spectral centroid and length per family).
- [ ] Result section filled, Status `Done (Codex), awaiting Claude review`.

## Notes
No Blender needed unless you use its Python for numpy. If you do: one headless process at a time, and make sure it exits. Unity is open and the PC has limited memory.

## Result (Codex fills in)

Built 23 stroke, net and edge clips under `ArtSource/Audio/export/` (226,996 bytes total), plus `scripts/build_stroke_sounds.py`, `review/AUD-006_all.wav`, `review/AUD-006_rally_demo.wav` and `review/AUD-006_checks.json` under `ArtSource/Audio/`. Appended 27 CC0-1.0 provenance rows to `sources/licences.md`.

All 23 exports are mono 48 kHz 16-bit PCM. Peak differences are relative to the AUD-001 bat average (−2.60 dBFS), with the edge relative to the table average (−2.90 dBFS). The centroid is power-weighted. The energy time is measured from the first sample through 90% of the clip's total energy.

| Exports (.wav) | Duration (ms) | Peak (dBFS) | Relative level (dB) | Centroid (Hz) | 90% energy time (ms) |
|---|---:|---:|---:|---:|---:|
| `hit_push_01…04` | 58–85 | −7.95 to −7.31 | −5.35 to −4.71 | 439–534 | 12.0–17.2 |
| `hit_loop_01…04` | 102–148 | −3.95 to −3.31 | −1.35 to −0.71 | 1,992–2,645 | 18.1–22.5 |
| `hit_smash_01…04` | 54–81 | −1.06 to −1.02 | +1.54 to +1.58 | 1,254–1,503 | 9.4–14.0 |
| `hit_block_01…03` | 39–48 | −5.95 to −5.31 | −3.35 to −2.71 | 329–388 | 7.9–8.5 |
| `hit_chop_01…03` | 113–154 | −6.95 to −6.31 | −4.35 to −3.71 | 1,270–1,763 | 33.4–47.3 |
| `ball_net_01…03` | 192–269 | −8.95 to −8.31 | −6.35 to −5.71 | 439–637 | 30.6–50.0 |
| `ball_edge_01…02` | 42–56 | −5.25 to −4.61 | −2.35 to −1.71 (table) | 1,499–1,958 | 9.2–10.5 |

The +3 dB nominal smash target would require +0.40 dBFS. The shipped levels sit within 1.5 dB of target while respecting the −1 dBFS ceiling. The largest within-family peak spread was 0.64 dB and the longest attack delay at −40 dB relative to its clip peak was 0.25 ms. All exports and both reviews had zero clipped samples.

Ran `/usr/bin/python3 -B ArtSource/Audio/scripts/build_stroke_sounds.py` twice with 23 exports passing and zero failures each time. SHA-256 matched for all 26 generated files and for the pre-existing audio files outside the licence ledger. Verified the existing ledger contents are an exact prefix of the updated ledger. FFmpeg `ebur128` reported −70.0 LUFS for each unpadded export, all shorter than its 400 ms integration window. The relative level check uses measured PCM peaks.

| Review WAV | Duration (s) | Bytes | Peak (dBFS) | Integrated LUFS |
|---|---:|---:|---:|---:|
| `AUD-006_all.wav` | 13.354 | 1,282,028 | −1.02 | −26.9 |
| `AUD-006_rally_demo.wav` | 20.000 | 1,920,044 | −6.934 | −28.7 |

Independently checked that the reel contains 23 sample-exact placements and 22 half-second silent gaps. The demo has 24 events, with 0.90 s between contacts within a point and a 0.35 s delay to each table bounce or terminal outcome. The net and edge replace the final ordinary bounce in their respective points. The demo uses 0.50 table gain (−6.02 dB) for the 3 m preview and unity hall ambience gain. Its interior matches the events mixed over the reference ambience within one PCM step.

No listening check was performed. The block concentrates its energy sooner and at lower frequencies than the push. The loop has the highest centroids and the chop has the longer friction energy. The edge has a higher centroid than all six AUD-001 table bounces (1,017–1,211 Hz measured). Listening, in-game balance and phone playback await review.

The 23 exports use only original CC0-1.0 synthesis. Reused the AUD-001 / AUD-003 PCM, modal synthesis and FFmpeg measurement functions in `scripts/audio_common.py`. Used `ball_bat_01…06.wav` and `ball_table_01…06.wav` as peak references. The demo uses AUD-001 `ball_bat_02.wav`, `ball_bat_04.wav`, `ball_bat_05.wav`, all six `ball_table` variants and `amb_hall_loop.wav` alongside the new clips. All sources are recorded in `sources/licences.md` and the specific demo events in the checks.

## Review (Claude fills in)

**2026-12-16: accepted and integrated.**
- **My own QA:** 23 files, all 48 kHz mono 16-bit. The peaks match Codex's table (bat average −2.60 dBFS; push about −7.5, smash about −1.0, net about −8.6). The smash is +1.5 dB rather than +3, because of the −1 dBFS ceiling: accepted. I have not listened to them.
- **Integrated:**
  - the files are copied to `Assets/Trainoro/Art/Audio/`;
  - `Sfx.HitPush/HitLoop/HitSmash/HitBlock/HitChop/BallNet/BallEdge`, added to the end of the list (the bank stores sounds by number), with file names and the same mix as `ball_bat`; the sound bank is updated;
  - `StrokeSounds.Contact(kind)` picks the bat sound for each planned shot, and a missed ball is now heard at the bat too (it was silent before);
  - an error ball hitting the net plays `ball_net`;
  - `StrokeSounds.Bounce` plays `ball_edge` for a landing within 3 cm of the table's edge.
- **Import bug fixed:** `AudioBankBuilder` treated any name containing "_loop" as a looping ambience (Vorbis, compressed), so `hit_loop_*` came in as compressed loops. Now only names that end in `_loop` count. The 4 files were re-imported and are now ADPCM short sounds.
- **Checked:** EditMode 437/437 (5 new). Play Mode on the user's save, listening to each of the 6 games for 8 s: push 7, loop 5, net 2, bat (drives / serves) 7, table 28. 0 errors.
- **Not heard in that minute:** smash, block, chop, edge (rarer strokes; the edge only when a landing is that close, which the planner's landings rarely are). The sounds were not checked by ear, and not on the phone.
