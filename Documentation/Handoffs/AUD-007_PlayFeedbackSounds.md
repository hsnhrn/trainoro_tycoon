# AUD-007: Feedback sounds for your own game: perfect, good, miss, points, ring tick, small applause
Status: Integrated 2026-12-17

## Goal
In walk mode the manager plays table tennis (TECH-006 / TECH-011): you read the ball, choose a stroke and tap when a timing ring closes. Today only text tells you how it went ("Perfect!", "Too late…", "Elif missed: your point"). These short sounds make the result clear at once without reading, the way a sports game confirms a good hit. They must sit **under** the ball sounds (AUD-001 / AUD-006), not over them: the ball's own click is the real feedback, these just colour it.

## What the game will play (so you know the context)
- **After your stroke** (about 0.05 s after the bat sound): `play_perfect_*` for a perfect-timed stroke that lands, `play_good_*` for a good one, `play_miss_*` when your stroke goes into the net, long or wide.
- **When a point ends:** `play_point_you` when you win it, `play_point_them` when they do. Then, if members stand near the table, `watch_clap_*` sometimes (about every 3rd point you win).
- **The timing ring:** `play_ring_tick` once at the moment the ring closes (the perfect moment), very soft, so you can play by ear too.
- Played as 2D UI-style sounds (not placed in the hall), on a phone speaker and on headphones, every few seconds for minutes at a time: they must not get tiring.

## Inputs
- `AGENTS.md` (your rules). No Unity or C# changes.
- Your pipeline in `ArtSource/Audio/` (`scripts/`, `scripts/audio_common.py`, `sources/licences.md`). Reuse it.
- Level references: AUD-001 `export/ui_confirm.wav`, `ui_error.wav`, `ui_goal.wav`, `ball_bat_01…06.wav`; AUD-005 `crowd_applause_01…03.wav`.
- Allowed sources (same as AUD-001…006):
  - **CC0 only:** e.g. Kenney audio packs, or other clearly CC0 libraries you can download without an account;
  - **or your own work:** synthesis (Python with numpy), processing with `ffmpeg` (`/usr/bin/ffmpeg`).
- Not allowed: CC-BY or other attribution / non-commercial licences, ripped game audio, AI audio generators, paid packs, any service that needs an account or spends credits.
- Record the source and licence of **every** file.

## Outputs (all under `ArtSource/Audio/`)
- `export/<name>.wav`: the sounds in the table below.
- `scripts/build_play_feedback_sounds.py`: reproducible, headless.
- `sources/licences.md`: one new row per output file.
- `review/` (git-ignored):
  - `AUD-007_all.wav`: every new sound in table order with 0.5 s gaps.
  - `AUD-007_game_demo.wav`: 20 s over AUD-001 `amb_hall_loop`, a game as the player hears it:
    - their serve (`ball_bat`, `ball_table`) → ring tick → your push (`hit_push`) + `play_good` → their loop → ring tick → your block + `play_perfect` → they miss (`ball_net`) → `play_point_you` → `watch_clap`;
    - your serve → their push → your loop + `play_miss` (`ball_floor`) → `play_point_them`;
    - their serve → your flick + `play_perfect` → `play_point_you`.
  - `AUD-007_checks.json`: per file: duration, sample rate, channels, peak dBFS, integrated LUFS (ffmpeg `ebur128`, where long enough), and the level difference to `ui_confirm`.

## Sounds
| Name | Variants | What | Length | Level vs `ui_confirm` |
|---|---|---|---|---|
| `play_perfect_01…02` | 2 | A bright, quick, rising two-note "ding-ding" (e.g. a fifth up), clean bell / mallet tone, short decay | 0.2–0.35 s | about 0 dB |
| `play_good_01…02` | 2 | A single soft, warm note (marimba / soft bell), lower than perfect | 0.12–0.25 s | about −4 dB |
| `play_miss_01…02` | 2 | A soft, low, falling two-note "bom-bom" (muted, dull), disappointed, never harsh or buzzer-like | 0.2–0.35 s | about −4 dB |
| `play_point_you` | 1 | Short happy rising three-note phrase, same instrument family as perfect | 0.4–0.7 s | about +1 dB |
| `play_point_them` | 1 | Short neutral falling two-note phrase, calm (it happens often, so not sad or punishing) | 0.3–0.5 s | about −3 dB |
| `play_ring_tick` | 1 | A very short, soft woodblock / tick, no pitch sweep | 0.02–0.06 s | about −10 dB |
| `watch_clap_01…03` | 3 | 3–6 people clapping briefly near a training table (not a stadium), dry, no voices | 0.8–1.6 s | about −6 dB vs `crowd_applause_*` |

