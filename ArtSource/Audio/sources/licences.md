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

## AUD-003 provenance and licences

New sounds are original synthesis dedicated under CC0-1.0. The demo also uses
the existing CC0-1.0 AUD-001 bat, table and hall loop exports listed above.
Rebuild from the repository root with
`python3 -B ArtSource/Audio/scripts/build_repair_sounds.py` using Python 3,
NumPy and `/usr/bin/ffmpeg`. Seed, synthesis parameters and mix gains are in
the script. All export rows include peak scaling, short fades and seeded
TPDF dither to 48 kHz mono PCM16.

| File (relative to ArtSource/Audio) | Source | Licence | Processing |
|---|---|---|---|
| `export/tool_ratchet_01.wav` | original synthesis | CC0-1.0 | Three pawl contacts, shaped friction and damped metal modes |
| `export/tool_ratchet_02.wav` | original synthesis | CC0-1.0 | Five quick pawl contacts and a lower pitched bolt bite |
| `export/tool_ratchet_03.wav` | original synthesis | CC0-1.0 | Six quick pawl contacts with seeded timing and pitch variation |
| `export/tool_ratchet_04.wav` | original synthesis | CC0-1.0 | Four slower low-pitched pawl contacts with a final bolt bite |
| `export/tool_ratchet_05.wav` | original synthesis | CC0-1.0 | Seven higher pitched pawl contacts with seeded timing and gain variation |
| `export/tool_ratchet_06.wav` | original synthesis | CC0-1.0 | Eight pawl contacts with a final bolt bite |
| `export/tool_knock_01.wav` | original synthesis | CC0-1.0 | Damped steel leg modes and shaped contact noise |
| `export/tool_knock_02.wav` | original synthesis | CC0-1.0 | Higher pitched damped steel leg modes and independent contact noise |
| `export/tool_knock_03.wav` | original synthesis | CC0-1.0 | Wood frame modes and a soft knuckle-like transient |
| `export/tool_knock_04.wav` | original synthesis | CC0-1.0 | Lower pitched wood frame modes and a rubber-mallet-like transient |
| `export/toolbox_down.wav` | original synthesis | CC0-1.0 | Rubber-foot floor thud and eight diminishing internal contacts |
| `export/toolbox_up.wav` | original synthesis | CC0-1.0 | Handle clack, lift friction and six diminishing internal contacts |
| `review/AUD-003_all.wav` | original synthesis (12 AUD-003 exports) | CC0-1.0 | Sample-exact concatenation in handoff order with 0.5 s of digital silence between clips |
| `review/AUD-003_repair_demo.wav` | original synthesis (AUD-003 exports and AUD-001 `ball_bat_01…06`, `ball_table_01…06`, `amb_hall_loop`) | CC0-1.0 | Seeded full-level maintenance events plus one −8 dB rally and the hall bed at unity gain, with short boundary fades and seeded dither |
| `review/AUD-003_checks.json` | original project work | CC0-1.0 | WAV metadata and PCM measurements, ffmpeg ebur128, checksums and event schedule |
| `scripts/build_repair_sounds.py` | original project work | CC0-1.0 | Reproducible modal and shaped-noise synthesis, mix and QA |
| `scripts/audio_common.py` | original project work (AUD-001 utilities) | CC0-1.0 | Shared synthesis, PCM I/O and ffmpeg ebur128 measurement |

## AUD-004 provenance and licences

All sounds are original synthesis dedicated under CC0-1.0. AUD-003's tool knocks
and AUD-001's UI confirmation, cash and goal cues supplied loudness references.
The new WAV files contain no reference PCM. Exports use mono 48 kHz PCM16.
One-shots add short boundary fades and seeded TPDF dither. The mixer uses
periodic synthesis and direct PCM16 quantization.

