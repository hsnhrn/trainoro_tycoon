# AUD-005: Room and crowd sounds: gym, café, showers, vending, tournament audience
Status: Reviewed · Owner: Codex · Written by Claude 2026-12-12

## Goal
Rooms look different but sound the same. Short sounds and quiet loops give the gym, café, showers and tournament hall their own character. Claude adds them to the game's sound player.

## Inputs
- `AGENTS.md` (your rules). No Unity or C# changes, nothing in `Assets/`.
- **Pipeline, format and loudness method:** AUD-004 (`Documentation/Handoffs/AUD-004_ConstructionSounds.md`) and `ArtSource/Audio/scripts/`.
- **Level reference:** `tool_knock_01–04` and `amb_hall_loop` in `ArtSource/Audio/export/`.

## Outputs (all under `ArtSource/Audio/`)
- `scripts/build_room_sounds.py`.
- `export/<name>.wav` for each sound below: 48 kHz, mono, 16-bit PCM.
- New rows in `sources/licences.md`: own synthesis, or CC0 recordings with the source link. Nothing else is allowed.
- `review/AUD-005/` (git-ignored): waveform / spectrogram sheet and `checks.json`.

## Sounds
| Files | Length | What | Level against `tool_knock` |
|---|---|---|---|
| `gym_bike_loop` | 4–6 s loop | Exercise bike: soft flywheel whirr | −10 LU |
| `gym_treadmill_loop` | 4–6 s loop | Motor hum and belt, **no footsteps** | −10 LU |
| `gym_row_01–02` | 1–2 s | One rowing stroke: chain / fan pull and return | −6 LU |
| `gym_weight_01–03` | 0.3–0.8 s | Weights set down, metal on rubber | −3 LU |
| `cafe_cup_01–03` | 0.2–0.6 s | Cup put down on a saucer or table | −5 LU |
| `cafe_coffee_machine` | 3–5 s | Grinder, then steam, with a clean end | −6 LU |
| `shower_loop` | 5–8 s loop | Water on tiles | −10 LU |
| `vending_drop` | 1–2 s | Button, motor, bottle drops | −3 LU |
| `crowd_murmur_loop` | 8–12 s loop | 20–40 people talking quietly, **no understandable words** | −10 LU |
| `crowd_applause_01–03` | 2–4 s | Small audience clapping, natural fade-out | −3 LU |
| `crowd_cheer_01–02` | 1.5–3 s | Short cheer after a good point, no words | −2 LU |

## Specs
- **One-shots:** start within 10 ms, end in silence without a click, no long silent tail.
- **Loops:** no click or level jump at the seam, and no single event that gives the repeat away.
- **Peaks:** at most −1 dBTP. If a sound can't reach its level without clipping or harsh limiting, leave it quieter and say so.
- **Variants** of one sound differ audibly but stay within 1 LU of each other.
- **Character:** dry, close recordings. The game adds distance, so no added reverb.

## Done when
- [ ] All files exist in the stated format and length.
- [ ] `checks.json` holds duration, peak, loudness and loop-seam difference per file.
- [ ] Licence rows added.
- [ ] Result filled in: files, numbers, and which sounds nobody has listened to. Crowd and water are hard to synthesise: name any you think sound artificial.

## Result (Codex fills in)

### Files and measurements

- [Build script](../../ArtSource/Audio/scripts/build_room_sounds.py), 26,170 bytes. Rebuild with `OPENBLAS_NUM_THREADS=1 OMP_NUM_THREADS=1 python3 -B ArtSource/Audio/scripts/build_room_sounds.py` from the repository root.
- [WAV exports](../../ArtSource/Audio/export), 19 files totalling 5,044,868 bytes, all mono 48 kHz PCM16. The exact files are listed in [the CC0 provenance register](../../ArtSource/Audio/sources/licences.md).
- [checks.json](../../ArtSource/Audio/review/AUD-005/checks.json), 20,222 bytes, with duration, PCM format, true peak, loudness, boundary measurements and SHA-256 per WAV. [Waveform and spectrogram sheet](../../ArtSource/Audio/review/AUD-005/waveform_spectrogram.png), 2,480 × 2,170 px, 1,589,698 bytes. Opened and inspected the final sheet for all 19 sounds.

