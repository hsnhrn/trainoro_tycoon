# AUD-001: Sound effects for the club
Status: Integrated · Owner: Codex · Written by Claude 2026-12-01 · Milestone M6 step 8 · Decision DR-022 (D2: CC0 sounds, no paid or AI-generated audio)

## Goal
The club is silent today. A real table-tennis hall has a sound everyone recognises: the quick tock–tick–tock of many rallies, soft trainer steps, doors, and a quiet room tone. This set makes the game sound like a club. Claude builds the audio system (who plays what, when, how loud) and wires the sounds in.

## What the game will play (so you know the context)
- **Rallies:** every table with a pair plays bat → table → bat … The game's rally rhythm is about **0.8 s from one bat hit to the next**, with the table bounce at ~70 % of that time. 2–6 tables can rally at once, heard from a top-down camera 8–25 m away. Variation matters more than perfection: the same click 100 times a minute sounds like a machine.
- **People:** footsteps (quiet, only near the camera), the glass entrance door, locker doors in the changing room.
- **UI:** button click, confirm, back / close, error, money spent / earned, item placed in build mode, goal completed.
- **Ambience:** one long seamless loop under everything.

## Inputs
- `AGENTS.md` (your rules). No Unity or C# changes.
- Allowed sources:
  - **CC0 only:** Kenney audio packs (kenney.nl, CC0), or other clearly CC0 libraries you can download without an account;
  - **or your own work:** synthesis (e.g. Python with numpy: Blender 5.2.3's bundled Python has numpy), processing with `ffmpeg` (installed at `/usr/bin/ffmpeg`).
- Not allowed: CC-BY or other attribution / non-commercial licences, ripped game audio, AI audio generators, paid packs, any service that needs an account or spends credits.
- Record the source and licence of **every** file.

## Outputs (all under `ArtSource/Audio/`)
- `export/<name>.wav`: the sounds in the table below.
- `scripts/`: whatever builds or processes them (reproducible, headless).
- `sources/`: downloaded originals (CC0) or synthesis parameters, plus `licences.md` with one row per output file: source URL or "original synthesis", licence, processing done.
- `review/` (git-ignored):
  - `AUD-001_all.wav`: every sound in table order with 0.5 s gaps;
  - `AUD-001_rally_demo.wav`: 20 s of 3 tables rallying at slightly different tempos (0.78 / 0.80 / 0.83 s), different distances (one louder, two quieter), over the ambience loop, using random variants as the game will;
  - `AUD-001_checks.json`: per file: duration, sample rate, channels, peak dBFS, integrated LUFS (ffmpeg `ebur128`), and for loops the sample jump at the seam.

## Sounds
| Name | Variants | What | Length |
|---|---|---|---|
| `ball_bat_01…06` | 6 | Celluloid / plastic 40 mm ball hit by a rubber-covered wooden bat: a dull "tock", short. Vary pitch, hardness and loudness a little (soft touch → firm hit). | 0.08–0.25 s |
| `ball_table_01…06` | 6 | Ball bouncing on a wooden table top: brighter, hollow "tick" with a short body resonance. | 0.08–0.3 s |
| `ball_floor_01…03` | 3 | Ball dropped on a sports floor, bouncing out (several decaying bounces). | 0.6–1.5 s |
| `step_hall_01…08` | 8 | One trainer step on a sports floor: soft, occasionally a faint rubber squeak (2 of 8). | 0.1–0.35 s |
| `door_glass_open`, `door_glass_close` | 1 each | Glass entrance door: handle, swing, soft latch / closer thud. | 0.5–1.5 s |
| `locker_open`, `locker_close` | 1 each | Thin metal locker door: latch click and a light metallic close. | 0.3–0.9 s |
| `ui_click` | 1 | Neutral, soft button tap. Pleasant even after hundreds of taps. | ≤ 0.08 s |
| `ui_confirm` | 1 | Positive, short (2 rising notes or a soft chime). | ≤ 0.4 s |
| `ui_back` | 1 | Closing / cancelling, slightly lower than confirm. | ≤ 0.2 s |
| `ui_error` | 1 | "Not possible" (soft, not harsh: no buzzer). | ≤ 0.35 s |
| `ui_cash` | 1 | Money spent / earned: short coin or register-like sound. | ≤ 0.6 s |
| `ui_place` | 1 | Item put down in build mode: soft wooden thud + click. | ≤ 0.3 s |
| `ui_goal` | 1 | Goal completed: short bright flourish. | ≤ 1.2 s |
| `amb_hall_loop` | 1 | Room tone of a large sports hall: ventilation hum, very faint distant voices / movement, slight room reverb. **No ball sounds** (the game plays those). Seamless loop. | 60 s |

## Specs
- **Format:** WAV, 48 kHz, 16-bit, **mono** (all; the game positions them). Trim silence: ≤ 5 ms before the attack.
- **Loudness:**
  - **one-shots:** peak −1 dBFS at most; the variants of one sound within ±2 dB of each other;
  - **`ball_*`:** the loudest in the set (the game turns them down with distance);
  - **UI sounds:** about 6 dB quieter than `ball_bat`;
  - **`amb_hall_loop`:** −30 LUFS integrated (±2).
- **Loop:** `amb_hall_loop` must loop without a click. Crossfade the end into the start; the sample jump at the seam is ≤ 0.01 full scale, and no audible pulse at the loop point.
- **Character:** realistic, dry (no long reverb tails on one-shots; the game may add a hall reverb later). No music, no voices with understandable words, no brand names.
- **Naming:** exactly as in the table (lowercase, two-digit variant numbers).

## Done when
- [ ] All files in the table exist in `export/` with the specified format (checked by your script, in `AUD-001_checks.json`).
- [ ] Loudness and the loop seam within the specs; any exception explained.
- [ ] `licences.md` covers every file. Only CC0 or original synthesis.
- [ ] `AUD-001_all.wav` and `AUD-001_rally_demo.wav` rendered. You listened through the rally demo (or, if you can't play audio, describe how you checked variation, clipping and loop behaviour numerically).
- [ ] Result section filled. Status `Done (Codex), awaiting Claude review`.

## Notes
No Blender is needed unless you use its Python for numpy. If you do: one headless process at a time, and make sure it exits. Unity is open and the PC has limited memory.

## Result (Codex fills in)

Completed 2026-12-02. Delivered 35 original synthesized exports, both review WAVs,
the checks JSON, reproducible build script and synthesis/provenance sources.
Only `ArtSource/Audio/` and this handoff's Status / Result were written.
No Unity changes, downloads, accounts, paid assets or audio-generation services.

### Files written

All paths below are relative to `ArtSource/Audio/`:

- `export/ball_bat_01.wav` through `ball_bat_06.wav` (6).
- `export/ball_table_01.wav` through `ball_table_06.wav` (6).
- `export/ball_floor_01.wav` through `ball_floor_03.wav` (3).
- `export/step_hall_01.wav` through `step_hall_08.wav` (8).
- `export/door_glass_open.wav`, `export/door_glass_close.wav`.
- `export/locker_open.wav`, `export/locker_close.wav`.
- `export/ui_click.wav`, `export/ui_confirm.wav`, `export/ui_back.wav`,
  `export/ui_error.wav`, `export/ui_cash.wav`, `export/ui_place.wav`, `export/ui_goal.wav`.
- `export/amb_hall_loop.wav`.
- `scripts/build_audio.py` — deterministic numpy synthesis, export, review mix and validation;
  runs ffmpeg measurements sequentially with one thread, awaiting every child process.
- `sources/synthesis.json` — seed 418001, format, peak targets, ambience target, demo timing and gains.
- `sources/licences.md` — individual provenance / CC0-1.0 rows for all 35 exports,
  both review WAVs, checks JSON, script, parameters and the licence register itself.
- `review/AUD-001_all.wav` — table order, 34 gaps of exactly 0.5 s;
  clip start times are in the checks JSON's `all_reel_index` (no spoken labels).
- `review/AUD-001_rally_demo.wav` — 20 s, three tables, bat and table variants over ambience.
- `review/AUD-001_checks.json` — 42,834 bytes; per-WAV format, duration, peak, integrated
  LUFS, RMS, DC, clipping, sizes, SHA-256; attack timing, loop metrics, variant checks,
  reel index and the full demo event schedule.

Review files are ignored by the existing repository rules (verified with
`git check-ignore`); no ignore rules were edited.

### Numbers

All 37 WAVs, including review renders, are uncompressed **48,000 Hz / PCM16 / mono**.
Byte sizes include WAV headers.

| Group | Files | Duration per file (s) | Peak range (dBFS) | Total bytes |
|---|---:|---:|---:|---:|
| Ball / bat | 6 | 0.125–0.155 | −3.6 to −1.6 | 80,904 |
| Ball / table | 6 | 0.145–0.175 | −3.9 to −1.9 | 92,424 |
| Ball / floor | 3 | 1.12–1.43 | −3.8 to −2.0 | 367,812 |
| Hall steps | 8 | 0.190–0.274 | −12.7 to −9.9 | 178,528 |
| Glass door | 2 | 1.01–1.13 | −9.0 to −8.0 | 205,528 |
| Lockers | 2 | 0.57–0.67 | −10.0 to −9.0 | 119,128 |
| UI | 7 | 0.055–0.910 | −9.0 | 231,668 |
| Hall loop | 1 | 60.000 | −15.653 | 5,760,044 |
| **Exports total** | **35** | | | **7,036,036** |
| All-clips review | 1 | 90.276 | −1.600 | 8,666,540 |
| Rally demo review | 1 | 20.000 | −6.298 | 1,920,044 |

UI mean peak is **6.4 dB below** mean bat peak. Variant peak spreads are
2.0 dB (bat), 2.0 dB (table), 1.8 dB (floor), 2.8 dB (steps): each fits within
±2 dB about its family's midpoint. Balls have the highest peaks in the set.
Only steps **03 and 07** contain a faint synthesized rubber squeak.

### QA actually run

Command from repository root:
`OPENBLAS_NUM_THREADS=1 OMP_NUM_THREADS=1 python3 ArtSource/Audio/scripts/build_audio.py`

Process exited **0**. Summary: **passed: true; exports: 35; failures: []; warnings: 25**.
No Blender process was needed. All ffmpeg children completed and the build process exited.

- Exact export count, format and specified per-file durations passed. All export
  peaks are below −1 dBFS. **0 clipped samples across all 37 WAVs**.
- Maximum one-shot attack delay at −40 dB relative to its peak: **0.167 ms**
  (required ≤5 ms). Each variant has a distinct PCM checksum, pitch / transient
  parameters and seeded noise; bat / table pitch scales range 0.920–1.085.
- ffmpeg **6.1.1**, `ebur128=peak=true`, measured the actual delivered PCM files.
  Hall loop: **−30.0 LUFS integrated**, within −30 ±2. Review demo: −27.1 LUFS;
  all-clips reel: −28.9 LUFS.
- Loop: **2 s equal-power tail-to-head crossfade**, periodic ventilation hum.
  Quantized last-to-first sample jump: **0.001007080078125** full scale
  (limit 0.01). One-second RMS difference across seam: **0.1984 dB**.
  Half-second window centred on seam: **−29.3260 dBFS RMS**, within ordinary
  half-second windows' range of **−30.2045 to −28.3257 dBFS RMS**.
  These numerical checks found no seam amplitude pulse / dip; listening remains pending.
- Rally demo: **146 events**, periods **0.78 / 0.80 / 0.83 s**, relative distance
  gains **0.50 / 0.25 / 0.17**, table bounce at 70% of each period; small seeded
  timing / gain variation. All 6 bat and all 6 table variants occur; individual
  variant use counts range **9–16**. Peak −6.298 dBFS, 0 clipped samples.
- A separate read-only verification reopened all 37 WAVs, checked exact expected
  names / formats / frame counts / JSON checksums, compared every reel segment
  against its export (≤1 PCM least significant bit from final dither), checked
  all 34 half-second gaps (≤1 least significant bit), and checked demo variant
  coverage: **PASS**.

**Remaining measurement warnings:** 25 export clips are shorter than the
400 ms EBU R128 integration / gating window. ffmpeg returns **−70 LUFS** for
these clips; the JSON retains that real tool output and lists one warning per
affected file. It is not a valid perceptual loudness estimate for those clips.
Their PCM peak and RMS measurements are valid; variant and UI level checks use
peak dBFS. No substituted or padded LUFS readings are presented as actual clip
measurements. The 60 s loop's LUFS measurement is valid.

### Sources and licences / AssetInventory input

Every sound is **original synthesis**, dedicated **CC0-1.0**, with no third-party
audio source assets. The asset groups above provide the inventory names and counts;
`sources/licences.md` records each file separately. Modal impact resonances and
shaped seeded noise make the ball, sole, latch, door and locker sounds. Short
sine / modal cues make the UI sounds. Ventilation noise, periodic hum and faint
nonverbal formant-filtered noise make the ambience; it contains no recorded speech
or synthesized words and no ball events. Python / numpy / ffmpeg are processing
tools, not incorporated audio assets. No edits to `Documentation/AssetInventory.md`.

### Open issues / review limits

- **Not listened to:** no audio playback / listening verification available here.
  Variation, timing, clipping, levels and loop continuity were checked numerically
  as permitted by the handoff. Claude / user should audition the two review WAVs
  for subjective realism, repetition and comfort before approving the mix.
- No Unity integration, device test or in-game loudness tuning performed; those
  remain with Claude and the user. Deliverables have no other known spec failures.

## Review (Claude fills in)
_2026-12-02, Claude._ **Accepted.**
- **Re-checked independently** (own pure-Python script, not Codex's): all 35 exports are 48 kHz / 16-bit / mono; peaks −1.6 to −12.7 dBFS (none above −1); onsets ≤ 0.17 ms; loop seam jump 0.0010 with no DC offset. Every number matches the Result section.
- **Brightness (zero-crossing rate as a rough proxy):** bat ~460–540 Hz, table ~850–980 Hz, so the bat is duller than the table, as asked. Steps ~260–360 Hz, low and soft. UI −9 dBFS (6.4 dB below the bat).
- **Licences:** every file is original synthesis, CC0-1.0. The script makes no downloads; the only URL in it is the CC0 legal text.
- **Not done:** listening. Neither Claude nor Codex can play audio. The user should play `review/AUD-001_rally_demo.wav` and judge the sounds in game.
- **Integration:**
  - The exports are copied to `Assets/Trainoro/Art/Audio/`.
  - Import preset (`AudioBankBuilder`): mono; one-shots ADPCM, decompressed on load; ambience Vorbis q0.45, compressed in memory.
  - **Trainoro → Update Audio** builds `Assets/Trainoro/Resources/SoundBank.asset` and keeps any mix tuning already in it. `ClubAudio` loads it; the placeholders remain the fallback.
  - The default volumes are retuned for the files' own levels. These are estimates; tune by ear.
  - `ball_floor` is in the bank but nothing plays it yet.
  - **Result in Unity (2026-12-02):** compiles clean; Update Audio mapped all 35 clips; 200/200 EditMode tests; Play Mode played the real clips with 0 errors. Listening by the user is still pending.