| File (relative to ArtSource/Audio) | Source | Licence | Processing |
|---|---|---|---|
| `export/build_hammer_01.wav` | original synthesis | CC0-1.0 | Damp wood modes, bright nail contact and a short rebound |
| `export/build_hammer_02.wav` | original synthesis | CC0-1.0 | Higher-pitched wood modes with shorter body decay, nail contact and rebound |
| `export/build_hammer_03.wav` | original synthesis | CC0-1.0 | Lowest-pitched wood body, nail contact and rebound |
| `export/build_hammer_04.wav` | original synthesis | CC0-1.0 | Mid-pitched wood body with a short nail tick and rebound |
| `export/build_hammer_05.wav` | original synthesis | CC0-1.0 | Longer low-mid wood resonance, nail contact and rebound |
| `export/build_hammer_06.wav` | original synthesis | CC0-1.0 | Highest-pitched wood body with a short bright nail contact |
| `export/build_drill_01.wav` | original synthesis | CC0-1.0 | Short rotor and gearbox ramp, brushed-motor noise and trigger clicks |
| `export/build_drill_02.wav` | original synthesis | CC0-1.0 | Faster loaded rotor, stronger torque variation and coast-down |
| `export/build_drill_03.wav` | original synthesis | CC0-1.0 | Lower-speed rotor and longer loaded burst with coast-down |
| `export/build_saw_01.wav` | original synthesis | CC0-1.0 | Four modulated tooth-on-wood strokes with quieter returns |
| `export/build_saw_02.wav` | original synthesis | CC0-1.0 | Five coarser strokes with separate timing and timber friction |
| `export/build_trowel_01.wav` | original synthesis | CC0-1.0 | Short wet mortar scrape with shaped lip and release |
| `export/build_trowel_02.wav` | original synthesis | CC0-1.0 | Medium wet scrape with stronger aggregate texture |
| `export/build_trowel_03.wav` | original synthesis | CC0-1.0 | Long wet scrape with pressure envelope and soft release |
| `export/build_mixer_loop.wav` | original synthesis | CC0-1.0 | Periodic electric motor, gears, three drum turns and wrapped gravel impulses |
| `export/build_done.wav` | original synthesis | CC0-1.0 | Two rising, damped chime notes matched to the existing UI cues |
| `review/AUD-004_all.wav` | original synthesis (16 AUD-004 exports) | CC0-1.0 | Sample-exact concatenation in handoff order with 0.5 s digital silence between clips |
| `review/AUD-004_site_demo.wav` | original synthesis (AUD-004 exports) | CC0-1.0 | 25 s site mix with a −8 dB mixer layer, hammer bursts, drill, saw and finishing cue |
| `review/AUD-004_checks.json` | original project work | CC0-1.0 | PCM format, peak and loudness measurements, sample seam, checksums and cue schedules |
| `scripts/build_construction_sounds.py` | original project work | CC0-1.0 | Seeded modal and noise synthesis, level calibration, preview assembly and verification |

## AUD-005 provenance and licences

All nineteen WAVs are original procedural synthesis dedicated under CC0-1.0.
AUD-003's tool knocks and AUD-001's hall loop were used for level measurements.
Their PCM was not included in the new WAVs. The exports are mono 48 kHz PCM16.
One-shots use seeded dither and short boundary fades. Loops use periodic or
wrapped synthesis and direct PCM16 quantization.

