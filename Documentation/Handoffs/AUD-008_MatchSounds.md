# AUD-008: Match sounds for your own game: game point, game won / lost, match won / lost, cheer
Status: Integrated 2026-12-17

## Goal
In walk mode the manager plays table tennis against a member (TECH-006 / TECH-011). TECH-012 turns that game into a **real match**: games to 11 (2 clear points at 10-10), best of 3, 2 serves each (alternating every point at 10-10), a short break between games and a result at the end. AUD-007 already gives every stroke and point a sound. These sounds mark the **bigger moments** of the match so they feel different from an ordinary point.

## What the game will play (so you know the context)
- **Game point / match point** (either side): `match_game_point`, once, just after the point that makes it game point, under the ball sounds. A short "tension" sting: the next point matters.
- **A game ends:** `match_game_won` when you win the game, `match_game_lost` when they do. It plays ~0.4 s after `play_point_you` / `play_point_them` (AUD-007), so it must sit well after them and in the same key.
- **The match ends:** `match_won` (a short, proud fanfare) or `match_lost` (calm, a bit wistful, not punishing: you can always play again).
- **Watchers react:** when you win the match and members stand near the table, `match_cheer_*` (a small group cheering and clapping, bigger than AUD-007 `watch_clap`, still not a stadium).
- 2D UI-style sounds (not placed in the hall), on a phone speaker and on headphones.

## Inputs
- `AGENTS.md` (your rules). No Unity or C# changes.
- Your pipeline in `ArtSource/Audio/` (`scripts/`, `scripts/audio_common.py`, `scripts/build_play_feedback_sounds.py`, `sources/licences.md`). Reuse it and **the same instrument family and key as AUD-007** (the play_* cues).
- Level references: AUD-001 `export/ui_confirm.wav`, `ui_goal.wav`; AUD-007 `play_point_you.wav`, `play_point_them.wav`, `watch_clap_01…03.wav`; AUD-005 `crowd_applause_01…03.wav`.
- Allowed sources (same as AUD-001…007):
  - **CC0 only:** e.g. Kenney audio packs, or other clearly CC0 libraries you can download without an account;
  - **or your own work:** synthesis (Python with numpy), processing with `ffmpeg` (`/usr/bin/ffmpeg`).
- Not allowed: CC-BY or other attribution / non-commercial licences, ripped game audio, AI audio generators, paid packs, any service that needs an account or spends credits.
- Record the source and licence of **every** file.

## Outputs (all under `ArtSource/Audio/`)
- `export/<name>.wav`: the sounds in the table below.
- `scripts/build_match_sounds.py`: reproducible, headless.
- `sources/licences.md`: one new row per output file.
- `review/` (git-ignored):
  - `AUD-008_all.wav`: every new sound in table order with 0.5 s gaps.
  - `AUD-008_match_demo.wav`: about 25 s over AUD-001 `amb_hall_loop`, the end of a match as the player hears it:
    - a rally ends, they miss → `play_point_you` → `match_game_point` (10-8);
    - next rally, they miss → `play_point_you` → `match_game_won`;
    - (2 s later) a deciding game: you win the last point → `play_point_you` → `match_won` + `match_cheer_01`;
    - then, separately after 2 s of silence: they win the last point → `play_point_them` → `match_lost`.
  - `AUD-008_checks.json`: per file: duration, sample rate, channels, peak dBFS, integrated LUFS (ffmpeg `ebur128`, where long enough), and the level difference to its reference.

## Sounds
| Name | Variants | What | Length | Level |
|---|---|---|---|---|
| `match_game_point` | 1 | Short rising "tension" sting: two or three quick soft notes or a soft swell, ending unresolved (a question, not an answer) | 0.4–0.8 s | about −3 dB vs `ui_confirm` |
| `match_game_won` | 1 | Bright, resolved four-note phrase, the AUD-007 instrument, a step bigger than `play_point_you` | 0.7–1.2 s | about +1 dB vs `play_point_you` |
| `match_game_lost` | 1 | Calm falling three-note phrase, resolved, not sad | 0.6–1.0 s | about −2 dB vs `play_point_them` |
| `match_won` | 1 | Short proud fanfare (mallets / bells + a soft brass-like or synth pad layer is fine), clearly the biggest cue, ends on the tonic | 1.6–2.6 s | about +2 dB vs `ui_goal` |
| `match_lost` | 1 | Calm, gently wistful phrase, ends resolved ("good game"), never a buzzer or a "fail" trombone | 1.2–2.0 s | about −2 dB vs `ui_goal` |
| `match_cheer_01…02` | 2 | 6–12 people near a club table cheering briefly ("yeah!"-like vowel shouts are fine only if wordless and CC0/synth; otherwise clapping + whistles) | 1.5–3.0 s | about +3 dB vs `watch_clap_*`, below `crowd_applause_*` |

All 7 files share the AUD-007 key so they follow those cues without clashing.

## Specs
- **Format:** WAV, 48 kHz, 16-bit, **mono**. Trim silence to ≤ 5 ms before the attack.
- **Loudness:** peak −1 dBFS at most. Cheer variants within ±2 dB. The level differences as in the table (±1.5 dB).
- **Character:** clean and friendly "sports game" but not arcade: no 8-bit beeps, no buzzers, no spoken words, no music beds. Short tails (reverb ≤ 0.4 s). Fine on a phone speaker (nothing important below 200 Hz).
- **Naming:** exactly as in the table. Do not change or overwrite any AUD-001…007 file.