All 12 files share one musical key (e.g. C major / A minor) so the cues don't clash when they follow each other.

## Specs
- **Format:** WAV, 48 kHz, 16-bit, **mono**. Trim silence to ≤ 5 ms before the attack.
- **Loudness:** peak −1 dBFS at most. Variants of one sound within ±2 dB. The level differences as in the table (±1.5 dB).
- **Character:** clean and friendly, a bit "sports game" but not arcade: no 8-bit beeps, no buzzers, no voices, no music beds. Dry (no long reverb tails). They must not mask the ball sounds: keep most energy above or below the bat click's band, or short enough. Fine on a phone speaker (nothing important below 200 Hz).
- **Naming:** exactly as in the table (lowercase, two-digit variant numbers where there are variants). Do not change or overwrite any AUD-001…006 file.

## Done when
- [ ] All 12 files exist in `export/` in the specified format, checked by your script in `AUD-007_checks.json`.
- [ ] Levels within the specs (any exception explained).
- [ ] `licences.md` covers every new file; only CC0 or original synthesis.
- [ ] `AUD-007_all.wav` and `AUD-007_game_demo.wav` rendered. If you can't play audio, describe how you checked pitch, key, length, clipping and the mix level numerically.
- [ ] Result section filled, Status `Done (Codex), awaiting Claude review`.

## Notes
No Blender needed. Unity is open and the PC has limited memory: run one process at a time and make sure it exits.

## Result (Codex fills in)

### Files written

- The 12 new WAVs in `ArtSource/Audio/export/` are listed below.
- `ArtSource/Audio/scripts/build_play_feedback_sounds.py` builds the WAVs and all three review files. Run it from the repository root with `python3 ArtSource/Audio/scripts/build_play_feedback_sounds.py`.
- `ArtSource/Audio/review/AUD-007_all.wav` follows the handoff order with 0.500 s gaps. `ArtSource/Audio/review/AUD-007_game_demo.wav` plays three points over the AUD-001 hall ambience. `ArtSource/Audio/review/AUD-007_checks.json` is 26,662 bytes and records measurements, hashes and demo timings.
- `ArtSource/Audio/sources/licences.md` records one CC0-1.0 provenance row for each of the 16 output files.

### Measurements

All 14 WAVs are uncompressed mono PCM16 at 48,000 Hz. Peak differences use `ui_confirm` (−9.000 dBFS) for play cues and the mean of the three AUD-005 crowd applause peaks (−12.742 dBFS) for watch claps. Integrated LUFS uses FFmpeg's unpadded `ebur128`. The table leaves LUFS blank below its 400 ms integration window.

| File | Duration (s) | Peak (dBFS) | Integrated LUFS | Peak difference to target reference (dB) | Bytes |
|---|---:|---:|---:|---:|---:|
| `play_perfect_01.wav` | 0.288 | -9.200 | — | -0.200 | 27,692 |
| `play_perfect_02.wav` | 0.304 | -8.800 | — | +0.200 | 29,228 |
| `play_good_01.wav` | 0.183 | -13.160 | — | -4.160 | 17,612 |
| `play_good_02.wav` | 0.194 | -12.840 | — | -3.840 | 18,668 |
| `play_miss_01.wav` | 0.280 | -12.821 | — | -3.821 | 26,924 |
| `play_miss_02.wav` | 0.298 | -13.180 | — | -4.180 | 28,652 |
| `play_point_you.wav` | 0.588 | -8.000 | -19.4 | +1.000 | 56,492 |
| `play_point_them.wav` | 0.427 | -12.000 | -24.0 | -3.000 | 41,036 |
| `play_ring_tick.wav` | 0.041 | -18.999 | — | -9.999 | 3,980 |
| `watch_clap_01.wav` | 1.032 | -18.940 | -37.8 | -6.198 | 99,116 |
| `watch_clap_02.wav` | 1.256 | -18.541 | -36.6 | -5.799 | 120,620 |
| `watch_clap_03.wav` | 1.482 | -18.741 | -36.1 | -5.999 | 142,316 |
| `AUD-007_all.wav` | 11.873 | -8.000 | -27.6 | — | 1,139,852 |
| `AUD-007_game_demo.wav` | 20.000 | -5.527 | -29.6 | — | 1,920,044 |