| File (relative to ArtSource/Audio) | Source | Licence | Processing |
|---|---|---|---|
| `export/gym_bike_loop.wav` | original synthesis | CC0-1.0 | Periodic flywheel tones, shaped air noise and pedal-load modulation |
| `export/gym_treadmill_loop.wav` | original synthesis | CC0-1.0 | Periodic motor harmonics, roller vibration and continuous belt friction |
| `export/gym_row_01.wav` | original synthesis | CC0-1.0 | Faster chain pull, fan spin and return |
| `export/gym_row_02.wav` | original synthesis | CC0-1.0 | Longer chain pull and return with different load and contact spacing |
| `export/gym_weight_01.wav` | original synthesis | CC0-1.0 | Mid-pitched plate/body impact with two diminishing contacts |
| `export/gym_weight_02.wav` | original synthesis | CC0-1.0 | Low, heavy plate impact with three diminishing contacts |
| `export/gym_weight_03.wav` | original synthesis | CC0-1.0 | Brighter iron modes and shorter rubber contact |
| `export/cafe_cup_01.wav` | original synthesis | CC0-1.0 | Mid-high ceramic tap and two saucer contacts |
| `export/cafe_cup_02.wav` | original synthesis | CC0-1.0 | Lower ceramic modes and a stronger wooden-table transient |
| `export/cafe_cup_03.wav` | original synthesis | CC0-1.0 | Bright small cup with two short contacts |
| `export/cafe_coffee_machine.wav` | original synthesis | CC0-1.0 | Switch impact, loaded grinder, stop, valve and steam spray |
| `export/shower_loop.wav` | original synthesis | CC0-1.0 | Continuous water noise with wrapped droplets and damped tile contacts |
| `export/vending_drop.wav` | original synthesis | CC0-1.0 | Button, geared motor, hollow bottle impacts and a short slide |
| `export/crowd_murmur_loop.wav` | original synthesis | CC0-1.0 | 32 independently timed nonlexical vowel and breath sources |
| `export/crowd_applause_01.wav` | original synthesis | CC0-1.0 | Sixteen individualized clap patterns with short decay |
| `export/crowd_applause_02.wav` | original synthesis | CC0-1.0 | Twenty-three individualized clappers with staggered entry and release |
| `export/crowd_applause_03.wav` | original synthesis | CC0-1.0 | Twenty faster clappers with a longer fade |
| `export/crowd_cheer_01.wav` | original synthesis | CC0-1.0 | Fifteen shaped vowel and breath sources plus sparse claps |
| `export/crowd_cheer_02.wav` | original synthesis | CC0-1.0 | Twenty-one lower-register vowel and breath sources plus sparse claps |
| `review/AUD-005/waveform_spectrogram.png` | original project work | CC0-1.0 | Waveforms, STFT views and measured levels from the nineteen exports |
| `review/AUD-005/checks.json` | original project work | CC0-1.0 | PCM format, true peak, loudness, boundary measurements and SHA-256 |
| `scripts/build_room_sounds.py` | original project work | CC0-1.0 | Reproducible modal, noise and formant synthesis with waveform/spectrogram QA |

## AUD-006 provenance and licences

All 23 new clips are original procedural synthesis dedicated under CC0-1.0.
The new clips use modal impacts and seeded filtered noise. The AUD-001 bat
and table clips provide level references, and the rally preview also mixes
selected AUD-001 exports and the hall ambience with the new clips.