## Done when
- [ ] All 7 files exist in `export/` in the specified format, checked by your script in `AUD-008_checks.json`.
- [ ] Levels within the specs (any exception explained).
- [ ] `licences.md` covers every new file; only CC0 or original synthesis.
- [ ] `AUD-008_all.wav` and `AUD-008_match_demo.wav` rendered. If you can't play audio, describe how you checked pitch, key, length, clipping and the mix level numerically.
- [ ] Result section filled, Status `Done (Codex), awaiting Claude review`.

## Notes
No Blender needed. Unity is open and the PC has limited memory: run one process at a time and make sure it exits.

## Result (Codex fills in)

- Wrote the seven WAVs listed below to `ArtSource/Audio/export/`, plus `scripts/build_match_sounds.py` and 11 source and licence rows in `sources/licences.md`.
- Wrote `review/AUD-008_all.wav`, `review/AUD-008_match_demo.wav` and `review/AUD-008_checks.json` under `ArtSource/Audio/`.
- Rebuild from the project root with `python3 ArtSource/Audio/scripts/build_match_sounds.py`.

| Export | Length (s) | Bytes | Attack (ms) | Peak (dBFS) | Integrated LUFS | Peak difference (dB) | Reference |
|---|---:|---:|---:|---:|---:|---:|---|
| `match_game_point.wav` | 0.614 | 58,988 | 0.125 | −12.000 | −24.2 | −3.000 | `ui_confirm` |
| `match_game_won.wav` | 0.982 | 94,316 | 0.104 | −7.000 | −18.7 | +1.000 | `play_point_you` |
| `match_game_lost.wav` | 0.846 | 81,260 | 0.125 | −14.000 | −26.3 | −2.000 | `play_point_them` |
| `match_won.wav` | 2.162 | 207,596 | 0.104 | −7.000 | −20.0 | +2.000 | `ui_goal` |
| `match_lost.wav` | 1.584 | 152,108 | 0.125 | −10.999 | −23.7 | −1.999 | `ui_goal` |
| `match_cheer_01.wav` | 2.406 | 231,020 | 0.062 | −15.941 | −33.6 | +2.800 | Mean `watch_clap_01…03` peak |
| `match_cheer_02.wav` | 2.674 | 256,748 | 0.062 | −15.541 | −32.4 | +3.200 | Mean `watch_clap_01…03` peak |

**QA.** The script returned `export_count: 7`, `passed: true`, `failures: []`. All seven exports and both review WAVs are uncompressed mono PCM at 48 kHz and 16 bits, with zero clipped samples. The script measured attack at 40 dB below each clip's peak. All durations and peak-relative levels passed. The cheers differ by 0.400 dB and peak 2.906 and 2.506 dB below the quietest AUD-005 crowd applause variant. ffmpeg measured integrated LUFS for all seven cues. The 320 ms `ui_confirm` reference falls below the 400 ms integration window, so its comparison uses peak dBFS.

The five musical cues reuse AUD-007's mallet unchanged. FFT measurements of their melodies were within 0.73 cents of the specified C-major notes. The game-point cue ends on D over a G dominant arpeggio, and the four result cues resolve to C. The harmony pitches were checked against the C-major scale in the source. Measured whistle pitches were within 4.14 cents of G5 or C6. At most 0.52% of any export's spectral energy was below 200 Hz. Reflections in the cheers end at 125 ms after the dry signal, and the score cues use dry mallet synthesis.

The **14.268 s reel** (1,369,772 bytes) matches the exports sample for sample, with six exact 0.500 s gaps. The **25.000 s demo** (2,400,044 bytes) peaks at −5.428 dBFS and measures −28.2 LUFS. The hall bed peaks at −21.653 dBFS, the rally track at −5.030 dBFS, the score track at −12.000 dBFS and the placed cheer at −16.941 dBFS. Game and match result cues follow their point cues by 0.400 s. The deciding-game rally starts 2.000 s after the game-won cue ends. The separate loss example begins after exactly 2.000 s of digital silence. A second build reproduced all nine WAVs and the JSON report byte for byte.

**Source assets.** All seven exports use original CC0-1.0 synthesis. The score cues use the AUD-007 mallet model, and the cheers combine the AUD-005 handclap model with a new whistle model for groups of eight and ten. No recordings were used to synthesize the exports. The peak and loudness references were `ui_confirm`, `ui_goal`, `play_point_you`, `play_point_them`, `watch_clap_01…03` and `crowd_applause_01…03`. Alongside the AUD-008 cues, the demo uses `amb_hall_loop`, `ball_bat_02…05`, `ball_table_01…06`, `ball_floor_01…02`, `ball_net_01…02`, `hit_push_01…04`, `hit_loop_01…04`, `hit_block_01…03`, `hit_smash_01`, `play_point_you` and `play_point_them`. All are existing project-original CC0-1.0 exports.

**Open review.** Listening by ear and playback on a phone or headphones remain unverified. The checks above use the exported PCM, FFT measurements, ffmpeg loudness data and the rendered demo mix.

## Review (Claude fills in)
**Accepted 2026-12-17.**
- **Re-checked by Claude:** all 7 files are mono, 48 kHz, 16-bit; lengths and peaks (ffmpeg `volumedetect`) match the Result table and the level targets; `licences.md` has rows for every file (original synthesis, CC0).
- **Integrated:** copied to `Assets/Trainoro/Art/Audio/`; `Sfx.MatchGamePoint / MatchGameWon / MatchGameLost / MatchWon / MatchLost / MatchCheer` in the sound bank as UI sounds (menu *Trainoro → Update Audio*: 124 clips). Played by TECH-012 about 0.6 s after your point jingle (0.95 s after theirs); `match_cheer` + the watchers' clap gesture when you win the match.
- **Checked:** EditMode 450/450; Play Mode on the user's save: a scripted match through game point, deuce, game won, game lost, the decider, match point and match won (each cue triggered). **Not heard by ear; not on the phone.**