| Files | Count | Duration (s) | True peak (dBTP) | Mean comparable LUFS | Mean LU vs tool knocks |
|---|---:|---:|---:|---:|---:|
| `gym_bike_loop` | 1 | 5.200 | −23.6 | −37.70 | −10.03 |
| `gym_treadmill_loop` | 1 | 5.400 | −24.3 | −37.70 | −10.03 |
| `gym_row_01–02` | 2 | 1.560–1.830 | −19.0 to −16.9 | −33.70 | −6.03 |
| `gym_weight_01–03` | 3 | 0.365–0.481 | −8.3 to −7.9 | −30.70 | −3.03 |
| `cafe_cup_01–03` | 3 | 0.267–0.348 | −12.9 to −11.0 | −32.70 | −5.03 |
| `cafe_coffee_machine` | 1 | 4.180 | −20.2 | −33.70 | −6.03 |
| `shower_loop` | 1 | 6.400 | −26.0 | −37.70 | −10.03 |
| `vending_drop` | 1 | 1.520 | −10.6 | −30.70 | −3.03 |
| `crowd_murmur_loop` | 1 | 10.400 | −22.6 | −37.70 | −10.03 |
| `crowd_applause_01–03` | 3 | 2.570–3.740 | −13.0 to −12.3 | −30.67 | −2.99 |
| `crowd_cheer_01–02` | 2 | 1.960–2.470 | −16.1 to −13.9 | −29.65 | −1.98 |

### QA

- FFmpeg EBU R128 measured a mean of −27.675 comparable LUFS for the four `tool_knock` references and −30.0 LUFS for `amb_hall_loop`. The analysis pads short clips with silence to 400 ms for comparable loudness. Export durations are unchanged.
- The highest peak was −7.9 dBTP. No clipping or peak-limited level reduction occurred. All five variant groups had distinct PCM hashes and a maximum within-group spread of 0.50 LU.
- The last one-shot crossed −45 dB relative to its own peak by 6.438 ms. One-shot tails below that threshold were 32.646–122.062 ms. The final 3 ms of each one-shot were within one PCM16 count of digital silence.
- Bike, shower and murmur each have a 0-count sample jump at the join. The treadmill has a 1-count jump. The 250 ms RMS differences across those seams were +0.058, +0.119, −0.013 and −0.005 dB respectively. All four passed the adjacent-slope check. The treadmill synthesis uses continuous motor and belt sources, with no footstep layer.
- Both builds exited successfully and produced byte-identical WAVs. All 19 export names have matching licence rows.

### Sources and open issues

Original modal, noise and formant synthesis under CC0-1.0, with no recorded samples or reverb. The murmuring crowd uses 32 independently timed vowel and breath sources with no scripted words. The existing `tool_knock_01–04.wav` and `amb_hall_loop.wav` were read only as level references.

Subjective listening remains open for all 19 WAVs. The session could inspect images and run signal measurements but could not audition audio. The murmur and both cheers may sound synthetic because their voices use layered formants. The shower may read as filtered hiss. Perceived variant differences, seam audibility, crowd realism and Unity spatial playback remain unchecked.

## Review (Claude, 2026-12-12)
**Accepted on the numbers; nobody has listened yet.**
- **Files re-checked** with a separate script: 19 files, 48 kHz mono 16-bit, lengths in range, one-shots start within 7 ms and end at zero, loop ends match within 1 count, no sample peak above -8 dBFS. 19 licence rows.
- **Taken from the Result, not re-measured:** LUFS levels and variant spread.
- **Listen before use:** `crowd_murmur_loop`, `crowd_cheer_01–02` and `shower_loop`, which Codex says may sound artificial. If they do, replace them with CC0 recordings.