| File (relative to ArtSource/Audio) | Source | Licence | Processing |
|---|---|---|---|
| `export/hit_push_01.wav` | original synthesis | CC0-1.0 | Rounded rubber-cushioned shell contact with a short low-pass transient |
| `export/hit_push_02.wav` | original synthesis | CC0-1.0 | Higher-pitched shell contact with a longer blade decay |
| `export/hit_push_03.wav` | original synthesis | CC0-1.0 | Shortest cushioned tock with its own shaped noise transient |
| `export/hit_push_04.wav` | original synthesis | CC0-1.0 | Lower-pitched tock with the longest push decay |
| `export/hit_loop_01.wav` | original synthesis | CC0-1.0 | Modulated rubber friction with a light shell click on release |
| `export/hit_loop_02.wav` | original synthesis | CC0-1.0 | Higher-pitched, longer friction pass with delayed click |
| `export/hit_loop_03.wav` | original synthesis | CC0-1.0 | Short, quick friction pass with early release click |
| `export/hit_loop_04.wav` | original synthesis | CC0-1.0 | Lower-pitched, longer brush with a soft trailing click |
| `export/hit_smash_01.wav` | original synthesis | CC0-1.0 | Broad impact noise over quickly damped blade and shell modes |
| `export/hit_smash_02.wav` | original synthesis | CC0-1.0 | Higher, longer shell crack with seeded broadband impact |
| `export/hit_smash_03.wav` | original synthesis | CC0-1.0 | Shortest crack with a quick broadband impact |
| `export/hit_smash_04.wav` | original synthesis | CC0-1.0 | Lower hard-contact modes with a longer decay |
| `export/hit_block_01.wav` | original synthesis | CC0-1.0 | Short, damped blade knock with a low-band transient |
| `export/hit_block_02.wav` | original synthesis | CC0-1.0 | Higher blade knock with a slightly longer decay |
| `export/hit_block_03.wav` | original synthesis | CC0-1.0 | Alternate knock with independent seed and no brush |
| `export/hit_chop_01.wav` | original synthesis | CC0-1.0 | Soft contact with three descending friction bands |
| `export/hit_chop_02.wav` | original synthesis | CC0-1.0 | Higher, longer descending slice with more separated friction grains |
| `export/hit_chop_03.wav` | original synthesis | CC0-1.0 | Shorter descending slice with a soft leading contact |
| `export/ball_net_01.wav` | original synthesis | CC0-1.0 | Muffled mesh thud with five seeded flutter bursts |
| `export/ball_net_02.wav` | original synthesis | CC0-1.0 | Higher thud with more widely spaced mesh and tape flutter |
| `export/ball_net_03.wav` | original synthesis | CC0-1.0 | Shorter net contact with tighter flutter spacing |
| `export/ball_edge_01.wav` | original synthesis | CC0-1.0 | Short, hard wooden lip and shell tick |
| `export/ball_edge_02.wav` | original synthesis | CC0-1.0 | Higher and longer edge tick with independent impact noise |
| `scripts/build_stroke_sounds.py` | original project work, reuses AUD-001 / AUD-003 audio_common.py | CC0-1.0 | Seeded synthesis, PCM output, review assembly and measurements |
| `review/AUD-006_all.wav` | 23 AUD-006 exports | CC0-1.0 | Sample-exact concatenation in handoff order with 0.5 s gaps |
| `review/AUD-006_rally_demo.wav` | AUD-006 exports and AUD-001 ball_bat, ball_table and amb_hall_loop exports | CC0-1.0 | 20 s single-table preview over hall ambience |
| `review/AUD-006_checks.json` | original project work | CC0-1.0 | PCM, loudness, level comparisons, spectral measurements and placement timings |

## AUD-007 provenance and licences

All 12 exports are original procedural synthesis dedicated under CC0-1.0.
The clap clips reuse the AUD-005 synthetic handclap model without sampling its
exports. AUD-001 supplies the UI and bat references, AUD-005 supplies the
applause level references, and the game demo mixes the AUD-007 cues with existing
AUD-001 and AUD-006 WAVs. All are project-original and CC0-1.0.

Rebuild with `python3 ArtSource/Audio/scripts/build_play_feedback_sounds.py`.
Requires NumPy, SciPy (through the AUD-005 synthesis module) and `/usr/bin/ffmpeg`.
The review JSON lists the exact reference files and demo event sources.

