# AUD-001 provenance and licences

All audio is original mathematical synthesis created for Trainoro TTC. No downloaded
samples, recordings, speech, AI audio generation, accounts, paid packs or external
audio assets were used. All original contributions in this audio delivery are
dedicated under **CC0 1.0 Universal (CC0-1.0)**, to the extent any rights subsist.
Legal text: https://creativecommons.org/publicdomain/zero/1.0/legalcode

Reproduce from the repository root with:
`python3 ArtSource/Audio/scripts/build_audio.py`
Requires Python 3, numpy and `/usr/bin/ffmpeg`. All ffmpeg jobs run sequentially.
Full modal frequencies, envelopes, crossfade and processing are in the script;
seed, mix targets and delivery settings are in `synthesis.json`.
Tool licences are not audio source licences; no ffmpeg/numpy code is embedded in WAVs.
Checksums, timing for the unannounced review reel, demo event schedule and measured
levels are in `review/AUD-001_checks.json`. No narration was added to the reel.

| File (relative to ArtSource/Audio) | Source | Licence | Processing |
|---|---|---|---|
| `export/ball_bat_01.wav` | original synthesis | CC0-1.0 | bat modal impulse; pitch scale 0.920; independent seeded transient; peak scaled; 4 ms tail fade; TPDF dither; PCM16 mono 48 kHz |
| `export/ball_bat_02.wav` | original synthesis | CC0-1.0 | bat modal impulse; pitch scale 0.953; independent seeded transient; peak scaled; 4 ms tail fade; TPDF dither; PCM16 mono 48 kHz |
| `export/ball_bat_03.wav` | original synthesis | CC0-1.0 | bat modal impulse; pitch scale 0.986; independent seeded transient; peak scaled; 4 ms tail fade; TPDF dither; PCM16 mono 48 kHz |
| `export/ball_bat_04.wav` | original synthesis | CC0-1.0 | bat modal impulse; pitch scale 1.019; independent seeded transient; peak scaled; 4 ms tail fade; TPDF dither; PCM16 mono 48 kHz |
| `export/ball_bat_05.wav` | original synthesis | CC0-1.0 | bat modal impulse; pitch scale 1.052; independent seeded transient; peak scaled; 4 ms tail fade; TPDF dither; PCM16 mono 48 kHz |
| `export/ball_bat_06.wav` | original synthesis | CC0-1.0 | bat modal impulse; pitch scale 1.085; independent seeded transient; peak scaled; 4 ms tail fade; TPDF dither; PCM16 mono 48 kHz |
| `export/ball_table_01.wav` | original synthesis | CC0-1.0 | table modal impulse; pitch scale 0.920; independent seeded transient; peak scaled; 4 ms tail fade; TPDF dither; PCM16 mono 48 kHz |
| `export/ball_table_02.wav` | original synthesis | CC0-1.0 | table modal impulse; pitch scale 0.953; independent seeded transient; peak scaled; 4 ms tail fade; TPDF dither; PCM16 mono 48 kHz |
| `export/ball_table_03.wav` | original synthesis | CC0-1.0 | table modal impulse; pitch scale 0.986; independent seeded transient; peak scaled; 4 ms tail fade; TPDF dither; PCM16 mono 48 kHz |
| `export/ball_table_04.wav` | original synthesis | CC0-1.0 | table modal impulse; pitch scale 1.019; independent seeded transient; peak scaled; 4 ms tail fade; TPDF dither; PCM16 mono 48 kHz |
| `export/ball_table_05.wav` | original synthesis | CC0-1.0 | table modal impulse; pitch scale 1.052; independent seeded transient; peak scaled; 4 ms tail fade; TPDF dither; PCM16 mono 48 kHz |
| `export/ball_table_06.wav` | original synthesis | CC0-1.0 | table modal impulse; pitch scale 1.085; independent seeded transient; peak scaled; 4 ms tail fade; TPDF dither; PCM16 mono 48 kHz |
| `export/ball_floor_01.wav` | original synthesis | CC0-1.0 | Floor impact train at [0.0, 0.3, 0.51, 0.66, 0.77, 0.85, 0.91] s; successive gain 0.66; peak scaled; 4 ms tail fade; TPDF dither; PCM16 mono 48 kHz |
| `export/ball_floor_02.wav` | original synthesis | CC0-1.0 | Floor impact train at [0.0, 0.333, 0.5661, 0.7326000000000001, 0.8547000000000001, 0.9435, 1.0101000000000002] s; successive gain 0.66; peak scaled; 4 ms tail fade; TPDF dither; PCM16 mono 48 kHz |
| `export/ball_floor_03.wav` | original synthesis | CC0-1.0 | Floor impact train at [0.0, 0.366, 0.6222, 0.8052, 0.9394, 1.037, 1.1102] s; successive gain 0.66; peak scaled; 4 ms tail fade; TPDF dither; PCM16 mono 48 kHz |
| `export/step_hall_01.wav` | original synthesis | CC0-1.0 | Soft sole noise + floor modes; faint rubber squeak: False; peak scaled; 4 ms tail fade; TPDF dither; PCM16 mono 48 kHz |
| `export/step_hall_02.wav` | original synthesis | CC0-1.0 | Soft sole noise + floor modes; faint rubber squeak: False; peak scaled; 4 ms tail fade; TPDF dither; PCM16 mono 48 kHz |
| `export/step_hall_03.wav` | original synthesis | CC0-1.0 | Soft sole noise + floor modes; faint rubber squeak: True; peak scaled; 4 ms tail fade; TPDF dither; PCM16 mono 48 kHz |
| `export/step_hall_04.wav` | original synthesis | CC0-1.0 | Soft sole noise + floor modes; faint rubber squeak: False; peak scaled; 4 ms tail fade; TPDF dither; PCM16 mono 48 kHz |
| `export/step_hall_05.wav` | original synthesis | CC0-1.0 | Soft sole noise + floor modes; faint rubber squeak: False; peak scaled; 4 ms tail fade; TPDF dither; PCM16 mono 48 kHz |
| `export/step_hall_06.wav` | original synthesis | CC0-1.0 | Soft sole noise + floor modes; faint rubber squeak: False; peak scaled; 4 ms tail fade; TPDF dither; PCM16 mono 48 kHz |
| `export/step_hall_07.wav` | original synthesis | CC0-1.0 | Soft sole noise + floor modes; faint rubber squeak: True; peak scaled; 4 ms tail fade; TPDF dither; PCM16 mono 48 kHz |
| `export/step_hall_08.wav` | original synthesis | CC0-1.0 | Soft sole noise + floor modes; faint rubber squeak: False; peak scaled; 4 ms tail fade; TPDF dither; PCM16 mono 48 kHz |
| `export/door_glass_open.wav` | original synthesis | CC0-1.0 | Handle click, closer friction, frame thud; glass-panel high modes; peak scaled; 4 ms tail fade; TPDF dither; PCM16 mono 48 kHz |
| `export/door_glass_close.wav` | original synthesis | CC0-1.0 | Handle click, closer friction, frame thud; glass-panel high modes; peak scaled; 4 ms tail fade; TPDF dither; PCM16 mono 48 kHz |
| `export/locker_open.wav` | original synthesis | CC0-1.0 | Latch impulse + short inharmonic thin-metal panel modes; peak scaled; 4 ms tail fade; TPDF dither; PCM16 mono 48 kHz |
| `export/locker_close.wav` | original synthesis | CC0-1.0 | Latch impulse + short inharmonic thin-metal panel modes; peak scaled; 4 ms tail fade; TPDF dither; PCM16 mono 48 kHz |
| `export/ui_click.wav` | original synthesis | CC0-1.0 | Original short modal / sine cue; click and place include shaped transient noise; peak scaled; 4 ms tail fade; TPDF dither; PCM16 mono 48 kHz |
| `export/ui_confirm.wav` | original synthesis | CC0-1.0 | Original short modal / sine cue; click and place include shaped transient noise; peak scaled; 4 ms tail fade; TPDF dither; PCM16 mono 48 kHz |
| `export/ui_back.wav` | original synthesis | CC0-1.0 | Original short modal / sine cue; click and place include shaped transient noise; peak scaled; 4 ms tail fade; TPDF dither; PCM16 mono 48 kHz |
| `export/ui_error.wav` | original synthesis | CC0-1.0 | Original short modal / sine cue; click and place include shaped transient noise; peak scaled; 4 ms tail fade; TPDF dither; PCM16 mono 48 kHz |
| `export/ui_cash.wav` | original synthesis | CC0-1.0 | Original short modal / sine cue; click and place include shaped transient noise; peak scaled; 4 ms tail fade; TPDF dither; PCM16 mono 48 kHz |
| `export/ui_place.wav` | original synthesis | CC0-1.0 | Original short modal / sine cue; click and place include shaped transient noise; peak scaled; 4 ms tail fade; TPDF dither; PCM16 mono 48 kHz |
| `export/ui_goal.wav` | original synthesis | CC0-1.0 | Original short modal / sine cue; click and place include shaped transient noise; peak scaled; 4 ms tail fade; TPDF dither; PCM16 mono 48 kHz |
| `export/amb_hall_loop.wav` | original synthesis | CC0-1.0 | Ventilation + diffuse nonverbal formant noise; 2 s equal-power tail-to-head crossfade; periodic hum; LUFS calibrated; TPDF dither; PCM16 mono 48 kHz |
| `review/AUD-001_all.wav` | original synthesis / original project work | CC0-1.0 | All 35 quantized exports concatenated in handoff order, 0.5 s gaps; PCM16 |
| `review/AUD-001_rally_demo.wav` | original synthesis / original project work | CC0-1.0 | Seeded three-table mix of exported bat/table variants with ambience; distance gains, 70% bounces, 5 ms entry / 20 ms exit fade; PCM16 |
| `review/AUD-001_checks.json` | original synthesis / original project work | CC0-1.0 | Original measurements and event metadata; Python wave/numpy + ffmpeg ebur128 |
| `scripts/build_audio.py` | original synthesis / original project work | CC0-1.0 | Original reproducible synthesis, review renderer and numerical validator |
| `sources/synthesis.json` | original synthesis / original project work | CC0-1.0 | Original seed, format, peak and mix specification |
| `sources/licences.md` | original synthesis / original project work | CC0-1.0 | Original provenance register and CC0 dedication |