### QA

- Builder output was `{"export_count": 12, "passed": true, "failures": []}`. All export durations and level differences meet the handoff ranges. Maximum variant peak spread was 0.400 dB. Attacks crossed −40 dB relative to their own peak within 0.146 ms. All WAVs were below −1 dBFS with zero samples at the clipping limits.
- FFT measurements placed every musical fundamental within 0.28 cents of its intended C-major note. The perfect phrases rise by a fifth, and the ring uses fixed-frequency damped wood modes. Play cues put at most 1.93% of their energy below 200 Hz. At 450–600 Hz the six bat references carry 73.98–79.78% of their energy, and the musical cues and ring tick carry at most 0.53%.
- The four demo stroke results each start 50 ms after contact and peak 7.25–13.23 dB below their contact. The ball and feedback stems peak at −5.600 and −16.000 dBFS, respectively. The reel was checked against the individual PCM samples and the silent gaps. The second build reproduced the same 14 WAV hashes and a byte-identical JSON report.

### Assets used

- New cues use original synthesis. All three claps reuse the original `handclap` synthesis function from AUD-005's `scripts/build_room_sounds.py`. The builder reuses `scripts/audio_common.py`.
- Level and spectrum references were `ui_confirm.wav`, `ui_error.wav`, `ui_goal.wav`, `ball_bat_01.wav` through `ball_bat_06.wav`, and `crowd_applause_01.wav` through `crowd_applause_03.wav`.
- Existing WAVs mixed into the demo were `amb_hall_loop.wav`, `ball_bat_02.wav`, `ball_bat_03.wav`, `ball_bat_04.wav`, `ball_bat_06.wav`, `ball_table_01.wav` through `ball_table_06.wav`, `ball_floor_01.wav`, `ball_floor_02.wav`, `hit_push_01.wav` through `hit_push_03.wav`, `hit_loop_01.wav`, `hit_loop_02.wav`, `hit_block_01.wav`, and `ball_net_02.wav`. The flick uses the regular `ball_bat_06.wav` contact, as in the stroke sound mapping.

### Open review

`aplay -l` reported no sound cards. Listening by ear, phone speaker playback and the Unity mix remain for review.

## Review (Claude fills in)

**2026-12-17: accepted and integrated.**
- **My own QA:** 12 files, all 48 kHz mono 16-bit, under 0.2 ms of lead silence. Peaks match Codex's table (`ui_confirm` −9.0 dBFS; perfect −9.2 / −8.8, good about −13, miss about −13, your point −8.0, their point −12.0, ring tick −19.0, claps about −18.7). Every file has a CC0 row in `licences.md`. I have not listened to them (no sound output here).
- **Integrated:**
  - files copied to `Assets/Trainoro/Art/Audio/`; imported as ADPCM short sounds; the bank updated (`Trainoro/Update Audio`);
  - `Sfx.PlayPerfect/PlayGood/PlayMiss/PlayPointYou/PlayPointThem/PlayRingTick/WatchClap`, appended, centred like the UI sounds with the UI mix (0.7);
  - after your stroke or serve: perfect / good / miss; your point at once; their point 0.35 s later, so it doesn't land on top of your miss sound; the tick when the timing ring closes;
  - every 3rd point you win (and 1 in 5 of the others), members standing within 7 m of your table clap (Clap gesture) and `watch_clap` follows 0.45 s after your jingle. Nobody near: no clap.
  - `AudioTests`: the feedback sounds count as centred sounds.
- **Checked:** EditMode 445/445. Play Mode on the user's save (backup `_Archive/save_backup_aud007`, restored, `cmp` OK): a scripted game with taps on the ring, sounds logged from the playing audio sources: ring tick each ball, `play_perfect` after perfect strokes and serves, `play_miss` then `play_point_them` 0.43 s later, `play_point_you` (point given by script), `watch_clap` played; one watcher was near and the clap was scheduled. 0 errors.
- **Not checked:** by ear, the mix against the ball sounds, the phone speaker.