| File (relative to ArtSource/Audio) | Source | Licence | Processing |
|---|---|---|---|
| `export/play_perfect_01.wav` | original synthesis | CC0-1.0 | G5 to D6 struck mallet modes |
| `export/play_perfect_02.wav` | original synthesis | CC0-1.0 | F5 to C6 struck mallet modes |
| `export/play_good_01.wav` | original synthesis | CC0-1.0 | Soft E4 mallet tone |
| `export/play_good_02.wav` | original synthesis | CC0-1.0 | Soft G4 mallet tone |
| `export/play_miss_01.wav` | original synthesis | CC0-1.0 | Damped C4 to A3 mallet tones |
| `export/play_miss_02.wav` | original synthesis | CC0-1.0 | Damped D4 to B3 mallet tones |
| `export/play_point_you.wav` | original synthesis | CC0-1.0 | Ascending E5, G5, C6 mallet phrase |
| `export/play_point_them.wav` | original synthesis | CC0-1.0 | Descending F4 to C4 mallet phrase |
| `export/play_ring_tick.wav` | original synthesis | CC0-1.0 | Two damped fixed-frequency wood modes and shaped noise |
| `export/watch_clap_01.wav` | original synthesis using AUD-005 handclap model | CC0-1.0 | Three clappers with staggered entry and release |
| `export/watch_clap_02.wav` | original synthesis using AUD-005 handclap model | CC0-1.0 | Four clappers with independent hand shapes and pacing |
| `export/watch_clap_03.wav` | original synthesis using AUD-005 handclap model | CC0-1.0 | Six clappers in a longer dry burst |
| `scripts/build_play_feedback_sounds.py` | original project work with `audio_common.py` and AUD-005's `build_room_sounds.py` | CC0-1.0 | Seeded synthesis, review mixes and PCM, pitch and level checks |
| `review/AUD-007_all.wav` | 12 AUD-007 exports | CC0-1.0 | Sample-exact concatenation in handoff order with 0.5 s gaps |
| `review/AUD-007_game_demo.wav` | AUD-007 exports, AUD-001 `amb_hall_loop` and `ball_bat`, `ball_table`, `ball_floor` exports, AUD-006 `hit_push`, `hit_loop`, `hit_block`, `ball_net` exports | CC0-1.0 | 20 s mock game with three points |
| `review/AUD-007_checks.json` | original project work, measured from the listed WAVs | CC0-1.0 | PCM, duration, level, spectrum, pitch, event timings and SHA-256 |

## AUD-008 · Manager match sounds

The five score cues reuse AUD-007's struck mallet synthesizer in C major.
The two cheers use the original AUD-005 handclap model and newly synthesized
wordless whistles tuned to G5 and C6. The seven exports contain no recorded audio.
The review demo uses project-original CC0-1.0 exports, with exact inputs and
placement listed in `review/AUD-008_checks.json`.

Rebuild with `python3 ArtSource/Audio/scripts/build_match_sounds.py`.
Requires NumPy, SciPy (through the AUD-005 module) and `/usr/bin/ffmpeg`.

| File (relative to ArtSource/Audio) | Source | Licence | Processing |
|---|---|---|---|
| `export/match_game_point.wav` | original synthesis using AUD-007 mallet model | CC0-1.0 | G4, B4, D5 rising dominant arpeggio |
| `export/match_game_won.wav` | original synthesis using AUD-007 mallet model | CC0-1.0 | Rising four-note C-major mallet phrase |
| `export/match_game_lost.wav` | original synthesis using AUD-007 mallet model | CC0-1.0 | Damped G4, E4, C4 phrase |
| `export/match_won.wav` | original synthesis using AUD-007 mallet model | CC0-1.0 | Six-note melody with lower mallet harmony and C-major finish |
| `export/match_lost.wav` | original synthesis using AUD-007 mallet model | CC0-1.0 | A4, G4, E4, C4 with soft mallet harmony |
| `export/match_cheer_01.wav` | original synthesis using AUD-005 handclap model and new whistle model | CC0-1.0 | Eight clappers, two pitched whistles, short room reflections |
| `export/match_cheer_02.wav` | original synthesis using AUD-005 handclap model and new whistle model | CC0-1.0 | Ten clappers, two pitched whistles, short room reflections |
| `scripts/build_match_sounds.py` | original project work using `audio_common.py`, AUD-007's `build_play_feedback_sounds.py` and AUD-005's `build_room_sounds.py` | CC0-1.0 | Seeded synthesis, mix and QA |
| `review/AUD-008_all.wav` | seven AUD-008 exports | CC0-1.0 | Sample-exact concatenation with 0.5 s gaps |
| `review/AUD-008_match_demo.wav` | AUD-008 exports, AUD-001 hall ambience and ball sounds, AUD-006 stroke and net sounds, AUD-007 point sounds | CC0-1.0 | 25 s match sequence and alternate ending |
| `review/AUD-008_checks.json` | original project work measured from AUD-001, AUD-005, AUD-007 and AUD-008 WAVs | CC0-1.0 | PCM, duration, level, spectrum, pitch, timing and SHA-256 |
